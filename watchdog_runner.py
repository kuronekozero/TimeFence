# watchdog_runner.py
import sys, signal, time
from watchdog import WatchdogService


def _sig_handler(signum, frame):
    # This function ensures the service exits gracefully
    sys.exit(0)


if __name__ == '__main__':
    # Set up signal handlers to allow the service to be stopped
    signal.signal(signal.SIGINT, _sig_handler)
    signal.signal(signal.SIGTERM, _sig_handler)

    # Initialize and start the watchdog service
    svc = WatchdogService()
    if svc.start():
        try:
            # Keep the process alive while the service is running
            while svc.is_running():
                time.sleep(1)
        finally:
            # Ensure the service is stopped on exit
            svc.stop()
    else:
        # Exit with an error code if the service fails to start
        sys.exit(1)