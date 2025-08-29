# FILE: resource_utils.py
"""
Resource path utilities for PyInstaller compatibility.
This module provides functions to locate bundled resources correctly
both during development and when compiled to .exe.

Author: Timofei Popov
Email: prometheus.tim123@gmail.com
"""

import os
import sys


def get_resource_path(relative_path):
    """
    Get absolute path to resource, works for dev and for PyInstaller.
    
    When running as a Python script, resources are relative to the script directory.
    When running as a PyInstaller executable, resources are in the temporary directory.
    
    Args:
        relative_path (str): Path relative to the application root
        
    Returns:
        str: Absolute path to the resource
        
    Example:
        # Get path to language file
        lang_path = get_resource_path('languages/en.json')
        
        # Get path to sound file
        sound_path = get_resource_path('sounds/notification_sound.mp3')
    """
    try:
        # PyInstaller creates a temp folder and stores path in _MEIPASS
        base_path = sys._MEIPASS
        print(f"[ResourceUtils] Running as compiled executable, base path: {base_path}")
    except AttributeError:
        # Running as Python script
        base_path = os.path.dirname(os.path.abspath(__file__))
        print(f"[ResourceUtils] Running as Python script, base path: {base_path}")
    
    full_path = os.path.join(base_path, relative_path)
    print(f"[ResourceUtils] Resource path: {relative_path} -> {full_path}")
    
    return full_path


def get_languages_path():
    """Get the path to the languages directory."""
    return get_resource_path('languages')


def get_sounds_path():
    """Get the path to the sounds directory."""
    return get_resource_path('sounds')


def get_logo_path():
    """Get the path to the logo directory."""
    return get_resource_path('logo')


def get_language_file(language_code):
    """
    Get the full path to a specific language file.
    
    Args:
        language_code (str): Language code (e.g., 'en', 'es', 'fr')
        
    Returns:
        str: Full path to the language file
    """
    return get_resource_path(f'languages/{language_code}.json')


def get_sound_file(sound_filename):
    """
    Get the full path to a specific sound file.
    
    Args:
        sound_filename (str): Name of the sound file
        
    Returns:
        str: Full path to the sound file
    """
    return get_resource_path(f'sounds/{sound_filename}')


def get_logo_file(logo_filename):
    """
    Get the full path to a specific logo file.
    
    Args:
        logo_filename (str): Name of the logo file
        
    Returns:
        str: Full path to the logo file
    """
    return get_resource_path(f'logo/{logo_filename}')


def resource_exists(relative_path):
    """
    Check if a resource file exists.
    
    Args:
        relative_path (str): Path relative to the application root
        
    Returns:
        bool: True if the resource exists, False otherwise
    """
    full_path = get_resource_path(relative_path)
    exists = os.path.exists(full_path)
    print(f"[ResourceUtils] Resource exists check: {relative_path} -> {exists}")
    return exists


# Debug function to list all available resources
def list_available_resources():
    """
    List all available resources in the application.
    Useful for debugging resource loading issues.
    """
    try:
        base_path = sys._MEIPASS
        print("[ResourceUtils] Compiled executable - listing bundled resources:")
    except AttributeError:
        base_path = os.path.dirname(os.path.abspath(__file__))
        print("[ResourceUtils] Development mode - listing project resources:")
    
    print(f"Base path: {base_path}")
    
    # List languages
    languages_dir = os.path.join(base_path, 'languages')
    if os.path.exists(languages_dir):
        print("Languages:")
        for file in os.listdir(languages_dir):
            print(f"  - {file}")
    
    # List sounds
    sounds_dir = os.path.join(base_path, 'sounds')
    if os.path.exists(sounds_dir):
        print("Sounds:")
        for file in os.listdir(sounds_dir):
            print(f"  - {file}")
    
    # List logos
    logo_dir = os.path.join(base_path, 'logo')
    if os.path.exists(logo_dir):
        print("Logos:")
        for file in os.listdir(logo_dir):
            print(f"  - {file}")


if __name__ == "__main__":
    # Test the resource utilities
    print("Testing resource utilities...")
    list_available_resources()
    
    # Test some paths
    print("\nTesting specific paths:")
    print(f"English language file: {get_language_file('en')}")
    print(f"Notification sound: {get_sound_file('notification_sound.mp3')}")
    print(f"Logo icon: {get_logo_file('logo_icon.ico')}")
