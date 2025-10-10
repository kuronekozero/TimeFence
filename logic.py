# FILE: logic.py
import datetime
import json
import os
import psutil
import sys
import time
import hashlib # For password hashing
import uuid # For unique schedule IDs
from tkinter import messagebox

from watcher import ActivityTracker
from settings_ui import PasswordInputDialog # Import PasswordInputDialog
from notifications import NotificationManager # Import notification system
from translator import Translator # Import Translator
from secure_settings import SecureSettingsManager # Import secure settings manager
from keyword_filter import get_keyword_filter # Import keyword filter
from background_watcher import get_background_watcher # Import background watcher
from delay import delay_manager # Import delay manager

# Get the directory where the application executable/script is located
if getattr(sys, 'frozen', False):
    # Running as compiled executable
    APP_DIR = os.path.dirname(sys.executable)
else:
    # Running as Python script
    APP_DIR = os.path.dirname(os.path.abspath(sys.argv[0]))

# Use absolute paths for all configuration files
BLOCKED_STATE_FILE = os.path.join(APP_DIR, "blocked_state.json")
USAGE_DATA_FILE = os.path.join(APP_DIR, "usage_data.json")
SCHEDULES_FILE = os.path.join(APP_DIR, "schedules.json")

def format_time_display(total_seconds):
    """Convert seconds to HH:MM:SS format for display."""
    hours = int(total_seconds // 3600)
    minutes = int((total_seconds % 3600) // 60)
    seconds = int(total_seconds % 60)
    return f"{hours:02d}:{minutes:02d}:{seconds:02d}"


class AppLogic:
    """
    Handles all the application logic, separating it from the UI.
    This includes tracking, monitoring, blocking, and file I/O.
    """

    def __init__(self, ui_app):
        """
        Initializes the logic handler.
        :param ui_app: A reference to the main UI application instance.
        """
        self.ui = ui_app

        # Initialize secure settings manager
        self.secure_settings = SecureSettingsManager()

        # Cache for loaded settings
        self._cached_settings = None

        # --- Initialize Language and Translator ---
        # Must be done before loading other settings that might need translation
        all_settings = self.get_all_settings()
        self.language = all_settings.get("language", "en")
        self.translator = Translator(self.language)

        # Define program names that should never be blocked
        self._blocked_program_names = self._get_blocked_program_names()

        # --- Load Application State & Settings ---
        self.timers = self.load_timers()
        self.schedules = self.load_schedules()
        self.blocked_for_today = self.load_blocked_state()

        # Initialize daily reset settings first
        all_settings = self.get_all_settings()
        self.daily_reset_enabled = all_settings.get("daily_reset_enabled", True)
        self.daily_reset_hour = all_settings.get("daily_reset_hour", 0)
        self.daily_reset_minute = all_settings.get("daily_reset_minute", 0)

        # Password Protection Settings
        self.password_enabled = all_settings.get("password_enabled", False)
        self.hashed_password = all_settings.get("hashed_password", None)
        
        # Notification Settings
        self.notifications_enabled = all_settings.get("notifications_enabled", True)
        self.notification_times = all_settings.get("notification_times", [5])
        self.sound_enabled = all_settings.get("sound_enabled", True)

        # Delay Settings
        self.delay_enabled = all_settings.get("delay_enabled", False)
        self.delay_duration = all_settings.get("delay_duration", 30)

        # "Include Previous Usage" Setting
        self.include_previous_usage = all_settings.get("include_previous_usage", True)

        # Initialize per-timer usage tracking (independent timer behavior)
        # This must be done before load_usage_data so it can populate the data
        self.timer_usage = {}
        now_ts = time.time()
        for timer_id, timer_data in self.timers.items():
            # Default per-timer usage starts at 0; will be overridden if saved data exists
            self.timer_usage[timer_id] = {
                "total_seconds": 0.0,
                "last_update": now_ts
            }
        print(f"[DEBUG][INIT] Initialized timer_usage for {len(self.timer_usage)} timers (will be loaded from saved data)")

        # Now load usage data, which can depend on the daily reset settings
        self.current_app_usage = self.load_usage_data()

        # Initialize schedules
        self.schedules = self.load_schedules()

        # Keep track of apps currently blocked by schedules
        self.scheduled_blocked_apps = set()

        # Ensure all timer apps are also in current_app_usage from the start
        for timer_data in self.timers.values():
            app_name = timer_data["app"]
            if app_name not in self.current_app_usage:
                self.current_app_usage[app_name] = {"total_seconds": 0.0, "last_used": 0.0}

        afk_settings = self.get_all_settings()
        self.tracker = ActivityTracker(initial_data=self.current_app_usage,
                                       afk_enabled=afk_settings["afk_enabled"],
                                       afk_timeout=afk_settings["afk_timeout"])
        self.last_save_time = time.time()
        self.activities_ui_instance = None # New attribute to hold reference to ActivitiesUI
        self.last_reset_check_datetime = datetime.datetime.now() # Initialize last reset check time

        # Immediately synchronize tracker with initial loaded usage data
        self.tracker.sync_usage_data(self.current_app_usage)

        # Initialize delay manager with loaded settings
        delay_manager.set_enabled(self.delay_enabled)
        delay_manager.set_delay_duration(self.delay_duration)

        self._last_ui_activity_message_sent = "" # Initialize last message sent to UI

        # Persistent activity log storage
        self.activity_log_entries = [] # Store all activity entries persistently
        self.activity_count = 0 # Keep track of total activities

        # Initialize notification manager (will be set up after UI is available)
        self.notification_manager = None

        # Authentication flag to prevent monitoring before user authentication
        self._user_authenticated = False

        # Track previously blocked apps to detect reopening
        self._previously_blocked_apps = set()

    def _get_blocked_program_names(self):
        """
        Get the list of program names that should never be blocked.
        This includes the activity blocker itself and Python interpreters running it.
        """
        import sys
        blocked_names = []

        # Add the main executable name (from PyInstaller spec file)
        blocked_names.append("ActivityBlocker.exe")

        # Add Python interpreter names that might be running this script
        blocked_names.extend(["python.exe", "pythonw.exe", "python3.exe", "python3w.exe"])

        # Add the script name itself (in case it's being tracked as a process)
        script_name = os.path.basename(sys.argv[0]) if len(sys.argv) > 0 else "UI.py"
        if script_name.endswith('.py'):
            blocked_names.append(script_name)

        # Add common variations
        blocked_names.extend([
            "Activity Blocker.exe",
            "activity_blocker.exe",
            "activity-blocker.exe",
            "UI.exe",  # If someone builds just the UI
            "main.exe"  # Common alternative name
        ])

        return set(blocked_names)  # Use set for faster lookups

    def _is_blocked_program(self, app_name):
        """
        Check if the given app name is in the list of programs that should never be blocked.
        """
        return app_name in self._blocked_program_names

    def initialize_notification_manager(self):
        """Initialize the notification manager after UI is available."""
        if self.ui and not self.notification_manager:
            self.notification_manager = NotificationManager(self.ui)
            self.notification_manager.update_settings(self.notifications_enabled, self.notification_times, self.sound_enabled)
            print(f"[AppLogic] Notification manager initialized")
    
    def start_tracker(self):
        """Starts the activity tracker and the main monitoring loop."""
        self.tracker.start()
        # Initialize notification manager now that UI is available
        self.initialize_notification_manager()
        self.monitor_and_update_loop()

    # File encryption detection no longer needed since settings always load
    
    def get_all_settings(self):
        """Loads all application settings from the encrypted settings file."""
        # Return cached settings if available
        if self._cached_settings is not None:
            return self._cached_settings
            
        # Default settings to return if no file exists or loading fails
        default_settings = {
            "afk_enabled": True, "afk_timeout": 60,
            "daily_reset_enabled": True, "daily_reset_hour": 0, "daily_reset_minute": 0,
            "password_enabled": False, "hashed_password": None,
            "notifications_enabled": True, "notification_times": [5], "sound_enabled": True,
            "delay_enabled": False, "delay_duration": 30,
            "language": "en",
            "include_previous_usage": False
        }
        
        # If neither encrypted nor legacy file exists, return defaults
        if not self.secure_settings.file_exists() and not self.secure_settings.legacy_file_exists():
            self._cached_settings = default_settings
            return default_settings
        
        # Load settings with default encryption (provides security against file editing)
        all_settings = self.secure_settings.load_settings(None)
        
        if all_settings is None:
            # File doesn't exist or is corrupted - use defaults
            print("Could not load settings file. Using defaults.")
            self._cached_settings = default_settings
            return default_settings
        
        # Handle both old and new notification format
        notification_times = all_settings.get("notification_times", None)
        if notification_times is None:
            # Convert old format to new format
            old_minutes = all_settings.get("notification_minutes_before", 5)
            notification_times = [old_minutes]
            all_settings["notification_times"] = notification_times
        
        # Ensure all expected keys exist with defaults
        for key, default_value in default_settings.items():
            if key not in all_settings:
                all_settings[key] = default_value
        
        # Cache the successfully loaded settings
        self._cached_settings = all_settings
        return all_settings

    def save_general_settings(self, new_settings):
        """
        Safely saves general settings using secure encryption.
        """
        # Load existing settings to preserve other keys
        all_settings = self.get_all_settings()
        
        # Update the settings with the new values
        all_settings.update(new_settings)

        # Update password settings directly as validation and hashing are done in UI
        old_password_enabled = self.password_enabled
        self.password_enabled = new_settings.get("password_enabled", self.password_enabled)
        self.hashed_password = new_settings.get("hashed_password", self.hashed_password)

        
        # Update notification settings
        self.notifications_enabled = new_settings.get("notifications_enabled", self.notifications_enabled)
        self.notification_times = new_settings.get("notification_times", self.notification_times)
        self.sound_enabled = new_settings.get("sound_enabled", self.sound_enabled)

        # Update delay settings
        self.delay_enabled = new_settings.get("delay_enabled", self.delay_enabled)
        self.delay_duration = new_settings.get("delay_duration", self.delay_duration)

        # Update language if it has changed
        new_language = new_settings.get("language")
        if new_language and new_language != self.language:
            self.language = new_language
            self.translator.set_language(new_language)
            # No need to show message here, settings_ui will handle it

        # Update "Include Previous Usage" setting
        self.include_previous_usage = new_settings.get("include_previous_usage", self.include_previous_usage)

        # Ensure all settings are correctly set in all_settings for saving
        all_settings["password_enabled"] = self.password_enabled
        all_settings["hashed_password"] = self.hashed_password

        all_settings["notifications_enabled"] = self.notifications_enabled
        all_settings["notification_times"] = self.notification_times
        all_settings["sound_enabled"] = self.sound_enabled
        all_settings["delay_enabled"] = self.delay_enabled
        all_settings["delay_duration"] = self.delay_duration
        all_settings["language"] = self.language
        all_settings["include_previous_usage"] = self.include_previous_usage

        # Always use default encryption for settings file
        # This ensures the app can load normally on startup while maintaining security against file editing
        # Password protection is enforced at the application level, not file encryption level
        encryption_password = None

        # Save the encrypted settings
        if self.secure_settings.save_settings(all_settings, encryption_password):
            print("Settings saved securely.")
            
            # Clear cached settings since they've been updated
            self._cached_settings = None
            
            # Handle password change scenario
            if old_password_enabled != self.password_enabled:
                if self.password_enabled:
                    print("Password protection enabled for timer removal and settings access.")
                else:
                    print("Password protection disabled.")
        else:
            print("Error: Failed to save settings securely.")
            # Could show an error message to the user here
            raise Exception("Failed to save settings securely")

        # After saving, tell the logic to refresh its internal state
        self.refresh_afk_settings()
        self.refresh_daily_reset_settings()
        # Refresh password settings after saving
        self.refresh_password_settings()
        # Refresh notification settings after saving
        self.refresh_notification_settings()
        # Refresh delay settings after saving
        self.refresh_delay_settings()

    def refresh_afk_settings(self):
        """Reloads AFK settings and updates the tracker if it's running."""
        afk_settings = self.get_all_settings()
        print(f"[AppLogic] Refreshing AFK settings: {afk_settings}")
        if self.tracker:
            # Only pass AFK-related settings to the tracker
            self.tracker.update_afk_settings({
                "afk_enabled": afk_settings["afk_enabled"],
                "afk_timeout": afk_settings["afk_timeout"]
            })

    def refresh_daily_reset_settings(self):
        """Reloads daily reset settings and applies them."""
        all_settings = self.get_all_settings()
        self.daily_reset_enabled = all_settings.get("daily_reset_enabled", True)
        self.daily_reset_hour = all_settings.get("daily_reset_hour", 0)
        self.daily_reset_minute = all_settings.get("daily_reset_minute", 0)
        print(f"[AppLogic] Daily reset settings refreshed: Enabled={self.daily_reset_enabled}, Time={self.daily_reset_hour:02d}:{self.daily_reset_minute:02d}")

    def refresh_password_settings(self):
        """Reloads password protection settings."""
        all_settings = self.get_all_settings()
        self.password_enabled = all_settings.get("password_enabled", False)
        self.hashed_password = all_settings.get("hashed_password", None)
        print(f"[AppLogic] Password settings refreshed: Enabled={self.password_enabled}")



    def refresh_notification_settings(self):
        """Reloads notification settings and updates the notification manager."""
        all_settings = self.get_all_settings()
        self.notifications_enabled = all_settings.get("notifications_enabled", True)
        self.notification_times = all_settings.get("notification_times", [5])
        self.sound_enabled = all_settings.get("sound_enabled", True)

        # Update the notification manager if it exists
        if self.notification_manager:
            self.notification_manager.update_settings(self.notifications_enabled, self.notification_times, self.sound_enabled)

        print(f"[AppLogic] Notification settings refreshed: Enabled={self.notifications_enabled}, Times={self.notification_times}, Sound={self.sound_enabled}")

    def refresh_delay_settings(self):
        """Refresh delay settings and update the delay manager."""
        all_settings = self.get_all_settings()
        self.delay_enabled = all_settings.get("delay_enabled", False)
        self.delay_duration = all_settings.get("delay_duration", 30)

        # Update delay manager
        delay_manager.set_enabled(self.delay_enabled)
        delay_manager.set_delay_duration(self.delay_duration)

        print(f"[AppLogic] Delay settings refreshed: Enabled={self.delay_enabled}, Duration={self.delay_duration}s")

    def authenticate_user(self):
        """
        Authenticates the user with global password protection.
        Returns True if authentication succeeds or if no password is set.
        Returns False if authentication fails.
        """
        if not self.password_enabled or not self.hashed_password:
            return True  # No password protection enabled

        # Recovery for a previously saved masked placeholder (from an older UI bug)
        try:
            masked_indicator = "••••••••"
            if self.hashed_password == self._hash_password(masked_indicator):
                # Disable corrupted password silently to allow user to enter and set a new one
                self.save_general_settings({
                    "password_enabled": False,
                    "hashed_password": None
                })
                return True
        except Exception:
            pass

        # Create password dialog
        dialog = PasswordInputDialog(self.ui, title=self.translator.translate("global_password_title"),
                                    prompt=self.translator.translate("global_password_prompt"),
                                    translator=self.translator)
        password = dialog.get_input()

        if password is None:
            return False  # User cancelled

        return self._verify_password(password, self.hashed_password)

    def set_user_authenticated(self):
        """Mark the user as authenticated to allow monitoring to begin."""
        self._user_authenticated = True

    # Simplified authentication - no longer needed for startup, only for specific actions
    
    # Password protection is now handled per-action, not at startup

    def stop_tracker(self):
        """Stops the activity tracker and saves final data when the application is closed."""
        print("Saving final usage data before closing...")
        self.save_usage_data()
        self.tracker.stop()

    def set_limit(self, app_name, time_values, keep_usage):  # ✨ Updated parameter
        """Validates and sets a time limit for a given application."""
        if not app_name:
            messagebox.showerror(self.translator.translate("error"),
                               self.translator.translate("error_select_app"))
            return

        # Prevent setting limits on the activity blocker itself
        if self._is_blocked_program(app_name):
            messagebox.showerror(self.translator.translate("error"),
                               self.translator.translate("error_cannot_block_self", app_name=app_name))
            return

        # Validate and convert time values
        try:
            hours_str, minutes_str, seconds_str = time_values
            hours = int(hours_str) if hours_str.isdigit() else 0
            minutes = int(minutes_str) if minutes_str.isdigit() else 0
            seconds = int(seconds_str) if seconds_str.isdigit() else 0

            # Validate ranges
            if hours < 0 or minutes < 0 or seconds < 0:
                raise ValueError("Negative values not allowed")
            if minutes >= 60 or seconds >= 60:
                raise ValueError("Minutes and seconds must be less than 60")
            if hours == 0 and minutes == 0 and seconds == 0:
                raise ValueError("At least one time component must be greater than 0")

            # Convert to total seconds
            total_seconds = hours * 3600 + minutes * 60 + seconds

        except (ValueError, TypeError) as e:
            messagebox.showerror(self.translator.translate("error"),
                               self.translator.translate("error_time_limit_format"))
            return

        current_total_usage = self.current_app_usage.get(app_name, {}).get("total_seconds", 0.0)

        # With per-timer usage, we encode baseline directly into timer_usage
        if keep_usage:
            initial_timer_usage = float(current_total_usage)
            usage_offset = 0.0
        else:
            initial_timer_usage = 0.0
            usage_offset = 0.0

        # Create a new timer with unique ID
        import uuid
        timer_id = str(uuid.uuid4())
        timer_data = {
            "id": timer_id,
            "app": app_name,
            "limit": total_seconds,
            "usage_offset": usage_offset,
            "name": app_name
        }

        self.timers[timer_id] = timer_data
        self.save_timers()

        # Initialize timer-specific usage tracking
        self.timer_usage[timer_id] = {
            "total_seconds": initial_timer_usage,
            "last_update": time.time()
        }
        print(f"[DEBUG][SET_LIMIT] Created timer {timer_id} app={app_name} limit={total_seconds}s keep_usage={keep_usage} initial_usage={initial_timer_usage}")

        # Reset notification status for this timer since limit was changed
        if self.notification_manager:
            self.notification_manager.reset_notification_status(timer_id)

        self.ui.update_tracked_apps_display()  # Tell the UI to refresh

        return timer_id  # Return the timer ID for the caller

    def update_timer_display_name(self, timer_id: str):
        """Regenerate a concise timer name based on its per-timer configuration."""
        try:
            if timer_id not in self.timers:
                return
            timer = self.timers[timer_id]
            app = timer.get("app", "app")

            from keyword_filter import get_keyword_filter
            from background_watcher import get_background_watcher

            kw = get_keyword_filter().get_timer_keywords(timer_id)
            bg = get_background_watcher().get_timer_background_detection(timer_id)

            parts = []
            # Background flag
            if bg.get("enabled", False):
                parts.append("BG")

            # Keywords summary
            if kw.get("enabled", False) and kw.get("keywords"):
                keywords = kw.get("keywords", [])
                first = keywords[0][:12]
                extra = len(keywords) - 1
                if extra > 0:
                    parts.append(f"kw:{first}+{extra}")
                else:
                    parts.append(f"kw:{first}")

            if parts:
                name = f"{app} tracker [" + ", ".join(parts) + "]"
            else:
                name = f"{app} tracker"

            old = timer.get("name")
            timer["name"] = name
            self.save_timers()
            print(f"[DEBUG][NAME] Timer {timer_id} name updated: '{old}' -> '{name}'")
        except Exception as e:
            print(f"[DEBUG][NAME] Failed to update timer name for {timer_id}: {e}")

    def remove_timer(self, timer_id):
        """Removes a timer by its ID."""
        print(f"[DEBUG][LOGIC] Attempting to remove timer: {timer_id}")
        print(f"[DEBUG][LOGIC] Current timers before removal: {list(self.timers.keys())}")

        if timer_id in self.timers:
            timer_data = self.timers[timer_id]
            app_name = timer_data["app"]
            print(f"[DEBUG][LOGIC] Found timer for app: {app_name}")

            # Remove the timer
            del self.timers[timer_id]
            print(f"[DEBUG][LOGIC] Timer {timer_id} deleted from self.timers")

            # Also remove timer usage data
            if timer_id in self.timer_usage:
                del self.timer_usage[timer_id]
                print(f"[DEBUG][LOGIC] Timer usage data for {timer_id} deleted")

            self.save_timers()
            print(f"[DEBUG][LOGIC] Timers saved to storage")

            # If this app has no more timers, remove from blocked_for_today
            remaining_timers_for_app = [t for t in self.timers.values() if t["app"] == app_name]
            print(f"[DEBUG][LOGIC] Remaining timers for {app_name}: {len(remaining_timers_for_app)}")

            if not remaining_timers_for_app and app_name in self.blocked_for_today:
                del self.blocked_for_today[app_name]
                self.save_blocked_state()
                print(f"[DEBUG][LOGIC] Removed {app_name} from blocked_for_today")

            # Reset notification status when timer is removed
            if self.notification_manager:
                self.notification_manager.reset_notification_status(timer_id)
                print(f"[DEBUG][LOGIC] Reset notification status for timer {timer_id}")

            print(f"[DEBUG][LOGIC] Current timers after removal: {list(self.timers.keys())}")
            print(f"[DEBUG][LOGIC] Calling ui.update_tracked_apps_display() with force_update=True")

            # Force immediate UI update - use after() to ensure it runs in the main thread
            import time
            self.ui._last_timer_removal_time = time.time()

            # Use after() to schedule the update in the main UI thread to avoid thread conflicts
            try:
                self.ui.after(0, lambda: self.ui.update_tracked_apps_display(force_update=True))
                print(f"[DEBUG][LOGIC] Scheduled UI update with force_update=True")
            except Exception as e:
                print(f"[DEBUG][LOGIC] Error scheduling UI update: {e}")
                # Fallback: try direct call
                try:
                    self.ui.update_tracked_apps_display(force_update=True)
                except Exception as e2:
                    print(f"[DEBUG][LOGIC] Fallback UI update also failed: {e2}")
        else:
            print(f"[DEBUG][LOGIC] Timer {timer_id} not found in self.timers")

    def perform_daily_reset(self):
        """
        Resets the usage time for all tracked applications directly in memory.
        This is the new, correct way to handle a daily reset during runtime.
        """
        print("[AppLogic] Performing daily reset on in-memory data...")
        current_timestamp = time.time()
        apps_to_reset = list(self.current_app_usage.keys()) # Get all known apps

        for app_name in apps_to_reset:
            # Reset total seconds to 0
            self.current_app_usage[app_name]["total_seconds"] = 0.0
            # Also reset the usage_offset for all timers for this app to the new zero point
            for timer_data in self.timers.values():
                if timer_data["app"] == app_name:
                    timer_data["usage_offset"] = 0.0

        # Reset timer usage data for all timers
        now_ts = time.time()
        for timer_id in self.timer_usage:
            self.timer_usage[timer_id] = {
                "total_seconds": 0.0,
                "last_update": now_ts
            }

        # After resetting, save the timers state (with new offsets)
        self.save_timers()

        # Also clear the "blocked for today" state
        self.blocked_for_today.clear()
        self.save_blocked_state()

        # Reset all notification statuses since it's a new day
        if self.notification_manager:
            self.notification_manager.reset_all_notification_status()

        print("[AppLogic] Daily reset complete.")

    def get_schedules(self):
        return self.schedules

    def load_schedules(self):
        if not os.path.exists(SCHEDULES_FILE): return []
        try:
            with open(SCHEDULES_FILE, "r") as f:
                return json.load(f)
        except json.JSONDecodeError:
            print(f"Error reading {SCHEDULES_FILE}. Returning empty list.")
            return []

    def save_schedules(self):
        with open(SCHEDULES_FILE, "w") as f:
            json.dump(self.schedules, f, indent=4)

    def add_schedule_entry(self, schedule):
        self.schedules.append(schedule)
        self.save_schedules()

    def update_schedule_entry(self, updated_schedule):
        for i, schedule in enumerate(self.schedules):
            if schedule["id"] == updated_schedule["id"]:
                self.schedules[i] = updated_schedule
                self.save_schedules()
                return

    def delete_schedule_entry(self, schedule_id):
        self.schedules = [s for s in self.schedules if s["id"] != schedule_id]
        self.save_schedules()

    def monitor_and_update_loop(self):
        """
        The main application loop. Fetches data, updates UI, and checks for blocking.
        """
        # Don't proceed with monitoring until user is authenticated
        if not self._user_authenticated:
            # Schedule next check - reduce frequency to avoid excessive CPU usage
            self.ui.after(500, self.monitor_and_update_loop)  # Check again in 500ms
            return

        self.current_app_usage = self.tracker.get_usage_data()

        # Get latest activity and store it persistently
        latest_activity = self.tracker.get_last_detailed_activity()
        if latest_activity and latest_activity != self._last_ui_activity_message_sent:
            # Always store activity in persistent log regardless of UI state
            self._add_activity_to_persistent_log(latest_activity)
            self._last_ui_activity_message_sent = latest_activity
            
            # Only update UI if Activities page is currently visible and widget exists
            if self.activities_ui_instance:
                try:
                    if hasattr(self.activities_ui_instance, 'winfo_exists') and self.activities_ui_instance.winfo_exists():
                        self.activities_ui_instance.add_activity_entry(latest_activity)
                    else:
                        # Widget no longer exists, clear the reference
                        self.activities_ui_instance = None
                except Exception as e:
                    # If any error occurs, clear the reference and continue
                    print(f"Warning: Error updating activities UI: {e}")
                    self.activities_ui_instance = None
        # I will also implement a direct call to activities_ui_instance.add_activity_entry from UI.py in the future
        # For now, this is a placeholder.

        # Check and apply daily reset if enabled and time has passed
        if self.daily_reset_enabled:
            current_datetime = datetime.datetime.now()
            scheduled_reset_datetime_for_today = current_datetime.replace(hour=self.daily_reset_hour, minute=self.daily_reset_minute, second=0, microsecond=0)

            # Check if current time has crossed the reset time since the last check
            # Condition 1: Current time has passed today's scheduled reset time and last check was before it
            condition1 = (current_datetime >= scheduled_reset_datetime_for_today and
                         self.last_reset_check_datetime < scheduled_reset_datetime_for_today)

            # Condition 2: It's a new day and the scheduled reset time has passed today,
            # but we haven't reset yet today (last reset was before today's scheduled time)
            condition2 = (self.last_reset_check_datetime.date() < current_datetime.date() and
                         current_datetime >= scheduled_reset_datetime_for_today)

            if condition1 or condition2:
                print(f"[AppLogic] Daily reset triggered at {current_datetime.strftime('%H:%M:%S')} (scheduled for {self.daily_reset_hour:02d}:{self.daily_reset_minute:02d})")
                self.perform_daily_reset()
                self.ui.update_tracked_apps_display() # Refresh UI to show reset timers
                self.tracker.sync_usage_data(self.current_app_usage) # Immediately synchronize tracker state

            # Update last check time
            self.last_reset_check_datetime = current_datetime

        # This now handles daily reset for blocked state and schedule checks
        self._check_and_block_apps()


        # Sort applications by 'last_used' timestamp in descending order and take the top 10
        sorted_apps = sorted(
            self.current_app_usage.items(),
            key=lambda item: item[1].get("last_used", 0.0), # Use 0.0 as default if 'last_used' is missing
            reverse=True
        )
        # Extract app names and limit to top 10, excluding blocked programs
        all_tracked_apps = [
            app_name for app_name, _ in sorted_apps[:20]  # Get more than 10 to account for filtering
            if app_name not in self._blocked_program_names
        ][:10]  # Limit to top 10 after filtering

        self.ui.update_dropdown(all_tracked_apps)

        # Only update the display if we're not in a cooldown period from a recent timer removal
        # This prevents the monitoring loop from interfering with forced updates
        import time
        current_time = time.time()
        cooldown_active = (hasattr(self.ui, '_last_timer_removal_time') and
                          current_time - self.ui._last_timer_removal_time < 2.0)  # 2 second cooldown for monitoring

        if not cooldown_active:
            self.ui.update_tracked_apps_display()
        else:
            print(f"[DEBUG][MONITOR] Skipping UI update due to recent timer removal cooldown")

        if time.time() - self.last_save_time > 60:
            self.save_usage_data()
            self.last_save_time = time.time()
            # print("Periodically saved usage data.") # Removed debug print

        # Update per-timer usage each loop
        try:
            self._update_timer_usage()
        except Exception as e:
            print(f"[DEBUG][UPDATE] Error updating timer usage: {e}")

        self.ui.after(2000, self.monitor_and_update_loop) # Changed from 3000 to 2000 milliseconds

    def _apply_schedules(self):
        """Applies scheduled time limits to applications."""
        current_datetime = datetime.datetime.now()
        current_time = current_datetime.time()
        current_day = current_datetime.strftime("%A") # e.g., "Monday"

        apps_to_block_now = set()
        apps_to_unblock_now = set()

        for schedule in self.schedules:
            schedule_days = schedule.get("days", [])

            if current_day in schedule_days:
                start_time_obj = datetime.time(schedule.get("start_hour", 0), schedule.get("start_minute", 0))
                end_time_obj = datetime.time(schedule.get("end_hour", 0), schedule.get("end_minute", 0))

                if start_time_obj <= current_time < end_time_obj:
                    # Schedule is active right now
                    for app in schedule.get("apps", []):
                        apps_to_block_now.add(app)
                else:
                    # Schedule is not active, any apps it blocked should be unblocked
                    for app in schedule.get("apps", []):
                        apps_to_unblock_now.add(app)
            else:
                # Schedule is not for today, any apps it blocked should be unblocked
                for app in schedule.get("apps", []):
                    apps_to_unblock_now.add(app)

        # Block applications that need to be blocked
        for app_name in apps_to_block_now:
            if app_name not in self.scheduled_blocked_apps: # Only block if not already blocked by schedule
                self._close_application(app_name)
                self.scheduled_blocked_apps.add(app_name)

        # Unblock applications that need to be unblocked
        for app_name in apps_to_unblock_now:
            if app_name in self.scheduled_blocked_apps: # Only unblock if currently blocked by schedule
                # Make sure no other active schedule is still blocking this app
                still_blocked_by_other_schedule = False
                for other_schedule in self.schedules:
                    other_schedule_days = other_schedule.get("days", [])
                    if current_day in other_schedule_days:
                        start_time_obj = datetime.time(other_schedule.get("start_hour", 0), other_schedule.get("start_minute", 0))
                        end_time_obj = datetime.time(other_schedule.get("end_hour", 0), other_schedule.get("end_minute", 0))
                        if start_time_obj <= current_time < end_time_obj and app_name in other_schedule.get("apps", []):
                            still_blocked_by_other_schedule = True
                            break
                if not still_blocked_by_other_schedule:
                    self.scheduled_blocked_apps.remove(app_name)

    def _hash_password(self, password):
        """Hashes a password using SHA256."""
        if not password: return None
        return hashlib.sha256(password.encode()).hexdigest()

    def _verify_password(self, plain_password, hashed_password):
        """Verifies a plain password against a hashed password."""
        return self._hash_password(plain_password) == hashed_password

    # In logic.py, inside the AppLogic class
    # Delete your old _check_and_block_apps and replace it with this

    def _check_and_block_apps(self):
        """
        Checks for both time limit violations and scheduled blocks.
        Closes applications that violate any rule.
        """
        # Build a single snapshot of processes and window titles to avoid expensive
        # per-timer enumeration that can cause UI stutter.
        process_iter = list(psutil.process_iter(['pid', 'name']))
        running_processes = {p.info.get('name') for p in process_iter if p.info.get('name')}
        pid_to_name = {p.info.get('pid'): p.info.get('name') for p in process_iter if p.info.get('pid') and p.info.get('name')}
        name_to_best_title, foreground_process_name = self._build_window_title_cache(pid_to_name)
        apps_to_close = set()
        newly_blocked_apps = {} # Using a dict to store app name and its formatted limit

        # --- Check for reopened blocked applications and start delay periods ---
        # Check both app-level blocks and timer-level blocks
        blocked_keys = set(self.blocked_for_today.keys())
        app_level_blocked = {k for k in blocked_keys if k.lower().endswith('.exe')}
        timer_level_blocked = {k for k in blocked_keys if k not in app_level_blocked}

        # Find apps that are currently blocked (either by app-level or timer-level blocks)
        currently_blocked_apps = set()
        currently_blocked_apps.update(app_level_blocked)

        # Add apps that have blocked timers
        for timer_id in timer_level_blocked:
            if timer_id in self.timers:
                app_name = self.timers[timer_id]["app"]
                currently_blocked_apps.add(app_name)

        # Find reopened apps (apps that are blocked but weren't running before)
        reopened_apps = currently_blocked_apps.intersection(running_processes) - self._previously_blocked_apps

        for app_name in reopened_apps:
            print(f"[DEBUG][DELAY] ========== Processing reopened app: {app_name} ==========")
            current_window_title = name_to_best_title.get(app_name)
            print(f"[DEBUG][DELAY] Current window title for {app_name}: {current_window_title}")

            # Check if this app should actually be blocked right now (considering keyword filtering)
            should_block_now = self._should_app_be_blocked_now(app_name, current_window_title)

            print(f"[DEBUG][DELAY] Should block {app_name} now: {should_block_now}")
            print(f"[DEBUG][DELAY] Delay manager enabled: {delay_manager.is_enabled()}")

            if should_block_now and delay_manager.is_enabled():
                print(f"[DEBUG][DELAY] Starting delay for {app_name}")
                delay_manager.start_delay_for_app(app_name)
            else:
                print(f"[DEBUG][DELAY] NOT starting delay for {app_name} (should_block_now={should_block_now}, delay_enabled={delay_manager.is_enabled()})")

        # Update the previously blocked apps set
        self._previously_blocked_apps = currently_blocked_apps.intersection(running_processes)

        # --- 1. Check for scheduled blocks ---
        current_dt = datetime.datetime.now()
        current_date_str = current_dt.strftime('%Y-%m-%d')
        current_time_str = current_dt.strftime('%H:%M')

        for schedule in self.schedules:
            if schedule.get('date') == current_date_str:
                if schedule.get('start_time') <= current_time_str < schedule.get('end_time'):
                    for app_name in schedule.get('app_names', []):
                        if app_name in running_processes:
                            apps_to_close.add(app_name)

        # --- 2. Check for time limit blocks (timer-specific configs) ---
        keyword_filter = get_keyword_filter()
        bg_watcher = get_background_watcher()

        for timer_id, timer_data in self.timers.items():
            app = timer_data["app"]
            limit_info = timer_data

            # If this specific timer is already blocked for today
            if self.blocked_for_today.get(timer_id) == datetime.date.today().isoformat():
                if app in running_processes:
                    if self._should_app_be_blocked_now(app, name_to_best_title.get(app)):
                        apps_to_close.add(app)
                continue

            # Determine whether this timer should currently accrue time
            in_background_ok = bg_watcher.should_track_timer_background(timer_id)
            is_running = app in running_processes
            # Use cached window title snapshot (avoids re-enumerating windows per timer)
            current_window_title = name_to_best_title.get(app) if is_running else None
            keywords_ok = keyword_filter.should_track_timer(timer_id, current_window_title)
            in_foreground = True
            if is_running and not in_background_ok:
                # Rely on cached foreground process name; default to True on failure
                try:
                    in_foreground = (foreground_process_name == app)
                except Exception:
                    in_foreground = True

            # Check AFK state if AFK detection is enabled
            user_is_afk = False
            if self.tracker and hasattr(self.tracker, 'is_user_afk'):
                user_is_afk = self.tracker.is_user_afk()

            should_accrue = is_running and keywords_ok and (in_foreground or in_background_ok) and not user_is_afk
            if should_accrue:
                # Accrue time since last loop (approximate by loop interval)
                now_ts = time.time()
                last_update = self.timer_usage.get(timer_id, {}).get("last_update", now_ts)
                elapsed = max(0.0, now_ts - last_update)
                self.timer_usage.setdefault(timer_id, {"total_seconds": 0.0, "last_update": now_ts})
                self.timer_usage[timer_id]["total_seconds"] += elapsed
                self.timer_usage[timer_id]["last_update"] = now_ts
            else:
                # Even if not accruing, update last_update to now
                self.timer_usage.setdefault(timer_id, {"total_seconds": 0.0, "last_update": time.time()})
                self.timer_usage[timer_id]["last_update"] = time.time()

            # Check if usage exceeds limit using per-timer usage
            timer_usage_seconds = self.timer_usage.get(timer_id, {}).get("total_seconds", 0.0)
            usage_offset = float(limit_info.get("usage_offset", 0.0))
            current_usage_towards_limit = timer_usage_seconds - usage_offset
            limit_seconds = limit_info["limit"]
            seconds_until_block = limit_seconds - current_usage_towards_limit
            minutes_until_block = seconds_until_block / 60  # Convert to minutes for notification display

            # Check for notification before blocking (optional, leave unchanged)
            if self.notification_manager and seconds_until_block > 0:
                should_show, notification_time = self.notification_manager.should_show_notification(timer_id, app, minutes_until_block)
                if should_show:
                    self.notification_manager.show_notification(timer_id, app, minutes_until_block, notification_time)

            if current_usage_towards_limit >= limit_seconds:
                # Block the app for the rest of the day
                # Mark this TIMER as blocked (not the entire app), so sibling timers can continue
                self.blocked_for_today[timer_id] = datetime.date.today().isoformat()
                self.save_blocked_state()

                # If the app is running, add it to the list to be closed
                if app in running_processes:
                    apps_to_close.add(app)

                # Prepare the notification message, but don't show it yet
                limit_formatted = format_time_display(limit_seconds)
                newly_blocked_apps[app] = limit_formatted

        # --- 3. Close all apps identified for blocking (respecting delay periods) ---
        for app_name in apps_to_close:
            print(f"[DEBUG][BLOCK] ========== Attempting to close app: {app_name} ==========")

            # Check if app is in delay period - if so, don't close it
            is_in_delay = delay_manager.is_app_in_delay(app_name)
            print(f"[DEBUG][BLOCK] App {app_name} is in delay: {is_in_delay}")

            if is_in_delay:
                print(f"[DEBUG][BLOCK] App {app_name} is in delay period, skipping closure")

                # Get current window title during delay for debugging
                try:
                    current_title = self._get_current_window_title_for_app(app_name)
                    print(f"[DEBUG][BLOCK] Current window title during delay for {app_name}: {current_title}")
                except Exception as e:
                    print(f"[DEBUG][BLOCK] Error getting window title for {app_name}: {e}")

                continue

            print(f"[DEBUG][BLOCK] App {app_name} is NOT in delay, proceeding to close")
            print(f"[DEBUG][BLOCK] About to call _close_application for {app_name}")

            # Get current window title before closing for debugging
            try:
                current_title = self._get_current_window_title_for_app(app_name)
                print(f"[DEBUG][BLOCK] Current window title before closing {app_name}: {current_title}")
            except Exception as e:
                print(f"[DEBUG][BLOCK] Error getting window title for {app_name}: {e}")

            self._close_application(app_name)
            print(f"[DEBUG][BLOCK] ========== Finished closing {app_name} ==========")
            
        # --- 4. Now, show notifications for the apps that were just closed ---
        for app_name, limit_formatted in newly_blocked_apps.items():
            # Schedule the messagebox to appear after a short delay, ensuring the app is closed first
            self.ui.after(100, 
                          lambda app=app_name, limit=limit_formatted: messagebox.showwarning(
                              self.translator.translate("app_blocked_title", default="Application Blocked"),
                              self.translator.translate("app_blocked_message", app_name=app, limit=limit)
                          ))

    def _update_timer_usage(self):
        """Compatibility stub: accrual handled in _check_and_block_apps. Kept for debug and future use."""
        pass

    def _build_window_title_cache(self, pid_to_name):
        """
        Enumerate top-level windows once and build a mapping from process name to a
        representative "best" window title. Also returns the current foreground
        process name. This dramatically reduces the overhead of per-timer window
        enumeration and process lookups.

        Args:
            pid_to_name (dict[int, str]): Mapping of PID to process name built once per loop.

        Returns:
            tuple(dict[str, str], str | None): (name_to_best_title, foreground_process_name)
        """
        try:
            import win32gui
            import win32process

            name_to_titles = {}
            try:
                foreground_hwnd = win32gui.GetForegroundWindow()
                _, fg_pid = win32process.GetWindowThreadProcessId(foreground_hwnd)
                foreground_process_name = pid_to_name.get(fg_pid)
            except Exception:
                foreground_hwnd = None
                foreground_process_name = None

            def enum_windows_callback(hwnd, _):
                try:
                    if not win32gui.IsWindowVisible(hwnd):
                        return
                    title = win32gui.GetWindowText(hwnd)
                    if not title:
                        return
                    _, pid = win32process.GetWindowThreadProcessId(hwnd)
                    proc_name = pid_to_name.get(pid)
                    if not proc_name:
                        return
                    name_to_titles.setdefault(proc_name, []).append((title, hwnd))
                except Exception:
                    # Ignore windows we can't query
                    return

            win32gui.EnumWindows(enum_windows_callback, None)

            # Choose a best title per process name
            generic_titles = [
                "Microsoft Edge", "Edge", "New Tab", "New tab",
                "Restore pages", "Restore tabs", "Continue where you left off",
                "Choose what to open", "Startup", "Settings", "Extensions"
            ]

            name_to_best_title = {}
            for proc_name, titles in name_to_titles.items():
                chosen = None
                # Prefer the foreground window if it belongs to this process
                if foreground_hwnd is not None:
                    for t, hwnd in titles:
                        if hwnd == foreground_hwnd:
                            chosen = t
                            break
                if not chosen:
                    # Prefer longer, non-generic titles
                    for t, _ in sorted(titles, key=lambda x: len(x[0]), reverse=True):
                        t_stripped = t.strip()
                        if len(t_stripped) > 10 and not any(g.lower() in t_stripped.lower() for g in generic_titles):
                            chosen = t
                            break
                if not chosen and titles:
                    # Fallback: the longest title
                    chosen = max(titles, key=lambda x: len(x[0]))[0]
                if chosen:
                    name_to_best_title[proc_name] = chosen

            return name_to_best_title, foreground_process_name
        except Exception:
            # On any failure, return empty cache and no foreground name
            return {}, None
    
    def _get_current_window_title_for_app(self, app_name):
        """
        Get the current window title for a specific running application.
        Now returns the most relevant window title when multiple windows exist.

        Args:
            app_name: Name of the application

        Returns:
            str: Window title if found, None otherwise
        """
        try:
            import win32gui
            import win32process

            def enum_windows_callback(hwnd, result):
                try:
                    _, pid = win32process.GetWindowThreadProcessId(hwnd)
                    process = psutil.Process(pid)
                    if process.name() == app_name:
                        window_title = win32gui.GetWindowText(hwnd)
                        if window_title and win32gui.IsWindowVisible(hwnd):  # Only visible windows
                            result.append((window_title, hwnd))
                except (psutil.NoSuchProcess, psutil.AccessDenied):
                    pass

            window_info = []
            win32gui.EnumWindows(enum_windows_callback, window_info)

            if not window_info:
                return None

            # If only one window, return its title
            if len(window_info) == 1:
                return window_info[0][0]

            # Multiple windows - find the most relevant one
            # Priority 1: Foreground window (active window)
            try:
                foreground_hwnd = win32gui.GetForegroundWindow()
                for title, hwnd in window_info:
                    if hwnd == foreground_hwnd:
                        return title
            except:
                pass

            # Priority 2: Window with the longest title (likely main content window)
            # This helps avoid system dialogs and find actual browser tabs
            window_info.sort(key=lambda x: len(x[0]), reverse=True)

            # Filter out generic/system titles that are likely not content windows
            generic_titles = [
                "Microsoft Edge", "Edge", "New Tab", "New tab",
                "Restore pages", "Restore tabs", "Continue where you left off",
                "Choose what to open", "Startup", "Settings", "Extensions"
            ]

            for title, hwnd in window_info:
                # Skip very short titles and generic system titles
                if len(title.strip()) > 10:  # Minimum reasonable title length
                    title_lower = title.lower()
                    if not any(generic.lower() in title_lower for generic in generic_titles):
                        return title

            # If all titles are generic or short, return the longest one anyway
            return window_info[0][0]

        except Exception as e:
            print(f"Warning: Error getting window title for {app_name}: {e}")
            return None

    def add_schedule(self, app_names, date, start_time, end_time, is_recurring=False, 
                    repeat_everyday=False, repeat_days=None, recurring_group_id=None):
        """Adds a new schedule rule with a unique ID. Handles both single and recurring events."""
        if is_recurring:
            # Handle recurring events
            self._add_recurring_schedule(app_names, date, start_time, end_time, 
                                       repeat_everyday, repeat_days, recurring_group_id)
        else:
            # Handle single event
            new_schedule = {
                "id": str(uuid.uuid4()),
                "app_names": app_names,
                "date": date,
                "start_time": start_time,
                "end_time": end_time,
                "is_recurring": False
            }
            self.schedules.append(new_schedule)
            self.save_schedules()
            print(f"Schedule for {', '.join(app_names)} on {date} added.")
    
    def _add_recurring_schedule(self, app_names, date, start_time, end_time, 
                              repeat_everyday, repeat_days, existing_group_id=None):
        """Adds recurring schedule events."""
        from datetime import datetime, timedelta
        
        # Generate a unique group ID for this recurring series if not provided
        group_id = existing_group_id if existing_group_id else str(uuid.uuid4())
        
        # Parse the initial date
        initial_date = datetime.strptime(date, "%Y-%m-%d").date()
        
        # Generate schedules for the next 365 days (1 year)
        current_date = initial_date
        end_date = initial_date + timedelta(days=365)
        
        schedules_added = 0
        while current_date <= end_date:
            day_of_week = current_date.weekday()  # Monday=0, Sunday=6
            
            # Check if this day should have a recurring event
            should_add = False
            if repeat_everyday:
                should_add = True
            elif repeat_days and day_of_week in repeat_days:
                should_add = True
            
            if should_add:
                new_schedule = {
                    "id": str(uuid.uuid4()),
                    "app_names": app_names,
                    "date": current_date.strftime("%Y-%m-%d"),
                    "start_time": start_time,
                    "end_time": end_time,
                    "is_recurring": True,
                    "repeat_everyday": repeat_everyday,
                    "repeat_days": repeat_days,
                    "recurring_group_id": group_id
                }
                self.schedules.append(new_schedule)
                schedules_added += 1
            
            current_date += timedelta(days=1)
        
        self.save_schedules()
        period_desc = "every day" if repeat_everyday else f"on selected days"
        print(f"Recurring schedule for {', '.join(app_names)} {period_desc} added ({schedules_added} instances).")

    def update_schedule(self, schedule_id, updated_data):
        """Updates an existing schedule rule identified by its ID."""
        for i, schedule in enumerate(self.schedules):
            if schedule.get("id") == schedule_id:
                # If this is becoming a recurring event or updating a recurring event
                if updated_data.get("is_recurring", False):
                    # Get the original schedule to preserve some data
                    original_schedule = self.schedules[i]
                    
                    # If it was already recurring, remove all instances of the old recurring group
                    if original_schedule.get("is_recurring") and original_schedule.get("recurring_group_id"):
                        self._remove_all_recurring_schedules(original_schedule["recurring_group_id"])
                    else:
                        # Remove the single instance
                        self.schedules.remove(original_schedule)
                    
                    # Add the new recurring schedule
                    self._add_recurring_schedule(
                        updated_data["app_names"],
                        updated_data["date"], 
                        updated_data["start_time"],
                        updated_data["end_time"],
                        updated_data.get("repeat_everyday", False),
                        updated_data.get("repeat_days", []),
                        updated_data.get("recurring_group_id")  # Use existing group ID if available
                    )
                else:
                    # Regular single event update
                    self.schedules[i].update(updated_data)
                    self.schedules[i]["id"] = schedule_id
                    self.save_schedules()
                print(f"Schedule {schedule_id} updated.")
                return
        print(f"Warning: Schedule with ID {schedule_id} not found for update.")

    def remove_schedule(self, schedule_id):
        """Removes a schedule rule by its unique ID."""
        schedule_found = False
        for schedule in self.schedules:
            if schedule.get("id") == schedule_id:
                self.schedules.remove(schedule)
                schedule_found = True
                break
        if schedule_found:
            self.save_schedules()
            print(f"Schedule {schedule_id} removed.")
        else:
            print(f"Warning: Schedule with ID {schedule_id} not found for removal.")

    def remove_single_recurring_schedule(self, schedule_id):
        """Removes a single instance of a recurring schedule."""
        self.remove_schedule(schedule_id)  # Use existing method

    def remove_all_recurring_schedules(self, recurring_group_id):
        """Removes all instances of a recurring schedule group."""
        self._remove_all_recurring_schedules(recurring_group_id)
        self.save_schedules()

    def _remove_all_recurring_schedules(self, recurring_group_id):
        """Helper method to remove all schedules with the given recurring_group_id."""
        schedules_removed = 0
        self.schedules = [s for s in self.schedules if s.get("recurring_group_id") != recurring_group_id]
        print(f"All recurring schedules with group ID {recurring_group_id} removed.")


    def save_schedules(self):
        """Saves the current list of schedules to the encrypted settings file."""
        # Load existing settings
        all_settings = self.get_all_settings()
        
        # Update schedules
        all_settings["schedules"] = self.schedules
        
        # Always save with default encryption for normal app operation
        if self.secure_settings.save_settings(all_settings, None):
            # Clear cache since settings were updated
            self._cached_settings = None

    def load_schedules(self):
        """Loads schedules from the encrypted settings file."""
        all_settings = self.get_all_settings()
        return all_settings.get("schedules", [])

    def _close_application(self, app_name):
        for process in psutil.process_iter(['name']):
            try:
                if process.name() == app_name:
                    process.terminate()
                    # print(f"Terminated {app_name} (PID: {process.pid})") # Removed debug print
            except (psutil.NoSuchProcess, psutil.AccessDenied, psutil.ZombieProcess):
                pass

    def save_timers(self):
        """Saves timers to the encrypted settings file."""
        # Load existing settings to preserve other settings
        all_settings = self.get_all_settings()

        # Update only the timers section
        all_settings["timers"] = self.timers

        # Always save with default encryption for normal app operation
        if self.secure_settings.save_settings(all_settings, None):
            # Clear cache since settings were updated
            self._cached_settings = None

    def load_timers(self):
        """Loads timers from the encrypted settings file, migrating from old blocked_apps format if needed."""
        all_settings = self.get_all_settings()
        loaded_timers = all_settings.get("timers", {})

        # If no timers but old blocked_apps exist, migrate them
        if not loaded_timers:
            old_blocked_apps = all_settings.get("blocked_apps", {})
            if old_blocked_apps:
                print("Migrating old blocked_apps format to new timers format...")
                import uuid
                migrated_timers = {}

                for app_name, limit_info in old_blocked_apps.items():
                    if isinstance(limit_info, dict) and "limit" in limit_info and "usage_offset" in limit_info:
                        timer_data = limit_info.copy()
                    else: # Old format: just the limit (int)
                        timer_data = {"limit": limit_info, "usage_offset": 0.0}

                    timer_data.update({
                        "id": str(uuid.uuid4()),
                        "app": app_name,
                        "name": f"{app_name} Timer"
                    })
                    migrated_timers[timer_data["id"]] = timer_data

                # Save migrated timers
                all_settings["timers"] = migrated_timers
                all_settings.pop("blocked_apps", None)  # Remove old format
                if self.secure_settings.save_settings(all_settings, None):
                    print("Migration completed successfully")
                    self._cached_settings = None

                return migrated_timers

        return loaded_timers

    def load_blocked_apps(self):
        """Loads blocked apps from the encrypted settings file for backward compatibility."""
        # This method is kept for any legacy code that might still reference it
        all_settings = self.get_all_settings()
        loaded_data = all_settings.get("blocked_apps", {})
        processed_blocked_apps = {}

        for app_name, limit_info in loaded_data.items():
            if isinstance(limit_info, dict) and "limit" in limit_info and "usage_offset" in limit_info:
                processed_blocked_apps[app_name] = limit_info
            else: # Old format: just the limit (int)
                processed_blocked_apps[app_name] = {"limit": limit_info, "usage_offset": 0.0}

        return processed_blocked_apps

    def save_blocked_state(self):
        with open(BLOCKED_STATE_FILE, "w") as f:
            json.dump(self.blocked_for_today, f)

    def load_blocked_state(self):
        if not os.path.exists(BLOCKED_STATE_FILE): return {}
        try:
            with open(BLOCKED_STATE_FILE, "r") as f:
                return json.load(f)
        except json.JSONDecodeError:
            return {}

    def save_usage_data(self):
        # Use self.current_app_usage which is the comprehensive and up-to-date data
        data_to_save = {
            'last_usage_save_timestamp': datetime.datetime.now().isoformat(),
            'usage': self.current_app_usage, # Save the AppLogic's comprehensive usage data
            'timer_usage': self.timer_usage   # Save per-timer usage data
        }
        with open(USAGE_DATA_FILE, "w") as f:
            json.dump(data_to_save, f, indent=4) # Added indent for readability

    def load_usage_data(self):
        if not os.path.exists(USAGE_DATA_FILE):
            return {}
        try:
            with open(USAGE_DATA_FILE, "r") as f:
                data = json.load(f)
                loaded_usage = data.get('usage', {})
                loaded_timer_usage = data.get('timer_usage', {})  # Load timer usage data

                # ... (the part that processes old vs new format remains the same) ...
                processed_usage = {}
                for app_name, usage_info in loaded_usage.items():
                    if isinstance(usage_info, dict):
                        processed_usage[app_name] = usage_info
                    else: # Old format
                        processed_usage[app_name] = {"total_seconds": usage_info, "last_used": 0.0}

                if not self.daily_reset_enabled:
                    # Load timer usage data even if no daily reset
                    self._load_timer_usage_data(loaded_timer_usage, False)
                    return processed_usage

                last_usage_save_timestamp_str = data.get('last_usage_save_timestamp')
                if not last_usage_save_timestamp_str:
                    # If no timestamp, reset everything to be safe
                    for app_name in processed_usage:
                        processed_usage[app_name]['total_seconds'] = 0.0
                    self._load_timer_usage_data({}, True)  # Reset timer usage too
                    return processed_usage

                current_datetime = datetime.datetime.now()
                last_usage_save_dt = datetime.datetime.fromisoformat(last_usage_save_timestamp_str)
                scheduled_reset_datetime_today = current_datetime.replace(hour=self.daily_reset_hour, minute=self.daily_reset_minute, second=0, microsecond=0)

                needs_reset = False
                # Determine if a reset is needed based on the scheduled reset time
                # Case 1: Reset time is on the same calendar day as last save
                if scheduled_reset_datetime_today.date() == last_usage_save_dt.date():
                    if current_datetime >= scheduled_reset_datetime_today and last_usage_save_dt < scheduled_reset_datetime_today:
                        needs_reset = True
                # Case 2: Reset time is on a subsequent calendar day - only reset if we've passed the scheduled time today
                elif scheduled_reset_datetime_today.date() > last_usage_save_dt.date():
                    if current_datetime >= scheduled_reset_datetime_today:
                        needs_reset = True
                    # NOTE: Removed the problematic condition that was causing resets at midnight
                    # The old condition would reset at startup even before the scheduled time


                if needs_reset:
                    print("[AppLogic] Reset needed on startup.")
                    # Reset the loaded data directly
                    for app_name in processed_usage:
                        processed_usage[app_name]['total_seconds'] = 0.0
                        # Also reset usage_offset for all timers for this app
                        for timer_data in self.timers.values():
                            if timer_data["app"] == app_name:
                                timer_data["usage_offset"] = 0.0
                    # Clear the blocked state file since a reset has occurred
                    self.blocked_for_today.clear()
                    self.save_blocked_state()
                    # Reset timer usage data
                    self._load_timer_usage_data(loaded_timer_usage, True)
                else:
                    # Load timer usage data normally
                    self._load_timer_usage_data(loaded_timer_usage, False)

                return processed_usage

        except (json.JSONDecodeError, AttributeError, ValueError) as e:
            print(f"Error loading usage data: {e}. Returning empty.")
            return {}

    def _load_timer_usage_data(self, loaded_timer_usage, needs_reset=False):
        """Helper method to load timer usage data with proper reset handling."""
        now_ts = time.time()

        # Initialize timer_usage for all existing timers
        for timer_id, timer_data in self.timers.items():
            if timer_id in loaded_timer_usage and not needs_reset:
                # Use saved timer usage data
                saved_data = loaded_timer_usage[timer_id]
                if isinstance(saved_data, dict) and 'total_seconds' in saved_data:
                    self.timer_usage[timer_id] = {
                        "total_seconds": float(saved_data['total_seconds']),
                        "last_update": saved_data.get('last_update', now_ts)
                    }
                else:
                    # Old format - just total_seconds as number
                    self.timer_usage[timer_id] = {
                        "total_seconds": float(saved_data) if isinstance(saved_data, (int, float)) else 0.0,
                        "last_update": now_ts
                    }
            else:
                # Initialize with default values (new timer or reset needed)
                self.timer_usage[timer_id] = {
                    "total_seconds": 0.0,
                    "last_update": now_ts
                }

        print(f"[DEBUG][LOAD] Loaded timer_usage for {len(self.timer_usage)} timers, reset={needs_reset}")

    def get_all_tracked_apps(self):
        """Returns a list of all application names that have been tracked or have timers set."""
        timer_apps = set(timer_data["app"] for timer_data in self.timers.values())
        all_apps = set(self.current_app_usage.keys()) | timer_apps

        # Filter out programs that should never be blocked (including the Activity Blocker itself)
        filtered_apps = all_apps - self._blocked_program_names

        return sorted(list(filtered_apps))
    
    def _add_activity_to_persistent_log(self, activity_message):
        """Adds an activity entry to the persistent log storage."""
        timestamp = datetime.datetime.now()
        activity_entry = {
            'timestamp': timestamp,
            'message': activity_message,
            'time_str': timestamp.strftime("%H:%M:%S"),
            'date_str': timestamp.strftime("%Y-%m-%d")
        }
        self.activity_log_entries.append(activity_entry)
        self.activity_count += 1
        
        # Keep only the last 1000 entries to prevent memory issues
        if len(self.activity_log_entries) > 1000:
            self.activity_log_entries = self.activity_log_entries[-1000:]
    
    def get_activity_log_entries(self):
        """Returns all stored activity log entries."""
        return self.activity_log_entries.copy()
    
    def get_activity_count(self):
        """Returns the total number of activities logged."""
        return self.activity_count
    
    def clear_activity_log(self):
        """Clears all stored activity log entries."""
        self.activity_log_entries.clear()
        self.activity_count = 0

    def _should_app_be_blocked_now(self, app_name: str, current_window_title: str) -> bool:
        """
        Determine if an app should be blocked right now, considering keyword filtering.

        Args:
            app_name: Name of the application
            current_window_title: Current window title of the app

        Returns:
            bool: True if the app should be blocked, False if it should be allowed
        """
        print(f"[DEBUG][DELAY] ========== _should_app_be_blocked_now called ==========")
        print(f"[DEBUG][DELAY] App: {app_name}")
        print(f"[DEBUG][DELAY] Window title: {current_window_title}")

        keyword_filter = get_keyword_filter()

        # Find all blocked timers for this app
        blocked_keys = set(self.blocked_for_today.keys())
        print(f"[DEBUG][DELAY] All blocked keys: {blocked_keys}")

        timer_level_blocked = {k for k in blocked_keys if k not in {k for k in blocked_keys if k.lower().endswith('.exe')}}
        print(f"[DEBUG][DELAY] Timer-level blocked: {timer_level_blocked}")

        blocked_timers_for_app = []
        for timer_id in timer_level_blocked:
            if timer_id in self.timers and self.timers[timer_id]["app"] == app_name:
                blocked_timers_for_app.append(timer_id)

        print(f"[DEBUG][DELAY] Blocked timers for {app_name}: {blocked_timers_for_app}")

        if not blocked_timers_for_app:
            print(f"[DEBUG][DELAY] No blocked timers for {app_name}, returning False")
            return False

        # Check if any blocked timer should actually block the app right now
        for timer_id in blocked_timers_for_app:
            print(f"[DEBUG][DELAY] Checking timer: {timer_id}")

            timer_config = keyword_filter.get_timer_keywords(timer_id)
            print(f"[DEBUG][DELAY] Timer config: {timer_config}")

            reverse_keywords = timer_config.get("reverse_keywords", False)
            block_mode = timer_config.get("block_mode", "full_app")
            keywords = timer_config.get("keywords", [])

            print(f"[DEBUG][DELAY] Timer {timer_id} - reverse_keywords: {reverse_keywords}, block_mode: {block_mode}")
            print(f"[DEBUG][DELAY] Timer {timer_id} - keywords: {keywords}")

            # Check if current window matches allowed keywords FIRST
            if current_window_title and keywords:
                should_track = keyword_filter.should_track_timer(timer_id, current_window_title)
                print(f"[DEBUG][DELAY] Timer {timer_id} - should_track: {should_track} (window: {current_window_title})")

                if reverse_keywords:
                    print(f"[DEBUG][DELAY] Timer {timer_id} - REVERSE MODE")
                    # In reverse mode: keywords = ALLOWED content
                    # should_track = True means timer runs when we are NOT in allowed content
                    # So if should_track = True, we're in BAD content → should block
                    # If should_track = False, we're in GOOD content → should NOT block
                    if should_track:
                        print(f"[DEBUG][DELAY] Timer {timer_id} - REVERSE: should_track=True means in BAD content → BLOCK")
                        return True  # Block because we're not in allowed content
                    else:
                        print(f"[DEBUG][DELAY] Timer {timer_id} - REVERSE: should_track=False means in GOOD content → DON'T BLOCK")
                        continue  # Don't block because we're in allowed content
                else:
                    print(f"[DEBUG][DELAY] Timer {timer_id} - NORMAL MODE")
                    # In normal mode: keywords = RESTRICTED content
                    # should_track = True means timer runs when we are in RESTRICTED content
                    # So if should_track = True, we're in BAD content → should block
                    # If should_track = False, we're in GOOD content → should NOT block
                    if should_track:
                        print(f"[DEBUG][DELAY] Timer {timer_id} - NORMAL: should_track=True means in BAD content → BLOCK")
                        return True  # Block because we're in restricted content
                    else:
                        print(f"[DEBUG][DELAY] Timer {timer_id} - NORMAL: should_track=False means in GOOD content → DON'T BLOCK")
                        continue  # Don't block because we're not in restricted content
            else:
                print(f"[DEBUG][DELAY] Timer {timer_id} - no window title or no keywords provided")

                # If there's no window title but we have keywords configured, we should be cautious
                if keywords:
                    print(f"[DEBUG][DELAY] Timer {timer_id} - has keywords but no window title available")
                    print(f"[DEBUG][DELAY] Timer {timer_id} - app just opened, giving user time to navigate to allowed chat")
                    # App just opened and we have keywords configured - give user time to navigate to allowed chat
                    return True  # Start delay to allow user to navigate to allowed chat
                else:
                    # If this timer blocks the entire app completely AND has no keywords, then block it
                    if keyword_filter.should_block_timer_completely(timer_id):
                        print(f"[DEBUG][DELAY] Timer {timer_id} blocks completely with no keywords, returning True")
                        return True
                    else:
                        print(f"[DEBUG][DELAY] Timer {timer_id} - continuing to check other timers")
                        continue

        print(f"[DEBUG][DELAY] All blocked timers allow the current window, returning False")
        return False
