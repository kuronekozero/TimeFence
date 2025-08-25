import customtkinter as ctk
import json
import os
import hashlib # For password hashing
from tkinter import messagebox

class PasswordInputDialog(ctk.CTkToplevel):
    def __init__(self, parent, title="Enter Password", prompt="", **kwargs):
        super().__init__(parent, **kwargs)
        self.title(title)
        self.geometry("400x220")
        self.configure(fg_color=BG_MAIN)
        self.grab_set()
        self.lift()

        # Center the window
        self.update_idletasks()
        x = parent.winfo_x() + (parent.winfo_width() // 2) - (self.winfo_width() // 2)
        y = parent.winfo_y() + (parent.winfo_height() // 2) - (self.winfo_height() // 2)
        self.geometry(f"400x220+{x}+{y}")

        self.password = None

        # Modern typography
        self.font_title = ctk.CTkFont(family="Segoe UI", size=18, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=14, weight="normal")
        self.font_button = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")

        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure((0, 1, 2, 3), weight=0)

        # Modern header with icon
        header_frame = ctk.CTkFrame(self, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        
        title_label = ctk.CTkLabel(header_frame, text=f"🔐 {title}", 
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

        # Prompt message
        self.label = ctk.CTkLabel(self, text=prompt, font=self.font_body, 
                                 text_color=TEXT_SECONDARY, wraplength=350)
        self.label.grid(row=1, column=0, padx=24, pady=(0, 16), sticky="ew")

        # Modern password entry
        entry_container = ctk.CTkFrame(self, fg_color=BG_CARD, corner_radius=12)
        entry_container.grid(row=2, column=0, padx=24, pady=(0, 20), sticky="ew")
        entry_container.grid_columnconfigure(0, weight=1)

        self.entry = ctk.CTkEntry(entry_container, show="*", placeholder_text="Enter your password",
                                 font=self.font_body, fg_color=BG_PANEL, border_width=0,
                                 text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                 corner_radius=8, height=40)
        self.entry.grid(row=0, column=0, padx=16, pady=12, sticky="ew")
        self.entry.bind("<Return>", lambda event=None: self.ok_action())

        # Modern button layout
        button_frame = ctk.CTkFrame(self, fg_color="transparent")
        button_frame.grid(row=3, column=0, padx=24, pady=(0, 24), sticky="ew")
        button_frame.grid_columnconfigure((0, 1), weight=1)

        cancel_button = ctk.CTkButton(button_frame, text="✖️ Cancel", command=self.cancel_action, 
                                     font=self.font_button, fg_color="transparent", 
                                     border_width=2, border_color=DANGER_RED,
                                     text_color=DANGER_RED, hover_color=BG_CARD_HOVER,
                                     corner_radius=10, height=40)
        cancel_button.grid(row=0, column=0, padx=(0, 8), sticky="ew")

        ok_button = ctk.CTkButton(button_frame, text="✅ Confirm", command=self.ok_action, 
                                 font=self.font_button, fg_color=SUCCESS_GREEN, 
                                 hover_color=SUCCESS_GREEN_HOVER,
                                 corner_radius=10, height=40)
        ok_button.grid(row=0, column=1, padx=(8, 0), sticky="ew")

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

SETTINGS_FILE = "settings.json"

class SettingsUI(ctk.CTkFrame):
    def __init__(self, master, app_logic, **kwargs):
        super().__init__(master, fg_color="transparent", **kwargs)
        self.app_logic = app_logic  # Store the AppLogic instance
        
        # Modern grid layout
        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure(0, weight=0)  # Header (fixed at top)
        self.grid_rowconfigure(1, weight=1)  # Scrollable content (expands)

        # --- Enhanced Typography System ---
        self.font_title = ctk.CTkFont(family="Segoe UI", size=24, weight="bold")
        self.font_heading = ctk.CTkFont(family="Segoe UI", size=18, weight="bold")
        self.font_subheading = ctk.CTkFont(family="Segoe UI", size=16, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=14, weight="normal")
        self.font_body_medium = ctk.CTkFont(family="Segoe UI", size=13, weight="normal")
        self.font_small = ctk.CTkFont(family="Segoe UI", size=12, weight="normal")
        self.font_button = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")
        self.font_label = ctk.CTkFont(family="Segoe UI", size=12, weight="bold")

        # --- Modern Page Header (Fixed) ---
        self._create_page_header()
        
        # --- Scrollable Content Container ---
        self._create_scrollable_content()

    def _create_page_header(self):
        """Creates a modern page header with title and description."""
        header_frame = ctk.CTkFrame(self, fg_color="transparent", height=100)
        header_frame.grid(row=0, column=0, sticky="ew", padx=32, pady=(32, 24))
        header_frame.grid_columnconfigure(0, weight=1)
        
        title_label = ctk.CTkLabel(header_frame, text="⚙️ Application Settings",
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")
        
        desc_label = ctk.CTkLabel(header_frame, text="Configure your preferences and security settings",
                                 font=self.font_body, text_color=TEXT_MUTED)
        desc_label.grid(row=1, column=0, sticky="w", pady=(4, 0))

    def _create_scrollable_content(self):
        """Creates a scrollable container for all settings cards."""
        # Create scrollable frame
        self.scrollable_frame = ctk.CTkScrollableFrame(
            self, 
            fg_color="transparent",
            corner_radius=0,
            scrollbar_button_color=PRIMARY_BLUE,
            scrollbar_button_hover_color=PRIMARY_BLUE_HOVER
        )
        self.scrollable_frame.grid(row=1, column=0, sticky="nsew", padx=(16, 0), pady=(0, 16))
        self.scrollable_frame.grid_columnconfigure(0, weight=1)
        
        # Add all settings cards to the scrollable frame
        self._create_notification_settings_card()
        self._create_afk_settings_card()
        self._create_daily_reset_card()
        self._create_password_settings_card()
        self._create_action_buttons()

    def _create_notification_settings_card(self):
        """Creates the advanced notification settings card with sound and multiple notifications."""
        # Main card container
        notification_card = ctk.CTkFrame(self.scrollable_frame, fg_color=BG_CARD, corner_radius=16,
                                       border_width=1, border_color=BORDER_LIGHT)
        notification_card.grid(row=0, column=0, padx=32, pady=(16, 16), sticky="ew")
        notification_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(notification_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        
        header_icon = ctk.CTkLabel(header_frame, text="🔔", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text="Notification System",
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(12, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text="Get warned before applications are blocked with customizable timing and sound",
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(notification_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(0, weight=1)

        # Master enable/disable
        self.notifications_enabled_var = ctk.BooleanVar(value=True)
        self.notifications_checkbox = ctk.CTkCheckBox(content_frame, text="📢 Enable Notification Warnings",
                                                     variable=self.notifications_enabled_var, 
                                                     command=self._toggle_notification_entries,
                                                     font=self.font_body, text_color=TEXT_SECONDARY,
                                                     checkbox_height=20, checkbox_width=20, border_width=2,
                                                     fg_color=PRIMARY_BLUE, hover_color=PRIMARY_BLUE_HOVER,
                                                     corner_radius=6)
        self.notifications_checkbox.grid(row=0, column=0, padx=20, pady=(20, 16), sticky="w")

        # Sound settings
        sound_frame = ctk.CTkFrame(content_frame, fg_color="transparent")
        sound_frame.grid(row=1, column=0, padx=20, pady=(0, 16), sticky="ew")
        
        self.sound_enabled_var = ctk.BooleanVar(value=True)
        self.sound_checkbox = ctk.CTkCheckBox(sound_frame, text="🔊 Play notification sound",
                                             variable=self.sound_enabled_var,
                                             font=self.font_body, text_color=TEXT_SECONDARY,
                                             checkbox_height=18, checkbox_width=18, border_width=2,
                                             fg_color=SUCCESS_GREEN, hover_color=SUCCESS_GREEN_HOVER,
                                             corner_radius=6)
        self.sound_checkbox.grid(row=0, column=0, sticky="w")

        # Notification times section
        times_label = ctk.CTkLabel(content_frame, text="⏰ Notification Times",
                                  font=self.font_subheading, text_color=TEXT_PRIMARY)
        times_label.grid(row=2, column=0, padx=20, pady=(16, 8), sticky="w")
        
        times_subtitle = ctk.CTkLabel(content_frame, text="Set multiple warning times (minutes before block)",
                                     font=self.font_small, text_color=TEXT_MUTED)
        times_subtitle.grid(row=3, column=0, padx=20, pady=(0, 12), sticky="w")

        # Scrollable frame for notification times
        self.notification_times_frame = ctk.CTkScrollableFrame(content_frame, fg_color=BG_MAIN, 
                                                              corner_radius=8, height=120)
        self.notification_times_frame.grid(row=4, column=0, padx=20, pady=(0, 16), sticky="ew")
        self.notification_times_frame.grid_columnconfigure(0, weight=1)

        # Notification times tracking
        self.notification_time_widgets = []
        self.notification_times_values = [5]  # Default: warn 5 minutes before
        
        # Add/Remove buttons
        buttons_frame = ctk.CTkFrame(content_frame, fg_color="transparent")
        buttons_frame.grid(row=5, column=0, padx=20, pady=(0, 20), sticky="ew")
        buttons_frame.grid_columnconfigure(1, weight=1)
        
        add_button = ctk.CTkButton(buttons_frame, text="➕ Add Warning Time", 
                                  command=self._add_notification_time,
                                  font=self.font_button, fg_color=PRIMARY_BLUE,
                                  hover_color=PRIMARY_BLUE_HOVER, corner_radius=8, height=32, width=150)
        add_button.grid(row=0, column=0, sticky="w")
        
        # Initialize with default notification time
        self._create_notification_time_widgets()

    def _create_notification_time_widgets(self):
        """Create widgets for all notification times."""
        # Clear existing widgets
        for widget_set in self.notification_time_widgets:
            for widget in widget_set.values():
                widget.destroy()
        self.notification_time_widgets.clear()
        
        # Create widgets for each notification time
        for i, time_value in enumerate(self.notification_times_values):
            self._create_single_notification_time_widget(i, time_value)

    def _create_single_notification_time_widget(self, index, time_value):
        """Create a single notification time entry widget."""
        # Main container for this notification time
        time_container = ctk.CTkFrame(self.notification_times_frame, fg_color=BG_CARD, corner_radius=8)
        time_container.grid(row=index, column=0, padx=8, pady=4, sticky="ew")
        time_container.grid_columnconfigure(1, weight=1)
        
        # Time input
        time_entry = ctk.CTkEntry(time_container, width=80, height=32,
                                 font=self.font_body, fg_color=BG_PANEL, border_width=1,
                                 border_color=BORDER_LIGHT, text_color=TEXT_PRIMARY,
                                 corner_radius=6, justify="center")
        time_entry.grid(row=0, column=0, padx=12, pady=8)
        time_entry.insert(0, str(time_value))
        time_entry.bind("<KeyRelease>", lambda e, idx=index: self._on_notification_time_changed(idx))
        
        # Label
        label = ctk.CTkLabel(time_container, text="minutes before block",
                           font=self.font_body, text_color=TEXT_SECONDARY)
        label.grid(row=0, column=1, padx=(8, 12), pady=8, sticky="w")
        
        # Remove button (only show if there's more than one)
        remove_button = ctk.CTkButton(time_container, text="🗑️", width=32, height=32,
                                     command=lambda idx=index: self._remove_notification_time(idx),
                                     font=self.font_button, fg_color=DANGER_RED,
                                     hover_color=DANGER_RED_HOVER, corner_radius=6)
        remove_button.grid(row=0, column=2, padx=(8, 12), pady=8)
        
        # Store widgets
        widget_set = {
            'container': time_container,
            'entry': time_entry,
            'label': label,
            'remove_button': remove_button
        }
        self.notification_time_widgets.append(widget_set)
        
        # Update remove button visibility
        self._update_remove_buttons_visibility()

    def _add_notification_time(self):
        """Add a new notification time entry."""
        # Add new default time (1 minute if empty, otherwise 1 less than minimum)
        if self.notification_times_values:
            min_time = min(self.notification_times_values)
            new_time = max(1, min_time - 1)
        else:
            new_time = 1
        
        self.notification_times_values.append(new_time)
        self._create_notification_time_widgets()
        self._on_setting_changed()

    def _remove_notification_time(self, index):
        """Remove a notification time entry."""
        if len(self.notification_times_values) > 1:  # Keep at least one
            del self.notification_times_values[index]
            self._create_notification_time_widgets()
            self._on_setting_changed()

    def _on_notification_time_changed(self, index):
        """Handle when a notification time value is changed."""
        try:
            widget_set = self.notification_time_widgets[index]
            new_value = int(widget_set['entry'].get())
            if new_value >= 1:  # Minimum 1 minute
                self.notification_times_values[index] = new_value
                self._on_setting_changed()
        except (ValueError, IndexError):
            pass  # Invalid input, ignore

    def _update_remove_buttons_visibility(self):
        """Show/hide remove buttons based on number of notification times."""
        show_remove = len(self.notification_time_widgets) > 1
        for widget_set in self.notification_time_widgets:
            if show_remove:
                widget_set['remove_button'].grid()
            else:
                widget_set['remove_button'].grid_remove()

    def _create_afk_settings_card(self):
        """Creates the AFK timeout settings card with modern styling."""
        # Main card container
        afk_card = ctk.CTkFrame(self.scrollable_frame, fg_color=BG_CARD, corner_radius=16, 
                               border_width=1, border_color=BORDER_LIGHT)
        afk_card.grid(row=1, column=0, padx=32, pady=(16, 16), sticky="ew")
        afk_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(afk_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        
        header_icon = ctk.CTkLabel(header_frame, text="💤", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text="AFK Detection",
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(12, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text="Pause tracking when you're away from keyboard",
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(afk_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(1, weight=1)

        # AFK Enable checkbox
        self.afk_enabled_var = ctk.BooleanVar(value=True)
        self.afk_checkbox = ctk.CTkCheckBox(content_frame, text="🔄 Enable AFK Detection",
                                           variable=self.afk_enabled_var, command=self._toggle_afk_entry,
                                           font=self.font_body, text_color=TEXT_SECONDARY,
                                           checkbox_height=20, checkbox_width=20, border_width=2,
                                           fg_color=PRIMARY_BLUE, hover_color=PRIMARY_BLUE_HOVER,
                                           corner_radius=6)
        self.afk_checkbox.grid(row=0, column=0, columnspan=3, padx=20, pady=(20, 16), sticky="w")

        # Timeout settings
        self.afk_label = ctk.CTkLabel(content_frame, text="⏱️ Timeout after:",
                                     font=self.font_body, text_color=TEXT_SECONDARY)
        self.afk_label.grid(row=1, column=0, padx=(20, 12), pady=(0, 20), sticky="w")

        timeout_container = ctk.CTkFrame(content_frame, fg_color=BG_MAIN, corner_radius=8)
        timeout_container.grid(row=1, column=1, padx=(0, 12), pady=(0, 20), sticky="ew")
        timeout_container.grid_columnconfigure(0, weight=1)

        self.afk_timeout_entry = ctk.CTkEntry(timeout_container, width=80, height=36,
                                             font=self.font_body, fg_color="transparent", border_width=0,
                                             text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                             corner_radius=6, placeholder_text="60")
        self.afk_timeout_entry.grid(row=0, column=0, padx=12, pady=6, sticky="ew")

        self.afk_seconds_label = ctk.CTkLabel(content_frame, text="seconds of inactivity",
                                             font=self.font_body, text_color=TEXT_SECONDARY)
        self.afk_seconds_label.grid(row=1, column=2, padx=(0, 20), pady=(0, 20), sticky="w")

    def _create_daily_reset_card(self):
        """Creates the daily reset settings card with modern styling."""
        # Main card container
        reset_card = ctk.CTkFrame(self.scrollable_frame, fg_color=BG_CARD, corner_radius=16,
                                 border_width=1, border_color=BORDER_LIGHT)
        reset_card.grid(row=2, column=0, padx=32, pady=(0, 16), sticky="ew")
        reset_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(reset_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        
        header_icon = ctk.CTkLabel(header_frame, text="🔄", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text="Daily Reset",
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(12, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text="Automatically reset usage timers each day",
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(reset_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(2, weight=1)

        # Daily reset enable checkbox
        self.daily_reset_enabled_var = ctk.BooleanVar(value=True)
        self.daily_reset_checkbox = ctk.CTkCheckBox(content_frame, text="🗓️ Enable Daily Timer Reset",
                                                   variable=self.daily_reset_enabled_var, 
                                                   command=self._toggle_daily_reset_entries,
                                                   font=self.font_body, text_color=TEXT_SECONDARY,
                                                   checkbox_height=20, checkbox_width=20, border_width=2,
                                                   fg_color=PRIMARY_PURPLE, hover_color=PRIMARY_PURPLE_HOVER,
                                                   corner_radius=6)
        self.daily_reset_checkbox.grid(row=0, column=0, columnspan=6, padx=20, pady=(20, 16), sticky="w")

        # Reset time settings
        self.daily_reset_label = ctk.CTkLabel(content_frame, text="⏰ Reset at:",
                                             font=self.font_body, text_color=TEXT_SECONDARY)
        self.daily_reset_label.grid(row=1, column=0, padx=(20, 16), pady=(0, 20), sticky="w")

        # Time input container
        time_container = ctk.CTkFrame(content_frame, fg_color=BG_MAIN, corner_radius=8)
        time_container.grid(row=1, column=1, padx=(0, 12), pady=(0, 20), sticky="w")
        time_container.grid_columnconfigure((0, 2), weight=0)

        self.daily_reset_hour_entry = ctk.CTkEntry(time_container, width=50, height=36,
                                                  font=self.font_body, fg_color="transparent", border_width=0,
                                                  text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                                  corner_radius=6, justify="center")
        self.daily_reset_hour_entry.grid(row=0, column=0, padx=8, pady=6)
        self.daily_reset_hour_entry.insert(0, "00")

        self.daily_reset_separator_label = ctk.CTkLabel(time_container, text=":",
                                                       font=self.font_subheading, text_color=TEXT_ACCENT)
        self.daily_reset_separator_label.grid(row=0, column=1, pady=6)

        self.daily_reset_minute_entry = ctk.CTkEntry(time_container, width=50, height=36,
                                                    font=self.font_body, fg_color="transparent", border_width=0,
                                                    text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                                    corner_radius=6, justify="center")
        self.daily_reset_minute_entry.grid(row=0, column=2, padx=8, pady=6)
        self.daily_reset_minute_entry.insert(0, "00")

        self.daily_reset_format_label = ctk.CTkLabel(content_frame, text="(24-hour format)",
                                                    font=self.font_small, text_color=TEXT_MUTED)
        self.daily_reset_format_label.grid(row=1, column=2, padx=(0, 20), pady=(0, 20), sticky="w")

    def _create_password_settings_card(self):
        """Creates the password protection settings card with modern styling."""
        # Main card container
        password_card = ctk.CTkFrame(self.scrollable_frame, fg_color=BG_CARD, corner_radius=16,
                                    border_width=1, border_color=BORDER_LIGHT)
        password_card.grid(row=3, column=0, padx=32, pady=(0, 16), sticky="ew")
        password_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(password_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        
        header_icon = ctk.CTkLabel(header_frame, text="🔐", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text="Security Settings",
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(12, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text="Protect your settings and timer controls with a password",
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(password_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure((0, 1), weight=1)

        # Password protection enable checkbox
        self.password_enabled_var = ctk.BooleanVar(value=False)
        self.password_checkbox = ctk.CTkCheckBox(content_frame, text="🛡️ Enable Password Protection for Timer Removal",
                                               variable=self.password_enabled_var, command=self._toggle_password_entries,
                                               font=self.font_body, text_color=TEXT_SECONDARY,
                                               checkbox_height=20, checkbox_width=20, border_width=2,
                                               fg_color=WARNING_ORANGE, hover_color="#D97706",
                                               corner_radius=6)
        self.password_checkbox.grid(row=0, column=0, columnspan=2, padx=20, pady=(20, 20), sticky="w")

        # Password fields section
        passwords_frame = ctk.CTkFrame(content_frame, fg_color="transparent")
        passwords_frame.grid(row=1, column=0, columnspan=2, padx=20, pady=(0, 16), sticky="ew")
        passwords_frame.grid_columnconfigure((0, 1), weight=1)

        # New password
        self.new_password_label = ctk.CTkLabel(passwords_frame, text="🔑 New Password:",
                                              font=self.font_body, text_color=TEXT_SECONDARY)
        self.new_password_label.grid(row=0, column=0, padx=(0, 12), pady=(0, 8), sticky="w")

        password_container = ctk.CTkFrame(passwords_frame, fg_color=BG_MAIN, corner_radius=8)
        password_container.grid(row=1, column=0, padx=(0, 12), pady=(0, 12), sticky="ew")
        password_container.grid_columnconfigure(0, weight=1)

        self.new_password_entry = ctk.CTkEntry(password_container, placeholder_text="Enter new password",
                                              font=self.font_body, fg_color="transparent", border_width=0,
                                              text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                              corner_radius=6, show="*", height=36)
        self.new_password_entry.grid(row=0, column=0, padx=12, pady=8, sticky="ew")

        # Confirm password
        self.confirm_password_label = ctk.CTkLabel(passwords_frame, text="✅ Confirm Password:",
                                                  font=self.font_body, text_color=TEXT_SECONDARY)
        self.confirm_password_label.grid(row=0, column=1, padx=(12, 0), pady=(0, 8), sticky="w")

        confirm_container = ctk.CTkFrame(passwords_frame, fg_color=BG_MAIN, corner_radius=8)
        confirm_container.grid(row=1, column=1, padx=(12, 0), pady=(0, 12), sticky="ew")
        confirm_container.grid_columnconfigure(0, weight=1)

        self.confirm_password_entry = ctk.CTkEntry(confirm_container, placeholder_text="Confirm new password",
                                                  font=self.font_body, fg_color="transparent", border_width=0,
                                                  text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                                  corner_radius=6, show="*", height=36)
        self.confirm_password_entry.grid(row=0, column=0, padx=12, pady=8, sticky="ew")

        # Settings access protection
        self.settings_password_enabled_var = ctk.BooleanVar(value=False)
        self.settings_password_checkbox = ctk.CTkCheckBox(content_frame, text="🔒 Require password to access settings",
                                                         variable=self.settings_password_enabled_var,
                                                         font=self.font_body, text_color=TEXT_SECONDARY,
                                                         checkbox_height=20, checkbox_width=20, border_width=2,
                                                         fg_color=DANGER_RED, hover_color=DANGER_RED_HOVER,
                                                         corner_radius=6)
        self.settings_password_checkbox.grid(row=2, column=0, columnspan=2, padx=20, pady=(0, 20), sticky="w")

    def _create_action_buttons(self):
        """Creates the action buttons section with modern styling."""
        # Action buttons container
        action_frame = ctk.CTkFrame(self.scrollable_frame, fg_color="transparent")
        action_frame.grid(row=4, column=0, padx=32, pady=(16, 32), sticky="ew")
        action_frame.grid_columnconfigure(1, weight=1)

        # Save button
        self.save_button = ctk.CTkButton(action_frame, text="💾 Save All Settings", command=self._save_settings,
                                        font=self.font_button, fg_color=SUCCESS_GREEN,
                                        hover_color=SUCCESS_GREEN_HOVER, corner_radius=12,
                                        height=48, width=200)
        self.save_button.grid(row=0, column=0, sticky="w")

        # Status label (for feedback)
        self.status_label = ctk.CTkLabel(action_frame, text="", font=self.font_body_medium, text_color=TEXT_MUTED)
        self.status_label.grid(row=0, column=1, padx=(20, 0), sticky="w")

        # Initialize settings and UI state after all components are created
        self.load_settings()
        self._toggle_notification_entries()  # Set initial state for notification entries
        self._toggle_afk_entry()  # Set initial state based on loaded settings
        self._toggle_daily_reset_entries()  # Set initial state for daily reset entries
        self._toggle_password_entries()  # Set initial state for password entries
        # No specific toggle needed for settings_password_checkbox as it doesn't enable/disable other widgets

        self._has_unsaved_changes = False  # Initialize the dirty flag
        self._bind_widgets_for_changes()

    def _toggle_notification_entries(self):
        """Toggle notification entries based on checkbox state with modern styling."""
        enabled = self.notifications_enabled_var.get()
        
        # Toggle sound checkbox
        if hasattr(self, 'sound_checkbox'):
            self.sound_checkbox.configure(state="normal" if enabled else "disabled",
                                         text_color=TEXT_SECONDARY if enabled else TEXT_MUTED)
        
        # Toggle notification times widgets
        if hasattr(self, 'notification_time_widgets'):
            for widget_set in self.notification_time_widgets:
                entry_state = "normal" if enabled else "disabled"
                text_color = TEXT_PRIMARY if enabled else TEXT_MUTED
                label_color = TEXT_SECONDARY if enabled else TEXT_MUTED
                
                widget_set['entry'].configure(state=entry_state, text_color=text_color)
                widget_set['label'].configure(text_color=label_color)
                
                # Disable/enable remove button
                if enabled:
                    widget_set['remove_button'].configure(state="normal")
                else:
                    widget_set['remove_button'].configure(state="disabled")

    def _toggle_afk_entry(self):
        """Toggle AFK timeout entry based on checkbox state with modern styling."""
        if self.afk_enabled_var.get():
            self.afk_timeout_entry.configure(state="normal", text_color=TEXT_PRIMARY)
            self.afk_label.configure(text_color=TEXT_SECONDARY)
            self.afk_seconds_label.configure(text_color=TEXT_SECONDARY)
        else:
            self.afk_timeout_entry.configure(state="disabled", text_color=TEXT_MUTED)
            self.afk_label.configure(text_color=TEXT_MUTED)
            self.afk_seconds_label.configure(text_color=TEXT_MUTED)

    def _toggle_daily_reset_entries(self):
        """Toggle daily reset entries based on checkbox state with modern styling."""
        if self.daily_reset_enabled_var.get():
            self.daily_reset_hour_entry.configure(state="normal", text_color=TEXT_PRIMARY)
            self.daily_reset_minute_entry.configure(state="normal", text_color=TEXT_PRIMARY)
            self.daily_reset_label.configure(text_color=TEXT_SECONDARY)
            self.daily_reset_separator_label.configure(text_color=TEXT_ACCENT)
            self.daily_reset_format_label.configure(text_color=TEXT_MUTED)
        else:
            self.daily_reset_hour_entry.configure(state="disabled", text_color=TEXT_MUTED)
            self.daily_reset_minute_entry.configure(state="disabled", text_color=TEXT_MUTED)
            self.daily_reset_label.configure(text_color=TEXT_MUTED)
            self.daily_reset_separator_label.configure(text_color=TEXT_MUTED)
            self.daily_reset_format_label.configure(text_color=TEXT_MUTED)

    def _toggle_password_entries(self):
        """Toggle password entries based on checkbox state with modern styling."""
        if self.password_enabled_var.get():
            self.new_password_entry.configure(state="normal", text_color=TEXT_PRIMARY)
            self.confirm_password_entry.configure(state="normal", text_color=TEXT_PRIMARY)
            self.new_password_label.configure(text_color=TEXT_SECONDARY)
            self.confirm_password_label.configure(text_color=TEXT_SECONDARY)
            self.settings_password_checkbox.configure(state="normal", text_color=TEXT_SECONDARY)
        else:
            self.new_password_entry.configure(state="disabled", text_color=TEXT_MUTED)
            self.confirm_password_entry.configure(state="disabled", text_color=TEXT_MUTED)
            self.new_password_label.configure(text_color=TEXT_MUTED)
            self.confirm_password_label.configure(text_color=TEXT_MUTED)
            
            # If password protection for timer removal is disabled, disable and uncheck settings password protection
            self.settings_password_checkbox.configure(state="disabled", text_color=TEXT_MUTED)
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

            # Validate notification times
            notification_times = []
            for widget_set in self.notification_time_widgets:
                time_str = widget_set['entry'].get().strip()
                if not time_str.isdigit():
                    messagebox.showerror("Invalid Input", "All notification times must be whole numbers.")
                    return
                time_val = int(time_str)
                if time_val < 1:
                    messagebox.showerror("Invalid Input", "All notification times must be at least 1 minute.")
                    return
                notification_times.append(time_val)
            
            if not notification_times:
                messagebox.showerror("Invalid Input", "At least one notification time must be specified.")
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
                "notifications_enabled": self.notifications_enabled_var.get(),
                "notification_times": notification_times,
                "sound_enabled": self.sound_enabled_var.get(),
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

            # Show modern success feedback
            self.status_label.configure(text="✅ Settings saved successfully!", text_color=SUCCESS_GREEN)
            self.after(3000, lambda: self.status_label.configure(text=""))  # Clear after 3 seconds
            
            self._has_unsaved_changes = False  # Reset dirty flag after saving

        except Exception as e:
            # Show modern error feedback
            self.status_label.configure(text="❌ Error saving settings", text_color=DANGER_RED)
            messagebox.showerror("Error", f"An unexpected error occurred while saving settings:\n{e}")

    def load_settings(self):
        if os.path.exists(SETTINGS_FILE):
            with open(SETTINGS_FILE, "r") as f:
                try:
                    settings = json.load(f)
                    # Load Notification settings
                    self.notifications_enabled_var.set(settings.get("notifications_enabled", True))
                    self.sound_enabled_var.set(settings.get("sound_enabled", True))
                    
                    # Load notification times (handle both old and new format)
                    if "notification_times" in settings:
                        self.notification_times_values = settings["notification_times"]
                    elif "notification_minutes_before" in settings:
                        # Convert old format to new format
                        self.notification_times_values = [settings["notification_minutes_before"]]
                    else:
                        self.notification_times_values = [5]  # Default
                    
                    # Recreate notification time widgets with loaded values
                    self._create_notification_time_widgets()
                    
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
        # Default Notification settings
        self.notifications_enabled_var.set(True)
        self.sound_enabled_var.set(True)
        self.notification_times_values = [5]  # Default: 5 minutes before
        self._create_notification_time_widgets()
        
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
        self.notifications_enabled_var.trace_add("write", self._on_setting_changed)
        self.sound_enabled_var.trace_add("write", self._on_setting_changed)
        # Note: notification time entries are bound individually in _create_single_notification_time_widget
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
        self.geometry("450x240")
        self.configure(fg_color=BG_MAIN)
        self.grab_set()
        self.lift()

        # Center the window
        self.update_idletasks()
        x = parent.winfo_x() + (parent.winfo_width() // 2) - (self.winfo_width() // 2)
        y = parent.winfo_y() + (parent.winfo_height() // 2) - (self.winfo_height() // 2)
        self.geometry(f"450x240+{x}+{y}")

        self.result = None  # To store 'save', 'discard', or 'return'

        # Modern typography
        self.font_title = ctk.CTkFont(family="Segoe UI", size=18, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=14, weight="normal")
        self.font_button = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")

        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure((0, 1, 2), weight=0)

        # Modern header with icon
        header_frame = ctk.CTkFrame(self, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        
        title_label = ctk.CTkLabel(header_frame, text=f"⚠️ {title}",
                                  font=self.font_title, text_color=WARNING_ORANGE)
        title_label.grid(row=0, column=0, sticky="w")

        # Message content
        message_container = ctk.CTkFrame(self, fg_color=BG_CARD, corner_radius=12)
        message_container.grid(row=1, column=0, padx=24, pady=(0, 20), sticky="ew")
        
        label = ctk.CTkLabel(message_container, text=prompt, font=self.font_body, 
                            text_color=TEXT_SECONDARY, wraplength=380, justify="center")
        label.grid(row=0, column=0, padx=20, pady=16, sticky="ew")

        # Modern button layout
        button_frame = ctk.CTkFrame(self, fg_color="transparent")
        button_frame.grid(row=2, column=0, padx=24, pady=(0, 24), sticky="ew")
        button_frame.grid_columnconfigure((0, 1, 2), weight=1)

        save_button = ctk.CTkButton(button_frame, text="💾 Save & Leave", 
                                   command=self._save_and_leave_action,
                                   font=self.font_button, fg_color=SUCCESS_GREEN, 
                                   hover_color=SUCCESS_GREEN_HOVER,
                                   corner_radius=10, height=40)
        save_button.grid(row=0, column=0, padx=(0, 6), sticky="ew")

        discard_button = ctk.CTkButton(button_frame, text="🗑️ Discard", 
                                      command=self._discard_changes_action,
                                      font=self.font_button, fg_color=DANGER_RED, 
                                      hover_color=DANGER_RED_HOVER,
                                      corner_radius=10, height=40)
        discard_button.grid(row=0, column=1, padx=3, sticky="ew")

        return_button = ctk.CTkButton(button_frame, text="↩️ Return", 
                                     command=self._return_to_settings_action,
                                     font=self.font_button, fg_color="transparent", 
                                     border_width=2, border_color=TEXT_MUTED,
                                     text_color=TEXT_MUTED, hover_color=BG_CARD_HOVER,
                                     corner_radius=10, height=40)
        return_button.grid(row=0, column=2, padx=(6, 0), sticky="ew")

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
