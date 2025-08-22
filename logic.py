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
        self.activities_ui_instance = None # New attribute to hold reference to ActivitiesUI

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

        limit = int(limit_str)
        current_total_usage = self.current_app_usage.get(app_name, {}).get("total_seconds", 0.0)

        if keep_usage:
            usage_offset = 0.0 # All historical usage counts towards the new limit
        else:
            # Only new usage from this point forward counts towards the limit
            usage_offset = current_total_usage

        self.blocked_apps[app_name] = {"limit": limit, "usage_offset": usage_offset}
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

        # Get latest activity for the Activities UI
        latest_activity = self.tracker.get_last_detailed_activity()
        if latest_activity and self.activities_ui_instance:
            self.activities_ui_instance.add_activity_entry(latest_activity)
        # I will also implement a direct call to activities_ui_instance.add_activity_entry from UI.py in the future
        # For now, this is a placeholder.

        # Sort applications by 'last_used' timestamp in descending order and take the top 10
        sorted_apps = sorted(
            self.current_app_usage.items(),
            key=lambda item: item[1].get("last_used", 0.0), # Use 0.0 as default if 'last_used' is missing
            reverse=True
        )
        # Extract app names and limit to top 10
        all_tracked_apps = [app_name for app_name, _ in sorted_apps[:10]]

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

        for app, limit_info in self.blocked_apps.items():
            limit = limit_info["limit"]
            usage_offset = limit_info["usage_offset"]

            if self.blocked_for_today.get(app) == current_date:
                if app in running_processes:
                    self._close_application(app)
                continue

            total_app_usage_seconds = self.current_app_usage.get(app, {}).get("total_seconds", 0)
            current_usage_towards_limit = total_app_usage_seconds - usage_offset

            if (current_usage_towards_limit / 60) > limit:
                print(f"Usage for {app} ({current_usage_towards_limit / 60:.1f} min) exceeds limit ({limit} min). Blocking.")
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
            json.dump(self.blocked_apps, f, indent=4)

    def load_blocked_apps(self):
        if not os.path.exists(SETTINGS_FILE): return {}
        try:
            with open(SETTINGS_FILE, "r") as f:
                loaded_data = json.load(f)
                processed_blocked_apps = {}
                for app_name, limit_info in loaded_data.items():
                    if isinstance(limit_info, dict) and "limit" in limit_info and "usage_offset" in limit_info:
                        processed_blocked_apps[app_name] = limit_info
                    else: # Old format: just the limit (int)
                        processed_blocked_apps[app_name] = {"limit": limit_info, "usage_offset": 0.0}
                return processed_blocked_apps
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
            'usage': latest_usage # latest_usage is already in the new dict format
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

                processed_usage = {}
                for app_name, usage_info in loaded_usage.items():
                    if isinstance(usage_info, dict):
                        processed_usage[app_name] = usage_info
                    else: # Old format
                        processed_usage[app_name] = {"total_seconds": usage_info, "last_used": 0.0}

                if data.get('date') == datetime.date.today().isoformat():
                    return processed_usage
                else:
                    print("New day detected. Resetting usage timers and last_used timestamps.")
                    # When resetting for a new day, all total_seconds and last_used should be 0.0
                    # We need to ensure that the structure is maintained for all known apps
                    reset_usage = {app: {"total_seconds": 0.0, "last_used": 0.0}
                                   for app in processed_usage.keys()}
                    return reset_usage
        except (json.JSONDecodeError, AttributeError):
            return {} # Return empty on error, ensuring consistent data structure