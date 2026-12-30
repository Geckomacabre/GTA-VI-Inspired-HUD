"""GTA VI's progress note ("Focus +1%", bottom right), redrawn: our own drawing, no game files.

Measured on the author's Recording 9 (rec3 frame f_052, 0:52), at 1080p: a dark translucent box 390 x 88 with 12 px
corners, 48 px from the right and 28 px from the bottom; in it, 10 px in, a ring gauge 69 px across with a 5 px band
in the stat's colour round a darker disc, the stat's icon in the middle, and the name over "+n%" from 90 px in.
White masks, tinted at run time by ViExtras' ProgressNotes. Pictures at 2x.

  prog_box    390 x 88   the box (rounded rectangle)
  prog_disc    72 x 72   the gauge's disc (69 px)
  prog_ring    72 x 72   the gauge's track, a 5 px band on the disc's edge
  prog_seg     72 x 72   3 deg of that band from 12 o'clock, clockwise (the fill is laid from these)

    python tools/render/progress_art.py   -> scripts/ViExtras/Art (or VI_ART_OUT) and manifest_progress.txt
"""
import os
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.environ.get('VI_ART_OUT') or os.path.join(ROOT, 'scripts', 'ViExtras', 'Art')
K = 2          # px per 1080p px
SS = 4         # supersampling

BOX_W, BOX_H, BOX_R = 390, 88, 12
GAUGE, GAUGE_D, BAND = 72, 69.0, 5.0


def mask_to_rgba(m, size):
    m = m.resize(size, Image.LANCZOS)
    out = Image.new('RGBA', size, (255, 255, 255, 0))
    out.putalpha(m)
    return out


def box():
    w, h = BOX_W * K * SS, BOX_H * K * SS
    m = Image.new('L', (w, h), 0)
    ImageDraw.Draw(m).rounded_rectangle((0, 0, w - 1, h - 1), BOX_R * K * SS, fill=255)
    return mask_to_rgba(m, (BOX_W * K, BOX_H * K))


def disc():
    n = GAUGE * K * SS
    m = Image.new('L', (n, n), 0)
    r = GAUGE_D / 2 * K * SS
    c = n / 2
    ImageDraw.Draw(m).ellipse((c - r, c - r, c + r, c + r), fill=255)
    return mask_to_rgba(m, (GAUGE * K, GAUGE * K))


def arc(a0, a1):
    n = GAUGE * K * SS
    m = Image.new('L', (n, n), 0)
    r = GAUGE_D / 2 * K * SS
    c = n / 2
    # PIL's angles start at 3 o'clock; ours at 12 o'clock
    ImageDraw.Draw(m).arc((c - r, c - r, c + r, c + r), a0 - 90, a1 - 90, fill=255, width=round(BAND * K * SS))
    return mask_to_rgba(m, (GAUGE * K, GAUGE * K))


def main():
    os.makedirs(OUT, exist_ok=True)
    pics = [('prog_box', box(), BOX_W, BOX_H), ('prog_disc', disc(), GAUGE, GAUGE),
            ('prog_ring', arc(0, 360), GAUGE, GAUGE), ('prog_seg', arc(0, 3.4), GAUGE, GAUGE)]
    for name, im, w, h in pics:
        im.save(os.path.join(OUT, name + '.png'))
    with open(os.path.join(OUT, 'manifest_progress.txt'), 'w', newline='\n') as f:
        f.write('# name  width height  boxX boxY  boxWidth boxHeight   (CSS px at 1080p)\n')
        f.write("# GTA VI's progress note (ViExtras ProgressNotes): white masks. Our own drawings: tools/render/progress_art.py\n")
        for name, im, w, h in pics:
            f.write('%s %.2f %.2f 0.00 0.00 %.2f %.2f\n' % (name, w, h, w, h))
    print('written to', OUT)


if __name__ == '__main__':
    main()
