#!/usr/bin/env python3
"""
Test script for the notification system fixes.
"""
import tkinter as tk
from notifications import NotificationManager

def test_notifications():
    """Test the notification logic to verify fixes work correctly."""

    # Create a simple test
    root = tk.Tk()
    root.withdraw()
    manager = NotificationManager(root)

    print("=== Testing Notification System Fixes ===\n")

    # Test case 1: Timer is 10 minutes, notifications set to [15, 5, 1]
    # Should NOT show 15-minute notification immediately (past time fix)
    manager.update_settings(True, [15, 5, 1], True)
    result = manager.should_show_notification('test_app.exe', 10.0)
    print(f'Test 1 - Timer: 10min, Notifications: [15,5,1]')
    print(f'         -> Should show: {result[0]}, Time: {result[1]} (should be False, None)')
    print(f'         Expected: False because 15min notification time has already passed\n')

    # Test case 2: Timer is 3 minutes, should show 5-minute notification
    result2 = manager.should_show_notification('test_app2.exe', 3.0)
    print(f'Test 2 - Timer: 3min, Notifications: [15,5,1]')
    print(f'         -> Should show: {result2[0]}, Time: {result2[1]} (should be True, 5)')
    print(f'         Expected: True because we\'re approaching the 5min threshold\n')

    # Actually show the notification to trigger cooldown
    if result2[0]:
        manager.show_notification('test_app2.exe', 3.0, result2[1])

    # Test case 3: Same app again immediately (should be blocked by cooldown)
    result3 = manager.should_show_notification('test_app2.exe', 3.0)
    print(f'Test 3 - Same app immediate retry')
    print(f'         -> Should show: {result3[0]}, Time: {result3[1]} (should be False, None)')
    print(f'         Expected: False due to cooldown period\n')

    # Test case 4: Timer is 0.5 minutes, should show 1-minute notification
    result4 = manager.should_show_notification('test_app3.exe', 0.5)
    print(f'Test 4 - Timer: 0.5min, Notifications: [15,5,1]')
    print(f'         -> Should show: {result4[0]}, Time: {result4[1]} (should be True, 1)')
    print(f'         Expected: True because we\'re approaching the 1min threshold\n')

    # Test case 5: Timer is already blocked (negative time)
    result5 = manager.should_show_notification('test_app4.exe', -1.0)
    print(f'Test 5 - Timer: -1min (already blocked), Notifications: [15,5,1]')
    print(f'         -> Should show: {result5[0]}, Time: {result5[1]} (should be False, None)')
    print(f'         Expected: False because timer has already expired\n')

    print("=== Test Results ===")
    expected_results = [
        (result[0], result[1]),      # Test 1: (False, None)
        (result2[0], result2[1]),    # Test 2: (True, 5)
        (result3[0], result3[1]),    # Test 3: (False, None)
        (result4[0], result4[1]),    # Test 4: (True, 1)
        (result5[0], result5[1]),    # Test 5: (False, None)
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
        elif i == 4 and actual_show == True and actual_time == 1:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        elif i == 5 and actual_show == False and actual_time == None:
            print(f"✓ Test {i}: PASSED")
            success_count += 1
        else:
            print(f"✗ Test {i}: FAILED - Got ({actual_show}, {actual_time})")

    print(f"\n{success_count}/5 tests passed")

    if success_count == 5:
        print("🎉 All tests passed! Notification fixes are working correctly.")
    else:
        print("❌ Some tests failed. Please review the implementation.")

    root.destroy()

if __name__ == "__main__":
    test_notifications()
