"""The radio wheel's VEHICLE tab icons and the GTA VI menu's small pieces (Art/vehctl_*.png, Art/manifest_vehctl.txt).

Our own drawings in GTA VI's style, measured off the author's recording of the game (nothing of GTA VI's is copied): white
line icons, about half a tile wide, strokes about 3.5 px at 1080p with round ends, tinted in the game by RadioHud for
their state (a white picture drawn in a colour comes out that colour). Each icon is a 128 x 128 picture drawn for 64 x 64
at 1080p (rendered at 2x); they are drawn 4x bigger still and scaled down for smooth edges.

The pieces: the category column's dot (16) and the keyboard's up / down marker (32), and the strip's < and > (12 x 16).

The textures go into vix_vehctl (tools/build_txd.py packs every manifest_<group>.txt as vix_<group>).

    python tools/render/vehctl_icons.py [--sheet contact_sheet.png]
"""
import argparse
import math
import os

from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, "scripts", "ViExtras", "Art")

SS = 4                      # supersampling
ICON = 128                  # picture, px
CSS = 64                    # its size at 1080p
STROKE = 7.0                # 3.5 px at 1080p, at 2x
SHRINK = 0.85               # the drawings to about 48 px of the 108 tile; the stroke stays
WHITE = (255, 255, 255, 255)
EDGE = (20, 20, 26, 235)    # the text's dark edge (the display face's outline atlas)


class Pen:
    """Round-ended white strokes on a supersampled canvas, in 0..size units."""

    def __init__(self, size_px, units, height_px=None, shrink=1.0):
        self.k = size_px * SS / units
        self.shrink, self.c = shrink, units / 2.0
        self.img = Image.new("RGBA", (size_px * SS, (height_px or size_px) * SS), (0, 0, 0, 0))
        self.d = ImageDraw.Draw(self.img)

    def p(self, x, y):
        f, c = self.shrink, self.c
        return ((c + (x - c) * f) * self.k, (c + (y - c) * f) * self.k)

    def dot(self, x, y, r, fill=WHITE):
        cx, cy = self.p(x, y)
        rr = r * self.k
        self.d.ellipse((cx - rr, cy - rr, cx + rr, cy + rr), fill=fill)

    def line(self, pts, w=STROKE, closed=False, fill=WHITE):
        pts = list(pts)
        if closed:
            pts = pts + [pts[0]]
        px = [self.p(x, y) for x, y in pts]
        self.d.line(px, fill=fill, width=max(1, int(round(w * self.k))), joint="curve")
        for x, y in pts:
            self.dot(x, y, w / 2.0, fill)

    def arc(self, cx, cy, rx, ry, a0, a1, w=STROKE, fill=WHITE, steps=48):
        """An elliptical arc from a0 to a1 degrees (0 = right, 90 = down), as a polyline."""
        pts = []
        for i in range(steps + 1):
            a = math.radians(a0 + (a1 - a0) * i / steps)
            pts.append((cx + rx * math.cos(a), cy + ry * math.sin(a)))   # (shrunk with the points)
        self.line(pts, w, fill=fill)

    def circle(self, cx, cy, r, w=STROKE, fill=WHITE):
        self.arc(cx, cy, r, r, 0, 360, w, fill, steps=96)

    def done(self, size_px, height_px=None):
        return self.img.resize((size_px, height_px or size_px), Image.LANCZOS)


# ---- the car, side on, facing left (TRUNK and HOOD) ------------------------------------------

def car_body(pen, hood_open=False, trunk_open=False):
    # the bottom, with the wheel arches cut out
    pen.line([(14, 84), (24, 84)])
    pen.arc(36, 84, 12, 12, 180, 360)
    pen.line([(48, 84), (80, 84)])
    pen.arc(92, 84, 12, 12, 180, 360)
    pen.line([(104, 84), (114, 84)])
    # front, hood, glass, roof, rear glass, deck, rear
    front = [(14, 84), (14, 70), (18, 66)]
    if hood_open:
        pen.line(front + [(42, 62)])
        pen.line([(44, 58), (22, 40)])            # the bonnet up, hinged at the windscreen
    else:
        pen.line(front + [(44, 60)])
    pen.line([(44, 60), (56, 44), (82, 44), (92, 58)])
    if trunk_open:
        pen.line([(92, 60), (114, 64), (114, 84)])
        pen.line([(92, 56), (110, 36)])           # the boot lid up
    else:
        pen.line([(92, 58), (114, 62), (114, 84)])


# ---- a door, side on (DOORS, WINDOWS) ---------------------------------------------------------

DOOR = [(40, 24), (100, 24), (100, 104), (30, 104), (30, 58)]   # the front edge slants into the window line


def door_outline(pen):
    pen.line(DOOR, closed=True)


def window_frame(pen):
    pen.line([(46, 36), (88, 36), (88, 60), (38, 60)], closed=True)


def arrow_v(pen, cx, top, bottom, down):
    pen.line([(cx, top), (cx, bottom)], w=6)
    tip = bottom if down else top
    s = 1 if down else -1
    pen.line([(cx - 8, tip - 8 * s), (cx, tip), (cx + 8, tip - 8 * s)], w=6)


# ---- the icons --------------------------------------------------------------------------------

def headlight_lamp(pen, x0=68):
    # the lamp: a D, flat side to the road
    pen.line([(x0 + 10, 34), (x0, 34), (x0, 94), (x0 + 10, 94)])
    pen.arc(x0 + 10, 64, 30, 30, -90, 90)


def headlights_high(pen):
    headlight_lamp(pen)
    for y in (40, 56, 72, 88):
        pen.line([(22, y), (52, y)])


def headlights_low(pen):
    headlight_lamp(pen)
    for y in (40, 56, 72, 88):
        pen.line([(22, y + 10), (52, y)])         # dipped: the beams point down


def headlights_auto(pen):
    headlights_high(pen)
    # an A inside the lamp
    pen.line([(78, 80), (86, 50), (94, 80)], w=5)
    pen.line([(81, 70), (91, 70)], w=5)


def headlights_off(pen):
    headlight_lamp(pen, 50)


def hazards(pen):
    pen.line([(64, 18), (112, 104), (16, 104)], closed=True)
    pen.line([(64, 50), (88, 92), (40, 92)], closed=True)


def underglow(pen):
    # the car's belly, and the light under it
    pen.arc(64, 70, 46, 40, 180, 360)
    pen.line([(18, 70), (110, 70)])
    for x in (30, 46, 62, 78, 94):
        pen.line([(x + 2, 84), (x + 2, 98)])


def engine(pen):
    # a key, its head bottom left, with a spark
    pen.circle(42, 84, 18)
    pen.dot(42, 84, 5)
    pen.line([(55, 71), (104, 22)])
    pen.line([(88, 38), (100, 50)])
    pen.line([(97, 29), (109, 41)])
    for (x0, y0, x1, y1) in ((18, 46, 26, 54), (28, 32, 32, 44), (10, 62, 22, 64)):
        pen.line([(x0, y0), (x1, y1)], w=5)


def trunk(pen):
    car_body(pen, trunk_open=True)


def hood(pen):
    car_body(pen, hood_open=True)


def door(pen):
    door_outline(pen)
    window_frame(pen)
    pen.line([(70, 76), (88, 76)])               # the handle


def window_down(pen):
    door_outline(pen)
    window_frame(pen)
    arrow_v(pen, 66, 70, 96, True)


def window_up(pen):
    door_outline(pen)
    pen.line([(46, 36), (88, 36), (88, 46), (40, 46)], closed=True)   # the glass down in the door
    arrow_v(pen, 66, 60, 96, False)


def seat(pen):
    pen.line([(46, 14), (66, 14), (66, 30), (46, 30)], closed=True)   # the headrest
    pen.line([(46, 36), (68, 36), (60, 80), (36, 80)], closed=True)   # the back
    pen.line([(36, 86), (98, 86), (102, 98), (34, 98)], closed=True)  # the cushion
    pen.line([(48, 98), (48, 112)])
    pen.line([(88, 98), (88, 112)])


def indicator(pen, left):
    pts = [(14, 64), (56, 24), (56, 46), (114, 46), (114, 82), (56, 82), (56, 104)]
    if not left:
        pts = [(128 - x, y) for x, y in pts]
    pen.line(pts, closed=True)


def interior_light(pen):
    pen.line([(20, 30), (108, 30)])                # the roof lining
    pen.arc(64, 30, 28, 26, 0, 180)                # the lamp under it
    pen.line([(64, 72), (64, 98)])                 # its light
    pen.line([(42, 68), (28, 88)])
    pen.line([(86, 68), (100, 88)])


ICONS = {
    "headlights_auto": headlights_auto,
    "headlights_off": headlights_off,
    "headlights_low": headlights_low,
    "headlights_high": headlights_high,
    "hazards": hazards,
    "underglow": underglow,
    "engine": engine,
    "trunk": trunk,
    "hood": hood,
    "door": door,
    "window_down": window_down,
    "window_up": window_up,
    "seat": seat,
    "indicator_left": lambda p: indicator(p, True),
    "indicator_right": lambda p: indicator(p, False),
    "interior_light": interior_light,
}


# ---- the pieces -------------------------------------------------------------------------------

def dot():
    """The category column's dot: 14 across, white, with a dark 1.5 px edge (16 x 16 at 1080p)."""
    pen = Pen(32, 16)
    pen.dot(8, 8, 7.5, EDGE)
    pen.dot(8, 8, 6.0, WHITE)
    return pen.done(32)


def catkey():
    """The keyboard's marker on the category in use: a white disc 28 across with up / down marks (32 x 32)."""
    pen = Pen(64, 32)
    pen.dot(16, 16, 14.5, EDGE)
    pen.dot(16, 16, 13.0, WHITE)
    ink = (24, 24, 28, 255)
    pen.line([(11, 12), (16, 7), (21, 12)], w=2.4, fill=ink)
    pen.line([(11, 20), (16, 25), (21, 20)], w=2.4, fill=ink)
    pen.line([(16, 11), (16, 21)], w=2.4, fill=ink)
    return pen.done(64)


def arrow(right):
    """The strip's < and >: 7 x 12.6 at 1080p in a 12 x 16 picture."""
    pen = Pen(24, 12, 32)
    pts = [(2.5, 1.7), (9.5, 8.0), (2.5, 14.3)]
    if not right:
        pts = [(12 - x, y) for x, y in pts]
    pen.line(pts, w=2.0)
    return pen.done(24, 32)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--sheet", help="also write a contact sheet of every picture (on the tile's slate) here")
    args = ap.parse_args()
    os.makedirs(ART, exist_ok=True)
    made = []
    for name, draw in ICONS.items():
        pen = Pen(ICON, 128, shrink=SHRINK)
        draw(pen)
        made.append(("vehctl_" + name, pen.done(ICON), (CSS, CSS, 0, 0, CSS, CSS)))
    made.append(("vehctl_dot", dot(), (16, 16, 0, 0, 16, 16)))
    made.append(("vehctl_catkey", catkey(), (32, 32, 2, 2, 28, 28)))
    made.append(("vehctl_arrow_l", arrow(False), (12, 16, 0, 0, 12, 16)))
    made.append(("vehctl_arrow_r", arrow(True), (12, 16, 0, 0, 12, 16)))
    lines = ["# name  width height  boxX boxY  boxWidth boxHeight   (CSS px at 1080p)",
             "# The radio wheel's VEHICLE tab (GTA VI's look): white line icons, tinted in the game, and the menu's dots and",
             "# arrows. Our own drawings: tools/render/vehctl_icons.py"]
    for name, img, box in made:
        assert img.size[0] % 4 == 0 and img.size[1] % 4 == 0, name
        img.save(os.path.join(ART, name + ".png"))
        lines.append(name + " " + " ".join("%.2f" % v for v in box))
    with open(os.path.join(ART, "manifest_vehctl.txt"), "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    print("wrote %d pictures and manifest_vehctl.txt" % len(made))

    if args.sheet:
        cols, cell = 6, 140
        rows = (len(made) + cols - 1) // cols
        sheet = Image.new("RGBA", (cols * cell, rows * cell), (60, 64, 70, 255))
        d = ImageDraw.Draw(sheet)
        for i, (name, img, _) in enumerate(made):
            x, y = (i % cols) * cell, (i // cols) * cell
            d.rectangle((x + 6, y + 6, x + 6 + 108 * 2 // 2 + 20, y + 6 + 128), fill=(28, 27, 36, 255))
            sheet.alpha_composite(img, (x + 6 + (128 - img.size[0]) // 2, y + 6 + (128 - img.size[1]) // 2))
        sheet.save(args.sheet)
        print("sheet:", args.sheet)


if __name__ == "__main__":
    main()
