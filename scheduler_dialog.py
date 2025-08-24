import customtkinter as ctk
from tkinter import messagebox

# --- Style Constants ---
BG_MAIN = "#1E1E1E"
BG_PANEL = "#2C2C2C"
ACCENT_TEAL = "#00BFA6"
ACCENT_TEAL_HOVER = "#00A794"
TEXT_HEAD = "#FFFFFF"
TEXT_BODY = "#EAEAEA"


class ScheduleDialog(ctk.CTkToplevel):
    """
    A custom dialog window for adding a new schedule block.
    """

    def __init__(self, master, app_logic, prefilled_day=None, prefilled_time=None):
        super().__init__(master)
        self.app_logic = app_logic
        self.result = None

        self.title("Add Schedule Event")
        self.geometry("400x300")
        self.transient(master)  # Keep window on top of the main app
        self.grab_set()  # Make the dialog modal

        self.configure(fg_color=BG_PANEL)
        self.grid_columnconfigure(0, weight=1)
        self.grid_columnconfigure(1, weight=2)

        # --- Fonts ---
        self.font_body = ctk.CTkFont(size=14)
        self.font_body_bold = ctk.CTkFont(size=14, weight="bold")

        # --- Application Selection ---
        app_label = ctk.CTkLabel(self, text="Application:", font=self.font_body, text_color=TEXT_BODY)
        app_label.grid(row=0, column=0, padx=20, pady=(20, 10), sticky="w")

        available_apps = sorted(list(self.app_logic.blocked_apps.keys()))
        if not available_apps:
            available_apps = ["No apps with limits set"]
        self.app_dropdown = ctk.CTkOptionMenu(self, values=available_apps, font=self.font_body)
        self.app_dropdown.grid(row=0, column=1, padx=20, pady=(20, 10), sticky="ew")

        # --- Day Selection ---
        day_label = ctk.CTkLabel(self, text="Day:", font=self.font_body, text_color=TEXT_BODY)
        day_label.grid(row=1, column=0, padx=20, pady=10, sticky="w")

        self.day_dropdown = ctk.CTkOptionMenu(self, values=["Mon", "Tue", "Wed", "Thu", "Fri", "Sat", "Sun"],
                                              font=self.font_body)
        if prefilled_day:
            self.day_dropdown.set(prefilled_day)
        self.day_dropdown.grid(row=1, column=1, padx=20, pady=10, sticky="ew")

        # --- Time Input ---
        start_time_label = ctk.CTkLabel(self, text="Start Time (HH:MM):", font=self.font_body, text_color=TEXT_BODY)
        start_time_label.grid(row=2, column=0, padx=20, pady=10, sticky="w")
        self.start_time_entry = ctk.CTkEntry(self, font=self.font_body)
        if prefilled_time:
            self.start_time_entry.insert(0, prefilled_time)
        self.start_time_entry.grid(row=2, column=1, padx=20, pady=10, sticky="ew")

        end_time_label = ctk.CTkLabel(self, text="End Time (HH:MM):", font=self.font_body, text_color=TEXT_BODY)
        end_time_label.grid(row=3, column=0, padx=20, pady=10, sticky="w")
        self.end_time_entry = ctk.CTkEntry(self, font=self.font_body)
        self.end_time_entry.grid(row=3, column=1, padx=20, pady=10, sticky="ew")

        # --- Buttons ---
        button_frame = ctk.CTkFrame(self, fg_color="transparent")
        button_frame.grid(row=4, column=0, columnspan=2, pady=20)

        save_button = ctk.CTkButton(button_frame, text="Save", command=self._save, font=self.font_body_bold,
                                    fg_color=ACCENT_TEAL, hover_color=ACCENT_TEAL_HOVER)
        save_button.pack(side="left", padx=10)

        cancel_button = ctk.CTkButton(button_frame, text="Cancel", command=self.destroy, font=self.font_body_bold,
                                      fg_color="#555555", hover_color="#666666")
        cancel_button.pack(side="left", padx=10)

    def _save(self):
        app_name = self.app_dropdown.get()
        day = self.day_dropdown.get()
        start_time = self.start_time_entry.get()
        end_time = self.end_time_entry.get()

        if app_name == "No apps with limits set":
            messagebox.showerror("Error",
                                 "Please set a time limit for an application on the Dashboard before creating a schedule for it.",
                                 parent=self)
            return

        # Validation
        try:
            from datetime import datetime
            datetime.strptime(start_time, "%H:%M")
            datetime.strptime(end_time, "%H:%M")
            if start_time >= end_time:
                messagebox.showerror("Error", "Start time must be before end time.", parent=self)
                return
        except ValueError:
            messagebox.showerror("Error", "Please enter time in HH:MM format (e.g., 09:00 or 17:30).", parent=self)
            return

        self.result = {
            "app_name": app_name,
            "days": [day],  # The logic supports multiple days, but this simple dialog adds one at a time
            "start_time": start_time,
            "end_time": end_time
        }
        self.destroy()

    def get_input(self):
        """Waits for the dialog to close and returns the result."""
        self.wait_window()
        return self.result