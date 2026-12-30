"""The fonts inside a Scaleform font library (.gfx, e.g. GTA VI's gfxfontlib_efigs): their DefineFont3 outlines,
advances and character codes, and a glyph rasterizer (even-odd fill, 4 x 4 supersampled, box filtered).

Used by tools/render/font_rebake.py for the kit's condensed face, which exists only there
(gta_art_deco_condensed_bold). Nothing from the library is stored in the repo: the path is given on the command line.
"""
import math
import struct
import zlib

import numpy as np
from PIL import Image, ImageDraw


class Bits:
    def __init__(self, d, p):
        self.d, self.p, self.b = d, p, 0

    def u(self, n):
        v = 0
        for _ in range(n):
            byte = self.d[self.p]
            v = (v << 1) | ((byte >> (7 - self.b)) & 1)
            self.b += 1
            if self.b == 8:
                self.b, self.p = 0, self.p + 1
        return v

    def s(self, n):
        v = self.u(n)
        if n and v & (1 << (n - 1)):
            v -= 1 << n
        return v


def parse_shape(d, p):
    """Contours (lists of points, twips at EM 20480) of one glyph shape."""
    bt = Bits(d, p)
    nf, nl = bt.u(4), bt.u(4)
    x = y = 0
    contours, cur = [], None
    while True:
        if bt.u(1) == 0:
            flags = bt.u(5)
            if flags == 0:
                break
            if flags & 1:
                n = bt.u(5)
                x, y = bt.s(n), bt.s(n)
                cur = [(x, y)]
                contours.append(cur)
            if flags & 2:
                bt.u(nf)
            if flags & 4:
                bt.u(nf)
            if flags & 8:
                bt.u(nl)
            if flags & 16:
                raise ValueError('new styles in a font glyph')
        else:
            if cur is None:
                cur = [(x, y)]
                contours.append(cur)
            if bt.u(1):  # straight
                n = bt.u(4) + 2
                if bt.u(1):
                    dx, dy = bt.s(n), bt.s(n)
                elif bt.u(1):
                    dx, dy = 0, bt.s(n)
                else:
                    dx, dy = bt.s(n), 0
                x, y = x + dx, y + dy
                cur.append((x, y))
            else:
                n = bt.u(4) + 2
                cx, cy = x + bt.s(n), y + bt.s(n)
                ax, ay = cx + bt.s(n), cy + bt.s(n)
                for i in range(1, 9):
                    t = i / 8
                    cur.append(((1 - t) ** 2 * x + 2 * (1 - t) * t * cx + t * t * ax,
                                (1 - t) ** 2 * y + 2 * (1 - t) * t * cy + t * t * ay))
                x, y = ax, ay
    return contours


class GfxFont:
    def __init__(self, name, glyphs, adv, ascent, descent):
        self.name, self.glyphs, self.adv, self.ascent, self.descent = name, glyphs, adv, ascent, descent


def load(path):
    d = open(path, 'rb').read()
    body = d[8:] if d[:1] != b'C' else zlib.decompress(d[8:])
    nbits = body[0] >> 3
    p = (5 + 4 * nbits + 7) // 8 + 4
    fonts = {}
    while p < len(body):
        th = struct.unpack_from('<H', body, p)[0]
        p += 2
        code, ln = th >> 6, th & 0x3f
        if ln == 0x3f:
            ln = struct.unpack_from('<I', body, p)[0]
            p += 4
        if code == 0:
            break
        if code == 75:
            t = body[p:p + ln]
            fid, flags, lang, nl = struct.unpack_from('<HBBB', t, 0)
            name = t[5:5 + nl].split(b'\0')[0].decode('latin-1')
            q = 5 + nl
            ng = struct.unpack_from('<H', t, q)[0]
            q += 2
            wide_off = flags & 8
            ofs_fmt, ofs_sz = ('<I', 4) if wide_off else ('<H', 2)
            base = q
            offs = [struct.unpack_from(ofs_fmt, t, q + i * ofs_sz)[0] for i in range(ng)]
            code_off = struct.unpack_from(ofs_fmt, t, q + ng * ofs_sz)[0]
            shapes = [parse_shape(t, base + o) for o in offs]
            cq = base + code_off
            codes = [struct.unpack_from('<H', t, cq + 2 * i)[0] for i in range(ng)]
            cq += 2 * ng
            adv = {}
            ascent = descent = 0
            if flags & 0x80:
                ascent, descent, leading = struct.unpack_from('<hhh', t, cq)
                cq += 6
                advs = struct.unpack_from('<%dh' % ng, t, cq)
                adv = {codes[i]: advs[i] for i in range(ng)}
            fonts[name] = GfxFont(name, {codes[i]: shapes[i] for i in range(ng)}, adv, ascent, descent)
        p += ln
    return fonts


EM = 20480.0
SS = 4


def render(font, code, size, sx=1.0):
    """(L image of the ink, x0, y0 from the pen at the baseline, advance) at a font size in px (EM = size)."""
    k = size / EM
    cs = font.glyphs.get(code)
    adv = font.adv.get(code, 0) * k * sx
    if not cs or not any(len(c) > 2 for c in cs):
        return None, 0, 0, adv
    pts = [(px * k * sx, py * k) for c in cs for px, py in c]
    x0, y0 = math.floor(min(p[0] for p in pts)), math.floor(min(p[1] for p in pts))
    x1, y1 = math.ceil(max(p[0] for p in pts)), math.ceil(max(p[1] for p in pts))
    w, h = max(1, x1 - x0), max(1, y1 - y0)
    # even-odd: xor each contour's fill
    m = np.zeros((h * SS, w * SS), dtype=bool)
    for c in cs:
        if len(c) < 3:
            continue
        im = Image.new('1', (w * SS, h * SS), 0)
        ImageDraw.Draw(im).polygon([((px * k * sx - x0) * SS, (py * k - y0) * SS) for px, py in c], fill=1)
        m ^= np.asarray(im, dtype=bool)
    img = Image.fromarray((m * 255).astype('uint8'), 'L').resize((w, h), Image.BOX)
    return img, x0, y0, adv
