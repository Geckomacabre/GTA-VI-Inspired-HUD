"""Two minimap icons redrawn at 64 px, sharp: the garage and the dollar bill (3.0 alpha 1.1 test list, section 7:
"some of the icon pictures are small to begin with (the garage and the dollar bill), so they need redrawing").

  Blips/50.png    the garage (GTA's blip 50): a roller door, its slats, in a frame. The old one was a 64 px picture
                  with soft, uneven slats.
  Blips/500.png   the dollar bill (GTA's blip 500, the robbery sites' DollarBill): a hand holding a bill. The old one
                  was an upscaled 128 px picture, blurred at every edge (the 2.8.2 screenshots: "10 Minimap and
                  route", "08 Dive shop").

Our own drawing, in the minimap's blip style (white shapes with a dark outline, the way its other blips are), drawn at
8x and scaled down. ViMinimap crops an icon to what's drawn and scales it to its blip size (Renderer.PrepareIcon), so
the picture's size only sets how sharp it is. GTA VI's blip masks (white shapes the game tints) were looked at for the
shapes' weight only; nothing of theirs is in here.

    python tools/render/minimap_icons.py          -> scripts/Hud/Minimap/Blips/50.png and 500.png
    VI_ART_OUT=<folder> python tools/render/minimap_icons.py   -> there instead
"""
import os
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.environ.get('VI_ART_OUT') or os.path.join(ROOT, 'scripts', 'Hud', 'Minimap', 'Blips')
S = 64          # px
K = 8           # supersampling
WHITE = (255, 255, 255, 255)
INK = (16, 16, 18, 255)
OUTLINE = 3.2   # px of dark round the white, at 64 px


def finish(white_mask, ink_mask=None):
    """White shapes over a dark outline grown from them; ink_mask is dark detail drawn on the white."""
    n = S * K
    grow = int(round(OUTLINE * K))
    outline = white_mask.filter(ImageFilter.MaxFilter(grow * 2 + 1)) if grow < 30 else white_mask
    im = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    im.paste(INK, (0, 0), outline)
    im.paste(WHITE, (0, 0), white_mask)
    if ink_mask is not None:
        im.paste(INK, (0, 0), ink_mask)
    return im.resize((S, S), Image.LANCZOS)


def P(*pts):
    return [(x * K, y * K) for x, y in pts]


def garage():
    n = S * K
    w = Image.new('L', (n, n), 0)
    ink = Image.new('L', (n, n), 0)
    dw, di = ImageDraw.Draw(w), ImageDraw.Draw(ink)
    # the frame and door: a block 46 x 44, centred
    x0, y0, x1, y1 = 9, 10, 55, 54
    dw.rectangle(P((x0, y0), (x1, y1)), fill=255)
    # the opening's dark top band and four slats, with white between
    di.rectangle(P((x0 + 6, y0 + 7), (x1 - 6, y0 + 12)), fill=255)
    for k in range(4):
        yy = y0 + 17 + k * 8
        di.rectangle(P((x0 + 6, yy), (x1 - 6, yy + 4)), fill=255)
    return finish(w, ink)


def bill():
    """The bill (a dark card, a white band down its left and a white seal) with a pointing hand over its corner."""
    n = S * K
    card = Image.new('L', (n, n), 0)
    band = Image.new('L', (n, n), 0)
    hand = Image.new('L', (n, n), 0)
    dc, db, dh = ImageDraw.Draw(card), ImageDraw.Draw(band), ImageDraw.Draw(hand)
    bx0, by0, bx1, by1 = 5, 4, 38, 50
    dc.rounded_rectangle(P((bx0, by0), (bx1, by1)), 4 * K, fill=255)
    db.rectangle(P((bx0 + 7, by0 + 5), (bx0 + 11, by1 - 5)), fill=255)            # the band
    db.ellipse(P((bx0 + 19, by0 + 9), (bx0 + 27, by0 + 17)), fill=255)            # the seal
    # the hand: an index finger up, the fist under it, the thumb out to the left
    dh.rounded_rectangle(P((31, 20), (39, 44)), 4 * K, fill=255)                  # index finger
    dh.rounded_rectangle(P((29, 36), (59, 60)), 8 * K, fill=255)                  # fist
    dh.rounded_rectangle(P((21, 38), (34, 47)), 4.5 * K, fill=255)                # thumb
    # everything gets the dark outline; the card is dark itself, so only its band, seal and the hand are white
    shapes = Image.new('L', (n, n), 0)
    shapes.paste(255, (0, 0), card)
    shapes.paste(255, (0, 0), hand)
    grow = int(round(OUTLINE * K))
    outline = shapes.filter(ImageFilter.MaxFilter(grow * 2 + 1))
    im = Image.new('RGBA', (n, n), (0, 0, 0, 0))
    im.paste(WHITE, (0, 0), outline)                                              # a light rim, as the old one had
    inner = shapes.filter(ImageFilter.MaxFilter(int(round(1.6 * K)) * 2 + 1))
    im.paste(INK, (0, 0), inner)
    im.paste(INK, (0, 0), card)
    im.paste(WHITE, (0, 0), band)
    # the hand: white, with its own dark edge so it stands off the card
    edge = hand.filter(ImageFilter.MaxFilter(int(round(1.8 * K)) * 2 + 1))
    im.paste(INK, (0, 0), edge)
    im.paste(WHITE, (0, 0), hand)
    crease = Image.new('L', (n, n), 0)
    ImageDraw.Draw(crease).line(P((39, 44), (54, 44)), fill=255, width=int(1.6 * K))
    im.paste(INK, (0, 0), crease)
    return im.resize((S, S), Image.LANCZOS)


def main():
    # 3.0.1 ships 2.8.2's own Blips/50.png and 500.png again (the author, 2026-12-01: keep the original art), so this
    # redraw only runs when asked for, and only into VI_ART_OUT, never over the shipped pictures.
    if not os.environ.get('VI_ART_OUT'):
        raise SystemExit('retired: 3.0.1 ships the 2.8.2 picture. Set VI_ART_OUT to draw this version elsewhere.')
    os.makedirs(OUT, exist_ok=True)
    garage().save(os.path.join(OUT, '50.png'))
    bill().save(os.path.join(OUT, '500.png'))
    print('written to', OUT)


if __name__ == '__main__':
    main()
