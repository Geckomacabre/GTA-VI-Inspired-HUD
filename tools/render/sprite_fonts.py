"""GTA6Hud's sprite fonts (scripts/Hud/Fonts/<name>.txt + the vifont dictionary's <name> texture) from GTA VI's own
GTA Art Deco, exported from its font library (HUD\\UI Movies\\gfxfontlib_efigs.gfx, FFDec): 3.0.2.

Each atlas keeps what GTA6Hud reads (GetSpriteFont): the header "cap <c> ascent <a> atlas <w> <h> em <e>" and one line
per character "code x y w h xoff yoff advance" (yoff from the baseline, negative up), the same characters, the same
atlas size and the same cap height, so a text drawn at a size comes out as tall as before; only the letters change.
  artdeco    <- gta_art_deco_regular
  artdeco_m  <- gta_art_deco_bold   (GTA VI has no medium; its bold weighs what our medium did)
  artdeco_b  <- gta_art_deco_bold
  staatliches stays (it isn't Art Deco).
The metrics before stay in tools/render/art/sprite_fonts_before/<name>.old.txt, for the comparison sheet.

    python tools/render/sprite_fonts.py --fonts <folder with GTAVI-ArtDeco-*.ttf> --old <folder with the old .dds/.png
        textures> --out <folder for the new textures> [--sheet <png>]
"""
import argparse
import os

from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
FONTS_TXT = os.path.join(ROOT, "scripts", "Hud", "Fonts")
MAP = {"artdeco": "GTAVI-ArtDeco-Regular.ttf", "artdeco_m": "GTAVI-ArtDeco-Bold.ttf", "artdeco_b": "GTAVI-ArtDeco-Bold.ttf"}
PAD = 2


def read_metrics(path):
    head, glyphs = None, {}
    for line in open(path, encoding="utf-8").read().splitlines():
        p = line.split()
        if not p:
            continue
        if p[0] == "cap":
            head = {p[i]: p[i + 1] for i in range(0, len(p) - 1, 2) if p[i] in ("cap", "ascent", "em")}
            head["atlas"] = (int(p[p.index("atlas") + 1]), int(p[p.index("atlas") + 2]))
        elif len(p) >= 8:
            glyphs[int(p[0])] = tuple(float(v) for v in p[1:8])
    return head, glyphs


def build(name, ttf, out_dir):
    src = os.path.join(FONTS_TXT, name + ".txt")
    old_copy = os.path.join(os.path.dirname(os.path.abspath(__file__)), "art", "sprite_fonts_before", name + ".old.txt")
    if not os.path.exists(old_copy):
        open(old_copy, "w", encoding="utf-8", newline="\n").write(open(src, encoding="utf-8").read())
    head, old = read_metrics(old_copy)
    cap = float(head["cap"])
    aw, ah = head["atlas"]
    # the font size that makes a capital H exactly the old cap height
    probe = ImageFont.truetype(ttf, 200)
    b = probe.getbbox("H", anchor="ls")
    size = 200.0 * cap / (b[3] - b[1])
    font = ImageFont.truetype(ttf, size)
    ascent = font.getmetrics()[0]
    atlas = Image.new("L", (aw, ah), 0)
    lines = ["cap %g ascent %.1f atlas %d %d em %.2f" % (cap, ascent, aw, ah, size)]
    # every glyph first, then packed tallest first in shelves (the old atlases hold the same characters at this cap
    # height in the same 1024 x 512)
    glyphs, out = [], {}
    for code in sorted(old):
        ch = chr(code)
        adv = font.getlength(ch)
        if code == 32 or not ch.strip():
            out[code] = "%d 0 0 0 0 0 0 %.2f" % (code, adv)
            continue
        x0, y0, x1, y1 = font.getbbox(ch, anchor="ls")
        w, h = max(1, x1 - x0), max(1, y1 - y0)
        g = Image.new("L", (w, h), 0)
        ImageDraw.Draw(g).text((-x0, -y0), ch, font=font, fill=255, anchor="ls")
        glyphs.append((h, w, code, g, x0, y0, adv))
    glyphs.sort(key=lambda t: (-t[0], -t[1]))
    x, y, row = PAD, PAD, 0
    for h, w, code, g, x0, y0, adv in glyphs:
        if x + w + PAD > aw:
            x, y, row = PAD, y + row + PAD, 0
        if y + h + PAD > ah:
            raise SystemExit("%s: atlas %dx%d too small at %.1f px" % (name, aw, ah, size))
        atlas.paste(g, (x, y))
        out[code] = "%d %d %d %d %d %d %d %.2f" % (code, x, y, w, h, x0, y0, adv)
        x += w + PAD
        row = max(row, h)
    lines += [out[c] for c in sorted(out)]
    open(src, "w", encoding="utf-8", newline="\n").write("\n".join(lines) + "\n")
    tex = Image.merge("RGBA", (Image.new("L", (aw, ah), 255),) * 3 + (atlas,))
    tex.save(os.path.join(out_dir, name + ".png"))
    return size


def draw_string(atlas, metrics, s, cap_px):
    """A string as GTA6Hud's SpriteRun draws it: each glyph scaled by cap_px / cap, pen by advance."""
    head, g = metrics
    k = cap_px / float(head["cap"])
    width = int(sum(g.get(ord(c), (0,) * 7)[6] for c in s) * k) + 8
    img = Image.new("RGBA", (max(8, width), int(cap_px * 2)), (0, 0, 0, 0))
    pen, base = 4.0, cap_px * 1.4
    for c in s:
        if ord(c) not in g:
            continue
        gx, gy, gw, gh, xo, yo, adv = g[ord(c)]
        if gw > 0 and gh > 0:
            piece = atlas.crop((int(gx), int(gy), int(gx + gw), int(gy + gh)))
            piece = piece.resize((max(1, round(gw * k)), max(1, round(gh * k))), Image.LANCZOS)
            img.alpha_composite(piece, (round(pen + xo * k), round(base + yo * k)))
        pen += adv * k
    return img


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--fonts", required=True)
    ap.add_argument("--old", required=True, help="the old atlas textures (<name>.dds or .png)")
    ap.add_argument("--out", required=True)
    ap.add_argument("--sheet")
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    for name, f in MAP.items():
        print(name, "<-", f, "at %.2f px" % build(name, os.path.join(a.fonts, f), a.out))
    if a.sheet:
        strings = ["MICHAEL  FRANKLIN  TREVOR", "STASH THE BAG  $12,345", "Vinewood Hills, Los Santos", "0123456789 ?!&%"]
        rows = []
        for name in MAP:
            oldp = os.path.join(a.old, name + ".dds")
            if not os.path.exists(oldp):
                oldp = os.path.join(a.old, name + ".png")
            old_atlas = Image.open(oldp).convert("RGBA")
            new_atlas = Image.open(os.path.join(a.out, name + ".png")).convert("RGBA")
            om = read_metrics(os.path.join(os.path.dirname(os.path.abspath(__file__)), "art", "sprite_fonts_before", name + ".old.txt"))
            nm = read_metrics(os.path.join(FONTS_TXT, name + ".txt"))
            for s in strings:
                rows.append((name + " before", draw_string(old_atlas, om, s, 26)))
                rows.append((name + " after", draw_string(new_atlas, nm, s, 26)))
        W = max(r[1].width for r in rows) + 170
        sheet = Image.new("RGBA", (W, sum(r[1].height for r in rows)), (40, 40, 48, 255))
        d = ImageDraw.Draw(sheet)
        y = 0
        for label, img in rows:
            d.text((6, y + img.height // 3), label, fill=(255, 220, 0, 255))
            sheet.alpha_composite(img, (160, y))
            y += img.height
        sheet.save(a.sheet)


if __name__ == "__main__":
    main()
