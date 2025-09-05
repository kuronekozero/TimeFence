import customtkinter as ctk
import json
import os
import hashlib # For password hashing
from tkinter import messagebox
from autostart import autostart_manager
from watchdog import WatchdogManager

# Import shared icon utility from separate module
from icon_utils import set_window_icon_and_dark_mode

# Import delay manager
from delay import delay_manager

class PasswordInputDialog(ctk.CTkToplevel):
    def __init__(self, parent, title="Enter Password", prompt="", translator=None, **kwargs):
        super().__init__(parent, **kwargs)
        self.translator = translator if translator else lambda x: x # Simple fallback
        self.title(title)
        self.geometry("400x280")
        self.configure(fg_color=BG_MAIN)
        self.grab_set()
        self.lift()

        # Center the window
        self.update_idletasks()
        x = parent.winfo_x() + (parent.winfo_width() // 2) - (self.winfo_width() // 2)
        y = parent.winfo_y() + (parent.winfo_height() // 2) - (self.winfo_height() // 2)
        self.geometry(f"400x280+{x}+{y}")

        self.password = None

        # Modern typography
        self.font_title = ctk.CTkFont(family="Segoe UI", size=18, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=14, weight="normal")
        self.font_button = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")

        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure((0, 1, 2, 3), weight=0)

        # Modern header with icon
        header_frame = ctk.CTkFrame(self, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 20))
        
        title_label = ctk.CTkLabel(header_frame, text=f"🔐 {title}", 
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

        # Prompt message
        self.label = ctk.CTkLabel(self, text=prompt, font=self.font_body, 
                                 text_color=TEXT_SECONDARY, wraplength=350)
        self.label.grid(row=1, column=0, padx=24, pady=(0, 20), sticky="ew")

        # Modern password entry with toggle button
        entry_container = ctk.CTkFrame(self, fg_color=BG_CARD, corner_radius=12)
        entry_container.grid(row=2, column=0, padx=24, pady=(0, 24), sticky="ew")
        entry_container.grid_columnconfigure(0, weight=1)

        # Password entry frame with toggle button
        password_frame = ctk.CTkFrame(entry_container, fg_color="transparent")
        password_frame.grid(row=0, column=0, padx=16, pady=16, sticky="ew")
        password_frame.grid_columnconfigure(0, weight=1)

        self.entry = ctk.CTkEntry(password_frame, show="*", placeholder_text=self.translator.translate("password_dialog_placeholder"),
                                 font=self.font_body, fg_color="transparent", border_width=0,
                                 text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                 corner_radius=8, height=40)
        self.entry.grid(row=0, column=0, padx=(0, 8), pady=0, sticky="ew")
        self.entry.bind("<Return>", lambda event=None: self.ok_action())

        # Password visibility toggle button
        self.password_visible = False
        self.toggle_button = ctk.CTkButton(
            password_frame,
            text="○",
            command=self._toggle_password_visibility,
            font=("Segoe UI", 18, "bold"),  # Bold font for better visibility
            fg_color="transparent",
            hover_color=BG_PANEL,
            border_width=0,
            width=40,
            height=40,
            corner_radius=8,
            anchor="center"
        )
        self.toggle_button.grid(row=0, column=1, padx=(0, 0), pady=0)

        # Modern button layout
        button_frame = ctk.CTkFrame(self, fg_color="transparent")
        button_frame.grid(row=3, column=0, padx=24, pady=(0, 28), sticky="ew")
        button_frame.grid_columnconfigure((0, 1), weight=1)

        cancel_button = ctk.CTkButton(button_frame, text=self.translator.translate("password_dialog_cancel"), command=self.cancel_action, 
                                     font=self.font_button, fg_color="transparent", 
                                     border_width=2, border_color=DANGER_RED,
                                     text_color=DANGER_RED, hover_color=BG_CARD_HOVER,
                                     corner_radius=10, height=40)
        cancel_button.grid(row=0, column=0, padx=(0, 8), sticky="ew")

        ok_button = ctk.CTkButton(button_frame, text=self.translator.translate("password_dialog_confirm"), command=self.ok_action, 
                                 font=self.font_button, fg_color=SUCCESS_GREEN, 
                                 hover_color=SUCCESS_GREEN_HOVER,
                                 corner_radius=10, height=40)
        ok_button.grid(row=0, column=1, padx=(8, 0), sticky="ew")

        self.entry.focus_set()
        
        # Set custom icon and dark title bar after everything is created and positioned
        self.after(100, lambda: set_window_icon_and_dark_mode(self))

    def ok_action(self):
        self.password = self.entry.get()
        self.destroy()

    def cancel_action(self):
        self.password = None
        self.destroy()

    def _toggle_password_visibility(self):
        """Toggle password visibility."""
        if self.password_visible:
            self.entry.configure(show="*")
            self.toggle_button.configure(text="○")
            self.password_visible = False
        else:
            self.entry.configure(show="")
            self.toggle_button.configure(text="●")
            self.password_visible = True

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

# Settings are now handled securely by AppLogic using SecureSettingsManager

class SettingsUI(ctk.CTkFrame):
    def __init__(self, master, app_logic, **kwargs):
        super().__init__(master, fg_color="transparent", **kwargs)
        self.app_logic = app_logic  # Store the AppLogic instance
        self.translator = self.app_logic.translator
        self.watchdog_manager = WatchdogManager()  # Initialize watchdog manager
        self._scroll_detection_enabled = True
        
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
        
        # --- Floating Save Button (appears when not at bottom) ---
        self._create_floating_save_button()

    def _create_page_header(self):
        """Creates a modern page header with title and description."""
        header_frame = ctk.CTkFrame(self, fg_color="transparent", height=100)
        header_frame.grid(row=0, column=0, sticky="ew", padx=32, pady=(32, 24))
        header_frame.grid_columnconfigure(0, weight=1)
        
        title_label = ctk.CTkLabel(header_frame, text=self.translator.translate("settings_title"),
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")
        
        desc_label = ctk.CTkLabel(header_frame, text=self.translator.translate("settings_subtitle"),
                                 font=self.font_body, text_color=TEXT_MUTED)
        desc_label.grid(row=1, column=0, sticky="w", pady=(4, 0))

    def _create_scrollable_content(self):
        """Creates a scrollable container for all settings cards."""
        # Create scrollable frame (build off-screen, grid at end to avoid progressive draw)
        self.scrollable_frame = ctk.CTkScrollableFrame(
            self, 
            fg_color="transparent",
            corner_radius=0,
            scrollbar_button_color=PRIMARY_BLUE,
            scrollbar_button_hover_color=PRIMARY_BLUE_HOVER
        )
        self.scrollable_frame.grid_columnconfigure(0, weight=1)
        
        # Add all settings cards to the scrollable frame
        self._create_notification_settings_card()
        self._create_afk_settings_card()
        self._create_daily_reset_card()
        self._create_password_settings_card()
        self._create_language_settings_card()
        self._create_autostart_settings_card()
        self._create_background_run_settings_card()
        self._create_watchdog_settings_card()
        self._create_delay_settings_card()
        self._create_action_buttons()
        
        # Now that content is built, grid the scrollable frame once
        self.scrollable_frame.grid(row=1, column=0, sticky="nsew", padx=(16, 0), pady=(0, 16))

        # Bind scroll events to control floating save button visibility
        self._setup_scroll_detection()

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
        header_frame.grid_columnconfigure(1, weight=1)
        
        header_icon = ctk.CTkLabel(header_frame, text="🔔", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("notifications_card_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(8, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("notifications_card_subtitle"),
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(notification_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(0, weight=1)

        # Master enable/disable
        self.notifications_enabled_var = ctk.BooleanVar(value=True)
        self.notifications_checkbox = ctk.CTkCheckBox(content_frame, text=self.translator.translate("enable_notifications_checkbox"),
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
        self.sound_checkbox = ctk.CTkCheckBox(sound_frame, text=self.translator.translate("play_sound_checkbox"),
                                             variable=self.sound_enabled_var,
                                             font=self.font_body, text_color=TEXT_SECONDARY,
                                             checkbox_height=18, checkbox_width=18, border_width=2,
                                             fg_color=SUCCESS_GREEN, hover_color=SUCCESS_GREEN_HOVER,
                                             corner_radius=6)
        self.sound_checkbox.grid(row=0, column=0, sticky="w")

        # Notification times section
        times_label = ctk.CTkLabel(content_frame, text=self.translator.translate("notification_times_label"),
                                  font=self.font_subheading, text_color=TEXT_PRIMARY)
        times_label.grid(row=2, column=0, padx=20, pady=(16, 8), sticky="w")
        
        times_subtitle = ctk.CTkLabel(content_frame, text=self.translator.translate("notification_times_subtitle"),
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
        
        add_button = ctk.CTkButton(buttons_frame, text=self.translator.translate("add_warning_button"), 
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
        label = ctk.CTkLabel(time_container, text=self.translator.translate("minutes_before_block_label"),
                           font=self.font_body, text_color=TEXT_SECONDARY)
        label.grid(row=0, column=1, padx=(8, 12), pady=8, sticky="w")
        
        # Remove button (only show if there's more than one)
        remove_button = ctk.CTkButton(time_container, text="🗑️", width=32, height=32,
                                     command=lambda idx=index: self._remove_notification_time(idx),
                                     font=self.font_button, fg_color=DANGER_RED,
                                     hover_color=DANGER_RED_HOVER, corner_radius=6,
                                     anchor="center")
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
        header_frame.grid_columnconfigure(1, weight=1)
        
        header_icon = ctk.CTkLabel(header_frame, text="💤", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("afk_card_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(8, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("afk_card_subtitle"),
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(afk_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(1, weight=1)

        # AFK Enable checkbox
        self.afk_enabled_var = ctk.BooleanVar(value=True)
        self.afk_checkbox = ctk.CTkCheckBox(content_frame, text=self.translator.translate("enable_afk_checkbox"),
                                           variable=self.afk_enabled_var, command=self._toggle_afk_entry,
                                           font=self.font_body, text_color=TEXT_SECONDARY,
                                           checkbox_height=20, checkbox_width=20, border_width=2,
                                           fg_color=PRIMARY_BLUE, hover_color=PRIMARY_BLUE_HOVER,
                                           corner_radius=6)
        self.afk_checkbox.grid(row=0, column=0, columnspan=3, padx=20, pady=(20, 16), sticky="w")

        # Timeout settings
        self.afk_label = ctk.CTkLabel(content_frame, text=self.translator.translate("afk_timeout_label"),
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

        self.afk_seconds_label = ctk.CTkLabel(content_frame, text=self.translator.translate("afk_seconds_label"),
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
        header_frame.grid_columnconfigure(1, weight=1)
        
        header_icon = ctk.CTkLabel(header_frame, text="🔄", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("daily_reset_card_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(8, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("daily_reset_card_subtitle"),
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(reset_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(2, weight=1)

        # Daily reset enable checkbox
        self.daily_reset_enabled_var = ctk.BooleanVar(value=True)
        self.daily_reset_checkbox = ctk.CTkCheckBox(content_frame, text=self.translator.translate("enable_daily_reset_checkbox"),
                                                   variable=self.daily_reset_enabled_var, 
                                                   command=self._toggle_daily_reset_entries,
                                                   font=self.font_body, text_color=TEXT_SECONDARY,
                                                   checkbox_height=20, checkbox_width=20, border_width=2,
                                                   fg_color=PRIMARY_PURPLE, hover_color=PRIMARY_PURPLE_HOVER,
                                                   corner_radius=6)
        self.daily_reset_checkbox.grid(row=0, column=0, columnspan=6, padx=20, pady=(20, 16), sticky="w")

        # Reset time settings
        self.daily_reset_label = ctk.CTkLabel(content_frame, text=self.translator.translate("daily_reset_time_label"),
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

        self.daily_reset_format_label = ctk.CTkLabel(content_frame, text=self.translator.translate("daily_reset_format_label"),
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
        header_frame.grid_columnconfigure(1, weight=1)
        
        header_icon = ctk.CTkLabel(header_frame, text="🔐", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("global_password_card_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(8, 0))

        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("global_password_card_subtitle"),
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(password_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure((0, 1), weight=1)

        # Password protection enable checkbox
        self.password_enabled_var = ctk.BooleanVar(value=False)
        self.password_checkbox = ctk.CTkCheckBox(content_frame, text=self.translator.translate("enable_password_checkbox"),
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
        self.new_password_label = ctk.CTkLabel(passwords_frame, text=self.translator.translate("new_password_label"),
                                              font=self.font_body, text_color=TEXT_SECONDARY)
        self.new_password_label.grid(row=0, column=0, padx=(0, 12), pady=(0, 8), sticky="w")

        password_container = ctk.CTkFrame(passwords_frame, fg_color=BG_MAIN, corner_radius=8)
        password_container.grid(row=1, column=0, padx=(0, 12), pady=(0, 12), sticky="ew")
        password_container.grid_columnconfigure(0, weight=1)

        # New password entry with toggle button
        new_password_frame = ctk.CTkFrame(password_container, fg_color="transparent")
        new_password_frame.grid(row=0, column=0, padx=12, pady=8, sticky="ew")
        new_password_frame.grid_columnconfigure(0, weight=1)

        self.new_password_entry = ctk.CTkEntry(new_password_frame, placeholder_text=self.translator.translate("new_password_placeholder"),
                                              font=self.font_body, fg_color="transparent", border_width=0,
                                              text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                              corner_radius=6, show="*", height=36)
        self.new_password_entry.grid(row=0, column=0, padx=(0, 8), pady=0, sticky="ew")

        self.new_password_toggle = ctk.CTkButton(
            new_password_frame,
            text="○",
            command=self._toggle_new_password_visibility,
            font=("Segoe UI", 16, "bold"),  # Bold font for better visibility
            fg_color="transparent",
            hover_color=BG_PANEL,
            border_width=0,
            width=40,
            height=36,
            corner_radius=6,
            anchor="center"
        )
        self.new_password_toggle.grid(row=0, column=1, padx=(0, 0), pady=0)

        # Confirm password
        self.confirm_password_label = ctk.CTkLabel(passwords_frame, text=self.translator.translate("confirm_password_label"),
                                                  font=self.font_body, text_color=TEXT_SECONDARY)
        self.confirm_password_label.grid(row=0, column=1, padx=(12, 0), pady=(0, 8), sticky="w")

        confirm_container = ctk.CTkFrame(passwords_frame, fg_color=BG_MAIN, corner_radius=8)
        confirm_container.grid(row=1, column=1, padx=(12, 0), pady=(0, 12), sticky="ew")
        confirm_container.grid_columnconfigure(0, weight=1)

        # Confirm password entry with toggle button
        confirm_password_frame = ctk.CTkFrame(confirm_container, fg_color="transparent")
        confirm_password_frame.grid(row=0, column=0, padx=12, pady=8, sticky="ew")
        confirm_password_frame.grid_columnconfigure(0, weight=1)

        self.confirm_password_entry = ctk.CTkEntry(confirm_password_frame, placeholder_text=self.translator.translate("confirm_password_placeholder"),
                                                  font=self.font_body, fg_color="transparent", border_width=0,
                                                  text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                                  corner_radius=6, show="*", height=36)
        self.confirm_password_entry.grid(row=0, column=0, padx=(0, 8), pady=0, sticky="ew")

        self.confirm_password_toggle = ctk.CTkButton(
            confirm_password_frame,
            text="○",
            command=self._toggle_confirm_password_visibility,
            font=("Segoe UI", 16, "bold"),  # Bold font for better visibility
            fg_color="transparent",
            hover_color=BG_PANEL,
            border_width=0,
            width=40,
            height=36,
            corner_radius=6,
            anchor="center"
        )
        self.confirm_password_toggle.grid(row=0, column=1, padx=(0, 0), pady=0)

        # Global password protection description
        global_desc_label = ctk.CTkLabel(content_frame, text=self.translator.translate("global_password_description"),
                                         font=self.font_body_medium, text_color=TEXT_MUTED,
                                         wraplength=520, justify="left", anchor="w")
        global_desc_label.grid(row=2, column=0, columnspan=2, padx=20, pady=(0, 20), sticky="ew")

    def _create_language_settings_card(self):
        """Creates the language selection settings card."""
        # Main card container
        lang_card = ctk.CTkFrame(self.scrollable_frame, fg_color=BG_CARD, corner_radius=16,
                                   border_width=1, border_color=BORDER_LIGHT)
        lang_card.grid(row=4, column=0, padx=32, pady=(16, 16), sticky="ew")
        lang_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(lang_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        header_frame.grid_columnconfigure(1, weight=1)
        
        header_icon = ctk.CTkLabel(header_frame, text="🌐", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("language_settings_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(8, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("language_settings_subtitle"),
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(lang_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(0, weight=1)

        # --- Language Selection Dropdown ---
        
        # Get available languages from the languages directory
        lang_dir = os.path.join(os.path.dirname(os.path.realpath(__file__)), 'languages')
        available_lang_codes = [f.split('.')[0] for f in os.listdir(lang_dir) if f.endswith('.json')]
        
        # A mapping from language code to the translation key for its name
        self.lang_key_map = {
            "en": "language_option_english",
            "ru": "language_option_russian",
            "es": "language_option_spanish",
            "fr": "language_option_french",
            "ge": "language_option_german",
            "pt": "language_option_portuguese",
            "jp": "language_option_japanese",
            "ch": "language_option_chinese"
        }

        # Filter the map to only include available languages and create display names
        self.display_to_code_map = {}
        for code in available_lang_codes:
            if code in self.lang_key_map:
                display_name = self.translator.translate(self.lang_key_map[code])
                self.display_to_code_map[display_name] = code
        
        # The variable to hold the display name of the selected language
        self.language_display_var = ctk.StringVar()
        
        # Set the initial value for the dropdown
        current_lang_code = self.app_logic.language
        current_lang_key = self.lang_key_map.get(current_lang_code, "language_option_english")
        self.language_display_var.set(self.translator.translate(current_lang_key))

        # Create the OptionMenu
        lang_dropdown = ctk.CTkOptionMenu(
            content_frame,
            variable=self.language_display_var,
            values=list(self.display_to_code_map.keys()),
            font=self.font_body,
            fg_color=BG_MAIN,
            button_color=PRIMARY_BLUE,
            button_hover_color=PRIMARY_BLUE_HOVER,
            dropdown_fg_color=BG_PANEL,
            dropdown_hover_color=BG_CARD_HOVER,
            dropdown_text_color=TEXT_PRIMARY,
            corner_radius=12,
            height=40
        )
        lang_dropdown.grid(row=0, column=0, padx=20, pady=20, sticky="ew")

    def _create_autostart_settings_card(self):
        """Creates the autostart settings card with modern styling."""
        # Main card container
        autostart_card = ctk.CTkFrame(self.scrollable_frame, fg_color=BG_CARD, corner_radius=16,
                                    border_width=1, border_color=BORDER_LIGHT)
        autostart_card.grid(row=5, column=0, padx=32, pady=(16, 16), sticky="ew")
        autostart_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(autostart_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        header_frame.grid_columnconfigure(1, weight=1)
        
        header_icon = ctk.CTkLabel(header_frame, text="🚀", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("autostart_card_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(8, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("autostart_card_subtitle"),
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(autostart_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(0, weight=1)

        # Autostart enable checkbox
        self.autostart_enabled_var = ctk.BooleanVar(value=False)
        self.autostart_checkbox = ctk.CTkCheckBox(content_frame, text=self.translator.translate("enable_autostart_checkbox"),
                                                 variable=self.autostart_enabled_var, command=self._toggle_autostart_description,
                                                 font=self.font_body, text_color=TEXT_SECONDARY,
                                                 checkbox_height=20, checkbox_width=20, border_width=2,
                                                 fg_color=PRIMARY_PURPLE, hover_color=PRIMARY_PURPLE_HOVER,
                                                 corner_radius=6)
        self.autostart_checkbox.grid(row=0, column=0, padx=20, pady=(20, 16), sticky="w")

        # Description label that changes based on autostart state
        self.autostart_description_label = ctk.CTkLabel(content_frame, text=self.translator.translate("autostart_disabled_description"),
                                                       font=self.font_body_medium, text_color=TEXT_MUTED,
                                                       wraplength=520, justify="left", anchor="w")
        self.autostart_description_label.grid(row=1, column=0, padx=20, pady=(0, 20), sticky="ew")

    def _toggle_autostart_description(self):
        """Update the description label based on autostart checkbox state."""
        if self.autostart_enabled_var.get():
            self.autostart_description_label.configure(
                text=self.translator.translate("autostart_enabled_description"),
                text_color=TEXT_SECONDARY
            )
        else:
            self.autostart_description_label.configure(
                text=self.translator.translate("autostart_disabled_description"),
                text_color=TEXT_MUTED
            )

    def _create_background_run_settings_card(self):
        """Creates the background run settings card with modern styling."""
        # Main card container
        background_card = ctk.CTkFrame(self.scrollable_frame, fg_color=BG_CARD, corner_radius=16,
                                     border_width=1, border_color=BORDER_LIGHT)
        background_card.grid(row=6, column=0, padx=32, pady=(16, 16), sticky="ew")
        background_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(background_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        header_frame.grid_columnconfigure(1, weight=1)
        
        header_icon = ctk.CTkLabel(header_frame, text="⚙️", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("background_run_card_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(8, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("background_run_card_subtitle"),
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(background_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(0, weight=1)

        # Background run enable checkbox
        self.background_run_enabled_var = ctk.BooleanVar(value=False)
        self.background_run_checkbox = ctk.CTkCheckBox(content_frame, text=self.translator.translate("enable_background_run_checkbox"),
                                                      variable=self.background_run_enabled_var, command=self._toggle_background_run_description,
                                                      font=self.font_body, text_color=TEXT_SECONDARY,
                                                      checkbox_height=20, checkbox_width=20, border_width=2,
                                                      fg_color=PRIMARY_PURPLE, hover_color=PRIMARY_PURPLE_HOVER,
                                                      corner_radius=6)
        self.background_run_checkbox.grid(row=0, column=0, padx=20, pady=(20, 16), sticky="w")

        # Description label that changes based on background run state
        self.background_run_description_label = ctk.CTkLabel(content_frame, text=self.translator.translate("background_run_disabled_description"),
                                                            font=self.font_body_medium, text_color=TEXT_MUTED,
                                                            wraplength=520, justify="left", anchor="w")
        self.background_run_description_label.grid(row=1, column=0, padx=20, pady=(0, 20), sticky="ew")

    def _toggle_background_run_description(self):
        """Update the description label based on background run checkbox state."""
        if self.background_run_enabled_var.get():
            self.background_run_description_label.configure(
                text=self.translator.translate("background_run_enabled_description"),
                text_color=TEXT_SECONDARY
            )
        else:
            self.background_run_description_label.configure(
                text=self.translator.translate("background_run_disabled_description"),
                text_color=TEXT_MUTED
            )

    def _create_watchdog_settings_card(self):
        """Creates the watchdog protection settings card with modern styling."""
        # Main card container
        watchdog_card = ctk.CTkFrame(self.scrollable_frame, fg_color=BG_CARD, corner_radius=16,
                                   border_width=1, border_color=BORDER_LIGHT)
        watchdog_card.grid(row=7, column=0, padx=32, pady=(16, 16), sticky="ew")
        watchdog_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(watchdog_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        header_frame.grid_columnconfigure(1, weight=1)
        
        header_icon = ctk.CTkLabel(header_frame, text="🔒", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")
        
        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("watchdog_card_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(8, 0))
        
        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("watchdog_card_subtitle"),
                                      font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(watchdog_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure(0, weight=1)

        # Watchdog enable checkbox
        self.watchdog_enabled_var = ctk.BooleanVar(value=False)
        self.watchdog_checkbox = ctk.CTkCheckBox(content_frame, text=self.translator.translate("enable_watchdog_checkbox"),
                                               variable=self.watchdog_enabled_var, command=self._toggle_watchdog_description,
                                               font=self.font_body, text_color=TEXT_SECONDARY,
                                               checkbox_height=20, checkbox_width=20, border_width=2,
                                               fg_color=DANGER_RED, hover_color=DANGER_RED_HOVER,
                                               corner_radius=6)
        self.watchdog_checkbox.grid(row=0, column=0, padx=20, pady=(20, 16), sticky="w")

        # Description label that changes based on watchdog state
        self.watchdog_description_label = ctk.CTkLabel(content_frame, text=self.translator.translate("watchdog_disabled_description"),
                                                     font=self.font_body_medium, text_color=TEXT_MUTED,
                                                     wraplength=520, justify="left", anchor="w")
        self.watchdog_description_label.grid(row=1, column=0, padx=20, pady=(0, 20), sticky="ew")

        # Status indicator
        self.watchdog_status_label = ctk.CTkLabel(content_frame, text="",
                                                font=self.font_small, text_color=TEXT_MUTED,
                                                anchor="w")
        self.watchdog_status_label.grid(row=2, column=0, padx=20, pady=(0, 16), sticky="ew")

    def _toggle_watchdog_description(self):
        """Update the description label based on watchdog checkbox state and handle service control."""
        # If this is being called during initialization, check actual service status first
        if hasattr(self, '_initializing_watchdog'):
            actual_status = self.watchdog_manager.is_watchdog_running()
            if actual_status != self.watchdog_enabled_var.get():
                self.watchdog_enabled_var.set(actual_status)
            
        if self.watchdog_enabled_var.get():
            # Start the watchdog service
            try:
                if self.watchdog_manager.start_watchdog():
                    self.watchdog_description_label.configure(
                        text=self.translator.translate("watchdog_enabled_description"),
                        text_color=TEXT_SECONDARY
                    )
                    self.watchdog_status_label.configure(
                        text=self.translator.translate("watchdog_status_active"),
                        text_color=SUCCESS_GREEN
                    )
                else:
                    # Failed to start - revert checkbox
                    self.watchdog_enabled_var.set(False)
                    self.watchdog_description_label.configure(
                        text=self.translator.translate("watchdog_start_failed"),
                        text_color=DANGER_RED
                    )
                    self.watchdog_status_label.configure(
                        text=self.translator.translate("watchdog_status_error"),
                        text_color=DANGER_RED
                    )
            except Exception as e:
                # Error starting - revert checkbox
                self.watchdog_enabled_var.set(False)
                self.watchdog_description_label.configure(
                    text=self.translator.translate("watchdog_start_error", error=str(e)),
                    text_color=DANGER_RED
                )
                self.watchdog_status_label.configure(
                    text=self.translator.translate("watchdog_status_error"),
                    text_color=DANGER_RED
                )
        else:
            # Stop the watchdog service
            try:
                if self.watchdog_manager.stop_watchdog():
                    self.watchdog_description_label.configure(
                        text=self.translator.translate("watchdog_disabled_description"),
                        text_color=TEXT_MUTED
                    )
                    self.watchdog_status_label.configure(
                        text=self.translator.translate("watchdog_status_inactive"),
                        text_color=TEXT_MUTED
                    )
                else:
                    self.watchdog_description_label.configure(
                        text=self.translator.translate("watchdog_stop_failed"),
                        text_color=WARNING_ORANGE
                    )
                    self.watchdog_status_label.configure(
                        text=self.translator.translate("watchdog_status_warning"),
                        text_color=WARNING_ORANGE
                    )
            except Exception as e:
                self.watchdog_description_label.configure(
                    text=self.translator.translate("watchdog_stop_error", error=str(e)),
                    text_color=WARNING_ORANGE
                )
                self.watchdog_status_label.configure(
                    text=self.translator.translate("watchdog_status_warning"),
                    text_color=WARNING_ORANGE
                )

    def _initialize_watchdog_state(self):
        """Check the current watchdog service state and sync with UI."""
        try:
            # Set flag to indicate we're initializing (prevents recursive calls)
            self._initializing_watchdog = True
            
            # Check if watchdog is actually running in the system
            current_watchdog_state = self.watchdog_manager.is_watchdog_running()
            
            # If there's a mismatch between saved settings and actual system state,
            # prioritize the system state and update the UI accordingly
            if current_watchdog_state != self.watchdog_enabled_var.get():
                self.watchdog_enabled_var.set(current_watchdog_state)
                # Note: Don't mark as unsaved changes since we're syncing with system state
            
            # Update UI based on actual status
            self._toggle_watchdog_description()
                
        except Exception as e:
            # If there's an error checking watchdog state, just log it
            print(f"Error checking watchdog state: {e}")
        finally:
            # Remove the initialization flag
            if hasattr(self, '_initializing_watchdog'):
                delattr(self, '_initializing_watchdog')

    def _initialize_autostart_state(self):
        """Check the current system autostart state and sync with UI."""
        try:
            # Check if autostart is actually enabled in the system
            current_autostart_state = autostart_manager.is_autostart_enabled()
            
            # If there's a mismatch between saved settings and actual system state,
            # prioritize the system state and update the UI accordingly
            if current_autostart_state != self.autostart_enabled_var.get():
                self.autostart_enabled_var.set(current_autostart_state)
                # Note: Don't mark as unsaved changes since we're syncing with system state
                
        except Exception as e:
            # If there's an error checking autostart state, just log it
            print(f"Error checking autostart state: {e}")

    def _create_delay_settings_card(self):
        """Creates the delay settings card with modern styling."""
        # Main card container
        delay_card = ctk.CTkFrame(self.scrollable_frame, fg_color=BG_CARD, corner_radius=16,
                                  border_width=1, border_color=BORDER_LIGHT)
        delay_card.grid(row=8, column=0, padx=32, pady=(16, 16), sticky="ew")
        delay_card.grid_columnconfigure(0, weight=1)

        # Card header
        header_frame = ctk.CTkFrame(delay_card, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        header_frame.grid_columnconfigure(1, weight=1)

        header_icon = ctk.CTkLabel(header_frame, text="⏳", font=self.font_heading)
        header_icon.grid(row=0, column=0, sticky="w")

        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("delay_card_title"),
                                    font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=1, sticky="w", padx=(8, 0))

        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("delay_card_subtitle"),
                                       font=self.font_body_medium, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Settings content
        content_frame = ctk.CTkFrame(delay_card, fg_color=BG_PANEL, corner_radius=12)
        content_frame.grid(row=1, column=0, padx=24, pady=(0, 24), sticky="ew")
        content_frame.grid_columnconfigure((0, 1), weight=1)

        # Delay enable checkbox
        self.delay_enabled_var = ctk.BooleanVar(value=False)
        self.delay_checkbox = ctk.CTkCheckBox(content_frame, text=self.translator.translate("enable_delay_checkbox"),
                                              variable=self.delay_enabled_var, command=self._toggle_delay_entries,
                                              font=self.font_body, text_color=TEXT_SECONDARY,
                                              checkbox_height=20, checkbox_width=20, border_width=2,
                                              fg_color=PRIMARY_PURPLE, hover_color=PRIMARY_PURPLE_HOVER,
                                              corner_radius=6)
        self.delay_checkbox.grid(row=0, column=0, columnspan=2, padx=20, pady=(20, 16), sticky="w")

        # Delay duration settings
        self.delay_label = ctk.CTkLabel(content_frame, text=self.translator.translate("delay_duration_label"),
                                        font=self.font_body, text_color=TEXT_SECONDARY)
        self.delay_label.grid(row=1, column=0, padx=(20, 12), pady=(0, 20), sticky="w")

        duration_container = ctk.CTkFrame(content_frame, fg_color=BG_MAIN, corner_radius=8)
        duration_container.grid(row=1, column=1, padx=(0, 20), pady=(0, 20), sticky="w")
        duration_container.grid_columnconfigure(0, weight=1)

        self.delay_duration_entry = ctk.CTkEntry(duration_container, width=80, height=36,
                                                 font=self.font_body, fg_color="transparent", border_width=0,
                                                 text_color=TEXT_PRIMARY, placeholder_text_color=TEXT_MUTED,
                                                 corner_radius=6, justify="center")
        self.delay_duration_entry.grid(row=0, column=0, padx=12, pady=6, sticky="ew")

        self.delay_seconds_label = ctk.CTkLabel(content_frame, text=self.translator.translate("delay_seconds_label"),
                                                font=self.font_body, text_color=TEXT_SECONDARY)
        self.delay_seconds_label.grid(row=1, column=2, padx=(0, 20), pady=(0, 20), sticky="w")

        # Description
        delay_desc_label = ctk.CTkLabel(content_frame, text=self.translator.translate("delay_description"),
                                        font=self.font_body_medium, text_color=TEXT_MUTED,
                                        wraplength=520, justify="left", anchor="w")
        delay_desc_label.grid(row=2, column=0, columnspan=3, padx=20, pady=(0, 20), sticky="ew")

    def _toggle_delay_entries(self):
        """Toggle delay duration entry based on checkbox state with modern styling."""
        if self.delay_enabled_var.get():
            self.delay_duration_entry.configure(state="normal", text_color=TEXT_PRIMARY)
            self.delay_label.configure(text_color=TEXT_SECONDARY)
            self.delay_seconds_label.configure(text_color=TEXT_SECONDARY)
        else:
            self.delay_duration_entry.configure(state="disabled", text_color=TEXT_MUTED)
            self.delay_label.configure(text_color=TEXT_MUTED)
            self.delay_seconds_label.configure(text_color=TEXT_MUTED)

    def _create_action_buttons(self):
        """Creates the status feedback section (save button removed since we have floating button)."""
        # Status container (no save button since we have floating button)
        status_frame = ctk.CTkFrame(self.scrollable_frame, fg_color="transparent")
        status_frame.grid(row=9, column=0, padx=32, pady=(16, 32), sticky="ew") # Changed row to 9
        status_frame.grid_columnconfigure(0, weight=1)

        # Status label (for feedback) - centered since no save button
        self.status_label = ctk.CTkLabel(status_frame, text="", font=self.font_body_medium, text_color=TEXT_MUTED)
        self.status_label.grid(row=0, column=0, sticky="ew")

        # Initialize settings and UI state after all components are created
        self.load_settings()
        self._initialize_autostart_state()  # Check current system autostart state
        self._toggle_notification_entries()  # Set initial state for notification entries
        self._toggle_afk_entry()  # Set initial state based on loaded settings
        self._toggle_daily_reset_entries()  # Set initial state for daily reset entries
        self._toggle_password_entries()  # Set initial state for password entries
        self._toggle_autostart_description()  # Set initial state for autostart description
        self._toggle_background_run_description()  # Set initial state for background run description
        self._initialize_watchdog_state()  # Check current watchdog state and sync UI
        self._toggle_delay_entries()  # Set initial state for delay entries
        # No specific toggle needed for settings_password_checkbox as it doesn't enable/disable other widgets

        self._has_unsaved_changes = False  # Initialize the dirty flag
        self._bind_widgets_for_changes()

    # --- Lifecycle hooks ---
    def on_show(self):
        """Called when the view becomes visible; resume lightweight listeners only when shown."""
        self._scroll_detection_enabled = True
        # Re-check scroll position to decide floating button visibility
        try:
            self.after_idle(self._check_scroll_position)
        except Exception:
            pass

    def on_hide(self):
        """Called when the view is hidden; suspend scroll detection to reduce event churn."""
        self._scroll_detection_enabled = False
        # Hide floating button while hidden
        try:
            if getattr(self, 'floating_button_visible', False):
                self.floating_button_frame.place_forget()
                self.floating_button_visible = False
        except Exception:
            pass

    def _create_floating_save_button(self):
        """Creates a floating save button that appears when there's scrollable content."""
        # Create floating button container (positioned absolutely)
        self.floating_button_frame = ctk.CTkFrame(self, fg_color="transparent")
        
        # Floating save button (no shadow frame to avoid black background)
        self.floating_save_button = ctk.CTkButton(
            self.floating_button_frame,
            text=self.translator.translate("save_settings_button"),
            command=self._save_settings,
            font=self.font_button,
            fg_color=SUCCESS_GREEN,
            hover_color=SUCCESS_GREEN_HOVER,
            corner_radius=16,
            height=48,
            width=180
        )
        self.floating_save_button.grid(row=0, column=0)
        
        # Initially hide the floating button
        self.floating_button_frame.place_forget()
        self.floating_button_visible = False

    def _setup_scroll_detection(self):
        """Set up scroll event detection to show floating save button when content is scrollable."""
        # Get the internal scrollable widget
        scrollable_widget = self.scrollable_frame._parent_canvas
        
        # Bind mousewheel and scrollbar events
        scrollable_widget.bind("<MouseWheel>", self._on_scroll_event)
        scrollable_widget.bind("<Button-4>", self._on_scroll_event)  # Linux scroll up
        scrollable_widget.bind("<Button-5>", self._on_scroll_event)  # Linux scroll down
        
        # Also bind to the scrollbar if it exists
        if hasattr(self.scrollable_frame, '_scrollbar'):
            self.scrollable_frame._scrollbar.bind("<ButtonRelease-1>", self._on_scroll_event)
        
        # Check initial state after a short delay to ensure everything is rendered
        self.after(500, self._check_scroll_position)

    def _on_scroll_event(self, event=None):
        """Handle scroll events and update floating button visibility."""
        if not self._scroll_detection_enabled:
            return
        # Use after_idle to ensure scroll position is updated
        self.after_idle(self._check_scroll_position)

    def _check_scroll_position(self):
        """Check scroll position and show/hide floating save button accordingly."""
        try:
            if not self._scroll_detection_enabled:
                return
            # Get the scrollable canvas
            canvas = self.scrollable_frame._parent_canvas
            
            # Get total content height and visible height
            total_height = canvas.bbox("all")[3] if canvas.bbox("all") else 0
            visible_height = canvas.winfo_height()
            
            # Show floating button if there's scrollable content (content is taller than visible area)
            should_show = total_height > visible_height
            
            if should_show and not self.floating_button_visible:
                self.floating_button_frame.place(relx=1.0, rely=1.0, anchor="se", x=-32, y=-32)
                self.floating_button_visible = True
            elif not should_show and self.floating_button_visible:
                self.floating_button_frame.place_forget()
                self.floating_button_visible = False
                
        except Exception as e:
            # If there's any error in scroll detection, just hide the button
            if self.floating_button_visible:
                self.floating_button_frame.place_forget()
                self.floating_button_visible = False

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
            # Enable toggle buttons
            self.new_password_toggle.configure(state="normal")
            self.confirm_password_toggle.configure(state="normal")
        else:
            self.new_password_entry.configure(state="disabled", text_color=TEXT_MUTED)
            self.confirm_password_entry.configure(state="disabled", text_color=TEXT_MUTED)
            self.new_password_label.configure(text_color=TEXT_MUTED)
            self.confirm_password_label.configure(text_color=TEXT_MUTED)
            # Disable toggle buttons
            self.new_password_toggle.configure(state="disabled")
            self.confirm_password_toggle.configure(state="disabled")

    def _toggle_new_password_visibility(self):
        """Toggle new password field visibility."""
        current_text = self.new_password_entry.get()
        current_show = self.new_password_entry.cget("show")

        # If field shows password indicator, clear it first
        if current_text == "••••••••":
            self.new_password_entry.delete(0, "end")
            self.new_password_entry.configure(show="*")
            self.new_password_toggle.configure(text="○")
            return

        # Normal toggle behavior
        if current_show == "*":
            self.new_password_entry.configure(show="")
            self.new_password_toggle.configure(text="●")
        else:
            self.new_password_entry.configure(show="*")
            self.new_password_toggle.configure(text="○")

    def _toggle_confirm_password_visibility(self):
        """Toggle confirm password field visibility."""
        current_text = self.confirm_password_entry.get()
        current_show = self.confirm_password_entry.cget("show")

        # If field shows password indicator, clear it first
        if current_text == "••••••••":
            self.confirm_password_entry.delete(0, "end")
            self.confirm_password_entry.configure(show="*")
            self.confirm_password_toggle.configure(text="○")
            return

        # Normal toggle behavior
        if current_show == "*":
            self.confirm_password_entry.configure(show="")
            self.confirm_password_toggle.configure(text="●")
        else:
            self.confirm_password_entry.configure(show="*")
            self.confirm_password_toggle.configure(text="○")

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
            delay_duration_str = self.delay_duration_entry.get()

            if not (timeout_str.isdigit() and hour_str.isdigit() and minute_str.isdigit() and
                    (delay_duration_str.isdigit() or not self.delay_enabled_var.get())):
                messagebox.showerror(self.translator.translate("error_invalid_input_title"), self.translator.translate("error_numbers_only"))
                return

            # Validate delay duration if enabled
            if self.delay_enabled_var.get():
                delay_duration = int(delay_duration_str)
                if delay_duration < 1:
                    messagebox.showerror(self.translator.translate("error_invalid_input_title"),
                                       "Delay duration must be at least 1 second.")
                    return

            # Validate notification times
            notification_times = []
            for widget_set in self.notification_time_widgets:
                time_str = widget_set['entry'].get().strip()
                if not time_str.isdigit():
                    messagebox.showerror(self.translator.translate("error_invalid_input_title"), self.translator.translate("error_notification_times_numbers"))
                    return
                time_val = int(time_str)
                if time_val < 1:
                    messagebox.showerror(self.translator.translate("error_invalid_input_title"), self.translator.translate("error_notification_times_positive"))
                    return
                notification_times.append(time_val)
            
            if not notification_times:
                messagebox.showerror(self.translator.translate("error_invalid_input_title"), self.translator.translate("error_notification_time_required"))
                return

            hour = int(hour_str)
            minute = int(minute_str)

            if not (0 <= hour <= 23 and 0 <= minute <= 59):
                messagebox.showerror(self.translator.translate("error_invalid_time_title"), self.translator.translate("error_invalid_time_format"))
                return

            # --- Password Protection Validation ---
            password_enabled = self.password_enabled_var.get()
            new_password = self.new_password_entry.get()
            confirm_password = self.confirm_password_entry.get()

            # Treat masked placeholders as empty to avoid overwriting the real password
            masked_indicator = "••••••••"
            if new_password == masked_indicator:
                new_password = ""
            if confirm_password == masked_indicator:
                confirm_password = ""
            hashed_password_to_save = self.app_logic.hashed_password # Start with existing hashed password
            password_changed = False # Track if password was changed

            if password_enabled:
                # Case 1: Password protection is enabled
                if not new_password and not confirm_password:
                    # If password fields are empty, but password protection is enabled, and a password already exists,
                    # then assume the user is not trying to change the password, and keep the existing one.
                    if self.app_logic.hashed_password:
                        pass # Keep existing password
                    else:
                        # If password protection is enabled, but no password exists and fields are empty, require a new password.
                        messagebox.showerror(self.translator.translate("error_password_title"), self.translator.translate("error_password_empty"))
                        return
                elif new_password != confirm_password:
                    messagebox.showerror(self.translator.translate("error_password_title"), self.translator.translate("error_password_mismatch"))
                    return
                elif new_password and confirm_password: # Only hash if new password is provided
                    hashed_password_to_save = self.app_logic._hash_password(new_password) # Hash the new password
                    password_changed = True

            elif not password_enabled and self.app_logic.password_enabled: # User is trying to disable password protection
                dialog = PasswordInputDialog(self, title=self.translator.translate("password_dialog_confirm_title"), 
                                         prompt=self.translator.translate("disable_password_prompt"), 
                                         translator=self.translator)
                current_password_input = dialog.get_input()
                
                # Verify current password to disable protection
                if not self.app_logic._verify_password(current_password_input, self.app_logic.hashed_password):
                    messagebox.showerror(self.translator.translate("error_auth_failed_title"), self.translator.translate("error_incorrect_password_disable"))
                    # Re-enable the checkbox as the action was denied
                    self.password_enabled_var.set(True)
                    self._toggle_password_entries()
                    return
                hashed_password_to_save = None # Clear password if successfully disabled
            else: # Password remains disabled, or was never set
                hashed_password_to_save = None

            # --- Gather settings into a dictionary ---
            
            # Convert selected display name back to language code
            selected_display_name = self.language_display_var.get()
            language_code = self.display_to_code_map.get(selected_display_name, "en")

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

                "autostart_enabled": self.autostart_enabled_var.get(),
                "background_run_enabled": self.background_run_enabled_var.get(),
                "watchdog_enabled": self.watchdog_enabled_var.get(),
                "delay_enabled": self.delay_enabled_var.get(),
                "delay_duration": int(delay_duration_str) if self.delay_enabled_var.get() else 30,
                "language": language_code
            }

            # Store current language before saving
            current_language = self.app_logic.language
            
            # --- Call the safe save method in AppLogic ---
            self.app_logic.save_general_settings(settings_to_save)

            # --- Apply autostart setting to system ---
            try:
                autostart_success = autostart_manager.toggle_autostart(self.autostart_enabled_var.get())
                if not autostart_success:
                    # If autostart failed, show a warning but don't prevent saving other settings
                    self.status_label.configure(text="⚠️ Warning: Autostart setting could not be applied", text_color=WARNING_ORANGE)
            except Exception as e:
                # Log the error but don't prevent saving other settings
                print(f"Error applying autostart setting: {e}")

            # --- Show language change message if needed ---
            if language_code != current_language:
                messagebox.showinfo(
                    self.translator.translate("language_change_title"),
                    self.translator.translate("language_change_message")
                )

            # Show modern success feedback
            self.status_label.configure(text=self.translator.translate("settings_saved_success"), text_color=SUCCESS_GREEN)
            self.after(3000, lambda: self.status_label.configure(text=""))  # Clear after 3 seconds

            # If password was changed, populate the fields with the entered password (for user feedback)
            # Note: This is temporary and will be cleared when settings are next loaded
            if password_changed and new_password:
                self.new_password_entry.delete(0, "end")
                self.new_password_entry.insert(0, new_password)
                self.confirm_password_entry.delete(0, "end")
                self.confirm_password_entry.insert(0, new_password)

                # Clear the password fields after 10 seconds for security
                def clear_password_fields():
                    if self.new_password_entry.winfo_exists():
                        self.new_password_entry.delete(0, "end")
                    if self.confirm_password_entry.winfo_exists():
                        self.confirm_password_entry.delete(0, "end")

                self.after(10000, clear_password_fields)  # Clear after 10 seconds

            self._has_unsaved_changes = False  # Reset dirty flag after saving

        except Exception as e:
            # Show modern error feedback
            self.status_label.configure(text=self.translator.translate("settings_saved_error"), text_color=DANGER_RED)
            messagebox.showerror("Error", self.translator.translate("error_unexpected_save", e=e))

    def load_settings(self):
        """Load settings from the secure settings manager via AppLogic."""
        try:
            settings = self.app_logic.get_all_settings()
            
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

            # Show password indication if password is set (for user feedback)
            if self.app_logic.hashed_password and self.password_enabled_var.get():
                # Show asterisks to indicate password is set, but don't reveal the actual password
                password_indicator = "••••••••"  # 8 dots to indicate password is set
                self.new_password_entry.delete(0, "end")
                self.new_password_entry.insert(0, password_indicator)
                self.confirm_password_entry.delete(0, "end")
                self.confirm_password_entry.insert(0, password_indicator)
            else:
                # Clear fields if no password is set
                self.new_password_entry.delete(0, "end")
                self.confirm_password_entry.delete(0, "end")

            # Load language and set the display variable for the dropdown
            loaded_lang_code = settings.get("language", "en")
            lang_key = self.lang_key_map.get(loaded_lang_code, "language_option_english")
            self.language_display_var.set(self.translator.translate(lang_key))

            # Load autostart settings
            self.autostart_enabled_var.set(settings.get("autostart_enabled", False))
            
            # Load background run settings
            self.background_run_enabled_var.set(settings.get("background_run_enabled", False))
            
            # Load watchdog settings
            self.watchdog_enabled_var.set(settings.get("watchdog_enabled", False))

            # Load delay settings
            self.delay_enabled_var.set(settings.get("delay_enabled", False))
            delay_duration = settings.get("delay_duration", 30)
            self.delay_duration_entry.delete(0, "end")
            self.delay_duration_entry.insert(0, str(delay_duration))

        except Exception as e:
            print(f"Error loading settings: {e}. Using default settings.")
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
        # Clear fields for default settings (no password set)
        self.new_password_entry.delete(0, "end")
        self.confirm_password_entry.delete(0, "end")
        
        # Set default for language display
        default_lang_key = self.lang_key_map.get("en", "language_option_english")
        self.language_display_var.set(self.translator.translate(default_lang_key))
        
        # Default autostart settings (disabled by default)
        self.autostart_enabled_var.set(False)
        
        # Default background run settings (disabled by default)
        self.background_run_enabled_var.set(False)
        
        # Default watchdog settings (disabled by default)
        self.watchdog_enabled_var.set(False)

        # Default delay settings (disabled by default)
        self.delay_enabled_var.set(False)
        self.delay_duration_entry.delete(0, "end")
        self.delay_duration_entry.insert(0, "30")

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
        self.language_display_var.trace_add("write", self._on_setting_changed) # Bind display variable
        self.autostart_enabled_var.trace_add("write", self._on_setting_changed)
        self.background_run_enabled_var.trace_add("write", self._on_setting_changed)
        self.watchdog_enabled_var.trace_add("write", self._on_setting_changed)
        self.delay_enabled_var.trace_add("write", self._on_setting_changed)
        self.delay_duration_entry.bind("<KeyRelease>", self._on_setting_changed)

    def has_unsaved_changes(self):
        return self._has_unsaved_changes

    def show_unsaved_changes_dialog(self):
        dialog = UnsavedChangesDialog(self, self.translator.translate("unsaved_changes_title"), self.translator.translate("unsaved_changes_prompt"), self.translator)
        return dialog.get_result()


class UnsavedChangesDialog(ctk.CTkToplevel):
    def __init__(self, parent, title, prompt, translator, **kwargs):
        super().__init__(parent, **kwargs)
        self.translator = translator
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

        save_button = ctk.CTkButton(button_frame, text=self.translator.translate("unsaved_changes_save_button"), 
                                   command=self._save_and_leave_action,
                                   font=self.font_button, fg_color=SUCCESS_GREEN, 
                                   hover_color=SUCCESS_GREEN_HOVER,
                                   corner_radius=10, height=40)
        save_button.grid(row=0, column=0, padx=(0, 6), sticky="ew")

        discard_button = ctk.CTkButton(button_frame, text=self.translator.translate("unsaved_changes_discard_button"), 
                                      command=self._discard_changes_action,
                                      font=self.font_button, fg_color=DANGER_RED, 
                                      hover_color=DANGER_RED_HOVER,
                                      corner_radius=10, height=40)
        discard_button.grid(row=0, column=1, padx=3, sticky="ew")

        return_button = ctk.CTkButton(button_frame, text=self.translator.translate("unsaved_changes_return_button"), 
                                     command=self._return_to_settings_action,
                                     font=self.font_button, fg_color="transparent", 
                                     border_width=2, border_color=TEXT_MUTED,
                                     text_color=TEXT_MUTED, hover_color=BG_CARD_HOVER,
                                     corner_radius=10, height=40)
        return_button.grid(row=0, column=2, padx=(6, 0), sticky="ew")
        
        # Set custom icon and dark title bar after everything is created and positioned
        self.after(100, lambda: set_window_icon_and_dark_mode(self))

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
