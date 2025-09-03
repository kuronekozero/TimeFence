"""
Watchdog Service for Activity Blocker

This module implements a watchdog service that monitors the main Activity Blocker
application and automatically relaunches it if it gets closed. This prevents users
from bypassing timers and schedules by simply closing the application.

The watchdog runs as a separate process and can be controlled through the settings.
"""

import os
import sys
import time
import subprocess
import psutil
import threading
import json
import signal
from pathlib import Path


def _get_appdata_dir() -> Path:
    """Return a writable app data directory for storing watchdog artifacts."""
    # Prefer LOCALAPPDATA on Windows; fall back to APPDATA; else use user home
    base = os.getenv('LOCALAPPDATA') or os.getenv('APPDATA')
    if base:
        app_dir = Path(base) / "ActivityBlocker"
    else:
        app_dir = Path.home() / ".activity_blocker"
    try:
        app_dir.mkdir(parents=True, exist_ok=True)
    except Exception:
        # As a last resort, use current working directory
        app_dir = Path.cwd()
    return app_dir


class WatchdogService:
    """
    A service that monitors the Activity Blocker application and relaunches it
    if it gets closed unexpectedly.
    """
    
    def __init__(self):
        self.running = False
        self.monitor_thread = None
        self.target_script = None
        self.target_process = None
        self.relaunch_delay = 6  # seconds to wait before relaunching
        self.check_interval = 1  # seconds between process checks
        self.max_relaunch_attempts = 5  # maximum consecutive relaunch attempts
        self.relaunch_count = 0
        self.last_relaunch_time = 0
        self.relaunch_reset_interval = 60  # reset relaunch count after this many seconds
        
        # Frozen detection
        self.is_frozen = bool(getattr(sys, 'frozen', False))

        # Set up paths (use writable AppData dir to work under PyInstaller)
        self.base_dir = Path(__file__).parent
        self.state_dir = _get_appdata_dir()
        self.pid_file = self.state_dir / "watchdog.pid"
        self.log_file = self.state_dir / "watchdog.log"
        
        # Find the main script to monitor
        self._find_target_script()
        
    def _find_target_script(self):
        """Find how to launch/recognize the main app, respecting frozen mode."""
        if self.is_frozen:
            exe_path = Path(sys.executable)
            # If we are the dedicated watchdog runner, find the main app exe
            if 'watchdog' in exe_path.name.lower():
                main_app_name = "ActivityBlocker.exe"
                main_app_path = exe_path.parent / main_app_name
                if main_app_path.exists():
                    self.target_script = str(main_app_path)
                    self.log(f"Watchdog runner has set target to: {self.target_script}")
                    return
                else:
                    self.log(f"ERROR: Watchdog runner could not find '{main_app_name}' in {exe_path.parent}")
                    self.target_script = None
                    return

            # Fallback for main app running as service (less reliable)
            self.target_script = str(exe_path)
            self.log(f"Watchdog is running in fallback mode, monitoring self: {self.target_script}")
            return

        # Dev mode: locate a likely main script file to run with Python
        possible_names = ["UI.py", "main.py", "app.py"]
        for name in possible_names:
            script_path = self.base_dir / name
            if script_path.exists():
                self.target_script = str(script_path)
                break
        if not self.target_script:
            self.log("ERROR: Could not find main application script")
            
    def log(self, message):
        """Log a message with timestamp."""
        timestamp = time.strftime("%Y-%m-%d %H:%M:%S")
        log_entry = f"[{timestamp}] {message}\n"
        
        try:
            with open(self.log_file, "a", encoding="utf-8") as f:
                f.write(log_entry)
        except Exception as e:
            print(f"Failed to write to log: {e}")
        
        # Also print to console for debugging
        print(log_entry.strip())
    
    def _is_target_running(self):
        """Check if the target application is currently running."""
        if not self.target_script:
            return False # Error should have been logged in _find_target_script
            
        try:
            current_pid = os.getpid()
            for process in psutil.process_iter(['pid', 'name', 'exe', 'cmdline']):
                try:
                    exe_path = process.info.get('exe') or ''
                    if not exe_path:
                        continue
                    
                    if self.is_frozen:
                        # Use normcase for case-insensitive path comparison on Windows
                        if os.path.normcase(exe_path) == os.path.normcase(self.target_script):
                            # Exclude the watchdog service process itself
                            if process.info.get('pid') == current_pid:
                                continue
                            
                            # Exclude other watchdog service instances if main app runs as service
                            cmdline = process.info.get('cmdline') or []
                            if any('--watchdog-service' in (arg or '') for arg in cmdline):
                                continue
                            
                            self.target_process = process.info['pid']
                            return True
                    else: # Dev mode
                        if (('python' in (process.info['name'] or '').lower()) and 
                            any(self.target_script in (cmd or '') for cmd in (process.info['cmdline'] or []))):
                            self.target_process = process.info['pid']
                            return True

                except (psutil.NoSuchProcess, psutil.AccessDenied):
                    continue
            
            # This is a key debug line. If this appears, the watchdog is correctly noting the app is closed.
            self.log(f"Target '{self.target_script}' was not found in running processes.")
            
        except Exception as e:
            self.log(f"Error checking if target is running: {e}")
            
        return False
    
    def _launch_target(self):
        """Launch the target application in tray mode."""
        if not self.target_script:
            self.log("ERROR: No target script found to launch")
            return False
            
        try:
            # Check relaunch rate limiting
            current_time = time.time()
            if current_time - self.last_relaunch_time > self.relaunch_reset_interval:
                self.relaunch_count = 0
                
            if self.relaunch_count >= self.max_relaunch_attempts:
                self.log(f"ERROR: Maximum relaunch attempts ({self.max_relaunch_attempts}) reached. Stopping watchdog.")
                # Avoid calling stop() from monitor thread to prevent join on current thread
                self.running = False
                return False
            
            # Launch the application with tray mode flag
            if self.is_frozen:
                # Launch the packaged executable directly
                cmd = [self.target_script, "--start-in-tray"]
            else:
                # Launch via Python interpreter
                cmd = [sys.executable, self.target_script, "--start-in-tray"]
            
            self.log(f"Launching target application: {' '.join(cmd)}")
            
            # Use DETACHED_PROCESS on Windows to prevent the child from being killed when parent exits
            creation_flags = 0
            if os.name == 'nt':  # Windows
                creation_flags = subprocess.DETACHED_PROCESS | subprocess.CREATE_NEW_PROCESS_GROUP
            
            # Ensure the child does not inherit PyInstaller temp path env
            child_env = os.environ.copy()
            child_env.pop('_MEIPASS2', None)
            # Remove Python-related env that might confuse bootloader
            for key in list(child_env.keys()):
                if key.startswith('PYTHON') or key.startswith('PYI'):
                    child_env.pop(key, None)

            # Use a stable working directory
            launch_cwd = Path(sys.executable).parent if self.is_frozen else self.base_dir

            process = subprocess.Popen(
                cmd,
                creationflags=creation_flags,
                stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL,
                stdin=subprocess.DEVNULL,
                close_fds=True,
                cwd=str(launch_cwd),
                env=child_env
            )
            
            self.relaunch_count += 1
            self.last_relaunch_time = current_time
            
            self.log(f"Target application launched with PID: {process.pid}")
            return True
            
        except Exception as e:
            self.log(f"ERROR: Failed to launch target application: {e}")
            return False
    
    def _monitor_loop(self):
        """Main monitoring loop that runs in a separate thread."""
        self.log("Watchdog monitoring started")
        
        while self.running:
            try:
                if not self._is_target_running():
                    self.log("Target application not running, attempting relaunch...")
                    
                    # Wait a bit before relaunching to avoid rapid restarts
                    time.sleep(self.relaunch_delay)
                    
                    # Check again after delay (maybe it was just restarting)
                    if not self._is_target_running() and self.running:
                        if self._launch_target():
                            self.log("Target application relaunched successfully")
                        else:
                            self.log("Failed to relaunch target application")
                            break
                            
                time.sleep(self.check_interval)
                
            except Exception as e:
                self.log(f"ERROR in monitor loop: {e}")
                time.sleep(self.check_interval)
        
        self.log("Watchdog monitoring stopped")
    
    def start(self):
        """Start the watchdog service."""
        if self.running:
            self.log("Watchdog is already running")
            return True
            
        if not self.target_script:
            self.log("ERROR: Cannot start watchdog - no target script found")
            return False
        
        try:
            # Write PID file
            with open(self.pid_file, 'w') as f:
                f.write(str(os.getpid()))
            
            self.running = True
            self.relaunch_count = 0
            
            # Start monitoring thread
            self.monitor_thread = threading.Thread(target=self._monitor_loop, daemon=True)
            self.monitor_thread.start()
            
            self.log("Watchdog service started successfully")
            return True
            
        except Exception as e:
            self.log(f"ERROR: Failed to start watchdog service: {e}")
            self.running = False
            return False
    
    def stop(self):
        """Stop the watchdog service."""
        self.log("Stopping watchdog service...")
        self.running = False
        
        if self.monitor_thread and self.monitor_thread.is_alive() and threading.current_thread() is not self.monitor_thread:
            self.monitor_thread.join(timeout=5)
        
        # Remove PID file
        try:
            if self.pid_file.exists():
                self.pid_file.unlink()
        except Exception as e:
            self.log(f"Warning: Could not remove PID file: {e}")
        
        self.log("Watchdog service stopped")
    
    def is_running(self):
        """Check if the watchdog service is currently running."""
        return self.running and self.monitor_thread and self.monitor_thread.is_alive()


class WatchdogManager:
    """
    Manager class for controlling the watchdog service from the main application.
    """
    
    def __init__(self):
        self.base_dir = Path(__file__).parent
        self.state_dir = _get_appdata_dir()
        self.pid_file = self.state_dir / "watchdog.pid"
        self.watchdog_process = None
    
    def start_watchdog(self):
        """Start the watchdog service as a separate process."""
        try:
            if self.is_watchdog_running():
                print("Watchdog is already running")
                return True
            
            # Launch watchdog as a separate process
            is_frozen = bool(getattr(sys, 'frozen', False))
            if is_frozen:
                # Prefer launching a dedicated watchdog runner executable to avoid bootloader recursion
                exe_dir = Path(sys.executable).parent
                candidates = [
                    exe_dir / "ActivityBlockerWatchdog.exe",
                    exe_dir / (Path(sys.executable).stem + "Watchdog.exe"),
                ]
                watchdog_exe = None
                for c in candidates:
                    if c.exists():
                        watchdog_exe = c
                        break
                if watchdog_exe is None:
                    # Fall back to same executable with service flag (less reliable in some environments)
                    cmd = [sys.executable, "--watchdog-service"]
                else:
                    cmd = [str(watchdog_exe)]
            else:
                cmd = [sys.executable, __file__, "--service"]
            
            # Use DETACHED_PROCESS on Windows to prevent the child from being killed when parent exits
            creation_flags = 0
            if os.name == 'nt':  # Windows
                creation_flags = subprocess.DETACHED_PROCESS | subprocess.CREATE_NEW_PROCESS_GROUP
            
            # Ensure the child does not inherit PyInstaller temp path env
            child_env = os.environ.copy()
            child_env.pop('_MEIPASS2', None)
            for key in list(child_env.keys()):
                if key.startswith('PYTHON') or key.startswith('PYI'):
                    child_env.pop(key, None)

            # Use a stable working directory
            launch_cwd = Path(sys.executable).parent if is_frozen else self.base_dir

            self.watchdog_process = subprocess.Popen(
                cmd,
                creationflags=creation_flags,
                stdout=subprocess.DEVNULL,
                stderr=subprocess.DEVNULL,
                stdin=subprocess.DEVNULL,
                close_fds=True,
                cwd=str(launch_cwd),
                env=child_env
            )
            
            # Wait a moment and check if it started successfully
            time.sleep(1)
            if self.is_watchdog_running():
                print(f"Watchdog service started with PID: {self.watchdog_process.pid}")
                return True
            else:
                print("Failed to start watchdog service")
                return False
                
        except Exception as e:
            print(f"Error starting watchdog: {e}")
            return False
    
    def stop_watchdog(self):
        """Stop the watchdog service."""
        try:
            if not self.is_watchdog_running():
                print("Watchdog is not running")
                return True
            
            # Try to get the PID from file
            watchdog_pid = self._get_watchdog_pid()
            if watchdog_pid:
                try:
                    if os.name == 'nt':  # Windows
                        os.kill(watchdog_pid, signal.SIGTERM)
                    else:  # Unix-like
                        os.kill(watchdog_pid, signal.SIGTERM)
                    
                    # Wait for process to exit
                    for _ in range(10):  # Wait up to 10 seconds
                        if not self.is_watchdog_running():
                            break
                        time.sleep(1)
                    
                    if self.is_watchdog_running():
                        # Force kill if it didn't exit gracefully
                        os.kill(watchdog_pid, signal.SIGKILL)
                    
                    print("Watchdog service stopped")
                    return True
                    
                except ProcessLookupError:
                    # Process already dead
                    self._cleanup_pid_file()
                    return True
                except Exception as e:
                    print(f"Error stopping watchdog: {e}")
                    return False
            else:
                print("Could not find watchdog PID")
                return False
                
        except Exception as e:
            print(f"Error stopping watchdog: {e}")
            return False
    
    def is_watchdog_running(self):
        """Check if the watchdog service is currently running."""
        try:
            watchdog_pid = self._get_watchdog_pid()
            if watchdog_pid:
                try:
                    # Check if process exists and is alive
                    process = psutil.Process(watchdog_pid)
                    return process.is_running()
                except psutil.NoSuchProcess:
                    self._cleanup_pid_file()
                    return False
            return False
        except Exception:
            return False
    
    def _get_watchdog_pid(self):
        """Get the PID of the watchdog service from the PID file."""
        try:
            if self.pid_file.exists():
                with open(self.pid_file, 'r') as f:
                    return int(f.read().strip())
        except Exception:
            pass
        return None
    
    def _cleanup_pid_file(self):
        """Remove stale PID file."""
        try:
            if self.pid_file.exists():
                self.pid_file.unlink()
        except Exception:
            pass


def signal_handler(signum, frame):
    """Handle shutdown signals gracefully."""
    print("Received shutdown signal, stopping watchdog...")
    if 'watchdog_service' in globals():
        watchdog_service.stop()
    sys.exit(0)


if __name__ == "__main__":
    # Set up signal handlers for graceful shutdown
    signal.signal(signal.SIGINT, signal_handler)
    signal.signal(signal.SIGTERM, signal_handler)
    
    # Check if we should run as a service
    if len(sys.argv) > 1 and sys.argv[1] == "--service":
        print("Starting watchdog service...")
        watchdog_service = WatchdogService()
        
        try:
            if watchdog_service.start():
                # Keep the main thread alive
                while watchdog_service.is_running():
                    time.sleep(1)
            else:
                print("Failed to start watchdog service")
                sys.exit(1)
        except KeyboardInterrupt:
            print("Interrupted, stopping watchdog...")
        finally:
            watchdog_service.stop()
    else:
        # Interactive mode for testing
        print("Watchdog Service Manager")
        print("This script should be run with --service flag for normal operation")
        
        manager = WatchdogManager()
        
        while True:
            print("\n1. Start watchdog")
            print("2. Stop watchdog")
            print("3. Check status")
            print("4. Exit")
            
            choice = input("Enter choice: ").strip()
            
            if choice == "1":
                manager.start_watchdog()
            elif choice == "2":
                manager.stop_watchdog()
            elif choice == "3":
                status = "Running" if manager.is_watchdog_running() else "Not running"
                print(f"Watchdog status: {status}")
            elif choice == "4":
                break
            else:
                print("Invalid choice")
