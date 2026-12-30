"""Old tiles against the new high-detail ones as the pause map shows them: zoom 1, 4 and 14, day and night.

    python pausemap_hd_compare.py <day tex folder (m_/d_ .dds)> <night tiles folder (mn_/dn_ .png)> <hd tiles folder> <out folder>
A marker (waypoint pin, a blip disc, a heat-area ring) is drawn at a known world position with the same
map -> screen formula GTA6Hud uses (MapScreenX), so the overlays can be seen to sit on the same road in both.
"""
import os
import sys
from PIL import Image, ImageDraw
import numpy as np

K, WX0, WY1 = 8.724844, -4118.697, 8361.491
SEA = {"day": (72, 160, 192), "night": (36, 36, 82)}
SW, SH = 1920, 1080


def w2m(wx, wy):
    return (wx - WX0) / K, (WY1 - wy) / K


def mosaic(get, size, px):
    out = Image.new("RGBA", (2 * px, 3 * px))
    for r in range(3):
        for c in range(2):
            out.paste(get(r, c).convert("RGBA").resize((px, px), Image.BICUBIC) if get(r, c).size[0] != px else get(r, c).convert("RGBA"), (c * px, r * px))
    return out


def view(img, ppu, cx, cy, z, resample=Image.BILINEAR):
    # screen -> map unit -> texel; img is a mosaic at ppu texels per unit
    s = ppu / z
    k = 1
    while s / 2 >= 1.5 and min(img.size) // 2 > 256:      # the game's mips
        img = img.resize((img.width // 2, img.height // 2), Image.BOX)
        ppu /= 2
        s = ppu / z
    a = s
    ox = (cx - SW / 2 / z) * ppu
    oy = (cy - SH / 2 / z) * ppu
    return img.transform((SW, SH), Image.AFFINE, (a, 0, ox, 0, a, oy), resample)


def frame(old_m, old_d, new, style, cx, cy, z, marks):
    base = Image.new("RGBA", (SW, SH), SEA[style] + (255,))
    old = Image.alpha_composite(base, view(old_m, 1, cx, cy, z))
    if z > 1.15:
        d = view(old_d, 2, cx, cy, z)
        al = min(1.0, (z - 1.15) / 0.6)
        d.putalpha(d.getchannel("A").point(lambda v: int(v * al)))
        old = Image.alpha_composite(old, d)
    hd = Image.alpha_composite(base, view(new, 4, cx, cy, z).convert("RGBA")) if z > 1.15 else old
    # at zoom <= 1.15 the game draws m_ only (the detail tiles fade in above it): new = old there
    for im in (old, hd):
        dr = ImageDraw.Draw(im)
        for (wx, wy, kind) in marks:
            mx, my = w2m(wx, wy)
            sx, sy = SW / 2 + (mx - cx) * z, SH / 2 + (my - cy) * z
            if kind == "pin":
                dr.ellipse((sx - 9, sy - 9 - 18, sx + 9, sy + 9 - 18), fill=(236, 84, 168, 255), outline=(255, 255, 255, 255), width=2)
                dr.polygon([(sx - 7, sy - 14), (sx + 7, sy - 14), (sx, sy)], fill=(236, 84, 168, 255))
            elif kind == "blip":
                dr.ellipse((sx - 11, sy - 11, sx + 11, sy + 11), fill=(255, 255, 255, 255), outline=(20, 20, 30, 255), width=3)
            else:
                rr = 60 * z / 2.4
                dr.ellipse((sx - rr, sy - rr, sx + rr, sy + rr), outline=(220, 40, 60, 255), width=4)
    return old.convert("RGB"), hd.convert("RGB")


def main():
    day, night, hd, out = sys.argv[1:5]
    os.makedirs(out, exist_ok=True)
    m = mosaic(lambda r, c: Image.open(os.path.join(day, "m_%d_%d.dds" % (r, c))), 512, 512)
    d = mosaic(lambda r, c: Image.open(os.path.join(day, "d_%d_%d.dds" % (r, c))), 1024, 1024)
    mn = mosaic(lambda r, c: Image.open(os.path.join(night, "mn_%d_%d.png" % (r, c))), 512, 512)
    dn = mosaic(lambda r, c: Image.open(os.path.join(night, "dn_%d_%d.png" % (r, c))), 1024, 1024)
    h = Image.new("RGB", (4096, 6144)); hnn = Image.new("RGB", (4096, 6144))
    for r in range(3):
        for c in range(2):
            h.paste(Image.open(os.path.join(hd, "h_%d_%d.png" % (r, c))).convert("RGB"), (c * 2048, r * 2048))
            hnn.paste(Image.open(os.path.join(hd, "hn_%d_%d.png" % (r, c))).convert("RGB"), (c * 2048, r * 2048))
    places = {"downtown": (195.0, -934.0), "port": (1000.0, -2900.0)}
    for pname, (wx, wy) in places.items():
        cx, cy = w2m(wx, wy)
        marks = [(wx, wy, "pin"), (wx + 120, wy - 60, "blip"), (wx - 90, wy + 70, "ring")]
        for z in (1.0, 4.0, 14.0):
            for style, om, od, nw in (("day", m, d, h), ("night", mn, dn, hnn)):
                a, b = frame(om, od, nw, style, cx, cy, z, marks)
                sheet = Image.new("RGB", (SW, SH // 2))   # old left, new right, each half-size
                sheet = Image.new("RGB", (SW, SH // 2))
                sheet.paste(a.resize((SW // 2, SH // 2), Image.LANCZOS), (0, 0))
                sheet.paste(b.resize((SW // 2, SH // 2), Image.LANCZOS), (SW // 2, 0))
                sheet.save(os.path.join(out, "cmp_%s_%s_z%g.png" % (pname, style, z)))
                if z > 1.5:
                    b.save(os.path.join(out, "new_%s_%s_z%g.png" % (pname, style, z)))
                    a.save(os.path.join(out, "old_%s_%s_z%g.png" % (pname, style, z)))
        print(pname, "done", flush=True)


if __name__ == "__main__":
    main()
