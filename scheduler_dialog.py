import customtkinter as ctk
from tkinter import messagebox, filedialog
from tkinter import ttk
from tkcalendar import DateEntry
import os
from datetime import date
import re
from icon_utils import set_window_icon_and_dark_mode  # Import the enhanced icon utility


def normalize_time_input(time_str):
    """
    Normalizes various time input formats to HH:MM format.
    Handles formats like: 4:00, 04:00, 4, 4:0, 04, etc.
    Returns normalized time string or raises ValueError if invalid.
    """
    if not time_str or not time_str.strip():
        raise ValueError("Time cannot be empty")

    time_str = time_str.strip()

    # Handle formats like "4", "04", "4:00", "04:00", "4:0", etc.
    # Use regex to match different patterns
    patterns = [
        r'^(\d{1,2}):(\d{1,2})$',  # HH:MM or H:MM or H:M or HH:M
        r'^(\d{1,2})$'             # HH or H (assumes minutes = 0)
    ]

    for pattern in patterns:
        match = re.match(pattern, time_str)
        if match:
            if len(match.groups()) == 2:  # HH:MM format
                hour_str, minute_str = match.groups()
            else:  # Single number format
                hour_str = match.group(1)
                minute_str = '0'

            try:
                hour = int(hour_str)
                minute = int(minute_str)

                # Validate hour and minute ranges
                if not (0 <= hour <= 23):
                    raise ValueError(f"Hour must be between 0 and 23, got {hour}")
                if not (0 <= minute <= 59):
                    raise ValueError(f"Minute must be between 0 and 59, got {minute}")

                # Format with leading zeros
                return f"{hour:02d}:{minute:02d}"

            except ValueError as e:
                raise ValueError(f"Invalid time format: {str(e)}")

    raise ValueError(f"Invalid time format: '{time_str}'. Expected formats: HH:MM, H:MM, HH, H")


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

    def __init__(self, master, app_logic, prefilled_date=None, prefilled_time=None, existing_schedule=None, translator=None):
        super().__init__(master)
        self.app_logic = app_logic
        self.translator = translator if translator else app_logic.translator
        self.result = None
        self.existing_schedule = existing_schedule
        self.app_selectors = []  # To store (frame, dropdown) tuples

        # Window configuration
        self.title(self.translator.translate("schedule_dialog_edit_title") if existing_schedule else self.translator.translate("schedule_dialog_add_title"))
        self.geometry("600x700")  # Larger for better spacing
        self.configure(fg_color=BG_MAIN)
        self.transient(master)
        self.grab_set()

        # --- Enhanced Style for DateEntry widget and overall theming ---
        style = ttk.Style(self)
        
        # Configure the main entry widget style
        style.configure('TEntry',
                        fieldbackground=BG_MAIN,
                        background=BG_MAIN,
                        foreground=TEXT_PRIMARY,
                        insertcolor=TEXT_PRIMARY,
                        borderwidth=0,
                        relief="flat")
        
        # Configure calendar widget styles
        style.configure('Calendar.Toplevel',
                        background=BG_MAIN)
        
        # Configure the overall theme to dark
        style.theme_use('clam')  # Use clam theme as base for better customization
        
        # Configure additional styles for better dark theme support
        style.configure('TFrame', background=BG_MAIN, relief="flat", borderwidth=0)
        style.configure('TLabel', background=BG_MAIN, foreground=TEXT_PRIMARY)
        style.configure('TButton', background=BG_PANEL, foreground=TEXT_PRIMARY, borderwidth=0)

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
        
        # Set custom icon and dark title bar after everything is created and positioned
        self.after(100, lambda: set_window_icon_and_dark_mode(self))

    def _create_header(self):
        """Creates a modern dialog header."""
        header_frame = ctk.CTkFrame(self, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=32, pady=(32, 16))
        header_frame.grid_columnconfigure(0, weight=1)

        # Icon and title
        icon = "✏️" if self.existing_schedule else "➕"
        title_text = f"{icon} {self.translator.translate('schedule_dialog_edit_header') if self.existing_schedule else self.translator.translate('schedule_dialog_create_header')}"
        
        title_label = ctk.CTkLabel(header_frame, text=title_text,
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

        subtitle = self.translator.translate("schedule_dialog_edit_subtitle") if self.existing_schedule else self.translator.translate("schedule_dialog_create_subtitle")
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

        title_label = ctk.CTkLabel(header_frame, text=self.translator.translate("apps_to_block_card_title"),
                                  font=self.font_heading, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

        subtitle_label = ctk.CTkLabel(header_frame, text=self.translator.translate("apps_to_block_card_subtitle"),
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

        add_app_button = ctk.CTkButton(action_frame, text=self.translator.translate("add_app_button"),
                                      command=self._add_app_selector,
                                      font=self.font_body, fg_color=PRIMARY_BLUE,
                                      hover_color=PRIMARY_BLUE_HOVER, corner_radius=8,
                                      height=32)  # Smaller height
        add_app_button.pack(side="left", padx=(0, 8))

        browse_button = ctk.CTkButton(action_frame, text=self.translator.translate("browse_button_schedule"),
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

        title_label = ctk.CTkLabel(header_frame, text=self.translator.translate("schedule_details_card_title"),
                                  font=self.font_heading, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

        subtitle_label = ctk.CTkLabel(header_frame, text=self.translator.translate("schedule_details_card_subtitle"),
                                     font=self.font_small, text_color=TEXT_MUTED)
        subtitle_label.grid(row=1, column=0, sticky="w", pady=(4, 0))

        # Content frame
        content_frame = ctk.CTkFrame(datetime_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, sticky="ew", padx=16, pady=(0, 24))
        content_frame.grid_columnconfigure(0, weight=3)  # Give more space to the date column
        content_frame.grid_columnconfigure(1, weight=2)  # Give less space to the time column

        # Date selection with modern styling
        date_label = ctk.CTkLabel(content_frame, text=self.translator.translate("date_label"),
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
        
        locale_map = {
            "en": "en_US",
            "ru": "ru_RU"
        }
        calendar_locale = locale_map.get(self.translator.language, "en_US")

        # Compact DateEntry with proper sizing
        self.date_entry = DateEntry(date_container, width=12,
                                   borderwidth=0, date_pattern='y-mm-dd',
                                   selectmode='day', font=("Segoe UI", 11),
                                   locale=calendar_locale,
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
        time_label = ctk.CTkLabel(content_frame, text=self.translator.translate("time_range_label"),
                                 font=self.font_body_bold, text_color=TEXT_SECONDARY)
        time_label.grid(row=0, column=1, padx=12, pady=(20, 8), sticky="w")

        time_frame = ctk.CTkFrame(content_frame, fg_color="transparent")
        time_frame.grid(row=1, column=1, padx=12, pady=(0, 20), sticky="ew")
        # time_frame.grid_columnconfigure((0, 2), weight=1) # Remove weight to stop expansion

        # Start time
        start_container = ctk.CTkFrame(time_frame, fg_color=BG_MAIN, corner_radius=8)
        start_container.grid(row=0, column=0, padx=(0, 8)) # Removed sticky="ew"
        start_container.grid_columnconfigure(0, weight=1)

        self.start_time_entry = ctk.CTkEntry(start_container, placeholder_text=self.translator.translate("time_placeholder_start"),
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

        self.end_time_entry = ctk.CTkEntry(end_container, placeholder_text=self.translator.translate("time_placeholder_end"),
                                          width=80, # Set fixed width
                                          font=self.font_body, fg_color="transparent",
                                          border_width=0, text_color=TEXT_PRIMARY,
                                          placeholder_text_color=TEXT_MUTED, justify="center")
        self.end_time_entry.grid(row=0, column=0, padx=12, pady=8, sticky="ew")

        # --- Recurring Events Section ---
        self._create_recurring_section(content_frame)

    def _create_recurring_section(self, parent):
        """Creates the recurring events configuration section."""
        # Recurring events toggle
        recurring_label = ctk.CTkLabel(parent, text=self.translator.translate("recurring_options_label"),
                                      font=self.font_body_bold, text_color=TEXT_SECONDARY)
        recurring_label.grid(row=2, column=0, columnspan=2, padx=12, pady=(24, 8), sticky="w")

        # Main recurring container
        self.recurring_container = ctk.CTkFrame(parent, fg_color=BG_MAIN, corner_radius=8,
                                               border_width=1, border_color=BORDER_LIGHT)
        self.recurring_container.grid(row=3, column=0, columnspan=2, padx=12, pady=(0, 20), sticky="ew")
        self.recurring_container.grid_columnconfigure(0, weight=1)

        # Enable recurring checkbox
        recurring_header = ctk.CTkFrame(self.recurring_container, fg_color="transparent")
        recurring_header.grid(row=0, column=0, sticky="ew", padx=16, pady=12)
        recurring_header.grid_columnconfigure(0, weight=1)

        self.enable_recurring_checkbox = ctk.CTkCheckBox(
            recurring_header, text=self.translator.translate("recurring_checkbox"),
            font=self.font_body_bold, text_color=TEXT_PRIMARY,
            fg_color=PRIMARY_BLUE, hover_color=PRIMARY_BLUE_HOVER,
            command=self._toggle_recurring_options
        )
        self.enable_recurring_checkbox.grid(row=0, column=0, sticky="w")

        # Recurring options container (initially hidden)
        self.recurring_options_frame = ctk.CTkFrame(self.recurring_container, fg_color=BG_PANEL, corner_radius=8)
        self.recurring_options_frame.grid(row=1, column=0, sticky="ew", padx=16, pady=(0, 16))
        self.recurring_options_frame.grid_columnconfigure(0, weight=1)

        # Repeat everyday option
        everyday_frame = ctk.CTkFrame(self.recurring_options_frame, fg_color="transparent")
        everyday_frame.grid(row=0, column=0, sticky="ew", padx=12, pady=(12, 8))

        self.repeat_everyday_checkbox = ctk.CTkCheckBox(
            everyday_frame, text=self.translator.translate("repeat_every_day_checkbox"),
            font=self.font_body, text_color=TEXT_PRIMARY,
            fg_color=SUCCESS_GREEN, hover_color=SUCCESS_GREEN_HOVER,
            command=self._toggle_everyday_repeat
        )
        self.repeat_everyday_checkbox.grid(row=0, column=0, sticky="w")

        # Days of week selection
        days_label = ctk.CTkLabel(self.recurring_options_frame, text=self.translator.translate("repeat_every_label"),
                                 font=self.font_body_bold, text_color=TEXT_SECONDARY)
        days_label.grid(row=1, column=0, padx=12, pady=(8, 4), sticky="w")

        # Days checkboxes container
        self.days_frame = ctk.CTkFrame(self.recurring_options_frame, fg_color=BG_MAIN, corner_radius=6)
        self.days_frame.grid(row=2, column=0, sticky="ew", padx=12, pady=(0, 12))
        self.days_frame.grid_columnconfigure((0, 1, 2, 3, 4, 5, 6), weight=1)

        # Day of week checkboxes
        self.day_checkboxes = {}
        days_keys = ["day_mon", "day_tue", "day_wed", "day_thu", "day_fri", "day_sat", "day_sun"]
        
        for i, day_key in enumerate(days_keys):
            short_name = self.translator.translate(day_key)
            checkbox = ctk.CTkCheckBox(
                self.days_frame, text=short_name,
                font=self.font_small, text_color=TEXT_PRIMARY,
                fg_color=PRIMARY_PURPLE, hover_color=PRIMARY_PURPLE_HOVER,
                width=16, command=self._on_day_checkbox_change
            )
            checkbox.grid(row=0, column=i, padx=4, pady=8)
            self.day_checkboxes[i] = checkbox

        # Initially hide recurring options
        self.recurring_options_frame.grid_remove()

    def _toggle_recurring_options(self):
        """Shows/hides the recurring options based on checkbox state."""
        if self.enable_recurring_checkbox.get():
            self.recurring_options_frame.grid()
        else:
            self.recurring_options_frame.grid_remove()

    def _toggle_everyday_repeat(self):
        """When 'repeat everyday' is checked, disable day checkboxes and vice versa."""
        is_everyday = self.repeat_everyday_checkbox.get()
        
        for checkbox in self.day_checkboxes.values():
            if is_everyday:
                checkbox.deselect()
                checkbox.configure(state="disabled")
            else:
                checkbox.configure(state="normal")

    def _on_day_checkbox_change(self):
        """When any day checkbox changes, disable 'repeat everyday' if any day is selected."""
        any_day_selected = any(checkbox.get() for checkbox in self.day_checkboxes.values())
        
        if any_day_selected:
            self.repeat_everyday_checkbox.deselect()

    def _create_footer(self):
        """Creates the footer with action buttons."""
        footer_frame = ctk.CTkFrame(self, fg_color="transparent")
        footer_frame.grid(row=2, column=0, sticky="ew", padx=32, pady=(0, 32))

        button_container = ctk.CTkFrame(footer_frame, fg_color="transparent")
        button_container.pack(expand=True)

        # Cancel button
        cancel_button = ctk.CTkButton(button_container, text=self.translator.translate("cancel_button"),
                                     command=self.destroy, font=self.font_button,
                                     fg_color="transparent", border_width=2, border_color=TEXT_MUTED,
                                     text_color=TEXT_MUTED, hover_color=BG_CARD_HOVER,
                                     corner_radius=10, height=40, width=120)
        cancel_button.pack(side="left", padx=(0, 12))

        # Delete button (if editing)
        if self.existing_schedule:
            delete_button = ctk.CTkButton(button_container, text=self.translator.translate("delete_button"),
                                         command=self._delete, font=self.font_button,
                                         fg_color=DANGER_RED, hover_color=DANGER_RED_HOVER,
                                         corner_radius=10, height=40, width=120)
            delete_button.pack(side="left", padx=(0, 12))

        # Save button
        save_text = self.translator.translate("update_button") if self.existing_schedule else self.translator.translate("create_button")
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
            all_apps = [self.translator.translate("no_apps_tracked")]

        # Additional filtering to prevent selecting blocked programs (including ActivityBlocker itself)
        blocked_programs = self.app_logic._get_blocked_program_names() if hasattr(self.app_logic, '_get_blocked_program_names') else set()
        all_apps = [app for app in all_apps if app not in blocked_programs]

        # Only add app_to_select if it's not a blocked program
        if app_to_select and app_to_select not in all_apps and app_to_select not in blocked_programs:
            all_apps.insert(0, app_to_select)

        app_dropdown = ctk.CTkOptionMenu(selector_frame, values=all_apps,
                                        font=self.font_body, fg_color=BG_PANEL,
                                        button_color=PRIMARY_BLUE,
                                        button_hover_color=PRIMARY_BLUE_HOVER,
                                        dropdown_fg_color=BG_CARD,
                                        dropdown_hover_color=BG_CARD_HOVER,
                                        dropdown_text_color=TEXT_PRIMARY,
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
            messagebox.showwarning(self.translator.translate("warning_title"), self.translator.translate("at_least_one_app_warning"), parent=self)

    def _browse_for_app(self):
        filepath = filedialog.askopenfilename(filetypes=((self.translator.translate("executable_files"), "*.exe"),
                                                          (self.translator.translate("all_files"), "*.*")))
        if filepath:
            app_name = os.path.basename(filepath)
            # Prevent selecting blocked programs (including ActivityBlocker itself)
            blocked_programs = self.app_logic._get_blocked_program_names() if hasattr(self.app_logic, '_get_blocked_program_names') else set()
            if app_name in blocked_programs:
                messagebox.showerror(self.translator.translate("error_title"),
                                   self.translator.translate("cannot_block_self_error"),
                                   parent=self)
                return
            self._add_app_selector(app_to_select=app_name)

    def _populate_fields(self, prefilled_time):
        """Populates the time fields and recurring options."""
        if self.existing_schedule:
            self.start_time_entry.insert(0, self.existing_schedule.get("start_time", ""))
            self.end_time_entry.insert(0, self.existing_schedule.get("end_time", ""))
            
            # Populate recurring options
            is_recurring = self.existing_schedule.get("is_recurring", False)
            if is_recurring:
                self.enable_recurring_checkbox.select()
                self._toggle_recurring_options()  # Show recurring options
                
                repeat_everyday = self.existing_schedule.get("repeat_everyday", False)
                if repeat_everyday:
                    self.repeat_everyday_checkbox.select()
                    self._toggle_everyday_repeat()
                else:
                    # Set individual days
                    repeat_days = self.existing_schedule.get("repeat_days", [])
                    for day_index in repeat_days:
                        if day_index in self.day_checkboxes:
                            self.day_checkboxes[day_index].select()
        elif prefilled_time:
            self.start_time_entry.insert(0, prefilled_time)



    def _delete(self):
        if not self.existing_schedule:
            return
            
        is_recurring = self.existing_schedule.get("is_recurring", False)
        recurring_group_id = self.existing_schedule.get("recurring_group_id")
        
        if is_recurring and recurring_group_id:
            # For recurring events, ask if user wants to delete this instance or all instances
            from tkinter import messagebox as mb
            
            # Create custom dialog for deletion options
            delete_dialog = ctk.CTkToplevel(self)
            delete_dialog.title(self.translator.translate("delete_recurring_dialog_title"))
            delete_dialog.geometry("400x200")
            delete_dialog.configure(fg_color=BG_MAIN)
            delete_dialog.transient(self)
            delete_dialog.grab_set()
            
            # Center the dialog
            delete_dialog.update_idletasks()
            x = self.winfo_x() + (self.winfo_width() // 2) - (delete_dialog.winfo_width() // 2)
            y = self.winfo_y() + (self.winfo_height() // 2) - (delete_dialog.winfo_height() // 2)
            delete_dialog.geometry(f"400x200+{x}+{y}")
            
            # Set custom icon and dark title bar for the delete dialog
            delete_dialog.after(50, lambda: set_window_icon_and_dark_mode(delete_dialog))
            
            # Dialog content
            main_frame = ctk.CTkFrame(delete_dialog, fg_color="transparent")
            main_frame.pack(expand=True, fill="both", padx=20, pady=20)
            main_frame.grid_columnconfigure(0, weight=1)
            
            title_label = ctk.CTkLabel(main_frame, text=f"🗑️ {self.translator.translate('delete_recurring_dialog_title')}",
                                      font=self.font_heading, text_color=TEXT_PRIMARY)
            title_label.grid(row=0, column=0, pady=(0, 16))
            
            info_label = ctk.CTkLabel(main_frame, 
                                     text=self.translator.translate("delete_recurring_prompt"),
                                     font=self.font_body, text_color=TEXT_SECONDARY, wraplength=350)
            info_label.grid(row=1, column=0, pady=(0, 20))
            
            # Buttons frame
            buttons_frame = ctk.CTkFrame(main_frame, fg_color="transparent")
            buttons_frame.grid(row=2, column=0, sticky="ew")
            buttons_frame.grid_columnconfigure((0, 1, 2), weight=1)
            
            delete_result = {"action": None}
            
            def delete_this_only():
                delete_result["action"] = "delete_single"
                delete_dialog.destroy()
            
            def delete_all():
                delete_result["action"] = "delete_all"
                delete_dialog.destroy()
            
            def cancel_delete():
                delete_result["action"] = "cancel"
                delete_dialog.destroy()
            
            # Cancel button
            cancel_btn = ctk.CTkButton(buttons_frame, text=self.translator.translate("cancel_button"), width=100,
                                      command=cancel_delete, font=self.font_body,
                                      fg_color="transparent", border_width=2, border_color=TEXT_MUTED,
                                      text_color=TEXT_MUTED, hover_color=BG_CARD_HOVER)
            cancel_btn.grid(row=0, column=0, padx=5)
            
            # Delete this instance button
            delete_single_btn = ctk.CTkButton(buttons_frame, text=self.translator.translate("delete_this_only_button"), width=120,
                                             command=delete_this_only, font=self.font_body,
                                             fg_color=WARNING_ORANGE, hover_color="#D97706")
            delete_single_btn.grid(row=0, column=1, padx=5)
            
            # Delete all instances button
            delete_all_btn = ctk.CTkButton(buttons_frame, text=self.translator.translate("delete_all_button"), width=100,
                                          command=delete_all, font=self.font_body,
                                          fg_color=DANGER_RED, hover_color=DANGER_RED_HOVER)
            delete_all_btn.grid(row=0, column=2, padx=5)
            
            # Wait for user choice
            delete_dialog.wait_window()
            
            if delete_result["action"] == "delete_single":
                self.result = {"action": "delete_single", "id": self.existing_schedule["id"]}
                self.destroy()
            elif delete_result["action"] == "delete_all":
                self.result = {"action": "delete_all", "recurring_group_id": recurring_group_id}
                self.destroy()
            # If cancel, do nothing
            
        else:
            # Regular non-recurring event
            if messagebox.askyesno(self.translator.translate("confirm_delete_title"), self.translator.translate("confirm_delete_prompt"), parent=self):
                self.result = {"action": "delete", "id": self.existing_schedule["id"]}
                self.destroy()

    def _save(self):
        app_names = [selector[1].get() for selector in self.app_selectors]
        app_names = [name for name in app_names if name and "No apps" not in name]
        if not app_names:
            messagebox.showerror(self.translator.translate("error_title"), self.translator.translate("select_one_app_error"), parent=self)
            return

        date_str = self.date_entry.get_date().strftime("%Y-%m-%d")
        start_time_input = self.start_time_entry.get()
        end_time_input = self.end_time_entry.get()

        try:
            # Normalize time inputs to ensure consistent HH:MM format
            start_time = normalize_time_input(start_time_input)
            end_time = normalize_time_input(end_time_input)

            # Validate that start time is before end time
            if start_time >= end_time:
                messagebox.showerror(self.translator.translate("error_title"), self.translator.translate("start_before_end_error"), parent=self)
                return
        except ValueError as e:
            messagebox.showerror(self.translator.translate("error_title"), str(e), parent=self)
            return

        # Collect recurring data
        is_recurring = self.enable_recurring_checkbox.get()
        
        if is_recurring:
            repeat_everyday = self.repeat_everyday_checkbox.get()
            
            if repeat_everyday:
                # If repeat everyday is selected
                repeat_days = list(range(7))  # All days (0=Monday, 6=Sunday)
            else:
                # Collect selected days
                repeat_days = [i for i, checkbox in self.day_checkboxes.items() if checkbox.get()]
                
                if not repeat_days:
                    messagebox.showerror(self.translator.translate("error_title"), self.translator.translate("select_one_day_error"), parent=self)
                    return

        self.result = {
            "app_names": app_names, 
            "date": date_str, 
            "start_time": start_time, 
            "end_time": end_time,
            "is_recurring": is_recurring
        }
        
        if is_recurring:
            self.result["repeat_everyday"] = repeat_everyday
            self.result["repeat_days"] = repeat_days
            
            # If editing an existing recurring event, preserve the recurring_group_id
            if self.existing_schedule and self.existing_schedule.get("recurring_group_id"):
                self.result["recurring_group_id"] = self.existing_schedule["recurring_group_id"]
        
        if self.existing_schedule:
            self.result["id"] = self.existing_schedule["id"]
        self.destroy()

    def get_input(self):
        self.wait_window()
        return self.result