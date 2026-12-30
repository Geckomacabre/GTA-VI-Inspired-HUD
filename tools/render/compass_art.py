"""The compass strip's dark marker (ViExtras Hud/CompassStrip.cs): compass_nav_dark.

It is the HUD's own minimap marker, scripts/Hud/Minimap/navigation_dark.png (256 px), cut down to 48 px: the strip
draws it 24 px across at 1080p, so the picture is 2x. Nothing from GTA VI goes in; its compass disc was only measured.
Resized with premultiplied alpha, so the see-through edge keeps the marker's own colour instead of going dark.

    python tools/render/compass_art.py   -> scripts/ViExtras/Art/compass_nav_dark.png (or VI_ART_OUT) and its manifest
"""
import os
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
SRC = os.path.join(ROOT, 'scripts', 'Hud', 'Minimap', 'navigation_dark.png')
OUT = os.environ.get('VI_ART_OUT') or os.path.join(ROOT, 'scripts', 'ViExtras', 'Art')
SIZE = 48          # px; 24 CSS px at 1080p
CSS = 24


def make():
    im = Image.open(SRC).convert('RGBA')
    pm = im.convert('RGBa').resize((SIZE, SIZE), Image.LANCZOS)
    out = pm.convert('RGBA')
    px = out.load()
    for y in range(SIZE):          # fully clear pixels: keep the marker's colour under them, not black
        for x in range(SIZE):
            r, g, b, a = px[x, y]
            if a == 0:
                px[x, y] = (40, 40, 44, 0)
    return out


def main():
    os.makedirs(OUT, exist_ok=True)
    make().save(os.path.join(OUT, 'compass_nav_dark.png'))
    with open(os.path.join(OUT, 'manifest_compass.txt'), 'w', newline='\n') as f:
        f.write('# name  width height  boxX boxY  boxWidth boxHeight   (CSS px at 1080p)\n')
        f.write('# the compass strip\'s dark marker: Hud/Minimap/navigation_dark.png at 2x (CompassStrip); tools/render/compass_art.py\n')
        f.write('compass_nav_dark %.2f %.2f 0.00 0.00 %.2f %.2f\n' % (CSS, CSS, CSS, CSS))
    print('written to', OUT)


if __name__ == '__main__':
    main()
