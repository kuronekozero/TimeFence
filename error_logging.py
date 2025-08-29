# FILE: error_logging.py
"""
Simple error logging utilities for Activity Blocker.
Provides basic crash logging for debugging purposes.
"""

import os
import datetime
import traceback
from version import get_version


def log_error(error_message, error_type="ERROR"):
    """
    Log an error to a simple text file for debugging.
    
    Args:
        error_message (str): The error message to log
        error_type (str): Type of error (ERROR, CRASH, WARNING, etc.)
    """
    try:
        # Create logs directory if it doesn't exist
        logs_dir = "logs"
        if not os.path.exists(logs_dir):
            os.makedirs(logs_dir)
        
        # Generate log filename with date
        today = datetime.datetime.now().strftime("%Y-%m-%d")
        log_file = os.path.join(logs_dir, f"activity_blocker_{today}.log")
        
        # Prepare log entry
        timestamp = datetime.datetime.now().strftime("%Y-%m-%d %H:%M:%S")
        version = get_version()
        
        log_entry = f"""
[{timestamp}] {error_type} - Activity Blocker v{version}
{error_message}
{'='*60}
"""
        
        # Write to log file
        with open(log_file, "a", encoding="utf-8") as f:
            f.write(log_entry)
            
        return log_file
        
    except Exception:
        # If logging fails, don't crash the application
        return None


def log_crash(exception):
    """
    Log a crash with full traceback information.
    
    Args:
        exception (Exception): The exception that caused the crash
        
    Returns:
        str: Path to the log file, or None if logging failed
    """
    try:
        # Get full traceback
        tb_str = traceback.format_exc()
        
        crash_message = f"""CRASH REPORT
Exception Type: {type(exception).__name__}
Exception Message: {str(exception)}

Full Traceback:
{tb_str}

System Information:
- Python Version: {os.sys.version}
- Platform: {os.name}
"""
        
        return log_error(crash_message, "CRASH")
        
    except Exception:
        return None


def cleanup_old_logs(days_to_keep=7):
    """
    Clean up log files older than specified days.
    
    Args:
        days_to_keep (int): Number of days of logs to keep
    """
    try:
        logs_dir = "logs"
        if not os.path.exists(logs_dir):
            return
        
        cutoff_date = datetime.datetime.now() - datetime.timedelta(days=days_to_keep)
        
        for filename in os.listdir(logs_dir):
            if filename.startswith("activity_blocker_") and filename.endswith(".log"):
                file_path = os.path.join(logs_dir, filename)
                file_date = datetime.datetime.fromtimestamp(os.path.getctime(file_path))
                
                if file_date < cutoff_date:
                    os.remove(file_path)
                    
    except Exception:
        # If cleanup fails, just continue
        pass


# Simple usage examples
if __name__ == "__main__":
    # Test the logging system
    print("Testing error logging system...")
    
    # Test simple error logging
    log_file = log_error("This is a test error message", "TEST")
    if log_file:
        print(f"Test error logged to: {log_file}")
    
    # Test crash logging
    try:
        raise ValueError("This is a test exception")
    except Exception as e:
        log_file = log_crash(e)
        if log_file:
            print(f"Test crash logged to: {log_file}")
    
    print("Error logging test complete.")
