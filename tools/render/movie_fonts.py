"""Add Latin Extended-A, Romanian and Cyrillic letters to the fonts embedded in the HUD's movies.

    python tools/render/movie_fonts.py --gfx <GTA VI gfxfontlib_efigs .gfx> --out <folder> <movie.gfx> ...

The VI-look copies of GTA's movies (vihudskin_pause, vihudskin_hud, the feed movie) carry their own fonts with 201
Latin-1 letters, under GTA's font names, so GTA's text in Russian, Ukrainian, Polish, Turkish, Czech ... drew boxes.
Each font gets the letters from the face it was made from:
  $Font2, $Font5                 GTAArtDecoMedium.ttf      (scripts/ViExtras/Fonts)
  VI Art Deco                    GTAArtDecoRegular.ttf
  VI Art Deco Condensed          gta_art_deco_condensed_bold, from the --gfx library
  $Font2_cond, _NOT_GAMERNAME,   Staatliches, capitals only, no file of it: that condensed bold's capitals (the same
  _MPTimer                       cap height within 1 %), lower case drawn as capitals as this face does
Nothing else in a movie changes: the old glyphs' bytes, widths and bounds, the ids, every other tag (checked here).
Needs fontTools and skia-pathops (overlapping contours would draw holes).
"""
import argparse
import hashlib
import os
import struct
import sys

import pathops
from fontTools.pens.basePen import BasePen
from fontTools.ttLib import TTFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
import gfxfont  # noqa: E402

FONTS = os.path.join(ROOT, "scripts", "ViExtras", "Fonts")
EM = 20480
ADD = list(range(0x100, 0x180)) + list(range(0x218, 0x21C)) + list(range(0x400, 0x460)) + [0x490, 0x491, 0x1E9E,
       0x2116, 0x201A, 0x201E, 0x2039, 0x203A, 0x20AC]
COND = "gta_art_deco_condensed_bold"
SOURCE = {"$Font2": "GTAArtDecoMedium.ttf", "$Font5": "GTAArtDecoMedium.ttf", "VI Art Deco": "GTAArtDecoRegular.ttf",
          "VI Art Deco Condensed": COND, "$Font2_cond": COND + ":caps", "$Font2_cond_NOT_GAMERNAME": COND + ":caps",
          "$Font2_cond_MPTimer": COND + ":caps"}


class Pen(BasePen):
    """A glyph as a pathops path, y down, at EM 20480."""

    def __init__(self, gs, k, path):
        super().__init__(gs)
        self.k, self.pen = k, path.getPen()

    def pt(self, p):
        return p[0] * self.k, -p[1] * self.k

    def _moveTo(self, p):
        self.pen.moveTo(self.pt(p))

    def _lineTo(self, p):
        self.pen.lineTo(self.pt(p))

    def _qCurveToOne(self, c, p):
        self.pen.qCurveTo(self.pt(c), self.pt(p))

    def _closePath(self):
        self.pen.closePath()


class Ttf:
    def __init__(self, name):
        f = TTFont(os.path.join(FONTS, name))
        self.cmap, self.gs, self.k = f.getBestCmap(), f.getGlyphSet(), EM / f["head"].unitsPerEm

    def glyph(self, c):
        g = self.cmap.get(c)
        if g is None:
            return None
        path = pathops.Path()
        self.gs[g].draw(Pen(self.gs, self.k, path))
        return path, round(self.gs[g].width * self.k)


def swf_path(raw):
    """A DefineFont3 glyph shape (fills only) as a pathops path."""
    b = gfxfont.Bits(raw, 0)
    nf, nl = b.u(4), b.u(4)
    path = pathops.Path()
    pen = path.getPen()
    x = y = 0
    up = True
    while True:
        if b.u(1) == 0:
            fl = b.u(5)
            if fl == 0:
                break
            if fl & 1:
                n = b.u(5)
                x, y = b.s(n), b.s(n)
                if not up:
                    pen.closePath()
                pen.moveTo((x, y))
                up = False
            for bit in (2, 4):
                if fl & bit:
                    b.u(nf)
            if fl & 8:
                b.u(nl)
            if fl & 16:
                raise ValueError("new styles in a glyph")
        elif b.u(1):
            n = b.u(4) + 2
            if b.u(1):
                x, y = x + b.s(n), y + b.s(n)
            elif b.u(1):
                y += b.s(n)
            else:
                x += b.s(n)
            pen.lineTo((x, y))
        else:
            n = b.u(4) + 2
            cx, cy = x + b.s(n), y + b.s(n)
            x, y = cx + b.s(n), cy + b.s(n)
            pen.qCurveTo((cx, cy), (x, y))
    if not up:
        pen.closePath()
    return path


class Lib:
    def __init__(self, gfx, name, caps):
        self.caps = caps
        for t in (t for c, _, t in tags(open(gfx, "rb").read())[1] if c == 75):
            f = Font(t)
            if f.name.rstrip("\0") == name:
                self.f = f
                return
        sys.exit(f"{name} isn't in {gfx}")

    def glyph(self, c):
        if self.caps and len(chr(c).upper()) == 1:
            c = ord(chr(c).upper())
        if c not in self.f.codes:
            return None
        i = self.f.codes.index(c)
        return swf_path(self.f.shapes[i]), self.f.adv[i]


class W:
    def __init__(self):
        self.s = []

    def u(self, v, n):
        assert 0 <= v < (1 << n) or n == 0 and v == 0, (v, n)
        if n:
            self.s.append(format(v, "0%db" % n))

    def i(self, v, n):
        assert -(1 << (n - 1)) <= v < (1 << (n - 1)), (v, n)
        self.u(v & ((1 << n) - 1), n)

    def out(self):
        s = "".join(self.s)
        s += "0" * (-len(s) % 8)
        return bytes(int(s[k:k + 8], 2) for k in range(0, len(s), 8))


def bits(*vs):
    return max((v if v >= 0 else ~v).bit_length() + 1 for v in vs)


def shape(path):
    """(glyph shape bytes, bounds) with the records the movies' own glyphs use: one fill bit, FillStyle0, outer contours
    clockwise on screen (as in the old fonts)."""
    path = pathops.Path(path)
    path.simplify(fix_winding=True, keep_starting_points=False, clockwise=False)
    contours = []
    V = pathops.PathVerb
    for verb, pts in path:
        p = [(round(a), round(b)) for a, b in pts]
        if verb == V.MOVE:
            contours.append((p[0], []))
        elif verb == V.LINE:
            contours[-1][1].append((None, p[0]))
        elif verb == V.QUAD:
            contours[-1][1].append((p[0], p[1]))
        elif verb != V.CLOSE:
            sys.exit(f"verb {verb}")
    w = W()
    w.u(1, 4)
    w.u(0, 4)
    first, xs, ys = True, [], []
    for start, segs in contours:
        x, y = start
        if segs and segs[-1][1] != start:
            segs.append((None, start))
        if not segs:
            continue
        w.u(0, 1)
        w.u(3 if first else 1, 5)
        n = bits(x, y)
        w.u(n, 5)
        w.i(x, n)
        w.i(y, n)
        if first:
            w.u(1, 1)
        first = False
        xs.append(x)
        ys.append(y)
        for c, e in segs:
            if c is None:
                dx, dy = e[0] - x, e[1] - y
                if dx == 0 and dy == 0:
                    continue
                n = max(2, bits(dx, dy))
                w.u(3, 2)
                w.u(n - 2, 4)
                if dx and dy:
                    w.u(1, 1)
                    w.i(dx, n)
                    w.i(dy, n)
                else:
                    w.u(0, 1)
                    w.u(0 if dx else 1, 1)
                    w.i(dx or dy, n)
            else:
                d = (c[0] - x, c[1] - y, e[0] - c[0], e[1] - c[1])
                n = max(2, bits(*d))
                w.u(1, 1)
                w.u(0, 1)
                w.u(n - 2, 4)
                for v in d:
                    w.i(v, n)
                xs.append(c[0])
                ys.append(c[1])
            x, y = e
            xs.append(x)
            ys.append(y)
    if first:
        return bytes.fromhex("100a00"), (0, 0, 0, 0)
    w.u(0, 6)
    return w.out(), (min(xs), max(xs), min(ys), max(ys))


class Font:
    """A DefineFont3 tag's parts (layout, wide codes, no kerning)."""

    def __init__(self, t):
        self.id, self.flags, self.lang, nl = struct.unpack_from("<HBBB", t)
        self.rawname = t[5:5 + nl]
        self.name = self.rawname.decode("latin-1")
        q = 5 + nl
        n, = struct.unpack_from("<H", t, q)
        q += 2
        o = "I" if self.flags & 8 else "H"
        offs = struct.unpack_from(f"<{n + 1}{o}", t, q)
        self.shapes = [t[q + offs[i]:q + offs[i + 1]] for i in range(n)]
        p = q + offs[n]
        if not self.flags & 0x84 == 0x84:
            sys.exit(f"{self.name}: flags {self.flags:#x}")
        self.codes = list(struct.unpack_from(f"<{n}H", t, p))
        p += 2 * n
        self.metrics = t[p:p + 6]
        p += 6
        self.adv = list(struct.unpack_from(f"<{n}h", t, p))
        p += 2 * n
        self.rects = []
        for _ in range(n):
            b = gfxfont.Bits(t, p)
            k = b.u(5)
            size = (5 + 4 * k + 7) // 8
            self.rects.append(t[p:p + size])
            p += size
        self.kern = t[p:]

    def pack(self):
        n = len(self.codes)
        table = (n + 1) * 2
        size = table + sum(map(len, self.shapes))
        wide = size > 0xFFFF
        if wide:
            table *= 2
        offs, at = [], table
        for s in self.shapes:
            offs.append(at)
            at += len(s)
        offs.append(at)
        flags = self.flags & ~8 | (8 if wide else 0)
        return (struct.pack("<HBBB", self.id, flags, self.lang, len(self.rawname)) + self.rawname + struct.pack("<H", n)
                + struct.pack(f"<{n + 1}{'I' if wide else 'H'}", *offs) + b"".join(self.shapes)
                + struct.pack(f"<{n}H", *self.codes) + self.metrics + struct.pack(f"<{n}h", *self.adv)
                + b"".join(self.rects) + self.kern)


def rect(r):
    w = W()
    n = bits(*r)
    w.u(n, 5)
    for v in r:
        w.i(v, n)
    return w.out()


def tags(d):
    """(header bytes before the first tag, [(code, tag bytes with header, body)])"""
    assert d[:3] == b"GFX", d[:3]
    p = 8 + (5 + 4 * (d[8] >> 3) + 7) // 8 + 4
    head, out = d[:p], []
    while p < len(d):
        s = p
        th, = struct.unpack_from("<H", d, p)
        p += 2
        ln = th & 63
        if ln == 63:
            ln, = struct.unpack_from("<I", d, p)
            p += 4
        out.append((th >> 6, d[s:p + ln], d[p:p + ln]))
        p += ln
        if th >> 6 == 0:
            break
    return head, out


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--gfx", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("movies", nargs="+")
    a = ap.parse_args()
    cache, made = {}, {}

    def source(name):
        if name not in cache:
            base = name.split(":")[0]
            cache[name] = Ttf(name) if name.endswith(".ttf") else Lib(a.gfx, base, name.endswith(":caps"))
        return cache[name]

    def new_glyph(src, c):
        if (src, c) not in made:
            g = source(src).glyph(c)
            made[src, c] = g and (*shape(g[0]), g[1])
        return made[src, c]

    os.makedirs(a.out, exist_ok=True)
    for m in a.movies:
        d = open(m, "rb").read()
        head, ts = tags(d)
        end = len(head) + sum(len(t) for _, t, _ in ts)
        out, note = [head], []
        for code, whole, body in ts:
            if code != 75:
                out.append(whole)
                continue
            f = Font(body)
            if f.pack() != body:
                sys.exit(f"{m}: {f.name} doesn't rebuild byte for byte")
            src = SOURCE[f.name]
            rows = {c: (s, v, r) for c, s, v, r in zip(f.codes, f.shapes, f.adv, f.rects)}
            n = len(rows)
            for c in ADD:
                if c in rows:
                    continue
                g = new_glyph(src, c)
                if g:
                    rows[c] = (g[0], g[2], rect(g[1]))
            f.codes = sorted(rows)
            f.shapes, f.adv, f.rects = ([rows[c][k] for c in f.codes] for k in range(3))
            body = f.pack()
            if Font(body).codes != f.codes:
                sys.exit("read back wrong")
            out.append(struct.pack("<HI", 75 << 6 | 63, len(body)) + body)
            note.append(f"{f.name} {n}->{len(rows)}{' wide' if f.flags & 8 else ''}")
        new = b"".join(out) + d[end:]
        new = new[:4] + struct.pack("<I", struct.unpack_from("<I", d, 4)[0] + len(new) - len(d)) + new[8:]
        old_rest = [t for c, t, _ in ts if c != 75]
        if [t for c, t, _ in tags(new)[1] if c != 75] != old_rest:
            sys.exit("another tag changed")
        p = os.path.join(a.out, os.path.basename(m))
        open(p, "wb").write(new)
        print(f"{os.path.basename(m):40} {hashlib.md5(d).hexdigest()[:8]} -> {hashlib.md5(new).hexdigest()[:8]}  "
              f"{len(d):,} -> {len(new):,}  {'; '.join(note)}  hdr {struct.unpack_from('<I', d, 4)[0] - len(d)}")


if __name__ == "__main__":
    main()
