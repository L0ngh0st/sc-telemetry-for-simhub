"""Records a flight: every frame the bridge sends, with its time, to a compressed file the demo can replay.

One file per recording, in Documents/SC Telemetry recordings, named flight-<date>-<time>.jsonl.gz.
Each line is one frame: {"t": seconds since the recording started, "frame": the JSON sent to SimHub}.
What says who the player is, where, and how rich is left out, in case a file leaves the computer. We do not ask for the files: see
agents/release-and-licences.md.
"""
import copy
import ctypes
import datetime
import gzip
import json
import os
import threading
import time

# Left out of every recording, because some testers attached it to public issues: the player's in-game name, the server
# they played on, their money, crime stat, location, quantum destination, tracked contract, and the game's clock (each line has its own
# time in "t"). A replay therefore shows no contract and no destination on the HUD.
LEFT_OUT = (
    ("actor", "state", "player_name"),
    ("actor", "state", "uec_balance"),
    ("actor", "state", "crime_stat"),
    ("actor", "state", "location"),
    ("actor", "state", "tracked_contract"),
    ("vehicle", "state", "quantum_travel", "destination"),
    ("game", "debug"),
    ("header", "game_time_unix_ms"),
)


def documents_folder():
    """The Documents folder Windows shows the player. It is not always <user>/Documents: it can be moved to
    another drive or to OneDrive. When Windows does not answer, the usual place is used."""
    try:
        # CSIDL_PERSONAL (5) is Documents; SHGFP_TYPE_CURRENT (0) asks where it is now. 260 is MAX_PATH.
        buffer = ctypes.create_unicode_buffer(260)
        if ctypes.windll.shell32.SHGetFolderPathW(None, 5, None, 0, buffer) == 0 and buffer.value:
            return buffer.value
    except (AttributeError, OSError):
        pass
    return os.path.join(os.path.expanduser("~"), "Documents")


def default_folder():
    return os.path.join(documents_folder(), "SC Telemetry recordings")


def scrub(frame):
    """A copy of the frame without the fields in LEFT_OUT. The frame itself is not changed."""
    clean = copy.deepcopy(frame)
    for path in LEFT_OUT:
        node = clean
        for key in path[:-1]:
            node = node.get(key) if isinstance(node, dict) else None
            if node is None:
                break
        if isinstance(node, dict):
            node.pop(path[-1], None)
    return clean


class Recorder:
    """Started and stopped from the window; written from the bridge's thread."""

    def __init__(self, folder=None, clock=time.monotonic):
        self.folder = folder or default_folder()
        self.clock = clock
        self.lock = threading.Lock()
        self.file = None
        self.path = None
        self.frames = 0
        self.started = 0.0
        # Why the last recording ended on its own (the disk is full, the folder went away), or None.
        self.error = None

    @property
    def recording(self):
        return self.file is not None

    def start(self):
        with self.lock:
            if self.file is not None:
                return self.path
            os.makedirs(self.folder, exist_ok=True)
            name = datetime.datetime.now().strftime("flight-%Y%m%d-%H%M%S.jsonl.gz")
            self.path = os.path.join(self.folder, name)
            self.file = gzip.open(self.path, "wt", encoding="utf-8")
            self.frames = 0
            self.started = self.clock()
            self.error = None
            return self.path

    def write(self, frame):
        with self.lock:
            if self.file is None:
                return
            line = {"t": round(self.clock() - self.started, 3), "frame": scrub(frame)}
            try:
                self.file.write(json.dumps(line, separators=(",", ":")) + "\n")
            except OSError as problem:
                # The bridge must keep sending to SimHub: give up the recording, not the frame.
                self.error = "Recording stopped: could not write %s (%s)." % (self.path, problem.strerror or problem)
                self._close()
                return
            self.frames += 1

    def take_error(self):
        """The error that ended the last recording, once: the next call returns None."""
        with self.lock:
            error, self.error = self.error, None
            return error

    def _close(self):
        """Forgets the file first, so a close that fails still leaves the recorder stopped. Under the lock."""
        file, self.file = self.file, None
        try:
            file.close()
        except OSError as problem:
            self.error = self.error or "Recording may be incomplete: could not close %s (%s)." % (
                self.path, problem.strerror or problem)

    def elapsed(self):
        return self.clock() - self.started if self.file is not None else 0.0

    def stop(self):
        """Closes the file. Returns (path, frames), or (None, 0) when not recording. Never raises:
        a close that fails is kept in error."""
        with self.lock:
            if self.file is None:
                return None, 0
            self._close()
            return self.path, self.frames


def read(path):
    """The frames of a recording, as (seconds, frame) pairs. For tests and tools."""
    with gzip.open(path, "rt", encoding="utf-8") as f:
        for line in f:
            if line.strip():
                item = json.loads(line)
                yield item["t"], item["frame"]
