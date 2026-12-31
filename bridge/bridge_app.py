"""bridge_app.py - the bridge in a small window: what SC-Telemetry-Bridge.exe opens.

Shows whether the passphrase works, the game is connected, telemetry arrives and SimHub listens.
The log opens on demand. Closing the window either stops the bridge or keeps it running in the tray,
as the player chooses. What the window decides (passphrase, the bridge thread, the four lines) is
bridge_session.py, tested without a screen; this file draws it.

The passphrase is typed in the window and kept as described in passphrase_store.py.
The window's own settings file holds only the close choice and the language.
  python bridge/bridge_app.py            open the window (or the running bridge's window)
  python bridge/bridge_app.py --tray     start in the tray, as the SimHub plugin does
  python bridge/bridge_app.py --lang fr  the window in French, now and later; the plugin gives the language of its page
  python bridge/bridge_app.py --forget   remove the saved passphrase
"""
import json
import math
import os
import queue
import sys
import time
import tkinter as tk

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)

import bridge_words  # noqa: E402
import passphrase_store  # noqa: E402
import recording  # noqa: E402
from bridge_session import AMBER, DIM, MUTED, RED, TEAL, BridgeSession  # noqa: E402
from bridge_words import T  # noqa: E402

NAME = "SC Telemetry for SimHub"
TITLE = NAME + " (unofficial)"

# The logo's colours (plugin/Logo.cs) and the HUD's dark panels.
PLATE, PANEL, LINE = "#0B1116", "#111A21", "#24313A"
WHITE = "#F2F6F8"

# What closing the window does. "ask" asks once, with a box to remember the answer.
CLOSE_ASK, CLOSE_TRAY, CLOSE_STOP = "ask", "tray", "stop"


def close_labels():
    return {CLOSE_ASK: T("Ask me"), CLOSE_TRAY: T("Keep running in the tray"), CLOSE_STOP: T("Stop the bridge")}


# The name other programs use to find the running bridge. SC_BRIDGE_NAME changes it, so a test copy
# (or a second bridge on other ports) does not meet the player's own.
INSTANCE = "SCTelemetryForSimHubBridge" + os.environ.get("SC_BRIDGE_NAME", "")


def settings_path():
    base = os.environ.get("APPDATA") or os.path.expanduser("~")
    return os.path.join(base, "SC Telemetry for SimHub", "bridge-settings.json")


def load_settings(path=None):
    try:
        with open(path or settings_path(), encoding="utf-8") as f:
            data = json.load(f)
    except (OSError, ValueError):
        data = {}
    # Valid JSON, but not a list of settings: a damaged file must not keep the window from opening.
    if not isinstance(data, dict):
        data = {}
    if data.get("close") not in (CLOSE_ASK, CLOSE_TRAY, CLOSE_STOP):
        data["close"] = CLOSE_ASK
    return data


def save_settings(data, path=None):
    path = path or settings_path()
    os.makedirs(os.path.dirname(path), exist_ok=True)
    with open(path, "w", encoding="utf-8") as f:
        json.dump({key: data[key] for key in ("close", "language") if key in data}, f)


def set_icon(window):
    """The logo on the title bar and taskbar."""
    ico = os.path.join(getattr(sys, "_MEIPASS", HERE), "SC-Telemetry-Bridge.ico")
    if os.path.exists(ico):
        try:
            window.iconbitmap(ico)
        except tk.TclError:
            pass


def draw_logo(canvas, size, x0=0, y0=0):
    """The plugin's logo on a Tk canvas: ring, teal spear, white star. The same shapes as plugin/Logo.cs,
    docs/images/logo.svg and tools/make_icon.ps1: change all four together."""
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
        menu = pystray.Menu(pystray.MenuItem(T("Open window"), lambda: self.on_open(), default=True),
                            pystray.MenuItem(T("Stop the bridge"), lambda: self.on_quit()))
        self.icon = pystray.Icon("sc-telemetry-bridge", image, T("{0}: running", TITLE), menu)
        self.icon.run_detached()

    def hide(self):
        if self.icon is not None:
            self.icon.stop()
            self.icon = None


class BridgeWindow:
    def __init__(self, root, store=passphrase_store, env=None, settings_file=None, runner=None,
                 start_hidden=False, signals=None):
        self.root = root
        self.env = os.environ if env is None else env
        self.settings_file = settings_file
        self.settings = load_settings(settings_file)
        self.recorder = recording.Recorder(self.env.get("SC_RECORDINGS_DIR") or None)
        self.session = BridgeSession(store, self.env, runner, self.recorder)
        self.status = self.session.status
        self.events = self.session.events
        self.tray = Tray(lambda: self.events.put(("ui", "open")), lambda: self.events.put(("ui", "quit")))
        self.build()
        self.signals = signals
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
        words.pack(side="left", padx=(0, 14))
        tk.Label(words, text=NAME, font=("Segoe UI Semibold", 12), fg=WHITE, bg=PANEL).pack(anchor="w")
        # Every screen a player sees says this (RSI-LICENSE.txt, Branding).
        tk.Label(words, text=T("Unofficial bridge. Not made or endorsed by RSI or Cloud Imperium Games."), font=small, fg=MUTED, bg=PANEL).pack(anchor="w")
        tk.Frame(r, bg=LINE, height=1).pack(fill="x")

        body = tk.Frame(r, bg=PLATE, padx=14, pady=10)
        body.pack(fill="x")
        self.rows = []
        # Wide enough for the longest of the four names: "Frase de acceso" in Spanish.
        names = max(11, *(len(line[0]) for line in self.status.lines(0)))
        for i in range(4):
            dot = tk.Label(body, text="●", font=font, fg=DIM, bg=PLATE)
            name = tk.Label(body, text="", font=font, fg=WHITE, bg=PLATE, anchor="w", width=names)
            value = tk.Label(body, text="", font=font, fg=MUTED, bg=PLATE, anchor="w", width=36)
            dot.grid(row=i, column=0, sticky="w")
            name.grid(row=i, column=1, sticky="w", padx=(6, 0))
            value.grid(row=i, column=2, sticky="w")
            self.rows.append((dot, name, value))

        # Passphrase box: shown when there is none, when the game refuses it, or on request.
        self.ask = tk.Frame(r, bg=PANEL, padx=14, pady=10)
        self.ask_text = tk.Label(self.ask, font=small, fg=MUTED, bg=PANEL, justify="left", wraplength=440,
                                 text=T("Paste the Game Telemetry Passphrase from Star Citizen "
                                        "(Options > Comms, FOIP, VR & Head Tracking). It stays hidden."))
        self.ask_text.pack(anchor="w")
        line = tk.Frame(self.ask, bg=PANEL)
        line.pack(fill="x", pady=(6, 0))
        self.entry = tk.Entry(line, show="•", font=font, bg=PLATE, fg=WHITE, insertbackground=WHITE,
                              relief="flat", highlightthickness=1, highlightbackground=LINE, highlightcolor=TEAL)
        self.entry.pack(side="left", fill="x", expand=True, ipady=3)
        self.entry.bind("<Return>", lambda e: self.save_passphrase())
        self.button(line, T("Save and connect"), self.save_passphrase, accent=True).pack(side="left", padx=(8, 0))
        self.ask_error = tk.Label(self.ask, font=small, fg=RED, bg=PANEL, text="", justify="left", wraplength=440)
        self.ask_error.pack(anchor="w")

        bar = tk.Frame(r, bg=PLATE, padx=14)
        bar.pack(fill="x", pady=(0, 8))
        self.log_button = self.button(bar, T("Show log"), self.toggle_log, accent=True)
        self.log_button.pack(side="left")
        self.record_button = self.button(bar, T("Record"), self.toggle_record)
        self.record_button.pack(side="left", padx=(8, 0))
        self.button(bar, T("Change passphrase"), self.change_passphrase).pack(side="left", padx=(8, 0))

        self.saved_frame = tk.Frame(r, bg=PLATE, padx=14)
        self.saved_text = tk.Label(self.saved_frame, font=small, fg=MUTED, bg=PLATE, text="")
        self.saved_text.pack(side="left")
        opener = tk.Label(self.saved_frame, font=small, fg=TEAL, bg=PLATE, text=T("Open folder"), cursor="hand2")
        opener.bind("<Button-1>", lambda e: self.open_recordings())
        opener.pack(side="left", padx=(8, 0))

        closing = tk.Frame(r, bg=PLATE, padx=14)
        closing.pack(fill="x", pady=(0, 10))
        tk.Label(closing, text=T("Closing the window:"), font=small, fg=MUTED, bg=PLATE).pack(side="left")
        # A label, not a Menubutton: Windows draws Menubuttons light whatever colour they are given.
        self.close_button = tk.Label(closing, font=small, bg=PLATE, fg=WHITE, padx=8, pady=2,
                                     highlightthickness=1, highlightbackground=LINE, cursor="hand2")
        choices = tk.Menu(self.close_button, tearoff=False, font=small, bg=PANEL, fg=WHITE,
                          activebackground=LINE, activeforeground=WHITE)
        for key, label in close_labels().items():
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
        if self.session.begin():
            self.show_ask()

    def stop(self, wait=3.0):
        self.session.stop(wait)

    # ---- passphrase --------------------------------------------------------------------------
    def show_ask(self, message=None):
        self.ask_error.configure(text=message or "")
        self.ask.pack(fill="x", after=self.rows[0][0].master)
        self.entry.delete(0, "end")
        self.entry.focus_set()

    def hide_ask(self):
        self.ask.pack_forget()

    def save_passphrase(self):
        text = self.entry.get()
        self.entry.delete(0, "end")
        problem = self.session.use_passphrase(text)
        if problem:
            self.ask_error.configure(text=problem)
        else:
            self.hide_ask()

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
            elif kind in ("status", "ended"):
                message = self.session.handle(kind, value, now)
                if message:
                    self.show_window()
                    self.show_ask(message)
            elif kind == "ui" and value == "open":
                self.show_window()
            elif kind == "ui" and value == "quit":
                self.quit()
                return
        self.session.tell_plugin(now)
        self.refresh(now)
        error = self.recorder.take_error()
        if error:
            # The recording ended on its own: say why once, and give the button back.
            self.add_log(error)
            self.show_recording()
        if self.recorder.recording:
            self.show_recording()
        self.timer = self.root.after(100, self.pump)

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
            self.saved_text.configure(text=T("Saved {0}, {1} frames.", os.path.basename(path), frames))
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
                                         text="\u25A0 " + T("Stop recording  {0}, {1} frames",
                                                              "%d:%02d" % divmod(seconds, 60), self.recorder.frames))
        else:
            self.record_button.configure(fg=WHITE, activeforeground=WHITE, highlightbackground=LINE, text=T("Record"))

    def open_recordings(self):
        folder = self.recorder.folder
        if sys.platform == "win32" and os.path.isdir(folder):
            os.startfile(folder)

    def toggle_log(self):
        if self.log_frame.winfo_manager():
            self.log_frame.pack_forget()
            self.log_button.configure(text=T("Show log"))
        else:
            self.log_frame.pack(fill="both", expand=True)
            self.log_button.configure(text=T("Hide log"))

    # ---- closing -----------------------------------------------------------------------------
    def show_close_choice(self):
        self.close_button.configure(text=close_labels()[self.settings["close"]] + "  ▾")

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
        tk.Label(box, text=T("Keep the bridge running in the background?"), font=("Segoe UI Semibold", 10),
                 fg=WHITE, bg=PLATE).pack(anchor="w")
        tk.Label(box, text=T("It keeps sending telemetry to SimHub from an icon next to the clock.") + "\n"
                 + T("Click the icon to open this window again."),
                 font=("Segoe UI", 9), fg=MUTED, bg=PLATE, justify="left").pack(anchor="w", pady=(4, 8))
        remember = tk.BooleanVar(value=True)
        tk.Checkbutton(box, text=T("Remember my choice"), variable=remember, font=("Segoe UI", 9), fg=WHITE,
                       bg=PLATE, selectcolor=PANEL, activebackground=PLATE, activeforeground=WHITE).pack(anchor="w")
        answer = {"value": None}

        def pick(value):
            answer["value"] = value
            box.destroy()

        row = tk.Frame(box, bg=PLATE)
        row.pack(fill="x", pady=(10, 0))
        self.button(row, T("Keep running"), lambda: pick(CLOSE_TRAY), accent=True).pack(side="left")
        self.button(row, T("Stop the bridge"), lambda: pick(CLOSE_STOP)).pack(side="left", padx=(8, 0))
        self.button(row, T("Cancel"), lambda: pick(None)).pack(side="right")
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


def choose_language(argv, path=None):
    """The language after --lang, kept for the next time the bridge is opened by hand; else the kept one; else Windows'."""
    given = argv[argv.index("--lang") + 1] if "--lang" in argv[:-1] else None
    settings = load_settings(path)
    if given and settings.get("language") != given:
        settings["language"] = given
        try:
            save_settings(settings, path)
        except OSError:
            pass
    code = bridge_words.pick(settings.get("language") or bridge_words.of_windows())
    bridge_words.use(code)
    return code


def main(argv=None):
    argv = sys.argv[1:] if argv is None else argv
    choose_language(argv)
    sharp_on_scaled_screens()
    root = tk.Tk()
    if "--forget" in argv:
        root.withdraw()
        from tkinter import messagebox
        try:
            removed = passphrase_store.delete()
        except OSError:
            # Never silent: the player would believe it is gone.
            messagebox.showerror(TITLE, T("Windows could not remove the saved passphrase. Delete it in Credential Manager."))
            return 1
        messagebox.showinfo(TITLE, T("Saved passphrase removed.") if removed else T("There was no saved passphrase."))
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
