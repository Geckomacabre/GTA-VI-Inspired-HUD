"""Map icons for the places file (scripts/Hud/World/places.txt), in the minimap's blip style (white shapes with a dark
outline, drawn at 8x and scaled down, the same finish as minimap_icons.py). The blips use GTA's online-only roulette
numbers, which nothing in story mode shows, so these pictures are only ever ours:

  Blips/686.png   the car fence (a scrap or auto yard): a tow hook, with a dollar badge
  Blips/687.png   the goods fence: a loot bag, with a dollar badge
  Blips/688.png   a gym: a dumbbell

The fence blips are green on the map (the blip's colour tints the picture), as GTA VI marks its buyers.

    python tools/render/place_icons.py          -> scripts/Hud/Minimap/Blips/686.png, 687.png, 688.png
    VI_ART_OUT=<folder> python tools/render/place_icons.py   -> there instead
"""
import os
from PIL import Image, ImageDraw, ImageFilter

from minimap_icons import S, K, WHITE, INK, OUTLINE, P, finish

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.environ.get('VI_ART_OUT') or os.path.join(ROOT, 'scripts', 'Hud', 'Minimap', 'Blips')


def canvas():
    n = S * K
    w = Image.new('L', (n, n), 0)
    ink = Image.new('L', (n, n), 0)
    return w, ink, ImageDraw.Draw(w), ImageDraw.Draw(ink)


def badge(dw, di):
    """A white disc top right with a dark dollar sign in it."""
    cx, cy, r = 50, 14, 11
    dw.ellipse(P((cx - r, cy - r), (cx + r, cy + r)), fill=255)
    lw = int(2.2 * K)
    di.arc(P((cx - 5, cy - 7), (cx + 5, cy + 1)), 90, 360, fill=255, width=lw)     # the S's top bowl
    di.arc(P((cx - 5, cy - 1), (cx + 5, cy + 7)), 270, 180, fill=255, width=lw)    # its bottom bowl
    di.line(P((cx, cy - 10), (cx, cy + 10)), fill=255, width=int(1.8 * K))         # the stroke through it


def hook():
    w, ink, dw, di = canvas()
    dw.rounded_rectangle(P((22, 6), (38, 14)), 2 * K, fill=255)   # the block the hook hangs from
    dw.rectangle(P((27.5, 14), (32.5, 40)), fill=255)             # the shank
    dw.arc(P((9, 27), (35, 53)), 0, 180, fill=255, width=int(5.5 * K))   # the bend of the J
    dw.polygon(P((6.5, 41), (15.5, 41), (11, 31)), fill=255)      # its barbed point
    badge(dw, di)
    return finish(w, ink)


def bag():
    w, ink, dw, di = canvas()
    dw.ellipse(P((8, 22), (44, 58)), fill=255)                    # the sack
    dw.polygon(P((19, 24), (33, 24), (36, 14), (16, 14)), fill=255)   # its neck
    dw.rectangle(P((14, 12), (38, 16)), fill=255)                 # the tie
    di.rectangle(P((17, 18.5), (35, 21)), fill=255)               # the cord's shadow
    badge(dw, di)
    return finish(w, ink)


def dumbbell():
    w, ink, dw, di = canvas()
    dw.rectangle(P((16, 29), (48, 35)), fill=255)                 # the bar
    for x0 in (6, 46):
        dw.rounded_rectangle(P((x0, 16), (x0 + 6, 48)), 2 * K, fill=255)       # outer plates
    for x0 in (12, 40):
        dw.rounded_rectangle(P((x0, 20), (x0 + 6, 44)), 2 * K, fill=255)       # inner plates
    di.line(P((12.6, 22), (12.6, 42)), fill=255, width=int(1.2 * K))
    di.line(P((45.4, 22), (45.4, 42)), fill=255, width=int(1.2 * K))
    return finish(w, ink)


def main():
    os.makedirs(OUT, exist_ok=True)
    hook().save(os.path.join(OUT, '686.png'))
    bag().save(os.path.join(OUT, '687.png'))
    dumbbell().save(os.path.join(OUT, '688.png'))
    print('written to', OUT)


if __name__ == '__main__':
    main()
