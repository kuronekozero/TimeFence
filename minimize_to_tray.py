# FILE: minimize_to_tray.py
"""
System Tray Manager for Activity Blocker
Handles minimize to system tray functionality when the user closes the application.
"""

import os
import sys
import threading
from tkinter import messagebox
try:
    import pystray
    from PIL import Image
except ImportError:
    print("Error: pystray and Pillow libraries are required for system tray functionality.")
    print("Please run: pip install pystray Pillow")
    sys.exit(1)


class MinimizeToTrayManager:
    """
    Manages the system tray functionality for the Activity Blocker application.
    Handles minimize to tray, system tray icon, menu, and restoration.
    """

    def __init__(self, main_app, translator=None):
        """
        Initialize the tray manager.
        
        Args:
            main_app: The main application window (CTk instance)
            translator: Translation function for internationalization
        """
        self.main_app = main_app
        self.translator = translator if translator else lambda x: x
        self.tray_icon = None
        self.is_in_tray = False
        self.tray_thread = None
        
        # Load the tray icon
        self._load_tray_icon()

    def _load_tray_icon(self):
        """Load the application icon for the system tray."""
        try:
            # Try to load the application icon
            icon_path = os.path.join(os.path.dirname(__file__), "logo", "logo_icon.ico")
            if os.path.exists(icon_path):
                # Load the icon using PIL
                self.icon_image = Image.open(icon_path)
            else:
                # Fallback: create a simple colored icon if logo not found
                self.icon_image = self._create_fallback_icon()
        except Exception as e:
            print(f"Error loading tray icon: {e}")
            self.icon_image = self._create_fallback_icon()

    def _create_fallback_icon(self):
        """Create a simple fallback icon if the main icon can't be loaded."""
        try:
            # Create a simple 32x32 blue square as fallback
            from PIL import Image, ImageDraw
            icon = Image.new('RGBA', (32, 32), (59, 130, 246, 255))  # Primary blue color
            draw = ImageDraw.Draw(icon)
            # Draw a simple clock-like symbol
            draw.ellipse([8, 8, 24, 24], outline=(255, 255, 255, 255), width=2)
            draw.line([16, 16, 16, 10], fill=(255, 255, 255, 255), width=2)  # Hour hand
            draw.line([16, 16, 20, 16], fill=(255, 255, 255, 255), width=1)  # Minute hand
            return icon
        except Exception:
            # Ultimate fallback: create minimal image
            return Image.new('RGBA', (16, 16), (59, 130, 246, 255))

    def _create_tray_menu(self):
        """Create the context menu for the system tray icon."""
        menu_items = [
            pystray.MenuItem(
                self.translator("tray_menu_show"),
                self._restore_window,
                default=True  # Default action when double-clicking
            ),
            pystray.MenuItem(
                self.translator("tray_menu_settings"),
                self._open_settings
            ),
            pystray.Menu.SEPARATOR,
            pystray.MenuItem(
                self.translator("tray_menu_exit"),
                self._quit_application
            )
        ]
        return pystray.Menu(*menu_items)

    def minimize_to_tray(self):
        """
        Minimize the application to system tray.
        Called when the user closes the window and the minimize to tray setting is enabled.
        """
        if self.is_in_tray:
            return  # Already in tray
        
        try:
            # Hide the main window
            self.main_app.withdraw()
            self.is_in_tray = True
            
            # Create and start the system tray icon
            self.tray_icon = pystray.Icon(
                "ActivityBlocker",
                self.icon_image,
                self.translator("tray_tooltip"),
                self._create_tray_menu()
            )
            
            # Start the tray icon in a separate thread
            self.tray_thread = threading.Thread(target=self._run_tray, daemon=True)
            self.tray_thread.start()
            
            # Show notification about minimizing to tray
            self._show_tray_notification()
            
        except Exception as e:
            print(f"Error minimizing to tray: {e}")
            # Fallback: show the window again if tray fails
            self.main_app.deiconify()
            self.is_in_tray = False

    def _run_tray(self):
        """Run the system tray icon (should be called in a separate thread)."""
        try:
            self.tray_icon.run()
        except Exception as e:
            print(f"Error running tray icon: {e}")

    def _restore_window(self, icon=None, item=None):
        """
        Restore the main window from system tray.
        Called when user clicks 'Show' in tray menu or double-clicks tray icon.
        """
        if not self.is_in_tray:
            return

        try:
            # Don't stop the tray icon yet - wait for authentication result
            # Schedule the window restoration in the main thread
            self.main_app.after(0, self._restore_window_main_thread)

        except Exception as e:
            print(f"Error restoring window: {e}")

    def _restore_window_main_thread(self):
        """Restore the window in the main thread (called via after())."""
        try:
            # Check global password authentication before restoring
            if hasattr(self.main_app, 'logic') and self.main_app.logic:
                if not self.main_app.logic.authenticate_user():
                    # Authentication failed - show error message and keep the tray icon active
                    try:
                        from tkinter import messagebox
                        messagebox.showerror(
                            self.main_app.logic.translator.translate("authentication_failed_title"),
                            self.main_app.logic.translator.translate("authentication_failed_message")
                        )
                    except Exception as e:
                        print(f"Error showing authentication error message: {e}")
                    return

                # Authentication successful - stop tray icon and show window
                if self.tray_icon:
                    self.tray_icon.stop()
                    self.tray_icon = None

                self.main_app.logic.set_user_authenticated()
                self.main_app.deiconify()  # Show the window
                self.main_app.lift()       # Bring to front
                self.main_app.focus_force()  # Give focus
                self.is_in_tray = False
            else:
                # Fallback if logic is not available - stop tray and show window
                if self.tray_icon:
                    self.tray_icon.stop()
                    self.tray_icon = None

                self.main_app.deiconify()  # Show the window
                self.main_app.lift()       # Bring to front
                self.main_app.focus_force()  # Give focus
                self.is_in_tray = False
        except Exception as e:
            print(f"Error in main thread restoration: {e}")

    def _open_settings(self, icon=None, item=None):
        """
        Open the settings window from the tray menu.
        First restores the main window, then navigates to settings.
        """
        # Restore the window first
        self._restore_window()
        
        # Schedule settings opening in main thread
        self.main_app.after(100, self._open_settings_main_thread)

    def _open_settings_main_thread(self):
        """Open settings in the main thread."""
        try:
            # Additional authentication check for settings access from tray
            if hasattr(self.main_app, 'logic') and self.main_app.logic:
                if not self.main_app.logic.authenticate_user():
                    # Authentication failed - show error message and keep tray icon active
                    try:
                        from tkinter import messagebox
                        messagebox.showerror(
                            self.main_app.logic.translator.translate("authentication_failed_title"),
                            self.main_app.logic.translator.translate("authentication_failed_message")
                        )
                    except Exception as e:
                        print(f"Error showing authentication error message: {e}")
                    return

                # Authentication successful - stop tray icon and show window
                if self.tray_icon:
                    self.tray_icon.stop()
                    self.tray_icon = None

                self.main_app.logic.set_user_authenticated()
                self.main_app.deiconify()  # Show the window
                self.main_app.lift()       # Bring to front
                self.main_app.focus_force()  # Give focus
                self.is_in_tray = False

            # Check if the main app has a method to open settings
            if hasattr(self.main_app, '_show_settings'):
                self.main_app._show_settings()
            elif hasattr(self.main_app, 'show_settings'):
                self.main_app.show_settings()
            else:
                print("Settings method not found in main application")
        except Exception as e:
            print(f"Error opening settings: {e}")

    def _quit_application(self, icon=None, item=None):
        """
        Completely quit the application from the tray menu.
        This bypasses the minimize to tray behavior.
        """
        try:
            # Stop the tray icon
            if self.tray_icon:
                self.tray_icon.stop()
                self.tray_icon = None
            
            # Schedule the quit in the main thread
            self.main_app.after(0, self._quit_application_main_thread)
            
        except Exception as e:
            print(f"Error quitting application: {e}")

    def _quit_application_main_thread(self):
        """Quit the application in the main thread."""
        try:
            # Stop the tracker and destroy the window
            if hasattr(self.main_app, 'logic') and self.main_app.logic:
                self.main_app.logic.stop_tracker()
            self.main_app.destroy()
        except Exception as e:
            print(f"Error in main thread quit: {e}")

    def _show_tray_notification(self):
        """Show a notification when the app is minimized to tray."""
        try:
            # Try to show a system notification
            if self.tray_icon:
                self.tray_icon.notify(
                    title=self.translator("tray_notification_title"),
                    message=self.translator("tray_notification_message")
                )
        except Exception as e:
            # Fallback: print to console if notifications fail
            print(f"App minimized to system tray. Error showing notification: {e}")

    def cleanup(self):
        """
        Clean up the tray resources.
        Should be called when the application is being closed.
        """
        try:
            if self.tray_icon:
                self.tray_icon.stop()
                self.tray_icon = None
            self.is_in_tray = False
        except Exception as e:
            print(f"Error during tray cleanup: {e}")

    def is_tray_available(self):
        """
        Check if system tray functionality is available.
        Returns True if tray can be used, False otherwise.
        """
        try:
            # Basic check for tray availability
            return hasattr(pystray, 'Icon') and self.icon_image is not None
        except Exception:
            return False



