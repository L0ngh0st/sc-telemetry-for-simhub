"""make_game_picture.py - draws plugin/StarCitizen.png, the picture SimHub shows for the game and its profiles.

The logo has the same shapes as plugin/Logo.cs: change them together. The stars and the joystick are plain drawings,
no game artwork. SimHub puts its own small gamepad badge at the top right, over the picture: that corner stays empty.
Run:  python tools/make_game_picture.py          needs Pillow, and Windows' Segoe UI
"""
import pathlib
import random

from PIL import Image, ImageDraw, ImageFont

OUT = pathlib.Path(__file__).resolve().parent.parent / "plugin" / "StarCitizen.png"
W, H, K = 920, 430, 4  # drawn K times larger, then reduced: smooth edges
TEAL, WHITE, GREY = (46, 196, 182), (242, 246, 248), (176, 196, 204)
DARK, GLOW = (11, 15, 21), (19, 53, 58)


def background():
    """Dark, with a teal glow behind the logo."""
    glow = Image.new("L", (W, H), 0)
    px = glow.load()
    for y in range(H):
        for x in range(W):
            away = (((x - 252) / 560) ** 2 + ((y - 215) / 360) ** 2) ** 0.5
            px[x, y] = round(255 * max(0.0, 1 - away) ** 1.1)
    return Image.composite(Image.new("RGB", (W, H), GLOW), Image.new("RGB", (W, H), DARK), glow)


def stars(image):
    """Faint and small, so the logo and the words stay the first thing seen. Always the same sky."""
    sky = random.Random(50)
    layer = Image.new("RGBA", (W * K, H * K), (0, 0, 0, 0))
    d = ImageDraw.Draw(layer)
    for i in range(150):
        x, y = sky.uniform(8, W - 8), sky.uniform(8, H - 8)
        bright = i % 12 == 0
        if 462 < x < 875 and 145 < y < 325 or ((x - 252) ** 2 + (y - 206) ** 2) ** 0.5 < 196 and bright:
            continue  # nothing behind the words, no bright star inside the ring
        r = sky.uniform(1.7, 2.4) if bright else sky.uniform(0.7, 1.4)
        colour = TEAL if sky.random() < 0.2 else (215, 230, 238)
        alpha = sky.randint(190, 235) if bright else sky.randint(70, 150)
        if bright:
            halo = r * 3
            d.ellipse([(x - halo) * K, (y - halo) * K, (x + halo) * K, (y + halo) * K], fill=colour + (22,))
        d.ellipse([(x - r) * K, (y - r) * K, (x + r) * K, (y + r) * K], fill=colour + (alpha,))
    layer = layer.resize((W, H), Image.LANCZOS)
    image.paste(layer, (0, 0), layer)


def logo(d):
    def p(x, y):  # the logo's own units (Logo.cs) to this picture
        return (252 + (x - 120) * 1.89) * K, (206 + (y - 105.5) * 1.89) * K

    r, w = 92, round(17 * K)
    box = p(120 - r - 4.5, 111 - r - 4.5) + p(120 + r + 4.5, 111 + r + 4.5)
    for start in (-66.7, 102.4):
        d.arc(box, start, start + 144.3, fill=TEAL, width=w)
    d.polygon([p(120, 10), p(135, 84), p(105, 84)], fill=TEAL)
    d.polygon([p(46, 94), p(194, 94), p(138, 118), p(120, 194), p(102, 118)], fill=WHITE)


def moved_out(points, by):
    """The closed shape with every edge moved out by 'by' (in when negative), corners kept sharp."""
    n = len(points)
    area = sum(points[i - 1][0] * points[i][1] - points[i][0] * points[i - 1][1] for i in range(n))
    by = by if area > 0 else -by
    out = []
    for i in range(n):
        (ax, ay), (bx, by_), (cx, cy) = points[i - 1], points[i], points[(i + 1) % n]
        ux, uy, vx, vy = bx - ax, by_ - ay, cx - bx, cy - by_
        u, v = (ux * ux + uy * uy) ** 0.5, (vx * vx + vy * vy) ** 0.5
        ux, uy, vx, vy = ux / u, uy / u, vx / v, vy / v
        k = by / (1 + ux * vx + uy * vy)
        out.append((bx + (uy + vy) * k, by_ - (ux + vx) * k))
    return out


def joystick(d, x, y, s):
    """A desk flight stick from the front, as the pilot sees it, in thin straight lines. Its build is that of a VKB Gladiator
    EVO, drawn freely, without name or logo: a wide head with four buttons, a thumb button on the left, a hand rest on the
    right, a sloped base with three wheels. (x, y) is the middle of its foot. Each part covers what is behind it."""
    wide = 2.4

    def at(points):
        return [((x + a * s) * K, (y + b * s) * K) for a, b in points]

    def part(points, colour):
        points = at(points)
        d.polygon(moved_out(points, wide * K / 2), fill=colour)
        d.polygon(moved_out(points, -wide * K / 2), fill=DARK)

    def button(cx, cy, r, full=False):
        (cx, cy), r = at([(cx, cy)])[0], r * s * K
        d.ellipse([(cx - r, cy - r), (cx + r, cy + r)], fill=TEAL)
        if not full:
            r -= wide * K * 0.85
            d.ellipse([(cx - r, cy - r), (cx + r, cy + r)], fill=DARK)

    part([(-22, -360), (24, -360), (24, -300), (-22, -300)], TEAL)                                        # neck
    part([(-88, -330), (88, -330), (150, -278), (200, -278), (242, -4), (-242, -4), (-200, -278), (-150, -278)], TEAL)  # base
    part([(-128, -200), (128, -200), (164, -46), (-164, -46)], TEAL)                                      # its panel
    for wheel in (-84, 0, 84):
        d.line(at([(wheel, -160), (wheel, -86)]), fill=TEAL, width=round(4.4 * K))
    part([(40, -432), (112, -432), (134, -352), (40, -352)], TEAL)                                        # hand rest
    part([(-104, -592), (-66, -622), (-44, -590), (-82, -560)], TEAL)                                     # thumb button
    part([(-46, -690), (-46, -606), (-96, -556), (-52, -484), (-52, -352), (56, -352), (50, -690)], WHITE)  # grip
    part([(-128, -824), (-90, -860), (62, -860), (96, -824), (96, -744), (50, -680), (-96, -680), (-128, -712)], WHITE)  # head
    button(-72, -800, 27)
    button(42, -800, 27)
    button(-14, -738, 32)
    button(-86, -722, 19, full=True)


def main():
    image = background()
    stars(image)
    big = image.resize((W * K, H * K), Image.LANCZOS)
    d = ImageDraw.Draw(big)
    logo(d)

    def words(text, x, base, size, colour, font):
        d.text((x * K, base * K), text, font=ImageFont.truetype(f"C:/Windows/Fonts/{font}.ttf", size * K), fill=colour, anchor="ls")
    words("SC Telemetry", 473, 206, 66, WHITE, "seguisb")
    words("for Star Citizen", 474, 264, 38, GREY, "segoeui")
    words("unofficial", 474, 316, 31, TEAL, "segoeui")
    joystick(d, 818, 402, 0.19)
    big.resize((W, H), Image.LANCZOS).save(OUT, optimize=True)
    print("Wrote", OUT, OUT.stat().st_size)


if __name__ == "__main__":
    main()
