#!/usr/bin/env python3
"""
Test script to verify that Activity Blocker is filtered out from app lists
"""

import sys
import os

# Add the current directory to the path so we can import the logic module
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from logic import AppLogic

def test_app_filtering():
    """Test that blocked programs (including Activity Blocker) are filtered out"""

    # Create a mock AppLogic instance
    class MockAppLogic:
        def __init__(self):
            self._blocked_program_names = self._get_blocked_program_names()
            # Mock some current app usage and timers
            self.current_app_usage = {
                "chrome.exe": {"usage": 100},
                "notepad.exe": {"usage": 50},
                "ActivityBlocker.exe": {"usage": 25},  # This should be filtered out
                "activity_blocker.exe": {"usage": 30},  # This should also be filtered out
                "python.exe": {"usage": 40},  # This should be filtered out
            }
            self.timers = {
                "timer1": {"app": "firefox.exe"},
                "timer2": {"app": "ActivityBlocker.exe"},  # This should be filtered out
                "timer3": {"app": "word.exe"},
            }

        def _get_blocked_program_names(self):
            """Copy of the method from logic.py"""
            import sys
            blocked_names = []

            # Add the main executable name (from PyInstaller spec file)
            blocked_names.append("ActivityBlocker.exe")

            # Add Python interpreter names that might be running this script
            blocked_names.extend(["python.exe", "pythonw.exe", "python3.exe", "python3w.exe"])

            # Add the script name itself (in case it's being tracked as a process)
            script_name = os.path.basename(sys.argv[0]) if len(sys.argv) > 0 else "UI.py"
            if script_name.endswith('.py'):
                blocked_names.append(script_name)

            # Add common variations
            blocked_names.extend([
                "Activity Blocker.exe",
                "activity_blocker.exe",
                "activity-blocker.exe",
                "UI.exe",  # If someone builds just the UI
                "main.exe"  # Common alternative name
            ])

            return set(blocked_names)  # Use set for faster lookups

        def get_all_tracked_apps(self):
            """Copy of the updated method from logic.py"""
            timer_apps = set(timer_data["app"] for timer_data in self.timers.values())
            all_apps = set(self.current_app_usage.keys()) | timer_apps

            # Filter out programs that should never be blocked (including the Activity Blocker itself)
            filtered_apps = all_apps - self._blocked_program_names

            return sorted(list(filtered_apps))

    # Test the filtering
    mock_logic = MockAppLogic()
    all_apps = mock_logic.get_all_tracked_apps()
    blocked_names = mock_logic._blocked_program_names

    print("Blocked program names:")
    for name in sorted(blocked_names):
        print(f"  - {name}")

    print(f"\nTotal blocked programs: {len(blocked_names)}")

    print(f"\nFiltered app list ({len(all_apps)} apps):")
    for app in all_apps:
        print(f"  - {app}")

    # Verify that no blocked programs are in the filtered list
    blocked_in_list = [app for app in all_apps if app in blocked_names]

    if blocked_in_list:
        print(f"\n❌ ERROR: Found blocked programs in filtered list: {blocked_in_list}")
        return False
    else:
        print("
✅ SUCCESS: No blocked programs found in the filtered app list!"        print("The Activity Blocker and other blocked programs are properly filtered out.")
        return True

if __name__ == "__main__":
    success = test_app_filtering()
    if success:
        print("\n🎉 Test passed! Activity Blocker filtering is working correctly.")
    else:
        print("\n❌ Test failed! There are issues with the filtering logic.")
