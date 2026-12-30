"""The binoculars' weapon-wheel picture (scripts/Hud/Equipment/binoculars.png), redrawn at 2x as our own drawing.

The old picture was 184 x 172 and soft (test list 3.0 alpha 1.1, section 7: "the binoculars tile is low
resolution"). This draws the same subject, a pair of roof-prism binoculars seen from the front, dark rubber armour
with a lighter top light and a darker base, in the same framing, at 368 x 344. hudpack.txt keeps its 184 x 172 box,
so the wheel lays it out as before; only the pixels are sharper. Goes into vihud_equipment with the pack.

    python tools/render/binoculars_art.py            -> scripts/Hud/Equipment/binoculars.png
    VI_ART_OUT=<folder> python tools/render/binoculars_art.py   -> there instead
"""
import os
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.environ.get('VI_ART_OUT') or os.path.join(ROOT, 'scripts', 'Hud', 'Equipment')
W, H = 368, 344
SS = 3

BODY = (74, 70, 68)
BODY_LIGHT = (122, 116, 110)
BODY_DARK = (38, 36, 36)
RIM = (24, 23, 24)


def vgrad(w, h, top, mid, bottom):
    g = Image.new('RGB', (1, h))
    for y in range(h):
        t = y / max(1, h - 1)
        if t < 0.35:
            k = t / 0.35
            c = tuple(int(top[i] + (mid[i] - top[i]) * k) for i in range(3))
        else:
            k = (t - 0.35) / 0.65
            c = tuple(int(mid[i] + (bottom[i] - mid[i]) * k) for i in range(3))
        g.putpixel((0, y), c)
    return g.resize((w, h))


def hgrad_mask(w, h, edge):
    # darker towards both sides of a barrel: rounds it
    m = Image.new('L', (w, 1))
    for x in range(w):
        t = abs(x / max(1, w - 1) - 0.42) / 0.58
        m.putpixel((x, 0), int(255 * min(1.0, max(0.0, (t - 0.45) / 0.55)) * edge))
    return m.resize((w, h))


def barrel(img, x0, y0, x1, y1, s):
    w, h = x1 - x0, y1 - y0
    shape = Image.new('L', (w, h), 0)
    ImageDraw.Draw(shape).rounded_rectangle((0, 0, w - 1, h - 1), int(26 * s), fill=255)
    body = vgrad(w, h, BODY_LIGHT, BODY, BODY_DARK).convert('RGBA')
    shade = Image.new('RGBA', (w, h), BODY_DARK + (255,))
    body = Image.composite(shade, body, hgrad_mask(w, h, 0.8))
    d = ImageDraw.Draw(body)
    # rubber grip bands
    for k in range(5):
        yy = int(h * (0.50 + k * 0.075))
        d.line((int(w * 0.08), yy, int(w * 0.92), yy), fill=(54, 51, 50, 255), width=max(1, int(2 * s)))
    # top light
    d.rounded_rectangle((int(w * 0.12), int(4 * s), int(w * 0.70), int(14 * s)), int(6 * s), fill=(150, 144, 138, 120))
    img.paste(body, (x0, y0), shape)


def draw():
    s = SS
    img = Image.new('RGBA', (W * s, H * s), (0, 0, 0, 0))
    d = ImageDraw.Draw(img)
    # eyepieces at the top
    for cx in (0.27, 0.73):
        x = int(W * s * cx)
        d.rounded_rectangle((x - 46 * s, 8 * s, x + 46 * s, 70 * s), 14 * s, fill=RIM)
        d.rounded_rectangle((x - 40 * s, 12 * s, x + 40 * s, 30 * s), 8 * s, fill=(70, 66, 64))
    # the barrels
    barrel(img, 12 * s, 44 * s, 168 * s, 334 * s, s)
    barrel(img, 200 * s, 44 * s, 356 * s, 334 * s, s)
    d = ImageDraw.Draw(img)
    # the bridge and focus wheel
    d.rounded_rectangle((150 * s, 92 * s, 218 * s, 150 * s), 10 * s, fill=(46, 44, 44))
    d.rounded_rectangle((162 * s, 98 * s, 206 * s, 144 * s), 8 * s, fill=(30, 29, 30))
    for k in range(7):
        y = (102 + k * 6) * s
        d.line((166 * s, y, 202 * s, y), fill=(62, 59, 58), width=2 * s)
    d.rounded_rectangle((152 * s, 236 * s, 216 * s, 268 * s), 10 * s, fill=(46, 44, 44))
    # objective rims at the base
    for x0 in (12, 200):
        d.rounded_rectangle((x0 * s, 312 * s, (x0 + 156) * s, 336 * s), 10 * s, fill=RIM)
        d.line(((x0 + 14) * s, 318 * s, (x0 + 142) * s, 318 * s), fill=(60, 57, 56), width=2 * s)
    img = img.resize((W, H), Image.LANCZOS)
    # a soft contact shadow like the other wheel pictures'
    return img


def main():
    # 3.0.1 ships 2.8.2's own binoculars.png again (the author, 2026-12-01: keep the original art), so this
    # redraw only runs when asked for, and only into VI_ART_OUT, never over the shipped pictures.
    if not os.environ.get('VI_ART_OUT'):
        raise SystemExit('retired: 3.0.1 ships the 2.8.2 picture. Set VI_ART_OUT to draw this version elsewhere.')
    os.makedirs(OUT, exist_ok=True)
    draw().save(os.path.join(OUT, 'binoculars.png'))
    print('written to', OUT)


if __name__ == '__main__':
    main()
