"""
Delay Management Module for Activity Blocker

This module handles the delay functionality when reopening blocked applications.
It prevents blocking loops by providing a grace period after reopening.
"""

import time
import threading
from typing import Dict, Optional, Set


class BlockDelayManager:
    """
    Manages delay periods for blocked applications to prevent reopening loops.

    When a blocked application is reopened, this manager tracks the delay period
    during which the application should not be blocked again, even if it matches
    the blocking criteria.
    """

    def __init__(self, delay_duration_seconds: int = 30):
        """
        Initialize the delay manager.

        Args:
            delay_duration_seconds: Default delay duration in seconds
        """
        self.delay_duration = delay_duration_seconds
        self.delayed_apps: Dict[str, float] = {}  # app_name -> delay_end_timestamp
        self.enabled = False
        self._lock = threading.RLock()

    def set_enabled(self, enabled: bool):
        """Enable or disable the delay functionality."""
        with self._lock:
            self.enabled = enabled

    def set_delay_duration(self, duration_seconds: int):
        """Set the delay duration in seconds."""
        with self._lock:
            self.delay_duration = max(1, duration_seconds)  # Minimum 1 second

    def get_delay_duration(self) -> int:
        """Get the current delay duration in seconds."""
        with self._lock:
            return self.delay_duration

    def is_enabled(self) -> bool:
        """Check if delay functionality is enabled."""
        with self._lock:
            return self.enabled

    def start_delay_for_app(self, app_name: str):
        """
        Start a delay period for the specified application.

        Args:
            app_name: Name of the application to delay blocking for
        """
        if not self.enabled:
            return

        with self._lock:
            delay_end_time = time.time() + self.delay_duration
            self.delayed_apps[app_name] = delay_end_time
            print(f"[DelayManager] Started {self.delay_duration}s delay for {app_name} (ends at {delay_end_time})")

    def is_app_in_delay(self, app_name: str) -> bool:
        """
        Check if an application is currently in a delay period.

        Args:
            app_name: Name of the application to check

        Returns:
            True if the application is in delay period, False otherwise
        """
        if not self.enabled:
            return False

        with self._lock:
            if app_name not in self.delayed_apps:
                return False

            current_time = time.time()
            delay_end_time = self.delayed_apps[app_name]

            if current_time >= delay_end_time:
                # Delay period has expired, remove it
                del self.delayed_apps[app_name]
                print(f"[DelayManager] Delay expired for {app_name}")
                return False
            else:
                # Still in delay period
                remaining = delay_end_time - current_time
                print(f"[DelayManager] {app_name} still in delay ({remaining:.1f}s remaining)")
                return True

    def remove_delay_for_app(self, app_name: str):
        """
        Manually remove the delay for an application.

        Args:
            app_name: Name of the application to remove delay for
        """
        with self._lock:
            if app_name in self.delayed_apps:
                del self.delayed_apps[app_name]
                print(f"[DelayManager] Manually removed delay for {app_name}")

    def get_delayed_apps(self) -> Set[str]:
        """
        Get the set of applications currently in delay period.

        Returns:
            Set of application names that are in delay
        """
        with self._lock:
            # Clean up expired delays
            current_time = time.time()
            expired_apps = [app for app, end_time in self.delayed_apps.items() if current_time >= end_time]

            for app in expired_apps:
                del self.delayed_apps[app]
                print(f"[DelayManager] Cleaned up expired delay for {app}")

            return set(self.delayed_apps.keys())

    def get_remaining_delay_time(self, app_name: str) -> Optional[float]:
        """
        Get the remaining delay time for an application in seconds.

        Args:
            app_name: Name of the application

        Returns:
            Remaining delay time in seconds, or None if not in delay
        """
        if not self.enabled:
            return None

        with self._lock:
            if app_name not in self.delayed_apps:
                return None

            current_time = time.time()
            delay_end_time = self.delayed_apps[app_name]

            if current_time >= delay_end_time:
                # Delay expired
                del self.delayed_apps[app_name]
                return None
            else:
                return delay_end_time - current_time

    def clear_all_delays(self):
        """Clear all active delay periods."""
        with self._lock:
            count = len(self.delayed_apps)
            self.delayed_apps.clear()
            print(f"[DelayManager] Cleared all {count} active delays")

    def get_status_info(self) -> Dict:
        """
        Get status information about the delay manager.

        Returns:
            Dictionary with status information
        """
        with self._lock:
            return {
                "enabled": self.enabled,
                "delay_duration": self.delay_duration,
                "delayed_apps_count": len(self.delayed_apps),
                "delayed_apps": list(self.delayed_apps.keys())
            }


# Global instance for easy access
delay_manager = BlockDelayManager()
