#!/usr/bin/env python3
"""
Custom Keyboard Handler for Activity Blocker
Provides keyboard shortcuts that work with any keyboard layout by using Windows API directly.
"""

import threading
import time
import sys
from typing import Callable, Dict, List, Optional

try:
    import win32api
    import win32gui
    import win32con
    from ctypes import wintypes, windll, CFUNCTYPE, POINTER, c_int, c_uint, c_void_p
except ImportError:
    print("Error: Required libraries not found.")
    print("Please run: pip install pywin32")
    sys.exit(1)

# Windows API constants for keyboard handling
WM_KEYDOWN = 0x0100
WM_KEYUP = 0x0101
WM_SYSKEYDOWN = 0x0104
WM_SYSKEYUP = 0x0105
WM_HOTKEY = 0x0312

# Virtual key codes for common keys
VK_CONTROL = 0x11
VK_MENU = 0x12  # Alt
VK_SHIFT = 0x10
VK_LCONTROL = 0xA2
VK_RCONTROL = 0xA3
VK_LMENU = 0xA4
VK_RMENU = 0xA5
VK_LSHIFT = 0xA0
VK_RSHIFT = 0xA1

# Common shortcut keys
VK_A = 0x41
VK_C = 0x43
VK_V = 0x56
VK_X = 0x58
VK_Z = 0x5A
VK_Y = 0x59
VK_F = 0x46
VK_S = 0x53
VK_O = 0x4F
VK_N = 0x4E
VK_Q = 0x51
VK_W = 0x57
VK_R = 0x52
VK_T = 0x54
VK_ESCAPE = 0x1B
VK_RETURN = 0x0D
VK_TAB = 0x09
VK_BACK = 0x08
VK_DELETE = 0x2E

class KeyboardShortcut:
    """Represents a keyboard shortcut with its modifiers and key."""

    def __init__(self, key: int, ctrl: bool = False, alt: bool = False, shift: bool = False,
                 description: str = ""):
        self.key = key
        self.ctrl = ctrl
        self.alt = alt
        self.shift = shift
        self.description = description

    def matches(self, vk_code: int, ctrl_pressed: bool, alt_pressed: bool, shift_pressed: bool) -> bool:
        """Check if the current key state matches this shortcut."""
        return (self.key == vk_code and
                self.ctrl == ctrl_pressed and
                self.alt == alt_pressed and
                self.shift == shift_pressed)

    def __str__(self):
        modifiers = []
        if self.ctrl:
            modifiers.append("Ctrl")
        if self.alt:
            modifiers.append("Alt")
        if self.shift:
            modifiers.append("Shift")

        key_name = self._vk_to_name(self.key)
        if modifiers:
            return "+".join(modifiers) + "+" + key_name
        return key_name

    def _vk_to_name(self, vk: int) -> str:
        """Convert virtual key code to readable name."""
        vk_names = {
            VK_A: "A", VK_C: "C", VK_V: "V", VK_X: "X", VK_Z: "Z", VK_Y: "Y",
            VK_F: "F", VK_S: "S", VK_O: "O", VK_N: "N", VK_Q: "Q", VK_W: "W",
            VK_R: "R", VK_T: "T", VK_ESCAPE: "Esc", VK_RETURN: "Enter",
            VK_TAB: "Tab", VK_BACK: "Backspace", VK_DELETE: "Delete"
        }
        return vk_names.get(vk, f"VK_{vk:02X}")


class KeyboardHandler:
    """
    Custom keyboard handler that works with any keyboard layout.
    Uses Windows API to intercept keyboard events and handle shortcuts properly.
    """

    def __init__(self):
        self.shortcuts: Dict[str, tuple] = {}
        self.running = False
        self.thread: Optional[threading.Thread] = None
        self.check_interval = 0.01  # Check every 10ms for responsive shortcuts
        self.focused_window_hwnd = None
        self.last_key_states = {}

        # Default shortcuts
        self._setup_default_shortcuts()

    def _setup_default_shortcuts(self):
        """Set up default keyboard shortcuts."""
        # Standard shortcuts that should work in most applications
        # Store as tuples of (shortcut, callback) where callback can be None for defaults
        self.shortcuts.update({
            'copy': (KeyboardShortcut(VK_C, ctrl=True, description="Copy selected text"), None),
            'paste': (KeyboardShortcut(VK_V, ctrl=True, description="Paste from clipboard"), None),
            'cut': (KeyboardShortcut(VK_X, ctrl=True, description="Cut selected text"), None),
            'select_all': (KeyboardShortcut(VK_A, ctrl=True, description="Select all text"), None),
            'undo': (KeyboardShortcut(VK_Z, ctrl=True, description="Undo last action"), None),
            'redo': (KeyboardShortcut(VK_Y, ctrl=True, description="Redo last action"), None),
            'find': (KeyboardShortcut(VK_F, ctrl=True, description="Find text"), None),
            'save': (KeyboardShortcut(VK_S, ctrl=True, description="Save current work"), None),
            'open': (KeyboardShortcut(VK_O, ctrl=True, description="Open file"), None),
            'new': (KeyboardShortcut(VK_N, ctrl=True, description="New document"), None),
            'quit': (KeyboardShortcut(VK_Q, ctrl=True, description="Quit application"), None),
            'close': (KeyboardShortcut(VK_W, ctrl=True, description="Close window"), None),
            'refresh': (KeyboardShortcut(VK_R, ctrl=True, description="Refresh content"), None),
            'new_tab': (KeyboardShortcut(VK_T, ctrl=True, description="New tab"), None),
        })

    def register_shortcut(self, name: str, shortcut: KeyboardShortcut, callback: Callable):
        """
        Register a custom keyboard shortcut.

        Args:
            name: Unique name for the shortcut
            shortcut: KeyboardShortcut object
            callback: Function to call when shortcut is pressed
        """
        self.shortcuts[name] = (shortcut, callback)

    def unregister_shortcut(self, name: str):
        """Remove a registered shortcut."""
        if name in self.shortcuts:
            del self.shortcuts[name]

    def _get_modifier_states(self) -> tuple:
        """Get the current state of modifier keys."""
        try:
            ctrl_pressed = (win32api.GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0 or \
                          (win32api.GetAsyncKeyState(VK_LCONTROL) & 0x8000) != 0 or \
                          (win32api.GetAsyncKeyState(VK_RCONTROL) & 0x8000) != 0

            alt_pressed = (win32api.GetAsyncKeyState(VK_MENU) & 0x8000) != 0 or \
                         (win32api.GetAsyncKeyState(VK_LMENU) & 0x8000) != 0 or \
                         (win32api.GetAsyncKeyState(VK_RMENU) & 0x8000) != 0

            shift_pressed = (win32api.GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0 or \
                           (win32api.GetAsyncKeyState(VK_LSHIFT) & 0x8000) != 0 or \
                           (win32api.GetAsyncKeyState(VK_RSHIFT) & 0x8000) != 0

            return ctrl_pressed, alt_pressed, shift_pressed
        except Exception as e:
            print(f"Warning: Failed to get modifier states: {e}")
            return False, False, False

    def _is_english_layout(self) -> bool:
        """Return True if the current thread's keyboard layout primary language is English.

        Note: Layouts are thread-specific on Windows; prefer foreground-thread version below.
        """
        try:
            hkl = windll.user32.GetKeyboardLayout(0)
            langid = hkl & 0xFFFF
            primary_lang_id = langid & 0x03FF
            return primary_lang_id == 0x0009
        except Exception:
            return False

    def _is_foreground_english(self) -> bool:
        """Return True if the foreground window's thread keyboard layout is English."""
        try:
            hwnd = win32gui.GetForegroundWindow()
            tid = windll.user32.GetWindowThreadProcessId(hwnd, None)
            hkl = windll.user32.GetKeyboardLayout(tid)
            langid = hkl & 0xFFFF
            primary_lang_id = langid & 0x03FF
            return primary_lang_id == 0x0009
        except Exception:
            return False

    def _get_foreground_primary_lang_id(self) -> Optional[int]:
        """Return the primary language id for the foreground window's layout, or None."""
        try:
            hwnd = win32gui.GetForegroundWindow()
            tid = windll.user32.GetWindowThreadProcessId(hwnd, None)
            hkl = windll.user32.GetKeyboardLayout(tid)
            langid = hkl & 0xFFFF
            return langid & 0x03FF
        except Exception:
            return None

    def _foreground_needs_manual_handling(self) -> bool:
        """Return True if we should manually handle standard edit shortcuts for this layout.

        Currently we only force manual handling for Russian, where Tk often fails.
        Other layouts (e.g., Japanese) should defer to OS/Tk to avoid duplication.
        """
        try:
            primary = self._get_foreground_primary_lang_id()
            # LANG_RUSSIAN = 0x0019
            return primary == 0x0019
        except Exception:
            return False

    def _vk_from_us_scancode(self, target_vk: int) -> Optional[int]:
        """Map a US-set1 scancode for a letter key (A/C/V/X/Z) to the current layout VK.

        This lets us detect the physical key position independent of layout.
        """
        us_vk_to_scancode = {
            VK_A: 0x1E,
            VK_C: 0x2E,
            VK_V: 0x2F,
            VK_X: 0x2D,
            VK_Z: 0x2C,
        }
        try:
            sc = us_vk_to_scancode.get(target_vk)
            if sc is None:
                return None
            hkl = windll.user32.GetKeyboardLayout(0)
            MAPVK_VSC_TO_VK_EX = 3
            vk_mapped = windll.user32.MapVirtualKeyExW(sc, MAPVK_VSC_TO_VK_EX, hkl)
            if vk_mapped == 0:
                return None
            return int(vk_mapped)
        except Exception:
            return None

    def _check_shortcuts(self):
        """Check if any registered shortcuts are being pressed."""
        try:
            # Get current focused window
            current_hwnd = win32gui.GetForegroundWindow()

            # Only process shortcuts if our application window is focused
            if self.focused_window_hwnd is not None and current_hwnd != self.focused_window_hwnd:
                return

            ctrl_pressed, alt_pressed, shift_pressed = self._get_modifier_states()

            # Check all registered shortcuts
            for name, shortcut_data in self.shortcuts.items():
                # Handle both tuple format (shortcut, callback) and direct KeyboardShortcut format
                if isinstance(shortcut_data, tuple) and len(shortcut_data) >= 2:
                    shortcut, callback = shortcut_data
                elif isinstance(shortcut_data, KeyboardShortcut):
                    shortcut = shortcut_data
                    callback = None
                else:
                    continue  # Skip invalid entries

                if isinstance(shortcut, KeyboardShortcut) and callback is not None:
                    # Check if this shortcut's key is currently pressed
                    key_pressed = win32api.GetAsyncKeyState(shortcut.key) & 0x8000

                    # If the expected key isn't pressed, try alternative detection only for layouts
                    # where Tk doesn't reliably handle standard editing shortcuts (e.g., Russian).
                    if not key_pressed and ctrl_pressed and self._foreground_needs_manual_handling():
                        shortcut_detected = False

                        # 1) Physical-position mapping for A/C/V/X/Z
                        pos_vk = self._vk_from_us_scancode(shortcut.key)
                        if pos_vk is not None and (win32api.GetAsyncKeyState(pos_vk) & 0x8000):
                            if name in {'copy', 'paste', 'select_all', 'cut', 'undo'}:
                                try:
                                    threading.Thread(target=callback, args=(name, shortcut), daemon=True).start()
                                    shortcut_detected = True
                                except Exception:
                                    pass

                        # 2) As a safety net, also check common VKs directly
                        if not shortcut_detected:
                            if (name == 'copy' and (win32api.GetAsyncKeyState(VK_C) & 0x8000)) or \
                               (name == 'paste' and (win32api.GetAsyncKeyState(VK_V) & 0x8000)) or \
                               (name == 'select_all' and (win32api.GetAsyncKeyState(VK_A) & 0x8000)) or \
                               (name == 'cut' and (win32api.GetAsyncKeyState(VK_X) & 0x8000)) or \
                               (name == 'undo' and (win32api.GetAsyncKeyState(VK_Z) & 0x8000)):
                                try:
                                    threading.Thread(target=callback, args=(name, shortcut), daemon=True).start()
                                    shortcut_detected = True
                                except Exception:
                                    pass

                        if shortcut_detected:
                            return  # Exit after handling

                    if key_pressed:
                        # Debounce using actual key state transition and small cooldown
                        key_state_key = f"{name}_{shortcut.key}"
                        last_state = self.last_key_states.get(key_state_key, False)
                        if not last_state:
                            if shortcut.matches(shortcut.key, ctrl_pressed, alt_pressed, shift_pressed):
                                standard_editing = {"copy", "paste", "cut", "select_all", "undo"}
                                if name in standard_editing:
                                    # Only force manual handling for layouts that need it (e.g., Russian)
                                    if self._foreground_needs_manual_handling():
                                        try:
                                            threading.Thread(target=callback, args=(name, shortcut), daemon=True).start()
                                        except Exception:
                                            pass
                                else:
                                    try:
                                        threading.Thread(target=callback, args=(name, shortcut), daemon=True).start()
                                    except Exception:
                                        pass  # Silently handle callback errors
                        # Mark pressed and set a very short cooldown to allow rapid repeats
                        self.last_key_states[key_state_key] = True
                        # Schedule reset quickly so repeated Ctrl+V works
                        def _reset_key():
                            self.last_key_states[key_state_key] = False
                        # Use a tiny delay to avoid bouncing when OS/Tk also processes events
                        threading.Timer(0.08, _reset_key).start()
                    else:
                        # Key is not pressed, reset state
                        self.last_key_states[f"{name}_{shortcut.key}"] = False

        except Exception as e:
            # Don't spam console with errors, but log occasional warnings
            if hasattr(self, '_last_error_time'):
                if time.time() - self._last_error_time > 5.0:  # Log once every 5 seconds
                    print(f"Warning: Keyboard handler error: {e}")
                    self._last_error_time = time.time()
            else:
                self._last_error_time = time.time()

    def _keyboard_monitor_loop(self):
        """Main keyboard monitoring loop."""
        self.running = True

        while self.running:
            try:
                self._check_shortcuts()
                time.sleep(self.check_interval)
            except:
                time.sleep(0.1)  # Brief pause before retrying


    def start(self, focused_window_hwnd: Optional[int] = None):
        """
        Start the keyboard handler.

        Args:
            focused_window_hwnd: Handle to the window that should receive shortcuts.
                                If None, will monitor all windows.
        """
        if self.running:
            return

        self.focused_window_hwnd = focused_window_hwnd
        self.thread = threading.Thread(target=self._keyboard_monitor_loop, daemon=True)
        self.thread.start()

    def stop(self):
        """Stop the keyboard handler."""
        self.running = False
        if self.thread and self.thread.is_alive():
            self.thread.join(timeout=1.0)

    def update_focused_window(self, hwnd: int):
        """Update which window should receive keyboard shortcuts."""
        self.focused_window_hwnd = hwnd

    def get_registered_shortcuts(self) -> Dict[str, str]:
        """Get a dictionary of all registered shortcuts with their descriptions."""
        result = {}
        for name, shortcut_data in self.shortcuts.items():
            if isinstance(shortcut_data, tuple) and len(shortcut_data) >= 1:
                shortcut, callback = shortcut_data
                if isinstance(shortcut, KeyboardShortcut):
                    result[name] = str(shortcut)
            elif isinstance(shortcut_data, KeyboardShortcut):
                # Handle old format for backward compatibility
                result[name] = str(shortcut_data)
        return result


# Global instance for easy access
_global_handler = None

def get_keyboard_handler() -> KeyboardHandler:
    """Get the global keyboard handler instance."""
    global _global_handler
    if _global_handler is None:
        _global_handler = KeyboardHandler()
    return _global_handler


def setup_standard_shortcuts(root_window, handler: Optional[KeyboardHandler] = None) -> KeyboardHandler:
    """
    Set up standard keyboard shortcuts for a tkinter application.

    Args:
        root_window: The main tkinter window
        handler: Optional existing handler, creates new one if None

    Returns:
        The keyboard handler instance
    """
    if handler is None:
        handler = get_keyboard_handler()

    def copy_shortcut(name, shortcut):
        """Handle copy shortcut using direct tkinter operations."""
        try:
            focused = root_window.focus_get()

            if focused:
                # Method 1: Try direct text selection and clipboard operations
                try:
                    if hasattr(focused, 'selection_get'):
                        selected_text = focused.selection_get()
                        if selected_text:
                            # Clear and set clipboard
                            root_window.clipboard_clear()
                            root_window.clipboard_append(selected_text)

                            # Force UI update
                            root_window.update()
                            return
                except:
                    pass

                # Method 2: Try tkinter event generation with proper timing
                try:
                    if hasattr(focused, 'event_generate'):
                        # Generate the event
                        focused.event_generate('<<Copy>>')

                        # Force UI update
                        root_window.update()
                        return
                except:
                    pass

                # Method 3: Try system-level key simulation as last resort
                try:
                    import win32api
                    import win32con
                    import time

                    # Simulate Ctrl+C
                    win32api.keybd_event(win32con.VK_CONTROL, 0, 0, 0)
                    time.sleep(0.01)
                    win32api.keybd_event(0x43, 0, 0, 0)
                    time.sleep(0.01)
                    win32api.keybd_event(0x43, 0, win32con.KEYEVENTF_KEYUP, 0)
                    time.sleep(0.01)
                    win32api.keybd_event(win32con.VK_CONTROL, 0, win32con.KEYEVENTF_KEYUP, 0)

                    root_window.update()
                    return
                except:
                    pass

        except:
            pass

    def paste_shortcut(name, shortcut):
        """Handle paste with duplicate prevention across layouts by running in the UI thread."""
        # For paste, only intervene automatically on layouts that need manual handling (e.g., Russian).
        try:
            if not handler._foreground_needs_manual_handling():
                return
        except Exception:
            pass
        def _get_widget_text(widget):
            # Try common ways to read text content from various widgets
            try:
                return widget.get()
            except Exception:
                try:
                    return widget.get('1.0', 'end-1c')
                except Exception:
                    return None

        state = {'pre_text': None}

        def _do_paste():
            try:
                focused = root_window.focus_get()
                if not focused:
                    return

                # Snapshot before
                state['pre_text'] = _get_widget_text(focused)

                # Let any OS/Tk handler run first (if present), then re-check shortly after
                root_window.after(60, _after_delay)

            except Exception:
                pass

        def _after_delay():
            try:
                focused = root_window.focus_get()
                if not focused:
                    return

                # Compare content before vs after delay
                post_text = _get_widget_text(focused)
                pre_text = state.get('pre_text')

                # Fetch clipboard
                try:
                    clipboard_content = root_window.clipboard_get()
                except Exception:
                    clipboard_content = None

                # If OS/Tk already pasted (text changed since we sampled), skip our insertion
                if pre_text is not None and post_text is not None and post_text != pre_text:
                    return

                # If nothing changed yet, insert ourselves exactly once
                if clipboard_content:
                    if hasattr(focused, 'insert'):
                        try:
                            focused.insert('insert', clipboard_content)
                            root_window.update()
                            return
                        except Exception:
                            pass

                    if hasattr(focused, 'delete') and hasattr(focused, 'insert'):
                        try:
                            focused.delete(0, 'end')
                            focused.insert(0, clipboard_content)
                            root_window.update()
                            return
                        except Exception:
                            pass
            except Exception:
                pass

        try:
            # Schedule on UI thread for safety
            root_window.after(0, _do_paste)
        except Exception:
            pass

    def cut_shortcut(name, shortcut):
        """Handle cut shortcut."""
        try:
            focused = root_window.focus_get()
            if focused:
                # Copy first, then delete
                if hasattr(focused, 'selection_get') and hasattr(focused, 'delete'):
                    try:
                        selected_text = focused.selection_get()
                        if selected_text:
                            root_window.clipboard_clear()
                            root_window.clipboard_append(selected_text)
                            # Delete the selected text
                            focused.delete('sel.first', 'sel.last')
                            return
                    except:
                        pass

                # Fallback to event generation
                if hasattr(focused, 'event_generate'):
                    focused.event_generate('<<Cut>>')
        except:
            pass

    def select_all_shortcut(name, shortcut):
        """Handle select all shortcut."""
        try:
            focused = root_window.focus_get()
            if focused:
                # Try direct selection first
                if hasattr(focused, 'select_range'):
                    try:
                        focused.select_range(0, 'end')
                        return
                    except:
                        pass
                elif hasattr(focused, 'tag_add'):
                    try:
                        focused.tag_add('sel', '1.0', 'end')
                        return
                    except:
                        pass

                # Fallback to event generation
                if hasattr(focused, 'event_generate'):
                    focused.event_generate('<<SelectAll>>')
        except:
            pass

    def undo_shortcut(name, shortcut):
        """Handle undo shortcut."""
        try:
            focused = root_window.focus_get()
            if focused and hasattr(focused, 'event_generate'):
                focused.event_generate('<<Undo>>')
        except:
            pass

    def quit_shortcut(name, shortcut):
        """Handle quit shortcut."""
        try:
            root_window.quit()
        except:
            pass

    # Register the shortcuts
    handler.register_shortcut('copy', KeyboardShortcut(VK_C, ctrl=True), copy_shortcut)
    handler.register_shortcut('paste', KeyboardShortcut(VK_V, ctrl=True), paste_shortcut)
    handler.register_shortcut('cut', KeyboardShortcut(VK_X, ctrl=True), cut_shortcut)
    handler.register_shortcut('select_all', KeyboardShortcut(VK_A, ctrl=True), select_all_shortcut)
    handler.register_shortcut('undo', KeyboardShortcut(VK_Z, ctrl=True), undo_shortcut)
    handler.register_shortcut('quit', KeyboardShortcut(VK_Q, ctrl=True), quit_shortcut)

    return handler
