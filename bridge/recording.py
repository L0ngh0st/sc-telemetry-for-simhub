"""Records a flight: every frame the bridge sends, with its time, to a compressed file the demo can replay.

One file per recording, in Documents/SC Telemetry recordings, named flight-<date>-<time>.jsonl.gz.
Each line is one frame: {"t": seconds since the recording started, "frame": the JSON sent to SimHub}.
Recordings are made to be shared by testers, so what names the player or their server is left out.
"""
import copy
import datetime
import gzip
import json
import os
import threading
import time

# Left out of every recording: the player's in-game name and the server they played on.
LEFT_OUT = (("actor", "state", "player_name"), ("game", "debug"))


def default_folder():
    return os.path.join(os.path.expanduser("~"), "Documents", "SC Telemetry recordings")


def scrub(frame):
    """A copy of the frame without what names the player or their server."""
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
            return self.path

    def write(self, frame):
        with self.lock:
            if self.file is None:
                return
            line = {"t": round(self.clock() - self.started, 3), "frame": scrub(frame)}
            self.file.write(json.dumps(line, separators=(",", ":")) + "\n")
            self.frames += 1

    def elapsed(self):
        return self.clock() - self.started if self.file is not None else 0.0

    def stop(self):
        """Closes the file. Returns (path, frames), or (None, 0) when not recording."""
        with self.lock:
            if self.file is None:
                return None, 0
            self.file.close()
            self.file = None
            return self.path, self.frames


def read(path):
    """The frames of a recording, as (seconds, frame) pairs. For tests and tools."""
    with gzip.open(path, "rt", encoding="utf-8") as f:
        for line in f:
            if line.strip():
                item = json.loads(line)
                yield item["t"], item["frame"]
