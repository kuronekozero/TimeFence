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
AFK_TIMEOUT_SECONDS = 60.0


class ActivityTracker:
    """
    A simple, local activity tracker designed to run in the background.
    """

    def __init__(self, initial_data=None):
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

        self.mouse_listener = mouse.Listener(on_move=self._on_input, on_click=self._on_input, on_scroll=self._on_input)
        self.keyboard_listener = keyboard.Listener(on_press=self._on_input)
        self.running = False

    def _on_input(self, *args):
        self.last_input_time = time.time()
        if self.is_afk:
            print("\n--- User is back! Resuming tracking. ---\n")
            self.is_afk = False
            self.current_start_time = time.time()

    def _update_time_spent(self):
        if self.current_start_time and not self.is_afk and self.current_app_name:
            duration = time.time() - self.current_start_time
            with self.lock:
                self.app_times[self.current_app_name]["total_seconds"] += duration
                self.app_times[self.current_app_name]["last_used"] = time.time()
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
            if time.time() - self.last_input_time > AFK_TIMEOUT_SECONDS:
                if not self.is_afk:
                    print("\n--- User is AFK. Pausing timer. ---")
                    self._update_time_spent()
                    self.is_afk = True

            if not self.is_afk:
                app_name, window_title = self._get_active_window_info()
                
                if app_name != self.current_app_name:
                    self._update_time_spent()
                    self.current_app_name = app_name
                    self.current_start_time = time.time()

                    activity_message = ""
                    if app_name and window_title:
                        activity_message = f"Switched to: [App: {app_name}] [Title: {window_title}]"
                    elif app_name:
                        activity_message = f"Switched to: [App: {app_name}]"
                    
                    if activity_message and activity_message != self.last_activity_report:
                        print(activity_message)
                        self.last_activity_report = activity_message
                        # This activity_message will be returned by get_last_activity for logic.py
                        # I will add a new attribute to store this for retrieval by logic.py
                        self._last_detailed_activity = activity_message
                        
            time.sleep(PULSE_TIME_SECONDS)

        self._update_time_spent()

    def get_last_detailed_activity(self):
        # Return the last detailed activity message and clear it
        activity = getattr(self, '_last_detailed_activity', "")
        self._last_detailed_activity = "" # Clear after retrieval
        return activity

    def start(self):
        print("Starting activity tracker in the background...")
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