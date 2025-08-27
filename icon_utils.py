# FILE: icon_utils.py
"""
Utility module for setting custom window icons.
This module is separate to avoid circular import issues.
"""

import os
from PIL import Image, ImageTk

try:
    import ctypes
    from ctypes import wintypes, windll
    
    def set_dark_title_bar(window):
        """
        Attempts to set the window title bar to dark mode on Windows 10/11.
        Enhanced for CustomTkinter compatibility.
        """
        try:
            # For CustomTkinter windows, we need to ensure the window is fully realized
            window.update_idletasks()
            
            # Get the window handle - try multiple methods for CustomTkinter
            hwnd = None
            try:
                hwnd = window.winfo_id()
            except:
                try:
                    # Alternative method for CustomTkinter
                    hwnd = window.wm_frame()
                except:
                    return False
            
            if not hwnd:
                return False
            
            # Define the Windows API constants for dark mode
            DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1 = 19
            DWMWA_USE_IMMERSIVE_DARK_MODE = 20
            
            # Try the newer API first (Windows 10 20H1 and later)
            value = ctypes.c_int(1)  # 1 = dark mode, 0 = light mode
            result = windll.dwmapi.DwmSetWindowAttribute(
                hwnd, 
                DWMWA_USE_IMMERSIVE_DARK_MODE, 
                ctypes.byref(value),
                ctypes.sizeof(value)
            )
            
            # If that fails, try the older API
            if result != 0:
                result = windll.dwmapi.DwmSetWindowAttribute(
                    hwnd, 
                    DWMWA_USE_IMMERSIVE_DARK_MODE_BEFORE_20H1, 
                    ctypes.byref(value),
                    ctypes.sizeof(value)
                )
            
            # Force window refresh for CustomTkinter
            try:
                window.update()
            except:
                pass
                
            return result == 0
        except Exception as e:
            print(f"Warning: Could not set dark title bar: {e}")
            return False
            
except ImportError:
    def set_dark_title_bar(window):
        """Fallback function if Windows APIs are not available."""
        return False


def set_window_icon(window):
    """
    Utility function to set custom icon for any tkinter/customtkinter window.
    Can be used for main windows and dialog windows.
    """
    try:
        # First try with ICO file (preferred for Windows)
        ico_path = os.path.join(os.path.dirname(__file__), "logo", "logo_icon.ico")
        
        if os.path.exists(ico_path):
            try:
                # Method 1: Use wm_iconbitmap (works well with Windows)
                window.wm_iconbitmap(ico_path)

                
                # Also try to set dark title bar
                window.after(10, lambda: set_dark_title_bar(window))
                return
            except Exception as e:
                print(f"ICO method failed: {e}, trying PNG method...")
        
        # Fallback to PNG method
        png_path = os.path.join(os.path.dirname(__file__), "logo", "logo_small.png")
        
        if os.path.exists(png_path):
            # Load the image using PIL
            pil_image = Image.open(png_path)
            
            # Resize to a standard icon size for better compatibility
            pil_image = pil_image.resize((32, 32), Image.Resampling.LANCZOS)
            
            # Convert to PhotoImage for tkinter
            photo = ImageTk.PhotoImage(pil_image)
            
            # Set the icon using iconphoto
            window.iconphoto(True, photo)
            
            # Keep a reference to prevent garbage collection
            window._icon_photo = photo

            
            # Also try to set dark title bar
            window.after(10, lambda: set_dark_title_bar(window))
        else:
            print(f"Warning: No logo files found. Checked: {ico_path}, {png_path}")
            
    except Exception as e:
        print(f"Warning: Could not set custom icon: {e}")


def set_window_icon_and_dark_mode(window):
    """
    Enhanced version that sets both icon and dark title bar with multiple attempts.
    Focuses on reliable icon setting with dark title bar as secondary.
    """
    def apply_icon_multiple_times():
        """Apply icon with multiple attempts and methods."""
        try:
            # Method 1: Direct call
            set_window_icon(window)
        except:
            pass
        
        # Method 2: Force window update first
        try:
            window.update_idletasks()
            window.update()
            set_window_icon(window)
        except:
            pass
    
    def try_dark_titlebar():
        """Try to set dark title bar if possible."""
        try:
            set_dark_title_bar(window)
        except:
            pass
    
    # Multiple attempts with different timings
    window.after(1, apply_icon_multiple_times)
    window.after(50, apply_icon_multiple_times)
    window.after(150, apply_icon_multiple_times)
    window.after(300, apply_icon_multiple_times)
    
    # Try dark title bar (if it works, great; if not, no problem)
    window.after(100, try_dark_titlebar)
    window.after(400, try_dark_titlebar)
