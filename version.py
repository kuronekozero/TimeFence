# FILE: version.py
"""
Centralized version management for Activity Blocker
This module contains all version-related information for the application.
"""

# Application Version Information
__version__ = "1.0.0"
__version_info__ = (1, 0, 0)  # Tuple format for easy comparison

# Application Metadata
__app_name__ = "Activity Blocker"
__app_name_full__ = "Activity Blocker - Time Management Tool"
__author__ = "Timofei Popov"
__description__ = "Advanced application time management and blocking tool with scheduling capabilities"
__copyright__ = "© 2024 Timofei Popov"
__website__ = ""  # No website - local application
__support_email__ = "prometheus.tim123@gmail.com"

# Build Information (will be updated by build system)
__build_date__ = "2024-01-01"
__build_number__ = "1"

# Version Comparison Functions
def get_version():
    """Get the current version string."""
    return __version__

def get_version_info():
    """Get version as a tuple for comparison."""
    return __version_info__

def get_full_app_name():
    """Get the full application name with version."""
    return f"{__app_name__} v{__version__}"

def get_about_text():
    """Get formatted text for about dialog."""
    return f"""
{__app_name__} v{__version__}

{__description__}

{__copyright__}
    """.strip()

def compare_versions(version1, version2):
    """
    Compare two version strings.
    Returns: -1 if version1 < version2, 0 if equal, 1 if version1 > version2
    """
    def parse_version(v):
        return tuple(map(int, v.split('.')))
    
    v1 = parse_version(version1)
    v2 = parse_version(version2)
    
    if v1 < v2:
        return -1
    elif v1 > v2:
        return 1
    else:
        return 0

def is_newer_version(current, new):
    """Check if new version is newer than current version."""
    return compare_versions(current, new) < 0

# Steam Integration Constants (for future use)
STEAM_APP_ID = ""  # Will be filled when you get your Steam App ID
STEAM_DEPOT_ID = ""  # Will be filled when setting up Steam

# Update Configuration (currently no auto-update - manual updates via Steam)
# Note: This is a local application with no server infrastructure
UPDATE_CHECK_ENABLED = False  # No auto-update system
UPDATE_SERVER_URL = ""  # No update server - Steam handles updates

# File Version Information (for Windows executable properties)
FILE_VERSION = __version__ + ".0"  # Windows expects 4-part version
PRODUCT_VERSION = __version__
