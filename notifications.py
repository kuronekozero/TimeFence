# FILE: notifications.py
import customtkinter as ctk
import threading
import time
import os
from resource_utils import get_sound_file

# Sound support
PYGAME_AVAILABLE = False
PLAYSOUND_AVAILABLE = False
SOUND_AVAILABLE = False

try:
    import pygame
    PYGAME_AVAILABLE = True
    SOUND_AVAILABLE = True
except ImportError:
    try:
        from playsound import playsound
        PLAYSOUND_AVAILABLE = True
        SOUND_AVAILABLE = True
    except ImportError:
        print("[NotificationSystem] Warning: No sound library available. Install pygame or playsound for sound support.")

# Path to notification sound - works in both dev and .exe
SOUND_FILE_PATH = get_sound_file("notification_sound.mp3")

# --- Style Constants (Synced with UI.py) ---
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


def play_notification_sound():
    """Play the notification sound if available and sound file exists."""
    if not SOUND_AVAILABLE:
        return
    
    if not os.path.exists(SOUND_FILE_PATH):
        print(f"[NotificationSystem] Warning: Sound file not found at {SOUND_FILE_PATH}")
        return
    
    def play_sound_thread():
        try:
            if PYGAME_AVAILABLE:
                # Initialize pygame mixer if not already initialized
                if not pygame.mixer.get_init():
                    pygame.mixer.init()
                sound = pygame.mixer.Sound(SOUND_FILE_PATH)
                sound.play()
            elif PLAYSOUND_AVAILABLE:
                playsound(SOUND_FILE_PATH, block=False)
        except Exception as e:
            print(f"[NotificationSystem] Error playing sound: {e}")
    
    # Play sound in a separate thread to avoid blocking the UI
    threading.Thread(target=play_sound_thread, daemon=True).start()


class NotificationWindow(ctk.CTkToplevel):
    """
    A modern notification window that appears in the bottom-right corner of the screen.
    Matches the application's design language with proper styling and animations.
    """
    
    def __init__(self, parent, app_name, minutes_left, play_sound=True, **kwargs):
        super().__init__(parent, **kwargs)
        
        self.app_name = app_name
        self.minutes_left = minutes_left
        self.auto_dismiss_timer = None
        
        # Play notification sound if enabled
        if play_sound:
            play_notification_sound()
        
        # Configure window
        self.title("")  # No title bar text
        self.geometry("380x140")
        self.configure(fg_color=BG_CARD)
        self.overrideredirect(True)  # Remove window decorations
        self.wm_attributes("-topmost", True)  # Always on top
        self.wm_attributes("-alpha", 0.95)  # Slight transparency for modern look
        
        # Typography
        self.font_title = ctk.CTkFont(family="Segoe UI", size=16, weight="bold")
        self.font_body = ctk.CTkFont(family="Segoe UI", size=13, weight="normal")
        self.font_small = ctk.CTkFont(family="Segoe UI", size=11, weight="normal")
        self.font_button = ctk.CTkFont(family="Segoe UI", size=12, weight="bold")
        
        # Position window in bottom-right corner
        self._position_window()
        
        # Create the notification content
        self._create_notification_content()
        
        # Auto-dismiss after 10 seconds
        self._start_auto_dismiss_timer()
        
        # Bind click to dismiss
        self.bind("<Button-1>", self._dismiss_notification)
        
    def _position_window(self):
        """Position the notification in the bottom-right corner of the screen."""
        self.update_idletasks()

        # Get screen dimensions
        screen_width = self.winfo_screenwidth()
        screen_height = self.winfo_screenheight()

        # Try to detect Windows scaling factor
        scaling_applied = False
        try:
            # Use DPI-based detection (more reliable than CTk scaling)
            # Create a test window to measure DPI
            test_window = ctk.CTkToplevel(self)
            test_window.withdraw()  # Hide it
            test_window.geometry("100x100+0+0")  # Small window at top-left

            # Get DPI measurement
            dpi_x = test_window.winfo_pixels('1i')  # Pixels per inch horizontally
            dpi_y = test_window.winfo_pixels('1i')  # Pixels per inch vertically

            test_window.destroy()

            # Calculate scaling factor (96 DPI = 100% scaling on Windows)
            scaling_x = dpi_x / 96.0
            scaling_y = dpi_y / 96.0
            scaling_factor = max(scaling_x, scaling_y)  # Use the larger scaling factor

            # Only apply scaling correction for high DPI (above 125%)
            if scaling_factor > 1.25:
                print(f"[Notification] High DPI detected (scaling: {scaling_factor:.2f}), adjusting position")
                # For high DPI, we need to work in logical coordinates
                screen_width = int(screen_width / scaling_factor)
                screen_height = int(screen_height / scaling_factor)
                scaling_applied = True

        except Exception as e:
            print(f"[Notification] DPI detection failed ({e}), using standard positioning.")

        # Get window dimensions
        window_width = 380
        window_height = 140

        # Calculate position (bottom-right with some padding)
        x = screen_width - window_width - 20
        y = screen_height - window_height - 60  # Account for taskbar

        # Ensure position is not negative (in case of very small screens)
        x = max(0, x)
        y = max(0, y)

        if scaling_applied:
            print(f"[Notification] Positioned at logical coordinates: {x}, {y}")
        else:
            print(f"[Notification] Positioned at physical coordinates: {x}, {y}")

        self.geometry(f"{window_width}x{window_height}+{x}+{y}")
    
    def _create_notification_content(self):
        """Creates the modern notification content."""
        # Main container with border
        main_frame = ctk.CTkFrame(self, fg_color=BG_CARD, corner_radius=16, 
                                 border_width=2, border_color=WARNING_ORANGE)
        main_frame.pack(fill="both", expand=True, padx=2, pady=2)
        main_frame.grid_columnconfigure(1, weight=1)
        
        # Left section - Icon
        icon_frame = ctk.CTkFrame(main_frame, fg_color="transparent", width=60)
        icon_frame.grid(row=0, column=0, sticky="ns", padx=(16, 8), pady=16)
        
        # Warning icon
        icon_label = ctk.CTkLabel(icon_frame, text="⚠️", font=ctk.CTkFont(size=32))
        icon_label.pack(expand=True)
        
        # Right section - Content
        content_frame = ctk.CTkFrame(main_frame, fg_color="transparent")
        content_frame.grid(row=0, column=1, sticky="ew", padx=(8, 16), pady=16)
        content_frame.grid_columnconfigure(0, weight=1)
        
        # Title
        title_text = "⏰ Time Limit Warning"
        title_label = ctk.CTkLabel(content_frame, text=title_text,
                                  font=self.font_title, text_color=WARNING_ORANGE)
        title_label.grid(row=0, column=0, sticky="w", pady=(0, 4))
        
        # Message
        if self.minutes_left <= 1:
            time_text = "less than 1 minute"
            urgency_color = DANGER_RED
        elif self.minutes_left < 5:
            time_text = f"{self.minutes_left:.0f} minutes"
            urgency_color = WARNING_ORANGE
        else:
            time_text = f"{self.minutes_left:.0f} minutes"
            urgency_color = TEXT_SECONDARY
            
        message_text = f"{self.app_name} will be blocked in {time_text}"
        message_label = ctk.CTkLabel(content_frame, text=message_text,
                                   font=self.font_body, text_color=urgency_color,
                                   wraplength=280)
        message_label.grid(row=1, column=0, sticky="w", pady=(0, 8))
        
        # Dismiss instruction
        dismiss_label = ctk.CTkLabel(content_frame, text="Click to dismiss",
                                   font=self.font_small, text_color=TEXT_MUTED)
        dismiss_label.grid(row=2, column=0, sticky="w")
        
        # Make all widgets clickable for dismissal
        for widget in [main_frame, icon_frame, icon_label, content_frame, 
                      title_label, message_label, dismiss_label]:
            widget.bind("<Button-1>", self._dismiss_notification)
    
    def _start_auto_dismiss_timer(self):
        """Start a timer to automatically dismiss the notification after 10 seconds."""
        def auto_dismiss():
            time.sleep(10)
            try:
                if self.winfo_exists():
                    self.after(0, self._dismiss_notification)
            except:
                pass  # Window might already be destroyed
        
        self.auto_dismiss_timer = threading.Thread(target=auto_dismiss, daemon=True)
        self.auto_dismiss_timer.start()
    
    def _dismiss_notification(self, event=None):
        """Dismiss the notification with a fade effect."""
        try:
            if self.winfo_exists():
                self.destroy()
        except:
            pass  # Window might already be destroyed


class NotificationManager:
    """
    Manages the display of notifications for the application.
    Handles notification settings and prevents notification spam.
    """
    
    def __init__(self, parent_window):
        self.parent_window = parent_window
        self.active_notifications = {}  # Track active notifications by app name
        self.notification_shown_for_app = {}  # Track which notification times have been shown per app
        
        # Default settings - will be updated from logic
        self.notifications_enabled = True
        self.notification_times = [5]  # List of notification times (minutes before block)
        self.sound_enabled = True
    
    def update_settings(self, enabled, notification_times, sound_enabled):
        """Update notification settings from the logic layer."""
        self.notifications_enabled = enabled
        self.notification_times = notification_times if notification_times else [5]  # Default to 5 minutes if empty
        self.sound_enabled = sound_enabled
        print(f"[NotificationManager] Settings updated: Enabled={enabled}, Times={notification_times}, Sound={sound_enabled}")
    
    def should_show_notification(self, app_name, minutes_until_block):
        """
        Determine if a notification should be shown for the given app.
        
        Args:
            app_name: Name of the application
            minutes_until_block: Minutes remaining until the app is blocked
            
        Returns:
            tuple: (should_show: bool, notification_time: float) - notification time that should be shown
        """
        if not self.notifications_enabled:
            return False, None
        
        # Initialize tracking for this app if not present
        if app_name not in self.notification_shown_for_app:
            self.notification_shown_for_app[app_name] = set()
        
        # Find the appropriate notification time to show
        for notification_time in sorted(self.notification_times, reverse=True):  # Check from highest to lowest
            # Show notification if we're at or past this threshold and haven't shown it yet
            if (minutes_until_block <= notification_time and 
                notification_time not in self.notification_shown_for_app[app_name]):
                return True, notification_time
        
        return False, None
    
    def show_notification(self, app_name, minutes_left, notification_time):
        """
        Show a notification for the specified app.
        
        Args:
            app_name: Name of the application
            minutes_left: Minutes remaining until block
            notification_time: The notification time threshold that triggered this notification
        """
        if not self.notifications_enabled:
            return
        
        # Close any existing notification for this app
        self.dismiss_notification(app_name)
        
        try:
            # Create new notification with sound setting
            notification = NotificationWindow(self.parent_window, app_name, minutes_left, 
                                            play_sound=self.sound_enabled)
            self.active_notifications[app_name] = notification
            
            # Mark this notification time as shown for this app
            if app_name not in self.notification_shown_for_app:
                self.notification_shown_for_app[app_name] = set()
            self.notification_shown_for_app[app_name].add(notification_time)
            
            print(f"[NotificationManager] Showed notification for {app_name}: {minutes_left:.1f} minutes left (trigger: {notification_time}min)")
            
        except Exception as e:
            print(f"[NotificationManager] Error showing notification: {e}")
    
    def dismiss_notification(self, app_name):
        """Dismiss the notification for a specific app."""
        if app_name in self.active_notifications:
            try:
                notification = self.active_notifications[app_name]
                if notification.winfo_exists():
                    notification.destroy()
            except:
                pass  # Window might already be destroyed
            
            del self.active_notifications[app_name]
    
    def dismiss_all_notifications(self):
        """Dismiss all active notifications."""
        for app_name in list(self.active_notifications.keys()):
            self.dismiss_notification(app_name)
    
    def reset_notification_status(self, app_name):
        """Reset the notification status for an app (e.g., when limit is changed)."""
        if app_name in self.notification_shown_for_app:
            del self.notification_shown_for_app[app_name]
        self.dismiss_notification(app_name)
    
    def reset_all_notification_status(self):
        """Reset notification status for all apps (e.g., daily reset)."""
        self.notification_shown_for_app.clear()
        self.dismiss_all_notifications()


# Test function to demonstrate the notification system
def test_notification():
    """Test function to show a sample notification."""
    import tkinter as tk
    
    root = tk.Tk()
    root.withdraw()  # Hide the root window
    
    # Create a test notification with sound
    notification = NotificationWindow(root, "Steam.exe", 3.5, play_sound=True)
    
    root.mainloop()


if __name__ == "__main__":
    test_notification()
