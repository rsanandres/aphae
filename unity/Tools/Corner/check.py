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
    for _ in range(220):  # Watch allows 15 full seconds to save.
        try:
            os.kill(pid, 0)
        except ProcessLookupError:
            return
        time.sleep(.1)
    raise RuntimeError(f"{pid} still running")


for failure in ("Renderer death", "Slow quit", "Launcher death"):
    with subprocess.Popen([contents / "MacOS/Corner", *isolated], stdout=subprocess.DEVNULL) as panel:
        try:
            watch = child(panel.pid, "Watch")
            room = child(watch, "Aphae")
            time.sleep(6)
            if failure == "Renderer death":
                os.kill(room, signal.SIGKILL)
            else:
                panel.kill()
            panel.wait(timeout=10)
            if failure != "Renderer death":
                # Stop only after the panel exits. Otherwise the orphaned
                # process group may get a hangup as well as a continue.
                os.kill(room, signal.SIGSTOP)
                if failure == "Slow quit":
                    time.sleep(7)
                    os.kill(room, signal.SIGCONT)
            stopped(room)
            stopped(watch)
            if failure == "Slow quit":
                path = Path(save.name) / "corner.save"
                if not path.stat().st_size or path.with_name("corner.save.new").exists():
                    raise RuntimeError("Slow quit did not finish its save")
        finally:
            if panel.poll() is None:
                panel.kill()
    print(failure, "passed")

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
        frame = bytearray()
        while len(frame) < size:
            data = host.recv(size - len(frame))
            if not data:
                raise RuntimeError("Incomplete frame")
            frame.extend(data)
        pixels = frame[256:]
        alpha = pixels[3::4]
        if any(alpha[:640] + alpha[-640:] + alpha[::640] + alpha[639::640]):
            raise RuntimeError("The island touches the edge of the frame")
        if alpha[200 * 640 + 240] != 255 or alpha.count(255) < 640 * 140:
            raise RuntimeError("Missing solid pool")
        if any(max(r, g, b) > a for r, g, b, a in zip(*(pixels[i::4] for i in range(4)))):
            raise RuntimeError("Expected premultiplied RGBA")
        time.sleep(.25)
        host.sendall(bytes([128, 128]))
        host.close()
        room.wait(timeout=10)
    finally:
        if room.poll() is None:
            room.kill()
print("Full frame socket and disconnect passed")
