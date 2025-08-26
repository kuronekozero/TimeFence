import os
import sys
import winreg
import logging

class AutostartManager:
    """
    Manages Windows autostart functionality for the application.
    Uses Windows Registry to add/remove the application from startup.
    """
    
    def __init__(self, app_name="Activity Blocker"):
        self.app_name = app_name
        self.registry_key = winreg.HKEY_CURRENT_USER
        self.registry_path = r"Software\Microsoft\Windows\CurrentVersion\Run"
        
    def get_executable_path(self):
        """
        Get the full path to the current executable.
        Handles both .py scripts and .exe files.
        """
        if getattr(sys, 'frozen', False):
            # Running as compiled executable
            return sys.executable
        else:
            # Running as Python script
            script_path = os.path.abspath(sys.argv[0])
            python_exe = sys.executable
            return f'"{python_exe}" "{script_path}"'
    
    def is_autostart_enabled(self):
        """
        Check if the application is currently set to start with Windows.
        
        Returns:
            bool: True if autostart is enabled, False otherwise
        """
        try:
            with winreg.OpenKey(self.registry_key, self.registry_path) as key:
                try:
                    winreg.QueryValueEx(key, self.app_name)
                    return True
                except FileNotFoundError:
                    return False
        except Exception as e:
            logging.error(f"Error checking autostart status: {e}")
            return False
    
    def enable_autostart(self):
        """
        Enable autostart by adding the application to Windows startup registry.
        
        Returns:
            bool: True if successful, False otherwise
        """
        try:
            executable_path = self.get_executable_path()
            
            # Open/create the registry key
            with winreg.OpenKey(self.registry_key, self.registry_path, 0, winreg.KEY_SET_VALUE) as key:
                winreg.SetValueEx(key, self.app_name, 0, winreg.REG_SZ, executable_path)
            
            logging.info(f"Autostart enabled for {self.app_name}")
            return True
            
        except Exception as e:
            logging.error(f"Error enabling autostart: {e}")
            return False
    
    def disable_autostart(self):
        """
        Disable autostart by removing the application from Windows startup registry.
        
        Returns:
            bool: True if successful, False otherwise
        """
        try:
            with winreg.OpenKey(self.registry_key, self.registry_path, 0, winreg.KEY_SET_VALUE) as key:
                try:
                    winreg.DeleteValue(key, self.app_name)
                    logging.info(f"Autostart disabled for {self.app_name}")
                    return True
                except FileNotFoundError:
                    # Key doesn't exist, already disabled
                    logging.info(f"Autostart was already disabled for {self.app_name}")
                    return True
                    
        except Exception as e:
            logging.error(f"Error disabling autostart: {e}")
            return False
    
    def toggle_autostart(self, enable):
        """
        Enable or disable autostart based on the provided boolean.
        
        Args:
            enable (bool): True to enable autostart, False to disable
            
        Returns:
            bool: True if successful, False otherwise
        """
        if enable:
            return self.enable_autostart()
        else:
            return self.disable_autostart()


# Create a global instance for easy access
autostart_manager = AutostartManager()


def is_autostart_enabled():
    """
    Convenience function to check if autostart is enabled.
    
    Returns:
        bool: True if autostart is enabled, False otherwise
    """
    return autostart_manager.is_autostart_enabled()


def enable_autostart():
    """
    Convenience function to enable autostart.
    
    Returns:
        bool: True if successful, False otherwise
    """
    return autostart_manager.enable_autostart()


def disable_autostart():
    """
    Convenience function to disable autostart.
    
    Returns:
        bool: True if successful, False otherwise
    """
    return autostart_manager.disable_autostart()


def toggle_autostart(enable):
    """
    Convenience function to toggle autostart.
    
    Args:
        enable (bool): True to enable autostart, False to disable
        
    Returns:
        bool: True if successful, False otherwise
    """
    return autostart_manager.toggle_autostart(enable)
