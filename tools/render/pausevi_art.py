"""New pause-menu art for the GTA VI layout, drawn here from measurements (our own vector drawing, no game files).

White masks (tinted at run time), like every other icon in vipause:
  pm_vi_mark      256 x 256  the outlined VI mark for the System menu header (128 x 128 box at 1080p)
  pm_ico_<name>   64 x 64    the row icons, line style; pm_ico_<name>_f the filled twin for the selected row
                             (GTA VI swaps in a filled icon on the focused row: Map in the author's screenshot)
Drawn at 8x and scaled down.

    python tools/render/pausevi_art.py     -> scripts/ViExtras/Art (or VI_ART_OUT)
"""
import math, os
from PIL import Image, ImageDraw

HERE = os.environ.get('VI_ART_OUT') or os.path.join(os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__)))), 'scripts', 'ViExtras', 'Art')
K = 8                                   # supersampling


def canvas(size):
    return Image.new('L', (size * K, size * K), 0)


def done(im, size, name):
    m = im.resize((size, size), Image.LANCZOS)
    out = Image.new('RGBA', (size, size), (255, 255, 255, 0))
    out.putalpha(m)
    out.save(os.path.join(HERE, name + '.png'))
    return out


def P(pts):
    return [(x * K, y * K) for x, y in pts]


def line(d, pts, w, close=False):
    pts = P(pts)
    if close:
        pts = pts + [pts[0], pts[1]]
    d.line(pts, fill=255, width=round(w * K), joint='curve')
    r = w * K / 2
    for x, y in (pts[0], pts[-1]) if not close else ():
        d.ellipse((x - r, y - r, x + r, y + r), fill=255)


def ring(d, cx, cy, r, w, fill=False):
    R = r * K
    if fill:
        d.ellipse((cx * K - R - w * K / 2, cy * K - R - w * K / 2, cx * K + R + w * K / 2, cy * K + R + w * K / 2), fill=255)
    else:
        d.ellipse((cx * K - R - w * K / 2, cy * K - R - w * K / 2, cx * K + R + w * K / 2, cy * K + R + w * K / 2), outline=255, width=round(w * K))


def rrect(d, x0, y0, x1, y1, r, w=None, fill=False):
    box = (x0 * K, y0 * K, x1 * K, y1 * K)
    if fill:
        d.rounded_rectangle(box, r * K, fill=255)
    else:
        d.rounded_rectangle(box, r * K, outline=255, width=round(w * K))


def cut(im, draw_fn):
    """Clear what draw_fn paints (for the filled twins' cut-outs)."""
    m = Image.new('L', im.size, 0)
    draw_fn(ImageDraw.Draw(m))
    im.paste(0, mask=m)


# ---------------------------------------------------------------- the VI mark
# Measured on the author's screenshot (2000 x 1123, scaled to 1080p): the V's outline runs (32.7, 46.2) (62.5, 46.2)
# (75.5, 75.0) (88.5, 46.2) (118.8, 46.2) (75.5, 134.6); the I is the box 123.1..153.9 x 46.2..134.6; stroke 2.6 px.
# Header box: 128 x 128 at (32, 28). Texture = 2 px per 1080p px.
def v_mark():
    """Just the V, same outline and size as GTA VI's mark's V (the author: "instead of the VI we do just V in the same
    style since this is GTA V and not VI")."""
    S = 256
    im2 = canvas(S)
    d2 = ImageDraw.Draw(im2)
    t = lambda x, y: ((x - 32) * 2, (y - 28) * 2)
    w = 2.6 * 2
    v = [t(32.7, 46.2), t(62.5, 46.2), t(75.5, 75.0), t(88.5, 46.2), t(118.8, 46.2), t(75.5, 134.6)]
    d2.polygon(P(v), fill=255)
    d2.polygon(P(shrink(v, w)), fill=0)
    return done(im2, S, 'pm_v_mark')


def vi_mark():
    S = 256
    im = canvas(S)
    d = ImageDraw.Draw(im)
    t = lambda x, y: ((x - 32) * 2, (y - 28) * 2)
    w = 2.6 * 2
    v = [t(32.7, 46.2), t(62.5, 46.2), t(75.5, 75.0), t(88.5, 46.2), t(118.8, 46.2), t(75.5, 134.6)]
    pts = P(v)
    d.line(pts + [pts[0], pts[1]], fill=255, width=round(w * K), joint=None)
    # mitre the joints: draw the polygon outline as a thick stroke by insetting (keeps the sharp V tips like the art)
    im2 = canvas(S)
    d2 = ImageDraw.Draw(im2)
    d2.polygon(pts, fill=255)
    inner = shrink(v, w)
    d2.polygon(P(inner), fill=0)
    x0, y0 = t(123.1, 46.2)
    x1, y1 = t(153.9, 134.6)
    d2.rectangle((x0 * K, y0 * K, x1 * K, y1 * K), fill=255)
    d2.rectangle(((x0 + w) * K, (y0 + w) * K, (x1 - w) * K, (y1 - w) * K), fill=0)
    return done(im2, S, 'pm_vi_mark')


def shrink(poly, w):
    """Offset a simple polygon inwards by w (mitred), for an outline of even width with sharp corners."""
    n = len(poly)
    # signed area -> orientation
    a = sum(poly[i][0] * poly[(i + 1) % n][1] - poly[(i + 1) % n][0] * poly[i][1] for i in range(n))
    s = 1 if a > 0 else -1
    lines = []
    for i in range(n):
        (x0, y0), (x1, y1) = poly[i], poly[(i + 1) % n]
        dx, dy = x1 - x0, y1 - y0
        L = math.hypot(dx, dy)
        nx, ny = -dy / L * s, dx / L * s          # inward normal
        lines.append(((x0 + nx * w, y0 + ny * w), (dx, dy)))
    out = []
    for i in range(n):
        (p, r), (q, t) = lines[i - 1], lines[i]
        cross = r[0] * t[1] - r[1] * t[0]
        u = ((q[0] - p[0]) * t[1] - (q[1] - p[1]) * t[0]) / cross
        out.append((p[0] + r[0] * u, p[1] + r[1] * u))
    return out


# ---------------------------------------------------------------- row icons (64 px box; glyph ~50 px, stroke 4)
W = 4.0


def ico_map(filled):
    im = canvas(64)
    d = ImageDraw.Draw(im)
    # three panels, zig-zag fold: top edge 10/14/10/14, bottom 52/56/52/56 (folded map)
    xs = [9, 23, 41, 55]
    top = [12, 8, 12, 8]
    bot = [52, 56, 52, 56]
    if filled:
        for i in range(3):
            g = 2.2 if i else 0
            g2 = 2.2 if i < 2 else 0
            d.polygon(P([(xs[i] + g, top[i] + 0.6), (xs[i + 1] - g2, top[i + 1] + 0.6), (xs[i + 1] - g2, bot[i + 1] - 0.6), (xs[i] + g, bot[i] - 0.6)]), fill=255)
    else:
        outline = [(xs[0], top[0]), (xs[1], top[1]), (xs[2], top[2]), (xs[3], top[3]), (xs[3], bot[3]), (xs[2], bot[2]), (xs[1], bot[1]), (xs[0], bot[0])]
        line(d, outline, W, close=True)
        line(d, [(xs[1], top[1]), (xs[1], bot[1])], W)
        line(d, [(xs[2], top[2]), (xs[2], bot[2])], W)
    return im


def ico_game(filled):
    # a save card: rounded box with the top-right corner cut, three short bars at the bottom
    im = canvas(64)
    d = ImageDraw.Draw(im)
    body = [(12, 10), (42, 10), (52, 20), (52, 54), (12, 54)]
    if filled:
        d.polygon(P(body), fill=255)
        cut(im, lambda c: [c.rectangle(((x - 1.6) * K, 38 * K, (x + 1.6) * K, 49 * K), fill=255) for x in (24, 32, 40)])
    else:
        line(d, body, W, close=True)
        for x in (24, 32, 40):
            line(d, [(x, 40), (x, 49)], 3.2)
        line(d, [(18, 37), (46, 37)], 3.2)
    return im


def ico_online(filled):
    # globe: circle, equator, two latitudes, one meridian ellipse
    im = canvas(64)
    d = ImageDraw.Draw(im)
    if filled:
        ring(d, 32, 32, 22, W, fill=True)
        def c(x):
            x.ellipse((22 * K, 10 * K, 42 * K, 54 * K), outline=255, width=round(3.2 * K))
            x.line(P([(9, 32), (55, 32)]), fill=255, width=round(3.2 * K))
            x.line(P([(32, 9), (32, 55)]), fill=255, width=round(3.2 * K))
        cut(im, c)
    else:
        ring(d, 32, 32, 22, W)
        d.ellipse((22 * K, 10 * K, 42 * K, 54 * K), outline=255, width=round(3.4 * K))
        line(d, [(10, 32), (54, 32)], 3.4)
        line(d, [(14, 21), (50, 21)], 3.0)
        line(d, [(14, 43), (50, 43)], 3.0)
    return im


def question(dr, w):
    # the "?" : an arc and a stem, then the dot
    r = 8.5
    cx, cy = 32, 25
    dr.arc(((cx - r) * K, (cy - r) * K, (cx + r) * K, (cy + r) * K), 190, 380, fill=255, width=round(w * K))
    # stem from the arc's end (at ~20 deg below horizontal right) down to the centre
    ex, ey = cx + r * math.cos(math.radians(20)), cy + r * math.sin(math.radians(20))
    dr.line(P([(ex, ey), (32, 34), (32, 38)]), fill=255, width=round(w * K), joint='curve')
    dr.ellipse(((32 - 3) * K, (44.5 - 3) * K, (32 + 3) * K, (44.5 + 3) * K), fill=255)


def ico_help(filled):
    im = canvas(64)
    d = ImageDraw.Draw(im)
    if filled:
        ring(d, 32, 32, 22, W, fill=True)
        cut(im, lambda c: question(c, 4.4))
    else:
        ring(d, 32, 32, 22, W)
        question(d, 4.4)
    return im


def ico_camera(filled):
    im = canvas(64)
    d = ImageDraw.Draw(im)
    if filled:
        rrect(d, 8, 18, 56, 52, 5, fill=True)
        d.polygon(P([(22, 19), (26, 11), (38, 11), (42, 19)]), fill=255)
        cut(im, lambda c: c.ellipse((23 * K, 26 * K, 41 * K, 44 * K), fill=255))
        d.ellipse((27 * K, 30 * K, 37 * K, 40 * K), fill=255)
    else:
        rrect(d, 8, 18, 56, 52, 5, W)
        line(d, [(22, 18), (26, 11), (38, 11), (42, 18)], W)
        ring(d, 32, 35, 8, W)
    return im


def ico_settings(filled):
    im = canvas(64)
    d = ImageDraw.Draw(im)
    for x, k in ((16, 22), (32, 40), (48, 26)):          # three sliders, knob heights like the art
        line(d, [(x, 9), (x, k - 6)], W)
        line(d, [(x, k + 6), (x, 55)], W)
        ring(d, x, k, 5.2, W, fill=filled)
    return im


ICONS = {'map': ico_map, 'game': ico_game, 'online': ico_online, 'help': ico_help, 'camera': ico_camera, 'settings': ico_settings}


if __name__ == '__main__':
    # vi_mark() draws the VI mark; the mod ships the V (pm_v_mark), so it is not written by default
    v_mark()
    for name, fn in ICONS.items():
        done(fn(False), 64, 'pm_ico_' + name)
        done(fn(True), 64, 'pm_ico_' + name + '_f')
    print('written to', HERE)
