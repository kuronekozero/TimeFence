# FILE: watcher.py
import time
import sys
import threading
from collections import defaultdict

try:
    import win32gui
    import win32process
    import win32api
    import psutil
    from pynput import mouse, keyboard
except ImportError:
    print("Error: Required libraries not found.")
    print("Please run: pip install pywin32 psutil pynput")
    sys.exit(1)

# --- Configuration ---
PULSE_TIME_SECONDS = 2.0
# AFK_TIMEOUT_SECONDS = 60.0 # This will now be configurable


class ActivityTracker:
    """
    A simple, local activity tracker designed to run in the background.
    """

    def __init__(self, initial_data=None, afk_enabled=True, afk_timeout=60.0):
        self.app_times = defaultdict(lambda: {"total_seconds": 0.0, "last_used": 0.0})
        if initial_data:
            for app_name, usage_data in initial_data.items():
                # Handle both old (float) and new (dict) formats during initialization for compatibility
                if isinstance(usage_data, dict):
                    self.app_times[app_name] = usage_data
                else: # Old format: just total seconds
                    self.app_times[app_name]["total_seconds"] = usage_data

        self.current_app_name = None
        self.current_start_time = None
        self.last_input_time = time.time()
        self.is_afk = False
        self.lock = threading.Lock()
        self.current_window_title = None # New attribute to store the current window title
        
        # Background tracking
        self.background_apps = {}  # Track running background apps and their start times
        self.last_background_update = time.time()

        # AFK Settings
        self.afk_enabled = afk_enabled
        self.afk_timeout = float(afk_timeout)

        self.mouse_listener = mouse.Listener(on_move=self._on_input, on_click=self._on_input, on_scroll=self._on_input)
        self.keyboard_listener = keyboard.Listener(on_press=self._on_input)
        self.running = False

        # Enhanced keyboard detection for non-English layouts
        # This can be disabled in settings if needed
        self.use_enhanced_keyboard_detection = True
        self.last_keyboard_check_time = time.time()
        self.keyboard_check_interval = 0.1  # Check keyboard state every 100ms
        self.enhanced_detection_fallback_used = False

    def _check_keyboard_activity(self):
        """
        Enhanced keyboard activity detection using Windows API.
        This method works with any keyboard layout by checking ALL possible key states.
        """
        if not self.use_enhanced_keyboard_detection:
            return False

        try:
            # Check ALL possible virtual key codes (0x01 to 0xFE)
            # This ensures we detect ANY key press regardless of keyboard layout
            for vk in range(0x01, 0xFF):
                try:
                    # GetAsyncKeyState returns negative if key is currently pressed
                    if win32api.GetAsyncKeyState(vk) & 0x8000:
                        # Reset fallback flag if we successfully detect activity
                        if self.enhanced_detection_fallback_used:
                            self.enhanced_detection_fallback_used = False
                            print("✓ Enhanced keyboard detection restored")
                        return True
                except:
                    # Skip invalid virtual key codes
                    continue

            return False
        except Exception as e:
            # If Windows API fails, log warning but don't spam console
            if not self.enhanced_detection_fallback_used:
                print(f"Warning: Enhanced keyboard detection failed, using fallback: {e}")
                self.enhanced_detection_fallback_used = True
            return False

    def _on_input(self, *args):
        self.last_input_time = time.time()
        # Always reset is_afk to False on input, regardless of afk_enabled state
        if self.is_afk:
            print("\n--- User is back! Resuming tracking. ---\n")
            self.is_afk = False
            self.current_start_time = time.time()

    def _update_time_spent(self):
        if self.current_start_time and not self.is_afk and self.current_app_name:
            duration = time.time() - self.current_start_time
            
            # Check if we should track time for this app based on keyword filtering
            should_track = self._should_track_time_for_current_app()
            
            if should_track:
                with self.lock:
                    self.app_times[self.current_app_name]["total_seconds"] += duration
                    self.app_times[self.current_app_name]["last_used"] = time.time()
            
            self.current_start_time = time.time()
    
    def _should_track_time_for_current_app(self):
        """
        Determine if time should be tracked for the current app based on keyword filtering.
        
        Returns:
            bool: True if time should be tracked, False otherwise
        """
        if not self.current_app_name:
            return False
        
        try:
            # Import here to avoid circular dependency
            from keyword_filter import get_keyword_filter
            keyword_filter = get_keyword_filter()
            
            # Check if this app should be tracked based on keywords (foreground app)
            return keyword_filter.should_track_app(self.current_app_name, self.current_window_title)
            
        except Exception as e:
            # If there's any error with keyword filtering, default to tracking
            print(f"Warning: Error in keyword filtering: {e}")
            return True
    
    def _get_running_processes(self):
        """
        Get all currently running processes.
        
        Returns:
            set: Set of process names
        """
        try:
            return {p.name() for p in psutil.process_iter(['name'])}
        except Exception as e:
            print(f"Warning: Error getting running processes: {e}")
            return set()
    
    def _update_background_tracking(self):
        """
        Update background tracking for all running applications.
        """
        if self.is_afk:
            return  # Don't track background apps when AFK
        
        try:
            # Import here to avoid circular dependency
            from background_watcher import get_background_watcher
            from keyword_filter import get_keyword_filter
            
            background_watcher = get_background_watcher()
            keyword_filter = get_keyword_filter()
            
            current_time = time.time()
            duration_since_last_update = current_time - self.last_background_update
            
            # Get currently running processes
            running_processes = self._get_running_processes()
            
            # Update tracking for background apps
            for app_name in running_processes:
                # Skip the current foreground app (it's tracked separately)
                if app_name == self.current_app_name:
                    continue
                
                # Check if this app should be tracked in background
                should_track_background = background_watcher.should_track_background(app_name)
                
                if should_track_background:
                    # Check if keyword filtering allows tracking
                    keyword_config = keyword_filter.get_app_keywords(app_name)

                    should_track = True  # Default to tracking for background

                    if keyword_config.get('enabled', False) and keyword_config.get('keywords', []):
                        # Keywords are configured for this app - we need to check if they match
                        # Get the current window title for this background app
                        current_window_title = self._get_window_title_for_app(app_name)

                        if current_window_title:
                            # Check if keywords match the window title
                            should_track = keyword_filter.should_track_app(app_name, current_window_title)
                        else:
                            # No window title found - don't track
                            should_track = False

                    if should_track:
                        with self.lock:
                            # Add the duration since last update to this app's time
                            self.app_times[app_name]["total_seconds"] += duration_since_last_update
                            self.app_times[app_name]["last_used"] = current_time
            
            # Remove apps that are no longer running from background tracking
            self.background_apps = {app: start_time for app, start_time in self.background_apps.items() 
                                  if app in running_processes}
            
            self.last_background_update = current_time
            
        except Exception as e:
            print(f"Warning: Error in background tracking: {e}")
            self.last_background_update = time.time()

    def update_afk_settings(self, settings):
        """Updates AFK settings dynamically."""
        with self.lock:
            self.afk_enabled = settings.get("afk_enabled", True)
            self.afk_timeout = float(settings.get("afk_timeout", 60))
            # If AFK is disabled, ensure we are not stuck in an AFK state
            if not self.afk_enabled:
                self.is_afk = False
                # Also, if we're no longer AFK, resume tracking immediately
                self.current_start_time = time.time()
            # print(f"[ActivityTracker] AFK settings updated: Enabled={self.afk_enabled}, Timeout={self.afk_timeout}s") # Removed debug print

    def configure_keyboard_detection(self, use_enhanced=True, check_interval=0.1):
        """
        Configure keyboard detection settings.

        Args:
            use_enhanced (bool): Whether to use enhanced detection for non-English layouts
            check_interval (float): How often to check keyboard state (seconds)
        """
        with self.lock:
            self.use_enhanced_keyboard_detection = use_enhanced
            self.keyboard_check_interval = max(0.05, min(check_interval, 1.0))  # Clamp between 50ms and 1s
            print(f"[ActivityTracker] Keyboard detection configured: Enhanced={use_enhanced}, Interval={self.keyboard_check_interval}s")

    def sync_usage_data(self, new_usage_data):
        """Synchronizes the tracker's internal app_times with external usage data.
        Resets current_start_time if the active app's usage was reset to 0.
        """
        with self.lock:
            self.app_times.clear() # Clear existing data
            for app_name, usage_data in new_usage_data.items():
                self.app_times[app_name] = usage_data.copy()

            # If the currently active app's usage was reset, reset its start time in the tracker
            if self.current_app_name and self.current_app_name in self.app_times and \
               self.app_times[self.current_app_name]["total_seconds"] == 0.0:
                self.current_start_time = time.time()
            
            # Reset background tracking timestamp to sync with new data
            self.last_background_update = time.time()

    def _get_active_window_info(self):
        try:
            hwnd = win32gui.GetForegroundWindow()
            if hwnd:
                _, pid = win32process.GetWindowThreadProcessId(hwnd)
                process = psutil.Process(pid)
                app_name = process.name()
                window_title = win32gui.GetWindowText(hwnd)
                return app_name, window_title
        except (psutil.NoSuchProcess, psutil.AccessDenied, win32gui.error):
            pass
        return None, None # Return None for both if no active window or error

    def _get_window_title_for_app(self, app_name):
        """
        Get the current window title for a specific running application.
        Similar to the method in logic.py, but adapted for watcher.py.

        Args:
            app_name: Name of the application

        Returns:
            str: Window title if found, None otherwise
        """
        try:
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
                "Choose what to open", "Startup", "Settings", "Extensions",
                "About", "Help", "Properties", "Options"
            ]

            for title, hwnd in window_info:
                # Skip very short titles and generic system titles
                if len(title.strip()) > 5:  # Minimum reasonable title length
                    title_lower = title.lower()
                    if not any(generic.lower() in title_lower for generic in generic_titles):
                        return title

            # If all titles are generic or short, return the longest one anyway
            return window_info[0][0] if window_info else None

        except Exception as e:
            print(f"Warning: Error getting window title for {app_name}: {e}")
            return None

    def get_usage_data(self):
        # Update background tracking before returning data
        self._update_background_tracking()
        
        with self.lock:
            usage_summary = {app: data.copy() for app, data in self.app_times.items()}

        if self.current_app_name and self.current_start_time and not self.is_afk:
            current_duration = time.time() - self.current_start_time
            
            # IMPORTANT: Check keyword filtering before adding current session time
            should_track_current = self._should_track_time_for_current_app()
            
            if should_track_current:
                # Ensure the current app's data is also up-to-date
                if self.current_app_name not in usage_summary:
                    usage_summary[self.current_app_name] = {"total_seconds": 0.0, "last_used": 0.0}
                
                usage_summary[self.current_app_name]["total_seconds"] += current_duration
                usage_summary[self.current_app_name]["last_used"] = time.time() # Update last used for active app

        return usage_summary

    # ✨ NEW: Method to reset usage for a single app
    def reset_usage_for_app(self, app_name):
        """Safely resets the usage time for a specific application to zero."""
        with self.lock:
            if app_name in self.app_times:
                self.app_times[app_name]["total_seconds"] = 0.0
                # We might want to keep last_used or reset it depending on desired behavior
                # For now, let's keep it as is, or set to 0.0 if a full reset is implied
                # self.app_times[app_name]["last_used"] = 0.0 # Option to reset last_used as well
                # If the app being reset is the currently active one, reset its start time too
                if app_name == self.current_app_name:
                    self.current_start_time = time.time()

    def _tracker_loop(self):
        self.running = True
        # Keep track of the last reported activity string to avoid redundant UI updates
        self.last_activity_report = ""

        while self.running:
            current_time = time.time()

            # Enhanced keyboard activity detection for non-English layouts
            if self.use_enhanced_keyboard_detection and (current_time - self.last_keyboard_check_time > self.keyboard_check_interval):
                if self._check_keyboard_activity():
                    self.last_input_time = current_time
                    # Reset AFK state if user was AFK
                    if self.is_afk:
                        print("\n--- User is back! Resuming tracking (enhanced detection). ---\n")
                        self.is_afk = False
                        self.current_start_time = current_time
                self.last_keyboard_check_time = current_time

            if self.afk_enabled and (current_time - self.last_input_time > self.afk_timeout):
                if not self.is_afk:
                    print("\n--- User is AFK. Pausing timer. ---")
                    self._update_time_spent()
                    self.is_afk = True

            if not self.is_afk:
                app_name, window_title = self._get_active_window_info()

                # Check if either the app name or the window title has changed
                if app_name != self.current_app_name or window_title != self.current_window_title:
                    self._update_time_spent()
                    self.current_app_name = app_name
                    self.current_window_title = window_title # Update the current window title
                    self.current_start_time = current_time

                    activity_message = ""
                    if app_name and window_title:
                        activity_message = f"Switched to: [App: {app_name}] [Title: {window_title}]"
                    elif app_name:
                        activity_message = f"Switched to: [App: {app_name}]"

                    # Only update if the activity message is new and not empty
                    if activity_message and activity_message != self.last_activity_report:
                        self.last_activity_report = activity_message
                        self._last_detailed_activity = activity_message

                # Update background tracking
                self._update_background_tracking()

            time.sleep(PULSE_TIME_SECONDS)

        self._update_time_spent()

    def get_last_detailed_activity(self):
        # Return the last detailed activity message and clear it
        activity = getattr(self, '_last_detailed_activity', "")
        return activity

    def start(self):
        print("Starting activity tracker in the background...")
        # Initial load of AFK settings
        # from logic import AppLogic # Import here to avoid circular dependency
        # app_logic_instance = AppLogic(None) # Create a dummy instance to get settings, not ideal but works for now
        # afk_settings = app_logic_instance.get_afk_settings()
        # self.update_afk_settings(afk_settings)

        self.mouse_listener.start()
        self.keyboard_listener.start()
        self.thread = threading.Thread(target=self._tracker_loop, daemon=True)
        self.thread.start()

    def is_user_afk(self):
        """Check if the user is currently AFK."""
        return self.is_afk

    def stop(self):
        print("Stopping activity tracker...")
        self.running = False
        self.mouse_listener.stop()
        self.keyboard_listener.stop()
        if self.thread and self.thread.is_alive():
            self.thread.join()
        print("Tracker stopped.")