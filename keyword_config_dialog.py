# FILE: keyword_config_dialog.py
"""
Keyword Configuration Dialog for Activity Blocker

This module provides a modern, user-friendly dialog for configuring keyword-based
filtering for application time tracking.
"""

import customtkinter as ctk
import tkinter as tk
from tkinter import messagebox
from typing import List, Optional, Dict, Any
from keyword_filter import get_keyword_filter
from background_watcher import get_background_watcher
from icon_utils import set_window_icon, set_window_icon_and_dark_mode  # Import icon utilities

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
BORDER_ACCENT = "#3B82F6"     # Accent border


class KeywordConfigDialog(ctk.CTkToplevel):
    """
    Modern dialog for configuring keyword-based filtering for an application.
    
    Allows users to:
    - Set keywords/phrases that trigger timer tracking
    - Configure case sensitivity
    - Choose blocking mode (full app vs keyword-only)
    """
    
    def __init__(self, parent, app_name: str, translator=None, timer_id: str = None):
        """
        Initialize the keyword configuration dialog.
        
        Args:
            parent: Parent window
            app_name: Name of the application to configure
            translator: Translator instance for internationalization
        """
        super().__init__(parent)
        
        self.app_name = app_name
        self.timer_id = timer_id  # If provided, configure per-timer; else per-app
        self.translator = translator
        self.keyword_filter = get_keyword_filter()
        self.background_watcher = get_background_watcher()
        self.result = None  # Will store the configuration result
        
        # Load current configurations (timer-level overrides app-level)
        if self.timer_id:
            self.current_config = self.keyword_filter.get_timer_keywords(self.timer_id)
            self.current_bg_config = self.background_watcher.get_timer_background_detection(self.timer_id)
            print(f"[DEBUG][DIALOG] Loaded TIMER configs timer_id={self.timer_id} app={self.app_name}: kw={self.current_config} bg={self.current_bg_config}")
        else:
            self.current_config = self.keyword_filter.get_app_keywords(app_name)
            self.current_bg_config = self.background_watcher.get_app_background_detection(app_name)
            print(f"[DEBUG][DIALOG] Loaded APP configs app={self.app_name}: kw={self.current_config} bg={self.current_bg_config}")
        
        # Configure window
        self.title(self.translator.translate("keyword_dialog_title", app_name=app_name))
        self.geometry("800x800")  # Made larger
        self.resizable(True, True)  # Allow resizing
        self.configure(fg_color=BG_MAIN)
        self.minsize(700, 600)  # Set minimum size
        
        # Make dialog modal
        self.transient(parent)
        self.grab_set()
        
        # Center the dialog
        self._center_dialog()
        
        # Set custom icon with multiple attempts (dialog windows need special handling)
        self._set_dialog_icon()
        
        # --- Enhanced Typography System ---
        self.font_title = ctk.CTkFont(family="Segoe UI", size=20, weight="bold")
        self.font_heading = ctk.CTkFont(family="Segoe UI", size=16, weight="bold")
        self.font_subheading = ctk.CTkFont(family="Segoe UI", size=14, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=13, weight="normal")
        self.font_small = ctk.CTkFont(family="Segoe UI", size=12, weight="normal")
        self.font_button = ctk.CTkFont(family="Segoe UI", size=13, weight="bold")
        
        # State variables
        self.keywords_list = self.current_config.get("keywords", []).copy()
        self.case_sensitive_var = tk.BooleanVar(value=self.current_config.get("case_sensitive", False))
        self.block_mode_var = tk.StringVar(value=self.current_config.get("block_mode", "full_app"))
        self.enabled_var = tk.BooleanVar(value=self.current_config.get("enabled", False))
        self.background_detection_var = tk.BooleanVar(value=self.current_bg_config.get("enabled", False))
        self.reverse_keywords_var = tk.BooleanVar(value=self.current_config.get("reverse_keywords", False)) # New state variable
        
        # Build the UI
        self._create_ui()
        
        # Update UI state
        self._update_keyword_display()
        self._update_enabled_state()
        self._update_background_state()
        
        # Try setting icon again after UI is fully built
        self.after(500, lambda: self._try_set_icon())
        self.after(1000, lambda: self._try_set_icon())
        
        # Handle window close
        self.protocol("WM_DELETE_WINDOW", self._on_cancel)
    
    def _set_dialog_icon(self):
        """Set custom icon for the dialog window with multiple attempts."""
        try:
            import os
            
            # Method 1: Try immediate icon setting
            set_window_icon(self)
            
            # Method 2: Try with small delays (dialog windows need time to initialize)
            self.after(50, lambda: self._try_set_icon())
            self.after(150, lambda: self._try_set_icon())
            self.after(300, lambda: self._try_set_icon())
            
            # Method 3: Use the enhanced function with multiple attempts
            self.after(100, lambda: set_window_icon_and_dark_mode(self))
            
        except Exception as e:
            print(f"Warning: Could not set dialog icon: {e}")
    
    def _try_set_icon(self):
        """Helper method to try setting the icon."""
        try:
            import os
            
            # Try direct ICO file approach
            ico_path = os.path.join(os.path.dirname(__file__), "logo", "logo_icon.ico")
            print(f"[ICON DEBUG] Trying to set icon: {ico_path}")
            print(f"[ICON DEBUG] File exists: {os.path.exists(ico_path)}")
            
            if os.path.exists(ico_path):
                self.wm_iconbitmap(ico_path)
                print(f"[ICON DEBUG] ✅ Successfully set icon using wm_iconbitmap")
            else:
                # Fallback to the utility function
                set_window_icon(self)
                print(f"[ICON DEBUG] ✅ Used fallback set_window_icon function")
                
        except Exception as e:
            print(f"[ICON DEBUG] ❌ Failed to set icon: {e}")
            # Try alternative method
            try:
                set_window_icon(self)
                print(f"[ICON DEBUG] ✅ Fallback method succeeded")
            except Exception as e2:
                print(f"[ICON DEBUG] ❌ Fallback also failed: {e2}")
    
    def _center_dialog(self):
        """Center the dialog on the parent window."""
        self.update_idletasks()
        parent_x = self.master.winfo_x()
        parent_y = self.master.winfo_y()
        parent_width = self.master.winfo_width()
        parent_height = self.master.winfo_height()
        
        # Use fixed size instead of requested size to avoid shrinking
        dialog_width = 800
        dialog_height = 800
        
        x = parent_x + (parent_width // 2) - (dialog_width // 2)
        y = parent_y + (parent_height // 2) - (dialog_height // 2)
        
        # Ensure the dialog doesn't go off-screen
        x = max(0, x)
        y = max(0, y)
        
        self.geometry(f"{dialog_width}x{dialog_height}+{x}+{y}")
    
    def _create_ui(self):
        """Create the complete UI for the dialog."""
        # Configure main grid
        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure(1, weight=1)
        
        # Header section
        self._create_header()
        
        # Scrollable main content area
        self._create_scrollable_main_content()
        
        # Footer with action buttons
        self._create_footer()
    
    def _create_header(self):
        """Create the dialog header with title and description."""
        header_frame = ctk.CTkFrame(self, fg_color="transparent")
        header_frame.grid(row=0, column=0, sticky="ew", padx=32, pady=(32, 24))
        header_frame.grid_columnconfigure(0, weight=1)
        
        # Title with app icon
        title_label = ctk.CTkLabel(header_frame, text=self.translator.translate("keyword_dialog_header_title"),
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")
        
        # App name
        app_label = ctk.CTkLabel(header_frame, text=self.translator.translate("keyword_dialog_header_subtitle", app_name=self.app_name),
                                font=self.font_heading, text_color=TEXT_ACCENT)
        app_label.grid(row=1, column=0, sticky="w", pady=(4, 0))
        
        # Description
        desc_label = ctk.CTkLabel(header_frame, text=self.translator.translate("keyword_dialog_description"),
                                 font=self.font_body, text_color=TEXT_MUTED,
                                 wraplength=550, justify="left")
        desc_label.grid(row=2, column=0, sticky="ew", pady=(8, 0))
    
    def _create_scrollable_main_content(self):
        """Create the main configuration content with scrolling support."""
        # Create scrollable frame for the main content
        self.scrollable_content = ctk.CTkScrollableFrame(
            self,
            fg_color=BG_CARD,
            corner_radius=16,
            border_width=1,
            border_color=BORDER_LIGHT
        )
        self.scrollable_content.grid(row=1, column=0, sticky="nsew", padx=32, pady=(0, 24))
        self.scrollable_content.grid_columnconfigure(0, weight=1)
        
        # Enable/Disable keyword filtering
        self._create_enable_section(self.scrollable_content, 0)
        
        # Keywords configuration  
        self._create_keywords_section(self.scrollable_content, 1)
        
        # Background detection section
        self._create_background_detection_section(self.scrollable_content, 2)
        
        # Options section
        self._create_options_section(self.scrollable_content, 3)
        
        # Preview section
        self._create_preview_section(self.scrollable_content, 4)
    
    def _create_enable_section(self, parent, row):
        """Create the enable/disable section."""
        enable_frame = ctk.CTkFrame(parent, fg_color="transparent")
        enable_frame.grid(row=row, column=0, sticky="ew", padx=24, pady=(24, 16))
        enable_frame.grid_columnconfigure(1, weight=1)
        
        self.enable_checkbox = ctk.CTkCheckBox(
            enable_frame,
            text=self.translator.translate("keyword_enable_section_title"),
            variable=self.enabled_var,
            command=self._update_enabled_state,
            font=self.font_subheading,
            text_color=TEXT_PRIMARY,
            checkbox_height=24,
            checkbox_width=24,
            border_width=2,
            fg_color=PRIMARY_BLUE,
            hover_color=PRIMARY_BLUE_HOVER,
            corner_radius=6
        )
        self.enable_checkbox.grid(row=0, column=0, columnspan=2, sticky="w")
        
        # Help text
        help_label = ctk.CTkLabel(enable_frame, text=self.translator.translate("keyword_enable_help_text"),
                                 font=self.font_small, text_color=TEXT_MUTED)
        help_label.grid(row=1, column=0, columnspan=2, sticky="w", pady=(4, 0))

        # Reversed Keywords checkbox
        self.reverse_keywords_checkbox = ctk.CTkCheckBox(
            enable_frame,
            text=self.translator.translate("keyword_reverse_section_title"),
            variable=self.reverse_keywords_var,
            command=self._update_preview,
            font=self.font_body,
            text_color=TEXT_SECONDARY,
            checkbox_height=20,
            checkbox_width=20,
            border_width=2,
            fg_color=PRIMARY_PURPLE,
            hover_color=PRIMARY_PURPLE_HOVER,
            corner_radius=4
        )
        self.reverse_keywords_checkbox.grid(row=2, column=0, columnspan=2, sticky="w", pady=(16, 0))

        # Reversed Keywords help text
        reverse_help_label = ctk.CTkLabel(enable_frame, text=self.translator.translate("keyword_reverse_help_text"),
                                 font=self.font_small, text_color=TEXT_MUTED)
        reverse_help_label.grid(row=3, column=0, columnspan=2, sticky="w", pady=(4, 0))
    
    def _create_keywords_section(self, parent, row):
        """Create the keywords configuration section."""
        keywords_frame = ctk.CTkFrame(parent, fg_color=BG_PANEL, corner_radius=12)
        keywords_frame.grid(row=row, column=0, sticky="ew", padx=24, pady=8)
        keywords_frame.grid_columnconfigure(0, weight=1)
        
        # Section title
        keywords_title = ctk.CTkLabel(keywords_frame, text=self.translator.translate("keyword_config_section_title"),
                                     font=self.font_heading, text_color=TEXT_PRIMARY)
        keywords_title.grid(row=0, column=0, sticky="w", padx=16, pady=(16, 8))
        
        # Keywords input section
        input_container = ctk.CTkFrame(keywords_frame, fg_color="transparent")
        input_container.grid(row=1, column=0, sticky="ew", padx=16, pady=(0, 8))
        input_container.grid_columnconfigure(0, weight=1)
        
        # Input field
        self.keyword_entry = ctk.CTkEntry(
            input_container,
            placeholder_text=self.translator.translate("keyword_entry_placeholder"),
            font=self.font_body,
            fg_color=BG_MAIN,
            border_color=BORDER_LIGHT,
            text_color=TEXT_PRIMARY,
            placeholder_text_color=TEXT_MUTED,
            height=36
        )
        self.keyword_entry.grid(row=0, column=0, sticky="ew", padx=(0, 8))
        self.keyword_entry.bind("<Return>", lambda e: self._add_keyword())
        
        # Add button
        add_button = ctk.CTkButton(
            input_container, text=self.translator.translate("keyword_add_button"),
            command=self._add_keyword,
            font=self.font_button,
            fg_color=SUCCESS_GREEN,
            hover_color=SUCCESS_GREEN_HOVER,
            corner_radius=8,
            height=36,
            width=80
        )
        add_button.grid(row=0, column=1)
        
        # Keywords display area
        self.keywords_display_frame = ctk.CTkScrollableFrame(
            keywords_frame,
            fg_color=BG_MAIN,
            corner_radius=8,
            height=200  # Increased height for better visibility
        )
        self.keywords_display_frame.grid(row=2, column=0, sticky="ew", padx=16, pady=(8, 16))
        self.keywords_display_frame.grid_columnconfigure(0, weight=1)
    
    def _create_background_detection_section(self, parent, row):
        """Create the background detection configuration section."""
        bg_frame = ctk.CTkFrame(parent, fg_color=BG_PANEL, corner_radius=12)
        bg_frame.grid(row=row, column=0, sticky="ew", padx=24, pady=8)
        bg_frame.grid_columnconfigure(0, weight=1)
        
        # Section title
        bg_title = ctk.CTkLabel(bg_frame, text=self.translator.translate("background_detection_section_title"),
                               font=self.font_heading, text_color=TEXT_PRIMARY)
        bg_title.grid(row=0, column=0, sticky="w", padx=16, pady=(16, 8))
        
        # Background detection checkbox (independent of keyword filtering)
        self.background_checkbox = ctk.CTkCheckBox(
            bg_frame,
            text=self.translator.translate("background_detection_enable_checkbox"),
            variable=self.background_detection_var,
            command=self._update_preview,
            font=self.font_body,
            text_color=TEXT_SECONDARY,
            checkbox_height=20,
            checkbox_width=20,
            border_width=2,
            fg_color=PRIMARY_PURPLE,
            hover_color=PRIMARY_PURPLE_HOVER,
            corner_radius=4
        )
        self.background_checkbox.grid(row=1, column=0, sticky="w", padx=16, pady=4)
        
        # Help text
        help_label = ctk.CTkLabel(bg_frame, text=self.translator.translate("background_detection_help_text"),
                                 font=self.font_small, text_color=TEXT_MUTED, wraplength=500, justify="left")
        help_label.grid(row=2, column=0, sticky="w", padx=16, pady=(4, 16))
    
    def _create_options_section(self, parent, row):
        """Create the options configuration section."""
        options_frame = ctk.CTkFrame(parent, fg_color=BG_PANEL, corner_radius=12)
        options_frame.grid(row=row, column=0, sticky="ew", padx=24, pady=8)
        options_frame.grid_columnconfigure(0, weight=1)
        
        # Section title
        options_title = ctk.CTkLabel(options_frame, text=self.translator.translate("keyword_options_section_title"),
                                    font=self.font_heading, text_color=TEXT_PRIMARY)
        options_title.grid(row=0, column=0, sticky="w", padx=16, pady=(16, 8))
        
        # Case sensitivity option
        case_frame = ctk.CTkFrame(options_frame, fg_color="transparent")
        case_frame.grid(row=1, column=0, sticky="ew", padx=16, pady=4)
        
        self.case_checkbox = ctk.CTkCheckBox(
            case_frame,
            text=self.translator.translate("keyword_case_sensitive_checkbox"),
            variable=self.case_sensitive_var,
            font=self.font_body,
            text_color=TEXT_SECONDARY,
            checkbox_height=20,
            checkbox_width=20,
            border_width=2,
            fg_color=PRIMARY_BLUE,
            hover_color=PRIMARY_BLUE_HOVER,
            corner_radius=4
        )
        self.case_checkbox.grid(row=0, column=0, sticky="w")
        
        # Block mode options
        block_mode_frame = ctk.CTkFrame(options_frame, fg_color="transparent")
        block_mode_frame.grid(row=2, column=0, sticky="ew", padx=16, pady=(8, 16))
        block_mode_frame.grid_columnconfigure(0, weight=1)
        
        block_title = ctk.CTkLabel(block_mode_frame, text=self.translator.translate("keyword_block_mode_title"),
                                  font=self.font_subheading, text_color=TEXT_PRIMARY)
        block_title.grid(row=0, column=0, sticky="w", pady=(0, 8))
        
        # Radio buttons for block mode
        self.block_full_radio = ctk.CTkRadioButton(
            block_mode_frame,
            text=self.translator.translate("keyword_block_mode_full_app"),
            variable=self.block_mode_var,
            value="full_app",
            font=self.font_body,
            text_color=TEXT_SECONDARY,
            fg_color=PRIMARY_BLUE,
            hover_color=PRIMARY_BLUE_HOVER
        )
        self.block_full_radio.grid(row=1, column=0, sticky="w", pady=2)
        
        self.block_keyword_radio = ctk.CTkRadioButton(
            block_mode_frame,
            text=self.translator.translate("keyword_block_mode_keyword_only"),
            variable=self.block_mode_var,
            value="keyword_only",
            font=self.font_body,
            text_color=TEXT_SECONDARY,
            fg_color=PRIMARY_BLUE,
            hover_color=PRIMARY_BLUE_HOVER
        )
        self.block_keyword_radio.grid(row=2, column=0, sticky="w", pady=2)
    
    def _create_preview_section(self, parent, row):
        """Create the preview section showing current configuration."""
        preview_frame = ctk.CTkFrame(parent, fg_color=BG_PANEL, corner_radius=12)
        preview_frame.grid(row=row, column=0, sticky="ew", padx=24, pady=(8, 24))
        preview_frame.grid_columnconfigure(0, weight=1)
        
        preview_title = ctk.CTkLabel(preview_frame, text=self.translator.translate("keyword_preview_section_title"),
                                    font=self.font_heading, text_color=TEXT_PRIMARY)
        preview_title.grid(row=0, column=0, sticky="w", padx=16, pady=(16, 8))
        
        self.preview_label = ctk.CTkLabel(
            preview_frame,
            text="",
            font=self.font_body,
            text_color=TEXT_MUTED,
            justify="left",
            wraplength=500
        )
        self.preview_label.grid(row=1, column=0, sticky="ew", padx=16, pady=(0, 16))
    
    def _create_footer(self):
        """Create the footer with action buttons."""
        footer_frame = ctk.CTkFrame(self, fg_color="transparent")
        footer_frame.grid(row=2, column=0, sticky="ew", padx=32, pady=(0, 32))
        footer_frame.grid_columnconfigure((0, 1, 2), weight=1)
        
        # Cancel button
        cancel_button = ctk.CTkButton(
            footer_frame, text=self.translator.translate("keyword_dialog_cancel_button"),
            command=self._on_cancel,
            font=self.font_button,
            fg_color="transparent",
            border_width=2,
            border_color=BORDER_LIGHT,
            text_color=TEXT_SECONDARY,
            hover_color=BG_CARD_HOVER,
            corner_radius=12,
            height=44
        )
        cancel_button.grid(row=0, column=0, sticky="ew", padx=(0, 8))
        
        # Reset button
        reset_button = ctk.CTkButton(
            footer_frame, text=self.translator.translate("keyword_dialog_reset_button"),
            command=self._on_reset,
            font=self.font_button,
            fg_color=WARNING_ORANGE,
            hover_color="#D97706",
            corner_radius=12,
            height=44
        )
        reset_button.grid(row=0, column=1, sticky="ew", padx=4)
        
        # Save button
        save_button = ctk.CTkButton(
            footer_frame, text=self.translator.translate("keyword_dialog_save_button"),
            command=self._on_save,
            font=self.font_button,
            fg_color=SUCCESS_GREEN,
            hover_color=SUCCESS_GREEN_HOVER,
            corner_radius=12,
            height=44
        )
        save_button.grid(row=0, column=2, sticky="ew", padx=(8, 0))
    
    def _add_keyword(self):
        """Add a new keyword to the list."""
        keyword = self.keyword_entry.get().strip()
        if not keyword:
            return
        
        if keyword in self.keywords_list:
            messagebox.showwarning(self.translator.translate("keyword_dialog_duplicate_keyword_title"), 
                                 self.translator.translate("keyword_dialog_duplicate_keyword_message", keyword=keyword))
            return
        
        self.keywords_list.append(keyword)
        self.keyword_entry.delete(0, tk.END)
        self._update_keyword_display()
        self._update_preview()
    
    def _remove_keyword(self, keyword):
        """Remove a keyword from the list."""
        if keyword in self.keywords_list:
            self.keywords_list.remove(keyword)
            self._update_keyword_display()
            self._update_preview()
    
    def _update_keyword_display(self):
        """Update the display of current keywords."""
        # Clear existing widgets
        for widget in self.keywords_display_frame.winfo_children():
            widget.destroy()
        
        if not self.keywords_list:
            empty_label = ctk.CTkLabel(
                self.keywords_display_frame,
                text=self.translator.translate("keyword_empty_state"),
                font=self.font_small,
                text_color=TEXT_MUTED
            )
            empty_label.grid(row=0, column=0, pady=16)
            return
        
        # Display each keyword with remove button
        for i, keyword in enumerate(self.keywords_list):
            keyword_frame = ctk.CTkFrame(self.keywords_display_frame, fg_color=BG_CARD, corner_radius=8)
            keyword_frame.grid(row=i, column=0, sticky="ew", pady=2)
            keyword_frame.grid_columnconfigure(0, weight=1)
            
            keyword_label = ctk.CTkLabel(keyword_frame, text=f"• {keyword}",
                                        font=self.font_body, text_color=TEXT_PRIMARY, anchor="w")
            keyword_label.grid(row=0, column=0, sticky="ew", padx=12, pady=8)
            
            remove_btn = ctk.CTkButton(
                keyword_frame, text="✕",
                command=lambda k=keyword: self._remove_keyword(k),
                font=ctk.CTkFont(size=12, weight="bold"),
                fg_color=DANGER_RED,
                hover_color=DANGER_RED_HOVER,
                corner_radius=6,
                width=30,
                height=30
            )
            remove_btn.grid(row=0, column=1, padx=(8, 12))
    
    def _update_enabled_state(self):
        """Update UI state based on enabled checkbox."""
        enabled = self.enabled_var.get()
        
        # Enable/disable keyword configuration widgets only
        widgets_to_toggle = [
            self.keyword_entry,
            self.case_checkbox,
            self.block_full_radio,
            self.block_keyword_radio,
            self.reverse_keywords_checkbox # Add the new checkbox here
        ]
        
        for widget in widgets_to_toggle:
            if enabled:
                widget.configure(state="normal")
            else:
                widget.configure(state="disabled")
        
        # Update the keywords display frame
        for widget in self.keywords_display_frame.winfo_children():
            # Note: CTkFrame doesn't have state, so we'll need to handle this differently
            pass
        
        self._update_preview()
    
    def _update_background_state(self):
        """Update background detection UI state (always enabled, independent of keywords)."""
        # Background detection is always available, no need to disable based on keyword settings
        pass
    
    def _update_preview(self):
        """Update the configuration preview."""
        keywords_enabled = self.enabled_var.get()
        has_keywords = bool(self.keywords_list)
        has_background = self.background_detection_var.get()
        
        preview_parts = []
        
        # Keyword filtering preview
        if keywords_enabled and has_keywords:
            keyword_count = len(self.keywords_list)
            case_text = self.translator.translate("keyword_preview_case_sensitive") if self.case_sensitive_var.get() else self.translator.translate("keyword_preview_case_insensitive")
            block_mode = self.block_mode_var.get()
            block_text = self.translator.translate("keyword_preview_blocks_entire_app") if block_mode == "full_app" else self.translator.translate("keyword_preview_blocks_keywords_only")
            
            keyword_preview = self.translator.translate("keyword_preview_active", 
                                                      keyword_count=keyword_count, 
                                                      case_text=case_text, 
                                                      block_text=block_text)

            # Add reversed keyword preview
            if self.reverse_keywords_var.get():
                keyword_preview += f", {self.translator.translate('keyword_preview_reversed')}"
            preview_parts.append(f"🔍 {keyword_preview}")
        elif keywords_enabled:
            preview_parts.append(f"🔍 {self.translator.translate('keyword_preview_no_keywords')}")
        
        # Background detection preview
        if has_background:
            preview_parts.append(f"🔄 {self.translator.translate('background_detection_preview_enabled')}")
        
        # Combined or default state
        if not preview_parts:
            preview_text = "⏱️ Timer runs only when application is actively focused"
        elif len(preview_parts) == 1:
            preview_text = preview_parts[0]
        else:
            preview_text = "\n".join(preview_parts)
            if keywords_enabled and has_keywords and has_background:
                preview_text += f"\n\n✨ {self.translator.translate('background_detection_combined_preview')}"
        
        self.preview_label.configure(text=preview_text)
    
    def _on_save(self):
        """Handle save button click."""
        # Save keyword configuration
        if self.timer_id:
            keyword_success = self.keyword_filter.set_timer_keywords(
                self.timer_id,
                self.app_name,
                self.keywords_list,
                self.case_sensitive_var.get(),
                self.block_mode_var.get(),
                self.reverse_keywords_var.get() # Pass the new state
            )
        else:
            keyword_success = self.keyword_filter.set_app_keywords(
                self.app_name,
                self.keywords_list,
                self.case_sensitive_var.get(),
                self.block_mode_var.get(),
                self.reverse_keywords_var.get() # Pass the new state
            )
        
        # Save background detection configuration separately
        if self.timer_id:
            bg_success = self.background_watcher.set_timer_background_detection(
                self.timer_id,
                self.app_name,
                self.background_detection_var.get()
            )
        else:
            bg_success = self.background_watcher.set_app_background_detection(
                self.app_name,
                self.background_detection_var.get()
            )
        
        if not keyword_success or not bg_success:
            messagebox.showerror(self.translator.translate("error"), self.translator.translate("keyword_config_error"))
            return
        
        # Handle keyword filtering state
        if self.enabled_var.get() and self.keywords_list:
            # Enable keyword filtering only if there are keywords
            pass  # Already saved above
        else:
            # Disable keyword filtering if no keywords or disabled
            if self.timer_id:
                self.keyword_filter.remove_timer_keywords(self.timer_id)
            else:
                self.keyword_filter.remove_app_keywords(self.app_name)
        
        # Handle background detection state (independent)
        if not self.background_detection_var.get():
            # Remove background detection if disabled
            if self.timer_id:
                self.background_watcher.remove_timer_background_detection(self.timer_id)
            else:
                self.background_watcher.remove_app_background_detection(self.app_name)
        
        # Set result based on whether any configuration was saved
        if (self.enabled_var.get() and self.keywords_list) or self.background_detection_var.get():
            self.result = "saved"
        else:
            self.result = "disabled"
        
        try:
            # Update timer display name (per-timer only)
            if self.timer_id:
                from logic import AppLogic  # avoid circular at module import
                if hasattr(self.master, 'logic') and isinstance(self.master.logic, AppLogic):
                    self.master.logic.update_timer_display_name(self.timer_id)
        except Exception as e:
            print(f"[DEBUG][NAME] Could not refresh timer name from dialog: {e}")

        self.destroy()
    
    def _on_reset(self):
        """Handle reset button click."""
        result = messagebox.askyesno(self.translator.translate("keyword_dialog_reset_confirm_title"), 
                                   self.translator.translate("keyword_dialog_reset_confirm_message"))
        if result:
            self.keywords_list = []
            self.case_sensitive_var.set(False)
            self.block_mode_var.set("full_app")
            self.background_detection_var.set(False)
            self.enabled_var.set(False)
            self.reverse_keywords_var.set(False) # Reset the new state
            
            self._update_keyword_display()
            self._update_enabled_state()
            self._update_preview()
    
    def _on_cancel(self):
        """Handle cancel button click."""
        self.result = "cancelled"
        self.destroy()
    
    def get_result(self):
        """Get the dialog result after it's closed."""
        return self.result


def show_keyword_config_dialog(parent, app_name: str, translator=None, timer_id: str = None) -> Optional[str]:
    """
    Show the keyword configuration dialog and return the result.
    
    Args:
        parent: Parent window
        app_name: Name of the application to configure
        translator: Translator instance
        
    Returns:
        str: "saved", "disabled", or "cancelled"
    """
    dialog = KeywordConfigDialog(parent, app_name, translator, timer_id=timer_id)
    parent.wait_window(dialog)  # Wait for dialog to close
    return dialog.get_result()
