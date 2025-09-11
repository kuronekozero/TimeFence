#!/usr/bin/env python3
"""
Test script for the notification system fix.
"""
import tkinter as tk
from notifications import NotificationManager

def test_notifications_fix():
    """Test the notification logic fix."""

    # Create a simple test
    root = tk.Tk()
    root.withdraw()
    manager = NotificationManager(root)

    print("=== Testing Notification System Fix ===\n")

    # User's specific scenario: Timer is 4 minutes, notifications set to [5, 3, 1]
    manager.update_settings(True, [5, 3, 1], True)
    result = manager.should_show_notification('steam.exe', 4.0)
    print(f'User Scenario - Timer: 4min, Notifications: [5,3,1]')
    print(f'              -> Should show: {result[0]}, Time: {result[1]} (should be False, None)')
    print(f'              Expected: False because 4min is not in [5,3,1] and none are within 30 seconds\n')

    # Test case: Timer is exactly 5 minutes
    result2 = manager.should_show_notification('test_app2.exe', 5.0)
    print(f'Test - Timer: 5.0min, Notifications: [5,3,1]')
    print(f'       -> Should show: {result2[0]}, Time: {result2[1]} (should be True, 5)')
    print(f'       Expected: True because 5.0 is exactly at the 5min threshold\n')

    # Test case: Timer is 3.2 minutes (should show 3min notification)
    result3 = manager.should_show_notification('test_app3.exe', 3.2)
    print(f'Test - Timer: 3.2min, Notifications: [5,3,1]')
    print(f'       -> Should show: {result3[0]}, Time: {result3[1]} (should be True, 3)')
    print(f'       Expected: True because 3.2 is at the 3min threshold\n')

    # Test case: Timer is 2.8 minutes (should show 3min notification since we're approaching it)
    result4 = manager.should_show_notification('test_app4.exe', 2.8)
    print(f'Test - Timer: 2.8min, Notifications: [5,3,1]')
    print(f'       -> Should show: {result4[0]}, Time: {result4[1]} (should be True, 3)')
    print(f'       Expected: True because 2.8 is within 30 seconds of the 3min threshold\n')

    # Test case: Timer is 1.0 minutes (should show 1min notification)
    result5 = manager.should_show_notification('test_app5.exe', 1.0)
    print(f'Test - Timer: 1.0min, Notifications: [5,3,1]')
    print(f'       -> Should show: {result5[0]}, Time: {result5[1]} (should be True, 1)')
    print(f'       Expected: True because 1.0 is exactly at the 1min threshold\n')

    print("=== Test Results ===")
    expected_results = [
        (result[0], result[1]),      # Test 1: (False, None)
        (result2[0], result2[1]),    # Test 2: (True, 5)
        (result3[0], result3[1]),    # Test 3: (True, 3)
        (result4[0], result4[1]),    # Test 4: (True, 3)
        (result5[0], result5[1]),    # Test 5: (True, 1)
    ]

    success_count = 0
    for i, (actual_show, actual_time) in enumerate(expected_results, 1):
        if i == 1 and actual_show == False and actual_time == None:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        elif i == 2 and actual_show == True and actual_time == 5:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        elif i == 3 and actual_show == True and actual_time == 3:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        elif i == 4 and actual_show == True and actual_time == 3:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        elif i == 5 and actual_show == True and actual_time == 1:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        else:
            print(f"✗ Test {i}: FAILED - Got ({actual_show}, {actual_time})")

    print(f"\n{success_count}/5 tests passed")

    if success_count == 5:
        print("🎉 All tests passed! Notification fix is working correctly.")
        print("✅ No more unwanted notifications for times not in your settings!")
    else:
        print("❌ Some tests failed. Please review the implementation.")

    root.destroy()

if __name__ == "__main__":
    test_notifications_fix()
