"""Run on a built Mac corner app. Only signal processes we start here."""
import os
from pathlib import Path
import signal
import socket
import subprocess
import sys
import tempfile
import time

contents = Path(sys.argv[1]).resolve() / "Contents"
player = contents / "Helpers/Room.app/Contents/MacOS/Aphae"
save = tempfile.TemporaryDirectory(prefix="aphae-corner-")
isolated = ["--save-folder", save.name]


def child(parent, name):
    for _ in range(100):
        pid = subprocess.run(["pgrep", "-P", str(parent), "-x", name],
                             capture_output=True, text=True).stdout.strip()
        if pid:
            return int(pid)
        time.sleep(.1)
    raise RuntimeError(f"{name} did not launch")


def stopped(pid):
    for _ in range(100):
        try:
            os.kill(pid, 0)
        except ProcessLookupError:
            return
        time.sleep(.1)
    raise RuntimeError(f"{pid} still running")


for kill_panel in (False, True):
    with subprocess.Popen([contents / "MacOS/Corner", *isolated], stdout=subprocess.DEVNULL) as panel:
        try:
            watch = child(panel.pid, "Watch")
            room = child(watch, "Aphae")
            time.sleep(6)
            if kill_panel:
                os.kill(room, signal.SIGSTOP)  # Even a frozen renderer must disappear.
                panel.kill()
            else:
                os.kill(room, signal.SIGKILL)
            panel.wait(timeout=10)
            stopped(room)
            stopped(watch)
        finally:
            if panel.poll() is None:
                panel.kill()
    print("Launcher death" if kill_panel else "Renderer death", "passed")

# Force frame backpressure. Before reading, make sure the socket is full,
# then drain an entire frame, split a control over two writes and disconnect.
host, peer = socket.socketpair()
peer.setsockopt(socket.SOL_SOCKET, socket.SO_SNDBUF, 4096)
with host, peer, subprocess.Popen([player, "-batchmode", "-noaudio", "--corner",
                                   "-logFile", "/dev/null", *isolated], stdin=peer,
                                  stdout=subprocess.DEVNULL) as room:
    try:
        peer.close()
        host.settimeout(30)
        if not host.recv(1, socket.MSG_PEEK):
            raise RuntimeError("No frame")
        time.sleep(1)
        host.sendall(b"c")
        size = 256 + 640 * 400 * 4
        remaining = size
        while remaining:
            data = host.recv(remaining)
            if not data:
                raise RuntimeError("Incomplete frame")
            remaining -= len(data)
        time.sleep(.25)
        host.sendall(bytes([128, 128]))
        host.close()
        room.wait(timeout=10)
    finally:
        if room.poll() is None:
            room.kill()
print("Full frame socket and disconnect passed")
