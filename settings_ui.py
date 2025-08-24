import customtkinter as ctk
import json
import os
from tkinter import messagebox

# --- Style Constants (Mirrored from UI.py for consistency) ---
BG_MAIN = "#1E1E1E"
BG_PANEL = "#2C2C2C"
ACCENT_TEAL = "#00BFA6"
ACCENT_TEAL_HOVER = "#00A794"
TEXT_HEAD = "#FFFFFF"
TEXT_BODY = "#EAEAEA"
TEXT_SECONDARY = "#A0A0A0"

SETTINGS_FILE = "settings.json"

class SettingsUI(ctk.CTkFrame):
    def __init__(self, master, app_logic, **kwargs):
        super().__init__(master, fg_color="transparent", **kwargs)
        self.app_logic = app_logic # Store the AppLogic instance
        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure(0, weight=0) # Title row
        self.grid_rowconfigure(1, weight=0) # AFK settings row
        self.grid_rowconfigure(2, weight=0) # Daily Reset settings row
        self.grid_rowconfigure(3, weight=0) # Save button row
        self.grid_rowconfigure(4, weight=1) # Spacer row (expands to fill)

        # --- Define Fonts (Mirrored from UI.py) ---
        self.font_head = ctk.CTkFont(size=20, weight="bold")
        self.font_body_bold = ctk.CTkFont(size=14, weight="bold")
        self.font_body = ctk.CTkFont(size=14)
        self.font_small = ctk.CTkFont(size=12)

        # --- Settings Title ---
        title_label = ctk.CTkLabel(self, text="Application Settings", font=self.font_head, text_color=TEXT_HEAD)
        title_label.grid(row=0, column=0, padx=20, pady=(20, 10), sticky="w")

        # --- AFK Timeout Section ---
        afk_section_frame = ctk.CTkFrame(self, fg_color=BG_PANEL, corner_radius=12)
        afk_section_frame.grid(row=1, column=0, padx=20, pady=10, sticky="ew")
        afk_section_frame.grid_columnconfigure(0, weight=0) # Checkbox
        afk_section_frame.grid_columnconfigure(1, weight=1) # Label for AFK timeout
        afk_section_frame.grid_columnconfigure(2, weight=0) # Entry
        afk_section_frame.grid_columnconfigure(3, weight=0) # Seconds label

        self.afk_enabled_var = ctk.BooleanVar(value=True)
        self.afk_checkbox = ctk.CTkCheckBox(afk_section_frame, text="Enable AFK Timeout",
                                            variable=self.afk_enabled_var, command=self._toggle_afk_entry,
                                            font=self.font_body, text_color=TEXT_BODY,
                                            checkbox_height=18, checkbox_width=18, border_width=2,
                                            fg_color=ACCENT_TEAL, hover_color=ACCENT_TEAL_HOVER)
        self.afk_checkbox.grid(row=0, column=0, padx=(15, 10), pady=10, sticky="w")

        self.afk_label = ctk.CTkLabel(afk_section_frame, text="Timeout after:",
                                      font=self.font_body, text_color=TEXT_BODY)
        self.afk_label.grid(row=0, column=1, padx=(10, 5), pady=10, sticky="e")

        self.afk_timeout_entry = ctk.CTkEntry(afk_section_frame, width=80,
                                            font=self.font_body, fg_color=BG_MAIN, border_width=0,
                                            text_color=TEXT_BODY, corner_radius=8)
        self.afk_timeout_entry.grid(row=0, column=2, padx=(0, 5), pady=10, sticky="ew")

        self.afk_seconds_label = ctk.CTkLabel(afk_section_frame, text="seconds of inactivity",
                                              font=self.font_body, text_color=TEXT_BODY)
        self.afk_seconds_label.grid(row=0, column=3, padx=(0, 15), pady=10, sticky="w")

        # --- Daily Reset Section ---
        daily_reset_section_frame = ctk.CTkFrame(self, fg_color=BG_PANEL, corner_radius=12)
        daily_reset_section_frame.grid(row=2, column=0, padx=20, pady=10, sticky="ew")
        daily_reset_section_frame.grid_columnconfigure(0, weight=0) # Checkbox
        daily_reset_section_frame.grid_columnconfigure(1, weight=1) # Label for reset time
        daily_reset_section_frame.grid_columnconfigure(2, weight=0) # Hour entry
        daily_reset_section_frame.grid_columnconfigure(3, weight=0) # Separator
        daily_reset_section_frame.grid_columnconfigure(4, weight=0) # Minute entry
        daily_reset_section_frame.grid_columnconfigure(5, weight=0) # HH:MM label

        self.daily_reset_enabled_var = ctk.BooleanVar(value=True)
        self.daily_reset_checkbox = ctk.CTkCheckBox(daily_reset_section_frame, text="Enable Daily Timer Reset",
                                                    variable=self.daily_reset_enabled_var, command=self._toggle_daily_reset_entries,
                                                    font=self.font_body, text_color=TEXT_BODY,
                                                    checkbox_height=18, checkbox_width=18, border_width=2,
                                                    fg_color=ACCENT_TEAL, hover_color=ACCENT_TEAL_HOVER)
        self.daily_reset_checkbox.grid(row=0, column=0, padx=(15, 10), pady=10, sticky="w")

        self.daily_reset_label = ctk.CTkLabel(daily_reset_section_frame, text="Reset at:",
                                              font=self.font_body, text_color=TEXT_BODY)
        self.daily_reset_label.grid(row=0, column=1, padx=(10, 5), pady=10, sticky="e")

        self.daily_reset_hour_entry = ctk.CTkEntry(daily_reset_section_frame, width=40,
                                                   font=self.font_body, fg_color=BG_MAIN, border_width=0,
                                                   text_color=TEXT_BODY, corner_radius=8)
        self.daily_reset_hour_entry.grid(row=0, column=2, padx=(0, 2), pady=10, sticky="ew")
        self.daily_reset_hour_entry.insert(0, "00")

        self.daily_reset_separator_label = ctk.CTkLabel(daily_reset_section_frame, text=":",
                                                        font=self.font_body_bold, text_color=TEXT_BODY)
        self.daily_reset_separator_label.grid(row=0, column=3, pady=10)

        self.daily_reset_minute_entry = ctk.CTkEntry(daily_reset_section_frame, width=40,
                                                    font=self.font_body, fg_color=BG_MAIN, border_width=0,
                                                    text_color=TEXT_BODY, corner_radius=8)
        self.daily_reset_minute_entry.grid(row=0, column=4, padx=(2, 5), pady=10, sticky="ew")
        self.daily_reset_minute_entry.insert(0, "00")

        self.daily_reset_format_label = ctk.CTkLabel(daily_reset_section_frame, text="(HH:MM)",
                                                     font=self.font_small, text_color=TEXT_SECONDARY)
        self.daily_reset_format_label.grid(row=0, column=5, padx=(0, 15), pady=10, sticky="w")

        # --- Save Button ---
        self.save_button = ctk.CTkButton(self, text="Save Settings", command=self._save_settings,
                                          font=self.font_body_bold, fg_color=ACCENT_TEAL,
                                          hover_color=ACCENT_TEAL_HOVER, corner_radius=8,
                                          height=35)
        self.save_button.grid(row=3, column=0, pady=(10, 20), padx=20, sticky="ew")

        # Initialize settings and UI state
        self.load_settings()
        self._toggle_afk_entry() # Set initial state based on loaded settings
        self._toggle_daily_reset_entries() # Set initial state for daily reset entries

    def _toggle_afk_entry(self):
        if self.afk_enabled_var.get():
            self.afk_timeout_entry.configure(state="normal", fg_color=BG_MAIN, text_color=TEXT_BODY)
            self.afk_label.configure(state="normal", text_color=TEXT_BODY)
            self.afk_seconds_label.configure(state="normal", text_color=TEXT_BODY)
        else:
            self.afk_timeout_entry.configure(state="disabled", fg_color=BG_MAIN, text_color=TEXT_SECONDARY)
            self.afk_label.configure(state="disabled", text_color=TEXT_SECONDARY)
            self.afk_seconds_label.configure(state="disabled", text_color=TEXT_SECONDARY)

    def _toggle_daily_reset_entries(self):
        if self.daily_reset_enabled_var.get():
            self.daily_reset_hour_entry.configure(state="normal", fg_color=BG_MAIN, text_color=TEXT_BODY)
            self.daily_reset_minute_entry.configure(state="normal", fg_color=BG_MAIN, text_color=TEXT_BODY)
            self.daily_reset_label.configure(state="normal", text_color=TEXT_BODY)
            self.daily_reset_separator_label.configure(state="normal", text_color=TEXT_BODY)
            self.daily_reset_format_label.configure(state="normal", text_color=TEXT_SECONDARY)
        else:
            self.daily_reset_hour_entry.configure(state="disabled", fg_color=BG_MAIN, text_color=TEXT_SECONDARY)
            self.daily_reset_minute_entry.configure(state="disabled", fg_color=BG_MAIN, text_color=TEXT_SECONDARY)
            self.daily_reset_label.configure(state="disabled", text_color=TEXT_SECONDARY)
            self.daily_reset_separator_label.configure(state="disabled", text_color=TEXT_SECONDARY)
            self.daily_reset_format_label.configure(state="disabled", text_color=TEXT_SECONDARY)

    def _save_settings(self):
        """
        Gathers settings from the UI and tells AppLogic to handle the save.
        This prevents this UI class from overwriting the settings file directly.
        """
        try:
            # --- Validate user input before saving ---
            timeout_str = self.afk_timeout_entry.get()
            hour_str = self.daily_reset_hour_entry.get()
            minute_str = self.daily_reset_minute_entry.get()

            if not (timeout_str.isdigit() and hour_str.isdigit() and minute_str.isdigit()):
                messagebox.showerror("Invalid Input", "Timeout, hour, and minute must be whole numbers.")
                return

            hour = int(hour_str)
            minute = int(minute_str)

            if not (0 <= hour <= 23 and 0 <= minute <= 59):
                messagebox.showerror("Invalid Time", "Please enter a valid time (Hour: 0-23, Minute: 0-59).")
                return

            # --- Gather settings into a dictionary ---
            settings_to_save = {
                "afk_enabled": self.afk_enabled_var.get(),
                "afk_timeout": int(timeout_str),
                "daily_reset_enabled": self.daily_reset_enabled_var.get(),
                "daily_reset_hour": hour,
                "daily_reset_minute": minute
            }

            # --- Call the safe save method in AppLogic ---
            self.app_logic.save_general_settings(settings_to_save)

            messagebox.showinfo("Success", "Settings have been saved successfully.")

        except Exception as e:
            messagebox.showerror("Error", f"An unexpected error occurred while saving settings:\n{e}")

    def load_settings(self):
        if os.path.exists(SETTINGS_FILE):
            with open(SETTINGS_FILE, "r") as f:
                try:
                    settings = json.load(f)
                    # Load AFK settings
                    self.afk_enabled_var.set(settings.get("afk_enabled", True))
                    timeout = settings.get("afk_timeout", 60)
                    self.afk_timeout_entry.delete(0, "end")
                    self.afk_timeout_entry.insert(0, str(timeout))
                    # Load Daily Reset settings
                    self.daily_reset_enabled_var.set(settings.get("daily_reset_enabled", True))
                    reset_hour = settings.get("daily_reset_hour", 0)
                    reset_minute = settings.get("daily_reset_minute", 0)
                    self.daily_reset_hour_entry.delete(0, "end")
                    self.daily_reset_hour_entry.insert(0, f"{reset_hour:02d}")
                    self.daily_reset_minute_entry.delete(0, "end")
                    self.daily_reset_minute_entry.insert(0, f"{reset_minute:02d}")

                except json.JSONDecodeError:
                    print(f"Error reading {SETTINGS_FILE}. Using default settings.")
                    self._set_default_settings()
        else:
            self._set_default_settings()

    def _set_default_settings(self):
        # Default AFK settings
        self.afk_enabled_var.set(True)
        self.afk_timeout_entry.delete(0, "end")
        self.afk_timeout_entry.insert(0, "60")
        # Default Daily Reset settings
        self.daily_reset_enabled_var.set(True)
        self.daily_reset_hour_entry.delete(0, "end")
        self.daily_reset_hour_entry.insert(0, "00")
        self.daily_reset_minute_entry.delete(0, "end")
        self.daily_reset_minute_entry.insert(0, "00")
