# FILE: background_watcher.py
"""
Background Detection Module for Activity Blocker

This module provides functionality to track application usage when applications
are running in the background, separate from keyword filtering.
"""

import json
import os
import sys
from typing import Dict, Any, Set
import psutil


class BackgroundWatcher:
    """
    Handles background detection for application time tracking.
    
    This class determines whether applications should be tracked when running
    in the background, independently of keyword filtering.
    """
    
    def __init__(self):
        """Initialize the background watcher with default settings."""
        # Per-app background configs (legacy/compat)
        self.app_background_configs = {}
        # Per-timer background configs: timer_id -> { app, enabled }
        self.timer_background_configs = {}
        self.load_configurations()
    
    def load_configurations(self):
        """Load background detection configurations from file (supports app and timer scopes)."""
        try:
            # Get the correct file path relative to the application directory
            if getattr(sys, 'frozen', False):
                app_dir = os.path.dirname(sys.executable)
            else:
                app_dir = os.path.dirname(os.path.abspath(sys.argv[0]))
            config_file = os.path.join(app_dir, "background_configs.json")

            with open(config_file, "r", encoding="utf-8") as f:
                data = json.load(f)
                if isinstance(data, dict) and ("apps" in data or "timers" in data):
                    self.app_background_configs = data.get("apps", {}) or {}
                    self.timer_background_configs = data.get("timers", {}) or {}
                else:
                    self.app_background_configs = data or {}
                    self.timer_background_configs = {}
        except (FileNotFoundError, json.JSONDecodeError):
            # If file doesn't exist or is corrupted, start with empty configurations
            self.app_background_configs = {}
            self.timer_background_configs = {}
    
    def save_configurations(self):
        """Save background detection configurations to file (both app and timer scopes)."""
        try:
            # Get the correct file path relative to the application directory
            if getattr(sys, 'frozen', False):
                app_dir = os.path.dirname(sys.executable)
            else:
                app_dir = os.path.dirname(os.path.abspath(sys.argv[0]))
            config_file = os.path.join(app_dir, "background_configs.json")

            with open(config_file, "w", encoding="utf-8") as f:
                json.dump({
                    "apps": self.app_background_configs,
                    "timers": self.timer_background_configs
                }, f, indent=4, ensure_ascii=False)
        except Exception as e:
            print(f"[DEBUG][BG] Error saving background detection configurations: {e}")
    
    def set_app_background_detection(self, app_name: str, enabled: bool) -> bool:
        """
        Set background detection configuration for a specific application.
        
        Args:
            app_name: Name of the application (e.g., "chrome.exe")
            enabled: Whether background detection should be enabled
        
        Returns:
            bool: True if configuration was saved successfully
        """
        if not app_name:
            return False
        
        if enabled:
            self.app_background_configs[app_name] = {
                "enabled": True
            }
        else:
            # Remove the configuration if disabled
            if app_name in self.app_background_configs:
                del self.app_background_configs[app_name]
        
        print(f"[DEBUG][BG] set_app_background_detection app={app_name} enabled={enabled}")
        self.save_configurations()
        return True

    def set_timer_background_detection(self, timer_id: str, app_name: str, enabled: bool) -> bool:
        """Set background detection for a specific timer (independent of app-level)."""
        if not timer_id or not app_name:
            return False
        if enabled:
            self.timer_background_configs[timer_id] = {"app": app_name, "enabled": True}
        else:
            if timer_id in self.timer_background_configs:
                del self.timer_background_configs[timer_id]
        print(f"[DEBUG][BG] set_timer_background_detection timer_id={timer_id} app={app_name} enabled={enabled}")
        self.save_configurations()
        return True
    
    def get_app_background_detection(self, app_name: str) -> Dict[str, Any]:
        """
        Get background detection configuration for a specific application.
        
        Args:
            app_name: Name of the application
            
        Returns:
            dict: Configuration dictionary with enabled status
        """
        return self.app_background_configs.get(app_name, {
            "enabled": False
        })

    def get_timer_background_detection(self, timer_id: str) -> Dict[str, Any]:
        """Get background detection config for a specific timer."""
        return self.timer_background_configs.get(timer_id, {"enabled": False, "app": None})
    
    def remove_app_background_detection(self, app_name: str) -> bool:
        """
        Remove background detection configuration for a specific application.
        
        Args:
            app_name: Name of the application
            
        Returns:
            bool: True if configuration was removed successfully
        """
        if app_name in self.app_background_configs:
            del self.app_background_configs[app_name]
            self.save_configurations()
            return True
        return False

    def remove_timer_background_detection(self, timer_id: str) -> bool:
        """Remove background detection config for a specific timer."""
        if timer_id in self.timer_background_configs:
            del self.timer_background_configs[timer_id]
            self.save_configurations()
            print(f"[DEBUG][BG] remove_timer_background_detection timer_id={timer_id}")
            return True
        return False
    
    def should_track_background(self, app_name: str) -> bool:
        """
        Determine if an application should be tracked when running in background.
        
        Args:
            app_name: Name of the application
            
        Returns:
            bool: True if background tracking is enabled for this app
        """
        if app_name not in self.app_background_configs:
            return False  # Default behavior: no background tracking
        
        config = self.app_background_configs[app_name]
        return config.get("enabled", False)

    def should_track_timer_background(self, timer_id: str) -> bool:
        """Check background tracking for a specific timer."""
        cfg = self.timer_background_configs.get(timer_id)
        if not cfg:
            return False
        return cfg.get("enabled", False)
    
    def get_running_processes(self) -> Set[str]:
        """
        Get all currently running processes.
        
        Returns:
            set: Set of process names
        """
        try:
            return {p.name() for p in psutil.process_iter(['name'])}
        except Exception as e:
            print(f"Warning: Error getting running processes: {e}")
            return set()
    
    def get_background_trackable_apps(self) -> Set[str]:
        """
        Get all applications that are currently running and have background tracking enabled.
        
        Returns:
            set: Set of application names that should be tracked in background
        """
        running_processes = self.get_running_processes()
        trackable_apps = set()
        
        for app_name in running_processes:
            if self.should_track_background(app_name):
                trackable_apps.add(app_name)
        
        return trackable_apps
    
    def get_all_configured_apps(self) -> list:
        """
        Get list of all applications that have background detection configurations.
        
        Returns:
            list: List of application names
        """
        return list(self.app_background_configs.keys())
    
    def is_app_configured(self, app_name: str) -> bool:
        """
        Check if an application has background detection configuration.
        
        Args:
            app_name: Name of the application
            
        Returns:
            bool: True if app has background detection enabled
        """
        return app_name in self.app_background_configs and self.app_background_configs[app_name].get("enabled", False)
    
    def get_app_summary(self, app_name: str) -> str:
        """
        Get a human-readable summary of the app's background detection configuration.
        
        Args:
            app_name: Name of the application
            
        Returns:
            str: Summary text describing the configuration
        """
        if not self.is_app_configured(app_name):
            return "Background tracking disabled"
        
        return "Background tracking enabled"


# Global instance for easy access
background_watcher = BackgroundWatcher()


def get_background_watcher() -> BackgroundWatcher:
    """Get the global background watcher instance."""
    return background_watcher

