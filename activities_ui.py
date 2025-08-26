import customtkinter as ctk
import datetime
import tkinter as tk
from tkinter import filedialog, messagebox

# --- Style Constants (matching main UI) ---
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


class ActivitiesUI(ctk.CTkFrame):
    def __init__(self, master, app_logic=None, **kwargs):
        super().__init__(master, **kwargs)
        self.app_logic = app_logic
        self.translator = app_logic.translator if app_logic else None
        
        # --- Enhanced Typography System ---
        self.font_title = ctk.CTkFont(family="Segoe UI", size=24, weight="bold")
        self.font_heading = ctk.CTkFont(family="Segoe UI", size=18, weight="bold")
        self.font_subheading = ctk.CTkFont(family="Segoe UI", size=16, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=14, weight="normal")
        self.font_body_medium = ctk.CTkFont(family="Segoe UI", size=13, weight="normal")
        self.font_small = ctk.CTkFont(family="Segoe UI", size=12, weight="normal")
        self.font_button = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")
        self.font_label = ctk.CTkFont(family="Segoe UI", size=12, weight="bold")
        self.font_mono = ctk.CTkFont(family="Consolas", size=12, weight="normal")

        # Configure grid
        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure(2, weight=1)  # Content area expands
        
        # State variables
        self.auto_scroll_enabled = True
        
        # Build the modern UI
        self._create_page_header()
        self._create_control_panel()
        self._create_activity_display()
        
        # Load existing activity data after UI is created
        self._load_existing_activities()

    def _create_page_header(self):
        """Creates a modern page header with title and description."""
        header_frame = ctk.CTkFrame(self, fg_color="transparent", height=80)
        header_frame.grid(row=0, column=0, sticky="ew", pady=(0, 24))
        header_frame.grid_columnconfigure(0, weight=1)
        
        title_label = ctk.CTkLabel(header_frame, text=self.translator.translate("activities_title"),
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")
        
        desc_label = ctk.CTkLabel(header_frame, text=self.translator.translate("activities_subtitle"),
                                 font=self.font_body, text_color=TEXT_MUTED)
        desc_label.grid(row=1, column=0, sticky="w", pady=(4, 0))

    def _create_control_panel(self):
        """Creates a modern control panel with activity statistics and action buttons."""
        control_frame = ctk.CTkFrame(self, fg_color=BG_CARD, corner_radius=16)
        control_frame.grid(row=1, column=0, sticky="ew", pady=(0, 24))
        control_frame.grid_columnconfigure(0, weight=1)
        
        # --- Statistics Section ---
        stats_container = ctk.CTkFrame(control_frame, fg_color="transparent")
        stats_container.grid(row=0, column=0, sticky="ew", padx=24, pady=(24, 16))
        stats_container.grid_columnconfigure((0, 1, 2), weight=1)
        
        # Activity Count Stat - get count from persistent storage
        activity_count = self.app_logic.get_activity_count() if self.app_logic else 0
        self._create_stat_card(stats_container, self.translator.translate("activities_detected_stat"), str(activity_count), 0, SUCCESS_GREEN)
        
        # Status Indicator  
        self._create_stat_card(stats_container, self.translator.translate("autoscroll_stat"), self.translator.translate("autoscroll_enabled"), 1, PRIMARY_BLUE)
        
        # Session Time
        session_start = datetime.datetime.now().strftime("%H:%M")
        self._create_stat_card(stats_container, self.translator.translate("session_started_stat"), session_start, 2, PRIMARY_PURPLE)
        
        # --- Control Buttons ---
        button_container = ctk.CTkFrame(control_frame, fg_color="transparent")
        button_container.grid(row=1, column=0, sticky="ew", padx=24, pady=(8, 24))
        button_container.grid_columnconfigure((0, 1, 2, 3), weight=1)
        
        # Clear All Button
        self.clear_button = ctk.CTkButton(
            button_container, text=self.translator.translate("clear_all_button"),
            command=self._clear_all_activities,
            font=self.font_button,
            fg_color=DANGER_RED,
            hover_color=DANGER_RED_HOVER,
            corner_radius=12,
            height=40
        )
        self.clear_button.grid(row=0, column=0, sticky="ew", padx=(0, 8))
        
        # Auto-scroll Toggle
        self.autoscroll_button = ctk.CTkButton(
            button_container, text=self.translator.translate("disable_autoscroll_button"),
            command=self._toggle_auto_scroll,
            font=self.font_button,
            fg_color=PRIMARY_BLUE,
            hover_color=PRIMARY_BLUE_HOVER,
            corner_radius=12,
            height=40
        )
        self.autoscroll_button.grid(row=0, column=1, sticky="ew", padx=4)
        
        # Export Button
        self.export_button = ctk.CTkButton(
            button_container, text=self.translator.translate("export_log_button"),
            command=self._export_activities,
            font=self.font_button,
            fg_color=SUCCESS_GREEN,
            hover_color=SUCCESS_GREEN_HOVER,
            corner_radius=12,
            height=40
        )
        self.export_button.grid(row=0, column=2, sticky="ew", padx=4)
        
        # Refresh Button
        self.refresh_button = ctk.CTkButton(
            button_container, text=self.translator.translate("refresh_button"),
            command=self._refresh_display,
            font=self.font_button,
            fg_color="transparent",
            border_width=2,
            border_color=BORDER_LIGHT,
            text_color=TEXT_SECONDARY,
            hover_color=BG_CARD_HOVER,
            corner_radius=12,
            height=40
        )
        self.refresh_button.grid(row=0, column=3, sticky="ew", padx=(8, 0))

    def _create_stat_card(self, parent, title, value, column, color):
        """Creates a statistics card with title and value."""
        card = ctk.CTkFrame(parent, fg_color=BG_PANEL, corner_radius=12)
        card.grid(row=0, column=column, sticky="ew", padx=4 if column != 0 else (0, 4))
        card.grid_columnconfigure(0, weight=1)
        
        title_label = ctk.CTkLabel(card, text=title, font=self.font_small, text_color=TEXT_MUTED)
        title_label.grid(row=0, column=0, padx=16, pady=(12, 4))
        
        value_label = ctk.CTkLabel(card, text=value, font=self.font_subheading, text_color=color)
        value_label.grid(row=1, column=0, padx=16, pady=(0, 12))
        
        # Store reference for updates
        if "Activities" in title:
            self.activity_count_label = value_label
        elif "Auto-scroll" in title:
            self.autoscroll_status_label = value_label

    def _create_activity_display(self):
        """Creates a modern activity display with enhanced styling."""
        # Container for the entire display section
        display_container = ctk.CTkFrame(self, fg_color="transparent")
        display_container.grid(row=2, column=0, sticky="nsew")
        display_container.grid_columnconfigure(0, weight=1)
        display_container.grid_rowconfigure(1, weight=1)
        
        # Section Header
        header_frame = ctk.CTkFrame(display_container, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", pady=(0, 16))
        header_frame.grid_columnconfigure(0, weight=1)
        
        header_title = ctk.CTkLabel(header_frame, text=self.translator.translate("activity_log_title"),
                                   font=self.font_heading, text_color=TEXT_PRIMARY)
        header_title.grid(row=0, column=0, sticky="w")
        
        header_subtitle = ctk.CTkLabel(header_frame, text=self.translator.translate("activity_log_subtitle"),
                                      font=self.font_body, text_color=TEXT_MUTED)
        header_subtitle.grid(row=1, column=0, sticky="w", pady=(2, 0))
        
        # Modern Activity Log Container
        log_container = ctk.CTkFrame(display_container, fg_color=BG_CARD, corner_radius=16,
                                    border_width=1, border_color=BORDER_LIGHT)
        log_container.grid(row=1, column=0, sticky="nsew")
        log_container.grid_columnconfigure(0, weight=1)
        log_container.grid_rowconfigure(0, weight=1)
        
        # Enhanced Textbox with modern styling
        self.textbox = ctk.CTkTextbox(
            log_container,
            wrap="word",
            fg_color=BG_MAIN,
            text_color=TEXT_PRIMARY,
            font=self.font_mono,
            corner_radius=12,
            border_width=0,
            scrollbar_button_color=PRIMARY_BLUE,
            scrollbar_button_hover_color=PRIMARY_BLUE_HOVER
        )
        self.textbox.grid(row=0, column=0, sticky="nsew", padx=16, pady=16)
        
        # Initialize with welcome message
        self._insert_welcome_message()
        self.textbox.configure(state="disabled")

    def _insert_welcome_message(self):
        """Inserts a modern welcome message into the activity log."""
        current_time = datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        welcome_text = f"""{self.translator.translate("welcome_message_title")}

{self.translator.translate("welcome_message_monitoring")}
{self.translator.translate("welcome_message_apps_below")}
{self.translator.translate("welcome_message_session_start", current_time=current_time)}

"""
        self.textbox.insert("end", welcome_text)

    def _clear_all_activities(self):
        """Clears all activities with confirmation dialog."""
        activity_count = self.app_logic.get_activity_count() if self.app_logic else 0
        if activity_count > 0:
            result = messagebox.askyesno(
                self.translator.translate("clear_activities_title"), 
                self.translator.translate("clear_activities_prompt", activity_count=activity_count),
                icon="warning"
            )
            if not result:
                return
        
        # Clear activities from persistent storage
        if self.app_logic:
            self.app_logic.clear_activity_log()
        
        # Clear and reset UI
        self.textbox.configure(state="normal")
        self.textbox.delete("1.0", "end")
        self._insert_welcome_message()
        self.textbox.configure(state="disabled")
        
        # Update activity count display
        self.activity_count_label.configure(text="0")

    def _toggle_auto_scroll(self):
        """Toggles auto-scroll functionality."""
        self.auto_scroll_enabled = not self.auto_scroll_enabled
        
        if self.auto_scroll_enabled:
            self.autoscroll_button.configure(text=self.translator.translate("disable_autoscroll_button"))
            self.autoscroll_status_label.configure(text=self.translator.translate("autoscroll_enabled"), text_color=SUCCESS_GREEN)
        else:
            self.autoscroll_button.configure(text=self.translator.translate("enable_autoscroll_button"))
            self.autoscroll_status_label.configure(text=self.translator.translate("autoscroll_disabled"), text_color=WARNING_ORANGE)

    def _export_activities(self):
        """Exports activity log to a text file."""
        activity_count = self.app_logic.get_activity_count() if self.app_logic else 0
        if activity_count == 0:
            messagebox.showinfo(self.translator.translate("export_title"), self.translator.translate("export_no_activities"))
            return
            
        filename = filedialog.asksaveasfilename(
            title=self.translator.translate("export_log_dialog_title"),
            defaultextension=".txt",
            filetypes=[(self.translator.translate("export_file_type_text"), "*.txt"), 
                       (self.translator.translate("export_file_type_all"), "*.*")],
            initialfile=f"activity_log_{datetime.datetime.now().strftime('%Y%m%d_%H%M%S')}.txt"
        )
        
        if filename:
            try:
                content = self.textbox.get("1.0", "end-1c")
                with open(filename, "w", encoding="utf-8") as f:
                    f.write(content)
                messagebox.showinfo(self.translator.translate("export_complete_title"), 
                                  self.translator.translate("export_complete_message", filename=filename))
            except Exception as e:
                messagebox.showerror(self.translator.translate("export_error_title"), 
                                   self.translator.translate("export_error_message", e=str(e)))

    def _refresh_display(self):
        """Refreshes the display (placeholder for future functionality)."""
        # For now, just scroll to bottom if auto-scroll is enabled
        if self.auto_scroll_enabled:
            self.textbox.see("end")

    def add_activity_entry(self, activity_message: str):
        """Adds a new activity entry with enhanced formatting and modern styling."""
        timestamp = datetime.datetime.now()
        time_str = timestamp.strftime("%H:%M:%S")
        date_str = timestamp.strftime("%Y-%m-%d")
        
        # Create clean activity entry format without borders
        entry = f"🕒 {time_str} - 📱 {activity_message} - 📅 {date_str}\n\n"
        
        self.textbox.configure(state="normal")
        self.textbox.insert("end", entry)
        
        # Auto-scroll if enabled
        if self.auto_scroll_enabled:
            self.textbox.see("end")
            
        self.textbox.configure(state="disabled")
        
        # Update activity count display from persistent storage
        if self.app_logic:
            activity_count = self.app_logic.get_activity_count()
            self.activity_count_label.configure(text=str(activity_count))
    
    def _load_existing_activities(self):
        """Loads existing activity entries from persistent storage when UI is created."""
        if not self.app_logic:
            return
            
        # Get all existing activity entries
        activity_entries = self.app_logic.get_activity_log_entries()
        
        if activity_entries:
            self.textbox.configure(state="normal")
            
            # Add all existing entries to the textbox
            for entry in activity_entries:
                activity_text = f"🕒 {entry['time_str']} - 📱 {entry['message']} - 📅 {entry['date_str']}\n\n"
                self.textbox.insert("end", activity_text)
            
            # Auto-scroll to bottom if enabled
            if self.auto_scroll_enabled:
                self.textbox.see("end")
                
            self.textbox.configure(state="disabled")
            
            # Update activity count display
            activity_count = self.app_logic.get_activity_count()
            if hasattr(self, 'activity_count_label'):
                self.activity_count_label.configure(text=str(activity_count))
