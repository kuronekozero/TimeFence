import customtkinter as ctk
import json
import os
import hashlib # For password hashing
from tkinter import messagebox

class PasswordInputDialog(ctk.CTkToplevel):
    def __init__(self, parent, title="Enter Password", prompt="", **kwargs):
        super().__init__(parent, **kwargs)
        self.title(title)
        self.geometry("300x150")
        self.grab_set()
        self.lift()

        # Center the window
        self.update_idletasks()
        x = parent.winfo_x() + (parent.winfo_width() // 2) - (self.winfo_width() // 2)
        y = parent.winfo_y() + (parent.winfo_height() // 2) - (self.winfo_height() // 2)
        self.geometry(f"300x150+{x}+{y}")

        self.password = None

        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure((0, 1, 2), weight=0)

        self.label = ctk.CTkLabel(self, text=prompt, font=ctk.CTkFont(size=14))
        self.label.grid(row=0, column=0, padx=20, pady=(20, 10), sticky="ew")

        self.entry = ctk.CTkEntry(self, show="*", placeholder_text="Password")
        self.entry.grid(row=1, column=0, padx=20, pady=(0, 10), sticky="ew")
        self.entry.bind("<Return>", lambda event=None: self.ok_action())

        button_frame = ctk.CTkFrame(self, fg_color="transparent")
        button_frame.grid(row=2, column=0, padx=20, pady=(0, 10), sticky="ew")
        button_frame.grid_columnconfigure((0, 1), weight=1)

        ok_button = ctk.CTkButton(button_frame, text="OK", command=self.ok_action, fg_color="#00BFA6", hover_color="#00A794")
        ok_button.grid(row=0, column=0, padx=(0, 10), sticky="ew")

        cancel_button = ctk.CTkButton(button_frame, text="Cancel", command=self.cancel_action, fg_color="#D32F2F", hover_color="#B71C1C")
        cancel_button.grid(row=0, column=1, padx=(10, 0), sticky="ew")

        self.entry.focus_set()

    def ok_action(self):
        self.password = self.entry.get()
        self.destroy()

    def cancel_action(self):
        self.password = None
        self.destroy()

    def get_input(self):
        self.master.wait_window(self) # wait for the window to close
        return self.password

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

        # --- Password Protection Section (New) ---
        password_section_frame = ctk.CTkFrame(self, fg_color=BG_PANEL, corner_radius=12)
        password_section_frame.grid(row=3, column=0, padx=20, pady=10, sticky="ew")
        password_section_frame.grid_columnconfigure((0, 1), weight=1)

        self.password_enabled_var = ctk.BooleanVar(value=False)
        self.password_checkbox = ctk.CTkCheckBox(password_section_frame, text="Enable Password for Timer Removal",
                                                 variable=self.password_enabled_var, command=self._toggle_password_entries,
                                                 font=self.font_body, text_color=TEXT_BODY,
                                                 checkbox_height=18, checkbox_width=18, border_width=2,
                                                 fg_color=ACCENT_TEAL, hover_color=ACCENT_TEAL_HOVER)
        self.password_checkbox.grid(row=0, column=0, columnspan=2, padx=15, pady=10, sticky="w")

        self.new_password_label = ctk.CTkLabel(password_section_frame, text="New Password:",
                                              font=self.font_body, text_color=TEXT_BODY)
        self.new_password_label.grid(row=1, column=0, padx=(15, 5), pady=(5, 0), sticky="w")

        self.new_password_entry = ctk.CTkEntry(password_section_frame, placeholder_text="Enter new password",
                                               font=self.font_body, fg_color=BG_MAIN, border_width=0,
                                               text_color=TEXT_BODY, corner_radius=8, show="*")
        self.new_password_entry.grid(row=2, column=0, padx=(15, 5), pady=(0, 10), sticky="ew")

        self.confirm_password_label = ctk.CTkLabel(password_section_frame, text="Confirm Password:",
                                                   font=self.font_body, text_color=TEXT_BODY)
        self.confirm_password_label.grid(row=1, column=1, padx=(5, 15), pady=(5, 0), sticky="w")

        self.confirm_password_entry = ctk.CTkEntry(password_section_frame, placeholder_text="Confirm new password",
                                                   font=self.font_body, fg_color=BG_MAIN, border_width=0,
                                                   text_color=TEXT_BODY, corner_radius=8, show="*")
        self.confirm_password_entry.grid(row=2, column=1, padx=(5, 15), pady=(0, 10), sticky="ew")

        # ✨ NEW: Checkbox for password protection on settings access
        self.settings_password_enabled_var = ctk.BooleanVar(value=False)
        self.settings_password_checkbox = ctk.CTkCheckBox(password_section_frame, text="Ask for password when opening settings",
                                                         variable=self.settings_password_enabled_var,
                                                         font=self.font_body, text_color=TEXT_BODY,
                                                         checkbox_height=18, checkbox_width=18, border_width=2,
                                                         fg_color=ACCENT_TEAL, hover_color=ACCENT_TEAL_HOVER)
        self.settings_password_checkbox.grid(row=3, column=0, columnspan=2, padx=15, pady=(10, 15), sticky="w") # Adjust pady for spacing

        # --- Save Button ---
        self.save_button = ctk.CTkButton(self, text="Save Settings", command=self._save_settings,
                                          font=self.font_body_bold, fg_color=ACCENT_TEAL,
                                          hover_color=ACCENT_TEAL_HOVER, corner_radius=8,
                                          height=35)
        self.save_button.grid(row=4, column=0, pady=(10, 20), padx=20, sticky="ew")

        # Initialize settings and UI state
        self.load_settings()
        self._toggle_afk_entry() # Set initial state based on loaded settings
        self._toggle_daily_reset_entries() # Set initial state for daily reset entries
        self._toggle_password_entries() # Set initial state for password entries
        # No specific toggle needed for settings_password_checkbox as it doesn't enable/disable other widgets

        self._has_unsaved_changes = False # Initialize the dirty flag
        self._bind_widgets_for_changes()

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

    def _toggle_password_entries(self):
        if self.password_enabled_var.get():
            self.new_password_entry.configure(state="normal", fg_color=BG_MAIN, text_color=TEXT_BODY)
            self.confirm_password_entry.configure(state="normal", fg_color=BG_MAIN, text_color=TEXT_BODY)
            self.new_password_label.configure(state="normal", text_color=TEXT_BODY)
            self.confirm_password_label.configure(state="normal", text_color=TEXT_BODY)
            self.settings_password_checkbox.configure(state="normal", text_color=TEXT_BODY)
        else:
            self.new_password_entry.configure(state="disabled", fg_color=BG_MAIN, text_color=TEXT_SECONDARY)
            self.confirm_password_entry.configure(state="disabled", fg_color=BG_MAIN, text_color=TEXT_SECONDARY)
            self.new_password_label.configure(state="disabled", text_color=TEXT_SECONDARY)
            self.confirm_password_label.configure(state="disabled", text_color=TEXT_SECONDARY)
            
            # If password protection for timer removal is disabled, disable and uncheck settings password protection
            self.settings_password_checkbox.configure(state="disabled", text_color=TEXT_SECONDARY)
            self.settings_password_enabled_var.set(False)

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

            # --- Password Protection Validation ---
            password_enabled = self.password_enabled_var.get()
            new_password = self.new_password_entry.get()
            confirm_password = self.confirm_password_entry.get()
            hashed_password_to_save = self.app_logic.hashed_password # Start with existing hashed password

            if password_enabled:
                # Case 1: Password protection is enabled
                if not new_password and not confirm_password:
                    # If password fields are empty, but password protection is enabled, and a password already exists,
                    # then assume the user is not trying to change the password, and keep the existing one.
                    if self.app_logic.hashed_password:
                        pass # Keep existing password
                    else:
                        # If password protection is enabled, but no password exists and fields are empty, require a new password.
                        messagebox.showerror("Password Error", "New password and confirmation cannot be empty when enabling protection.")
                        return
                elif new_password != confirm_password:
                    messagebox.showerror("Password Error", "New password and confirmation do not match.")
                    return
                elif new_password and confirm_password: # Only hash if new password is provided
                    hashed_password_to_save = self.app_logic._hash_password(new_password) # Hash the new password

            elif not password_enabled and self.app_logic.password_enabled: # User is trying to disable password protection
                dialog = PasswordInputDialog(self, title="Confirm Password", prompt="Enter current password to disable protection:")
                current_password_input = dialog.get_input()
                
                if not self.app_logic._verify_password(current_password_input, self.app_logic.hashed_password):
                    messagebox.showerror("Authentication Failed", "Incorrect password. Cannot disable protection.")
                    # Re-enable the checkbox as the action was denied
                    self.password_enabled_var.set(True)
                    self._toggle_password_entries()
                    return
                hashed_password_to_save = None # Clear password if successfully disabled
            else: # Password remains disabled, or was never set
                hashed_password_to_save = None

            # --- Gather settings into a dictionary ---
            settings_to_save = {
                "afk_enabled": self.afk_enabled_var.get(),
                "afk_timeout": int(timeout_str),
                "daily_reset_enabled": self.daily_reset_enabled_var.get(),
                "daily_reset_hour": hour,
                "daily_reset_minute": minute,
                "password_enabled": password_enabled,
                "hashed_password": hashed_password_to_save,
                "settings_password_enabled": self.settings_password_enabled_var.get() # Add new setting to save
            }

            # --- Call the safe save method in AppLogic ---
            self.app_logic.save_general_settings(settings_to_save)

            messagebox.showinfo("Success", "Settings have been saved successfully.")
            self._has_unsaved_changes = False # Reset dirty flag after saving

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

                    # Load Password Protection settings
                    self.password_enabled_var.set(settings.get("password_enabled", False))
                    self.new_password_entry.delete(0, "end") # Always clear on load, never display hashed password
                    self.confirm_password_entry.delete(0, "end") # Always clear on load
                    self.settings_password_enabled_var.set(settings.get("settings_password_enabled", False)) # Load new setting

                except json.JSONDecodeError:
                    print(f"Error reading {SETTINGS_FILE}. Using default settings.")
                    self._set_default_settings()
        else:
            self._set_default_settings()
        self._has_unsaved_changes = False # Ensure flag is false after loading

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

        # Default Password Protection settings
        self.password_enabled_var.set(False)
        self.new_password_entry.delete(0, "end")
        self.confirm_password_entry.delete(0, "end")
        self.settings_password_enabled_var.set(False) # Set default for new setting
        self._has_unsaved_changes = False # Ensure flag is false after setting defaults

    def _on_setting_changed(self, *args):
        self._has_unsaved_changes = True
        print("Unsaved changes detected!") # For debugging

    def _bind_widgets_for_changes(self):
        # Bind all relevant widgets to detect changes
        self.afk_enabled_var.trace_add("write", self._on_setting_changed)
        self.afk_timeout_entry.bind("<KeyRelease>", self._on_setting_changed)
        self.daily_reset_enabled_var.trace_add("write", self._on_setting_changed)
        self.daily_reset_hour_entry.bind("<KeyRelease>", self._on_setting_changed)
        self.daily_reset_minute_entry.bind("<KeyRelease>", self._on_setting_changed)
        self.password_enabled_var.trace_add("write", self._on_setting_changed)
        self.new_password_entry.bind("<KeyRelease>", self._on_setting_changed)
        self.confirm_password_entry.bind("<KeyRelease>", self._on_setting_changed)
        self.settings_password_enabled_var.trace_add("write", self._on_setting_changed)

    def has_unsaved_changes(self):
        return self._has_unsaved_changes

    def show_unsaved_changes_dialog(self):
        dialog = UnsavedChangesDialog(self, "Unsaved Changes", "You have unsaved changes. Do you want to save them?")
        return dialog.get_result()


class UnsavedChangesDialog(ctk.CTkToplevel):
    def __init__(self, parent, title, prompt, **kwargs):
        super().__init__(parent, **kwargs)
        self.title(title)
        self.geometry("350x180")
        self.grab_set()
        self.lift()

        # Center the window
        self.update_idletasks()
        x = parent.winfo_x() + (parent.winfo_width() // 2) - (self.winfo_width() // 2)
        y = parent.winfo_y() + (parent.winfo_height() // 2) - (self.winfo_height() // 2)
        self.geometry(f"350x180+{x}+{y}")

        self.result = None # To store 'save', 'discard', or 'cancel'

        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure((0, 1, 2), weight=0)

        label = ctk.CTkLabel(self, text=prompt, font=ctk.CTkFont(size=14, weight="bold"), wraplength=300)
        label.grid(row=0, column=0, padx=20, pady=(20, 10), sticky="ew")

        button_frame = ctk.CTkFrame(self, fg_color="transparent")
        button_frame.grid(row=1, column=0, padx=20, pady=(0, 10), sticky="ew")
        button_frame.grid_columnconfigure((0, 1, 2), weight=1)

        save_button = ctk.CTkButton(button_frame, text="Save & Leave", command=self._save_and_leave_action, fg_color=ACCENT_TEAL, hover_color=ACCENT_TEAL_HOVER)
        save_button.grid(row=0, column=0, padx=(0, 5), sticky="ew")

        discard_button = ctk.CTkButton(button_frame, text="Discard Changes", command=self._discard_changes_action, fg_color="#D32F2F", hover_color="#B71C1C")
        discard_button.grid(row=0, column=1, padx=5, sticky="ew")

        return_button = ctk.CTkButton(button_frame, text="Return", command=self._return_to_settings_action, fg_color=TEXT_SECONDARY, hover_color="#808080")
        return_button.grid(row=0, column=2, padx=(5, 0), sticky="ew")

    def _save_and_leave_action(self):
        self.result = "save"
        self.destroy()

    def _discard_changes_action(self):
        self.result = "discard"
        self.destroy()

    def _return_to_settings_action(self):
        self.result = "return"
        self.destroy()

    def get_result(self):
        self.master.wait_window(self)
        return self.result
