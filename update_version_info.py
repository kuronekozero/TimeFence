#!/usr/bin/env python3
"""
Utility script to update version_info.txt with current version from version.py
Run this script whenever you update the version in version.py

Author: Timofei Popov
Email: prometheus.tim123@gmail.com
"""

import os
import sys
from version import __version__, __app_name__, __author__, __description__, __copyright__

def update_version_info():
    """Update the version_info.txt file with current version information."""
    
    # Parse version into 4-part tuple
    version_parts = __version__.split('.')
    while len(version_parts) < 4:
        version_parts.append('0')
    
    version_tuple = ', '.join(version_parts[:4])
    
    version_info_content = f'''# UTF-8
#
# For more details about fixed file info 'ffi' see:
# http://msdn.microsoft.com/en-us/library/ms646997.aspx
VSVersionInfo(
  ffi=FixedFileInfo(
    # filevers and prodvers should be always a tuple with four items: (1, 2, 3, 4)
    # Set not needed items to zero 0.
    filevers=({version_tuple}),
    prodvers=({version_tuple}),
    # Contains a bitmask that specifies the valid bits 'flags'r
    mask=0x3f,
    # Contains a bitmask that specifies the Boolean attributes of the file.
    flags=0x0,
    # The operating system for which this file was designed.
    # 0x4 - NT and there is no need to change it.
    OS=0x4,
    # The general type of file.
    # 0x1 - the file is an application.
    fileType=0x1,
    # The function of the file.
    # 0x0 - the function is not defined for this fileType
    subtype=0x0,
    # Creation date and time stamp.
    date=(0, 0)
    ),
  kids=[
    StringFileInfo(
      [
      StringTable(
        u'040904B0',
        [StringStruct(u'CompanyName', u'{__author__}'),
        StringStruct(u'FileDescription', u'{__description__}'),
        StringStruct(u'FileVersion', u'{__version__}.0'),
        StringStruct(u'InternalName', u'ActivityBlocker'),
        StringStruct(u'LegalCopyright', u'{__copyright__}'),
        StringStruct(u'OriginalFilename', u'ActivityBlocker.exe'),
        StringStruct(u'ProductName', u'{__app_name__}'),
        StringStruct(u'ProductVersion', u'{__version__}')])
      ]), 
    VarFileInfo([VarStruct(u'Translation', [1033, 1200])])
  ]
)'''
    
    # Write the updated version info
    with open('version_info.txt', 'w', encoding='utf-8') as f:
        f.write(version_info_content)
    
    print(f"Updated version_info.txt with version {__version__}")
    return True

def main():
    """Main function to run the version update."""
    try:
        if update_version_info():
            print("Version info updated successfully!")
            return 0
        else:
            print("Failed to update version info")
            return 1
    except Exception as e:
        print(f"Error updating version info: {e}")
        return 1

if __name__ == "__main__":
    sys.exit(main())
