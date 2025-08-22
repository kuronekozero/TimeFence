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
        self.app_times = defaultdict(float)
        if initial_data:
            self.app_times.update(initial_data)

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
                self.app_times[self.current_app_name] += duration
            self.current_start_time = time.time()

    def _get_active_window_info(self):
        try:
            hwnd = win32gui.GetForegroundWindow()
            if hwnd:
                _, pid = win32process.GetWindowThreadProcessId(hwnd)
                process = psutil.Process(pid)
                return process.name()
        except (psutil.NoSuchProcess, psutil.AccessDenied, win3trib.error):
            pass
        return None

    def get_usage_data(self):
        with self.lock:
            usage_summary = self.app_times.copy()

        if self.current_app_name and self.current_start_time and not self.is_afk:
            current_duration = time.time() - self.current_start_time
            usage_summary[self.current_app_name] += current_duration

        return usage_summary

    # ✨ NEW: Method to reset usage for a single app
    def reset_usage_for_app(self, app_name):
        """Safely resets the usage time for a specific application to zero."""
        with self.lock:
            if app_name in self.app_times:
                self.app_times[app_name] = 0.0
                # If the app being reset is the currently active one, reset its start time too
                if app_name == self.current_app_name:
                    self.current_start_time = time.time()

    def _tracker_loop(self):
        self.running = True
        while self.running:
            if time.time() - self.last_input_time > AFK_TIMEOUT_SECONDS:
                if not self.is_afk:
                    print("\n--- User is AFK. Pausing timer. ---")
                    self._update_time_spent()
                    self.is_afk = True

            if not self.is_afk:
                app_name = self._get_active_window_info()

                if app_name != self.current_app_name:
                    self._update_time_spent()
                    self.current_app_name = app_name
                    self.current_start_time = time.time()

                    if app_name:
                        print(f"Switched to: [App: {app_name}]")

            time.sleep(PULSE_TIME_SECONDS)

        self._update_time_spent()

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