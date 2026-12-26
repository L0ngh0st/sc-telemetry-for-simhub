"""Build the SC Telemetry HUD for SimHub Dash Studio (1280x720, five screens = five tabs).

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
SHIELD_COLOR = f"if (!{HAS_SHIP}) return '{MUTED}'; return {SHIELD} < 0.25 ? '{WARNING}' : '{ACCENT}';"


# Out of the ship, on foot or on a spacewalk. An older plugin has no Stance.
EVA = f"({P('Stance')} == 'eva')"
OUTSIDE = f"({P('Stance')} == 'foot' || {EVA})"
# The MAIN tab shows the spaceman unless the game reports a ship and the player is not out of it: he is also there
# without a signal, in a menu, and on a seat that is no ship's.
# The plugin's View says so, in step with StanceChange; an older plugin has no View.
ABOARD = f"({P('View')} || ({P('View')} == null && {HAS_SHIP} && !{OUTSIDE}))"

# 0 while the hull is fine, 1 at 0% and during the explosion: how red the whole HUD is. Never under a visible tint
# while hull_low is on, so a limit set above the default (SC_HULL_LOW) turns the HUD red with the banner.
DAMAGE = (f"{P('Explosion')} > 0 ? 1 : {P('Connected')} && {P('vehicle.state.name')} && {N('derived.hull_low')} > 0 ? "
          f"Math.pow(Math.max(0.05, 1 - {P('derived.hull_ratio')} / {HULL_LOW:g}), .7) : 0")


def themed(color):
    """A Javascript expression for one of the teal colours: the same colour in the current theme, which turns
    red as the hull falls from 40% to 0%. Amber, red and grey never change, so a warning looks the same in
    every theme."""
    alpha, rgb = color[1:3], color[3:]
    def tone(accent):
        if rgb == ACCENT[3:]:
            return accent
        # BRIGHT is the accent mixed with 70% white.
        return "".join(f"{round(int(accent[i:i + 2], 16) * .3 + 255 * .7):02X}" for i in (0, 2, 4))
    colors = ",".join(f"{name}:'{tone(ship['accent'][1:])}'" for name, ship in SHIPS.items())
    # Halfway, the colour passes through a pale tone: a plain mix would be a grey that looks switched off.
    return (f"(function(f,t){{var k={DAMAGE},o='#{alpha}',i,a;if(!k)return o+f;"
            f"for(i=0;i<6;i+=2){{a=parseInt(f.substr(i,2),16);"
            f"o+=('0'+Math.min(255,Math.round(a+(parseInt(t.substr(i,2),16)-a)*k+220*k*(1-k))).toString(16)).slice(-2)}}"
            f"return o}})({{{colors}}}[$prop('SCTelemetry.Theme')] || '{rgb}', '{tone(CRITICAL[3:])}')")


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


def chart(name, x, y, w, h, value, low, high, label, digits=1, unit=""):
    frame = f'<path d="M1,{h + 28} V14 L14,1 H{w}" fill="none" stroke="{T}" stroke-opacity="0.5" stroke-width="1.5"/>'
    return [svg(name + "Frame", f"chart_{w}x{h}.svg", frame, x, y, w, h + 34),
            text(name + "Label", x + 18, y + 8, 160, 22, label, 16, MUTED),
            text(name + "Value", x + w - 130, y + 6, 126, 38, "--", 34, TEXT, 2, "Bold",
                 js("Text", f"{value}.toFixed({digits}) + '{unit}'")),
            # SimHub cuts a curve at the edge of its box: hold the value inside, so an extreme draws a flat line there.
            item("ChartItem", name, x + 8, y + 44, w - 8, h - 22,
                 js("CurrentValue", f"Math.min({low + (high - low) * .97:g}, Math.max({low + (high - low) * .03:g}, {value}))"),
                 ChartSuspended=False, ChartEnabled=True, CurrentValue=float(low), Minimum=float(low),
                 Maximum=float(high), UseMinimum=True, UseMaximum=True, LineColor=ACCENT, LineTickness=2,
                 PointsCount=160.0, MinimumRefreshIntervalMS=50.0)]


def tile(name, x, y, w, label, state_js, size=17, h=34):
    """Status tile. state_js returns 0 no data, 1 normal or on, 2 off, 3 minor, 4 major.
    The word changes with the colour, so colour is never the only sign."""
    def pick(*values):
        return f"var s = {state_js}; return [{','.join(repr(v) for v in values)}][s];"
    return text(name, x, y, w, h, label, size, MUTED, 1, bindings={
        **js("Text", pick(label, label, label + " OFF", label + " !", label + " !!")),
        **js("TextColor", pick("#FF56606E", ACCENT, MUTED, BG, BG)),
        **js("BackgroundColor", pick("#0A2EC4B6", OFF, "#0A2EC4B6", WARNING, CRITICAL))})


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
    return f'<g transform="translate(80,90)"><g>{half}</g><g transform="scale(-1,1)">{half}</g>{whole}</g>'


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
    them: a solid shape in the colour of the screen, which hides the floor and the stars behind the suit, the body and the visor in the theme's colour, the outline in the colour of the player's health."""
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
        for cx in {80 + x, 80 - x}:
            out.append(f'<path d="M{cx - w},{y + 90} Q{cx},{y + 90 + size * 2:.0f} {cx + w},{y + 90} Z" '
                       f'fill="{HI}" fill-opacity="0.85"/>')
    return "\n".join(out)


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
                    js("Opacity", f"var p = {PHASE}; return (!{ALERT} && {rule}) ? Math.min(60, {SPOOL} * 60) : 0;"),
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
            out.append(svg(f"Impact_{key}", f"impact_{key}.svg", glow_arc(187, middle, color), 320, 25, 640, 640,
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
            **js("Left", spot + f" return {CX} + 187 * Math.sin(a) - s / 2;"),
            **js("Top", spot + f" return {CY} - 187 * Math.cos(a) - s / 2;"),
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
    return out


SHAKE = (f"var h = {N('Hit')}; return {CX - 80} + (h > 0 ? ({N('HitHull')} > 0 ? 12 : 4) "
         "* Math.pow(1 - h, 2) * Math.sin(h * 45) : 0);")


def closing_in():
    """Missile: two sets of arrowheads close in on the ship, one second each, and the marks around it answer.
    They come from everywhere at once, because the game does not say where the missile is."""
    heads, marks = [], []
    for a in (45, 135, 225, 315):
        (x, y), (x1, y1), (x2, y2) = polar(320, 320, 268, a), polar(320, 320, 296, a - 5), polar(320, 320, 296, a + 5)
        heads += [f'<path d="M{x1:.1f},{y1:.1f} L{x:.1f},{y:.1f} L{x2:.1f},{y2:.1f}" fill="none" stroke="{W}" '
                  f'stroke-width="{w}" stroke-opacity="{o}" stroke-linejoin="round"/>' for w, o in ((14, .25), (5, 1))]
        (x1, y1), (x2, y2) = polar(320, 320, 203, a - 9), polar(320, 320, 203, a + 9)
        marks += [f'<path d="M{x1:.1f},{y1:.1f} A203,203 0 0 1 {x2:.1f},{y2:.1f}" fill="none" stroke="{W}" '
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
        **js("Text", f"{last} ? '▲  AIR VERY LOW' : '▲  LOW AIR'"), **show(alarm)})]


def alerts(rings):
    """Edge glow and one banner, in a soft wave (the corners are corners()). A hit wins over a missile, and both win
    over low hull. rings: this tab has the rings, so impacts and the missile lock are drawn around them."""
    missile = f"({MISSILE} && !{HIT})"
    punch = f"{CLOCK} var h = {N('Hit')}, fade = h > 0 ? Math.pow(1 - h, 1.6) : 0;"
    slab = '<polygon points="0,0 328,0 312,40 16,40" fill="{}"/>'
    low = f"{LIVE} && {N('derived.hull_low')} > 0 && !{ALERT}"
    outline = f'<polygon points="2,2 326,2 311,38 17,38" fill="#05080C" stroke="{C}" stroke-width="2.5"/>'
    # The edges swell with a hull impact over a fifth of a second, then breathe while the ship's hit light stays on.
    flare = f"({N('HitHull')} > 0 ? 100 * fade * Math.min(1, h / 0.17) : 0)"
    out = [svg("HitEdges", "edges_hit.svg", edges_svg(C), bindings=js(
               "Opacity", f"{punch} return Math.min(100, Math.max({flare}, {HIT} ? 25 + 20 * wave : 0));"), Opacity=0.0),
           svg("MissileEdges", "edges_missile.svg", edges_svg(W), bindings=js(
               "Opacity", f"{CLOCK} return {missile} ? 25 + 45 * wave : 0;"), Opacity=0.0)]
    if rings:
        out += closing_in() + impact()
        # Hit: three arrowheads on each side of the banner; the light runs inwards.
        for i in range(3):
            for flip, x in ((False, 400 + i * 22), (True, 862 - i * 22)):
                d = "M15,3 L4,20 L15,37" if flip else "M3,3 L14,20 L3,37"
                run = f"{CLOCK} return {HIT} ? 15 + 85 * Math.pow(Math.max(0, Math.cos((t - {i * .18:.2f}) * 2 * Math.PI)), 2) : 0;"
                way = "left" if flip else "right"
                out.append(svg(f"Run_{way}{i}", f"run_{way}.svg", f'<path d="{d}" fill="none" stroke="{C}" '
                               'stroke-width="5"/>', x, 104, 18, 40, js("Opacity", run), Opacity=0.0))
    # The ship's light gives no side and no target: those come from the last impact.
    words = (f"var side = ('' + {P('HitSide')}).toUpperCase(); return {HIT} ? ({N('HitHull')} > 0 ? 'HULL HIT' : 'SHIELD HIT') "
             f"+ (side ? '  ·  ' + side : '') : '▲  MISSILE WARNING';")
    return out + [
        svg("HitBanner", "banner_hit.svg", slab.format(C), 476, 104, 328, 40, show(HIT)),
        svg("MissileBanner", "banner_missile.svg", slab.format(W), 476, 104, 328, 40, show(missile)),
        svg("BannerFlash", "banner_flash.svg", slab.format("#FFFFFF"), 476, 104, 328, 40,
            js("Opacity", f"{punch} return {HIT} ? 85 * fade : 0;"), Opacity=0.0),
        text("AlertText", 476, 104, 328, 40, "", 25, BG, 1, "Bold", {**js("Text", words), **show(ALERT)}),
        svg("LowBanner", "banner_low.svg", outline, 476, 104, 328, 40, show(low)),
        text("LowText", 476, 104, 328, 40, "▲ HULL LOW", 24, CRITICAL, 1, "Bold", show(low)),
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
    return out + [
        rect("BoomFlash", 0, 0, 1280, 720, "#FFFFF3DC", js(
            "Opacity", t + "return t > 0 && t < 0.6 ? 100 * Math.pow(1 - t / 0.6, 2) : 0;"), Opacity=0.0),
        text("BoomText", 240, CY - 50, 800, 70, "CONTACT LOST", 58, CRITICAL, 1, "Bold", js("Opacity", t + words),
             Opacity=0.0),
        text("BoomSub", 240, CY + 22, 800, 30, "NO SIGNAL FROM THE PILOT", 20, MUTED, 1,
             bindings=js("Opacity", t + words), Opacity=0.0)]


# The tabs: small keys tucked into the bottom right corner mark, 10 px inside its critical line, with the same cut.
TAB_W, TAB_H, TAB_STEP, TAB_X, TAB_Y = 88, 26, 93, 786, 660


def tab_svg(on):
    key = f"M1,{TAB_H - 1} V11 L11,1 H{TAB_W - 1} V{TAB_H - 11} L{TAB_W - 11},{TAB_H - 1} Z"
    return (f'<path d="{key}" fill="{T}" fill-opacity="{.22 if on else .04}" stroke="{T}" '
            f'stroke-opacity="{1 if on else .32}" stroke-width="{2 if on else 1.3}"/>')


def navigation(active):
    out = []
    for i, (title, _) in enumerate(TABS):
        x, on = TAB_X + i * TAB_STEP, i == active
        out += [svg(f"TabKey{i}", f"tab_{'on' if on else 'off'}.svg", tab_svg(on), x, TAB_Y, TAB_W, TAB_H),
                text(f"Tab{i}", x, TAB_Y, TAB_W, TAB_H, title, 14, BRIGHT if on else MUTED, 1, "Bold" if on else "Normal")]
    return out + [text("Footer", 50, 668, 560, 18, FOOTER, 11, MUTED),
                  text("NoSignal", 50, 32, 330, 30, "NO SIGNAL  ·  start the bridge or the demo", 17, WARNING, 0,
                       "Bold", show(f"!{LIVE}"))]


def tab_buttons():
    """Invisible touch areas over the tab names. They must be the last items: anything above them,
    even at zero opacity, takes the touch."""
    behavior = "SimHub.Plugins.OutputPlugins.GraphicalDash.Behaviors.Buttons.GotoScreenBehavior, SimHub.Plugins"
    return [item("ButtonItem", f"TabButton{i}", TAB_X - 2 + i * TAB_STEP, 648, TAB_STEP, 50, IsEnabled=True, PressedOpacity=100,
                 TriggerAction="None", ButtonStyle=0, Behavior={"$type": behavior, "Settings": {
                     "ScreenId": screen_id(title), "DisableButtonIfCurrentScreen": True,
                     "ClearNavigationHistory": True}})
            for i, (title, _) in enumerate(TABS)]


def phases(y=604):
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


# The Main tab's side panel follows the moment. An older plugin has no View: plain flight stays.
LANDING, JUMPING = f"({P('View')} == 'landing')", f"({P('View')} == 'quantum')"
CRUISING = f"(!{LANDING} && !{JUMPING})"


def panel(condition, items, x=40):
    """A side panel of the Main tab, shown while the condition holds. It slides in from the right, x pixels, as it fades in."""
    c = f"var c = {N('ViewChange')}; c = c > 0 ? Math.min(1, c / .5) : 1; c = 1 - Math.pow(1 - c, 3); "
    for entry in items:
        bindings = entry.setdefault("Bindings", {})
        assert "Left" not in bindings and "Opacity" not in bindings, entry["Name"]
        bindings.update({**js("Left", f"{c}return {entry['Left']:g} + {x} * (1 - c);"), **js("Opacity", f"{c}return 100 * c;")})
    return only(condition, items)


def landing_panel():
    """Height, climb and gear, beside the ship."""
    left, height, climb = 960, N(FLIGHT + "radar_altitude"), N(FLIGHT + "vertical_speed_indicator")
    gear = f"('' + {P('vehicle.state.flight.state.gear')})"
    down = f"{N('vehicle.state.flight.state.is_landed')} > 0"
    return [*heading("LandHead", left, 150, 270, "HEIGHT ABOVE GROUND"),
            text("LandHeight", left, 178, 270, 84, "--", 70, TEXT, 0, "Bold", js("Text",
                 f"var a = {height}; return a <= 0 ? '--' : a > 10000 ? (a / 1000).toFixed(1) + ' km' : a.toFixed(0) + ' m';")),
            *heading("LandClimbHead", left, 286, 270, "CLIMB OR DESCENT"),
            text("LandClimb", left, 314, 270, 58, "--", 46, TEXT, 0, "Bold", js("Text",
                 f"var v = {climb}; return (v > 0.5 ? '▲ ' : v < -0.5 ? '▼ ' : '') + Math.abs(v).toFixed(0) + ' m/s';")),
            *heading("LandGearHead", left, 400, 270, "LANDING GEAR"),
            text("LandGear", left, 428, 270, 46, "--", 34, TEXT, 0, "Bold", {
                **js("Text", f"var g = {gear}; return {down} ? 'LANDED' : g.indexOf('_DEPLOYED') > 0 ? 'DOWN' : g.indexOf('_DEPLOYING') > 0 || "
                             f"g.indexOf('_RETRACTING') > 0 ? 'MOVING' : g.indexOf('_RETRACTED') > 0 ? 'UP' : '--';"),
                **js("TextColor", f"var g = {gear}; return !({down}) && g.indexOf('_RETRACTED') > 0 ? '{WARNING}' : '{TEXT}';")})]


def quantum_panel():
    """Where the jump goes, beside the countdown the rings already show."""
    left = 960
    return [*heading("JumpDestHead", left, 150, 270, "DESTINATION"),
            text("JumpDest", left, 178, 270, 76, "--", 28, TEXT, 0, "Bold",
                 js("Text", f"{P(QUANTUM + 'destination.display_name')} || '--'"), wrap=True),
            *heading("JumpDistHead", left, 270, 270, "DISTANCE LEFT"),
            text("JumpDist", left, 298, 270, 58, "--", 46, TEXT, 0, "Bold", js("Text",
                 f"var m = {N(QUANTUM + 'remaining_distance_m')}; return m <= 0 ? '--' : m > 1e9 ? (m / 1e9).toFixed(2) + ' Gm' : "
                 "m > 1e6 ? (m / 1e6).toFixed(1) + ' Mm' : (m / 1000).toFixed(0) + ' km';")),
            *heading("JumpCalHead", left, 384, 130, "CALIBRATION"),
            text("JumpCal", left, 412, 130, 46, "--", 34, TEXT, 0, "Bold",
                 js("Text", f"Math.round({N(QUANTUM + 'calibration_ratio')} * 100) + '%'")),
            *heading("JumpFuelHead", left + 140, 384, 130, "QT FUEL"),
            text("JumpFuel", left + 140, 412, 130, 46, "--", 34, TEXT, 0, "Bold",
                 js("Text", f"Math.round({N(FLIGHT + 'quantum_fuel')} * 100) + '%'"))]


FOUR_SIDES = f"{N('vehicle.state.shields.faces.count')} >= 4"


def shield_ring(r=178, thick=16):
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


def shield_zones(r=178, thick=16):
    """The faint track of the shield ring and the lines that cut it into blocks. On a ship with four sides both stop
    at each side: the gaps, two blocks wide, are really empty, so the quantum tunnel shows through."""
    sides = [(a + 7.5, a + 82.5) for a in (-45, 45, 135, 225)]
    zones = "".join(unlit(r, thick, *side) + spokes(CX, CY, r, thick, *side, 10, ends=False) for side in sides)
    whole = unlit(r, thick, 0, 359.9) + spokes(CX, CY, r, thick, 0, 360, 48)
    return [svg("ShieldZones", f"shield_zones_{thick}.svg", zones, bindings=show(FOUR_SIDES)),
            svg("ShieldWhole", f"shield_whole_{thick}.svg", whole, bindings=show(f"!({FOUR_SIDES})"))]


# ---------------------------------------------------------------- screens

def main_screen():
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
    out.append(arc("HullRing", CX, CY, 152, 7, 0, 360, HULL, TEXT, HULL_COLOR, 48))
    out.append(arc("SpeedArc", CX, CY, 262, 22, 230.4, 309.6, f"{speed} / {SPEED_MAX}", steps=26))
    # Boost fills upwards on the right. The gauge only runs clockwise, so its start angle moves instead.
    out.append(arc("BoostArc", CX, CY, 262, 22, 129.6, 129.6, "return 100;",
                   color_js=f"return {boost} > 0.9 ? '{BRIGHT}' : '{ACCENT}';",
                   extra=js("MinAngle", f"129.6 - 79.2 * Math.round(Math.min(1, Math.max(0, {boost})) * 26) / 26")))
    out.append(arc("SpoolArc", CX, CY, 118, 12, 225, 495, SPOOL, BRIGHT,
                   f"return {PHASE} == 'ALIGNING' ? '{WARNING}' : '{BRIGHT}';", 30, extra=show(busy)))
    out.append(svg("SpoolTrack", "spool_track.svg", unlit(118, 12, 225, 495), bindings=show(busy)))
    out.append(svg("RingTracks", "ring_tracks.svg", "\n".join([
        unlit(152, 7, 0, 359.9), unlit(262, 22, 230.4, 309.6), unlit(262, 22, 50.4, 129.6)])))
    gaps = "\n".join([spokes(CX, CY, 152, 7, 0, 360, 48),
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
                               (f"flame_idle_{name}", flames_svg(14, ship), 200), (f"flame_boost_{name}", flames_svg(38, ship), 200)):
            draw(file + ".svg", shape, 160, h)
    def layer(name, start, h, bindings, end="", **more):
        file = f"{start}origin{end}.svg"
        return item("SVGItem", name, CX - 80, CY - 106, 160, h, {**js("SVGFile", ship_file(start, end)), **bindings},
                    SVGFile=file, SVGPath="", **more)
    out += [layer("Ship", "ship_", 180, {**show(idle), **js("Left", SHAKE)}),
            layer("ShipLine", "ship_", 180, {**show(idle), **js("FillColor", HULL_COLOR), **js("Left", SHAKE)}, "_line",
                  UseFillColor=True, FillMode=0, FillColor=TEXT),
            layer("FlameIdle", "flame_idle_", 200, show(f"{idle} && {LIVE}")),
            layer("FlameBoost", "flame_boost_", 200, js("Opacity", f"{idle} ? Math.min(100, {boost} * 100) : 0"))]
    travelling = f"{PHASE} == 'TRAVELING'"
    out += [
        text("HullValue", CX - 80, CY + 82, 160, 40, "--", 35, TEXT, 1, "Bold",
             {**js("Text", f"{HAS_SHIP} ? Math.round({HULL} * 100) + '%' : '--'"), **js("TextColor", HULL_COLOR), **show(idle)}),
        text("HullLabel", CX - 80, CY + 116, 160, 20, "HULL", 15, MUTED, 1, bindings=show(idle)),
        text("JumpValue", CX - 100, CY - 42, 200, 74, "", 64, BRIGHT, 1, "Bold",
             {**js("Text", f"{travelling} ? Math.ceil({N(QUANTUM + 'eta_seconds')}) + 's' : Math.round({SPOOL} * 100) + '%'"),
              **show(busy)}),
        text("JumpLabel", CX - 100, CY + 30, 200, 22, "", 16, TEXT, 1,
             bindings={**js("Text", f"{travelling} ? 'TO ARRIVAL' : 'SPOOL'"), **show(busy)}),
        text("ShieldValue", CX - 120, CY + 194, 240, 26, "--", 19, ACCENT, 1, "Bold",
             {**js("Text", f"'SHIELD ' + ({HAS_SHIP} ? Math.round({SHIELD} * 100) + '%' : '--')"), **js("TextColor", SHIELD_COLOR)})]
    # Sides
    out += number("Speed", 120, 292, 200, 78, speed, "SPEED  M/S")
    cruise = number("Boost", 915, 312, 140, 50, boost, "BOOST", "%", scale=100)
    out += chart("GForce", 50, 78, 280, 94, N(FLIGHT + "g_meter.current"), -4, 10, "G-FORCE")
    for i, (path, label) in enumerate((("hydrogen_fuel", "H2"), ("quantum_fuel", "QT"), ("boost.reserves", "BST"))):
        cruise += column("Fuel" + label, 1090 + i * 52, 190, N(FLIGHT + path), label)
    out += panel(CRUISING, cruise) + panel(LANDING, landing_panel()) + panel(JUMPING, quantum_panel())
    # The ship's own warning panel
    for i, code in enumerate(("pwr", "wpn", "thr", "shld", "cool", "qdrv", "radr", "prox")):
        out.append(tile("Warn_" + code, 50 + i % 4 * 82, 520 + i // 4 * 42, 76, code.upper(), annunciator(code), 16))
    return out + phases()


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


def suit_screen():
    """The MAIN tab by default: the ship takes its place while the player is aboard one."""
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
        draw(f"icon_{name.lower()}.svg", icon, 44, 44)
        return [item("SVGItem", name + "Icon", left - 2, y - 58, 54, 54, js("FillColor", state(value, known, fine)),
                     SVGFile=f"icon_{name.lower()}.svg", SVGPath="", UseFillColor=True, FillMode=0, FillColor=fine),
                text(name, left, y, 250, 84, "--", 70, fine, 0, "Bold", {
                    **js("Text", f"{known} ? Math.round({value} * 100) + '%' : '--'"), **js("TextColor", state(value, known, fine))}),
                text(name + "Label", left + 2, y + 80, 250, 22, label, 16, MUTED),
                # Low is a word too, so the colour is never the only sign.
                text(name + "Low", left + 2, y + 104, 250, 26, "", 20, WARNING, 0, "Bold", {
                    **js("Text", f"!{known} || {value} >= 0.5 ? '' : {value} < 0.25 ? '▲ VERY LOW' : '▲ LOW'"),
                    **js("TextColor", f"{value} < 0.25 ? '{CRITICAL}' : '{WARNING}'")})]
    out += vital("Oxygen", 156, "OXYGEN  ·  OUTER RING", oxygen, has_oxygen, ACCENT, o2)
    out += vital("Health", 350, "HEALTH  ·  INNER RING", health, has_health, TEXT, cross)
    # Water and food run down over hours, so they are two small lines, and warn later than oxygen and health.
    drop = f'<path d="M22,5 C28,14 34,20 34,28 A12,12 0 0 1 10,28 C10,20 16,14 22,5 Z" {line}/>'
    fork = (f'<path d="M9,5 V13 Q9,18 14,18 Q19,18 19,13 V5 M14,5 V39" {line}/>'
            f'<path d="M32,39 V5 Q25,9 25,18 V24 H32" {line}/>')
    for i, (name, label, path, icon) in enumerate((("Water", "WATER", "thirst", drop), ("Food", "FOOD", "hunger", fork))):
        value, known = gauge(path)
        y = 498 + i * 40
        color = js("TextColor", f"if (!{known}) return '{MUTED}'; return {value} < 0.1 ? '{CRITICAL}' : {value} < 0.25 ? '{WARNING}' : '{TEXT}';")
        draw(f"icon_{name.lower()}.svg", icon, 44, 44)
        out += [item("SVGItem", name + "Icon", left, y + 1, 28, 28, js("FillColor", color["TextColor"]["Formula"]["Expression"]),
                     SVGFile=f"icon_{name.lower()}.svg", SVGPath="", UseFillColor=True, FillMode=0, FillColor=TEXT),
                text(name + "Label", left + 38, y, 160, 30, label, 16, MUTED, bindings={
                    **js("Text", f"!{known} || {value} >= 0.25 ? '{label}' : {value} < 0.1 ? '{label}  ▲ VERY LOW' : '{label}  ▲ LOW'"),
                    **js("TextColor", f"!{known} || {value} >= 0.25 ? '{MUTED}' : {value} < 0.1 ? '{CRITICAL}' : '{WARNING}'")}),
                text(name, left + 145, y, 85, 30, "--", 24, TEXT, 2, "Bold", {
                    **js("Text", f"{known} ? Math.round({value} * 100) + '%' : '--'"), **color})]
    # The heartbeat line: the shape of one beat, drawn again at each one. Flat without a heart rate.
    # The peak is cut at 1 and wider than a real one: a chart point every 30 ms would miss a sharp peak now and then.
    wave = " + ".join(f"{a} * Math.exp(-Math.pow((q - {c}) / {w}, 2))" for c, w, a in (
        (.14, .04, .13), (.29, .02, -.14), (.35, .055, 1.5), (.42, .025, -.3), (.64, .06, .24)))
    out += [text("HeartLabel", 950, 92, 180, 22, "HEARTBEAT", 16, MUTED),
            svg("HeartFrame", "heart_frame.svg", f'<path d="M1,124 V14 L14,1 H290" fill="none" stroke="{T}" '
                'stroke-opacity="0.5" stroke-width="1.5"/>', 940, 84, 290, 126),
            item("ChartItem", "Heart", 948, 118, 280, 88,
                 {**js("CurrentValue", f"var q = ({beat} + .35) % 1; return {rate} > 0 ? Math.min(1, {wave}) : 0;"),
                  **js("LineColor", racing(ACCENT))},
                 ChartSuspended=False, ChartEnabled=True, CurrentValue=0.0, Minimum=-0.4, Maximum=1.1, UseMinimum=True,
                 UseMaximum=True, LineColor=ACCENT, LineTickness=2, PointsCount=100.0, MinimumRefreshIntervalMS=30.0),
            text("HeartValue", 940, 214, 190, 84, "--", 70, TEXT, 0, "Bold", {
                **js("Text", f"{rate} > 0 ? Math.round({rate}) : '--'"), **js("TextColor", racing(TEXT))}),
            text("HeartHigh", 942, 318, 190, 26, "▲ HIGH", 20, WARNING, 0, "Bold", show(f"{LIVE} && {rate} >= {HEART_HIGH}")),
            text("HeartUnit", 942, 294, 190, 22, "BEATS A MINUTE", 16, MUTED)]
    out += heading("AroundHead", 940, 372, 290, "AROUND YOU")
    air = f"{N('actor.environment.breathable_atmosphere')} > 0"
    rows = (("Air", "AIR", f"{air} ? 'BREATHABLE' : '▲ NOT BREATHABLE'", f"{LIVE} && !({air}) ? '{WARNING}' : '{TEXT}'"),
            ("Pressure", "PRESSURE", f"{N('actor.vitals.pressure')}.toFixed(1) + ' atm'", None),
            ("Gravity", "GRAVITY", f"{N('actor.vitals.gravity')}.toFixed(1) + ' G'", None),
            ("Outside", "OUTSIDE", f"{N('actor.environment.external_temperature')}.toFixed(0) + ' °C'", None))
    for i, (name, label, value, color) in enumerate(rows):
        y = 404 + i * 40
        out += [text(name + "Label", 940, y, 110, 30, label, 16, MUTED),
                text(name, 1030, y, 200, 30, "--", 21, TEXT, 2, "Bold", {**js("Text", f"{LIVE} ? {value} : '--'"), **(js("TextColor", color) if color else {})})]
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
    level = (f"var p = {HAS_SHIP} ? {lights} : '', air = {air}, now = {ALERT} || air < .5, "
             f"n = !{LIVE} ? 0 : {HIT} || {N('derived.hull_low')} > 0 || air < .25 || {share('health')} < .25 || p.indexOf('MAJOR') >= 0 ? 2 : "
             f"{MISSILE} || air < .5 || {share('health')} < .5 || p.indexOf('MINOR') >= 0 || "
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


def systems_screen():
    out = heading("PowerHead", 60, 70, 520, "POWER")
    groups = (("POWER PLANTS", "powerplants"), ("ENGINES", "engines"), ("WEAPONS", "weapons"),
              ("SHIELD GENERATORS", "shield_generators"), ("SHIELD EMITTERS", "shield_emitters"),
              ("COOLERS", "coolers"), ("LIFE SUPPORT", "life_support"), ("SENSORS", "sensors"),
              ("GRAVITY", "gravity_generators"))

    def blocks(opacity):
        return "".join(f'<polygon points="{4 + b * 19},0 {18 + b * 19},0 {14 + b * 19},20 {b * 19},20" '
                       f'fill="{T}" fill-opacity="{opacity}"/>' for b in range(10))
    for i, (label, path) in enumerate(groups):
        # With no signal a row says "--": the last value, or none at all, is not a system switched off.
        y, on = 116 + i * 56, f"{LIVE} && {N('vehicle.state.power.' + path)} > 0"
        out += [text(f"Pow{i}", 60, y, 250, 34, label, 21),
                svg(f"PowOff{i}", "switch_off.svg", blocks(.14), 310, y + 7, 190, 20),
                svg(f"PowOn{i}", "switch_on.svg", blocks(1), 310, y + 7, 190, 20, show(on)),
                text(f"PowState{i}", 515, y, 65, 34, "--", 21, MUTED, 2, "Bold",
                     {**js("Text", f"!{LIVE} ? '--' : ({on}) ? 'ON' : 'OFF'"), **js("TextColor", f"({on}) ? '{ACCENT}' : '{MUTED}'")})]
    out += heading("WarnHead", 680, 70, 540, "WARNING PANEL")
    panel = (("pwr", "POWER"), ("wpn", "WEAPONS"), ("thr", "THRUSTERS"), ("shld", "SHIELDS"), ("cool", "COOLING"),
             ("qdrv", "QUANTUM"), ("radr", "RADAR"), ("prox", "PROXIMITY"), ("hit", "HIT"), ("misl", "MISSILE"))
    for i, (code, label) in enumerate(panel):
        out.append(tile("Panel_" + code, 680 + i % 2 * 276, 116 + i // 2 * 96, 264, label, annunciator(code), 26, 84))
    out.append(text("WarnLegend", 680, 604, 540, 24, "!  minor issue     !!  major issue", 17, MUTED))
    return out


def quantum_screen():
    calibration = N(QUANTUM + "calibration_ratio")
    out = [arc("QSpool", CX, CY, 178, 20, 225, 495, SPOOL, ACCENT,
               f"return {PHASE} == 'ALIGNING' ? '{WARNING}' : '{ACCENT}';", 40),
           arc("QCalibration", CX, CY, 146, 10, 225, 495, calibration, BRIGHT, None, 40),
           svg("QTracks", "quantum_tracks.svg", unlit(178, 20, 225, 495) + unlit(146, 10, 225, 495)),
           svg("QGaps", "quantum_gaps.svg", spokes(CX, CY, 178, 20, 225, 495, 40) + spokes(CX, CY, 146, 10, 225, 495, 40)),
           text("QState", CX - 120, CY - 66, 240, 40, "--", 32, BRIGHT, 1, "Bold",
                js("Text", f"{LIVE} ? ({STATE}.replace('QUANTUM_TRAVEL_STATE_', '') || '--') : '--'")),
           text("QSpoolValue", CX - 120, CY - 20, 240, 70, "--", 60, TEXT, 1, "Bold",
                js("Text", f"Math.round({SPOOL} * 100) + '%'")),
           text("QSpoolLabel", CX - 120, CY + 46, 240, 22, "SPOOL", 16, MUTED, 1),
           text("QCalValue", CX - 120, CY + 112, 240, 26, "--", 19, BRIGHT, 1, "Bold",
                js("Text", f"'CALIBRATION ' + Math.round({calibration} * 100) + '%'"))]
    out += heading("QDestHead", 60, 190, 320, "DESTINATION")
    out.append(text("QDest", 60, 222, 340, 50, "--", 32, TEXT, 0, "Bold",
                    js("Text", f"{LIVE} && {P(QUANTUM + 'destination.display_name')} || '--'")))
    out += heading("QDistHead", 60, 310, 320, "DISTANCE LEFT")
    out.append(text("QDist", 60, 342, 340, 56, "--", 46, TEXT, 0, "Bold",
                    js("Text", f"var m = {N(QUANTUM + 'remaining_distance_m')}; return m <= 0 ? '--' : m > 1e9 ? "
                       "(m / 1e9).toFixed(2) + ' Gm' : m > 1e6 ? (m / 1e6).toFixed(1) + ' Mm' : "
                       "(m / 1000).toFixed(0) + ' km';")))
    out += heading("QEtaHead", 60, 430, 320, "ARRIVAL")
    out.append(text("QEta", 60, 462, 340, 56, "--", 46, TEXT, 0, "Bold",
                    js("Text", f"var s = Math.ceil({N(QUANTUM + 'eta_seconds')}); return s <= 0 ? '--' : "
                       "Math.floor(s / 60) + ':' + ('0' + s % 60).slice(-2);")))
    out += column("QFuel", 1010, 190, N(FLIGHT + "quantum_fuel"), "QT")
    out += column("QH2", 1100, 190, N(FLIGHT + "hydrogen_fuel"), "H2")
    return out + phases()


def flight_screen():
    g = N(FLIGHT + "g_meter.current")
    out = [arc("GDial", CX, CY, 178, 20, 225, 495, f"{g} / 10", ACCENT,
               f"return {g} > 7 ? '{CRITICAL}' : {g} > 5 ? '{WARNING}' : '{ACCENT}';", 40),
           svg("GTrack", "g_track.svg", unlit(178, 20, 225, 495)),
           svg("GGaps", "g_gaps.svg", spokes(CX, CY, 178, 20, 225, 495, 40))]
    out += number("GNow", CX - 110, CY - 70, 220, 84, g, "G-FORCE", digits=1)
    out.append(text("GPeak", CX - 110, CY + 86, 220, 28, "--", 20, MUTED, 1, "Bold",
                    js("Text", f"'PEAK ' + {N(FLIGHT + 'g_meter.max')}.toFixed(1) + ' G'")))
    out += chart("SpeedTrace", 60, 78, 330, 120, N(FLIGHT + "speed"), 0, SPEED_MAX, "SPEED  M/S", 0)
    out += heading("AltHead", 60, 270, 330, "HEIGHT ABOVE GROUND")
    out.append(text("Alt", 60, 302, 330, 56, "--", 46, TEXT, 0, "Bold",
                    js("Text", f"var a = {N(FLIGHT + 'radar_altitude')}; return a <= 0 ? '--' : a > 10000 ? "
                       "(a / 1000).toFixed(1) + ' km' : a.toFixed(0) + ' m';")))
    out += heading("VsHead", 60, 384, 330, "CLIMB OR DESCENT")
    out.append(text("Vs", 60, 416, 330, 56, "--", 46, TEXT, 0, "Bold",
                    js("Text", f"var v = {N(FLIGHT + 'vertical_speed_indicator')}; return (v > 0.5 ? '▲ ' : "
                       "v < -0.5 ? '▼ ' : '') + Math.abs(v).toFixed(0) + ' m/s';")))
    for i, (path, label) in enumerate((("hydrogen_fuel", "H2"), ("boost.output", "BOOST"), ("boost.reserves", "BST"))):
        out += column("F" + label, 960 + i * 90, 110, N(FLIGHT + path), label)
    flags = (("COUPLED", "ifcs_coupled"), ("G-SAFE", "ifcs_g_safe"), ("GRAVITY", "ifcs_gravity_compensation"),
             ("CRUISE", "ifcs_cruise_mode"), ("LIMITER", "ifcs_speed_limiter"), ("PROXIMITY", "ifcs_proximity_assist"),
             ("STABILITY", "ifcs_stability"), ("ESP", "ifcs_esp"))
    for i, (label, path) in enumerate(flags):
        out.append(tile("Flag" + label, 60 + i * 146, 560, 138, label,
                        on_off(f"vehicle.state.flight.settings.{path}.active"), 18, 40))
    gear = f"('' + {P('vehicle.state.flight.state.gear')}).replace('VEHICLE_COMPONENT_DEPLOYMENT_STATE_', '')"
    landed = f"{N('vehicle.state.flight.state.is_landed')} > 0"
    out.append(text("Gear", 60, 608, 560, 30, "--", 20, MUTED, 0, "Bold",
                    js("Text", f"!{LIVE} ? '--' : 'GEAR ' + ({gear}.replace('UNSPECIFIED', '').replace('null', '') || '--')"
                       f" + '     ' + ({landed} ? 'LANDED' : 'IN FLIGHT')")))
    return out


def combat_screen():
    out = shield_ring(178, 26) + [
        arc("CHull", CX, CY, 142, 14, 0, 360, HULL, TEXT, HULL_COLOR, 48),
        svg("CTracks", "combat_tracks.svg", unlit(142, 14, 0, 359.9)),
        svg("CGaps", "combat_gaps.svg", spokes(CX, CY, 142, 14, 0, 360, 48)),
        *shield_zones(178, 26),
        text("CHullValue", CX - 110, CY - 56, 220, 84, "--", 72, TEXT, 1, "Bold",
             {**js("Text", f"{HAS_SHIP} ? Math.round({HULL} * 100) + '%' : '--'"), **js("TextColor", HULL_COLOR)}),
        text("CHullLabel", CX - 110, CY + 26, 220, 22, "HULL", 16, MUTED, 1),
        text("CShieldValue", CX - 110, CY + 58, 220, 28, "--", 21, ACCENT, 1, "Bold",
             {**js("Text", f"'SHIELD ' + ({HAS_SHIP} ? Math.round({SHIELD} * 100) + '%' : '--')"), **js("TextColor", SHIELD_COLOR)})]
    for label, x, y, align in (("FRONT", CX - 50, CY - 222, 1), ("BACK", CX - 50, CY + 198, 1),
                               ("LEFT", CX - 302, CY - 12, 2), ("RIGHT", CX + 202, CY - 12, 0)):
        out.append(text("Side" + label, x, y, 100, 24, label, 16, MUTED, align))
    out += heading("PresetHead", 60, 110, 300, "WEAPON GROUP")
    out.append(text("Preset", 60, 142, 290, 46, "--", 30, TEXT, 0, "Bold",
                    js("Text", f"{LIVE} && {P('weapons.preset_name')} || '--'")))
    out += number("Weapons", 60, 220, 140, 64, N("weapons.weapons.count"), "WEAPONS", align=0)
    out += number("Counter", 200, 220, 160, 64, N("weapons.countermeasures.count"), "COUNTERMEASURES", align=0)
    mode = (f"('' + {P('vehicle.state.master_mode.mode')}).replace('VEHICLE_MASTER_MODE_', '')"
            ".replace('UNSPECIFIED', '').replace('null', '')")
    out += heading("ModeHead", 60, 350, 300, "MASTER MODE")
    out.append(text("Mode", 60, 382, 290, 46, "--", 30, TEXT, 0, "Bold", js("Text", f"{LIVE} && {mode} || '--'")))
    out += [tile("CHit", 60, 470, 144, "HIT", annunciator("hit"), 22, 60),
            tile("CMissile", 216, 470, 144, "MISSILE", annunciator("misl"), 22, 60)]
    task = "actor.state.tracked_contract.details."
    out += heading("TaskHead", 920, 110, 300, "CONTRACT")
    out.append(text("Task", 920, 142, 310, 90, "--", 24, TEXT, 0, "Bold",
                    js("Text", f"{LIVE} && {P(task + 'title')} || '--'"), wrap=True))
    out += heading("GoalHead", 920, 260, 300, "OBJECTIVE")
    out.append(text("Goal", 920, 292, 310, 120, "--", 21, TEXT, 0,
                    bindings=js("Text", f"{LIVE} && {P(task + 'current_objective.text')} || '--'"), wrap=True))
    out += heading("DoneHead", 920, 440, 300, "PROGRESS")
    out.append(text("Done", 920, 472, 310, 50, "--", 34, TEXT, 0, "Bold",
                    js("Text", f"var t = {N(task + 'objectives_total')}; return t > 0 ? "
                       f"{N(task + 'objectives_completed')} + ' / ' + t : '--';")))
    return out


TABS = [("MAIN", main_screen), ("SYSTEMS", systems_screen), ("QUANTUM", quantum_screen),
        ("FLIGHT", flight_screen), ("COMBAT", combat_screen)]


def screen(index, title, build):
    TAG["tag"] = title + ":"
    back = tunnel() if title in ("MAIN", "QUANTUM") else []
    body = [*back, *build()]
    if title == "MAIN":
        body = only(ABOARD, body) + only(f"!{ABOARD}", suit_screen()) + boarding()
    body += corners()
    return {"InGameScreen": True, "IdleScreen": True, "PitScreen": False, "ScreenId": screen_id(title),
            "ForegroundLayerScreenId": gid("screen:fg:" + title), "BackgroundLayerScreenId": gid("screen:bg:" + title),
            "IsForegroundLayer": False, "IsBackgroundLayer": False, "BackgroundColor": BG, "IsSelected": index == 0,
            "Items": [*map(apply_theme, [*body, *navigation(index), *low_air(), *alerts(title != "SYSTEMS"), *jump_flash(), *explosion(), *tab_buttons()])],
            "Id": screen_id(title), "Name": title, "Sid": 0}


def metadata(count, **more):
    return {"ScreenCount": float(count), "InGameScreensIndexs": list(range(count)), "IdleScreensIndexs": list(range(count)),
            "MainPreviewIndex": 0, "IsOverlay": False, "Width": 1280.0, "Height": 720.0, "OverlaySizeWarning": True,
            "MetadataVersion": 2.0, "EnableOnDashboardMessaging": True, "PitScreensIndexs": [], **more}


def main():
    # The plugin picks the theme by these ids and class name prefixes: both files must agree.
    known = dict(re.findall(r'new\[\] \{ "(\w+)", "[^"]+", "(\w+)_" \}', (ROOT / "plugin/Themes.cs").read_text("utf-8")))
    if known != {name: ship["prefix"] for name, ship in SHIPS.items()}:
        raise SystemExit("ships.json and plugin/Themes.cs do not list the same manufacturers.")
    words = [w for m in SHIP_MODELS.values() for w in m["match"]]
    if len(words) != len(set(words)) or set(SHIPS) & set(SHIP_MODELS):
        raise SystemExit("models.json: a word or an id is used twice.")
    # Every check comes before the first file is written, so a failed build leaves the folder as it was.
    videos = sorted((FOLDER / "Videos").glob("tunnel_*.*"))
    if len(videos) != 4:
        raise SystemExit("The tunnel videos are missing: run  python tools/render_tunnel.py  first.")
    screens = [screen(i, title, build) for i, (title, build) in enumerate(TABS)]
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
    print(f"dashboard: {len(screens)} tabs, {sum(len(s['Items']) for s in screens)} items, {len(SVGS)} drawings")


def add(z, name, data):
    """One zip entry with a fixed date, so the same sources always give the same package, byte for byte."""
    info = zipfile.ZipInfo(name, (1980, 1, 1, 0, 0, 0))
    info.compress_type = zipfile.ZIP_DEFLATED
    info.external_attr = 0o600 << 16  # what writestr gives a file by default
    z.writestr(info, data)


if __name__ == "__main__":
    main()
