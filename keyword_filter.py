# FILE: keyword_filter.py
"""
Keyword Filter Module for Activity Blocker

This module provides functionality to filter application usage based on window title keywords.
It supports case-sensitive/insensitive matching and partial blocking modes.
"""

import re
import json
import os
import sys
from typing import List, Dict, Any, Tuple


class KeywordFilter:
    """
    Handles keyword-based filtering for application time tracking.
    
    This class determines whether an application should be tracked based on
    keywords found in the window title, with support for various matching modes.
    """
    
    def __init__(self):
        """Initialize the keyword filter with default settings."""
        # Per-app configurations (legacy/compat)
        self.app_keyword_configs = {}
        # Per-timer configurations: timer_id -> { app, keywords, case_sensitive, block_mode, enabled }
        self.timer_keyword_configs = {}
        self.load_configurations()
    
    def load_configurations(self):
        """Load keyword configurations from file (supports app and timer scopes)."""
        try:
            # Get the correct file path relative to the application directory
            if getattr(sys, 'frozen', False):
                app_dir = os.path.dirname(sys.executable)
            else:
                app_dir = os.path.dirname(os.path.abspath(sys.argv[0]))
            config_file = os.path.join(app_dir, "keyword_configs.json")

            with open(config_file, "r", encoding="utf-8") as f:
                data = json.load(f)
                # Support legacy format (app dict directly)
                if isinstance(data, dict) and ("apps" in data or "timers" in data):
                    self.app_keyword_configs = data.get("apps", {}) or {}
                    self.timer_keyword_configs = data.get("timers", {}) or {}
                else:
                    self.app_keyword_configs = data or {}
                    self.timer_keyword_configs = {}
        except (FileNotFoundError, json.JSONDecodeError):
            # If file doesn't exist or is corrupted, start with empty configurations
            self.app_keyword_configs = {}
            self.timer_keyword_configs = {}
    
    def save_configurations(self):
        """Save keyword configurations to file (both app and timer scopes)."""
        try:
            # Get the correct file path relative to the application directory
            if getattr(sys, 'frozen', False):
                app_dir = os.path.dirname(sys.executable)
            else:
                app_dir = os.path.dirname(os.path.abspath(sys.argv[0]))
            config_file = os.path.join(app_dir, "keyword_configs.json")

            with open(config_file, "w", encoding="utf-8") as f:
                json.dump({
                    "apps": self.app_keyword_configs,
                    "timers": self.timer_keyword_configs
                }, f, indent=4, ensure_ascii=False)
        except Exception as e:
            print(f"[DEBUG][KEYWORDS] Error saving keyword configurations: {e}")
    
    def set_app_keywords(self, app_name: str, keywords: List[str], case_sensitive: bool = False, 
                        block_mode: str = "full_app", reverse_keywords: bool = False) -> bool:
        """
        Set keyword configuration for a specific application.
        
        Args:
            app_name: Name of the application (e.g., "Telegram.exe")
            keywords: List of keywords/phrases to match in window titles
            case_sensitive: Whether matching should be case-sensitive
            block_mode: "full_app" blocks entire app when timer expires, 
                       "keyword_only" blocks only when keywords are matched
        
        Returns:
            bool: True if configuration was saved successfully
        """
        if not app_name or not isinstance(keywords, list):
            return False
        
        # Clean up keywords - remove empty strings and duplicates
        cleaned_keywords = list(set(keyword.strip() for keyword in keywords if keyword.strip()))
        
        if not cleaned_keywords:
            # If no valid keywords, remove the configuration
            if app_name in self.app_keyword_configs:
                del self.app_keyword_configs[app_name]
        else:
            self.app_keyword_configs[app_name] = {
                "keywords": cleaned_keywords,
                "case_sensitive": case_sensitive,
                "block_mode": block_mode,
                "enabled": True,
                "reverse_keywords": reverse_keywords # Add new setting
            }
        
        print(f"[DEBUG][KEYWORDS] set_app_keywords app={app_name} keywords={cleaned_keywords} case_sensitive={case_sensitive} block_mode={block_mode}")
        self.save_configurations()
        return True

    def set_timer_keywords(self, timer_id: str, app_name: str, keywords: List[str], case_sensitive: bool = False,
                           block_mode: str = "full_app", reverse_keywords: bool = False) -> bool:
        """Set keyword configuration for a specific timer (independent of app-level)."""
        if not timer_id or not app_name or not isinstance(keywords, list):
            return False
        cleaned_keywords = list(set(keyword.strip() for keyword in keywords if keyword.strip()))
        if not cleaned_keywords:
            if timer_id in self.timer_keyword_configs:
                del self.timer_keyword_configs[timer_id]
        else:
            self.timer_keyword_configs[timer_id] = {
                "app": app_name,
                "keywords": cleaned_keywords,
                "case_sensitive": case_sensitive,
                "block_mode": block_mode,
                "enabled": True,
                "reverse_keywords": reverse_keywords # Add new setting
            }
        print(f"[DEBUG][KEYWORDS] set_timer_keywords timer_id={timer_id} app={app_name} keywords={cleaned_keywords} case_sensitive={case_sensitive} block_mode={block_mode}")
        self.save_configurations()
        return True
    
    def get_app_keywords(self, app_name: str) -> Dict[str, Any]:
        """
        Get keyword configuration for a specific application.
        
        Args:
            app_name: Name of the application
            
        Returns:
            dict: Configuration dictionary with keywords, case_sensitive, block_mode, enabled
        """
        return self.app_keyword_configs.get(app_name, {
            "keywords": [],
            "case_sensitive": False,
            "block_mode": "full_app",
            "enabled": False,
            "reverse_keywords": False # Add default for new setting
        })

    def get_timer_keywords(self, timer_id: str) -> Dict[str, Any]:
        """Get keyword configuration for a specific timer."""
        cfg = self.timer_keyword_configs.get(timer_id)
        if cfg:
            return cfg
        return {
            "app": None,
            "keywords": [],
            "case_sensitive": False,
            "block_mode": "full_app",
            "enabled": False,
            "reverse_keywords": False # Add default for new setting
        }
    
    def remove_app_keywords(self, app_name: str) -> bool:
        """
        Remove keyword configuration for a specific application.
        
        Args:
            app_name: Name of the application
            
        Returns:
            bool: True if configuration was removed successfully
        """
        if app_name in self.app_keyword_configs:
            del self.app_keyword_configs[app_name]
            self.save_configurations()
            return True
        return False

    def remove_timer_keywords(self, timer_id: str) -> bool:
        """Remove keyword configuration for a specific timer."""
        if timer_id in self.timer_keyword_configs:
            del self.timer_keyword_configs[timer_id]
            self.save_configurations()
            print(f"[DEBUG][KEYWORDS] remove_timer_keywords timer_id={timer_id}")
            return True
        return False
    
    def should_track_app(self, app_name: str, window_title: str) -> bool:
        """
        Determine if an application should be tracked based on its window title.
        
        Args:
            app_name: Name of the application (e.g., "Telegram.exe")
            window_title: Current window title
            
        Returns:
            bool: True if the app should be tracked (timer should run)
        """
        # If no keyword configuration exists for this app, always track
        if app_name not in self.app_keyword_configs:
            return True
        
        config = self.app_keyword_configs[app_name]
        
        # If keyword filtering is disabled for this app, always track
        if not config.get("enabled", False):
            return True
        
        # If no keywords are configured, always track
        keywords = config.get("keywords", [])
        if not keywords:
            return True
        
        # If no window title provided, don't track (can't match keywords)
        if not window_title:
            return False
        
        # Check if any keyword matches the window title
        case_sensitive = config.get("case_sensitive", False)
        reverse_keywords = config.get("reverse_keywords", False) # Get new setting
        
        keyword_match_found = False
        for keyword in keywords:
            if self._keyword_matches_title(keyword, window_title, case_sensitive):
                keyword_match_found = True
                break
        
        if reverse_keywords:
            return not keyword_match_found # In reversed mode, track if no keyword matches
        else:
            return keyword_match_found # In normal mode, track if a keyword matches

    def should_track_timer(self, timer_id: str, window_title: str) -> bool:
        """Determine if a specific timer should track based on its keyword config."""
        print(f"[DEBUG][SHOULD_TRACK] ========== should_track_timer called ==========")
        print(f"[DEBUG][SHOULD_TRACK] Timer ID: {timer_id}")
        print(f"[DEBUG][SHOULD_TRACK] Window title: '{window_title}'")

        cfg = self.timer_keyword_configs.get(timer_id)
        if not cfg:
            print(f"[DEBUG][SHOULD_TRACK] No timer config found, returning True")
            return True
        if not cfg.get("enabled", False):
            print(f"[DEBUG][SHOULD_TRACK] Timer disabled, returning True")
            return True
        keywords = cfg.get("keywords", [])
        if not keywords:
            print(f"[DEBUG][SHOULD_TRACK] No keywords configured, returning True")
            return True
        if not window_title:
            print(f"[DEBUG][SHOULD_TRACK] No window title, returning False")
            return False

        case_sensitive = cfg.get("case_sensitive", False)
        reverse_keywords = cfg.get("reverse_keywords", False)

        print(f"[DEBUG][SHOULD_TRACK] Keywords: {keywords}")
        print(f"[DEBUG][SHOULD_TRACK] Case sensitive: {case_sensitive}")
        print(f"[DEBUG][SHOULD_TRACK] Reverse keywords: {reverse_keywords}")

        keyword_match_found = False
        for keyword in keywords:
            if self._keyword_matches_title(keyword, window_title, case_sensitive):
                keyword_match_found = True
                print(f"[DEBUG][SHOULD_TRACK] Keyword '{keyword}' MATCHES window title")
                break
            else:
                print(f"[DEBUG][SHOULD_TRACK] Keyword '{keyword}' does NOT match window title")

        print(f"[DEBUG][SHOULD_TRACK] Keyword match found: {keyword_match_found}")

        if reverse_keywords:
            result = not keyword_match_found
            print(f"[DEBUG][SHOULD_TRACK] REVERSE MODE: returning {result} (not {keyword_match_found})")
            return result
        else:
            result = keyword_match_found
            print(f"[DEBUG][SHOULD_TRACK] NORMAL MODE: returning {result}")
            return result
    
    def _keyword_matches_title(self, keyword: str, title: str, case_sensitive: bool) -> bool:
        """
        Check if a keyword matches a window title.

        Args:
            keyword: Keyword to search for
            title: Window title to search in
            case_sensitive: Whether to perform case-sensitive matching

        Returns:
            bool: True if keyword is found in title
        """
        print(f"[DEBUG][KEYWORD_MATCH] ========== Checking keyword match ==========")
        print(f"[DEBUG][KEYWORD_MATCH] Keyword: '{keyword}'")
        print(f"[DEBUG][KEYWORD_MATCH] Title: '{title}'")
        print(f"[DEBUG][KEYWORD_MATCH] Case sensitive: {case_sensitive}")

        if not keyword or not title:
            print(f"[DEBUG][KEYWORD_MATCH] Empty keyword or title, returning False")
            return False

        # Clean up strings by removing invisible Unicode characters and extra whitespace
        import unicodedata

        def clean_string(s):
            # Remove Unicode control characters and direction marks
            cleaned = ''.join(char for char in s if unicodedata.category(char) != 'Cf')
            # Normalize whitespace
            return ' '.join(cleaned.split())

        # Clean and prepare strings for comparison
        clean_keyword = clean_string(keyword)
        clean_title = clean_string(title)

        print(f"[DEBUG][KEYWORD_MATCH] Clean keyword: '{clean_keyword}'")
        print(f"[DEBUG][KEYWORD_MATCH] Clean title: '{clean_title}'")

        search_keyword = clean_keyword if case_sensitive else clean_keyword.lower()
        search_title = clean_title if case_sensitive else clean_title.lower()

        print(f"[DEBUG][KEYWORD_MATCH] Search keyword: '{search_keyword}'")
        print(f"[DEBUG][KEYWORD_MATCH] Search title: '{search_title}'")

        # Simple substring search
        result = search_keyword in search_title
        print(f"[DEBUG][KEYWORD_MATCH] Match result: {result}")

        return result
    
    def should_block_app_completely(self, app_name: str) -> bool:
        """
        Determine if an app should be blocked completely when timer expires,
        or only when specific keywords are matched.
        
        Args:
            app_name: Name of the application
            
        Returns:
            bool: True if entire app should be blocked, False if only keyword-specific blocking
        """
        if app_name not in self.app_keyword_configs:
            return True  # Default behavior: block entire app
        
        config = self.app_keyword_configs[app_name]
        return config.get("block_mode", "full_app") == "full_app"

    def should_block_timer_completely(self, timer_id: str) -> bool:
        """Determine block mode for a specific timer."""
        cfg = self.timer_keyword_configs.get(timer_id)
        if not cfg:
            return True
        return cfg.get("block_mode", "full_app") == "full_app"
    
    def get_all_configured_apps(self) -> List[str]:
        """
        Get list of all applications that have keyword configurations.
        
        Returns:
            list: List of application names
        """
        return list(self.app_keyword_configs.keys())
    
    def is_app_configured(self, app_name: str) -> bool:
        """
        Check if an application has keyword configuration.
        
        Args:
            app_name: Name of the application
            
        Returns:
            bool: True if app has keyword configuration
        """
        return app_name in self.app_keyword_configs and self.app_keyword_configs[app_name].get("enabled", False)

    def is_timer_configured(self, timer_id: str) -> bool:
        """Check if a specific timer has keyword configuration enabled."""
        return timer_id in self.timer_keyword_configs and self.timer_keyword_configs[timer_id].get("enabled", False)
    
    def get_app_summary(self, app_name: str) -> str:
        """
        Get a human-readable summary of the app's keyword configuration.
        
        Args:
            app_name: Name of the application
            
        Returns:
            str: Summary text describing the configuration
        """
        if not self.is_app_configured(app_name):
            return "No keyword filtering"
        
        config = self.app_keyword_configs[app_name]
        keywords = config.get("keywords", [])
        case_sensitive = config.get("case_sensitive", False)
        block_mode = config.get("block_mode", "full_app")
        reverse_keywords = config.get("reverse_keywords", False) # Get new setting
        
        if not keywords:
            return "No keywords configured"
        
        keyword_text = f"{len(keywords)} keyword(s)"
        case_text = "case-sensitive" if case_sensitive else "case-insensitive"
        block_text = "blocks entire app" if block_mode == "full_app" else "blocks keywords only"
        reverse_text = ", reversed" if reverse_keywords else ""
        
        return f"{keyword_text}, {case_text}{reverse_text}, {block_text}"


# Global instance for easy access
keyword_filter = KeywordFilter()


def get_keyword_filter() -> KeywordFilter:
    """Get the global keyword filter instance."""
    return keyword_filter
