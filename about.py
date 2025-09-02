# FILE: about.py
import customtkinter as ctk
from translator import Translator
from version import get_version, get_full_app_name, get_about_text, __app_name__, __description__, __copyright__, __author__

# --- Style Constants (matching UI.py) ---
BG_MAIN = "#0F0F23"          # Deep navy blue
BG_PANEL = "#1A1A2E"         # Slightly lighter navy
BG_CARD = "#16213E"          # Card background
BG_CARD_HOVER = "#1F2951"    # Card hover state

# Primary Colors
PRIMARY_BLUE = "#3B82F6"     # Modern blue
PRIMARY_PURPLE = "#8B5CF6"    # Accent purple

# Status Colors
SUCCESS_GREEN = "#10B981"     # Success/active

# Text Colors
TEXT_PRIMARY = "#F8FAFC"      # Primary text (white)
TEXT_SECONDARY = "#CBD5E1"    # Secondary text (light gray)
TEXT_MUTED = "#64748B"        # Muted text (medium gray)
TEXT_ACCENT = "#A78BFA"       # Accent text (light purple)

# Border Colors
BORDER_LIGHT = "#334155"      # Light border


class AboutUI(ctk.CTkFrame):
    """
    About page for the Activity Blocker application.
    Displays information about the app, version, and developer.
    """
    
    def __init__(self, parent, app_logic=None, **kwargs):
        super().__init__(parent, **kwargs)
        
        self.app_logic = app_logic
        self.translator = app_logic.translator if app_logic else Translator()
        self._visible = False
        
        # --- Typography System ---
        self.font_title = ctk.CTkFont(family="Segoe UI", size=24, weight="bold")
        self.font_heading = ctk.CTkFont(family="Segoe UI", size=18, weight="bold")
        self.font_subheading = ctk.CTkFont(family="Segoe UI", size=16, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=14, weight="normal")
        self.font_body_medium = ctk.CTkFont(family="Segoe UI", size=13, weight="normal")
        self.font_small = ctk.CTkFont(family="Segoe UI", size=12, weight="normal")
        self.font_tiny = ctk.CTkFont(family="Segoe UI", size=11, weight="normal")
        
        self._create_about_content()

    # --- Lifecycle hooks (no-op but available for consistency/optimization) ---
    def on_show(self):
        self._visible = True

    def on_hide(self):
        self._visible = False
    
    def _create_about_content(self):
        """Creates the about page content with modern styling."""
        # Configure grid
        self.grid_columnconfigure(0, weight=1)
        self.grid_rowconfigure(0, weight=1)
        
        # Main scrollable container (build off-screen then grid once)
        main_container = ctk.CTkScrollableFrame(self, fg_color="transparent")
        main_container.grid_columnconfigure(0, weight=1)
        
        # Page Header
        self._create_page_header(main_container)
        
        # App Information Card
        self._create_app_info_card(main_container)
        
        # Features Card
        self._create_features_card(main_container)
        
        # Developer Information Card
        self._create_developer_card(main_container)
        
        # Version Information Card
        self._create_version_card(main_container)

        # Grid at the very end to avoid progressive drawing
        main_container.grid(row=0, column=0, sticky="nsew", padx=32, pady=32)
    
    def _create_page_header(self, parent):
        """Creates the page header with title and description."""
        header_frame = ctk.CTkFrame(parent, fg_color="transparent", height=80)
        header_frame.grid(row=0, column=0, sticky="ew", pady=(0, 24))
        header_frame.grid_columnconfigure(0, weight=1)
        
        title_label = ctk.CTkLabel(header_frame, text=self.translator.translate("about_title"),
                                  font=self.font_title, text_color=TEXT_PRIMARY)
        title_label.grid(row=0, column=0, sticky="w")
        
        desc_label = ctk.CTkLabel(header_frame, text=self.translator.translate("about_subtitle"),
                                 font=self.font_body, text_color=TEXT_MUTED)
        desc_label.grid(row=1, column=0, sticky="w", pady=(4, 0))
    
    def _create_app_info_card(self, parent):
        """Creates the main app information card."""
        card = ctk.CTkFrame(parent, fg_color=BG_CARD, corner_radius=16)
        card.grid(row=1, column=0, sticky="ew", pady=(0, 16))
        card.grid_columnconfigure(0, weight=1)
        
        # Card header
        header = ctk.CTkLabel(card, text=self.translator.translate("about_app_info_header"),
                             font=self.font_heading, text_color=TEXT_PRIMARY)
        header.grid(row=0, column=0, sticky="w", padx=24, pady=(24, 16))
        
        # App description
        description = self.translator.translate("about_app_description")
        
        desc_label = ctk.CTkLabel(card, text=description, font=self.font_body,
                                 text_color=TEXT_SECONDARY, wraplength=600, justify="left", anchor="w")
        desc_label.grid(row=1, column=0, sticky="ew", padx=24, pady=(0, 24))
    
    def _create_features_card(self, parent):
        """Creates the features overview card."""
        card = ctk.CTkFrame(parent, fg_color=BG_CARD, corner_radius=16)
        card.grid(row=2, column=0, sticky="ew", pady=(0, 16))
        card.grid_columnconfigure(0, weight=1)
        
        # Card header
        header = ctk.CTkLabel(card, text=self.translator.translate("about_features_header"),
                             font=self.font_heading, text_color=TEXT_PRIMARY)
        header.grid(row=0, column=0, sticky="w", padx=24, pady=(24, 16))
        
        # Features list
        features = [
            self.translator.translate("about_feature_1"),
            self.translator.translate("about_feature_2"),
            self.translator.translate("about_feature_3"),
            self.translator.translate("about_feature_4"),
            self.translator.translate("about_feature_5"),
            self.translator.translate("about_feature_6"),
            self.translator.translate("about_feature_7")
        ]
        
        for i, feature in enumerate(features):
            feature_label = ctk.CTkLabel(card, text=feature, font=self.font_body_medium,
                                        text_color=TEXT_SECONDARY, anchor="w")
            feature_label.grid(row=i+1, column=0, sticky="ew", padx=24, pady=2)
        
        # Add bottom padding
        ctk.CTkLabel(card, text="", height=16).grid(row=len(features)+1, column=0)
    
    def _create_developer_card(self, parent):
        """Creates the developer information card."""
        card = ctk.CTkFrame(parent, fg_color=BG_CARD, corner_radius=16)
        card.grid(row=3, column=0, sticky="ew", pady=(0, 16))
        card.grid_columnconfigure(0, weight=1)
        
        # Card header
        header = ctk.CTkLabel(card, text=self.translator.translate("about_developer_header"),
                             font=self.font_heading, text_color=TEXT_PRIMARY)
        header.grid(row=0, column=0, sticky="w", padx=24, pady=(24, 16))
        
        # Developer info
        dev_info = self.translator.translate("about_developer_description")
        
        dev_label = ctk.CTkLabel(card, text=dev_info, font=self.font_body,
                                text_color=TEXT_SECONDARY, wraplength=600, justify="left", anchor="w")
        dev_label.grid(row=1, column=0, sticky="ew", padx=24, pady=(0, 16))
        
        # Contact info
        contact_label = ctk.CTkLabel(card, text=self.translator.translate("about_contact_info"),
                                    font=self.font_small, text_color=TEXT_MUTED)
        contact_label.grid(row=2, column=0, sticky="ew", padx=24, pady=(0, 24))
    
    def _create_version_card(self, parent):
        """Creates the version and technical information card."""
        card = ctk.CTkFrame(parent, fg_color=BG_CARD, corner_radius=16)
        card.grid(row=4, column=0, sticky="ew", pady=(0, 16))
        card.grid_columnconfigure((0, 1), weight=1)
        
        # Card header
        header = ctk.CTkLabel(card, text=self.translator.translate("about_technical_header"),
                             font=self.font_heading, text_color=TEXT_PRIMARY)
        header.grid(row=0, column=0, columnspan=2, sticky="w", padx=24, pady=(24, 16))
        
        # Version info (left column)
        version_frame = ctk.CTkFrame(card, fg_color=BG_PANEL, corner_radius=12)
        version_frame.grid(row=1, column=0, sticky="ew", padx=(24, 12), pady=(0, 24))
        version_frame.grid_columnconfigure(0, weight=1)
        
        ctk.CTkLabel(version_frame, text=self.translator.translate("about_version_label"), font=self.font_subheading,
                    text_color=TEXT_ACCENT).grid(row=0, column=0, padx=16, pady=(16, 4))
        ctk.CTkLabel(version_frame, text=f"v{get_version()}", font=self.font_body,
                    text_color=TEXT_PRIMARY).grid(row=1, column=0, padx=16, pady=(0, 16))
        
        # Framework info (right column)
        framework_frame = ctk.CTkFrame(card, fg_color=BG_PANEL, corner_radius=12)
        framework_frame.grid(row=1, column=1, sticky="ew", padx=(12, 24), pady=(0, 24))
        framework_frame.grid_columnconfigure(0, weight=1)
        
        ctk.CTkLabel(framework_frame, text=self.translator.translate("about_framework_label"), font=self.font_subheading,
                    text_color=TEXT_ACCENT).grid(row=0, column=0, padx=16, pady=(16, 4))
        ctk.CTkLabel(framework_frame, text=self.translator.translate("about_framework_value"), font=self.font_body,
                    text_color=TEXT_PRIMARY).grid(row=1, column=0, padx=16, pady=(0, 16))
