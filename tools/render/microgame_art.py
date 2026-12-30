"""The meter microgame's pictures (GTA VI's general.hud.MeterMicrogame, redrawn: our own drawing, no game files).

White masks, tinted at run time, drawn rotated with DRAW_SPRITE (rotation clockwise). Base orientation: an arc from
0 deg (three o'clock) clockwise, so the half ring covers the bottom half. Sizes at 1080p (GTA VI's 4K halved):
ring outer radius 45, thickness 13 (inner 32); the dark edge 1.5 px either side; the target zone 4 px thick on the
ring's outer edge (radius 45..49). Pictures at 2x.

  mg_half       128 px box   the half ring, 0..180 deg
  mg_edge       128          the same half, 1.5 px wider each side (the dark stroke, drawn under)
  mg_seg        128          4 deg of the ring, 0..4 deg (the fill is laid from these, 3 deg apart)
  mg_zone       128          the target zone arc, 0..34 deg, radius 45..49
  mg_glow       176          a soft glow along the half, 0..180 deg
  mg_ring       128          the full ring (the safe dial), and mg_ring_edge its dark edge

    python tools/render/microgame_art.py   -> scripts/ViExtras/Art (or VI_ART_OUT)
"""
import os
from PIL import Image, ImageDraw, ImageFilter

HERE = os.environ.get('VI_ART_OUT') or os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), 'scripts', 'ViExtras', 'Art')
K = 2          # px per 1080p px
SS = 4         # supersampling


def arc(box_css, r_out, thick, a0, a1, blur=0.0):
    n = box_css * K * SS
    im = Image.new('L', (n, n), 0)
    d = ImageDraw.Draw(im)
    c = n / 2
    R = r_out * K * SS
    d.arc((c - R, c - R, c + R, c + R), a0, a1, fill=255, width=round(thick * K * SS))
    im = im.resize((box_css * K, box_css * K), Image.LANCZOS)
    if blur:
        im = im.filter(ImageFilter.GaussianBlur(blur * K))
        # lift it: the blur spreads the alpha thin
        im = im.point(lambda v: min(255, int(v * 1.6)))
    out = Image.new('RGBA', im.size, (255, 255, 255, 0))
    out.putalpha(im)
    return out


def main():
    arc(128, 45.0, 13.0, 0, 180).save(os.path.join(HERE, 'mg_half.png'))
    arc(128, 46.5, 16.0, -0.8, 180.8).save(os.path.join(HERE, 'mg_edge.png'))
    arc(128, 45.0, 13.0, 0, 4).save(os.path.join(HERE, 'mg_seg.png'))
    arc(128, 49.0, 4.0, 0, 34).save(os.path.join(HERE, 'mg_zone.png'))
    arc(176, 52.0, 22.0, 0, 180, blur=9.0).save(os.path.join(HERE, 'mg_glow.png'))
    # the full ring (GTA VI's fullCircle: the safe dial)
    arc(128, 45.0, 13.0, 0, 360).save(os.path.join(HERE, 'mg_ring.png'))
    arc(128, 46.5, 16.0, 0, 360).save(os.path.join(HERE, 'mg_ring_edge.png'))
    print('written to', HERE)


if __name__ == '__main__':
    main()
