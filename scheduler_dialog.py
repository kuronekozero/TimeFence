import customtkinter as ctk
from tkinter import messagebox, filedialog
from tkcalendar import DateEntry
import os
from datetime import date

# --- Style Constants ---
BG_MAIN = "#1E1E1E"
BG_PANEL = "#2C2C2C"
ACCENT_TEAL = "#00BFA6"
ACCENT_TEAL_HOVER = "#00A794"
ACCENT_RED = "#D32F2F"
TEXT_HEAD = "#FFFFFF"
TEXT_BODY = "#EAEAEA"


class ScheduleDialog(ctk.CTkToplevel):
    """
    A custom dialog window for adding or editing a schedule block,
    now with support for multiple applications.
    """

    def __init__(self, master, app_logic, prefilled_date=None, prefilled_time=None, existing_schedule=None):
        super().__init__(master)
        self.app_logic = app_logic
        self.result = None
        self.existing_schedule = existing_schedule
        self.app_selectors = [] # To store (frame, dropdown) tuples

        self.title("Edit Schedule Event" if existing_schedule else "Add Schedule Event")
        self.geometry("500x550") # Increased size
        self.transient(master)
        self.grab_set()

        self.configure(fg_color=BG_PANEL)
        self.grid_columnconfigure(1, weight=1)

        # --- Fonts ---
        self.font_body = ctk.CTkFont(size=14)
        self.font_body_bold = ctk.CTkFont(size=14, weight="bold")

        # --- Application Selection ---
        app_label = ctk.CTkLabel(self, text="Applications:", font=self.font_body, text_color=TEXT_BODY)
        app_label.grid(row=0, column=0, padx=20, pady=(20, 5), sticky="nw")

        # Frame for the dynamic list of app selectors
        app_list_frame = ctk.CTkFrame(self, fg_color="transparent")
        app_list_frame.grid(row=0, column=1, padx=20, pady=(15, 5), sticky="nsew")
        app_list_frame.grid_columnconfigure(0, weight=1)
        self.rowconfigure(0, weight=1) # Allow this row to expand vertically

        self.app_selector_canvas = ctk.CTkScrollableFrame(app_list_frame, fg_color=BG_MAIN)
        self.app_selector_canvas.pack(expand=True, fill="both")

        # Frame for the action buttons (+ and Browse)
        app_action_frame = ctk.CTkFrame(app_list_frame, fg_color="transparent")
        app_action_frame.pack(fill="x", pady=5)

        add_app_button = ctk.CTkButton(app_action_frame, text="+ Add App", command=self._add_app_selector)
        add_app_button.pack(side="left", padx=(0, 10))

        browse_button = ctk.CTkButton(app_action_frame, text="Browse...", command=self._browse_for_app)
        browse_button.pack(side="left")

        # --- Date Selection ---
        day_label = ctk.CTkLabel(self, text="Date:", font=self.font_body, text_color=TEXT_BODY)
        day_label.grid(row=1, column=0, padx=20, pady=10, sticky="w")
        self.date_entry = DateEntry(self, width=12, background=ACCENT_TEAL, foreground='white', borderwidth=2,
                                    date_pattern='y-mm-dd', selectmode='day')
        self._populate_initial_data(prefilled_date)
        self.date_entry.grid(row=1, column=1, padx=20, pady=10, sticky="w")

        # --- Time Input ---
        start_time_label = ctk.CTkLabel(self, text="Start Time (HH:MM):", font=self.font_body, text_color=TEXT_BODY)
        start_time_label.grid(row=2, column=0, padx=20, pady=10, sticky="w")
        self.start_time_entry = ctk.CTkEntry(self, font=self.font_body)
        self.start_time_entry.grid(row=2, column=1, padx=20, pady=10, sticky="ew")

        end_time_label = ctk.CTkLabel(self, text="End Time (HH:MM):", font=self.font_body, text_color=TEXT_BODY)
        end_time_label.grid(row=3, column=0, padx=20, pady=10, sticky="w")
        self.end_time_entry = ctk.CTkEntry(self, font=self.font_body)
        self.end_time_entry.grid(row=3, column=1, padx=20, pady=10, sticky="ew")

        # --- Buttons ---
        button_frame = ctk.CTkFrame(self, fg_color="transparent")
        button_frame.grid(row=4, column=0, columnspan=2, pady=20)
        self._create_main_buttons(button_frame)

        self._populate_fields(prefilled_time)


    def _populate_initial_data(self, prefilled_date):
        """Populate app selectors and date entry based on existing schedule or defaults."""
        initial_apps = []
        if self.existing_schedule:
            initial_apps = self.existing_schedule.get("app_names", [])

        if not initial_apps:
            self._add_app_selector() # Add one empty selector
        else:
            for app in initial_apps:
                self._add_app_selector(app_to_select=app)

        initial_date = None
        if self.existing_schedule and "date" in self.existing_schedule:
            try: initial_date = date.fromisoformat(self.existing_schedule["date"])
            except (ValueError, TypeError): pass
        elif prefilled_date:
            initial_date = prefilled_date
        self.date_entry.set_date(initial_date if initial_date else date.today())

    def _add_app_selector(self, app_to_select=None):
        """Adds a new row for selecting an application."""
        selector_frame = ctk.CTkFrame(self.app_selector_canvas, fg_color="transparent")
        selector_frame.pack(fill="x", pady=2)
        selector_frame.grid_columnconfigure(0, weight=1)

        all_apps = self.app_logic.get_all_tracked_apps()
        if not all_apps: all_apps = ["No apps tracked"]
        if app_to_select and app_to_select not in all_apps:
            all_apps.insert(0, app_to_select)

        app_dropdown = ctk.CTkOptionMenu(selector_frame, values=all_apps)
        app_dropdown.grid(row=0, column=0, sticky="ew", padx=(0, 5))
        if app_to_select:
            app_dropdown.set(app_to_select)

        remove_button = ctk.CTkButton(selector_frame, text="-", width=30, fg_color=ACCENT_RED,
                                      command=lambda: self._remove_app_selector(selector_frame, app_dropdown))
        remove_button.grid(row=0, column=1)

        self.app_selectors.append((selector_frame, app_dropdown))

    def _remove_app_selector(self, frame_to_destroy, dropdown_to_remove):
        """Removes an application selector row."""
        if len(self.app_selectors) > 1:
            frame_to_destroy.destroy()
            self.app_selectors = [s for s in self.app_selectors if s[1] is not dropdown_to_remove]
        else:
            messagebox.showwarning("Warning", "At least one application must be selected.", parent=self)

    def _browse_for_app(self):
        filepath = filedialog.askopenfilename(filetypes=(("Executable files", "*.exe"), ("All files", "*.*")))
        if filepath:
            self._add_app_selector(app_to_select=os.path.basename(filepath))

    def _populate_fields(self, prefilled_time):
        """Populates the time fields."""
        if self.existing_schedule:
            self.start_time_entry.insert(0, self.existing_schedule.get("start_time", ""))
            self.end_time_entry.insert(0, self.existing_schedule.get("end_time", ""))
        elif prefilled_time:
            self.start_time_entry.insert(0, prefilled_time)

    def _create_main_buttons(self, parent_frame):
        """Creates the Save, Delete, and Cancel buttons."""
        save_button = ctk.CTkButton(parent_frame, text="Save", command=self._save, font=self.font_body_bold,
                                    fg_color=ACCENT_TEAL, hover_color=ACCENT_TEAL_HOVER)
        save_button.pack(side="left", padx=10)

        if self.existing_schedule:
            delete_button = ctk.CTkButton(parent_frame, text="Delete", command=self._delete, font=self.font_body_bold,
                                          fg_color=ACCENT_RED, hover_color="#B71C1C")
            delete_button.pack(side="left", padx=10)

        cancel_button = ctk.CTkButton(parent_frame, text="Cancel", command=self.destroy, font=self.font_body_bold,
                                      fg_color="#555555", hover_color="#666666")
        cancel_button.pack(side="left", padx=10)

    def _delete(self):
        if self.existing_schedule and messagebox.askyesno("Confirm Delete", "Delete this schedule?", parent=self):
            self.result = {"action": "delete", "id": self.existing_schedule["id"]}
            self.destroy()

    def _save(self):
        app_names = [selector[1].get() for selector in self.app_selectors]
        app_names = [name for name in app_names if name and "No apps" not in name]
        if not app_names:
            messagebox.showerror("Error", "Please select at least one application.", parent=self)
            return

        date_str = self.date_entry.get_date().strftime("%Y-%m-%d")
        start_time = self.start_time_entry.get()
        end_time = self.end_time_entry.get()

        try:
            from datetime import datetime
            if not (datetime.strptime(start_time, "%H:%M") and datetime.strptime(end_time, "%H:%M")):
                raise ValueError()
            if start_time >= end_time:
                messagebox.showerror("Error", "Start time must be before end time.", parent=self)
                return
        except ValueError:
            messagebox.showerror("Error", "Please enter time in HH:MM format (e.g., 09:00 or 17:30).", parent=self)
            return

        self.result = {"app_names": app_names, "date": date_str, "start_time": start_time, "end_time": end_time}
        if self.existing_schedule:
            self.result["id"] = self.existing_schedule["id"]
        self.destroy()

    def get_input(self):
        self.wait_window()
        return self.result