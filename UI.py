import os
import sys
import customtkinter as ctk
import tkinter as tk
from tkinter import filedialog
import datetime

# Import the new logic class
from logic import AppLogic


class App(ctk.CTk):
    """
    The main application window. This class is now only responsible for
    creating, configuring, and laying out the UI widgets.
    """

    def __init__(self):
        super().__init__()
        self.title("Activity Blocker")
        self.geometry("800x600")

        # Create an instance of the AppLogic class to handle all the work
        self.logic = AppLogic(self)

        # --- State variables for the UI ---
        self.selected_app_name = None
        self.tracked_app_list = ["No tracked apps yet"]

        # --- Build the UI ---
        self._configure_grid()
        self._create_sidebar()
        self._create_input_frame()
        self._create_display_frame()

        # --- Start the tracker and monitoring loop ---
        self.logic.start_tracker()
        self.protocol("WM_DELETE_WINDOW", self.on_closing)

    def _configure_grid(self):
        """Configure the root window's grid layout."""
        self.grid_columnconfigure(1, weight=1)
        self.grid_rowconfigure(1, weight=1)

    def _create_sidebar(self):
        """Create the left-hand sidebar frame and its widgets."""
        sidebar_frame = ctk.CTkFrame(self, width=140, corner_radius=0)
        sidebar_frame.grid(row=0, column=0, rowspan=4, sticky="nsew")
        sidebar_frame.grid_rowconfigure(4, weight=1)

        logo_label = ctk.CTkLabel(sidebar_frame, text="Activity Blocker",
                                  font=ctk.CTkFont(size=20, weight="bold"))
        logo_label.grid(row=0, column=0, padx=20, pady=20)

    def _create_input_frame(self):
        """Create the top frame for user inputs."""
        input_frame = ctk.CTkFrame(self, fg_color="transparent")
        input_frame.grid(row=0, column=1, padx=20, pady=20, sticky="nsew")
        input_frame.grid_columnconfigure(1, weight=1)

        # "Browse" button
        app_select_button = ctk.CTkButton(input_frame, text="Browse for App (.exe)",
                                          command=self.browse_for_app)
        app_select_button.grid(row=0, column=0, padx=(10, 5), pady=5, sticky="w")

        # Dropdown for tracked apps
        self.tracked_app_dropdown = ctk.CTkOptionMenu(input_frame,
                                                      values=self.tracked_app_list,
                                                      command=self.select_app_from_dropdown)
        self.tracked_app_dropdown.grid(row=0, column=1, padx=5, pady=5, sticky="ew")

        # Label to show the selected application
        self.selected_app_label = ctk.CTkLabel(input_frame, text="No application selected", anchor="w")
        self.selected_app_label.grid(row=1, column=0, columnspan=2, padx=10, pady=(0, 5), sticky="ew")

        # Time limit input
        limit_label = ctk.CTkLabel(input_frame, text="Time Limit (minutes):")
        limit_label.grid(row=2, column=0, padx=10, pady=5, sticky="w")
        self.limit_entry = ctk.CTkEntry(input_frame, placeholder_text="e.g., 60")
        self.limit_entry.grid(row=2, column=1, padx=10, pady=5, sticky="ew")

        # "Set Limit" button
        add_button = ctk.CTkButton(input_frame, text="Set Limit", command=self.handle_set_limit_button)
        add_button.grid(row=3, column=1, padx=10, pady=10, sticky="e")

    def _create_display_frame(self):
        """Create the main frame for displaying tracked applications."""
        self.tracked_apps_frame = ctk.CTkScrollableFrame(self, label_text="Tracked & Blocked Applications")
        self.tracked_apps_frame.grid(row=1, column=1, padx=20, pady=10, sticky="nsew")
        self.tracked_apps_frame.grid_columnconfigure(0, weight=1)
        self.update_tracked_apps_display()  # Initial draw

    # --- UI Event Handlers (that call the logic) ---

    def on_closing(self):
        """Handle the window closing event."""
        self.logic.stop_tracker()
        self.destroy()

    def handle_set_limit_button(self):
        """Called when the 'Set Limit' button is clicked."""
        self.logic.set_limit(self.selected_app_name, self.limit_entry.get())

    def browse_for_app(self):
        """Opens a file dialog and updates the selection."""
        filepath = filedialog.askopenfilename(
            title="Select an Application",
            filetypes=(("Executable files", "*.exe"), ("All files", "*.*"))
        )
        if filepath:
            app_name = os.path.basename(filepath)
            self._update_selection_ui(app_name)

    def select_app_from_dropdown(self, app_name: str):
        """Handles selection from the dropdown menu."""
        if app_name and "No tracked apps" not in app_name:
            self._update_selection_ui(app_name)

    def _update_selection_ui(self, app_name: str):
        """Helper to update UI elements when an app is selected."""
        self.selected_app_name = app_name
        self.selected_app_label.configure(text=f"Selected: {self.selected_app_name}")
        print(f"Selected application: {self.selected_app_name}")

        self.limit_entry.delete(0, tk.END)
        if self.selected_app_name in self.logic.blocked_apps:
            self.limit_entry.insert(0, str(self.logic.blocked_apps[self.selected_app_name]))

    # --- UI Update Methods (called BY the logic) ---

    def update_dropdown(self, all_tracked_apps):
        """Updates the values in the dropdown menu."""
        if all_tracked_apps and all_tracked_apps != self.tracked_app_list:
            self.tracked_app_list = all_tracked_apps
            self.tracked_app_dropdown.configure(values=self.tracked_app_list)
        elif not all_tracked_apps:
            self.tracked_app_dropdown.configure(values=["No tracked apps yet"])

    def update_tracked_apps_display(self):
        """Redraws the list of tracked and blocked applications."""
        for widget in self.tracked_apps_frame.winfo_children():
            widget.destroy()

        apps_with_limits = sorted(self.logic.blocked_apps.keys())

        if not apps_with_limits:
            ctk.CTkLabel(self.tracked_apps_frame, text="No application limits set yet.").pack(padx=10, pady=5)
            return

        for i, app in enumerate(apps_with_limits):
            limit = self.logic.blocked_apps.get(app)
            current_usage_sec = self.logic.current_app_usage.get(app, 0)
            current_usage_min = current_usage_sec / 60

            row_frame = ctk.CTkFrame(self.tracked_apps_frame, fg_color="transparent")
            row_frame.grid(row=i, column=0, sticky="ew", pady=2)
            row_frame.columnconfigure(0, weight=1)

            status_text = ""
            if self.logic.blocked_for_today.get(app) == datetime.date.today().isoformat():
                status_text = " (Blocked)"

            display_string = f"{app:<25} Usage: {current_usage_min:5.1f} / {limit} min {status_text}"

            app_label = ctk.CTkLabel(row_frame, text=display_string, anchor="w")
            app_label.grid(row=0, column=0, padx=5, sticky="ew")

            remove_button = ctk.CTkButton(row_frame, text="Remove", width=60, fg_color="red",
                                          hover_color="#8B0000",
                                          command=lambda a=app: self.logic.remove_limit(a))
            remove_button.grid(row=0, column=1, padx=5, sticky="e")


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
