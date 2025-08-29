# -*- mode: python ; coding: utf-8 -*-

"""
PyInstaller spec file for Activity Blocker
This file configures how PyInstaller builds the executable.

Author: Timofei Popov
Email: prometheus.tim123@gmail.com
"""

block_cipher = None

a = Analysis(
    ['UI.py'],  # Main entry point
    pathex=[],
    binaries=[],
    datas=[
        # Include all resource directories
        ('languages/*.json', 'languages'),  # Language files
        ('sounds/*.mp3', 'sounds'),          # Sound files
        ('logo/*.ico', 'logo'),              # Icon files
        ('logo/*.png', 'logo'),              # PNG images
    ],
    hiddenimports=[
        # Ensure all required modules are included
        'PIL._tkinter_finder',
        'pkg_resources.py2_warn',
        'customtkinter',
        'tkinter',
        'tkinter.ttk',
        'tkinter.messagebox',
        'tkinter.filedialog',
        'pygame',
        'playsound',
        'psutil',
        'pywin32',
        'pynput',
        'cryptography',
        'pystray',
        'requests',
        'win32gui',
        'win32process',
        'winreg',
        'resource_utils',  # Our resource utility module
        'error_logging',   # Our error logging module
    ],
    hookspath=[],
    hooksconfig={},
    runtime_hooks=[],
    excludes=[
        # Exclude unnecessary modules to reduce file size
        'matplotlib',
        'numpy',
        'scipy',
        'pandas',
        'jupyter',
        'IPython',
        'sphinx',
    ],
    win_no_prefer_redirects=False,
    win_private_assemblies=False,
    cipher=block_cipher,
    noarchive=False,
)

pyd = PYZ(a.pure, a.zipped_data, cipher=block_cipher)

exe = EXE(
    pyd,
    a.scripts,
    a.binaries,
    a.zipfiles,
    a.datas,
    [],
    name='ActivityBlocker',
    debug=False,
    bootloader_ignore_signals=False,
    strip=False,
    upx=True,                           # Compress executable
    upx_exclude=[],
    runtime_tmpdir=None,
    console=False,                      # No console window
    disable_windowed_traceback=False,
    target_arch=None,
    coinstaller=False,
    icon='logo/logo_icon.ico',          # Application icon
    version='version_info.txt'          # Version information
)

# Optional: Create a directory distribution instead of single file
# Uncomment the lines below if you prefer a directory distribution
# (faster startup, but multiple files)

# coll = COLLECT(
#     exe,
#     a.binaries,
#     a.zipfiles,
#     a.datas,
#     strip=False,
#     upx=True,
#     upx_exclude=[],
#     name='ActivityBlocker'
# )
