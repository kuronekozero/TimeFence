# FILE: logic.py
import datetime
import json
import os
import psutil
import time
from tkinter import messagebox

from watcher import ActivityTracker

SETTINGS_FILE = "settings.json"
BLOCKED_STATE_FILE = "blocked_state.json"
USAGE_DATA_FILE = "usage_data.json"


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

        self.blocked_apps = self.load_blocked_apps()
        self.current_app_usage = self.load_usage_data()
        self.blocked_for_today = self.load_blocked_state()

        self.tracker = ActivityTracker(initial_data=self.current_app_usage)

        self.last_save_time = time.time()

    def start_tracker(self):
        """Starts the activity tracker and the main monitoring loop."""
        self.tracker.start()
        self.monitor_and_update_loop()

    def stop_tracker(self):
        """Stops the activity tracker and saves final data when the application is closed."""
        print("Saving final usage data before closing...")
        self.save_usage_data()
        self.tracker.stop()

    def set_limit(self, app_name, limit_str, keep_usage):  # ✨ New parameter
        """Validates and sets a time limit for a given application."""
        if not app_name:
            messagebox.showerror("Error", "Please select an application first.")
            return
        if not limit_str.isdigit() or int(limit_str) <= 0:
            messagebox.showerror("Error", "Please enter a valid positive number for the time limit.")
            return

        # ✨ New logic to reset usage if the checkbox was unchecked
        if not keep_usage:
            print(f"Resetting usage time for {app_name}.")
            self.tracker.reset_usage_for_app(app_name)
            # Also update the local copy that the UI reads from immediately
            if app_name in self.current_app_usage:
                self.current_app_usage[app_name] = 0

        limit = int(limit_str)
        self.blocked_apps[app_name] = limit
        self.save_blocked_apps()
        self.ui.update_tracked_apps_display()  # Tell the UI to refresh
        messagebox.showinfo("Success", f"Limit for {app_name} set to {limit} minutes.")

    def remove_limit(self, app_name):
        """Removes the time limit for a given application."""
        if messagebox.askyesno("Confirm Removal", f"Are you sure you want to remove the limit for {app_name}?"):
            if app_name in self.blocked_apps:
                del self.blocked_apps[app_name]
                self.save_blocked_apps()
                if app_name in self.blocked_for_today:
                    del self.blocked_for_today[app_name]
                    self.save_blocked_state()
                self.ui.update_tracked_apps_display()
                messagebox.showinfo("Removed", f"Limit for {app_name} removed.")

    def monitor_and_update_loop(self):
        """
        The main application loop. Fetches data, updates UI, and checks for blocking.
        """
        self.current_app_usage = self.tracker.get_usage_data()

        all_tracked_apps = sorted(self.current_app_usage.keys())
        self.ui.update_dropdown(all_tracked_apps)

        self.ui.update_tracked_apps_display()

        self._check_and_block_apps()

        if time.time() - self.last_save_time > 60:
            self.save_usage_data()
            self.last_save_time = time.time()
            print("Periodically saved usage data.")

        self.ui.after(3000, self.monitor_and_update_loop)

    def _check_and_block_apps(self):
        current_date = datetime.date.today().isoformat()

        apps_to_unblock = [app for app, block_date in self.blocked_for_today.items() if block_date != current_date]
        if apps_to_unblock:
            for app in apps_to_unblock:
                del self.blocked_for_today[app]
            self.save_blocked_state()

        running_processes = {p.name() for p in psutil.process_iter(['name'])}

        for app, limit in self.blocked_apps.items():
            if self.blocked_for_today.get(app) == current_date:
                if app in running_processes:
                    self._close_application(app)
                continue

            current_usage_seconds = self.current_app_usage.get(app, 0)
            if (current_usage_seconds / 60) > limit:
                print(f"Usage for {app} ({current_usage_seconds / 60:.1f} min) exceeds limit ({limit} min). Blocking.")
                self._close_application(app)
                self.blocked_for_today[app] = current_date
                self.save_blocked_state()
                messagebox.showwarning("Application Blocked",
                                       f"{app} has been blocked for exceeding its time limit of {limit} minutes.")

    def _close_application(self, app_name):
        for process in psutil.process_iter(['name']):
            try:
                if process.name() == app_name:
                    process.terminate()
                    print(f"Terminated {app_name} (PID: {process.pid})")
            except (psutil.NoSuchProcess, psutil.AccessDenied, psutil.ZombieProcess):
                pass

    def save_blocked_apps(self):
        with open(SETTINGS_FILE, "w") as f:
            json.dump(self.blocked_apps, f)

    def load_blocked_apps(self):
        if not os.path.exists(SETTINGS_FILE): return {}
        try:
            with open(SETTINGS_FILE, "r") as f:
                return json.load(f)
        except json.JSONDecodeError:
            return {}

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
        latest_usage = self.tracker.get_usage_data()
        data_to_save = {
            'date': datetime.date.today().isoformat(),
            'usage': latest_usage
        }
        with open(USAGE_DATA_FILE, "w") as f:
            json.dump(data_to_save, f)

    def load_usage_data(self):
        if not os.path.exists(USAGE_DATA_FILE):
            return {}
        try:
            with open(USAGE_DATA_FILE, "r") as f:
                data = json.load(f)
                if data.get('date') == datetime.date.today().isoformat():
                    return data.get('usage', {})
                else:
                    print("New day detected. Resetting usage timers.")
                    return {}
        except (json.JSONDecodeError, AttributeError):
            return {}