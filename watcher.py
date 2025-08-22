# watcher.py (Corrected with real-time session tracking)

import time
import sys
import threading
from collections import defaultdict

try:
    import pygetwindow
    import psutil
    from pynput import mouse, keyboard
    # Add imports for win32 libraries
    import win32gui
    import win32process
except ImportError:
    print("Error: Required libraries not found.")
    print("Please run: pip install pygetwindow pynput psutil pywin32")
    sys.exit(1)

# --- Configuration ---
PULSE_TIME_SECONDS = 2.0
AFK_TIMEOUT_SECONDS = 60.0


class ActivityTracker:
    """
    A simple, local activity tracker designed to run in the background.
    """

    def __init__(self):
        self.app_times = defaultdict(lambda: defaultdict(float))
        self.current_app_name = None
        self.current_window_title = None
        self.current_start_time = None
        self.last_input_time = time.time()
        self.is_afk = False
        self.lock = threading.Lock()  # To safely access data from multiple threads

        self.mouse_listener = mouse.Listener(on_move=self._on_input, on_click=self._on_input, on_scroll=self._on_input)
        self.keyboard_listener = keyboard.Listener(on_press=self._on_input)

        self.running = False

    def _on_input(self, *args):
        """Callback for input events to update the last input time."""
        self.last_input_time = time.time()
        if self.is_afk:
            print("\n--- User is back! Resuming tracking. ---\n")
            self.is_afk = False
            self.current_start_time = time.time()

    def _update_time_spent(self):
        """Calculates and updates the time spent on the current window."""
        if self.current_start_time and not self.is_afk and self.current_app_name:
            duration = time.time() - self.current_start_time
            with self.lock:
                self.app_times[self.current_app_name][self.current_window_title] += duration

    def _get_active_window_info(self):
        """
        Gets the process name and title of the currently active window.
        Returns (app_name, window_title).
        """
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
        return None, None

    def get_usage_data(self):
        """
        Safely returns a summary of application usage in seconds.
        This version INCLUDES the time from the current, active session.
        """
        with self.lock:
            # Create a deep copy of historical data to work with
            app_times_copy = {app: titles.copy() for app, titles in self.app_times.items()}

            # Capture current session details for a consistent snapshot
            active_app = self.current_app_name
            start_time = self.current_start_time
            afk_status = self.is_afk

        # --- Calculate total historical usage ---
        usage_summary = defaultdict(float)
        for app, titles in app_times_copy.items():
            usage_summary[app] = sum(titles.values())

        # --- CRITICAL FIX: Add the duration of the CURRENT active session ---
        if active_app and start_time and not afk_status:
            current_duration = time.time() - start_time
            usage_summary[active_app] += current_duration

        return usage_summary

    def _tracker_loop(self):
        """The main loop for the tracker, runs in a separate thread."""
        self.running = True
        while self.running:
            if time.time() - self.last_input_time > AFK_TIMEOUT_SECONDS:
                if not self.is_afk:
                    print("\n--- User is AFK. Pausing timer. ---")
                    self._update_time_spent()
                    self.is_afk = True

            if not self.is_afk:
                app_name, window_title = self._get_active_window_info()

                if app_name != self.current_app_name or window_title != self.current_window_title:
                    self._update_time_spent()

                    self.current_app_name = app_name
                    self.current_window_title = window_title
                    self.current_start_time = time.time()

                    if app_name:
                        print(f"Switched to: [App: {app_name}] - [Title: {window_title}]")

            time.sleep(PULSE_TIME_SECONDS)
        self._update_time_spent()

    def start(self):
        """Starts the tracker in a background thread."""
        print("Starting activity tracker in the background...")
        self.mouse_listener.start()
        self.keyboard_listener.start()
        self.thread = threading.Thread(target=self._tracker_loop, daemon=True)
        self.thread.start()

    def stop(self):
        """Stops the tracker."""
        print("Stopping activity tracker...")
        self.running = False
        self.mouse_listener.stop()
        self.keyboard_listener.stop()
        if self.thread:
            self.thread.join()
        print("Tracker stopped.")