"""bridge_app.py - the bridge in a small window: what SC-Telemetry-Bridge.exe opens.

Shows whether the passphrase works, the game is connected, telemetry arrives and SimHub listens.
The log opens on demand. Closing the window either stops the bridge or keeps it running in the tray,
as the player chooses. The bridge itself is sc_official_bridge.run(), in a background thread.

The passphrase is typed in the window, kept in Windows Credential Manager (passphrase_store.py) and
never shown, logged or written anywhere else. The window's own settings file holds only the close choice.
  python bridge/bridge_app.py            open the window (or the running bridge's window)
  python bridge/bridge_app.py --tray     start in the tray, as the SimHub plugin does
  python bridge/bridge_app.py --forget   remove the saved passphrase
"""
import json
import math
import os
import queue
import sys
import threading
import time
import tkinter as tk

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import passphrase_store  # noqa: E402
import recording  # noqa: E402
import sc_official_bridge as bridge  # noqa: E402

TITLE = "SC Telemetry bridge"

# The logo's colours (plugin/Logo.cs) and the HUD's dark panels.
PLATE, PANEL, LINE = "#0B1116", "#111A21", "#24313A"
TEAL, WHITE, MUTED = "#2EC4B6", "#F2F6F8", "#9AA8B0"
AMBER, RED, DIM = "#E5A50A", "#E5484D", "#5B6A73"

# What closing the window does. "ask" asks once, with a box to remember the answer.
CLOSE_ASK, CLOSE_TRAY, CLOSE_STOP = "ask", "tray", "stop"
CLOSE_LABELS = {
    CLOSE_ASK: "Ask me",
    CLOSE_TRAY: "Keep running in the tray",
    CLOSE_STOP: "Stop the bridge",
}
NO_DATA_AFTER = 2.0
# The name other programs use to find the running bridge. SC_BRIDGE_NAME changes it, so a test copy
# (or a second bridge on other ports) does not meet the player's own.
INSTANCE = "SCTelemetryForSimHubBridge" + os.environ.get("SC_BRIDGE_NAME", "")  # seconds without a frame before telemetry reads "No data"


def settings_path():
    base = os.environ.get("APPDATA") or os.path.expanduser("~")
    return os.path.join(base, "SC Telemetry for SimHub", "bridge-settings.json")


def load_settings(path=None):
    try:
        with open(path or settings_path(), encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError):
        data = {}
    if data.get("close") not in CLOSE_LABELS:
        data["close"] = CLOSE_ASK
    return data


def save_settings(data, path=None):
    path = path or settings_path()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump({"close": data.get("close", CLOSE_ASK)}, f)


class Status:
    """What the four lines say, worked out from the bridge's reports. No window needed, so it is tested."""

    def __init__(self, udp_port):
        self.udp_port = udp_port
        self.passphrase = "none"      # none | saved | given | accepted | refused
        self.game = "stopped"         # stopped | waiting | connected
        self.simhub = None            # None (unknown) | True | False
        self.ship = ""
        self.frame_times = []
        self.last_frame = None

    def report(self, name, value, now):
        if name == "passphrase":
            self.passphrase = value
        elif name == "game":
            self.game = value
            if value != "connected":
                self.frame_times = []
        elif name == "simhub":
            self.simhub = value
        elif name == "frame":
            self.ship = value
            self.last_frame = now
            self.frame_times.append(now)
            self.frame_times = [t for t in self.frame_times if now - t <= 1.0]

    def lines(self, now):
        """[(label, text, colour)] for passphrase, game, telemetry and SimHub."""
        p = {
            "none": ("Not set: paste it below", AMBER),
            "saved": ("Saved, waiting for the game", MUTED),
            "given": ("Set for this run", MUTED),
            "accepted": ("Accepted by the game", TEAL),
            "refused": ("Refused by the game: paste the current one", RED),
        }[self.passphrase]
        g = {
            "stopped": ("Stopped", DIM),
            "waiting": ("Waiting for the game", AMBER),
            "connected": ("Connected", TEAL),
        }[self.game]
        fresh = self.last_frame is not None and now - self.last_frame <= NO_DATA_AFTER
        if self.game != "connected":
            t = ("No data", DIM)
        elif not fresh:
            t = ("No data: in a menu or loading?", AMBER)
        else:
            rate = len([x for x in self.frame_times if now - x <= 1.0])
            t = ("%d per second%s" % (rate, " · " + self.ship if self.ship else ""), TEAL)
        if self.game != "connected" or self.simhub is None:
            s = ("Port %d" % self.udp_port, DIM)
        elif self.simhub:
            s = ("Sending to port %d" % self.udp_port, TEAL)
        else:
            s = ("Not listening: is SimHub running?", AMBER)
        return [("Passphrase",) + p, ("Game",) + g, ("Telemetry",) + t, ("SimHub",) + s]


def set_icon(window):
    """The logo on the title bar and taskbar."""
    ico = os.path.join(getattr(sys, "_MEIPASS", HERE), "SC-Telemetry-Bridge.ico")
    if os.path.exists(ico):
        try:
            window.iconbitmap(ico)
        except tk.TclError:
            pass


def draw_logo(canvas, size, x0=0, y0=0):
    """The plugin's logo (plugin/Logo.cs) on a Tk canvas: ring, teal spear, white star. Same shapes."""
    k = size / 224.0  # the mark sits in a 224-unit square starting at (8, -4)

    def p(x, y):
        return x0 + (x - 8) * k, y0 + (y + 4) * k

    cx, cy, r = 120, 111, 92
    width = max(2, round(9 * k))
    for start in (66.7, 257.6):  # right and left arcs, as in the SVG
        a = p(cx - r, cy - r) + p(cx + r, cy + r)
        canvas.create_arc(*a, start=start, extent=-144.3, style="arc", outline=TEAL, width=width)
    canvas.create_polygon(*p(120, 10), *p(135, 84), *p(105, 84), fill=TEAL, outline="")
    canvas.create_polygon(*p(46, 94), *p(194, 94), *p(138, 118), *p(120, 194), *p(102, 118), fill=WHITE, outline="")


class Tray:
    """The tray icon, shown only while the window is hidden. Needs pystray and Pillow."""

    def __init__(self, on_open, on_quit):
        self.on_open, self.on_quit = on_open, on_quit
        self.icon = None

    @staticmethod
    def available():
        try:
            import pystray  # noqa: F401
            from PIL import Image  # noqa: F401
            return True
        except ImportError:
            return False

    def show(self):
        import pystray
        from PIL import Image
        ico = os.path.join(getattr(sys, "_MEIPASS", HERE), "SC-Telemetry-Bridge.ico")
        image = Image.open(ico)
        menu = pystray.Menu(pystray.MenuItem("Open window", lambda: self.on_open(), default=True),
                            pystray.MenuItem("Stop the bridge", lambda: self.on_quit()))
        self.icon = pystray.Icon("sc-telemetry-bridge", image, TITLE + ": running", menu)
        self.icon.run_detached()

    def hide(self):
        if self.icon is not None:
            self.icon.stop()
            self.icon = None


class BridgeWindow:
    def __init__(self, root, store=passphrase_store, env=None, settings_file=None, runner=None,
                 start_hidden=False, signals=None):
        self.root = root
        self.store = store
        self.env = os.environ if env is None else env
        self.settings_file = settings_file
        self.settings = load_settings(settings_file)
        self.runner = runner or bridge.run
        self.grpc_port = int(self.env.get("SC_TELEMETRY_PORT", "2942"))
        self.udp_port = int(self.env.get("SC_BRIDGE_UDP_PORT", "61710"))
        self.hull_low = float(self.env.get("SC_HULL_LOW", bridge.HULL_LOW))
        self.status = Status(self.udp_port)
        self.events = queue.Queue()
        self.control = None
        self.worker = None
        self.passphrase_saved = False
        self.tray = Tray(lambda: self.events.put(("ui", "open")), lambda: self.events.put(("ui", "quit")))
        self.build()
        self.signals = signals
        self.recorder = recording.Recorder(self.env.get("SC_RECORDINGS_DIR") or None)
        self.timer = self.root.after(100, self.pump)
        self.start_or_ask()
        # Started by SimHub: run out of sight, unless the passphrase is needed or there is no tray.
        if start_hidden and not self.ask.winfo_manager() and Tray.available():
            self.root.withdraw()
            self.tray.show()

    # ---- layout ------------------------------------------------------------------------------
    def build(self):
        r = self.root
        r.title(TITLE)
        r.configure(bg=PLATE)
        r.resizable(False, True)
        r.protocol("WM_DELETE_WINDOW", self.on_close)
        dark_title_bar(r)
        set_icon(r)
        font = ("Segoe UI", 10)
        small = ("Segoe UI", 9)

        head = tk.Frame(r, bg=PANEL)
        head.pack(fill="x")
        logo = tk.Canvas(head, width=44, height=44, bg=PANEL, highlightthickness=0)
        draw_logo(logo, 44)
        logo.pack(side="left", padx=(12, 10), pady=10)
        words = tk.Frame(head, bg=PANEL)
        words.pack(side="left")
        tk.Label(words, text="SC Telemetry", font=("Segoe UI Semibold", 12), fg=WHITE, bg=PANEL).pack(anchor="w")
        tk.Label(words, text="Star Citizen to SimHub bridge", font=small, fg=MUTED, bg=PANEL).pack(anchor="w")
        tk.Frame(r, bg=LINE, height=1).pack(fill="x")

        body = tk.Frame(r, bg=PLATE, padx=14, pady=10)
        body.pack(fill="x")
        self.rows = []
        for i in range(4):
            dot = tk.Label(body, text="●", font=font, fg=DIM, bg=PLATE)
            name = tk.Label(body, text="", font=font, fg=WHITE, bg=PLATE, anchor="w", width=11)
            value = tk.Label(body, text="", font=font, fg=MUTED, bg=PLATE, anchor="w", width=36)
            dot.grid(row=i, column=0, sticky="w")
            name.grid(row=i, column=1, sticky="w", padx=(6, 0))
            value.grid(row=i, column=2, sticky="w")
            self.rows.append((dot, name, value))

        # Passphrase box: shown when there is none, when the game refuses it, or on request.
        self.ask = tk.Frame(r, bg=PANEL, padx=14, pady=10)
        self.ask_text = tk.Label(self.ask, font=small, fg=MUTED, bg=PANEL, justify="left", wraplength=440,
                                 text="Paste the Game Telemetry Passphrase from Star Citizen "
                                      "(Options > Comms, FOIP, VR & Head Tracking). It stays hidden.")
        self.ask_text.pack(anchor="w")
        line = tk.Frame(self.ask, bg=PANEL)
        line.pack(fill="x", pady=(6, 0))
        self.entry = tk.Entry(line, show="•", font=font, bg=PLATE, fg=WHITE, insertbackground=WHITE,
                              relief="flat", highlightthickness=1, highlightbackground=LINE, highlightcolor=TEAL)
        self.entry.pack(side="left", fill="x", expand=True, ipady=3)
        self.entry.bind("<Return>", lambda e: self.save_passphrase())
        self.button(line, "Save and connect", self.save_passphrase, accent=True).pack(side="left", padx=(8, 0))
        self.ask_error = tk.Label(self.ask, font=small, fg=RED, bg=PANEL, text="")
        self.ask_error.pack(anchor="w")

        bar = tk.Frame(r, bg=PLATE, padx=14)
        bar.pack(fill="x", pady=(0, 8))
        self.log_button = self.button(bar, "Show log", self.toggle_log, accent=True)
        self.log_button.pack(side="left")
        self.record_button = self.button(bar, "Record", self.toggle_record)
        self.record_button.pack(side="left", padx=(8, 0))
        self.button(bar, "Change passphrase", self.change_passphrase).pack(side="left", padx=(8, 0))

        self.saved_frame = tk.Frame(r, bg=PLATE, padx=14)
        self.saved_text = tk.Label(self.saved_frame, font=small, fg=MUTED, bg=PLATE, text="")
        self.saved_text.pack(side="left")
        opener = tk.Label(self.saved_frame, font=small, fg=TEAL, bg=PLATE, text="Open folder", cursor="hand2")
        opener.bind("<Button-1>", lambda e: self.open_recordings())
        opener.pack(side="left", padx=(8, 0))

        closing = tk.Frame(r, bg=PLATE, padx=14)
        closing.pack(fill="x", pady=(0, 10))
        tk.Label(closing, text="Closing the window:", font=small, fg=MUTED, bg=PLATE).pack(side="left")
        # A label, not a Menubutton: Windows draws Menubuttons light whatever colour they are given.
        self.close_button = tk.Label(closing, font=small, bg=PLATE, fg=WHITE, padx=8, pady=2,
                                     highlightthickness=1, highlightbackground=LINE, cursor="hand2")
        choices = tk.Menu(self.close_button, tearoff=False, font=small, bg=PANEL, fg=WHITE,
                          activebackground=LINE, activeforeground=WHITE)
        for key, label in CLOSE_LABELS.items():
            choices.add_command(label=label, command=lambda k=key: self.set_close_choice(k))
        self.close_button.bind("<Button-1>", lambda e: choices.tk_popup(
            self.close_button.winfo_rootx(), self.close_button.winfo_rooty() + self.close_button.winfo_height()))
        self.close_button.pack(side="left", padx=(4, 0))
        self.show_close_choice()

        self.log_frame = tk.Frame(r, bg=PLATE, padx=14)
        self.log = tk.Text(self.log_frame, height=10, width=60, font=("Consolas", 9), bg="#060A0D", fg=MUTED,
                           relief="flat", highlightthickness=1, highlightbackground=LINE, state="disabled", wrap="word")
        self.log.pack(fill="both", expand=True, pady=(0, 12))
        self.refresh()

    def button(self, parent, text, command, accent=False):
        colour = TEAL if accent else WHITE
        return tk.Button(parent, text=text, command=command, font=("Segoe UI", 9), fg=colour, bg=PLATE,
                         activeforeground=colour, activebackground=PANEL, relief="flat", bd=0, padx=10, pady=3,
                         highlightthickness=1, highlightbackground=TEAL if accent else LINE, cursor="hand2")

    # ---- the bridge --------------------------------------------------------------------------
    def start_or_ask(self):
        given = self.env.get("SC_TELEMETRY_PASSPHRASE", "").strip()
        if given:
            self.status.passphrase = "given"
            # Valid for this run only: a refusal must not touch the saved one.
            self.start(given, saved=False)
            return
        try:
            saved = self.store.read()
        except OSError:
            saved = None
        if saved:
            self.status.passphrase = "saved"
            self.start(saved)
        else:
            self.show_ask()

    def start(self, passphrase, saved=True):
        """saved: the passphrase is the one in Credential Manager, so a refusal deletes it."""
        self.hide_ask()
        self.passphrase_saved = saved
        self.control = bridge.Control()
        self.control.recorder = self.recorder  # writes only while recording
        control = self.control

        def work():
            code = 1
            try:
                code = self.runner(passphrase, self.grpc_port, self.udp_port, self.hull_low,
                                   log=lambda line: self.events.put(("log", line)),
                                   status=lambda name, value: self.events.put(("status", (name, value))),
                                   control=control)
            except Exception as problem:
                # Only the kind of error: its message could carry the passphrase.
                self.events.put(("log", "bridge: stopped by an unexpected error (%s)." % type(problem).__name__))
            finally:
                # Always said, so the window never shows a bridge that is no longer running.
                self.events.put(("ended", (control, code)))

        self.worker = threading.Thread(target=work, daemon=True)
        self.worker.start()

    def stop(self, wait=3.0):
        if self.control is not None:
            self.control.cancel()
        if self.worker is not None:
            self.worker.join(wait)
        self.control = self.worker = None
        self.status.report("game", "stopped", time.monotonic())

    # ---- passphrase --------------------------------------------------------------------------
    def show_ask(self, message=None):
        self.ask_error.configure(text=message or "")
        self.ask.pack(fill="x", after=self.rows[0][0].master)
        self.entry.delete(0, "end")
        self.entry.focus_set()

    def hide_ask(self):
        self.ask.pack_forget()

    def save_passphrase(self):
        passphrase = self.entry.get().strip()
        self.entry.delete(0, "end")
        if not passphrase:
            self.ask_error.configure(text="Paste the passphrase first.")
            return
        self.stop()
        try:
            self.store.write(passphrase)
            self.add_log("bridge: passphrase saved in Windows Credential Manager.")
        except OSError:
            self.add_log("bridge: could not save the passphrase; it is used for this run only.")
        self.status.passphrase = "saved"
        self.start(passphrase)

    def change_passphrase(self):
        self.show_ask()

    # ---- events from the bridge thread and the tray ---------------------------------------------
    def pump(self):
        now = time.monotonic()
        for signal in (self.signals.poll() if self.signals else []):
            self.events.put(("ui", "open" if signal == "show" else signal))
        while True:
            try:
                kind, value = self.events.get_nowait()
            except queue.Empty:
                break
            if kind == "log":
                self.add_log(value)
            elif kind == "status":
                self.status.report(value[0], value[1], now)
            elif kind == "ended":
                self.bridge_ended(value[0], value[1], now)
            elif kind == "ui" and value == "open":
                self.show_window()
            elif kind == "ui" and value == "quit":
                self.quit()
                return
        self.refresh(now)
        error = self.recorder.take_error()
        if error:
            # The recording ended on its own: say why once, and give the button back.
            self.add_log(error)
            self.show_recording()
        if self.recorder.recording:
            self.show_recording()
        self.timer = self.root.after(100, self.pump)

    def bridge_ended(self, control, code, now):
        """The bridge thread stopped. A late end from an older bridge is ignored."""
        if control is not self.control:
            return
        self.control = self.worker = None
        self.status.report("game", "stopped", now)
        if code == 2:
            if self.passphrase_saved:
                # Most likely Regenerate was clicked in the game: the saved one is useless now.
                try:
                    self.store.delete()
                except OSError:
                    pass
                message = "The game refused the saved passphrase. Copy the current one from the game."
            else:
                message = "The game refused the passphrase. Copy the current one from the game."
            self.status.passphrase = "refused"
            self.show_window()
            self.show_ask(message)

    def refresh(self, now=None):
        for (dot, name, val), (label, text, colour) in zip(self.rows, self.status.lines(now or time.monotonic())):
            dot.configure(fg=colour)
            name.configure(text=label)
            val.configure(text=text, fg=colour if colour in (RED, AMBER) else MUTED)

    def add_log(self, line):
        self.log.configure(state="normal")
        self.log.insert("end", time.strftime("%H:%M:%S ") + line.replace("bridge: ", "") + "\n")
        lines = int(self.log.index("end-1c").split(".")[0])
        if lines > 500:
            self.log.delete("1.0", "%d.0" % (lines - 500))
        self.log.see("end")
        self.log.configure(state="disabled")

    # ---- recording -----------------------------------------------------------------------------
    def toggle_record(self):
        if self.recorder.recording:
            path, frames = self.recorder.stop()
            error = self.recorder.take_error()
            if error:
                # Not announced as saved: the file may be incomplete.
                self.add_log(error)
                self.show_recording()
                return
            self.add_log("Recording saved: %d frames, %s" % (frames, path))
            self.saved_text.configure(text="Saved %s, %d frames." % (os.path.basename(path), frames))
            self.saved_frame.pack(fill="x", pady=(0, 8), after=self.record_button.master)
            self.show_recording()
            return
        try:
            path = self.recorder.start()
        except OSError as problem:
            self.add_log("Could not start recording: %s" % problem)
            return
        self.add_log("Recording to " + path)
        self.saved_frame.pack_forget()
        self.show_recording()

    def show_recording(self):
        if self.recorder.recording:
            seconds = int(self.recorder.elapsed())
            self.record_button.configure(fg=RED, activeforeground=RED, highlightbackground=RED,
                                         text="\u25A0 Stop recording  %d:%02d, %d frames"
                                              % (seconds // 60, seconds % 60, self.recorder.frames))
        else:
            self.record_button.configure(fg=WHITE, activeforeground=WHITE, highlightbackground=LINE, text="Record")

    def open_recordings(self):
        folder = self.recorder.folder
        if sys.platform == "win32" and os.path.isdir(folder):
            os.startfile(folder)

    def toggle_log(self):
        if self.log_frame.winfo_manager():
            self.log_frame.pack_forget()
            self.log_button.configure(text="Show log")
        else:
            self.log_frame.pack(fill="both", expand=True)
            self.log_button.configure(text="Hide log")

    # ---- closing -----------------------------------------------------------------------------
    def show_close_choice(self):
        self.close_button.configure(text=CLOSE_LABELS[self.settings["close"]] + "  ▾")

    def set_close_choice(self, key):
        self.settings["close"] = key
        self.show_close_choice()
        try:
            save_settings(self.settings, self.settings_file)
        except OSError:
            pass

    def on_close(self):
        choice = self.settings["close"]
        if choice == CLOSE_ASK:
            choice = self.ask_close()
            if choice is None:
                return
        if choice == CLOSE_TRAY and Tray.available():
            self.root.withdraw()
            self.tray.show()
        else:
            self.quit()

    def ask_close(self):
        """Ask once what closing does. Returns tray, stop, or None to cancel."""
        box = tk.Toplevel(self.root, bg=PLATE, padx=16, pady=14)
        box.title(TITLE)
        box.transient(self.root)
        box.resizable(False, False)
        set_icon(box)
        dark_title_bar(box)
        tk.Label(box, text="Keep the bridge running in the background?", font=("Segoe UI Semibold", 10),
                 fg=WHITE, bg=PLATE).pack(anchor="w")
        tk.Label(box, text="It keeps sending telemetry to SimHub from an icon next to the clock.\n"
                           "Click the icon to open this window again.",
                 font=("Segoe UI", 9), fg=MUTED, bg=PLATE, justify="left").pack(anchor="w", pady=(4, 8))
        remember = tk.BooleanVar(value=True)
        tk.Checkbutton(box, text="Remember my choice", variable=remember, font=("Segoe UI", 9), fg=WHITE,
                       bg=PLATE, selectcolor=PANEL, activebackground=PLATE, activeforeground=WHITE).pack(anchor="w")
        answer = {"value": None}

        def pick(value):
            answer["value"] = value
            box.destroy()

        row = tk.Frame(box, bg=PLATE)
        row.pack(fill="x", pady=(10, 0))
        self.button(row, "Keep running", lambda: pick(CLOSE_TRAY), accent=True).pack(side="left")
        self.button(row, "Stop the bridge", lambda: pick(CLOSE_STOP)).pack(side="left", padx=(8, 0))
        self.button(row, "Cancel", lambda: pick(None)).pack(side="right")
        box.protocol("WM_DELETE_WINDOW", lambda: pick(None))
        box.grab_set()
        self.root.wait_window(box)
        if answer["value"] is not None and remember.get():
            self.settings["close"] = answer["value"]
            self.show_close_choice()
            try:
                save_settings(self.settings, self.settings_file)
            except OSError:
                pass
        return answer["value"]

    def show_window(self):
        self.tray.hide()
        self.root.deiconify()
        self.root.lift()

    def quit(self):
        self.recorder.stop()  # a recording in progress is kept, not lost
        self.tray.hide()
        self.stop(wait=2.0)
        self.root.after_cancel(self.timer)
        self.root.destroy()


def sharp_on_scaled_screens():
    """Draw at the screen's real resolution, so text stays sharp when Windows scales the display."""
    if sys.platform == "win32":
        import ctypes
        try:
            ctypes.windll.shcore.SetProcessDpiAwareness(1)
        except (AttributeError, OSError):
            pass


def dark_title_bar(root):
    """Ask Windows 10 and 11 for a dark title bar, to match the window. Ignored where unsupported."""
    if sys.platform != "win32":
        return
    import ctypes
    root.update_idletasks()
    hwnd = ctypes.windll.user32.GetParent(root.winfo_id())
    on = ctypes.c_int(1)
    for attribute in (20, 19):  # DWMWA_USE_IMMERSIVE_DARK_MODE, and its number before Windows 10 20H1
        if ctypes.windll.dwmapi.DwmSetWindowAttribute(hwnd, attribute, ctypes.byref(on), ctypes.sizeof(on)) == 0:
            break


class Signals:
    """Two named Windows events, so other programs can reach the running bridge: "show" opens its
    window (a second double-click, or the plugin's button) and "quit" stops it cleanly (SimHub closing)."""
    NAMES = {"show": "Local\\" + INSTANCE + ".Show", "quit": "Local\\" + INSTANCE + ".Quit"}

    def __init__(self):
        import ctypes
        self.kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
        self.kernel32.CreateEventW.restype = ctypes.c_void_p
        self.kernel32.WaitForSingleObject.argtypes = [ctypes.c_void_p, ctypes.c_uint32]
        # Auto-reset: each signal is seen once.
        self.handles = {key: self.kernel32.CreateEventW(None, False, False, name) for key, name in self.NAMES.items()}

    def poll(self):
        return [key for key, h in self.handles.items() if h and self.kernel32.WaitForSingleObject(h, 0) == 0]

    @classmethod
    def send(cls, key):
        """From another process: True if a running bridge got it."""
        if sys.platform != "win32":
            return False
        import ctypes
        kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
        kernel32.OpenEventW.restype = ctypes.c_void_p
        kernel32.SetEvent.argtypes = [ctypes.c_void_p]
        kernel32.CloseHandle.argtypes = [ctypes.c_void_p]
        handle = kernel32.OpenEventW(0x0002, False, cls.NAMES[key])  # EVENT_MODIFY_STATE
        if not handle:
            return False
        try:
            return bool(kernel32.SetEvent(handle))
        finally:
            kernel32.CloseHandle(handle)


def already_running():
    """One bridge at a time: a second copy would send every frame twice. Windows only."""
    if sys.platform != "win32":
        return False
    import ctypes
    kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
    kernel32.CreateMutexW.restype = ctypes.c_void_p
    # Kept for the life of the process: Windows frees the name when the bridge exits.
    global _MUTEX
    _MUTEX = kernel32.CreateMutexW(None, False, "Local\\" + INSTANCE)
    return ctypes.get_last_error() == 183  # ERROR_ALREADY_EXISTS


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    sharp_on_scaled_screens()
    root = tk.Tk()
    if "--forget" in argv:
        root.withdraw()
        from tkinter import messagebox
        removed = passphrase_store.delete()
        messagebox.showinfo(TITLE, "Saved passphrase removed." if removed else "There was no saved passphrase.")
        return 0
    if already_running():
        # Open the running bridge's window instead of starting a second one.
        root.destroy()
        Signals.send("show")
        return 0
    signals = Signals() if sys.platform == "win32" else None
    BridgeWindow(root, start_hidden="--tray" in argv, signals=signals)
    root.mainloop()
    return 0


if __name__ == "__main__":
    sys.exit(main())
