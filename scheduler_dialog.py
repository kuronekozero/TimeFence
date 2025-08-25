import customtkinter as ctk
from tkinter import messagebox, filedialog
from tkinter import ttk
from tkcalendar import DateEntry
import os
from datetime import date

# --- Modern Style Constants (Synced with UI.py) ---
# Background Colors
BG_MAIN = "#0F0F23"          # Deep navy blue
BG_PANEL = "#1A1A2E"         # Slightly lighter navy
BG_CARD = "#16213E"          # Card background
BG_CARD_HOVER = "#1F2951"    # Card hover state

# Primary Colors
PRIMARY_BLUE = "#3B82F6"     # Modern blue
PRIMARY_BLUE_HOVER = "#2563EB"
PRIMARY_PURPLE = "#8B5CF6"    # Accent purple
PRIMARY_PURPLE_HOVER = "#7C3AED"

# Status Colors
SUCCESS_GREEN = "#10B981"     # Success/active
SUCCESS_GREEN_HOVER = "#059669"
WARNING_ORANGE = "#F59E0B"    # Warning
DANGER_RED = "#EF4444"        # Error/remove
DANGER_RED_HOVER = "#DC2626"

# Text Colors
TEXT_PRIMARY = "#F8FAFC"      # Primary text (white)
TEXT_SECONDARY = "#CBD5E1"    # Secondary text (light gray)
TEXT_MUTED = "#64748B"        # Muted text (medium gray)
TEXT_ACCENT = "#A78BFA"       # Accent text (light purple)

# Border Colors
BORDER_LIGHT = "#334155"      # Light border
BORDER_ACCENT = "#3B82F6"     # Accent border


class ScheduleDialog(ctk.CTkToplevel):
    """
    A modern dialog window for adding or editing schedule blocks with beautiful styling
    and support for multiple applications.
    """

    def __init__(self, master, app_logic, prefilled_date=None, prefilled_time=None, existing_schedule=None):
        super().__init__(master)
        self.app_logic = app_logic
        self.result = None
        self.existing_schedule = existing_schedule
        self.app_selectors = []  # To store (frame, dropdown) tuples

        # Window configuration
        self.title("Edit Schedule Event" if existing_schedule else "Add Schedule Event")
        self.geometry("600x700")  # Larger for better spacing
        self.configure(fg_color=BG_MAIN)
        self.transient(master)
        self.grab_set()

        # --- Style for DateEntry widget ---
        style = ttk.Style(self)
        style.configure('TEntry',
                        fieldbackground=BG_MAIN,
                        foreground=TEXT_PRIMARY,
                        insertcolor=TEXT_PRIMARY) # Cursor color

        # Center the window
        self.update_idletasks()
        x = master.winfo_x() + (master.winfo_width() // 2) - (self.winfo_width() // 2)
        y = master.winfo_y() + (master.winfo_height() // 2) - (self.winfo_height() // 2)
        self.geometry(f"600x700+{x}+{y}")

        # Modern grid layout
        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure(1, weight=1)  # Content expands

        # --- Enhanced Typography System ---
        self.font_title = ctk.CTkFont(family="Segoe UI", size=20, weight="bold")
        self.font_heading = ctk.CTkFont(family="Segoe UI", size=16, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=14, weight="normal")
        self.font_body_bold = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")
        self.font_small = ctk.CTkFont(family="Segoe UI", size=12, weight="normal")
        self.font_button = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")

        # --- Create Modern UI ---
        self._create_header()
        self._create_content()
        self._create_footer()

        # Populate with existing data
        self._populate_initial_data(prefilled_date)
        self._populate_fields(prefilled_time)

    def _create_header(self):
        """Creates a modern dialog header."""
        header_frame = ctk.CTkFrame(self, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=32, pady=(32, 16))
        header_frame.grid_columnconfigure(0, weight=1)

        # Icon and title
        icon = "✏️" if self.existing_schedule else "➕"
        title_text = f"{icon} {'Edit Schedule Event' if self.existing_schedule else 'Create New Schedule'}"
        
        title_label = ctk.CTkLabel(header_frame, text=title_text,
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

        subtitle = "Modify existing blocking schedule" if self.existing_schedule else "Set up application blocking for specific times"
        subtitle_label = ctk.CTkLabel(header_frame, text=subtitle,
                                     font=self.font_body, text_color=TEXT_MUTED)
        subtitle_label.grid(row=1, column=0, sticky="w", pady=(4, 0))

    def _create_content(self):
        """Creates the main content area with modern card styling."""
        # Scrollable content container
        content_container = ctk.CTkScrollableFrame(self, fg_color="transparent")
        content_container.grid(row=1, column=0, sticky="nsew", padx=32, pady=(0, 16))
        content_container.grid_columnconfigure(0, weight=1)

        # Applications card
        self._create_applications_card(content_container)
        
        # Date and time card
        self._create_datetime_card(content_container)

    def _create_applications_card(self, parent):
        """Creates the applications selection card."""
        app_card = ctk.CTkFrame(parent, fg_color=BG_CARD, corner_radius=16,
                               border_width=1, border_color=BORDER_LIGHT)
        app_card.grid(row=0, column=0, sticky="ew", pady=(0, 16))
        app_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(app_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        header_frame.grid_columnconfigure(0, weight=1)

        title_label = ctk.CTkLabel(header_frame, text="📱 Applications to Block",
                                  font=self.font_heading, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

        subtitle_label = ctk.CTkLabel(header_frame, text="Select which applications will be blocked during this time",
                                     font=self.font_small, text_color=TEXT_MUTED)
        subtitle_label.grid(row=1, column=0, sticky="w", pady=(4, 0))

        # App selector container
        self.app_selector_container = ctk.CTkFrame(app_card, fg_color=BG_PANEL, corner_radius=12)
        self.app_selector_container.grid(row=1, column=0, sticky="ew", padx=24, pady=(0, 16))
        self.app_selector_container.grid_columnconfigure(0, weight=1)

        # App selectors frame (scrollable) - very compact by default
        self.app_selector_canvas = ctk.CTkScrollableFrame(self.app_selector_container, 
                                                         fg_color="transparent", height=40)  # Compact initial height
        self.app_selector_canvas.grid(row=0, column=0, sticky="ew", padx=12, pady=12)
        self.app_selector_canvas.grid_columnconfigure(0, weight=1)

        # Action buttons - more compact
        action_frame = ctk.CTkFrame(self.app_selector_container, fg_color="transparent")
        action_frame.grid(row=1, column=0, sticky="ew", padx=12, pady=(0, 12))

        add_app_button = ctk.CTkButton(action_frame, text="➕ Add Application",
                                      command=self._add_app_selector,
                                      font=self.font_body, fg_color=PRIMARY_BLUE,
                                      hover_color=PRIMARY_BLUE_HOVER, corner_radius=8,
                                      height=32)  # Smaller height
        add_app_button.pack(side="left", padx=(0, 8))

        browse_button = ctk.CTkButton(action_frame, text="🔍 Browse...",
                                     command=self._browse_for_app,
                                     font=self.font_body, fg_color="transparent",
                                     border_width=1, border_color=PRIMARY_PURPLE,
                                     text_color=PRIMARY_PURPLE, hover_color=BG_CARD_HOVER,
                                     corner_radius=8, height=32)  # Smaller height
        browse_button.pack(side="left")

    def _create_datetime_card(self, parent):
        """Creates the date and time selection card."""
        datetime_card = ctk.CTkFrame(parent, fg_color=BG_CARD, corner_radius=16,
                                    border_width=1, border_color=BORDER_LIGHT)
        datetime_card.grid(row=1, column=0, sticky="ew", pady=(0, 16))
        datetime_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(datetime_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))

        title_label = ctk.CTkLabel(header_frame, text="📅 Schedule Details",
                                  font=self.font_heading, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

        subtitle_label = ctk.CTkLabel(header_frame, text="Choose when this blocking schedule will be active",
                                     font=self.font_small, text_color=TEXT_MUTED)
        subtitle_label.grid(row=1, column=0, sticky="w", pady=(4, 0))

        # Content frame
        content_frame = ctk.CTkFrame(datetime_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, sticky="ew", padx=16, pady=(0, 24))
        content_frame.grid_columnconfigure(0, weight=3)  # Give more space to the date column
        content_frame.grid_columnconfigure(1, weight=2)  # Give less space to the time column

        # Date selection with modern styling
        date_label = ctk.CTkLabel(content_frame, text="📆 Date:",
                                 font=self.font_body_bold, text_color=TEXT_SECONDARY)
        date_label.grid(row=0, column=0, padx=12, pady=(20, 8), sticky="w")

        # Compact modern date picker container
        date_container = ctk.CTkFrame(content_frame, fg_color=BG_MAIN, corner_radius=8,
                                     border_width=1, border_color=PRIMARY_BLUE, height=40)
        date_container.grid(row=1, column=0, padx=12, pady=(0, 20), sticky="ew")
        date_container.grid_columnconfigure(1, weight=1)
        date_container.grid_propagate(False)  # Prevent container from shrinking
        
        # Date icon - smaller
        date_icon = ctk.CTkLabel(date_container, text="📅", font=self.font_body)
        date_icon.grid(row=0, column=0, padx=(8, 4), pady=8)
        
        # Compact DateEntry with proper sizing
        self.date_entry = DateEntry(date_container, width=12,  # Reverted width
                                   borderwidth=0, date_pattern='y-mm-dd',
                                   selectmode='day', font=("Segoe UI", 11),  # Reverted font
                                   headersbackground=PRIMARY_BLUE,
                                   headersforeground=TEXT_PRIMARY,
                                   normalbackground=BG_CARD,
                                   normalforeground=TEXT_PRIMARY,
                                   selectbackground=PRIMARY_BLUE,
                                   selectforeground=TEXT_PRIMARY,
                                   weekendbackground=BG_PANEL,
                                   weekendforeground=TEXT_SECONDARY,
                                   othermonthbackground=BG_PANEL,
                                   othermonthforeground=TEXT_MUTED,
                                   othermonthwebackground=BG_PANEL,
                                   othermonthweforeground=TEXT_MUTED,
                                   disabledbackground=BG_PANEL,
                                   disabledforeground=TEXT_MUTED,
                                   relief="flat")
        self.date_entry.grid(row=0, column=1, padx=(0, 8), pady=8, sticky="ew")

        # Time inputs
        time_label = ctk.CTkLabel(content_frame, text="⏰ Time Range:",
                                 font=self.font_body_bold, text_color=TEXT_SECONDARY)
        time_label.grid(row=0, column=1, padx=12, pady=(20, 8), sticky="w")

        time_frame = ctk.CTkFrame(content_frame, fg_color="transparent")
        time_frame.grid(row=1, column=1, padx=12, pady=(0, 20), sticky="ew")
        # time_frame.grid_columnconfigure((0, 2), weight=1) # Remove weight to stop expansion

        # Start time
        start_container = ctk.CTkFrame(time_frame, fg_color=BG_MAIN, corner_radius=8)
        start_container.grid(row=0, column=0, padx=(0, 8)) # Removed sticky="ew"
        start_container.grid_columnconfigure(0, weight=1)

        self.start_time_entry = ctk.CTkEntry(start_container, placeholder_text="09:00",
                                             width=80, # Set fixed width
                                             font=self.font_body, fg_color="transparent",
                                             border_width=0, text_color=TEXT_PRIMARY,
                                             placeholder_text_color=TEXT_MUTED, justify="center")
        self.start_time_entry.grid(row=0, column=0, padx=12, pady=8, sticky="ew")

        # Separator
        separator_label = ctk.CTkLabel(time_frame, text="→", font=self.font_heading, text_color=TEXT_ACCENT)
        separator_label.grid(row=0, column=1, padx=8)

        # End time
        end_container = ctk.CTkFrame(time_frame, fg_color=BG_MAIN, corner_radius=8)
        end_container.grid(row=0, column=2, padx=(8, 0)) # Removed sticky="ew"
        end_container.grid_columnconfigure(0, weight=1)

        self.end_time_entry = ctk.CTkEntry(end_container, placeholder_text="17:00",
                                          width=80, # Set fixed width
                                          font=self.font_body, fg_color="transparent",
                                          border_width=0, text_color=TEXT_PRIMARY,
                                          placeholder_text_color=TEXT_MUTED, justify="center")
        self.end_time_entry.grid(row=0, column=0, padx=12, pady=8, sticky="ew")

    def _create_footer(self):
        """Creates the footer with action buttons."""
        footer_frame = ctk.CTkFrame(self, fg_color="transparent")
        footer_frame.grid(row=2, column=0, sticky="ew", padx=32, pady=(0, 32))

        button_container = ctk.CTkFrame(footer_frame, fg_color="transparent")
        button_container.pack(expand=True)

        # Cancel button
        cancel_button = ctk.CTkButton(button_container, text="✖️ Cancel",
                                     command=self.destroy, font=self.font_button,
                                     fg_color="transparent", border_width=2, border_color=TEXT_MUTED,
                                     text_color=TEXT_MUTED, hover_color=BG_CARD_HOVER,
                                     corner_radius=10, height=40, width=120)
        cancel_button.pack(side="left", padx=(0, 12))

        # Delete button (if editing)
        if self.existing_schedule:
            delete_button = ctk.CTkButton(button_container, text="🗑️ Delete",
                                         command=self._delete, font=self.font_button,
                                         fg_color=DANGER_RED, hover_color=DANGER_RED_HOVER,
                                         corner_radius=10, height=40, width=120)
            delete_button.pack(side="left", padx=(0, 12))

        # Save button
        save_text = "💾 Update" if self.existing_schedule else "✅ Create"
        save_button = ctk.CTkButton(button_container, text=save_text,
                                   command=self._save, font=self.font_button,
                                   fg_color=SUCCESS_GREEN, hover_color=SUCCESS_GREEN_HOVER,
                                   corner_radius=10, height=40, width=120)
        save_button.pack(side="left")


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
        """Adds a new row for selecting an application with modern styling."""
        selector_frame = ctk.CTkFrame(self.app_selector_canvas, fg_color=BG_MAIN, corner_radius=6)
        selector_frame.pack(fill="x", pady=2)  # Reduced vertical spacing
        selector_frame.grid_columnconfigure(0, weight=1)

        all_apps = self.app_logic.get_all_tracked_apps()
        if not all_apps: 
            all_apps = ["No apps tracked"]
        if app_to_select and app_to_select not in all_apps:
            all_apps.insert(0, app_to_select)

        app_dropdown = ctk.CTkOptionMenu(selector_frame, values=all_apps,
                                        font=self.font_body, fg_color=BG_PANEL,
                                        button_color=PRIMARY_BLUE,
                                        button_hover_color=PRIMARY_BLUE_HOVER,
                                        dropdown_fg_color=BG_CARD,
                                        dropdown_hover_color=BG_CARD_HOVER,
                                        corner_radius=6, height=32)  # Compact height
        app_dropdown.grid(row=0, column=0, sticky="ew", padx=8, pady=4)  # Reduced padding
        if app_to_select:
            app_dropdown.set(app_to_select)

        remove_button = ctk.CTkButton(selector_frame, text="✖️", width=32, height=32,
                                     font=self.font_body, fg_color=DANGER_RED,
                                     hover_color=DANGER_RED_HOVER, corner_radius=6,
                                     command=lambda: self._remove_app_selector(selector_frame, app_dropdown))
        remove_button.grid(row=0, column=1, padx=(0, 8), pady=4)  # Reduced padding

        self.app_selectors.append((selector_frame, app_dropdown))
        self._update_app_selector_height()

    def _update_app_selector_height(self):
        """Dynamically adjust the height of the app selector based on number of apps."""
        num_apps = len(self.app_selectors)
        
        # Define heights: each row is approx 40px. Max visible is 3 rows.
        row_height = 40 
        max_height = 120

        # Calculate new height based on number of apps
        calculated_height = num_apps * row_height

        # Clamp height to be between a single row and the max_height
        final_height = max(row_height, min(calculated_height, max_height))

        self.app_selector_canvas.configure(height=final_height)

    def _remove_app_selector(self, frame_to_destroy, dropdown_to_remove):
        """Removes an application selector row."""
        if len(self.app_selectors) > 1:
            frame_to_destroy.destroy()
            self.app_selectors = [s for s in self.app_selectors if s[1] is not dropdown_to_remove]
            self._update_app_selector_height()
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