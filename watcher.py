# FILE: watcher.py
import time
import sys
import threading
from collections import defaultdict

try:
    import win32gui
    import win32process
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

        # AFK Settings
        self.afk_enabled = afk_enabled
        self.afk_timeout = float(afk_timeout)

        self.mouse_listener = mouse.Listener(on_move=self._on_input, on_click=self._on_input, on_scroll=self._on_input)
        self.keyboard_listener = keyboard.Listener(on_press=self._on_input)
        self.running = False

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
            
            # Check if this app should be tracked based on keywords
            return keyword_filter.should_track_app(self.current_app_name, self.current_window_title)
            
        except Exception as e:
            # If there's any error with keyword filtering, default to tracking
            print(f"Warning: Error in keyword filtering: {e}")
            return True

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

    def get_usage_data(self):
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
            if self.afk_enabled and (time.time() - self.last_input_time > self.afk_timeout):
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
                    self.current_start_time = time.time()

                    activity_message = ""
                    if app_name and window_title:
                        activity_message = f"Switched to: [App: {app_name}] [Title: {window_title}]"
                    elif app_name:
                        activity_message = f"Switched to: [App: {app_name}]"

                    # Only update if the activity message is new and not empty
                    if activity_message and activity_message != self.last_activity_report:
                        self.last_activity_report = activity_message
                        self._last_detailed_activity = activity_message
            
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

    def stop(self):
        print("Stopping activity tracker...")
        self.running = False
        self.mouse_listener.stop()
        self.keyboard_listener.stop()
        if self.thread and self.thread.is_alive():
            self.thread.join()
        print("Tracker stopped.")