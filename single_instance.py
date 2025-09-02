import os
import socket
import sys
import threading


DEFAULT_HOST = "127.0.0.1"
# Use a high, likely-free port but stable across runs; allow override via env
DEFAULT_PORT = int(os.environ.get("AW_BLOCKER_SINGLE_INSTANCE_PORT", "54673"))


class SingleInstanceServer:
    """
    Lightweight TCP activation server. First instance binds the port and listens.
    Subsequent launches connect and send an ACTIVATE command; server brings window to front.
    """

    def __init__(self, on_activate_callback, host: str = DEFAULT_HOST, port: int = DEFAULT_PORT):
        self.host = host
        self.port = port
        self.on_activate_callback = on_activate_callback
        self._server_socket = None
        self._thread = None
        self._stop_event = threading.Event()

    def start(self) -> bool:
        """Attempt to start the server. Returns True if this is the first instance."""
        try:
            server = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
            # Prevent TIME_WAIT from blocking quick restarts
            server.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            server.bind((self.host, self.port))
            server.listen(5)
            self._server_socket = server
        except OSError:
            # Port already in use -> another instance is running
            return False

        self._thread = threading.Thread(target=self._serve_forever, daemon=True)
        self._thread.start()
        return True

    def _serve_forever(self):
        while not self._stop_event.is_set():
            try:
                self._server_socket.settimeout(0.5)
                try:
                    client, _addr = self._server_socket.accept()
                except socket.timeout:
                    continue
                with client:
                    data = client.recv(1024)
                    command = (data or b"").decode(errors="ignore").strip().upper()
                    if command == "ACTIVATE":
                        try:
                            # Execute activation on the UI thread via callback
                            self.on_activate_callback()
                            client.sendall(b"OK")
                        except Exception:
                            # Avoid crashing the server on activation errors
                            client.sendall(b"ERR")
                    else:
                        client.sendall(b"UNKNOWN")
            except Exception:
                # Swallow unexpected errors to keep server alive
                continue

    def stop(self):
        self._stop_event.set()
        try:
            if self._server_socket:
                self._server_socket.close()
        except Exception:
            pass


def try_activate_existing_instance(host: str = DEFAULT_HOST, port: int = DEFAULT_PORT) -> bool:
    """
    Try to contact an existing instance and ask it to activate/focus.
    Returns True if an existing instance was found and activated; False otherwise.
    """
    try:
        s = socket.socket(socket.AF_INET, socket.SOCK_STREAM)
        s.settimeout(0.4)
        s.connect((host, port))
        s.sendall(b"ACTIVATE")
        try:
            s.settimeout(0.4)
            _ = s.recv(16)
        except Exception:
            pass
        s.close()
        return True
    except Exception:
        return False


