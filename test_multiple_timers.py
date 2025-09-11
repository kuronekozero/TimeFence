#!/usr/bin/env python3
"""
Test script for multiple timers per app notification fix.
"""
import tkinter as tk
from notifications import NotificationManager

def test_multiple_timers():
    """Test that multiple timers for the same app have independent notifications."""

    # Create a simple test
    root = tk.Tk()
    root.withdraw()
    manager = NotificationManager(root)

    print("=== Testing Multiple Timers per App ===\n")

    # Set up notifications for 5, 3, 1 minutes
    manager.update_settings(True, [5, 3, 1], True)

    # Simulate first timer: 4-minute timer for Obsidian.exe
    timer1_id = "timer1-obsidian"
    app_name = "Obsidian.exe"

    print(f"Creating Timer 1: {timer1_id} for {app_name} (4 minutes)")
    result1 = manager.should_show_notification(timer1_id, app_name, 4.0)
    print(f"Timer 1 (4min): Should show notification: {result1[0]}, Time: {result1[1]}")
    print("Expected: False (4min is not in [5,3,1])\n")

    # Timer 1 reaches 5-minute mark
    print(f"Timer 1 reaches 5-minute mark...")
    result1_5min = manager.should_show_notification(timer1_id, app_name, 5.0)
    print(f"Timer 1 (5min): Should show notification: {result1_5min[0]}, Time: {result1_5min[1]}")
    print("Expected: True (5min is in notification settings)\n")

    # Show the notification for timer 1
    if result1_5min[0]:
        manager.show_notification(timer1_id, app_name, 5.0, result1_5min[1])

    # Now create second timer: much longer timer for same app
    timer2_id = "timer2-obsidian"
    print(f"Creating Timer 2: {timer2_id} for {app_name} (30 minutes)")
    result2 = manager.should_show_notification(timer2_id, app_name, 30.0)
    print(f"Timer 2 (30min): Should show notification: {result2[0]}, Time: {result2[1]}")
    print("Expected: False (30min is not within 30 seconds of [5,3,1])\n")

    # Timer 2 also reaches 5-minute mark
    print(f"Timer 2 reaches 5-minute mark...")
    result2_5min = manager.should_show_notification(timer2_id, app_name, 5.0)
    print(f"Timer 2 (5min): Should show notification: {result2_5min[0]}, Time: {result2_5min[1]}")
    print("Expected: True (Timer 2 should have independent notification tracking)\n")

    # Timer 1 tries to show another notification (should be blocked by cooldown)
    print(f"Timer 1 tries to show another notification immediately...")
    result1_again = manager.should_show_notification(timer1_id, app_name, 5.0)
    print(f"Timer 1 retry: Should show notification: {result1_again[0]}, Time: {result1_again[1]}")
    print("Expected: False (blocked by cooldown)\n")

    # Show the notification for timer 2
    if result2_5min[0]:
        manager.show_notification(timer2_id, app_name, 5.0, result2_5min[1])

    print("=== Test Results ===")
    expected_results = [
        (result1[0], result1[1]),        # Test 1: (False, None)
        (result1_5min[0], result1_5min[1]), # Test 2: (True, 5)
        (result2[0], result2[1]),        # Test 3: (False, None)
        (result2_5min[0], result2_5min[1]), # Test 4: (True, 5)
        (result1_again[0], result1_again[1]), # Test 5: (False, None)
    ]

    success_count = 0
    for i, (actual_show, actual_time) in enumerate(expected_results, 1):
        if i == 1 and actual_show == False and actual_time == None:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        elif i == 2 and actual_show == True and actual_time == 5:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        elif i == 3 and actual_show == False and actual_time == None:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        elif i == 4 and actual_show == True and actual_time == 5:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        elif i == 5 and actual_show == False and actual_time == None:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        else:
            print(f"✗ Test {i}: FAILED - Got ({actual_show}, {actual_time})")

    print(f"\n{success_count}/5 tests passed")

    if success_count == 5:
        print("🎉 All tests passed! Multiple timers now work correctly.")
        print("✅ Each timer has independent notification tracking!")
        print("✅ No more duplicate notifications for the same app!")
    else:
        print("❌ Some tests failed. Please review the implementation.")

    root.destroy()

if __name__ == "__main__":
    test_multiple_timers()
