# FILE: UI.py
import os
import sys
import customtkinter as ctk
import tkinter as tk
from tkinter import filedialog
import datetime
from tkinter import messagebox # Added for password dialog

from logic import AppLogic
from statistics_ui import StatisticsUI
from settings_ui import SettingsUI
from activities_ui import ActivitiesUI
from settings_ui import PasswordInputDialog # Import PasswordInputDialog directly
from scheduler import SchedulerUI # Import SchedulerUI directly

# --- Style Constants ---
# 🎨 Color Palette
BG_MAIN = "#1E1E1E"
BG_PANEL = "#2C2C2C"
ACCENT_TEAL = "#00BFA6"
ACCENT_TEAL_HOVER = "#00A794"
ACCENT_RED = "#D32F2F"
ACCENT_RED_HOVER = "#B71C1C"

TEXT_HEAD = "#FFFFFF"
TEXT_BODY = "#EAEAEA"
TEXT_SECONDARY = "#A0A0A0"


class App(ctk.CTk):
    """
    The main application window, redesigned for a modern, minimalistic feel.
    The UI is built with a dark theme, clean lines, and a single accent color.
    """

    def __init__(self):
        super().__init__(fg_color=BG_MAIN)
        self.title("Activity Blocker")
        self.geometry("850x700")  # Increased height slightly for the new checkbox

        # --- Initialize App Logic ---
        self.logic = AppLogic(self)

        # --- UI State ---
        self.selected_app_name = None
        self.tracked_app_list = ["Last detected apps"]

        self.tracked_app_widgets = {}

        # --- Define Fonts ---
        self.font_head = ctk.CTkFont(size=20, weight="bold")
        self.font_body_bold = ctk.CTkFont(size=14, weight="bold")
        self.font_body = ctk.CTkFont(size=14)
        self.font_small = ctk.CTkFont(size=12)

        # --- Build the UI ---
        self._configure_grid()
        self._create_main_layout()

        # --- Start Tracker ---
        self.logic.start_tracker()
        self.protocol("WM_DELETE_WINDOW", self.on_closing)

    def _configure_grid(self):
        """Configure the root window's grid layout."""
        self.grid_columnconfigure(1, weight=1)
        self.grid_rowconfigure(0, weight=1)

    def _create_main_layout(self):
        """Creates the main containers for the UI: sidebar and content area."""
        # --- Sidebar ---
        sidebar_frame = ctk.CTkFrame(self, width=200, fg_color=BG_PANEL, corner_radius=0)
        sidebar_frame.grid(row=0, column=0, sticky="nsw")
        sidebar_frame.grid_rowconfigure(6, weight=1) # Row 5 will expand, pushing content to top

        logo_label = ctk.CTkLabel(sidebar_frame, text="Activity\nBlocker",
                                  font=self.font_head, text_color=TEXT_HEAD)
        logo_label.grid(row=0, column=0, padx=20, pady=20)

        # Dashboard Button (row 1)
        dashboard_button = ctk.CTkButton(sidebar_frame, text="Dashboard",
                                        command=self.show_dashboard_view,
                                        font=ctk.CTkFont(size=16, weight="bold"), # Larger font
                                        fg_color=BG_MAIN,  # Solid background
                                        border_width=2, border_color=ACCENT_TEAL, # Border for button look
                                        hover_color=ACCENT_TEAL_HOVER,
                                        text_color=TEXT_BODY, anchor="w")
        dashboard_button.grid(row=1, column=0, sticky="ew", pady=10, padx=20)

        # Statistics Button (row 2)
        stats_button = ctk.CTkButton(sidebar_frame, text="Statistics",
                                     command=self.show_statistics_view,
                                     font=ctk.CTkFont(size=16, weight="bold"), # Larger font
                                     fg_color=BG_MAIN, # Solid background
                                     border_width=2, border_color=ACCENT_TEAL, # Border for button look
                                     hover_color=ACCENT_TEAL_HOVER,
                                     text_color=TEXT_BODY, anchor="w")
        stats_button.grid(row=2, column=0, sticky="ew", pady=10, padx=20)

        # Settings Button (row 3)
        settings_button = ctk.CTkButton(sidebar_frame, text="Settings",
                                        command=self.show_settings_view,
                                        font=ctk.CTkFont(size=16, weight="bold"), # Larger font
                                        fg_color=BG_MAIN, # Solid background
                                        border_width=2, border_color=ACCENT_TEAL, # Border for button look
                                        hover_color=ACCENT_TEAL_HOVER,
                                        text_color=TEXT_BODY, anchor="w")
        settings_button.grid(row=3, column=0, sticky="ew", pady=10, padx=20)

        # Activities Button (row 4)
        activities_button = ctk.CTkButton(sidebar_frame, text="Activities",
                                          command=self.show_activities_view,
                                          font=ctk.CTkFont(size=16, weight="bold"),
                                          fg_color=BG_MAIN,
                                          border_width=2, border_color=ACCENT_TEAL,
                                          hover_color=ACCENT_TEAL_HOVER,
                                          text_color=TEXT_BODY, anchor="w")
        activities_button.grid(row=4, column=0, sticky="ew", pady=10, padx=20)

        # Scheduler Button (New)
        scheduler_button = ctk.CTkButton(sidebar_frame, text="Scheduler",
                                         command=self.show_scheduler_view,
                                         font=ctk.CTkFont(size=16, weight="bold"),
                                         fg_color=BG_MAIN,
                                         border_width=2, border_color=ACCENT_TEAL,
                                         hover_color=ACCENT_TEAL_HOVER,
                                         text_color=TEXT_BODY, anchor="w")
        scheduler_button.grid(row=5, column=0, sticky="ew", pady=10, padx=20)

        # --- Main Content Frame ---
        self.main_content_frame = ctk.CTkFrame(self, fg_color="transparent")
        self.main_content_frame.grid(row=0, column=1, sticky="nsew", padx=20, pady=20)
        self.main_content_frame.grid_columnconfigure(0, weight=1)
        self.main_content_frame.grid_rowconfigure(0, weight=1) # Only one row for content

        self.current_view = None
        self.show_dashboard_view() # Show dashboard by default

    def _create_dashboard_view(self):
        """Creates the original control and display panels."""
        dashboard_frame = ctk.CTkFrame(self.main_content_frame, fg_color="transparent")
        dashboard_frame.grid(row=0, column=0, sticky="nsew")
        dashboard_frame.grid_columnconfigure(0, weight=1)
        dashboard_frame.grid_rowconfigure(1, weight=1)

        self._create_control_panel(dashboard_frame)
        self._create_display_panel(dashboard_frame)
        return dashboard_frame

    def _clear_main_content(self):
        """Clears all widgets from the main content frame, handling unsaved settings if present."""
        if hasattr(self, '_settings_content_frame') and self._settings_content_frame.winfo_exists():
            if self._settings_content_frame.has_unsaved_changes():
                result = self._settings_content_frame.show_unsaved_changes_dialog()
                if result == "save":
                    self._settings_content_frame._save_settings()
                elif result == "return":
                    return False # Prevent changing view
                # If "discard", do nothing and proceed to clear
        
        if self.current_view: # Only forget if a view is currently displayed
            for widget in self.main_content_frame.winfo_children():
                widget.destroy() # Destroy widgets instead of forgetting to properly clean up
        return True # Allow changing view

    def show_dashboard_view(self):
        if not self._clear_main_content():
            return # User chose to return to settings
        # Create the dashboard view if it doesn't exist, or re-use it
        if not hasattr(self, '_dashboard_content_frame') or not self._dashboard_content_frame.winfo_exists():
            self._dashboard_content_frame = self._create_dashboard_view()
        self.current_view = self._dashboard_content_frame
        self.current_view.grid(row=0, column=0, sticky="nsew")
        # Also re-initialise the tracked_app_widgets when dashboard is shown
        self.tracked_app_widgets = {}
        self.update_tracked_apps_display() # Force an update of the dashboard display

    def show_statistics_view(self):
        if not self._clear_main_content():
            return # User chose to return to settings
        # Create the statistics view if it doesn't exist, or re-use it
        if not hasattr(self, '_statistics_content_frame') or not self._statistics_content_frame.winfo_exists():
            self._statistics_content_frame = StatisticsUI(self.main_content_frame, fg_color="transparent")
        self.current_view = self._statistics_content_frame
        self.current_view.grid(row=0, column=0, sticky="nsew")

    def show_activities_view(self):
        if not self._clear_main_content():
            return # User chose to return to settings
        # Create the activities view if it doesn't exist, or re-use it
        if not hasattr(self, '_activities_content_frame') or not self._activities_content_frame.winfo_exists():
            self._activities_content_frame = ActivitiesUI(self.main_content_frame, fg_color="transparent")
            self.logic.activities_ui_instance = self._activities_content_frame # Pass instance to logic
        self.current_view = self._activities_content_frame
        self.current_view.grid(row=0, column=0, sticky="nsew")

    def show_settings_view(self):
        # Check if password protection for settings is enabled
        if self.logic.settings_password_enabled:
            # If password_enabled is True, and hashed_password exists, prompt for password
            if self.logic.hashed_password:
                dialog = PasswordInputDialog(self, title="Settings Password", prompt="Enter password to access settings:")
                entered_password = dialog.get_input()

                if not self.logic._verify_password(entered_password, self.logic.hashed_password):
                    messagebox.showerror("Authentication Failed", "Incorrect password. Access denied.")
                    return
            else:
                messagebox.showwarning("Security Warning", "Please set a main password first to protect settings.")
                return

        if not self._clear_main_content():
            return # User chose to return to settings
        # Create the settings view if it doesn't exist, or re-use it
        if not hasattr(self, '_settings_content_frame') or not self._settings_content_frame.winfo_exists():
            self._settings_content_frame = SettingsUI(self.main_content_frame, app_logic=self.logic)
        self.current_view = self._settings_content_frame
        self.current_view.grid(row=0, column=0, sticky="nsew")

    def show_scheduler_view(self):
        if not self._clear_main_content():
            return # User chose to return to settings
        # Create the scheduler view if it doesn't exist, or re-use it
        if not hasattr(self, '_scheduler_content_frame') or not self._scheduler_content_frame.winfo_exists():
            self._scheduler_content_frame = SchedulerUI(self.main_content_frame, app_logic=self.logic)
        self.current_view = self._scheduler_content_frame
        self.current_view.grid(row=0, column=0, sticky="nsew")

    def add_activity_entry(self, activity_message: str):
        # This method is called by logic.py to update the ActivitiesUI
        if hasattr(self, '_activities_content_frame') and self._activities_content_frame:
            self._activities_content_frame.add_activity_entry(activity_message)

    def _create_control_panel(self, parent):
        """Creates the top 'card' for selecting apps and setting limits."""
        control_frame = ctk.CTkFrame(parent, fg_color=BG_PANEL, corner_radius=12)
        control_frame.grid(row=0, column=0, sticky="ew", pady=(0, 20))
        control_frame.grid_columnconfigure((0, 1), weight=1)

        # --- App Selection Column ---
        selection_label = ctk.CTkLabel(control_frame, text="SELECT APPLICATION", font=self.font_small,
                                       text_color=TEXT_SECONDARY)
        selection_label.grid(row=0, column=0, padx=20, pady=(10, 5), sticky="w")

        self.tracked_app_dropdown = ctk.CTkOptionMenu(
            control_frame,
            values=self.tracked_app_list,
            command=self.select_app_from_dropdown,
            font=self.font_body,
            fg_color=BG_MAIN,
            button_color=ACCENT_TEAL,
            button_hover_color=ACCENT_TEAL_HOVER,
            dropdown_fg_color=BG_PANEL,
            dropdown_hover_color=BG_MAIN,
            corner_radius=8
        )
        self.tracked_app_dropdown.grid(row=1, column=0, padx=20, pady=5, sticky="ew")

        app_select_button = ctk.CTkButton(
            control_frame, text="Browse for .exe",
            command=self.browse_for_app,
            font=self.font_body_bold,
            fg_color="transparent",
            border_width=2,
            border_color=ACCENT_TEAL,
            hover_color=ACCENT_TEAL_HOVER,
            corner_radius=8
        )
        app_select_button.grid(row=2, column=0, padx=20, pady=5, sticky="ew")

        # --- Time Limit Column ---
        limit_label = ctk.CTkLabel(control_frame, text="SET TIME LIMIT (MINUTES)", font=self.font_small,
                                   text_color=TEXT_SECONDARY)
        limit_label.grid(row=0, column=1, padx=20, pady=(10, 5), sticky="w")

        self.limit_entry = ctk.CTkEntry(
            control_frame,
            placeholder_text="e.g., 60",
            font=self.font_body,
            fg_color=BG_MAIN,
            border_width=0,
            corner_radius=8
        )
        self.limit_entry.grid(row=1, column=1, padx=20, pady=5, sticky="ew")

        add_button = ctk.CTkButton(
            control_frame, text="Set Limit",
            command=self.handle_set_limit_button,
            font=self.font_body_bold,
            fg_color=ACCENT_TEAL,
            hover_color=ACCENT_TEAL_HOVER,
            corner_radius=8
        )
        add_button.grid(row=2, column=1, padx=20, pady=5, sticky="ew")

        # --- Selected App Display & New Checkbox ---
        self.selected_app_label = ctk.CTkLabel(control_frame, text="Selected: None", font=self.font_small,
                                               text_color=TEXT_SECONDARY, anchor="w")
        self.selected_app_label.grid(row=3, column=0, columnspan=2, padx=20, pady=(10, 0), sticky="ew")

        # ✨ NEW: Checkbox to control usage reset
        self.keep_usage_checkbox = ctk.CTkCheckBox(
            control_frame,
            text="Include previous usage time in new timer",
            font=self.font_small,
            text_color=TEXT_SECONDARY,
            checkbox_height=18,
            checkbox_width=18,
            border_width=2,
            fg_color=ACCENT_TEAL,
            hover_color=ACCENT_TEAL_HOVER
        )
        self.keep_usage_checkbox.grid(row=4, column=0, columnspan=2, padx=20, pady=10, sticky="w")
        self.keep_usage_checkbox.select()  # Checked by default

    def _create_display_panel(self, parent):
        """Creates the scrollable frame for displaying tracked applications."""
        self.tracked_apps_frame = ctk.CTkScrollableFrame(
            parent,
            label_text="TRACKED APPLICATIONS",
            label_font=self.font_small,
            label_text_color=TEXT_SECONDARY,
            fg_color=BG_PANEL,
            corner_radius=12
        )
        self.tracked_apps_frame.grid(row=1, column=0, sticky="nsew")
        self.tracked_apps_frame.grid_columnconfigure(0, weight=1)

        self.empty_label = ctk.CTkLabel(self.tracked_apps_frame, text="No application limits set yet.",
                                        text_color=TEXT_SECONDARY)

        self.update_tracked_apps_display()

    def on_closing(self):
        """Handles application closing, checking for unsaved settings."""
        if hasattr(self, '_settings_content_frame') and self._settings_content_frame.winfo_exists():
            if self._settings_content_frame.has_unsaved_changes():
                result = self._settings_content_frame.show_unsaved_changes_dialog()
                if result == "save":
                    self._settings_content_frame._save_settings()
                elif result == "return":
                    # User chose to return, so don't close the app
                    return
                # If "discard", proceed to close without saving

        self.logic.stop_tracker()
        self.destroy()

    def handle_set_limit_button(self):
        """Called when the 'Set Limit' button is clicked. Now passes the checkbox state."""
        keep_usage = bool(self.keep_usage_checkbox.get())
        self.logic.set_limit(self.selected_app_name, self.limit_entry.get(), keep_usage)
        self._update_selection_ui(self.selected_app_name)

    def browse_for_app(self):
        filepath = filedialog.askopenfilename(
            title="Select an Application",
            filetypes=(("Executable files", "*.exe"), ("All files", "*.*"))
        )
        if filepath:
            app_name = os.path.basename(filepath)
            self._update_selection_ui(app_name)

    def select_app_from_dropdown(self, app_name: str):
        if app_name and "No tracked apps" not in app_name:
            self._update_selection_ui(app_name)

    def _update_selection_ui(self, app_name: str):
        if not app_name:
            return

        self.selected_app_name = app_name
        self.selected_app_label.configure(text=f"Selected: {self.selected_app_name}")

        self.limit_entry.delete(0, tk.END)
        if self.selected_app_name in self.logic.blocked_apps:
            # Retrieve the limit from the dictionary structure
            limit_info = self.logic.blocked_apps.get(self.selected_app_name, {"limit": 0})
            self.limit_entry.insert(0, str(limit_info["limit"]))

    def update_dropdown(self, all_tracked_apps):
        # Only update the dropdown if the dashboard view is currently active and the dropdown widget exists
        if not hasattr(self, '_dashboard_content_frame') or \
           self.current_view is not self._dashboard_content_frame or \
           not hasattr(self, 'tracked_app_dropdown') or \
           not self.tracked_app_dropdown.winfo_exists():
            return

        if all_tracked_apps and all_tracked_apps != self.tracked_app_list:
            self.tracked_app_list = all_tracked_apps
            self.tracked_app_dropdown.configure(values=self.tracked_app_list)
        elif not all_tracked_apps:
            self.tracked_app_dropdown.configure(values=["No tracked apps yet"])

    def update_tracked_apps_display(self):
        # Only update if the dashboard view (self._dashboard_content_frame) is currently active
        if not hasattr(self, '_dashboard_content_frame') or \
           self.current_view is not self._dashboard_content_frame or \
           not self._dashboard_content_frame.winfo_exists():
            return
        
        # Further checks for specific widgets within the dashboard view
        if not hasattr(self, 'tracked_apps_frame') or not self.tracked_apps_frame.winfo_exists():
            return
        if not hasattr(self, 'empty_label') or not self.empty_label.winfo_exists():
            return

        apps_with_limits = set(self.logic.blocked_apps.keys())
        displayed_apps = set(self.tracked_app_widgets.keys())

        apps_to_remove = displayed_apps - apps_with_limits
        for app_name in apps_to_remove:
            self.tracked_app_widgets[app_name]['card'].destroy()
            del self.tracked_app_widgets[app_name]

        for i, app_name in enumerate(sorted(list(apps_with_limits))):
            # Retrieve limit and usage_offset from the new structure
            limit_info = self.logic.blocked_apps.get(app_name, {"limit": 0, "usage_offset": 0.0})
            limit_min = limit_info["limit"]
            usage_offset = limit_info["usage_offset"]

            app_usage_data = self.logic.current_app_usage.get(app_name, {"total_seconds": 0.0, "last_used": 0.0})
            total_usage_sec = app_usage_data.get("total_seconds", 0.0)
            current_usage_towards_limit_sec = total_usage_sec - usage_offset
            usage_min_display = max(0, current_usage_towards_limit_sec / 60)

            is_blocked = self.logic.blocked_for_today.get(app_name) == datetime.date.today().isoformat()

            if app_name not in self.tracked_app_widgets:
                card = ctk.CTkFrame(self.tracked_apps_frame, fg_color=BG_MAIN, corner_radius=8)
                app_label = ctk.CTkLabel(card, text=app_name, font=self.font_body_bold, text_color=TEXT_HEAD,
                                         anchor="w")
                progress_bar = ctk.CTkProgressBar(card, fg_color=BG_PANEL, progress_color=ACCENT_TEAL, corner_radius=8)
                usage_label = ctk.CTkLabel(card, text="", font=self.font_small, text_color=TEXT_SECONDARY, anchor="w")
                status_frame = ctk.CTkFrame(card, fg_color="transparent")
                status_label = ctk.CTkLabel(status_frame, text="", font=self.font_small, text_color=ACCENT_RED)
                remove_button = ctk.CTkButton(
                    status_frame, text="Remove", width=80, font=self.font_body_bold,
                    fg_color=ACCENT_RED, hover_color=ACCENT_RED_HOVER, corner_radius=8,
                    command=lambda a=app_name: self.logic.remove_limit(a)
                )

                self.tracked_app_widgets[app_name] = {
                    'card': card, 'progress_bar': progress_bar, 'usage_label': usage_label,
                    'status_label': status_label, 'remove_button': remove_button, 'status_frame': status_frame
                }

                card.grid(row=i, column=0, sticky="ew", padx=10, pady=5)
                card.grid_columnconfigure(0, weight=1)
                card.grid_columnconfigure(1, weight=0)
                app_label.grid(row=0, column=0, padx=15, pady=(10, 0), sticky="ew")
                progress_bar.grid(row=1, column=0, padx=15, pady=5, sticky="ew")
                usage_label.grid(row=2, column=0, padx=15, pady=(0, 10), sticky="w")
                status_frame.grid(row=0, column=1, rowspan=3, padx=15, pady=10, sticky="nsew")

            widgets = self.tracked_app_widgets[app_name]
            widgets['card'].grid(row=i, column=0)
            progress = (usage_min_display / limit_min) if limit_min > 0 else 0
            widgets['progress_bar'].set(min(progress, 1.0))
            widgets['usage_label'].configure(text=f"Usage: {usage_min_display:.1f} / {limit_min} min")

            # --- Dynamic packing within status_frame for centering ---
            status_frame = widgets['status_frame']
            # Forget previous pack geometry to prevent conflicts
            for child in status_frame.winfo_children():
                child.pack_forget()

            if is_blocked:
                widgets['status_label'].configure(text="BLOCKED")
                widgets['status_label'].pack(side="top", anchor="center", pady=(0, 5))
                widgets['remove_button'].pack(side="top", anchor="center", expand=True, pady=(5, 0))
            else:
                widgets['status_label'].configure(text="") # Clear text
                widgets['remove_button'].pack(side="top", anchor="center", expand=True, pady=(5, 0))

        if not apps_with_limits:
            self.empty_label.grid(row=0, column=0, padx=10, pady=10)
        else:
            self.empty_label.grid_forget()


if __name__ == "__main__":
    try:
        import psutil
        import customtkinter
    except ImportError:
        print("Error: Required libraries not found.")
        print("Please run: pip install customtkinter psutil")
        sys.exit(1)

    app = App()
    app.mainloop()