# FILE: UI.py
import os
import sys
import customtkinter as ctk
import tkinter as tk
from tkinter import filedialog
import datetime
from tkinter import messagebox
from logic import AppLogic, format_time_display
from icon_utils import set_window_icon, set_dark_title_bar

from settings_ui import SettingsUI
from activities_ui import ActivitiesUI
from settings_ui import PasswordInputDialog
from scheduler import SchedulerUI
from about import AboutUI
from keyword_config_dialog import show_keyword_config_dialog
from keyword_filter import get_keyword_filter
from minimize_to_tray import MinimizeToTrayManager
from version import get_version, get_full_app_name
from single_instance import SingleInstanceServer, try_activate_existing_instance
from keyboard_handler import get_keyboard_handler, setup_standard_shortcuts

BG_MAIN = "#0F0F23"
BG_PANEL = "#1A1A2E"
BG_CARD = "#16213E"
BG_CARD_HOVER = "#1F2951"

PRIMARY_BLUE = "#3B82F6"
PRIMARY_BLUE_HOVER = "#2563EB"
PRIMARY_PURPLE = "#8B5CF6"
PRIMARY_PURPLE_HOVER = "#7C3AED"

SUCCESS_GREEN = "#10B981"
SUCCESS_GREEN_HOVER = "#059669"
WARNING_ORANGE = "#F59E0B"
DANGER_RED = "#EF4444"
DANGER_RED_HOVER = "#DC2626"

TEXT_PRIMARY = "#F8FAFC"
TEXT_SECONDARY = "#CBD5E1"
TEXT_MUTED = "#64748B"
TEXT_ACCENT = "#A78BFA"

BORDER_LIGHT = "#334155"
BORDER_ACCENT = "#3B82F6"

GLASS_BG = "rgba(255, 255, 255, 0.1)"
SHADOW_COLOR = "#0A0A15"


class App(ctk.CTk):
    """
    Modern Activity Blocker - A sophisticated application for managing screen time and productivity.
    Features a sleek design with glassmorphism-inspired elements and professional typography.
    """

    def __init__(self, start_in_tray: bool = False):
        super().__init__(fg_color=BG_MAIN)

        self.start_in_tray = start_in_tray
        self.withdraw()
        self._just_shown = False

        import time
        self._startup_time = time.time()
        self._last_timer_removal_time = 0
        self._timer_removal_cooldown = 1.0

        self.protocol("WM_DELETE_WINDOW", self.on_closing)
        self.bind("<FocusIn>", self._on_window_focus_in)
        self.bind("<FocusOut>", self._on_window_focus_out)

        self.logic = AppLogic(self)
        self.translator = self.logic.translator

        if self.start_in_tray:
            self.logic.set_user_authenticated()

        window_title = self.translator.translate("window_title")
        self.title(f"{window_title} v{get_version()}")
        self.geometry("1100x800")
        self.minsize(900, 650)

        self._set_custom_icon()

        self.keyboard_handler = get_keyboard_handler()
        self.keyboard_handler = setup_standard_shortcuts(self, self.keyboard_handler)

        self.selected_app_name = None
        self.dropdown_placeholder = self.translator.translate("dropdown_placeholder")
        self.tracked_app_list = [self.dropdown_placeholder]
        self.tracked_app_widgets = {}

        self.font_logo = ctk.CTkFont(family="Segoe UI", size=28, weight="bold")
        self.font_title = ctk.CTkFont(family="Segoe UI", size=24, weight="bold")
        self.font_heading = ctk.CTkFont(family="Segoe UI", size=18, weight="bold")
        self.font_subheading = ctk.CTkFont(family="Segoe UI", size=16, weight="bold")

        self.font_body_large = ctk.CTkFont(family="Segoe UI", size=15, weight="normal")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=14, weight="normal")
        self.font_body_medium = ctk.CTkFont(family="Segoe UI", size=13, weight="normal")
        self.font_small = ctk.CTkFont(family="Segoe UI", size=12, weight="normal")
        self.font_tiny = ctk.CTkFont(family="Segoe UI", size=11, weight="normal")

        self.font_button = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")
        self.font_nav = ctk.CTkFont(family="Segoe UI", size=15, weight="bold")
        self.font_label = ctk.CTkFont(family="Segoe UI", size=12, weight="bold")

        self._configure_grid()
        self._create_main_layout()

        self.tray_manager = None
        try:
            self.tray_manager = MinimizeToTrayManager(self, self.translator.translate)
        except Exception as e:
            print(f"Warning: System tray functionality not available: {e}")

        self.single_instance_server = SingleInstanceServer(
            on_activate_callback=lambda: self.after(0, self.bring_to_front)
        )
        self.single_instance_server.start()

        self.logic.start_tracker()

        if not self.start_in_tray:
            self._check_global_password_authentication()

        try:
            if not hasattr(self, '_settings_content_frame') or not self._settings_content_frame.winfo_exists():
                self._settings_content_frame = SettingsUI(self.main_content_frame, app_logic=self.logic)
                self._settings_content_frame.grid_remove()
            if not hasattr(self, '_about_content_frame') or not self._about_content_frame.winfo_exists():
                self._about_content_frame = AboutUI(self.main_content_frame, app_logic=self.logic, fg_color="transparent")
                self._about_content_frame.grid_remove()
        except Exception as e:
            print(f"Warning: preloading views failed: {e}")

    def _check_global_password_authentication(self):
        """Check global password authentication on application startup."""
        if not self.logic.authenticate_user():
            # Authentication failed or was cancelled
            messagebox.showerror(
                self.translator.translate("authentication_failed_title"),
                self.translator.translate("authentication_failed_message")
            )
            self._cleanup_and_exit()
            return

        # Authentication successful - show the main window and allow monitoring to begin
        self.logic.set_user_authenticated()

        # Set flag to prevent immediate minimization
        self._just_shown = True

        # Show the main window with comprehensive safeguards
        self.deiconify()  # Show the main window
        self.state('normal')  # Ensure window is in normal state, not minimized
        self.lift()       # Bring to front
        self.focus_force() # Give focus

        # Start keyboard handler for this window
        try:
            # Monitor all windows for universal shortcuts
            self.keyboard_handler.start(focused_window_hwnd=None)
        except:
            pass

        # Set up window close protocol now that all methods are available
        self.protocol("WM_DELETE_WINDOW", self.on_closing)

        # Comprehensive safeguards to ensure window stays visible
        def check_window_visibility():
            current_state = self.state()

            if current_state == 'withdrawn' or current_state == 'iconic':
                self.deiconify()
                self.state('normal')
                self.lift()
                self.focus_force()

        # Check visibility multiple times in the first few seconds
        for i in range(1, 11):  # Check 10 times in the first second
            self.after(i * 100, check_window_visibility)

        # Allow minimization again after 2 seconds (reduced from 3)
        self.after(2000, lambda: setattr(self, '_just_shown', False))

    def bring_to_front(self):
        """Bring the main window to front or restore from tray, respecting authentication."""
        try:
            if self.tray_manager and getattr(self.tray_manager, 'is_in_tray', False):
                # Use tray restore flow which includes authentication
                if hasattr(self.tray_manager, '_restore_window_main_thread'):
                    self.tray_manager._restore_window_main_thread()
                    return

            # If not in tray, ensure window is visible and focused
            self.deiconify()
            self.state('normal')
            self.lift()
            self.focus_force()

            # Update keyboard handler with new window handle
            try:
                self.keyboard_handler.update_focused_window(self.winfo_id())
            except Exception as e:
                print(f"Warning: Failed to update keyboard handler focus: {e}")
        except Exception as e:
            print(f"Error bringing window to front: {e}")

    def _on_window_focus_in(self, event=None):
        """Handle window focus in event."""
        try:
            self.keyboard_handler.update_focused_window(self.winfo_id())
        except Exception as e:
            print(f"Warning: Failed to update keyboard handler on focus in: {e}")

    def _on_window_focus_out(self, event=None):
        """Handle window focus out event."""
        try:
            # Clear focused window when our window loses focus
            self.keyboard_handler.update_focused_window(None)
        except Exception as e:
            print(f"Warning: Failed to update keyboard handler on focus out: {e}")

    def _cleanup_and_exit(self):
        """Clean up resources and exit when authentication fails."""
        try:
            # Stop the tracker to prevent background processes
            if hasattr(self, 'logic') and self.logic:
                self.logic.stop_tracker()

            # Clean up tray resources
            if hasattr(self, 'tray_manager') and self.tray_manager:
                self.tray_manager.cleanup()

            # Cancel any pending after callbacks to prevent bgerror messages
            try:
                # Cancel all pending after callbacks
                for after_id in self.tk.eval('after info').split():
                    try:
                        self.after_cancel(after_id)
                    except:
                        pass
            except:
                pass

        except Exception as e:
            print(f"Error during cleanup: {e}")
        finally:
            # Force exit without calling destroy() which might cause issues
            import sys
            sys.exit(0)

    def _set_custom_icon(self):
        """Set custom icon and dark title bar for the application window."""
        set_window_icon(self)
        # Also apply dark title bar after a small delay
        self.after(50, lambda: set_dark_title_bar(self))
    
    def _configure_grid(self):
        """Configure the root window's grid layout with improved responsiveness."""
        self.grid_columnconfigure(1, weight=1)
        self.grid_rowconfigure(0, weight=1)

    def _create_main_layout(self):
        """Creates the main containers for the UI: modern sidebar and content area."""
        sidebar_frame = ctk.CTkFrame(self, width=280, fg_color=BG_PANEL, corner_radius=0)
        sidebar_frame.grid(row=0, column=0, sticky="nsw")
        sidebar_frame.grid_rowconfigure(7, weight=1)
        sidebar_frame.grid_columnconfigure(0, weight=1)

        logo_container = ctk.CTkFrame(sidebar_frame, fg_color="transparent", height=100)
        logo_container.grid(row=0, column=0, sticky="ew", padx=10, pady=(32, 24))
        logo_container.grid_columnconfigure(1, weight=1)

        try:
            logo_path = os.path.join(os.path.dirname(__file__), "logo", "logo_large.ico")
            if os.path.exists(logo_path):
                from PIL import Image, ImageTk
                pil_image = Image.open(logo_path)
                pil_image = pil_image.resize((48, 48), Image.Resampling.LANCZOS)
                logo_photo = ImageTk.PhotoImage(pil_image)

                logo_image_label = ctk.CTkLabel(logo_container, image=logo_photo, text="")
                logo_image_label.grid(row=0, column=0, rowspan=2, sticky="w", padx=(0, 12))
                self._logo_photo_ref = logo_photo
            else:
                print(f"Warning: Logo file not found at {logo_path}")
        except Exception as e:
            print(f"Warning: Could not load logo image: {e}")

        text_container = ctk.CTkFrame(logo_container, fg_color="transparent")
        text_container.grid(row=0, column=1, sticky="ew")
        text_container.grid_columnconfigure(0, weight=1)

        activity_label = ctk.CTkLabel(text_container, text="Activity",
                                     font=self.font_logo, text_color=TEXT_PRIMARY)
        activity_label.grid(row=0, column=0, sticky="w")

        blocker_label = ctk.CTkLabel(text_container, text="Blocker",
                                    font=self.font_logo, text_color=TEXT_PRIMARY)
        blocker_label.grid(row=1, column=0, sticky="w", pady=(0, 0))

        nav_label = ctk.CTkLabel(sidebar_frame, text=self.translator.translate("nav_header"),
                                font=self.font_label, text_color=TEXT_MUTED)
        nav_label.grid(row=1, column=0, sticky="w", padx=24, pady=(16, 8))

        nav_buttons = [
            (self.translator.translate("nav_dashboard"), self.show_dashboard_view, PRIMARY_BLUE),
            (self.translator.translate("nav_scheduler"), self.show_scheduler_view, PRIMARY_BLUE),
            (self.translator.translate("nav_activities"), self.show_activities_view, WARNING_ORANGE),
            (self.translator.translate("nav_settings"), self.show_settings_view, SUCCESS_GREEN),
            (self.translator.translate("nav_about"), self.show_about_view, PRIMARY_PURPLE)
        ]

        for i, (text, command, color) in enumerate(nav_buttons):
            button = ctk.CTkButton(
                sidebar_frame, text=text,
                command=command,
                font=self.font_nav,
                fg_color="transparent",
                text_color=TEXT_SECONDARY,
                hover_color=BG_CARD_HOVER,
                border_width=0,
                anchor="w",
                height=48
            )
            button.grid(row=i+2, column=0, sticky="ew", pady=2, padx=16)

        status_label = ctk.CTkLabel(sidebar_frame, text=self.translator.translate("status_header"),
                                   font=self.font_label, text_color=TEXT_MUTED)
        status_label.grid(row=8, column=0, sticky="w", padx=24, pady=(32, 8))

        self.status_frame = ctk.CTkFrame(sidebar_frame, fg_color=BG_CARD, corner_radius=12)
        self.status_frame.grid(row=9, column=0, sticky="ew", padx=16, pady=(0, 24))
        self.status_frame.grid_columnconfigure(0, weight=1)

        self.status_indicator = ctk.CTkLabel(self.status_frame, text=self.translator.translate("status_monitoring"),
                                            font=self.font_small, text_color=SUCCESS_GREEN)
        self.status_indicator.grid(row=0, column=0, padx=16, pady=12)

        version_label = ctk.CTkLabel(sidebar_frame, text=f"v{get_version()}",
                                   font=self.font_tiny, text_color=TEXT_MUTED)
        version_label.grid(row=10, column=0, sticky="ew", padx=24, pady=(16, 16))

        self.main_content_frame = ctk.CTkFrame(self, fg_color="transparent")
        self.main_content_frame.grid(row=0, column=1, sticky="nsew", padx=32, pady=32)
        self.main_content_frame.grid_columnconfigure(0, weight=1)
        self.main_content_frame.grid_rowconfigure(0, weight=1)

        self.current_view = None
        self.show_dashboard_view()
    
    def _create_dashboard_view(self):
        """Creates a modern dashboard with enhanced layout and visual hierarchy."""
        dashboard_frame = ctk.CTkFrame(self.main_content_frame, fg_color="transparent")
        dashboard_frame.grid(row=0, column=0, sticky="nsew")
        dashboard_frame.grid_columnconfigure(0, weight=1)
        dashboard_frame.grid_rowconfigure(2, weight=1)

        self._create_page_header(dashboard_frame)
        self._create_modern_control_panel(dashboard_frame)
        self._create_enhanced_display_panel(dashboard_frame)
        return dashboard_frame

    def _create_page_header(self, parent):
        """Creates a modern page header with title only."""
        header_frame = ctk.CTkFrame(parent, fg_color="transparent", height=60)
        header_frame.grid(row=0, column=0, sticky="ew", pady=(0, 16))
        header_frame.grid_columnconfigure(0, weight=1)

        title_label = ctk.CTkLabel(header_frame, text=self.translator.translate("dashboard_title"),
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")

    def _clear_main_content(self):
        """Prepare to switch views: validate unsaved settings and hide current view without destroying it."""
        if hasattr(self, '_settings_content_frame') and self._settings_content_frame.winfo_exists():
            if self._settings_content_frame.has_unsaved_changes():
                result = self._settings_content_frame.show_unsaved_changes_dialog()
                if result == "save":
                    self._settings_content_frame._save_settings()
                elif result == "return":
                    return False  # Prevent changing view
                # If "discard", proceed

        # If we're leaving the Activities view, stop live updates
        if hasattr(self, '_activities_content_frame') and self._activities_content_frame and \
           self.current_view is self._activities_content_frame:
            self.logic.activities_ui_instance = None

        # Notify current view it is being hidden
        if self.current_view and hasattr(self.current_view, 'on_hide'):
            try:
                self.current_view.on_hide()
            except Exception as e:
                print(f"Warning: on_hide error on view: {e}")

        # Hide current view instead of destroying to avoid layout churn
        if self.current_view and hasattr(self.current_view, 'grid_remove'):
            try:
                self.current_view.grid_remove()
            except Exception:
                pass
        return True  # Allow changing view

    def show_dashboard_view(self):
        if not self._clear_main_content():
            return # User chose to return to settings
        # Create the dashboard view if it doesn't exist, or re-use it
        if not hasattr(self, '_dashboard_content_frame') or not self._dashboard_content_frame.winfo_exists():
            self._dashboard_content_frame = self._create_dashboard_view()
        self._dashboard_content_frame.grid(row=0, column=0, sticky="nsew")
        self.current_view = self._dashboard_content_frame
        if hasattr(self.current_view, 'on_show'):
            try:
                self.current_view.on_show()
            except Exception as e:
                print(f"Warning: on_show error on dashboard: {e}")
        # Also re-initialise the tracked_app_widgets when dashboard is shown
        self.tracked_app_widgets = {}
        self.update_tracked_apps_display()

        # Reapply scaling fixes when dashboard is shown to ensure proper sizing
        self._apply_scaling_fixes() # Force an update of the dashboard display



    def show_activities_view(self):
        if not self._clear_main_content():
            return # User chose to return to settings
        # Create the activities view if it doesn't exist, or re-use it
        if not hasattr(self, '_activities_content_frame') or not self._activities_content_frame.winfo_exists():
            self._activities_content_frame = ActivitiesUI(self.main_content_frame, app_logic=self.logic, fg_color="transparent")
        # Always set the reference when showing activities view
        self.logic.activities_ui_instance = self._activities_content_frame
        self._activities_content_frame.grid(row=0, column=0, sticky="nsew")
        self.current_view = self._activities_content_frame
        if hasattr(self.current_view, 'on_show'):
            try:
                self.current_view.on_show()
            except Exception as e:
                print(f"Warning: on_show error on activities: {e}")

    def show_settings_view(self):
        if not self._clear_main_content():
            return # User chose to return to settings

        # Create the settings view
        if not hasattr(self, '_settings_content_frame') or not self._settings_content_frame.winfo_exists():
            self._settings_content_frame = SettingsUI(self.main_content_frame, app_logic=self.logic)
        self._settings_content_frame.grid(row=0, column=0, sticky="nsew")
        self.current_view = self._settings_content_frame
        if hasattr(self.current_view, 'on_show'):
            try:
                self.current_view.on_show()
            except Exception as e:
                print(f"Warning: on_show error on settings: {e}")

    def show_settings(self):
        """Public method to show settings (for tray manager)."""
        self.show_settings_view()

    def show_scheduler_view(self):
        if not self._clear_main_content():
            return # User chose to return to settings
        # Create the scheduler view if it doesn't exist, or re-use it
        if not hasattr(self, '_scheduler_content_frame') or not self._scheduler_content_frame.winfo_exists():
            self._scheduler_content_frame = SchedulerUI(self.main_content_frame, app_logic=self.logic)
        self._scheduler_content_frame.grid(row=0, column=0, sticky="nsew")
        self.current_view = self._scheduler_content_frame
        if hasattr(self.current_view, 'on_show'):
            try:
                self.current_view.on_show()
            except Exception as e:
                print(f"Warning: on_show error on scheduler: {e}")

    def show_about_view(self):
        if not self._clear_main_content():
            return # User chose to return to settings
        # Create the about view if it doesn't exist, or re-use it
        if not hasattr(self, '_about_content_frame') or not self._about_content_frame.winfo_exists():
            self._about_content_frame = AboutUI(self.main_content_frame, app_logic=self.logic, fg_color="transparent")
        self._about_content_frame.grid(row=0, column=0, sticky="nsew")
        self.current_view = self._about_content_frame
        if hasattr(self.current_view, 'on_show'):
            try:
                self.current_view.on_show()
            except Exception as e:
                print(f"Warning: on_show error on about: {e}")

    def add_activity_entry(self, activity_message: str):
        # This method is called by logic.py to update the ActivitiesUI
        if (hasattr(self, '_activities_content_frame') and self._activities_content_frame and
            hasattr(self._activities_content_frame, 'winfo_exists') and 
            self._activities_content_frame.winfo_exists() and activity_message):
            try:
                self._activities_content_frame.add_activity_entry(activity_message)
            except Exception as e:
                print(f"Warning: Error adding activity entry: {e}")
                # Clear the reference if widget is no longer valid
                self.logic.activities_ui_instance = None

    def _create_modern_control_panel(self, parent):
        """Creates a modern, card-based control panel for app selection and time limits."""
        control_frame = ctk.CTkFrame(parent, fg_color=BG_CARD, corner_radius=16)
        control_frame.grid(row=1, column=0, sticky="ew", pady=(0, 24))
        control_frame.grid_columnconfigure((0, 1), weight=1)

        app_section_label = ctk.CTkLabel(control_frame, text=self.translator.translate("app_section_label"),
                                        font=self.font_label, text_color=TEXT_ACCENT)
        app_section_label.grid(row=0, column=0, padx=24, pady=(16, 4), sticky="w")

        time_section_label = ctk.CTkLabel(control_frame, text=self.translator.translate("time_limit_label"),
                                         font=self.font_label, text_color=TEXT_ACCENT)
        time_section_label.grid(row=0, column=1, padx=24, pady=(16, 4), sticky="w")

        self.tracked_app_dropdown = ctk.CTkOptionMenu(
            control_frame,
            values=self.tracked_app_list,
            command=self.select_app_from_dropdown,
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
        self.tracked_app_dropdown.grid(row=1, column=0, padx=24, pady=(0, 8), sticky="ew")

        browse_button = ctk.CTkButton(
            control_frame, text=self.translator.translate("browse_button"),
            command=self.browse_for_app,
            font=self.font_button,
            fg_color="transparent",
            border_width=2,
            border_color=BORDER_ACCENT,
            text_color=TEXT_SECONDARY,
            hover_color=BG_CARD_HOVER,
            corner_radius=12,
            height=40
        )
        browse_button.grid(row=2, column=0, padx=24, pady=(0, 12), sticky="ew")

        time_container = ctk.CTkFrame(control_frame, fg_color=BG_MAIN, corner_radius=12)
        time_container.grid(row=1, column=1, padx=24, pady=(0, 8), sticky="ew")
        time_container.grid_columnconfigure((0, 2, 4), weight=1)

        hours_label = ctk.CTkLabel(time_container, text=self.translator.translate("time_hours_label"),
                                   font=self.font_tiny, text_color=TEXT_MUTED)
        hours_label.grid(row=0, column=0, padx=(12, 4), pady=(8, 2), sticky="w")

        self.hours_entry = ctk.CTkEntry(
            time_container,
            placeholder_text=self.translator.translate("time_hours_placeholder"),
            font=self.font_body,
            fg_color="transparent",
            border_width=0,
            text_color=TEXT_PRIMARY,
            placeholder_text_color=TEXT_MUTED,
            height=40,
            width=60,
            justify="center"
        )
        self.hours_entry.grid(row=1, column=0, padx=(12, 4), pady=(0, 8), sticky="ew")

        minutes_label = ctk.CTkLabel(time_container, text=self.translator.translate("time_minutes_label"),
                                     font=self.font_tiny, text_color=TEXT_MUTED)
        minutes_label.grid(row=0, column=2, padx=4, pady=(8, 2), sticky="w")

        self.minutes_entry = ctk.CTkEntry(
            time_container,
            placeholder_text=self.translator.translate("time_minutes_placeholder"),
            font=self.font_body,
            fg_color="transparent",
            border_width=0,
            text_color=TEXT_PRIMARY,
            placeholder_text_color=TEXT_MUTED,
            height=40,
            width=60,
            justify="center"
        )
        self.minutes_entry.grid(row=1, column=2, padx=4, pady=(0, 8), sticky="ew")

        seconds_label = ctk.CTkLabel(time_container, text=self.translator.translate("time_seconds_label"),
                                     font=self.font_tiny, text_color=TEXT_MUTED)
        seconds_label.grid(row=0, column=4, padx=(4, 12), pady=(8, 2), sticky="w")

        self.seconds_entry = ctk.CTkEntry(
            time_container,
            placeholder_text=self.translator.translate("time_seconds_placeholder"),
            font=self.font_body,
            fg_color="transparent",
            border_width=0,
            text_color=TEXT_PRIMARY,
            placeholder_text_color=TEXT_MUTED,
            height=40,
            width=60,
            justify="center"
        )
        self.seconds_entry.grid(row=1, column=4, padx=(4, 12), pady=(0, 8), sticky="ew")

        colon1 = ctk.CTkLabel(time_container, text=":", font=self.font_heading, text_color=TEXT_SECONDARY)
        colon1.grid(row=1, column=1, pady=(0, 8))

        colon2 = ctk.CTkLabel(time_container, text=":", font=self.font_heading, text_color=TEXT_SECONDARY)
        colon2.grid(row=1, column=3, pady=(0, 8))

        set_limit_button = ctk.CTkButton(
            control_frame, text=self.translator.translate("set_limit_button"),
            command=self.handle_set_limit_button,
            font=self.font_button,
            fg_color=SUCCESS_GREEN,
            hover_color=SUCCESS_GREEN_HOVER,
            corner_radius=12,
            height=40
        )
        set_limit_button.grid(row=2, column=1, padx=24, pady=(0, 12), sticky="ew")

        status_container = ctk.CTkFrame(control_frame, fg_color=BG_PANEL, corner_radius=12)
        status_container.grid(row=3, column=0, columnspan=2, padx=24, pady=(4, 12), sticky="ew")
        status_container.grid_columnconfigure(0, weight=1)

        self.selected_app_label = ctk.CTkLabel(status_container, text=self.translator.translate("selected_app_none"),
                                              font=self.font_body, text_color=TEXT_MUTED, anchor="w")
        self.selected_app_label.grid(row=0, column=0, padx=16, pady=8, sticky="ew")

        options_container = ctk.CTkFrame(control_frame, fg_color="transparent")
        options_container.grid(row=4, column=0, columnspan=2, padx=24, pady=(0, 16), sticky="ew")

        self.keep_usage_checkbox = ctk.CTkCheckBox(
            options_container,
            text=self.translator.translate("keep_usage_checkbox"),
            font=self.font_body_medium,
            text_color=TEXT_SECONDARY,
            checkbox_height=20,
            checkbox_width=20,
            border_width=2,
            fg_color=PRIMARY_BLUE,
            hover_color=PRIMARY_BLUE_HOVER,
            corner_radius=6,
            command=self.on_toggle_keep_usage
        )
        self.keep_usage_checkbox.grid(row=0, column=0, sticky="w")

        if self.logic.include_previous_usage:
            self.keep_usage_checkbox.select()
        else:
            self.keep_usage_checkbox.deselect()

    def _create_enhanced_display_panel(self, parent):
        """Creates a modern, enhanced display panel for tracked applications."""
        display_container = ctk.CTkFrame(parent, fg_color="transparent")
        display_container.grid(row=2, column=0, sticky="nsew")
        display_container.grid_columnconfigure(0, weight=1)
        display_container.grid_rowconfigure(1, weight=1)

        header_frame = ctk.CTkFrame(display_container, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", pady=(0, 16))
        header_frame.grid_columnconfigure(0, weight=1)

        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("active_limits_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=0, sticky="w")

        self.tracked_apps_frame = ctk.CTkScrollableFrame(
            display_container,
            fg_color=BG_CARD,
            corner_radius=16,
            border_width=1,
            border_color=BORDER_LIGHT
        )
        self.tracked_apps_frame.grid(row=1, column=0, sticky="nsew")
        self.tracked_apps_frame.grid_columnconfigure(0, weight=1)
        self.tracked_apps_frame.grid_rowconfigure(0, weight=1)

        self.tracked_apps_frame.configure(height=200)

        self.empty_state_frame = ctk.CTkFrame(self.tracked_apps_frame, fg_color="transparent")
        self.empty_state_frame.grid_columnconfigure(0, weight=1)
        self.empty_state_frame.grid_rowconfigure(0, weight=1)

        self.empty_label = ctk.CTkLabel(self.empty_state_frame,
                                       text=self.translator.translate("empty_state_text"),
                                       font=self.font_body, text_color=TEXT_MUTED,
                                       justify="center")
        self.empty_label.grid(row=0, column=0, padx=32, pady=0, sticky="nsew")

        self.update_tracked_apps_display()

        self._apply_scaling_fixes()

    def _apply_scaling_fixes(self):
        """Apply fixes for high DPI scaling to ensure timer display is always visible."""
        try:
            import tkinter as tk
            root = tk.Tk()
            scaling = root.winfo_fpixels('1i') / 72.0
            root.destroy()

            if scaling > 1.25:
                min_frame_height = int(250 * scaling)
                min_card_height = int(140 * scaling)
                min_empty_height = int(140 * scaling)
            else:
                min_frame_height = 200
                min_card_height = 120
                min_empty_height = 120

            if hasattr(self, 'tracked_apps_frame') and self.tracked_apps_frame.winfo_exists():
                self.tracked_apps_frame.configure(height=min_frame_height)

            if hasattr(self, 'empty_state_frame') and self.empty_state_frame.winfo_exists():
                pass

            for timer_id, widgets in self.tracked_app_widgets.items():
                if 'card' in widgets and widgets['card'].winfo_exists():
                    scaled_height = int(min_card_height * 0.83)
                    widgets['card'].configure(height=max(scaled_height, 100))

        except Exception as e:
            print(f"Warning: Could not apply scaling fixes: {e}")
            pass

    def _apply_card_scaling(self, card):
        """Apply scaling fixes to an individual timer card."""
        try:
            import tkinter as tk
            root = tk.Tk()
            scaling = root.winfo_fpixels('1i') / 72.0
            root.destroy()

            if scaling > 1.25:
                min_card_height = int(120 * scaling)
            else:
                min_card_height = 100

            card.configure(height=min_card_height)

        except Exception as e:
            card.configure(height=100)
            pass

    def on_closing(self):
        """Handles application closing, checking for unsaved settings and minimize to tray setting."""
        if hasattr(self, '_just_shown') and self._just_shown:
            return

        if hasattr(self, '_settings_content_frame') and self._settings_content_frame.winfo_exists():
            if self._settings_content_frame.has_unsaved_changes():
                result = self._settings_content_frame.show_unsaved_changes_dialog()
                if result == "save":
                    self._settings_content_frame._save_settings()
                elif result == "return":
                    return
                # If "discard", proceed to close without saving

        all_settings = self.logic.get_all_settings()
        background_run_enabled = all_settings.get("background_run_enabled", False)

        import time
        if hasattr(self, '_startup_time'):
            time_since_startup = time.time() - self._startup_time
            if time_since_startup < 2:
                background_run_enabled = False

        if background_run_enabled and self.tray_manager and self.tray_manager.is_tray_available():
            try:
                self.tray_manager.minimize_to_tray()
                return
            except Exception as e:
                print(f"Error minimizing to tray: {e}")
                messagebox.showwarning(
                    "Tray Error",
                    "Could not minimize to system tray. The application will close normally."
                )

        self._quit_application()

    def _quit_application(self):
        """Completely quit the application, cleaning up resources."""
        try:
            if hasattr(self, 'keyboard_handler') and self.keyboard_handler:
                try:
                    self.keyboard_handler.stop()
                except Exception as e:
                    print(f"Warning: Failed to stop keyboard handler: {e}")

            if hasattr(self, 'tray_manager') and self.tray_manager:
                self.tray_manager.cleanup()

            if hasattr(self, 'single_instance_server') and self.single_instance_server:
                try:
                    self.single_instance_server.stop()
                except Exception:
                    pass

            self.logic.stop_tracker()

            self.destroy()
        except Exception as e:
            print(f"Error during application quit: {e}")
            sys.exit(0)

    def handle_set_limit_button(self):
        """Called when the 'Set Limit' button is clicked. Now collects time from three fields."""
        keep_usage = bool(self.keep_usage_checkbox.get())

        hours_str = self.hours_entry.get().strip() or "0"
        minutes_str = self.minutes_entry.get().strip() or "0"
        seconds_str = self.seconds_entry.get().strip() or "0"

        time_values = (hours_str, minutes_str, seconds_str)

        self.logic.set_limit(self.selected_app_name, time_values, keep_usage)
        self._update_selection_ui(self.selected_app_name)

    def on_toggle_keep_usage(self):
        """Saves the state of the 'keep usage' checkbox."""
        new_state = bool(self.keep_usage_checkbox.get())
        self.logic.save_general_settings({"include_previous_usage": new_state})

    def browse_for_app(self):
        filepath = filedialog.askopenfilename(
            title="Select an Application",
            filetypes=(("Executable files", "*.exe"), ("All files", "*.*"))
        )
        if filepath:
            app_name = os.path.basename(filepath)

            if self.logic._is_blocked_program(app_name):
                messagebox.showerror(
                    self.translator.translate("error"),
                    self.translator.translate("error_cannot_block_self", app_name=app_name)
                )
                return

            self._update_selection_ui(app_name)

    def select_app_from_dropdown(self, app_name: str):
        if app_name == self.dropdown_placeholder:
            self.selected_app_name = None
            self.selected_app_label.configure(text=self.translator.translate("selected_app_none"))
            self.hours_entry.delete(0, tk.END)
            self.minutes_entry.delete(0, tk.END)
            self.seconds_entry.delete(0, tk.END)
        elif app_name and app_name != self.translator.translate("dropdown_empty"):
            self._update_selection_ui(app_name)

    def _update_selection_ui(self, app_name: str):
        if not app_name:
            return

        self.selected_app_name = app_name
        self.selected_app_label.configure(text=self.translator.translate("selected_app_label", app_name=self.selected_app_name))

        if self.tracked_app_dropdown:
            self.tracked_app_dropdown.set(app_name)

        self.hours_entry.delete(0, tk.END)
        self.minutes_entry.delete(0, tk.END)
        self.seconds_entry.delete(0, tk.END)

        app_timers = [timer_data for timer_data in self.logic.timers.values() if timer_data["app"] == self.selected_app_name]

        if app_timers:
            limit_info = app_timers[0]
            total_seconds = limit_info["limit"]

            hours = total_seconds // 3600
            minutes = (total_seconds % 3600) // 60
            seconds = total_seconds % 60

            if hours > 0:
                self.hours_entry.insert(0, str(hours))
            if minutes > 0:
                self.minutes_entry.insert(0, str(minutes))
            if seconds > 0:
                self.seconds_entry.insert(0, str(seconds))

    def update_dropdown(self, all_tracked_apps):
        if not hasattr(self, '_dashboard_content_frame') or \
           self.current_view is not self._dashboard_content_frame or \
           not hasattr(self, 'tracked_app_dropdown') or \
           not self.tracked_app_dropdown.winfo_exists():
            return

        if all_tracked_apps:
            new_tracked_app_list = [self.dropdown_placeholder] + all_tracked_apps
        else:
            empty_text = self.translator.translate("dropdown_empty")
            new_tracked_app_list = [empty_text]

        if not hasattr(self, 'tracked_app_list') or self.tracked_app_list != new_tracked_app_list:
            self.tracked_app_list = new_tracked_app_list
            self.tracked_app_dropdown.configure(values=self.tracked_app_list)

            if self.selected_app_name and self.selected_app_name in self.tracked_app_list:
                self.tracked_app_dropdown.set(self.selected_app_name)
            else:
                if all_tracked_apps:
                    self.tracked_app_dropdown.set(self.dropdown_placeholder)
                else:
                    self.tracked_app_dropdown.set(empty_text)

    def update_tracked_apps_display(self, force_update=False):
        if not force_update:
            import time
            current_time = time.time()
            if hasattr(self, '_last_timer_removal_time') and \
               current_time - self._last_timer_removal_time < self._timer_removal_cooldown:
                print(f"[DEBUG][UI] Skipping display update due to cooldown (last removal: {self._last_timer_removal_time}, current: {current_time})")
                return

        if force_update and hasattr(self, '_last_timer_removal_time'):
            print(f"[DEBUG][UI] Force update requested - clearing cooldown")
            self._last_timer_removal_time = 0

        if not hasattr(self, '_dashboard_content_frame') or \
           self.current_view is not self._dashboard_content_frame or \
           not self._dashboard_content_frame.winfo_exists():
            return

        if not hasattr(self, 'tracked_apps_frame') or not self.tracked_apps_frame.winfo_exists():
            return
        if not hasattr(self, 'empty_label') or not self.empty_label.winfo_exists():
            return

        timers_with_limits = set(self.logic.timers.keys())
        displayed_timers = set(self.tracked_app_widgets.keys())

        print(f"[DEBUG][UI] Updating display: timers_with_limits={timers_with_limits}, displayed_timers={displayed_timers}")

        timers_to_remove = displayed_timers - timers_with_limits
        print(f"[DEBUG][UI] Timers to remove: {timers_to_remove}")

        for timer_id in timers_to_remove:
            try:
                if timer_id in self.tracked_app_widgets:
                    card = self.tracked_app_widgets[timer_id]['card']
                    if card and card.winfo_exists():
                        try:
                            card.grid_forget()
                            print(f"[DEBUG][UI] Removed card from grid for timer: {timer_id}")
                        except Exception as grid_error:
                            print(f"[DEBUG][UI] Warning: Could not remove card from grid for timer {timer_id}: {grid_error}")

                        try:
                            card.destroy()
                            print(f"[DEBUG][UI] Successfully destroyed card for timer: {timer_id}")
                        except Exception as destroy_error:
                            print(f"[DEBUG][UI] Warning: Could not destroy card for timer {timer_id}: {destroy_error}")
                    else:
                        print(f"[DEBUG][UI] Card for timer {timer_id} doesn't exist or already destroyed")

                    del self.tracked_app_widgets[timer_id]
                    print(f"[DEBUG][UI] Removed timer {timer_id} from tracked_app_widgets")
                else:
                    print(f"[DEBUG][UI] Timer {timer_id} not found in tracked_app_widgets")
            except Exception as e:
                print(f"[DEBUG][UI] Error removing timer {timer_id}: {e}")

        print(f"[DEBUG][UI] Re-positioning remaining cards after removal")
        try:
            self.tracked_apps_frame.update_idletasks()
            self.update()
        except Exception as e:
            print(f"[DEBUG][UI] Error updating layout: {e}")

        remaining_timers = sorted(list(timers_with_limits))
        for i, timer_id in enumerate(remaining_timers):
            if timer_id in self.tracked_app_widgets:
                try:
                    card = self.tracked_app_widgets[timer_id]['card']
                    if card and card.winfo_exists():
                        card.grid(row=i, column=0, sticky="ew", padx=16, pady=8)
                        print(f"[DEBUG][UI] Repositioned card for timer {timer_id} to row {i}")
                except Exception as reposition_error:
                    print(f"[DEBUG][UI] Warning: Could not reposition card for timer {timer_id}: {reposition_error}")

        print(f"[DEBUG][UI] Final widget count: {len(self.tracked_app_widgets)}")
        print(f"[DEBUG][UI] Final timers in logic: {list(self.logic.timers.keys())}")

        for i, timer_id in enumerate(sorted(list(timers_with_limits))):
            timer_data = self.logic.timers[timer_id]
            app_name = timer_data["app"]
            limit_seconds = timer_data["limit"]
            usage_offset = timer_data["usage_offset"]

            timer_usage_sec = self.logic.timer_usage.get(timer_id, {}).get("total_seconds", 0.0)
            current_usage_towards_limit_sec = max(0, timer_usage_sec - usage_offset)

            is_blocked = self.logic.blocked_for_today.get(timer_id) == datetime.date.today().isoformat()

            if timer_id not in self.tracked_app_widgets:
                self._create_timer_card(timer_id, i)

            self._update_timer_card(timer_id, i, current_usage_towards_limit_sec, limit_seconds, is_blocked)

        if not timers_with_limits:
            self.empty_state_frame.grid(row=0, column=0, sticky="nsew", padx=16, pady=0)
            for timer_id in self.tracked_app_widgets:
                self.tracked_app_widgets[timer_id]['card'].grid_remove()
        else:
            self.empty_state_frame.grid_remove()

    def _create_timer_card(self, timer_id, index):
        """Creates a modern, beautiful card for displaying timer information."""
        timer_data = self.logic.timers[timer_id]
        app_name = timer_data["app"]
        timer_name = timer_data.get("name", f"{app_name} Timer")

        card = ctk.CTkFrame(self.tracked_apps_frame, fg_color=BG_MAIN, corner_radius=16,
                           border_width=1, border_color=BORDER_LIGHT)

        card.configure(height=100)

        card.grid_columnconfigure(0, weight=1)
        card.grid_columnconfigure(1, weight=0)

        info_frame = ctk.CTkFrame(card, fg_color="transparent")
        info_frame.grid(row=0, column=0, sticky="ew", padx=20, pady=16)
        info_frame.grid_columnconfigure(0, weight=1)

        app_icon = "🎮" if any(game in app_name.lower() for game in ['game', 'steam', 'discord', 'epic']) else "💻"
        timer_label = ctk.CTkLabel(info_frame, text=f"{app_icon} {timer_name}",
                                  font=self.font_subheading, text_color=TEXT_PRIMARY, anchor="w")
        timer_label.grid(row=0, column=0, sticky="ew", pady=(0, 8))

        progress_container = ctk.CTkFrame(info_frame, fg_color=BG_PANEL, corner_radius=8, height=12)
        progress_container.grid(row=1, column=0, sticky="ew", pady=(0, 8))
        progress_container.grid_columnconfigure(0, weight=1)

        progress_bar = ctk.CTkProgressBar(progress_container, fg_color=BG_PANEL,
                                         progress_color=PRIMARY_BLUE, corner_radius=6, height=8)
        progress_bar.grid(row=0, column=0, sticky="ew", padx=4, pady=2)

        usage_label = ctk.CTkLabel(info_frame, text="", font=self.font_body_medium,
                                  text_color=TEXT_SECONDARY, anchor="w")
        usage_label.grid(row=2, column=0, sticky="w")

        action_frame = ctk.CTkFrame(card, fg_color="transparent")
        action_frame.grid(row=0, column=1, sticky="nsew", padx=(8, 20), pady=16)
        action_frame.grid_columnconfigure(0, weight=1)
        action_frame.configure(width=140)

        configure_button = ctk.CTkButton(
            action_frame, text=self.translator.translate("configure_button"),
            command=lambda t=timer_id: self._open_keyword_config_for_timer(t),
            font=self.font_button,
            fg_color=PRIMARY_PURPLE,
            hover_color=PRIMARY_PURPLE_HOVER,
            corner_radius=10,
            height=40,
            width=130
        )
        configure_button.grid(row=0, column=0, sticky="ew", pady=(0, 8))

        remove_button = ctk.CTkButton(
            action_frame, text=self.translator.translate("remove_button"),
            command=lambda t=timer_id: self.logic.remove_timer(t),
            font=self.font_button,
            fg_color=DANGER_RED,
            hover_color=DANGER_RED_HOVER,
            corner_radius=10,
            height=40,
            width=130
        )
        remove_button.grid(row=1, column=0, sticky="ew")

        self._apply_card_scaling(card)

        self.tracked_app_widgets[timer_id] = {
            'card': card,
            'app_label': timer_label,
            'progress_bar': progress_bar,
            'usage_label': usage_label,
            'configure_button': configure_button,
            'remove_button': remove_button
        }

    def _update_timer_card(self, timer_id, index, usage_seconds, limit_seconds, is_blocked):
        """Updates an existing timer card with current data."""
        widgets = self.tracked_app_widgets[timer_id]
        timer_data = self.logic.timers[timer_id]
        app_name = timer_data["app"]

        card = widgets['card']

        print(f"[DEBUG][UI] Positioning card for timer {timer_id} at row {index}")
        card.grid(row=index, column=0, sticky="ew", padx=16, pady=8)

        progress = (usage_seconds / limit_seconds) if limit_seconds > 0 else 0
        widgets['progress_bar'].set(min(progress, 1.0))

        if progress >= 1.0:
            widgets['progress_bar'].configure(progress_color=DANGER_RED)
        elif progress >= 0.8:
            widgets['progress_bar'].configure(progress_color=WARNING_ORANGE)
        else:
            widgets['progress_bar'].configure(progress_color=SUCCESS_GREEN)

        usage_formatted = format_time_display(usage_seconds)
        limit_formatted = format_time_display(limit_seconds)

        widgets['usage_label'].configure(text=self.translator.translate("usage_label", usage=usage_formatted, limit=limit_formatted))

        keyword_filter = get_keyword_filter()
        if keyword_filter.is_timer_configured(timer_id):
            widgets['configure_button'].configure(text=self.translator.translate("configure_button_active"))
        else:
            widgets['configure_button'].configure(text=self.translator.translate("configure_button"))

        try:
            latest_name = self.logic.timers.get(timer_id, {}).get("name")
            if latest_name:
                app_icon = "🎮" if any(game in latest_name.lower() for game in ['game', 'steam', 'discord', 'epic']) else "💻"
                widgets['app_label'].configure(text=f"{app_icon} {latest_name}")
        except Exception:
            pass

    def _open_keyword_config_for_timer(self, timer_id: str):
        """Open the keyword configuration dialog for the specified timer."""
        try:
            timer_data = self.logic.timers[timer_id]
            app_name = timer_data["app"]
            print(f"[DEBUG][UI] Opening keyword dialog for timer_id={timer_id} app={app_name}")
            result = show_keyword_config_dialog(self, app_name, self.translator, timer_id=timer_id)

            if result in ["saved", "disabled"]:
                self.update_tracked_apps_display()

                if result == "saved":
                    message = self.translator.translate("keyword_config_saved", app_name=app_name)
                    messagebox.showinfo(self.translator.translate("configuration_saved"), message)
                elif result == "disabled":
                    message = self.translator.translate("keyword_config_disabled", app_name=app_name)
                    messagebox.showinfo(self.translator.translate("configuration_disabled"), message)

        except Exception as e:
            print(f"Error opening keyword configuration: {e}")
            messagebox.showerror(self.translator.translate("error"),
                               self.translator.translate("keyword_config_error"))

    def _open_keyword_config(self, app_name: str):
        """Legacy method for app-level configuration (no timer)."""
        try:
            print(f"[DEBUG][UI] Opening app-level keyword dialog for app={app_name}")
            result = show_keyword_config_dialog(self, app_name, self.translator, timer_id=None)
            if result in ["saved", "disabled"]:
                self.update_tracked_apps_display()
        except Exception as e:
            print(f"Error opening app-level keyword configuration: {e}")


def show_crash_dialog(error_message, exception=None):
    """Show a user-friendly error dialog when the application crashes."""
    try:
        import tkinter as tk
        import tkinter.messagebox as messagebox
        from version import __support_email__

        log_file = None
        try:
            from error_logging import log_crash, log_error
            if exception:
                log_file = log_crash(exception)
            else:
                log_file = log_error(error_message, "CRASH")
        except:
            pass

        root = tk.Tk()
        root.withdraw()

        log_info = f"\n\nCrash details have been logged to: {log_file}" if log_file else ""

        crash_message = f"""Activity Blocker encountered an unexpected error and needs to close.

Error Details:
{error_message}

If this problem persists, please contact support:
Email: {__support_email__}

The error details above can help with troubleshooting.{log_info}"""

        messagebox.showerror(
            "Activity Blocker - Unexpected Error",
            crash_message
        )

        root.destroy()

    except Exception:
        print(f"FATAL ERROR: Activity Blocker crashed with: {error_message}")
        print(f"Please contact support: {__support_email__}")


if __name__ == "__main__":
    try:
        if getattr(sys, 'frozen', False):
            app_dir = os.path.dirname(sys.executable)
        else:
            app_dir = os.path.dirname(os.path.abspath(sys.argv[0]))
        os.chdir(app_dir)

        try:
            if len(sys.argv) > 1 and sys.argv[1] == "--watchdog-service":
                from watchdog import WatchdogService
                import signal as _signal
                def _svc_sig_handler(signum, frame):
                    if 'svc' in globals():
                        try:
                            svc.stop()
                        except Exception:
                            pass
                    sys.exit(0)
                _signal.signal(_signal.SIGINT, _svc_sig_handler)
                _signal.signal(_signal.SIGTERM, _svc_sig_handler)
                svc = WatchdogService()
                if svc.start():
                    while svc.is_running():
                        import time as _time
                        _time.sleep(1)
                else:
                    sys.exit(1)
                sys.exit(0)
        except Exception:
            pass

        try:
            import psutil
            import customtkinter
        except ImportError:
            print("Error: Required libraries not found.")
            print("Please run: pip install customtkinter psutil")
            sys.exit(1)

        try:
            if try_activate_existing_instance():
                sys.exit(0)
        except Exception:
            pass

        start_in_tray = False
        if len(sys.argv) > 1:
            if "--start-in-tray" in sys.argv:
                start_in_tray = True

        app = App(start_in_tray=start_in_tray)

        if start_in_tray and app.tray_manager and app.tray_manager.is_tray_available():
            app.after_idle(lambda: app.tray_manager.minimize_to_tray())

        app.mainloop()

    except KeyboardInterrupt:
        print("\nActivity Blocker was stopped by user (Ctrl+C)")
        sys.exit(0)

    except SystemExit:
        raise

    except Exception as e:
        error_details = f"{type(e).__name__}: {str(e)}"
        show_crash_dialog(error_details, exception=e)
        sys.exit(1)
