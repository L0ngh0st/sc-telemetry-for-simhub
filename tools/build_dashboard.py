"""Build the SC Telemetry HUD for SimHub Dash Studio (1280x720, two pages: FULL and LARGE).

Writes, under profiles/dashboard:
  SC-Telemetry-dashboard.simhubdash   the package Dash Studio imports
  SC-Telemetry-dashboard.djson        the same dashboard as readable JSON
The drawn parts (frames, ticks, ship, alerts) go only into the package, under svg/.
The quantum tunnel videos in Videos/ come from tools/render_tunnel.py.

Look: an in-game HUD.
Only values that exist in the game's schema are shown. Power is on or off there, never a percentage.

Rules learned by testing in SimHub (see agents/simhub-profiles.md):
  - every formula is Javascript and reads values with $prop('SCTelemetry...');
  - show and hide with an item's own Visible or Opacity, never with a layer trigger.

Run:  python tools/build_dashboard.py      Ids are fixed, so a rebuild updates the same dashboard.
"""
import json
import math
import pathlib
import re
import uuid
import zipfile

ROOT = pathlib.Path(__file__).resolve().parent.parent
FOLDER = ROOT / "profiles" / "dashboard"
NS = uuid.UUID("3b9e0c41-5a2d-4f7e-8b16-2c7d9a4e1f03")
DASH_NAME = "SC Telemetry"
MODELS = "SimHub.Plugins.OutputPlugins.GraphicalDash.Models."

BG, TEXT, MUTED = "#FF05080C", "#FFE6EDF3", "#FF8B96A5"
NO_DATA = "#FF707A88"  # fainter than MUTED, and still 4.5:1 on the background
ACCENT, BRIGHT, WARNING, CRITICAL = "#FF2EC4B6", "#FFBFFFF5", "#FFE3A23B", "#FFE5484D"
OFF, NONE = "#242EC4B6", "#00FFFFFF"  # OFF is the teal at 14%: an unlit block
T, HI, W, C, TX = "#2EC4B6", "#BFFFF5", "#E3A23B", "#E5484D", "#E6EDF3"  # the same, for SVG
FONT = "Roboto"  # ships with SimHub; "Roboto Condensed" falls back to a serif in the web view
FOOTER = "Unofficial. Not made or endorsed by RSI or Cloud Imperium Games."

# Top of the speed arc, in m/s. A guess: the game sends no maximum speed.
SPEED_MAX = 1200
CX, CY = 640, 345  # centre of the rings

FLIGHT = "vehicle.state.flight.instruments."
QUANTUM = "vehicle.state.quantum_travel."
SHIPS = json.loads((FOLDER / "src" / "ships.json").read_text(encoding="utf-8"))
SHIPS.pop("_about")
SHIP_MODELS = json.loads((FOLDER / "src" / "models.json").read_text(encoding="utf-8"))
SHIP_MODELS.pop("_about")
SUIT = json.loads((FOLDER / "src" / "suit.json").read_text(encoding="utf-8"))
SVGS = {}
TAG = {"tag": ""}


# ---------------------------------------------------------------- formulas

def P(path):
    """A game value inside a Javascript formula."""
    return f"$prop('SCTelemetry.{path}')"


def N(path):
    """The same, as a number: 0 when the game does not send it."""
    return f"(Number({P(path)}) || 0)"


LIVE = f"({N('Connected')} > 0)"
HIT = f"({LIVE} && {N('derived.hit_annunciator_active')} > 0)"
MISSILE = f"({LIVE} && {N('derived.missile_warning_active')} > 0)"
ALERT = f"({HIT} || {MISSILE})"
STRAIN = N("GStrain")   # 0 to 1 darkens the sight, 0 to -1 reddens it: the plugin's estimate
STRAINED = f"({LIVE} && Math.abs({STRAIN}) > 0.05 && !{ALERT})"
STATE = f"('' + {P(QUANTUM + 'state')})"
PHASE = f"({LIVE} ? ({STATE}.match(/ALIGNING|TRAVELING|COOLDOWN/) || [''])[0] : '')"
HULL, SHIELD, SPOOL = N("derived.hull_ratio"), N("derived.shield_level"), N(QUANTUM + "spool_ratio")
# Without a signal or a ship there is no reading, which is not the same as a reading of zero.
# The plugin sends 0 for a missing number, so the ship's name tells whether there is a ship.
HAS_SHIP = f"({LIVE} && {P('vehicle.state.name')})"
# The bridge's default hull-low limit. The HUD turns red with derived.hull_low, so it follows SC_HULL_LOW too;
# this value only scales how red. Read from the bridge, the one place it is set.
HULL_LOW = float(re.search(r"^HULL_LOW = ([0-9.]+)", (ROOT / "bridge/sc_official_bridge.py").read_text("utf-8"), re.M).group(1))
HULL_COLOR = (f"if (!{HAS_SHIP}) return '{MUTED}'; var h = {HULL}; "
              f"return {N('derived.hull_low')} > 0 ? '{CRITICAL}' : h < 0.7 ? '{WARNING}' : '{TEXT}';")
WEAK_SHIELD = f"({HAS_SHIP} && {SHIELD} < 0.25)"
SHIELD_COLOR = f"if (!{HAS_SHIP}) return '{MUTED}'; return {SHIELD} < 0.25 ? '{WARNING}' : '{ACCENT}';"


# Out of the ship, on foot or on a spacewalk. An older plugin has no Stance.
EVA = f"({P('Stance')} == 'eva')"
OUTSIDE = f"({P('Stance')} == 'foot' || {EVA})"
# The MAIN tab shows the spaceman unless the game reports a ship and the player is not out of it: he is also there
# without a signal, in a menu, and on a seat that is no ship's.
# The plugin's View says so, in step with StanceChange; an older plugin has no View.
ABOARD = f"({P('View')} || ({P('View')} == null && {HAS_SHIP} && !{OUTSIDE}))"


def themed(color):
    """A Javascript expression for one of the teal colours: the same colour in the current theme, which turns
    red as the hull falls from 40% to 0%. Amber, red and grey never change, so a warning looks the same in
    every theme. The plugin works the colour out once (Themes.Colour), and hundreds of items read it. An older
    plugin has no Accent: the HUD stays teal."""
    name = "Accent" if color[3:] == ACCENT[3:] else "AccentBright"
    return f"('#{color[1:3]}' + ({P(name)} || '{color[3:]}'))"


def is_teal(color):
    return isinstance(color, str) and len(color) == 9 and color[3:] in (ACCENT[3:], BRIGHT[3:])


def apply_theme(entry):
    """Make every teal of an item follow the theme: its own colours, those in its formulas, and its drawing."""
    bindings = entry.setdefault("Bindings", {})
    for formula in (b["Formula"] for b in bindings.values()):
        formula["Expression"] = re.sub(r"'(#[0-9A-F]{8})'", lambda m: themed(m[1]) if is_teal(m[1]) else m[0],
                                       formula["Expression"])
    for key in ("TextColor", "BackgroundColor", "CircleGaugeColor", "CircleGaugeBackgroundColor", "LineColor"):
        if is_teal(entry.get(key)) and key not in bindings:
            bindings.update(js(key, f"return {themed(entry[key])};"))
    colors = set(re.findall(r"#[0-9A-F]{6}", SVGS.get(entry.get("SVGFile"), "")))
    if colors in ({T}, {HI}):  # a drawing in one teal: SimHub recolours it and keeps its transparency
        entry.update(UseFillColor=True, FillMode=0, FillColor="#FF" + colors.copy().pop()[1:])
        bindings.update(js("FillColor", f"return {themed(entry['FillColor'])};"))
    if not bindings:
        del entry["Bindings"]
    return entry


def js(target, script):
    if "return " not in script:
        script = f"return {script};"
    return {target: {"Formula": {"Expression": script, "JSExt": 1, "Interpreter": 1},
                     "Mode": 2, "TargetPropertyName": target}}


def show(condition):
    return js("Visible", f"return ({condition}) ? 1 : 0;")


# ---------------------------------------------------------------- items

def gid(name):
    return str(uuid.uuid5(NS, TAG["tag"] + name))


def screen_id(title):
    return str(uuid.uuid5(NS, f"{title}:screen:{title}"))


def item(kind, name, x, y, w, h, bindings=None, blink=False, **more):
    out = {"$type": f"{MODELS}{kind}, SimHub.Plugins", "BackgroundColor": NONE, "BorderStyle": {},
           "Height": float(h), "Width": float(w), "Left": float(x), "Top": float(y), "Visible": True,
           "Id": gid("item:" + name), "Name": name, "Sid": 0, **more}
    if blink:
        out.update(BlinkEnabled=True, BlinkDelay=400.0, BlinkPhasisInverted=False)
    if bindings:
        out["Bindings"] = bindings
    return out


def text(name, x, y, w, h, value, size, color=TEXT, align=0, weight="Normal", bindings=None, wrap=False, **more):
    """align: 0 left, 1 centre, 2 right. One line sits in the middle of its box; wrapped text starts at the top."""
    return item("TextItem", name, x, y, w, h, bindings, IsTextItem=True, Font=FONT, FontWeight=weight,
                FontStyle="Normal", FontSize=float(size), Text=value, TextColor=color,
                HorizontalAlignment=align, VerticalAlignment=0 if wrap else 1,
                TextWrapping=2 if wrap else 1, UseMonospacedText=False, **more)


# The warning sign is a drawing: the HUD's font has none, and a phone would show its own yellow picture instead. The words
# leave room for it with spaces that never collapse, and it is placed by the widths of Roboto Bold's letters (1 = the text size).
SIGN = ('<path fill="{}" fill-rule="evenodd" d="M22,1 Q24.6,1 26,3.6 L42.6,33.6 Q45.4,39 39.6,39 H4.4 Q-1.4,39 1.4,33.6 L18,3.6 Q19.4,1 22,1 Z '
        'M19.2,12.5 L20.3,25.5 H23.7 L24.8,12.5 Z M22,28.3 a3,3 0 1 0 .01,0 Z"/>')
SPACE = "\u00a0"
GAP = SPACE * 5
LETTERS = dict(zip("ABCDEFGHIKLMNOPQRSTUVWXYZ%" + SPACE, (
    .673, .638, .654, .65, .562, .548, .681, .707, .292, .635, .542, .876, .706, .69, .645, .69, .638, .615, .619, .658, .654, .875,
    .635, .618, .606, .738, .249)), **dict.fromkeys("0123456789", .574))
SMALLEST_LARGE = 22  # about 11 points on a phone 375 points high
SHIELD_R, SHIELD_THICK = 179, 40       # the shield ring: wide enough for the number of a weak side
SHIELD_EDGE = SHIELD_R + SHIELD_THICK / 2
BANNER_Y = 100                         # between the heading's pointer and the shield ring


def width(words, size=1):
    return size * sum(LETTERS[c] for c in words.replace(" ", SPACE))


def sign_place(x, y, h, size):
    """Beside a line of text of this size, whose box starts at y and is h high."""
    return {"Left": round(x, 1), "Top": round(y + h / 2 - size * .5, 1), "Width": float(size), "Height": round(size * 40 / 44, 1)}


def sign(name, x, y, h, size, color, shown, **bindings):
    """The warning sign, in the colour of its words. color: a colour, or a formula for one."""
    draw("warning.svg", SIGN.format(TX), 44, 40)
    fill = {} if color.startswith("#") else js("FillColor", color)
    out = item("SVGItem", name, 0, 0, 1, 1, {**show(shown), **fill, **bindings}, SVGFile="warning.svg", SVGPath="",
               UseFillColor=True, FillMode=0, FillColor=WARNING if fill else color)
    return {**out, **sign_place(x, y, h, size)}


def centred_sign(words, size):
    """Where the sign stands when GAP and the words are centred on the rings."""
    return round(CX - width(GAP + words, size) / 2, 1)


def rect(name, x, y, w, h, color, bindings=None, **more):
    return item("RectangleItem", name, x, y, w, h, bindings, IsRectangleItem=True,
                **{"BackgroundColor": color, **more})


def draw(file, body, w, h):
    """Keep body (SVG shapes in a w by h box) as a drawing of the package. A name is one drawing: reusing it for
    another shape would silently change every place that shows it, so that stops the build."""
    shape = (f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" '
             f'viewBox="0 0 {w} {h}">\n{body}\n</svg>\n')
    if SVGS.get(file, shape) != shape:
        raise SystemExit(f"Two different drawings are named {file}: give one another name.")
    SVGS[file] = shape


def svg(name, file, body, x=0, y=0, w=1280, h=720, bindings=None, **more):
    """Draw body (SVG shapes in a w by h box) as a file, and place it."""
    draw(file, body, w, h)
    return item("SVGItem", name, x, y, w, h, bindings, SVGFile=file, SVGPath="", **more)


def arc(name, cx, cy, r, thick, a0, a1, value, color=ACCENT, color_js=None, steps=0, extra=None):
    """Gauge on a circle. Angles in degrees, 0 at the top, clockwise. value is a 0 to 1 formula.
    It has no background of its own: SimHub's window draws that as a full circle, whatever the angles, and the
    web view does not draw it at all. Add the faint track with unlit()."""
    size = 2 * r + thick
    body = value if "return " in value else f"return Math.round(Math.min(1, Math.max(0, {value})) * 1000) / 10;"
    bindings = js("Value", body)
    if color_js:
        bindings.update(js("CircleGaugeColor", color_js))
    bindings.update(extra or {})
    return item("CircularGaugeItem", name, cx - size / 2, cy - size / 2, size, size, bindings,
                StrokeThickness=float(thick), Value=0.0, Steps=float(steps), MinValue=0.0, MaxValue=100.0,
                MinAngle=float(a0), MaxAngle=float(a1), CircleGaugeBackgroundColor=NONE, CircleGaugeColor=color)


def column(name, x, y, value, label, n=14):
    """A leaning stack of blocks that fills from the bottom."""
    step, w, total = 18, 34, n * 18
    block = f'<polygon points="4,2 {w},2 {w - 4},{step - 2} 0,{step - 2}" fill="{T}"/>'
    count = f"Math.round(Math.min(1, Math.max(0, {value})) * {n})"
    unlit = "\n".join(f'<polygon points="4,{i * step + 2} {w},{i * step + 2} {w - 4},{(i + 1) * step - 2} '
                      f'0,{(i + 1) * step - 2}" fill="{T}" fill-opacity="0.14"/>' for i in range(n))
    lit = [svg(f"{name}Lit{i}", "block_v.svg", block, x, y + total - (i + 1) * step, w, step,
               show(f"{count} > {i}")) for i in range(n)]
    return [svg(name + "Off", f"column_off_{n}.svg", unlit, x, y, w, total), *lit,
            text(name + "Value", x - 13, y - 30, 60, 24, "--", 19, ACCENT, 1,
                 bindings=js("Text", f"'' + Math.round({value} * 100)")),
            text(name + "Label", x - 13, y + total + 6, 60, 22, label, 16, MUTED, 1)]


def number(name, x, y, w, size, value, label, unit="", digits=0, align=1, scale=1, color=TEXT):
    return [text(name, x, y, w, size * 1.2, "--", size, color, align, "Bold",
                 js("Text", f"({value} * {scale}).toFixed({digits}) + '{unit}'")),
            text(name + "Label", x, y + size * 1.15, w, 22, label, 16, MUTED, align)]


def chart(name, x, y, w, h, value, low, high, label, digits=1, unit="", color=None):
    frame = f'<path d="M1,{h + 28} V14 L14,1 H{w}" fill="none" stroke="{T}" stroke-opacity="0.5" stroke-width="1.5"/>'
    # Where zero stands in the curve's box: under this dashed line the value is negative.
    zero = 44 + (h - 22) * high / (high - low)
    frame += f'<path d="M8,{zero:.1f} H{w}" fill="none" stroke="{T}" stroke-opacity="0.3" stroke-width="1.5" stroke-dasharray="18 14"/>'
    return [svg(name + "Frame", f"chart_{w}x{h}.svg", frame, x, y, w, h + 34),
            text(name + "Zero", x + w + 6, y + zero - 11, 20, 22, "0", 15, MUTED),
            text(name + "Label", x + 18, y + 8, 160, 22, label, 16, MUTED),
            text(name + "Value", x + w - 130, y + 6, 126, 38, "--", 34, TEXT, 2, "Bold",
                 {**js("Text", f"{value}.toFixed({digits}) + '{unit}'"), **(js("TextColor", color) if color else {})}),
            # SimHub cuts a curve at the edge of its box: hold the value inside, so an extreme draws a flat line there.
            item("ChartItem", name, x + 8, y + 44, w - 8, h - 22,
                 js("CurrentValue", f"Math.min({low + (high - low) * .97:g}, Math.max({low + (high - low) * .03:g}, {value}))"),
                 ChartSuspended=False, ChartEnabled=True, CurrentValue=float(low), Minimum=float(low),
                 Maximum=float(high), UseMinimum=True, UseMaximum=True, LineColor=ACCENT, LineTickness=2,
                 PointsCount=160.0, MinimumRefreshIntervalMS=50.0)]


def cut_tile(w, h, inset=0):
    """The outline of a tile: one cut corner, at the bottom right. The keys have two, so a tile does not look like a button."""
    c, r, b = min(20, h * .3), w - inset, h - inset
    return f"M{inset},{inset} H{r} V{b - c:.1f} L{r - c:.1f},{b} H{inset} Z"


def tile(name, x, y, w, label, state_js, size=17, h=34):
    """Status tile. state_js returns 0 no data, 1 normal or on, 2 off, 3 minor, 4 major.
    The word changes with the colour, so colour is never the only sign."""
    def pick(*values):
        return f"var s = {state_js}; return [{','.join(repr(v) for v in values)}][s];"
    path, box = cut_tile(w, h), f"tile_{w}x{h}"
    # A long name and OFF do not fit on one line: a tall tile has a second one.
    off = [text(name + "Off", x, y + h / 2 + size * .55, w, size * 1.3, "OFF", size, MUTED, 1, bindings=show(f"{state_js} == 2"))] if h > 60 else []
    draw(f"{box}_dim.svg", f'<path d="{path}" fill="{T}" fill-opacity=".04"/>', w, h)
    return [svg(name + "Back", f"{box}.svg", f'<path d="{path}" fill="{T}" fill-opacity=".14"/>', x, y, w, h,
                {**js("SVGFile", pick(f"{box}_dim.svg", f"{box}.svg", f"{box}_dim.svg", f"{box}.svg", f"{box}.svg")), **show(f"{state_js} < 3")}),
            # TX, not T: the theme leaves the alarm colours alone.
            svg(name + "Alarm", f"{box}_alarm.svg", f'<path d="{path}" fill="{TX}"/>', x, y, w, h,
                {**js("FillColor", f"{state_js} == 4 ? '{CRITICAL}' : '{WARNING}'"), **show(f"{state_js} >= 3")},
                UseFillColor=True, FillMode=0, FillColor=WARNING),
            text(name, x, y, w, h, label, size, MUTED, 1, bindings={
                **js("Text", pick(label, label, label if off else label + " OFF", label + " !", label + " !!")),
                **js("TextColor", pick(NO_DATA, ACCENT, MUTED, BG, BG))})] + off


def annunciator(code):
    # Without a signal the plugin reports STATE_OFF, which the schema means as "powered off": state 0 (no data)
    # instead, as on_off() does, so the panel never shows OFF for a ship nobody reported.
    s = f"('' + {P('vehicle.state.annunciators.' + code)})"
    return (f"({LIVE} ? ({s}.indexOf('MAJOR') >= 0 ? 4 : {s}.indexOf('MINOR') >= 0 ? 3 : "
            f"{s}.indexOf('STATE_OFF') >= 0 ? 2 : {s}.indexOf('NOMINAL') >= 0 ? 1 : 0) : 0)")


def on_off(path):
    return f"({LIVE} ? ({N(path)} > 0 ? 1 : 2) : 0)"


def heading(name, x, y, w, label):
    line = f'<path d="M0,13 H{w}" stroke="{T}" stroke-opacity="0.5" stroke-width="1.5"/>'
    return [text(name, x, y, w, 24, label, 17, MUTED), svg(name + "Line", f"rule_{w}.svg", line, x, y + 16, w, 14)]


# ---------------------------------------------------------------- drawings

def polar(cx, cy, r, degrees):
    a = math.radians(degrees - 90)
    return cx + r * math.cos(a), cy + r * math.sin(a)


def spokes(cx, cy, r, thick, a0, a1, n, share=0.2, ends=True):
    """Dark gaps over a smooth gauge: this is what turns it into blocks."""
    step, out = (a1 - a0) / n, []
    for i in range(0 if ends else 1, n + 1 if ends else n):
        (x1, y1), (x2, y2) = (polar(cx, cy, r + d, a0 + i * step) for d in (-thick / 2 - .5, thick / 2 + .5))
        width = 2 * math.pi * r * abs(step) / 360 * share
        out.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="#05080C" '
                   f'stroke-width="{width:.1f}"/>')
    return "\n".join(out)


def unlit(r, thick, a0, a1):
    """The faint track under a ring, see arc()."""
    (x1, y1), (x2, y2) = polar(CX, CY, r, a0), polar(CX, CY, r, a1)
    return (f'<path d="M{x1:.1f},{y1:.1f} A{r},{r} 0 {int(a1 - a0 > 180)} 1 {x2:.1f},{y2:.1f}" fill="none" '
            f'stroke="{T}" stroke-opacity="0.14" stroke-width="{thick}"/>')


# Inside the hull ring, from top to bottom: the ship, the hull's number and its word, with the same gap above, between and
# below. Every ship is fitted to one height, its idle flames included, or to the width when it is a wide one.
HULL_R, HULL_THICK = 139, 12
SHIP_W, SHIP_H, SHIP_TOP = 126, 125, 10   # SHIP_TOP: where the ship starts in its drawing of 160 by 180
IDLE_FLAME = 14


def hull_bounds(ship):
    """Half the width, the top and the bottom of a ship's outline, its idle flames included."""
    xs, ys = [], [y + (IDLE_FLAME if x else IDLE_FLAME * .75) for x, y, w in ship["engines"]]
    for kind, d in ship["half"] + ship.get("whole", []):
        if kind != "hull":
            continue
        x = y = 0
        for command, numbers in re.findall(r"([A-Z])([^A-Z]*)", d):
            n = [float(v) for v in re.findall(r"-?[\d.]+", numbers)]
            if command == "H":
                points = [(v, y) for v in n]
            elif command == "V":
                points = [(x, v) for v in n]
            elif command in "ML":
                points = list(zip(n[::2], n[1::2]))
            elif command == "C":   # points along the curve: its two handles lie outside the ship
                points = []
                for i in range(0, len(n), 6):
                    ends = [points[-1] if points else (x, y)] + list(zip(n[i:i + 6:2], n[i + 1:i + 6:2]))
                    points += [tuple((1 - t) ** 3 * a + 3 * t * (1 - t) ** 2 * b + 3 * t * t * (1 - t) * c + t ** 3 * e
                                     for a, b, c, e in zip(*ends)) for t in (.2, .4, .6, .8, 1)]
            elif command == "A":   # its end is enough: no ship is longest or widest in the middle of an arc
                points = list(zip(n[5::7], n[6::7]))
            elif command == "Z":
                continue
            else:
                raise SystemExit(f"hull_bounds() does not know the path command {command}")
            if points:
                x, y = points[-1]
                xs, ys = xs + [abs(a) for a, _ in points], ys + [b for _, b in points]
    return max(xs) + 1, min(ys) - 1, max(ys) + 1   # 1: half of the outline's stroke


def fit_ship(ship):
    """The scale and the place that centre a ship in its box."""
    half, top, bottom = hull_bounds(ship)
    k = min(SHIP_H / (bottom - top), SHIP_W / 2 / half)
    return f'<g transform="translate(80,{SHIP_TOP + SHIP_H / 2 - k * (top + bottom) / 2:.2f}) scale({k:.4f})">'


def ship_svg(ship, outline):
    """One ship from profiles/dashboard/src/ships.json, seen from above. Two drawings of one colour each, so
    SimHub can recolour them: the body in the theme's colour, the outline in the colour of the hull's state."""
    if outline:
        style = {"hull": f'fill="none" stroke="{TX}" stroke-width="2" stroke-linejoin="round"'}
    else:
        style = {"hull": f'fill="{T}" fill-opacity="0.12"',
                 "canopy": f'fill="{T}" fill-opacity="0.45" stroke="{T}" stroke-width="1.2"',
                 "glow": f'fill="none" stroke="{T}" stroke-width="3" stroke-linecap="round"',
                 "detail": f'fill="none" stroke="{T}" stroke-opacity="0.45" stroke-width="1.2"'}
    # A shape that starts on the centre line stays open there, so its two halves show no seam.
    half = "".join(f'<path d="{d.rstrip("Z") if d.startswith("M0,") else d}" {style[kind]}/>'
                   for kind, d in ship["half"] if kind in style)
    whole = "".join(f'<path d="{d}" {style[kind]}/>' for kind, d in ship.get("whole", []) if kind in style)
    return f'{fit_ship(ship)}<g>{half}</g><g transform="scale(-1,1)">{half}</g>{whole}</g>'


# Out in space nobody stands: the suit glides, tilted, one arm ahead. Degrees away from the body for the arm, the hand, the
# leg and the foot; then how long the lower leg looks, shorter when the knee bends away from you. First the side on the right.
JOINTS = {"arm": (86, 112), "hand": (97, 192), "leg": (32, 240), "foot": (40, 322)}
GLIDING = (dict(arm=128, hand=18, leg=6, foot=-8, shin=1), dict(arm=26, hand=-12, leg=16, foot=-38, shin=.8))
GLIDE_TILT = 38
# The stars behind it, from the centre of the rings: x, y, radius, strength. Scattered once, by chance, then kept.
STARS = ((-78, -155, 1.4, 0.4), (37, 182, 1.4, 0.4), (-184, -36, 1.4, 0.4), (23, -196, 1.4, 0.4), (58, 37, 1.4, 0.9),
         (-124, 25, 1.4, 0.6), (-36, 18, 2, 0.9), (140, -142, 1.4, 0.6), (-179, 94, 1.4, 0.9), (-131, 80, 2.8, 0.6),
         (-15, 188, 2, 0.6), (-112, -142, 1.4, 0.4), (33, 11, 2, 0.9), (-23, 48, 1.4, 0.4), (5, -149, 2, 0.4),
         (192, -35, 1.4, 0.9), (-83, 87, 2.8, 0.9), (-180, -102, 1.4, 0.4), (103, -85, 2.8, 0.6), (96, 172, 2, 0.4),
         (196, -64, 1.4, 0.6), (-48, 165, 1.4, 0.4), (170, 142, 2, 0.9), (-38, -63, 2.8, 0.4), (-155, -144, 1.4, 0.9),
         (-118, -7, 1.4, 0.6), (15, 49, 2, 0.4), (85, 7, 1.4, 0.6), (-176, 60, 1.4, 0.4), (-150, -71, 1.4, 0.4),
         (51, -156, 2, 0.6), (-171, -5, 2.8, 0.6), (-7, -184, 1.4, 0.9), (-70, -104, 1.4, 0.9), (12, 212, 1.4, 0.9),
         (153, 8, 1.4, 0.6), (121, 14, 2, 0.9), (-123, 138, 1.4, 0.4), (141, 107, 1.4, 0.4), (8, -64, 1.4, 0.4),
         (129, -12, 1.4, 0.9), (47, -69, 2, 0.6), (64, 149, 1.4, 0.6), (128, -74, 2.8, 0.6), (-44, 198, 1.4, 0.4),
         (40, -15, 1.4, 0.9))


def suit_side(half, style, pose):
    """One side of the suit. Hands move with their arm, feet with their leg."""
    def limb(part):
        return "".join(f'<path d="{d}" {style[kind]}/>' for kind, d, *tag in half if kind in style and (tag or [""])[0] == part)

    def turn(part, inner, shrink=1):
        x, y = JOINTS[part]
        return f'<g transform="translate({x},{y}) rotate({-pose[part]}) scale(1,{shrink}) translate({-x},{-y})">{inner}</g>'
    return (turn("leg", turn("foot", limb("foot"), pose["shin"]) + limb("leg")) + limb("")
            + turn("arm", turn("hand", limb("hand")) + limb("arm")))


def suit_svg(layer, floating=False):
    """The spaceman of profiles/dashboard/src/suit.json, in four drawings of one colour each, so SimHub can recolour
    them: a solid shape in the colour of the screen, which hides the floor and the stars behind the suit, the body
    and the visor in the theme's colour, the outline in the colour of the player's health."""
    # The floating suit is shown smaller, so its outline is drawn thicker.
    line = f'fill="none" stroke="{TX}" stroke-width="{3.6 if floating else 2.4}" stroke-linejoin="round"'
    faint = f'fill="{T}" fill-opacity="0.26"'
    solid = f'fill="#{BG[3:]}"'
    style = {"solid": {"plate": solid, "fill": solid},
             "body": {"plate": faint, "fill": faint,
                      "detail": f'fill="none" stroke="{T}" stroke-opacity="0.55" stroke-width="1.3"',
                      "glow": f'fill="none" stroke="{T}" stroke-width="4" stroke-linecap="round"'},
             "line": {"plate": line, "line": line, "solid": f'fill="{TX}"',
                      "hose": f'fill="none" stroke="{TX}" stroke-width="5"'},
             "visor": {"visor": f'fill="{T}"'}}[layer]
    half, whole = ("".join(f'<path d="{d}" {style[kind]}/>' for kind, d, *_ in SUIT[part] if kind in style)
                   for part in ("half", "whole"))
    if floating:   # in a 640 by 640 box, tilted around the chest
        right, left = (suit_side(SUIT["half"], style, pose) for pose in GLIDING)
        return (f'<g transform="translate(320,320) rotate({GLIDE_TILT}) translate(0,-200)">'
                f'<g>{right}</g><g transform="scale(-1,1)">{left}</g>{whole}</g>')
    return f'<g transform="translate(130,5)"><g>{half}</g><g transform="scale(-1,1)">{half}</g>{whole}</g>'


def ship_file(start, end=""):
    """Formula for the drawing of the ship being flown: its model, else its maker's ship, else the neutral one.
    A maker chosen by hand in the plugin shows that maker's ship, whatever is flown."""
    words = sorted(((w, name) for name, m in SHIP_MODELS.items() for w in m["match"]), key=lambda p: -len(p[0]))
    makers = {name: ship["prefix"].lower() + "_" for name, ship in SHIPS.items()}
    return (f"var makers = {json.dumps(makers)}, words = {json.dumps(words)}, "
            f"theme = $prop('SCTelemetry.Theme'), flown = ('' + ({P('vehicle.state.class_name')} || '')).toLowerCase(); "
            f"var id = makers[theme] ? theme : 'origin'; "
            f"if (!makers[theme] || flown.indexOf(makers[theme]) === 0) "
            f"for (var i = 0; i < words.length; i++) if (flown.indexOf(words[i][0]) >= 0) {{ id = words[i][1]; break; }} "
            f"return '{start}' + id + '{end}.svg';")


def flames_svg(length, ship):
    out = []
    for x, y, w in ship["engines"]:
        size = length if x else length * 0.75
        for cx in sorted({x, -x}):
            out.append(f'<path d="M{cx - w},{y} Q{cx},{y + size * 2:.0f} {cx + w},{y} Z" '
                       f'fill="{HI}" fill-opacity="0.85"/>')
    return fit_ship(ship) + "\n".join(out) + "</g>"


def corners_svg(color, level):
    """A mark in each corner of the screen. The shape says the level too, so colour is never the only sign:
    0 calm, short and thin; 1 warning, longer, with the corner filled; 2 critical, with a second line inside."""
    down, across = ((64, 100), (110, 190), (110, 190))[level]
    lines, out = ((8, .1), (2, .8)) if level == 0 else ((14, .12), (9, .2), (3, 1)), []
    for x, y, a, b in ((14, 14, 1, 1), (1266, 14, -1, 1), (14, 706, 1, -1), (1266, 706, -1, -1)):
        paths = [(f"M{x},{y + down * b} V{y + 22 * b} L{x + 22 * a},{y} H{x + across * a}", lines)]
        if level == 2:
            paths.append((f"M{x + 10 * a},{y + 80 * b} V{y + 26 * b} L{x + 26 * a},{y + 10 * b} H{x + 140 * a}", ((3, .8),)))
        out += [f'<path d="{d}" fill="none" stroke="{color}" stroke-width="{w}" stroke-opacity="{o}"/>' for d, ws in paths for w, o in ws]
        if level:
            out.append(f'<polygon points="{x - 2 * a},{y - 2 * b} {x + 14 * a},{y - 2 * b} {x - 2 * a},{y + 14 * b}" fill="{color}"/>')
    return "\n".join(out)


def edges_svg(color, depth=260):
    """A faint glow along the four edges of the screen. It fades out on a curve, so it has no visible border."""
    stops = "".join(f'<stop offset="{i / 8}" stop-color="{color}" stop-opacity="{.34 * (1 - i / 8) ** 2.6:.3f}"/>' for i in range(9))
    sides = (("l", 0, 0, 1, 0, 0, 0, depth, 720), ("r", 1, 0, 0, 0, 1280 - depth, 0, depth, 720),
             ("t", 0, 0, 0, 1, 0, 0, 1280, depth), ("b", 0, 1, 0, 0, 0, 720 - depth, 1280, depth))
    return "\n".join(
        f'<defs><linearGradient id="{i}" x1="{x1}" y1="{y1}" x2="{x2}" y2="{y2}">'
        f'{stops}</linearGradient></defs>'
        f'<rect x="{x}" y="{y}" width="{w}" height="{h}" fill="url(#{i})"/>' for i, x1, y1, x2, y2, x, y, w, h in sides)


def glow_arc(r, middle, color):
    """An arc that is brightest in its middle and thins out at both ends. middle None draws the whole circle."""
    out = []
    for half, width, opacity in ((44, 5, .35), (36, 12, .3), (27, 22, .3), (17, 12, .6), (12, 5, 1)):
        if middle is None:
            out.append(f'<circle cx="320" cy="320" r="{r}" fill="none" stroke="{color}" stroke-width="{width}" '
                       f'stroke-opacity="{opacity * .6:.2f}"/>')
            continue
        (x1, y1), (x2, y2) = polar(320, 320, r, middle - half), polar(320, 320, r, middle + half)
        out.append(f'<path d="M{x1:.1f},{y1:.1f} A{r},{r} 0 0 1 {x2:.1f},{y2:.1f}" fill="none" stroke="{color}" '
                   f'stroke-width="{width}" stroke-opacity="{opacity}"/>')
    return "\n".join(out)


# ---------------------------------------------------------------- shared parts

def tunnel():
    """The quantum tunnel, behind everything. Aligning plays the slow loop, travelling the fast one.
    It follows the spool, and gives way to any alert."""
    def loop(name, file, rule):
        return item("VideoItem", name, 0, 0, 1280, 720,
                    js("Opacity", f"var p = {PHASE}; return (!{ALERT} && {rule}) ? Math.min(60, (p == 'COOLDOWN' ? 1 - {SPOOL} : {SPOOL}) * 60) : 0;"),
                    Opacity=0.0, WebMVideo=file + ".webm", MP4VideoFallback=file + ".mp4", LoopVideo=True)
    return [loop("TunnelSlow", "tunnel_slow", "(p == 'ALIGNING' || p == 'COOLDOWN')"),
            loop("TunnelFast", "tunnel_fast", "p == 'TRAVELING'")]


def jump_flash():
    """One white flash, under a second, at the moment the spool ends and the jump starts. Never repeated."""
    return [rect("JumpFlash", 0, 0, 1280, 720, "#FFFFFFFF", js(
        "Opacity", f"var t = {N('Jump')}; return t > 0 ? 90 * Math.pow(1 - t, 2.2) : 0;"), Opacity=0.0)]


def centred(script, size, opacity):
    """Bindings for a drawing that grows or shrinks around the centre of the rings."""
    return {**js("Width", f"{script} return {size};"), **js("Height", f"{script} return {size};"),
            **js("Left", f"{script} return {CX} - ({size}) / 2;"), **js("Top", f"{script} return {CY} - ({size}) / 2;"),
            **js("Opacity", f"{script} return Math.max(0, Math.min(100, {opacity}));")}


CLOCK = "var t = Date.now() / 1000 % 60, wave = 0.5 - 0.5 * Math.cos(t * 2 * Math.PI);"  # one soft wave a second


def at_rest(event, items):
    """The plugin's event (Hit, Explosion) plays for a few seconds, then nobody sees these items: until the next one their
    formulas stop at the first step, and give the item's own place and its opacity, 0."""
    for entry in items:
        assert entry["Opacity"] == 0, entry["Name"]
        for key in ("Left", "Top", "Width", "Height", "Opacity"):
            if key in entry.get("Bindings", {}):
                formula = entry["Bindings"][key]["Formula"]
                formula["Expression"] = f"if (!({P(event)} > 0)) return {entry[key]:g}; {formula['Expression']}"
    return items


def impact():
    """One hit, 1.2 seconds: the struck side lights up and the light spreads outwards. On the shield it has the
    theme's colour. On the hull it is red, with a shock ring. Fragments fly off and the ship shakes (see SHAKE)."""
    h = f"var h = {N('Hit')}, fade = h > 0 ? Math.pow(1 - h, 1.6) : 0, go = 1 - Math.pow(1 - h, 3);"
    hull, side = f"{N('HitHull')} > 0", f"('' + {P('HitSide')})"
    out = [svg("ImpactRing", "impact_ring.svg", f'<circle cx="320" cy="320" r="314" fill="none" stroke="{C}" '
               'stroke-width="5"/>', 320, 25, 640, 640, centred(h, "380 + 560 * go", f"({hull}) ? 90 * fade : 0"), Opacity=0.0)]
    for name, middle in (("front", 0), ("right", 90), ("back", 180), ("left", 270), ("", None)):
        for kind, color, rule in (("shield", HI, f"!({hull})"), ("hull", C, hull)):
            key = f"{name or 'all'}_{kind}"
            out.append(svg(f"Impact_{key}", f"impact_{key}.svg", glow_arc(SHIELD_EDGE - 4, middle, color), 320, 25, 640, 640,
                           centred(h, "636 + 50 * go", f"({rule} && {side} == '{name}') ? 150 * fade : 0"), Opacity=0.0))
    # A burst on the struck side, and fragments thrown off it. Without a side: no burst, fragments all around.
    h += f" var side = {{front: 0, right: 90, back: 180, left: 270}}[{side}], hull = {hull};"
    spot = h + " var a = (side || 0) * Math.PI / 180, s = 50 + 190 * go;"
    for kind, color, rule in (("shield", HI, "!hull"), ("hull", "#FF9A3C", "hull")):
        stops = "".join(f'<stop offset="{o}" stop-color="{color if o or kind == "shield" else "#FFF3DC"}" stop-opacity="{v}"/>'
                        for o, v in ((0, 1), (.25, .7), (.55, .22), (1, 0)))
        ball = (f'<defs><radialGradient id="b" cx="0.5" cy="0.5" r="0.5">{stops}</radialGradient></defs>'
                '<circle cx="100" cy="100" r="100" fill="url(#b)"/>')
        out.append(svg(f"Burst_{kind}", f"burst_{kind}.svg", ball, CX - 100, CY - 100, 200, 200, {
            **js("Width", spot + " return s;"), **js("Height", spot + " return s;"),
            **js("Left", spot + f" return {CX} + {SHIELD_EDGE - 4} * Math.sin(a) - s / 2;"),
            **js("Top", spot + f" return {CY} - {SHIELD_EDGE - 4} * Math.cos(a) - s / 2;"),
            **js("Opacity", spot + f" return (h > 0 && side != null && {rule}) ? 100 * Math.pow(1 - h, 2.4) : 0;")}, Opacity=0.0))
    for i in range(16):
        far, size, spread = 70 + i * 83 % 190, 5 + i * 5 % 9, (i * 47 % 17 - 8) * 5.5
        corners = " ".join(f"{16 + size * (.6 + (i + k) % 3 * .3) * math.cos(k * 1.5 + i):.1f},"
                           f"{16 + size * (.35 + (i * k) % 3 * .25) * math.sin(k * 1.5 + i):.1f}" for k in range(4))
        go = (h + f" var a = (side == null ? {i * 22.5} : side + {spread}) * Math.PI / 180, d = 186 + {far} * (hull ? 1 : 0.6) * go;")
        out.append(svg(f"Chip{i}", f"chip{i}.svg", f'<polygon points="{corners}" fill="#FFFFFF"/>', CX - 16, CY - 16, 32, 32, {
            **js("Left", go + f" return {CX - 16} + d * Math.sin(a);"),
            **js("Top", go + f" return {CY - 16} - d * Math.cos(a);"),
            **js("FillColor", f"return {hull} ? '#FF{'FFB066' if i % 3 else 'FFE9B0'}' : '{BRIGHT}';"),
            **js("Opacity", go + f" return h > 0 ? 100 * Math.pow(1 - h, {1 + i % 3 * .5}) : 0;")},
            Opacity=0.0, UseFillColor=True, FillMode=0, FillColor=BRIGHT))
    return at_rest("Hit", out)


SHAKE = (f"var h = {N('Hit')}; return {CX - 80} + (h > 0 ? ({N('HitHull')} > 0 ? 12 : 4) "
         "* Math.pow(1 - h, 2) * Math.sin(h * 45) : 0);")


def closing_in():
    """Missile: two sets of arrowheads close in on the ship, one second each, and the marks around it answer.
    They come from everywhere at once, because the game does not say where the missile is."""
    heads, marks, r = [], [], SHIELD_EDGE + 13
    for a in (45, 135, 225, 315):
        (x, y), (x1, y1), (x2, y2) = polar(320, 320, 268, a), polar(320, 320, 296, a - 5), polar(320, 320, 296, a + 5)
        heads += [f'<path d="M{x1:.1f},{y1:.1f} L{x:.1f},{y:.1f} L{x2:.1f},{y2:.1f}" fill="none" stroke="{W}" '
                  f'stroke-width="{w}" stroke-opacity="{o}" stroke-linejoin="round"/>' for w, o in ((14, .25), (5, 1))]
        (x1, y1), (x2, y2) = polar(320, 320, r, a - 9), polar(320, 320, r, a + 9)
        marks += [f'<path d="M{x1:.1f},{y1:.1f} A{r},{r} 0 0 1 {x2:.1f},{y2:.1f}" fill="none" stroke="{W}" '
                  f'stroke-width="{w}" stroke-opacity="{o}"/>' for w, o in ((14, .25), (5, 1))]
    out = [svg("LockMarks", "lock_marks.svg", "\n".join(marks), 320, 25, 640, 640,
               js("Opacity", f"{CLOCK} return {MISSILE} ? 45 + 55 * wave : 0;"), Opacity=0.0)]
    for i in (0, 1):
        go = f"{CLOCK} var u = (t / 2 + {i / 2}) % 1;"
        out.append(svg(f"Closing{i}", "lock_heads.svg", "\n".join(heads), 320, 25, 640, 640,
                       centred(go, "790 - 290 * u * u", f"{MISSILE} ? 100 * Math.sin(Math.PI * u) : 0"), Opacity=0.0))
    return out


def low_air():
    """Out of the ship, in air nobody can breathe, with little oxygen left: the edges breathe and a banner says it.
    Amber, then red: the limits of the oxygen ring, and of profiles/ambient-lights/src/6-low-air.js."""
    now, top = N("actor.vitals.oxygen.current"), N("actor.vitals.oxygen.max")
    alarm = f"({LIVE} && {OUTSIDE} && !({N('actor.environment.breathable_atmosphere')} > 0) && {top} > 0 && {now} / {top} < 0.5)"
    last = f"({now} / {top} < 0.25)"
    slab = '<polygon points="0,0 328,0 312,40 16,40" fill="{}"/>'
    out = []   # ten pixels above the ship's banners: the suit drifts, and its helmet must stay clear
    for name, file, color, condition in (("Low", "missile", W, f"({alarm} && !{last})"), ("Last", "hit", C, f"({alarm} && {last})")):
        out += [svg(f"Air{name}Edges", f"edges_{file}.svg", edges_svg(color), bindings=js(
                    "Opacity", f"{CLOCK} return {condition} ? 25 + 45 * wave : 0;"), Opacity=0.0),
                svg(f"Air{name}Banner", f"banner_{file}.svg", slab.format(color), 476, 94, 328, 40, show(condition))]
    return out + [text("AirText", 476, 94, 328, 40, "", 25, BG, 1, "Bold", {
        **js("Text", f"{last} ? '{GAP}AIR VERY LOW' : '{GAP}LOW AIR'"), **show(alarm)}),
        sign("AirAlarmSign", 0, 94, 40, 25, BG, alarm, **js("Left", f"{last} ? {centred_sign('AIR VERY LOW', 25)} : {centred_sign('LOW AIR', 25)}"))]


def sight_svg(color, clear, edge):
    """What too much G does to the sight: clear in the middle, more and more colour towards the edges."""
    stops = "".join(f'<stop offset="{clear + (1 - clear) * i / 6:.3f}" stop-color="{color}" stop-opacity="{edge * (i / 6) ** 1.5:.3f}"/>' for i in range(7))
    return (f'<defs><radialGradient id="g" cx="0.5" cy="0.48" r="0.62">{stops}</radialGradient></defs>'
            '<rect x="0" y="0" width="1280" height="720" fill="url(#g)"/>')


def sight():
    """A hard pull darkens the edges, a hard push reddens them, as slowly as GStrain moves. Behind the corners and the keys."""
    return [svg("Blackout", "sight_dark.svg", sight_svg("#000000", .3, .72), bindings=js("Opacity", f"return {LIVE} ? 100 * Math.max(0, {STRAIN}) : 0;"), Opacity=0.0),
            svg("Redout", "sight_red.svg", sight_svg(C, .28, .62), bindings=js("Opacity", f"return {LIVE} ? 100 * Math.max(0, -{STRAIN}) : 0;"), Opacity=0.0)]


def g_force():
    """The words for sight(). The banner says RISK, because the game does not send what the pilot sees. A hit or a missile
    takes its place."""
    slab = '<polygon points="0,0 328,0 312,40 16,40" fill="{}"/>'
    banner = f"return {STRAINED} ? Math.min(100, Math.abs({STRAIN}) * 400) : 0;"
    return [svg("DarkBanner", "banner_missile.svg", slab.format(W), 476, BANNER_Y, 328, 40, {**js("Opacity", banner), **show(f"{STRAINED} && {STRAIN} > 0")}, Opacity=0.0),
            svg("RedBanner", "banner_hit.svg", slab.format(C), 476, BANNER_Y, 328, 40, {**js("Opacity", banner), **show(f"{STRAINED} && {STRAIN} < 0")}, Opacity=0.0),
            text("SightText", 476, BANNER_Y, 328, 40, "", 25, BG, 1, "Bold",
                 {**js("Text", f"{STRAIN} > 0 ? '{GAP}BLACKOUT RISK' : '{GAP}REDOUT RISK'"), **js("Opacity", banner), **show(STRAINED)}),
            sign("SightSign", 0, BANNER_Y, 40, 25, BG, STRAINED, **js("Opacity", banner), **js(
                "Left", f"{STRAIN} > 0 ? {centred_sign('BLACKOUT RISK', 25)} : {centred_sign('REDOUT RISK', 25)}"))]


def alerts():
    """Edge glow and one banner, in a soft wave (the corners are corners()). A hit wins over a missile, and both win
    over low hull."""
    missile = f"({MISSILE} && !{HIT})"
    punch = f"{CLOCK} var h = {N('Hit')}, fade = h > 0 ? Math.pow(1 - h, 1.6) : 0;"
    slab = '<polygon points="0,0 328,0 312,40 16,40" fill="{}"/>'
    low = f"{LIVE} && {N('derived.hull_low')} > 0 && !{ALERT} && !{STRAINED}"
    outline = f'<polygon points="2,2 326,2 311,38 17,38" fill="#05080C" stroke="{C}" stroke-width="2.5"/>'
    # The edges swell with a hull impact over a fifth of a second, then breathe while the ship's hit light stays on.
    flare = f"({N('HitHull')} > 0 ? 100 * fade * Math.min(1, h / 0.17) : 0)"
    out = [svg("HitEdges", "edges_hit.svg", edges_svg(C), bindings=js(
               "Opacity", f"{punch} return Math.min(100, Math.max({flare}, {HIT} ? 25 + 20 * wave : 0));"), Opacity=0.0),
           svg("MissileEdges", "edges_missile.svg", edges_svg(W), bindings=js(
               "Opacity", f"{CLOCK} return {missile} ? 25 + 45 * wave : 0;"), Opacity=0.0)]
    out += closing_in() + impact()
    # Hit: three arrowheads on each side of the banner; the light runs inwards.
    for i in range(3):
        for flip, x in ((False, 400 + i * 22), (True, 862 - i * 22)):
            d = "M15,3 L4,20 L15,37" if flip else "M3,3 L14,20 L3,37"
            run = f"{CLOCK} return {HIT} ? 15 + 85 * Math.pow(Math.max(0, Math.cos((t - {i * .18:.2f}) * 2 * Math.PI)), 2) : 0;"
            way = "left" if flip else "right"
            out.append(svg(f"Run_{way}{i}", f"run_{way}.svg", f'<path d="{d}" fill="none" stroke="{C}" '
                           'stroke-width="5"/>', x, BANNER_Y, 18, 40, js("Opacity", run), Opacity=0.0))
    # The ship's light gives no side and no target: those come from the last impact.
    words = (f"var side = ('' + {P('HitSide')}).toUpperCase(); return {HIT} ? ({N('HitHull')} > 0 ? 'HULL HIT' : 'SHIELD HIT') "
             f"+ (side ? '  ·  ' + side : '') : '{GAP}MISSILE WARNING';")
    return out + [
        svg("HitBanner", "banner_hit.svg", slab.format(C), 476, BANNER_Y, 328, 40, show(HIT)),
        svg("MissileBanner", "banner_missile.svg", slab.format(W), 476, BANNER_Y, 328, 40, show(missile)),
        svg("BannerFlash", "banner_flash.svg", slab.format("#FFFFFF"), 476, BANNER_Y, 328, 40,
            js("Opacity", f"{punch} return {HIT} ? 85 * fade : 0;"), Opacity=0.0),
        text("AlertText", 476, BANNER_Y, 328, 40, "", 25, BG, 1, "Bold", {**js("Text", words), **show(ALERT)}),
        sign("MissileSign", centred_sign("MISSILE WARNING", 25), BANNER_Y, 40, 25, BG, missile),
        svg("LowBanner", "banner_low.svg", outline, 476, BANNER_Y, 328, 40, show(low)),
        text("LowText", 476, BANNER_Y, 328, 40, GAP + "HULL LOW", 24, CRITICAL, 1, "Bold", show(low)),
        sign("LowSign", centred_sign("HULL LOW", 24), BANNER_Y, 40, 24, CRITICAL, low),
    ]


def explosion():
    """Four seconds when the pilot dies or the hull reaches zero: one flash, a fireball, two shock rings,
    flying debris, then a dark screen. One flash only, never a strobe. Drawn last, over everything.
    The plugin's Explosion value runs from 0 to 1 once, and stays 0 the rest of the time."""
    t = f"var t = {N('Explosion')} * 4; "

    def grow(size, start, opacity):
        """Grows from the centre, fast then slow. start is in seconds; opacity is a formula of u, 0 to 1."""
        u = t + f"var u = Math.max(0, Math.min(1, (t - {start}) / 1.8)); var s = 30 + {size} * (1 - Math.pow(1 - u, 3)); "
        return {**js("Width", u + "return s;"), **js("Height", u + "return s;"),
                **js("Left", u + f"return {CX} - s / 2;"), **js("Top", u + f"return {CY} - s / 2;"),
                **js("Opacity", u + f"return t > {start} ? Math.max(0, Math.min(100, {opacity})) : 0;")}

    stops = "".join(f'<stop offset="{o}" stop-color="{c}" stop-opacity="{a}"/>' for o, c, a in (
        (0, "#FFFFFF", 1), (.18, "#FFE9B0", 1), (.4, "#FF9A3C", .9), (.68, "#E5484D", .5), (1, "#E5484D", 0)))
    ball = (f'<defs><radialGradient id="f" cx="0.5" cy="0.5" r="0.5">{stops}</radialGradient></defs>'
            '<circle cx="400" cy="400" r="400" fill="url(#f)"/>')
    ring = '<circle cx="400" cy="400" r="392" fill="none" stroke="{}" stroke-width="{}"/>'
    out = [rect("BoomDark", 0, 0, 1280, 720, "#FF05080C", js(
               "Opacity", t + "return t <= 0 ? 0 : t < 3.4 ? Math.min(94, t * 300) : Math.max(0, 94 * (4 - t) / 0.6);"),
               Opacity=0.0),
           svg("BoomBall", "boom_ball.svg", ball, 600, 305, 800, 800, grow(1300, 0, "110 * (1 - u)"), Opacity=0.0),
           svg("BoomRing1", "boom_ring1.svg", ring.format("#FFE9B0", 8), 600, 305, 800, 800,
               grow(1500, 0.05, "120 * (1 - u)"), Opacity=0.0),
           svg("BoomRing2", "boom_ring2.svg", ring.format(C, 4), 600, 305, 800, 800,
               grow(1100, 0.35, "100 * (1 - u)"), Opacity=0.0)]
    for i in range(16):
        a, far, size = math.radians(i * 137.5), 300 + i * 97 % 340, 14 + i * 7 % 22
        corners = " ".join(f"{20 + size * (.5 + (i + k) % 3 * .25) * math.cos(k * 1.4 + i):.1f},"
                           f"{20 + size * (.4 + (i * k) % 3 * .2) * math.sin(k * 1.4 + i):.1f}" for k in range(4))
        shard = f'<polygon points="{corners}" fill="#FF9A3C" fill-opacity="0.35" stroke="#FFE9B0" stroke-width="1.5"/>'
        go = t + "var d = 1 - Math.pow(1 - Math.min(1, t / 3), 3); "
        out.append(svg(f"BoomShard{i}", f"boom_shard{i}.svg", shard, CX - 20, CY - 20, 40, 40, {
            **js("Left", go + f"return {CX - 20} + {math.cos(a) * far:.0f} * d;"),
            **js("Top", go + f"return {CY - 20} + {math.sin(a) * far * .62:.0f} * d;"),
            **js("Opacity", go + "return t > 0 ? Math.max(0, 100 * (1 - t / 2.8)) : 0;")}, Opacity=0.0))
    words = "return t < 1 ? 0 : t < 3.4 ? Math.min(100, (t - 1) * 200) : Math.max(0, 100 * (4 - t) / 0.6);"
    return at_rest("Explosion", out + [
        rect("BoomFlash", 0, 0, 1280, 720, "#FFFFF3DC", js(
            "Opacity", t + "return t > 0 && t < 0.6 ? 100 * Math.pow(1 - t / 0.6, 2) : 0;"), Opacity=0.0),
        text("BoomText", 240, CY - 50, 800, 70, "CONTACT LOST", 58, CRITICAL, 1, "Bold", js("Opacity", t + words),
             Opacity=0.0),
        text("BoomSub", 240, CY + 22, 800, 30, "NO SIGNAL FROM THE PILOT", 22, MUTED, 1,
             bindings=js("Opacity", t + words), Opacity=0.0)])


# The tabs: small keys tucked into the bottom right corner mark, 10 px inside its critical line, with the same cut.
# The row ends where the columns end, clear of the corner marks when an alarm makes them longer.
TAB_W, TAB_H, TAB_STEP, TAB_X, TAB_Y = 78, 24, 82, 824, 658


def tab_svg(on):
    key = f"M1,{TAB_H - 1} V11 L11,1 H{TAB_W - 1} V{TAB_H - 11} L{TAB_W - 11},{TAB_H - 1} Z"
    return (f'<path d="{key}" fill="{T}" fill-opacity="{.22 if on else .04}" stroke="{T}" '
            f'stroke-opacity="{1 if on else .32}" stroke-width="{2 if on else 1.3}"/>')


# The keys at the bottom right: label, the view it holds, the plugin's action. See HudKeys in plugin/SCTelemetry.cs.
KEYS = (("AUTO", "auto", "HudAuto"), ("FLIGHT", "ship", "HudFlight"), ("QUANTUM", "quantum", "HudQuantum"),
        ("COMBAT", "combat", "HudCombat"), ("SYSTEMS", "systems", "HudSystems"))


def navigation():
    """The bright key is the player's choice. On AUTO, the name of the view on screen is lit too, without a frame.
    Out of a ship there is nothing to choose, so the keys go."""
    out = []
    for i, (label, view, _) in enumerate(KEYS):
        x = TAB_X + i * TAB_STEP
        held = f"(({P('ViewChoice')} || 'auto') == '{view}')"
        shown = f"({VIEW} == '{'landing' if view == 'ship' else view}' || {VIEW} == '{view}')"
        out += [svg(f"KeyOff{i}", "tab_off.svg", tab_svg(False), x, TAB_Y, TAB_W, TAB_H, show(f"!{held}")),
                svg(f"KeyOn{i}", "tab_on.svg", tab_svg(True), x, TAB_Y, TAB_W, TAB_H, show(held)),
                text(f"Key{i}", x, TAB_Y, TAB_W, TAB_H, label, 13, MUTED, 1, "Bold",
                     js("TextColor", f"{held} ? '{BRIGHT}' : {shown} ? '{ACCENT}' : '{MUTED}'"))]
    return only(ABOARD, out) + size_key("LARGE", 50, TAB_Y, TAB_W, TAB_H, 13) + [
        text("Footer", 140, 661, 460, 18, FOOTER, 11, MUTED),
        text("NoSignal", 50, 32, 330, 30, "NO SIGNAL  ·  start the bridge or the demo", 17, WARNING, 0, "Bold", show(f"!{LIVE}"))]


def size_key(label, x, y, w, h, size):
    """The key at the bottom left: it names the other size, and is there on foot too."""
    cut = h * .4
    shape = f"M1,{h - 1} V{cut + 1:.0f} L{cut + 1:.0f},1 H{w - 1} V{h - 1 - cut:.0f} L{w - 1 - cut:.0f},{h - 1} Z"
    return [svg("SizeKey", f"key_size_{w}.svg", f'<path d="{shape}" fill="{T}" fill-opacity=".04" stroke="{T}" stroke-opacity=".4" '
                'stroke-width="1.5"/>', x, y, w, h), text("SizeName", x, y, w, h, label, size, ACCENT, 1, "Bold")]


def size_button(target, x, y, w, h):
    """Changes the page on this screen only."""
    behavior = "SimHub.Plugins.OutputPlugins.GraphicalDash.Behaviors.Buttons.GotoScreenBehavior, SimHub.Plugins"
    return [item("ButtonItem", "SizeButton", x, y, w, h, IsEnabled=True, PressedOpacity=100, TriggerAction="None", ButtonStyle=0,
                 Behavior={"$type": behavior, "Settings": {"ScreenId": screen_id(target), "DisableButtonIfCurrentScreen": True,
                                                           "ClearNavigationHistory": True}})]


def key_buttons():
    """Invisible touch areas over the keys. They must be the last items: anything above them, even at zero opacity,
    takes the touch."""
    return [item("ButtonItem", f"KeyButton{i}", TAB_X - 2 + i * TAB_STEP, 648, TAB_STEP, 50, show(ABOARD), IsEnabled=True,
                 PressedOpacity=100, TriggerAction="SCTelemetry." + action, ButtonStyle=0)
            for i, (_, _, action) in enumerate(KEYS)] + size_button("LARGE", 30, 636, 114, 70)


def phases(y=610):
    """The three quantum phases as linked arrows; the running one lights up."""
    out = [text("PhaseTitle", 540, y - 26, 200, 22, "QUANTUM DRIVE", 15, MUTED, 1)]
    arrow = '<polygon points="0,0 128,0 142,16 128,32 0,32 14,16" fill="{}" fill-opacity="{}"/>'
    steps = (("ALIGNING", "ALIGN", W), ("TRAVELING", "TRAVEL", T), ("COOLDOWN", "COOL", "#8B96A5"))
    for i, (state, label, color) in enumerate(steps):
        x, on = 425 + i * 145, f"{PHASE} == '{state}'"
        out += [svg(f"Phase{label}Off", "phase_off.svg", arrow.format(T, .14), x, y, 142, 32),
                svg(f"Phase{label}On", f"phase_{label.lower()}.svg", arrow.format(color, 1), x, y, 142, 32, show(on)),
                text(f"Phase{label}", x + 14, y, 114, 32, label, 18, MUTED, 1, "Bold",
                     js("TextColor", f"({on}) ? '{BG}' : '{MUTED}'"))]
    return out


# What stands left and right of the ship. An older plugin has no View: plain flight stays.
VIEW = f"({P('View')} || 'ship')"
LEFT, RIGHT, SIDE = 50, 980, 250


def panel(views, items, slide=0):
    """Items of one or more views. When the view changes, those of the old one leave towards the edge (slide: -1 left, 1 right)
    and those of the new one come in from there, from top to bottom. The two overlap a little, and each starts and ends
    softly. An item both views share does not move. Between two changes the formulas stop early: on or off is all there is."""
    listed = "|" + "|".join(views.split()) + "|"
    for entry in items:
        later = max(0, entry["Top"] - 44) / 600 * .2
        on = f"'{listed}'.indexOf('|' + {VIEW} + '|') >= 0"
        still = f"var p = {N('ViewChange')}; if (!(p > 0)) return "
        c = (f"var on = {on}, "
             f"was = '{listed}'.indexOf('|' + {P('ViewFrom')} + '|') >= 0, "
             f"c = on ? (!was ? Math.max(0, Math.min(1, (p - {.2 + later:.3f}) / .55)) : 1) : was ? Math.max(0, 1 - p / .4) : 0; "
             "c = c * c * (3 - 2 * c); ")
        bindings = entry.setdefault("Bindings", {})
        assert "Left" not in bindings and "Opacity" not in bindings, entry["Name"]
        if slide:
            bindings.update(js("Left", f"{still}{entry['Left']:g}; {c}return {entry['Left']:g} + {24 * slide} * (1 - c);"))
        bindings.update(js("Opacity", f"{still}{on} ? 100 : 0; {c}return 100 * c;"))
        # Hidden, not only faded: what nobody sees costs nothing to draw.
        own = bindings["Visible"]["Formula"]["Expression"] if "Visible" in bindings else "return 1;"
        bindings.update(js("Visible", f"var p = {N('ViewChange')}; if (!(p > 0)) {{ if (!({on})) return 0; }} else {{ {c}if (c <= 0) return 0; }} {own}"))
    return items


def fact(name, x, y, label, value, size=46, h=0, color=None, w=SIDE, wrap=False):
    """A title, a line, and one value under it. value: a formula for the text."""
    return heading(name + "Head", x, y, w, label) + [
        text(name, x, y + 34, w, h or size * 1.3, "--", size, TEXT, 0, "Bold",
             {**js("Text", value), **(js("TextColor", color) if color else {})}, wrap=wrap)]


def rows(name, x, y, entries, step=34, size=18):
    """Lines of a label and a value: (label, formula for the text, formula for the colour or None)."""
    out = []
    for i, (label, value, color) in enumerate(entries):
        out += [text(f"{name}{i}Label", x, y + i * step, SIDE - 80, 28, label, 16, MUTED),
                text(f"{name}{i}", x + SIDE - 130, y + i * step, 130, 28, "--", size, TEXT, 2, "Bold",
                     {**js("Text", value), **(js("TextColor", color) if color else {})})]
    return out


ASSISTS = (("COUPLED", "ifcs_coupled"), ("G-SAFE", "ifcs_g_safe"), ("GRAV", "ifcs_gravity_compensation"),
           ("CRUISE", "ifcs_cruise_mode"), ("LIMIT", "ifcs_speed_limiter"), ("PROX", "ifcs_proximity_assist"),
           ("STAB", "ifcs_stability"), ("ESP", "ifcs_esp"))


def assists():
    """The flight assists, a mirror of the warnings on the left. On: a filled tile with a lit bar under the name.
    Off: an empty frame without the bar, so the colour is never the only sign."""
    left, w, h = 1230 - 322, 76, 42
    frame = f'<path d="{cut_tile(w, h, 1)}" fill="{T}" fill-opacity="%s" stroke="{T}" stroke-opacity="%s" stroke-width="1.5"/>'
    # One colour only, or the drawing would not follow the ship's maker.
    bar = f'<rect x="{w / 2 - 13:g}" y="{h - 9}" width="26" height="3" fill="{T}"/>'
    out = heading("AssistHead", left, 506, 322, "FLIGHT ASSISTS")
    for i, (label, path) in enumerate(ASSISTS):
        x, y, state = left + i % 4 * 82, 546 + i // 4 * 50, on_off(f"vehicle.state.flight.settings.{path}.active")
        out += [svg(f"AssistOff{i}", "assist_off.svg", frame % (0, .28), x, y, w, h, show(f"{state} != 1")),
                svg(f"AssistOn{i}", "assist_on.svg", frame % (.24, .9) + bar, x, y, w, h, show(f"{state} == 1")),
                text(f"Assist{i}", x, y - 2, w, h, label, 14, MUTED, 1, "Bold", js("TextColor", f"{state} == 1 ? '{BRIGHT}' : '{MUTED}'"))]
    return out


def flight_view():
    fuel = [e for i, (path, label) in enumerate((("hydrogen_fuel", "H2"), ("quantum_fuel", "QT"), ("boost.reserves", "BST")))
            for e in column("Fuel" + label, 1090 + i * 52, 76, N(FLIGHT + path), label, 15)]
    warnings = [e for i, code in enumerate(("pwr", "wpn", "thr", "shld", "cool", "qdrv", "radr", "prox")) for e in tile("Warn_" + code, LEFT + i % 4 * 82, 546 + i // 4 * 50, 76, code.upper(), annunciator(code), 17, 42)]
    return (panel("ship", chart("GForce", LEFT, 44, 280, 130, N(FLIGHT + "g_meter.current"), -8, 8, "G-FORCE",
                                color=f"{STRAIN} > .05 ? '{WARNING}' : {STRAIN} < -.05 ? '{CRITICAL}' : '{TEXT}'")
                  + heading("WarningsHead", LEFT, 506, 322, "WARNINGS") + warnings, -1)
            + panel("ship", number("Boost", 915, 312, 140, 50, N(FLIGHT + "boost.output"), "BOOST", "%", scale=100) + fuel, 1)
            + panel("ship landing", assists(), 1)
            + panel("ship landing combat", number("Speed", 120, 292, 200, 78, N(FLIGHT + "speed"), "SPEED  M/S"), -1))


def landing_view():
    # With no ground below, the game sends the largest number it has (3.4e38), not 0: a height to show is far under 1e30.
    gear = f"('' + {P('vehicle.state.flight.state.gear')})"
    down = f"{N('vehicle.state.flight.state.is_landed')} > 0"
    return (panel("landing",
                  fact("Height", LEFT, 44, "HEIGHT ABOVE GROUND", f"var a = {N(FLIGHT + 'radar_altitude')}; return a <= 0 || a > 1e30 ? '--' : "
                       "a > 10000 ? (a / 1000).toFixed(1) + ' km' : a.toFixed(0) + ' m';", 70)
                  + fact("Climb", LEFT, 546, "CLIMB OR DESCENT", f"var v = {N(FLIGHT + 'vertical_speed_indicator')}; return "
                         "(v > 0.5 ? '▲ ' : v < -0.5 ? '▼ ' : '') + Math.abs(v).toFixed(0) + ' m/s';"), -1)
            + panel("landing",
                    fact("Gear", RIGHT, 44, "LANDING GEAR", f"var g = {gear}; return {down} ? 'LANDED' : g.indexOf('_DEPLOYED') > 0 ? 'DOWN' : "
                         "g.indexOf('_DEPLOYING') > 0 || g.indexOf('_RETRACTING') > 0 ? 'MOVING' : g.indexOf('_RETRACTED') > 0 ? 'UP' : '--';",
                         color=f"var g = {gear}; return !({down}) && g.indexOf('_RETRACTED') > 0 ? '{WARNING}' : '{TEXT}';")
                    + fact("LandBoost", RIGHT, 276, "BOOST RESERVE", f"Math.round({N(FLIGHT + 'boost.reserves')} * 100) + '%'"), 1))


def quantum_view():
    return (panel("quantum",
                  fact("Dest", LEFT, 44, "DESTINATION", f"{P(QUANTUM + 'destination.display_name')} || '--'", 36, 96, wrap=True)
                  + fact("Dist", LEFT, 294, "DISTANCE LEFT", f"var m = {N(QUANTUM + 'remaining_distance_m')}; return m <= 0 ? '--' : m > 1e9 ? "
                         "(m / 1e9).toFixed(2) + ' Gm' : m > 1e6 ? (m / 1e6).toFixed(1) + ' Mm' : (m / 1000).toFixed(0) + ' km';")
                  + fact("Eta", LEFT, 546, "ARRIVAL", f"var s = Math.ceil({N(QUANTUM + 'eta_seconds')}); return s <= 0 ? '--' : "
                         "Math.floor(s / 60) + ':' + ('0' + s % 60).slice(-2);"), -1)
            + panel("quantum", column("JumpQT", 1050, 76, N(FLIGHT + "quantum_fuel"), "QT", 22) + column("JumpH2", 1140, 76, N(FLIGHT + "hydrogen_fuel"), "H2", 22)
                    + fact("Cal", RIGHT, 546, "CALIBRATION", f"Math.round({N(QUANTUM + 'calibration_ratio')} * 100) + '%'"), 1)
            + panel("quantum", phases()))


def combat_view():
    mode = (f"('' + {P('vehicle.state.master_mode.mode')}).replace('VEHICLE_MASTER_MODE_', '')"
            ".replace('UNSPECIFIED', '').replace('null', '')")
    task, count = "actor.state.tracked_contract.details.", N("vehicle.state.shields.faces.count")
    sides = []
    for label, i, least in SHIELD_SIDES:
        v = N(f"vehicle.state.shields.faces.{i}")
        sides.append((label, f"{count} >= {least} ? Math.round({v} * 100) + '%' : '--'",
                      f"{weak_side(i, least)} ? '{WARNING}' : '{TEXT}'"))
    return (panel("combat",
                  fact("Preset", LEFT, 44, "WEAPON GROUP", f"{P('weapons.preset_name')} || '--'", 30)
                  + number("Weapons", LEFT, 152, 90, 52, N("weapons.weapons.count"), "WEAPONS", align=0)
                  + number("Decoys", LEFT + 98, 152, 80, 52, N("weapons.countermeasures.decoys"), "DECOYS", align=0)
                  + number("Noise", LEFT + 186, 152, 80, 52, N("weapons.countermeasures.noise"), "NOISE", align=0)
                  + fact("Mode", LEFT, 456, "MASTER MODE", f"{mode} || '--'", 30)
                  + tile("CHit", LEFT, 580, 121, "HIT", annunciator("hit"), 19, 58) + tile("CMissile", LEFT + 129, 580, 121, "MISSILE", annunciator("misl"), 19, 58), -1)
            + panel("combat",
                    heading("SidesHead", RIGHT, 44, SIDE, "SHIELD SIDES") + rows("Side", RIGHT, 78, sides, 38, 21)
                    + [sign(f"SideSign{i}", RIGHT + SIDE - width(GAP + "20%", 21), 78 + i * 38, 28, 21, WARNING, weak_side(i, least)) for _, i, least in SHIELD_SIDES]
                    + fact("Task", RIGHT, 256, "CONTRACT", f"{P(task + 'title')} || '--'", 24, 66, wrap=True)
                    + fact("Goal", RIGHT, 392, "OBJECTIVE", f"{P(task + 'current_objective.text')} || '--'", 20, 104, wrap=True)
                    + fact("Done", RIGHT, 562, "PROGRESS", f"var t = {N(task + 'objectives_total')}; return t > 0 ? "
                           f"{N(task + 'objectives_completed')} + ' / ' + t : '--';", 30), 1))


WARN_CODES = (("pwr", "POWER"), ("wpn", "WEAPONS"), ("thr", "THRUSTERS"), ("shld", "SHIELDS"), ("cool", "COOLING"),
              ("qdrv", "QUANTUM"), ("radr", "RADAR"), ("prox", "PROXIMITY"), ("hit", "HIT"), ("misl", "MISSILE"))


def systems_view():
    groups = (("POWER PLANTS", "powerplants"), ("ENGINES", "engines"), ("WEAPONS", "weapons"), ("SHIELD GENERATORS", "shield_generators"),
              ("SHIELD EMITTERS", "shield_emitters"), ("COOLERS", "coolers"), ("LIFE SUPPORT", "life_support"), ("SENSORS", "sensors"),
              ("GRAVITY", "gravity_generators"))
    # With no signal a row says "--": the last value, or none at all, is not a system switched off.
    power = [(label, f"!{LIVE} ? '--' : {N('vehicle.state.power.' + path)} > 0 ? 'ON' : 'OFF'",
              f"{LIVE} && {N('vehicle.state.power.' + path)} > 0 ? '{ACCENT}' : '{MUTED}'") for label, path in groups]
    return (panel("systems", heading("PowerHead", LEFT, 44, SIDE, "POWER") + rows("Power", LEFT, 84, power, 65, 21), -1)
            + panel("systems", heading("WarnHead", RIGHT, 44, SIDE, "WARNING PANEL")
                    + [e for i, (code, label) in enumerate(WARN_CODES) for e in tile("Panel_" + code, RIGHT + i % 2 * 129, 80 + i // 2 * 106, 121, label, annunciator(code), 16, 96)]
                    + [text("WarnLegend", RIGHT, 612, SIDE, 24, "!  minor issue     !!  major issue", 15, MUTED)], 1))


FOUR_SIDES = f"{N('vehicle.state.shields.faces.count')} >= 4"


def weak_side(face, least):
    """A shield side the ship reports, under a quarter."""
    return f"({N('vehicle.state.shields.faces.count')} >= {least} && {N(f'vehicle.state.shields.faces.{face}')} < .25)"


SHIELD_SIDES = (("FRONT", 0, 2), ("BACK", 1, 2), ("LEFT", 2, 4), ("RIGHT", 3, 4))


def weak_sides(r=SHIELD_R, size=22):
    """The number of a weak side, over the middle of its part of the ring: which side, and how much is left, without reading
    the list. Under a quarter only the first blocks are lit, so the number always stands on dark ones.
    It shows only then, so being there is the sign, and the warning sign stays with the shield's own number."""
    return [text(f"Weak{label}", CX + dx - 32, CY + dy - 15, 64, 30, "", size, WARNING, 1, "Bold",
                 {**js("Text", f"Math.round({N(f'vehicle.state.shields.faces.{i}')} * 100) + '%'"), **show(weak_side(i, least))})
            for (label, i, least), (dx, dy) in zip(SHIELD_SIDES, ((0, -r), (0, r), (-r, 0), (r, 0)))]


def shield_ring(r=SHIELD_R, thick=SHIELD_THICK):
    """One arc per shield side, as the ship reports them: 4 (front, back, left, right), 2 (front, back)
    or 1 bubble. With no sides sent, every arc shows the overall level."""
    out = []
    face = [N(f"vehicle.state.shields.faces.{i}") for i in range(4)]
    for name, index, start in (("Front", 0, -45), ("Right", 3, 45), ("Back", 1, 135), ("Left", 2, 225)):
        two = face[index] if index < 2 else f"({face[0]} + {face[1]}) / 2"
        value = (f"var n = {N('vehicle.state.shields.faces.count')}; "
                 f"var v = n >= 4 ? {face[index]} : n == 2 ? {two} : {SHIELD}; ")
        out.append(arc("Shield" + name, CX, CY, r, thick, start, start + 90,
                       value + "var b = n >= 4 ? 10 : 12; return Math.round(Math.min(1, Math.max(0, v)) * b) / b * 100;",
                       color_js=value + f"return v < 0.25 ? '{WARNING}' : '{ACCENT}';",
                       # Four sides: each gives up a block at both ends, for the gap of shield_zones().
                       extra={**js("MinAngle", f"{FOUR_SIDES} ? {start + 7.5} : {start}"),
                              **js("MaxAngle", f"{FOUR_SIDES} ? {start + 82.5} : {start + 90}")}))
    return out


def shield_zones(r=SHIELD_R, thick=SHIELD_THICK):
    """The faint track of the shield ring and the lines that cut it into blocks. On a ship with four sides both stop
    at each side: the gaps, two blocks wide, are really empty, so the quantum tunnel shows through."""
    sides = [(a + 7.5, a + 82.5) for a in (-45, 45, 135, 225)]
    whole = f"!({FOUR_SIDES})"
    # The track and the dark lines are two drawings: one in a single colour follows the ship's maker.
    return [svg("ShieldZones", f"shield_zones_{thick}.svg", "".join(unlit(r, thick, *side) for side in sides), bindings=show(FOUR_SIDES)),
            svg("ShieldZoneGaps", f"shield_zone_gaps_{thick}.svg", "".join(spokes(CX, CY, r, thick, *side, 10, ends=False) for side in sides),
                bindings=show(FOUR_SIDES)),
            svg("ShieldWhole", f"shield_whole_{thick}.svg", unlit(r, thick, 0, 359.9), bindings=show(whole)),
            svg("ShieldWholeGaps", f"shield_whole_gaps_{thick}.svg", spokes(CX, CY, r, thick, 0, 360, 48), bindings=show(whole))]


# ---------------------------------------------------------------- screens

def views():
    return flight_view() + landing_view() + quantum_view() + combat_view() + systems_view()


# ---------------------------------------------------------------- the Large size: a second page, for a phone or a small screen

BIG_LEFT, BIG_RIGHT, BIG_SIDE = 44, 936, 300


def restyle(items, changes, drop=()):
    """The same items with other sizes and places, without those whose name starts with one of drop."""
    names = {e["Name"] for e in items}
    missing = [n for n in changes if n not in names] + [d for d in drop if not any(n.startswith(d) for n in names)]
    assert not missing, missing
    for e in items:
        e.update(changes.get(e["Name"], {}))
    return [e for e in items if not e["Name"].startswith(tuple(drop) or "\0")]


def big_views():
    """What matters most in each moment, twice as big. Every formula comes from the same value of the Full size."""
    full = {e["Name"]: e.get("Bindings", {}) for e in views()}

    def words(name, x, y, label, size, source=None, w=BIG_SIDE, h=0, text_js=None, wrap=False):
        rules = js("Text", text_js) if text_js else {k: v for k, v in full[source or name].items() if k in ("Text", "TextColor")}
        return [text(name + "Head", x, y, w, 34, label, 28, MUTED),
                text(name, x, y + 32, w, h or size * 1.2, "--", size, TEXT, 0, "Bold", rules, wrap=wrap)]

    for lit in range(11):
        draw(f"bar_{lit}.svg", "".join(f'<polygon points="{k * 30 + 7},0 {k * 30 + 27},0 {k * 30 + 20},40 {k * 30},40" fill="{T}" '
                                       f'fill-opacity="{1 if k < lit else .14}"/>' for k in range(10)), 300, 40)

    def bars(name, y, entries, step=142):
        out = []
        for i, (label, value, *source) in enumerate(entries):
            rules = {k: v for k, v in full[source[0]].items() if k in ("Text", "TextColor")} if source else js("Text", f"Math.round({value} * 100) + '%'")
            top = y + i * step
            out += [text(f"{name}{i}Label", BIG_RIGHT, top, 190, 36, label, 28, MUTED),
                    text(f"{name}{i}", BIG_RIGHT + 160, top - 8, 136, 50, "--", 42, TEXT, 2, "Bold", rules),
                    item("SVGItem", f"{name}{i}Bar", BIG_RIGHT, top + 46, 300, 40,
                         js("SVGFile", f"'bar_' + Math.round(10 * Math.min(1, Math.max(0, {value}))) + '.svg'"), SVGFile="bar_0.svg", SVGPath="")]
        return out
    names = "{" + ",".join(f"{c}:'{n}'" for c, n in WARN_CODES[:8]) + "}"
    codes = "{" + ",".join(f"{c}:'' + {P('vehicle.state.annunciators.' + c)}" for c, _ in WARN_CODES[:8]) + "}"
    faults = (f"var c = {codes}, n = {names}, bad = [], known = false, k; for (k in c) {{ if (/STATE_(?!UNSPEC)/.test(c[k])) known = true; if (/MAJOR|MINOR/.test(c[k])) bad.push(n[k]); }} "
              f"return bad.length > 1 ? '{GAP}' + bad.length + ' ISSUES' : bad.length ? '{GAP}' + bad[0] : known ? 'OK' : '--';")
    face = "vehicle.state.shields.faces."
    distance = full["Dist"]["Text"]["Formula"]["Expression"].replace("toFixed(2)", "toFixed(1)")
    power = ("POWER PLANTS", "ENGINES", "WEAPONS", "SHIELD GEN.", "SHIELD EMIT.", "COOLERS", "LIFE SUPPORT", "SENSORS", "GRAVITY")
    systems = [e for i, label in enumerate(power) for e in (
        text(f"BigPower{i}Label", BIG_LEFT, 48 + i * 62, 270, 40, label, 26, MUTED),
        text(f"BigPower{i}", BIG_LEFT + 196, 48 + i * 62, 90, 40, "--", 30, TEXT, 2, "Bold",
             {k: v for k, v in full[f"Power{i}"].items() if k in ("Text", "TextColor")}))]
    return (panel("ship", words("G", BIG_LEFT, 44, "G-FORCE", 76, "GForceValue") + words("Faults", BIG_LEFT, 480, "SYSTEMS", 40, text_js=faults)
                    + [sign("FaultsSign", BIG_LEFT, 512, 48, 40, TEXT, " || ".join(f"/MAJOR|MINOR/.test('' + {P('vehicle.state.annunciators.' + c)})" for c, _ in WARN_CODES[:8]))], -1)
            + panel("ship landing combat", words("Speed", BIG_LEFT, 250, "SPEED  M/S", 110), -1)
            + panel("ship", bars("Fuel", 48, (("BOOST", N(FLIGHT + "boost.output")), ("RESERVE", N(FLIGHT + "boost.reserves")),
                                               ("HYDROGEN", N(FLIGHT + "hydrogen_fuel")), ("QUANTUM", N(FLIGHT + "quantum_fuel")))), 1)
            + panel("landing", words("Height", BIG_LEFT, 44, "HEIGHT", 72) + words("Climb", BIG_LEFT, 480, "CLIMB", 72), -1)
            + panel("landing", words("Gear", BIG_RIGHT, 48, "LANDING GEAR", 64)
                    + bars("LandFuel", 332, (("RESERVE", N(FLIGHT + "boost.reserves")), ("HYDROGEN", N(FLIGHT + "hydrogen_fuel")))), 1)
            + panel("quantum", words("Dest", BIG_LEFT, 44, "DESTINATION", 44, h=108, wrap=True)
                    + words("Dist", BIG_LEFT, 264, "DISTANCE", 68, text_js=distance) + words("Eta", BIG_LEFT, 480, "ARRIVAL", 72), -1)
            + panel("quantum", bars("JumpFuel", 48, (("QUANTUM", N(FLIGHT + "quantum_fuel")), ("HYDROGEN", N(FLIGHT + "hydrogen_fuel")),
                                                      ("CALIBRATION", N(QUANTUM + "calibration_ratio"))), 213), 1)
            + panel("quantum", restyle(phases(), {f"Phase{n}": {"FontSize": 22.0} for n in ("ALIGN", "TRAVEL", "COOL")}, ["PhaseTitle"]))
            + panel("combat", words("Preset", BIG_LEFT, 44, "WEAPON GROUP", 44, h=108, wrap=True) + words("Decoys", BIG_LEFT, 480, "DECOYS", 72, w=150) + words("Noise", BIG_LEFT + 166, 480, "NOISE", 72, w=130), -1)
            + panel("combat", bars("Side", 48, [(label, f"({N(face + 'count')} >= {least} ? {N(f'{face}{i}')} : 0)", f"Side{i}")
                                                 for label, i, least in SHIELD_SIDES])
                    + [sign(f"SideSign{i}", BIG_RIGHT + 296 - width("20%", 42) - 44, 40 + i * 142, 50, 36, WARNING, weak_side(i, least)) for _, i, least in SHIELD_SIDES], 1)
            + panel("systems", systems, -1)
            + panel("systems", [e for i, (code, label) in enumerate(WARN_CODES) for e in tile("Big_" + code, BIG_RIGHT + i % 2 * 153, 48 + i // 2 * 111, 145, label, annunciator(code), 22, 102)], 1))


def big_centre():
    return restyle(ship_screen(), {
        **{f"Heading{i}": {"FontSize": 26.0} for i in range(6)},
        "HullValue": {"FontSize": 44.0, "Top": CY + 38.0, "Height": 52.0}, "HullLabel": {"FontSize": 22.0, "Top": CY + 84.0, "Height": 26.0},
        "ShieldValue": {"FontSize": 30.0, "Height": 38.0, "Left": CX - 240.0, "Width": 480.0, "Top": CY + 210.0},
        # The bigger number leaves three gaps of 28 instead of 33.
        **{n: {"Top": CY - 105.0 - SHIP_TOP} for n in ("Ship", "ShipLine", "FlameIdle", "FlameBoost")},
        "JumpValue": {"FontSize": 84.0, "Top": CY - 60.0, "Height": 96.0}, "JumpLabel": {"FontSize": 24.0, "Top": CY + 34.0, "Height": 30.0}},
        ["SpeedMark", "ShieldSign"]) + [shield_sign(CY + 210, 38, 30)]


BIG_KEY = 148, 48


def big_navigation():
    """Two keys a thumb can hit: AUTO, and the view on screen, which steps to the next one."""
    w, h = BIG_KEY
    key = f"M1,{h - 1} V17 L17,1 H{w - 1} V{h - 17} L{w - 17},{h - 1} Z"
    held = f"(({P('ViewChoice')} || 'auto') != 'auto')"
    word = f"({{ship: 'FLIGHT', landing: 'LANDING', quantum: 'QUANTUM', combat: 'COMBAT', systems: 'SYSTEMS'}}[{VIEW}] || '') + '  ›'"
    out = []
    for name, x, lit, rules in (("Auto", 932, f"!{held}", {}), ("Next", 1088, held, js("Text", word))):
        for on in (False, True):
            out.append(svg(f"Key{name}{'On' if on else 'Off'}", f"key_big_{'on' if on else 'off'}.svg", f'<path d="{key}" fill="{T}" fill-opacity="{.22 if on else .05}" '
                           f'stroke="{T}" stroke-opacity="{1 if on else .4}" stroke-width="2"/>', x, 634, w, h, show(lit if on else f"!({lit})")))
        out.append(text(f"Key{name}", x, 634, w, h, "AUTO", 22, ACCENT, 1, "Bold", {**rules, **js("TextColor", f"{lit} ? '{BRIGHT}' : '{ACCENT}'")}))
    return only(ABOARD, out) + size_key("FULL", 44, 638, 96, 40, 22) + [
        text("Footer", 154, 647, 560, 24, FOOTER, 15, MUTED),
        text("NoSignal", 44, 30, 420, 38, "NO SIGNAL", 30, WARNING, 0, "Bold", show(f"!{LIVE}"))]


def big_buttons():
    return [item("ButtonItem", "Key" + action, x, 612, 156, 92, show(ABOARD), IsEnabled=True, PressedOpacity=100,
                 TriggerAction="SCTelemetry." + action, ButtonStyle=0) for action, x in (("HudAuto", 928), ("HudNext", 1084))] + size_button("FULL", 24, 616, 150, 90)


def ship_screen():
    """The ship, its hull and its shield: the centre of the HUD, always there."""
    idle, busy = f"{PHASE} == ''", f"{PHASE} != ''"
    speed, boost, head = N(FLIGHT + "speed"), N(FLIGHT + "boost.output"), N(FLIGHT + "heading")
    out = []
    # Heading tape: the ticks and the 15 degree labels slide past the pointer, and fade at both ends
    ticks = "\n".join(
        f'<rect x="{i * 30}" y="{0 if i % 3 == 0 else 8}" width="2" height="{16 if i % 3 == 0 else 8}" '
        f'fill="{T}" fill-opacity="{max(0, min(1, (9.5 - abs(i - 9)) / 3)):.2f}"/>' for i in range(19))
    out.append(svg("HeadingTicks", "heading_ticks.svg", ticks, 369, 64, 542, 16,
                   js("Left", f"369 - ({head} % 15) * 6 + ({head} % 15 > 7.5 ? 90 : 0)")))
    for i in range(-2, 4):
        step = f"(Math.floor({head} / 15) + {i})"
        x = f"({CX} + ({step} * 15 - {head}) * 6)"
        out.append(text(f"Heading{i + 2}", 600, 34, 60, 26, "", 18, MUTED, 1, bindings={
            **js("Left", f"{x} - 30"),
            **js("Text", f"('00' + (({step} * 15 % 360 + 360) % 360)).slice(-3)"),
            **js("Opacity", f"Math.max(0, Math.min(100, (270 - Math.abs({x} - {CX})) * 1.2))")}))
    out.append(svg("HeadingPointer", "pointer.svg",
                   f'<path d="M1,12 L9,1 L17,12" fill="none" stroke="{HI}" stroke-width="2"/>', CX - 9, 84, 18, 13))
    # Rings, then the dark gaps that cut them into blocks
    out += shield_ring()
    out.append(arc("HullRing", CX, CY, HULL_R, HULL_THICK, 0, 360, HULL, TEXT, HULL_COLOR, 48))
    out.append(arc("SpeedArc", CX, CY, 262, 22, 230.4, 309.6, f"{speed} / {SPEED_MAX}", steps=26))
    # Boost fills upwards on the right. The gauge only runs clockwise, so its start angle moves instead.
    out.append(arc("BoostArc", CX, CY, 262, 22, 129.6, 129.6, "return 100;",
                   color_js=f"return {boost} > 0.9 ? '{BRIGHT}' : '{ACCENT}';",
                   extra=js("MinAngle", f"129.6 - 79.2 * Math.round(Math.min(1, Math.max(0, {boost})) * 26) / 26")))
    out.append(arc("SpoolArc", CX, CY, 118, 12, 225, 495, SPOOL, BRIGHT,
                   f"return {PHASE} == 'ALIGNING' ? '{WARNING}' : '{BRIGHT}';", 30, extra=show(busy)))
    out.append(svg("SpoolTrack", "spool_track.svg", unlit(118, 12, 225, 495), bindings=show(busy)))
    out.append(svg("RingTracks", "ring_tracks.svg", "\n".join([
        unlit(HULL_R, HULL_THICK, 0, 359.9), unlit(262, 22, 230.4, 309.6), unlit(262, 22, 50.4, 129.6)])))
    gaps = "\n".join([spokes(CX, CY, HULL_R, HULL_THICK, 0, 360, 48),
                      spokes(CX, CY, 262, 22, 230.4, 309.6, 26), spokes(CX, CY, 262, 22, 50.4, 129.6, 26)])
    out.append(svg("RingGaps", "ring_gaps.svg", gaps))
    out += shield_zones()
    out.append(svg("SpoolGaps", "spool_gaps.svg", spokes(CX, CY, 118, 12, 225, 495, 30), bindings=show(busy)))
    marks = []
    for i in range(7):
        a = 230.4 + 79.2 * i / 6
        (x1, y1), (x2, y2), (x3, y3) = (polar(CX, CY, r, a) for r in (280, 290, 298))
        marks.append(f'<line x1="{x1:.1f}" y1="{y1:.1f}" x2="{x2:.1f}" y2="{y2:.1f}" stroke="{T}" stroke-width="1.5"/>')
        out.append(text(f"SpeedMark{i}", x3 - 50, y3 - 10, 50, 20, str(SPEED_MAX // 6 * i), 15, MUTED, 2))
    out.append(svg("SpeedMarks", "speed_marks.svg", "\n".join(marks)))
    # Centre, calm: the ship. Centre, in a jump: the countdown.
    # One slot per layer: the formula picks the file, so a hundred ships cost no more than one.
    for name, ship in {**SHIPS, **SHIP_MODELS}.items():
        for file, shape, h in ((f"ship_{name}", ship_svg(ship, False), 180), (f"ship_{name}_line", ship_svg(ship, True), 180),
                               (f"flame_idle_{name}", flames_svg(IDLE_FLAME, ship), 200), (f"flame_boost_{name}", flames_svg(38, ship), 200)):
            draw(file + ".svg", shape, 160, h)
    def layer(name, start, h, bindings, end="", **more):
        file = f"{start}origin{end}.svg"
        return item("SVGItem", name, CX - 80, CY - 100 - SHIP_TOP, 160, h, {**js("SVGFile", ship_file(start, end)), **bindings},
                    SVGFile=file, SVGPath="", **more)
    out += [layer("Ship", "ship_", 180, {**show(idle), **js("Left", SHAKE)}),
            layer("ShipLine", "ship_", 180, {**show(idle), **js("FillColor", HULL_COLOR), **js("Left", SHAKE)}, "_line",
                  UseFillColor=True, FillMode=0, FillColor=TEXT),
            layer("FlameIdle", "flame_idle_", 200, {**show(f"{idle} && {LIVE}"), **js("Left", SHAKE)}),
            layer("FlameBoost", "flame_boost_", 200, {**js("Opacity", f"{idle} ? Math.min(100, {boost} * 100) : 0"), **js("Left", SHAKE)})]
    travelling = f"{PHASE} == 'TRAVELING'"
    out += [
        text("HullValue", CX - 80, CY + 49, 160, 40, "--", 32, TEXT, 1, "Bold",
             {**js("Text", f"{HAS_SHIP} ? Math.round({HULL} * 100) + '%' : '--'"), **js("TextColor", HULL_COLOR), **show(idle)}),
        text("HullLabel", CX - 80, CY + 85, 160, 20, "HULL", 14, MUTED, 1, bindings=show(idle)),
        text("JumpValue", CX - 100, CY - 42, 200, 74, "", 64, BRIGHT, 1, "Bold",
             {**js("Text", f"{travelling} ? Math.ceil({N(QUANTUM + 'eta_seconds')}) + 's' : Math.round({SPOOL} * 100) + '%'"),
              **show(busy)}),
        text("JumpLabel", CX - 100, CY + 30, 200, 22, "", 16, TEXT, 1,
             bindings={**js("Text", f"{travelling} ? 'TO ARRIVAL' : 'SPOOL'"), **show(busy)}),
        # In a jump the countdown takes the place of the hull's number, so the hull joins the shield under the rings.
        text("ShieldValue", CX - 170, CY + 211, 340, 26, "--", 19, ACCENT, 1, "Bold",
             {**js("Text", f"({busy} && {HAS_SHIP} ? 'HULL ' + Math.round({HULL} * 100) + '%{SPACE * 4}' : '') + ({WEAK_SHIELD} ? '{GAP}' : '') + 'SHIELD ' + ({HAS_SHIP} ? Math.round({SHIELD} * 100) + '%' : '--')"), **js("TextColor", SHIELD_COLOR)}),
        shield_sign(CY + 211, 26, 19)]
    return out + weak_sides()


def shield_sign(y, h, size):
    """Beside the shield's number when it is under a quarter: its amber is close to the green of Drake for a colour-blind player."""
    digits = f"{width('0')} * ('' + Math.round(%s * 100)).length"
    hull = f"({PHASE} != '' ? {width('HULL ') + width('%' + SPACE * 4):.3f} + {digits % HULL} : 0)"
    return sign("ShieldSign", 0, y, h, size, WARNING, WEAK_SHIELD, **js(
        "Left", f"var hull = {hull}, all = hull + {width(GAP + 'SHIELD %'):.3f} + {digits % SHIELD}; return {CX} + {size} * (hull - all / 2);"))


def only(condition, items):
    """Show these items only while the condition holds, on top of their own rule."""
    for entry in items:
        bindings = entry.setdefault("Bindings", {})
        own = bindings["Visible"]["Formula"]["Expression"] if "Visible" in bindings else "return 1;"
        bindings.update(js("Visible", f"if (!({condition})) return 0; {own}"))
    return items


# A racing heart, in beats a minute: where the heartbeat starts to turn amber, and where it is amber and says HIGH.
# Guesses: the game gives no limit, and its heart rates were never seen live.
HEART_FROM, HEART_HIGH = 100, 130


def racing(calm):
    """Formula for a colour of the heartbeat: calm at rest, fading to amber as the heart races. In ten steps, so the
    line is not rebuilt at every frame. Halfway it is lifted a little, since a plain mix of teal and amber looks dull."""
    return (f"var k = Math.round(10 * Math.max(0, Math.min(1, ({N('actor.vitals.heart_rate')} - {HEART_FROM}) / {HEART_HIGH - HEART_FROM}))) / 10, "
            f"a = '{calm}', b = '{WARNING}', o = '#FF', i, x; if (!k) return a; if (k == 1) return b; "
            f"for (i = 3; i < 9; i += 2) {{ x = parseInt(a.substr(i, 2), 16); x += (parseInt(b.substr(i, 2), 16) - x) * k + 160 * k * (1 - k); "
            f"o += ('0' + Math.min(255, Math.round(x)).toString(16)).slice(-2); }} return o.toUpperCase();")


def suit_screen(big=False):
    """The HUD by default: the ship takes its place while the player is aboard one."""
    def gauge(name):
        now, top = N(f"actor.vitals.{name}.current"), N(f"actor.vitals.{name}.max")
        return f"({LIVE} && {top} > 0 ? {now} / {top} : 0)", f"({LIVE} && {top} > 0)"

    def state(value, known, fine):
        # The limits are ours: the game sends no warning for the body.
        return f"if (!{known}) return '{MUTED}'; return {value} < 0.25 ? '{CRITICAL}' : {value} < 0.5 ? '{WARNING}' : '{fine}';"
    (oxygen, has_oxygen), (health, has_health) = gauge("oxygen"), gauge("health")
    rate, beat = f"({LIVE} ? {N('actor.vitals.heart_rate')} : 0)", N("Heartbeat")
    out = [text("Stance", CX - 150, 22, 300, 32, "", 24, BRIGHT, 1, "Bold", js("Text", f"{EVA} ? 'EVA' : {P('Stance')} == 'foot' ? 'ON FOOT' : ''")),
           arc("OxygenRing", CX, CY, 270, 18, 0, 360, oxygen, ACCENT, state(oxygen, has_oxygen, ACCENT), 60),
           arc("HealthRing", CX, CY, 248, 8, 0, 360, health, TEXT, state(health, has_health, TEXT), 60),
           svg("SuitTracks", "suit_tracks.svg", unlit(270, 18, 0, 359.9) + unlit(248, 8, 0, 359.9)),
           svg("SuitGaps", "suit_gaps.svg", spokes(CX, CY, 270, 18, 0, 360, 60, .14) + spokes(CX, CY, 248, 8, 0, 360, 60, .14))]
    # On a spacewalk the suit wanders slowly in the rings, along a wide flat eight. The game gives no direction: this is only
    # a picture of floating.
    def wander(reach, turns, start=0):
        return f"({reach} * Math.sin(Date.now() / 1000 % 16 * {turns * math.pi / 8:.5f} + {start}))"
    aside, above = wander(46, 1), wander(30, 2, .6)
    # On foot, a lit floor. On a spacewalk, stars, which move a little less than the suit in front of them.
    stars = "".join(f'<circle cx="{240 + x}" cy="{240 + y}" r="{r}" fill="{TX}" fill-opacity="{o}"/>' for x, y, r, o in STARS)
    out.append(svg("Stars", "suit_stars.svg", stars, CX - 240, CY - 240, 480, 480, {
        **js("Left", f"{CX - 240} - {aside} * .22"), **js("Top", f"{CY - 240} - {above} * .22"), **show(EVA)}))
    floor = "".join(f'<ellipse cx="170" cy="30" rx="{rx}" ry="{rx * .16:.0f}" fill="{T}" fill-opacity="0.07"/>' for rx in (134, 106, 78, 50))
    floor += f'<ellipse cx="170" cy="30" rx="126" ry="19" fill="none" stroke="{T}" stroke-opacity="0.8" stroke-width="2"/>'
    out.append(svg("SuitFloor", "suit_floor.svg", floor, CX - 170, CY + 168, 340, 60, js("Opacity", f"{EVA} ? 0 : 100")))
    # The spaceman. Its visor and chest light glow with each beat: a soft change, on a small area.
    for layer, bindings in (("solid", None), ("body", None), ("line", js("FillColor", state(health, has_health, ACCENT))),
                            ("visor", js("Opacity", f"{rate} > 0 ? 55 + 45 * Math.pow(1 - {beat}, 2) : 55"))):
        more = dict(UseFillColor=True, FillMode=0, FillColor=ACCENT) if layer == "line" else {}
        for name, file, box, on, moves in (
                ("Suit", f"suit_{layer}.svg", (CX - 121, CY - 205, 242, 410), f"!{EVA}", {}),
                ("Glide", f"suit_glide_{layer}.svg", (CX - 192, CY - 192, 384, 384), EVA,
                 {**js("Left", f"{CX - 192} + {aside}"), **js("Top", f"{CY - 192} + {above}")})):
            glide = name == "Glide"
            draw(file, suit_svg(layer, glide), 640 if glide else 260, 640 if glide else 440)
            out.append(item("SVGItem", name + layer.title(), *box, {**(bindings or {}), **moves, **show(on)},
                            SVGFile=file, SVGPath="", **more))

    # A still icon above each number, in the number's colour: the rings already move. Two outlines of the same weight.
    # TX, not T: the theme leaves it alone.
    line = f'fill="none" stroke="{TX}" stroke-width="3.2" stroke-linecap="round" stroke-linejoin="round"'
    o2 = f'<ellipse cx="14.5" cy="20" rx="11" ry="14.5" {line}/><path d="M31,30 Q31,25.5 35.7,25.5 Q40.4,25.5 40.4,29.6 Q40.4,32.5 31,40.5 H41" {line}/>'
    cross = f'<path d="M16,5 H28 V16 H39 V28 H28 V39 H16 V28 H5 V16 H16 Z" {line}/>'

    left = 103   # the column, LOW lines included, sits in the middle of the space between the visor and the ring

    def vital(name, y, label, value, known, fine, icon):
        alarm = f"{value} < 0.25 ? '{CRITICAL}' : '{WARNING}'"
        draw(f"icon_{name.lower()}.svg", icon, 44, 44)
        if big:   # the icon stands beside the number, and the label says LOW itself
            low = f"!{known} || {value} >= 0.5 ? '' : {value} < 0.25 ? '{SPACE}{GAP}VERY LOW' : '{SPACE}{GAP}LOW'"
            word = label.split()[0]
            return [item("SVGItem", name + "Icon", BIG_LEFT, y + 22, 58, 58, js("FillColor", state(value, known, fine)),
                         SVGFile=f"icon_{name.lower()}.svg", SVGPath="", UseFillColor=True, FillMode=0, FillColor=fine),
                    text(name, BIG_LEFT + 68, y, 240, 100, "--", 84, fine, 0, "Bold", {
                        **js("Text", f"{known} ? Math.round({value} * 100) + '%' : '--'"), **js("TextColor", state(value, known, fine))}),
                    text(name + "Label", BIG_LEFT, y + 96, 320, 36, word, 28, MUTED, bindings={
                        **js("Text", f"'{word}' + ({low})"),
                        **js("TextColor", f"!{known} || {value} >= 0.5 ? '{MUTED}' : {value} < 0.25 ? '{CRITICAL}' : '{WARNING}'")}),
                    sign(name + "Sign", BIG_LEFT + width(word, 28) + 4, y + 96, 36, 28, alarm, f"{known} && {value} < 0.5")]
        return [item("SVGItem", name + "Icon", left - 2, y - 58, 54, 54, js("FillColor", state(value, known, fine)),
                     SVGFile=f"icon_{name.lower()}.svg", SVGPath="", UseFillColor=True, FillMode=0, FillColor=fine),
                text(name, left, y, 250, 84, "--", 70, fine, 0, "Bold", {
                    **js("Text", f"{known} ? Math.round({value} * 100) + '%' : '--'"), **js("TextColor", state(value, known, fine))}),
                text(name + "Label", left + 2, y + 80, 250, 22, label, 16, MUTED),
                # Low is a word too, so the colour is never the only sign.
                text(name + "Low", left + 2, y + 104, 250, 26, "", 20, WARNING, 0, "Bold", {
                    **js("Text", f"!{known} || {value} >= 0.5 ? '' : {value} < 0.25 ? '{GAP}VERY LOW' : '{GAP}LOW'"),
                    **js("TextColor", alarm)}),
                sign(name + "Sign", left + 2, y + 104, 26, 20, alarm, f"{known} && {value} < 0.5")]
    out += vital("Oxygen", 52 if big else 128, "OXYGEN  ·  OUTER RING", oxygen, has_oxygen, ACCENT, o2)
    out += vital("Health", 254 if big else 338, "HEALTH  ·  INNER RING", health, has_health, TEXT, cross)
    # Water and food run down over hours, so they are two small lines, and warn later than oxygen and health.
    drop = f'<path d="M22,5 C28,14 34,20 34,28 A12,12 0 0 1 10,28 C10,20 16,14 22,5 Z" {line}/>'
    fork = (f'<path d="M9,5 V13 Q9,18 14,18 Q19,18 19,13 V5 M14,5 V39" {line}/>'
            f'<path d="M32,39 V5 Q25,9 25,18 V24 H32" {line}/>')
    for i, (name, label, path, icon) in enumerate((("Water", "WATER", "thirst", drop), ("Food", "FOOD", "hunger", fork))):
        value, known = gauge(path)
        y = 528 + i * 42
        color = js("TextColor", f"if (!{known}) return '{MUTED}'; return {value} < 0.1 ? '{CRITICAL}' : {value} < 0.25 ? '{WARNING}' : '{TEXT}';")
        draw(f"icon_{name.lower()}.svg", icon, 44, 44)
        out += [item("SVGItem", name + "Icon", left, y + 1, 28, 28, js("FillColor", color["TextColor"]["Formula"]["Expression"]),
                     SVGFile=f"icon_{name.lower()}.svg", SVGPath="", UseFillColor=True, FillMode=0, FillColor=TEXT),
                text(name + "Label", left + 38, y, 160, 30, label, 16, MUTED, bindings={
                    **js("Text", f"!{known} || {value} >= 0.25 ? '{label}' : {value} < 0.1 ? '{label}{SPACE}{GAP}VERY LOW' : '{label}{SPACE}{GAP}LOW'"),
                    **js("TextColor", f"!{known} || {value} >= 0.25 ? '{MUTED}' : {value} < 0.1 ? '{CRITICAL}' : '{WARNING}'")}),
                text(name, left + 145, y, 85, 30, "--", 24, TEXT, 2, "Bold", {
                    **js("Text", f"{known} ? Math.round({value} * 100) + '%' : '--'"), **color}),
                sign(name + "Sign", left + 38 + width(label, 16) + 2, y, 30, 16, f"{value} < 0.1 ? '{CRITICAL}' : '{WARNING}'", f"{known} && {value} < 0.25")]
    # The heartbeat line: the shape of one beat, drawn again at each one. Flat without a heart rate.
    # The peak is cut at 1 and wider than a real one: a chart point every 30 ms would miss a sharp peak now and then.
    wave = " + ".join(f"{a} * Math.exp(-Math.pow((q - {c}) / {w}, 2))" for c, w, a in (
        (.14, .04, .13), (.29, .02, -.14), (.35, .055, 1.5), (.42, .025, -.3), (.64, .06, .24)))
    out += [text("HeartLabel", 950, 60, 180, 22, "HEARTBEAT", 16, MUTED),
            svg("HeartFrame", "heart_frame.svg", f'<path d="M1,124 V14 L14,1 H290" fill="none" stroke="{T}" '
                'stroke-opacity="0.5" stroke-width="1.5"/>', 940, 52, 290, 126),
            item("ChartItem", "Heart", 948, 86, 280, 88,
                 {**js("CurrentValue", f"var q = ({beat} + .35) % 1; return {rate} > 0 ? Math.min(1, {wave}) : 0;"),
                  **js("LineColor", racing(ACCENT))},
                 ChartSuspended=False, ChartEnabled=True, CurrentValue=0.0, Minimum=-0.4, Maximum=1.1, UseMinimum=True,
                 UseMaximum=True, LineColor=ACCENT, LineTickness=2, PointsCount=100.0, MinimumRefreshIntervalMS=30.0),
            text("HeartValue", 940, 190, 190, 84, "--", 70, TEXT, 0, "Bold", {
                **js("Text", f"{rate} > 0 ? Math.round({rate}) : '--'"), **js("TextColor", racing(TEXT))}),
            text("HeartHigh", 942, 294, 190, 26, GAP + "HIGH", 20, WARNING, 0, "Bold", show(f"{LIVE} && {rate} >= {HEART_HIGH}")),
            sign("HeartSign", 942, 294, 26, 20, WARNING, f"{LIVE} && {rate} >= {HEART_HIGH}"),
            text("HeartUnit", 942, 270, 190, 22, "BEATS A MINUTE", 16, MUTED)]
    out += heading("AroundHead", 940, 384, 290, "AROUND YOU")
    air = f"{N('actor.environment.breathable_atmosphere')} > 0"
    rows = (("Air", "AIR", f"{air} ? 'BREATHABLE' : '{GAP}NOT BREATHABLE'", f"{LIVE} && !({air}) ? '{WARNING}' : '{TEXT}'"),
            ("Pressure", "PRESSURE", f"{N('actor.vitals.pressure')}.toFixed(1) + ' atm'", None),
            ("Gravity", "GRAVITY", f"{N('actor.vitals.gravity')}.toFixed(1) + ' G'", None),
            ("Outside", "OUTSIDE", f"{N('actor.environment.external_temperature')}.toFixed(0) + ' °C'", None))
    for i, (name, label, value, color) in enumerate(rows):
        y = 424 + i * 49
        out += [text(name + "Label", 940, y, 110, 30, label, 16, MUTED),
                text(name, 1010, y, 220, 30, "--", 21, TEXT, 2, "Bold", {**js("Text", f"{LIVE} ? {value} : '--'"), **(js("TextColor", color) if color else {})})]
    out.append(sign("AirSign", 1230 - width(GAP + "NOT BREATHABLE", 21), 424, 30, 21, WARNING, f"{LIVE} && !({air})"))
    if big:
        lines = {"HeartSign": sign_place(1050, 304, 36, 28), "AirSign": sign_place(1230 - width(GAP + "NO AIR", 36), 482, 46, 36)}
        for i, name in enumerate(("Water", "Food")):
            y = 482.0 + i * 62
            lines.update({name + "Icon": {"Left": BIG_LEFT, "Top": y + 3, "Width": 40.0, "Height": 40.0},
                          name + "Label": {"Left": BIG_LEFT + 52.0, "Top": y, "Height": 46.0, "FontSize": 26.0, "Width": 250.0},
                          name: {"Left": BIG_LEFT + 170.0, "Top": y, "Width": 120.0, "Height": 46.0, "FontSize": 38.0},
                          name + "Sign": sign_place(BIG_LEFT + 52 + width(name.upper() + " ", 26), y, 46, 26)})
            del next(e for e in out if e["Name"] == name + "Label")["Bindings"]["Text"]   # the colour and the sign: no room for the words
        for i, (name, value) in enumerate((("Air", f"{air} ? 'OK' : '{GAP}NO AIR'"), ("Outside", None))):
            y = 482.0 + i * 62
            lines.update({name + "Label": {"Top": y, "Height": 46.0, "FontSize": 26.0, "Width": 150.0},
                          name: {"Top": y, "Height": 46.0, "FontSize": 36.0}})
            if value:
                next(e for e in out if e["Name"] == name)["Bindings"].update(js("Text", f"{LIVE} ? {value} : '--'"))
        lines.update({"Stance": {"FontSize": 34.0, "Top": 16.0, "Height": 42.0}, "HeartLabel": {"FontSize": 24.0, "Height": 28.0},
                      "HeartValue": {"FontSize": 100.0, "Height": 118.0, "Width": 290.0},
                      "HeartUnit": {"Text": "PULSE", "FontSize": 28.0, "Top": 304.0, "Height": 36.0, "Width": 100.0},
                      "HeartHigh": {"FontSize": 28.0, "Top": 304.0, "Left": 1050.0, "Height": 36.0}})
        return restyle(out, lines, ["AroundHead", "Pressure", "Gravity"])
    return out


def corners():
    """The frame of every view: four marks that also give the alarm. Teal, then amber, then red, in the levels of
    corners_svg. They breathe while something is happening now, and stay lit for what lasts."""
    lights = "[" + ",".join(P("vehicle.state.annunciators." + c) for c in
                            ("pwr", "wpn", "thr", "shld", "cool", "qdrv", "radr", "prox")) + "].join()"
    def share(name):
        now, top = N(f"actor.vitals.{name}.current"), N(f"actor.vitals.{name}.max")
        return f"({top} > 0 ? {now} / {top} : 1)"
    air = f"({OUTSIDE} && !({N('actor.environment.breathable_atmosphere')} > 0) ? {share('oxygen')} : 1)"
    level = (f"var p = {HAS_SHIP} ? {lights} : '', air = {air}, now = {ALERT} || {STRAINED} || air < .5, "
             f"n = !{LIVE} ? 0 : {HIT} || {N('derived.hull_low')} > 0 || air < .25 || {share('health')} < .25 || p.indexOf('MAJOR') >= 0 || {STRAIN} < -.05 ? 2 : "
             f"{MISSILE} || {STRAIN} > .05 || air < .5 || {share('health')} < .5 || p.indexOf('MINOR') >= 0 || "
             f"({HAS_SHIP} && {N('derived.has_shields')} > 0 && {SHIELD} < .25) ? 1 : 0;")
    out = [svg("CornersCalm", "corners_calm.svg", corners_svg(T, 0), bindings=js("Visible", f"{level} return n == 0 ? 1 : 0;"))]
    for n, name, color in ((1, "Warning", W), (2, "Critical", C)):
        out.append(svg("Corners" + name, f"corners_{name.lower()}.svg", corners_svg(color, n), Opacity=0.0,
                       bindings=js("Opacity", f"{CLOCK} {level} return n != {n} ? 0 : now ? 50 + 50 * wave : 100;")))
    return out


def boarding():
    """Leaving or taking the seat: the new view comes up out of the dark in 0.4 s, inside corners that stay."""
    return [rect("StanceVeil", 0, 0, 1280, 648, BG, js("Opacity",
                 f"var c = {N('StanceChange')} * 1.5 / .4; return c > 0 && c < 1 ? 100 * (1 - c) * (1 - c) : 0;"), Opacity=0.0)]


def screen(title, inside, outside, keys, buttons):
    """One page. Each screen that shows the dashboard keeps its own page, so a phone can stay on Large beside a monitor on Full."""
    TAG["tag"] = title + ":"
    body = only(ABOARD, tunnel() + inside()) + only(f"!{ABOARD}", outside()) + boarding() + sight() + corners()
    return {"InGameScreen": True, "IdleScreen": True, "PitScreen": False, "ScreenId": screen_id(title),
            "ForegroundLayerScreenId": gid("screen:fg:" + title), "BackgroundLayerScreenId": gid("screen:bg:" + title),
            "IsForegroundLayer": False, "IsBackgroundLayer": False, "BackgroundColor": BG, "IsSelected": title == "FULL",
            "Items": [*map(apply_theme, [*body, *keys(), *low_air(), *g_force(), *alerts(), *jump_flash(), *explosion(), *buttons()])],
            "Id": screen_id(title), "Name": title, "Sid": 0}


def metadata(count, **more):
    return {"ScreenCount": float(count), "InGameScreensIndexs": list(range(count)), "IdleScreensIndexs": list(range(count)),
            "MainPreviewIndex": 0, "IsOverlay": False, "Width": 1280.0, "Height": 720.0, "OverlaySizeWarning": True,
            "MetadataVersion": 2.0, "EnableOnDashboardMessaging": True, "PitScreensIndexs": [], **more}


def main():
    # The plugin picks the theme by these ids and class name prefixes, and gives its colour: both files must agree.
    known = {name: (prefix, accent) for name, prefix, accent in re.findall(r'new\[\] \{ "(\w+)", "[^"]+", "(\w+_)", "(\w{6})" \}', (ROOT / "plugin/Themes.cs").read_text("utf-8"))}
    if known != {name: (ship["prefix"] + "_", ship["accent"][1:]) for name, ship in SHIPS.items()}:
        raise SystemExit("ships.json and plugin/Themes.cs do not list the same manufacturers, or not in the same colours.")
    words = [w for m in SHIP_MODELS.values() for w in m["match"]]
    if len(words) != len(set(words)) or set(SHIPS) & set(SHIP_MODELS):
        raise SystemExit("models.json: a word or an id is used twice.")
    # Every check comes before the first file is written, so a failed build leaves the folder as it was.
    videos = sorted((FOLDER / "Videos").glob("tunnel_*.*"))
    if len(videos) != 4:
        raise SystemExit("The tunnel videos are missing: run  python tools/render_tunnel.py  first.")
    screens = [screen("FULL", lambda: ship_screen() + views(), suit_screen, navigation, key_buttons),
               screen("LARGE", lambda: big_centre() + big_views(), lambda: suit_screen(big=True), big_navigation, big_buttons)]
    small = [e["Name"] for e in screens[1]["Items"] if 0 < e.get("FontSize", 99) < SMALLEST_LARGE and e["Name"] != "Footer"]
    if small:
        raise SystemExit(f"Too small to read on a phone, the Large size starts at {SMALLEST_LARGE}: {', '.join(small)}")
    data = {"Version": 2, "Id": str(uuid.uuid5(NS, "dashboard")), "BaseHeight": 720, "BaseWidth": 1280,
            "BackgroundColor": BG, "Screens": screens, "SnapToGrid": True, "HideLabels": True, "ShowForeground": True,
            "ForegroundOpacity": 50.0, "ShowBackground": True, "BackgroundOpacity": 50.0,
            "ShowBoundingRectangles": False, "GridSize": 10, "Images": [],
            "Metadata": metadata(len(screens), ShowInTaskBar=True), "ShowOnScreenControls": True,
            "ShowInTaskBar": True, "IsOverlay": False, "EnableClickThroughOverlay": True,
            "EnableOnDashboardMessaging": True}
    body = json.dumps(data, indent=1, ensure_ascii=False) + "\n"
    (FOLDER / "SC-Telemetry-dashboard.djson").write_text(body, encoding="utf-8", newline="\n")
    # The package is a zip: one folder named after the dashboard, with its json, drawings and videos.
    with zipfile.ZipFile(FOLDER / "SC-Telemetry-dashboard.simhubdash", "w", zipfile.ZIP_DEFLATED) as z:
        add(z, f"{DASH_NAME}/{DASH_NAME}.djson", body)
        add(z, f"{DASH_NAME}/{DASH_NAME}.djson.metadata", json.dumps(metadata(
            len(screens), Category=None, Title=None, Description=None, Author="SC Telemetry (unofficial)"),
            indent=1) + "\n")
        for name, shape in SVGS.items():
            add(z, f"{DASH_NAME}/svg/{name}", shape)
        # SimHub shows these two pictures in its list of dashboards.
        preview = (FOLDER / "src" / "preview.png").read_bytes()
        for end in ("png", "00.png"):
            add(z, f"{DASH_NAME}/{DASH_NAME}.djson.{end}", preview)
        for v in videos:
            add(z, f"{DASH_NAME}/Videos/{v.name}", v.read_bytes())
    print(f"dashboard: {sum(len(s['Items']) for s in screens)} items, {len(SVGS)} drawings")


def add(z, name, data):
    """One zip entry with a fixed date, so the same sources always give the same package, byte for byte."""
    info = zipfile.ZipInfo(name, (1980, 1, 1, 0, 0, 0))
    info.compress_type = zipfile.ZIP_DEFLATED
    info.external_attr = 0o600 << 16  # what writestr gives a file by default
    z.writestr(info, data)


if __name__ == "__main__":
    main()
