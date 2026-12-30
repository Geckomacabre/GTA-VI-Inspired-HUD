"""Add Latin-1, Latin Extended-A, Cyrillic and a little punctuation to GTA6Hud's picture fonts, without moving a
pixel of the letters they already have.

    python tools/render/font_rebake.py --base <Legacy vihudfonts dlc.rpf> --gfx <GTA VI gfxfontlib_efigs .gfx>
        [--out build/fontrebake]

The fonts (both read by GTA6Hud from the vihudfonts pack):
  vifont  artdeco, artdeco_m, artdeco_b   scripts/Hud/Fonts/<name>.txt ("cap .. atlas W H em E", "code x y w h x0 y0
                                          adv"), drawn by SpriteRun. Same TTFs and size as tools/render/sprite_fonts.py
                                          (GTAVI-ArtDeco Regular / Bold at the header's em): a re-render of their
                                          glyphs matches the atlas exactly.
          staatliches                     left as it is: no Staatliches TTF in the repo.
  vipause hud_font                        scripts/Hud/Layout/font_hud.txt ("@size W H", then "face code x y w h ox oy
                                          adv"), the kit's faces at 64 px:
            R M B  GTAArtDeco Regular / Medium / Bold (scripts/ViExtras/Fonts), as the atlas was made
            C      GTA VI's gta_art_deco_condensed_bold, read from the --gfx font library (tools/render/gfxfont.py):
                   no TTF of the condensed face exists.
          A kit cell is the ink box widened to the pen and the advance, 3 px of margin round it; advances whole px.
Each face gets only what its own font has (the TTF's cmap, the library's code table): a letter it lacks stays out of
the atlas, so GTA6Hud's fallback to the game font (ViSpriteFontFor, ViKitForeign) still takes the line.

What doesn't change: every existing line of the .txt (byte for byte; only the atlas-size header line changes) and
every existing texel at every mip level. New glyphs go in rows added below the old atlas (a multiple of 32 rows, so
each mip level's old part ends on the same row: vifont is A8R8G8B8, hud_font DXT5 in 4 x 4 blocks), and the old
levels' bytes are copied, not re-encoded. GTA6Hud divides by the size in the .txt, so an old glyph samples the same
texels; its mip level depends on the glyph's own texel size, which doesn't change. The script proves it: the built
.ytd is turned back into XML and each texture's old rows are compared with the base pack's, level by level, and the
old .txt lines with the repo's (<out>/proof.txt).

Writes, all under --out (default build/fontrebake): ytd/vifont.ytd, ytd/vipause.ytd (Legacy; for Enhanced convert
them to gen9), txt/Hud/Fonts/*.txt, txt/Hud/Layout/font_hud.txt, sheet.png (samples), proof.txt. Nothing is
installed and nothing in scripts/ is written: the .txt files and their textures must go live together.
"""
import argparse
import hashlib
import io
import json
import os
import re
import shutil
import struct
import subprocess
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.dirname(HERE))
import gfxfont  # noqa: E402
from build_txd import dds_dxt5  # noqa: E402

CW = os.environ.get("CWTOOL") or os.path.expanduser(r"~\.claude\codewalker-mcp\bin\cwtool.exe")
INNER = "x64/models/cdimages/vihudfonts.rpf"
FONTS = os.path.join(ROOT, "scripts", "ViExtras", "Fonts")
HUD = os.path.join(ROOT, "scripts", "Hud")
SPRITE = {"artdeco": "GTAVI-ArtDeco-Regular.ttf", "artdeco_m": "GTAVI-ArtDeco-Bold.ttf", "artdeco_b": "GTAVI-ArtDeco-Bold.ttf"}
KIT_TTF = {"R": "GTAArtDecoRegular.ttf", "M": "GTAArtDecoMedium.ttf", "B": "GTAArtDecoBold.ttf"}
KIT_GFX = {"C": "gta_art_deco_condensed_bold"}
KIT_SIZE = 64
KIT_PAD = 3
SPRITE_PAD = 2
ROWS = 32          # new rows come in multiples of this (the deepest mip level, 1/32, still ends on a whole row)

ADD = ([c for c in range(0xA0, 0x180) if c != 0xAD] + list(range(0x400, 0x460)) + [0x490, 0x491]
       + [0x2013, 0x2014, 0x2018, 0x2019, 0x201A, 0x201C, 0x201D, 0x201E, 0x2022, 0x2026, 0x2039, 0x203A, 0x20AC,
          0x2192])
SPACES = {0xA0}


def cw(**req):
    p = subprocess.run([CW], input=json.dumps(req), capture_output=True, text=True)
    try:
        r = json.loads(p.stdout)
    except ValueError:
        sys.exit("cwtool %s: %s %s" % (req.get("cmd"), p.stdout[:400], p.stderr[:400]))
    if not r.get("ok"):
        sys.exit("cwtool %s: %s" % (req["cmd"], r.get("error")))
    return r


def cmap(path):
    """The character codes a TTF/OTF maps (cmap formats 4 and 12)."""
    d = open(path, "rb").read()
    n = struct.unpack_from(">H", d, 4)[0]
    tables = {d[12 + 16 * i:16 + 16 * i]: struct.unpack_from(">I", d, 20 + 16 * i)[0] for i in range(n)}
    base = tables[b"cmap"]
    out = set()
    for i in range(struct.unpack_from(">H", d, base + 2)[0]):
        pid, eid, off = struct.unpack_from(">HHI", d, base + 4 + 8 * i)
        t = base + off
        fmt = struct.unpack_from(">H", d, t)[0]
        if fmt == 4:
            segs = struct.unpack_from(">H", d, t + 6)[0] // 2
            ends = struct.unpack_from(">%dH" % segs, d, t + 14)
            starts = struct.unpack_from(">%dH" % segs, d, t + 16 + 2 * segs)
            deltas = struct.unpack_from(">%dh" % segs, d, t + 16 + 4 * segs)
            ro_at = t + 16 + 6 * segs
            ros = struct.unpack_from(">%dH" % segs, d, ro_at)
            for s in range(segs):
                for c in range(starts[s], ends[s] + 1):
                    if c == 0xFFFF:
                        continue
                    if ros[s] == 0:
                        g = (c + deltas[s]) & 0xFFFF
                    else:
                        g = struct.unpack_from(">H", d, ro_at + 2 * s + ros[s] + 2 * (c - starts[s]))[0]
                        g = (g + deltas[s]) & 0xFFFF if g else 0
                    if g:
                        out.add(c)
        elif fmt == 12:
            for k in range(struct.unpack_from(">I", d, t + 12)[0]):
                a, b, g = struct.unpack_from(">III", d, t + 16 + 12 * k)
                out.update(range(a, b + 1))
    return out


# ---- textures ----------------------------------------------------------------------------------------------------

def tex_levels(dds):
    """(width, height, mips, format, [level bytes]) of a DDS written by CodeWalker's toxml."""
    h, w, _, _, mips = struct.unpack_from("<IIIII", dds, 12)
    four = dds[84:88]
    fmt = "DXT5" if four == b"DXT5" else "RGBA"
    at, levels = 128, []
    for k in range(max(1, mips)):
        lw, lh = max(1, w >> k), max(1, h >> k)
        size = ((lw + 3) // 4) * ((lh + 3) // 4) * 16 if fmt == "DXT5" else lw * lh * 4
        levels.append(dds[at:at + size])
        at += size
    return w, h, max(1, mips), fmt, levels


def old_rows(fmt, w, h_old, k, data):
    """The bytes of mip level k that hold the old atlas's rows."""
    lw, lh = max(1, w >> k), h_old >> k
    return data[:((lw + 3) // 4) * (lh // 4) * 16] if fmt == "DXT5" else data[:lw * lh * 4]


def grow(dds, h_new, region):
    """The DDS with `region` (an RGBA image, the new rows) added below; the old levels' bytes kept as they are."""
    w, h, mips, fmt, levels = tex_levels(dds)
    assert region.size == (w, h_new - h)
    if fmt == "DXT5":
        assert (h_new - h) % ROWS == 0 and h % (4 << (mips - 1)) == 0, "DXT5 levels must split on block rows"
    hdr = bytearray(dds[:128])
    struct.pack_into("<I", hdr, 12, h_new)
    out = bytes(hdr)
    for k in range(mips):
        # level k keeps the old atlas's h >> k rows as they are and gets the rest from the new rows
        lw, lh = max(1, w >> k), (h_new >> k) - (h >> k)
        part = region if k == 0 else region.resize((lw, lh), Image.BOX)
        if fmt == "DXT5":
            new = dds_dxt5([part])[128:]
        else:
            r, g, b, a = part.split()
            new = Image.merge("RGBA", (b, g, r, a)).tobytes()
        out += old_rows(fmt, w, h, k, levels[k]) + new
    return out


def decode_level(dds, k):
    """Mip level k as an RGBA image (A8R8G8B8 directly, DXT5 through PIL on a one-level copy)."""
    w, h, mips, fmt, levels = tex_levels(dds)
    lw, lh = max(1, w >> k), max(1, h >> k)
    if fmt == "RGBA":
        b, g, r, a = Image.frombytes("RGBA", (lw, lh), levels[k]).split()
        return Image.merge("RGBA", (r, g, b, a))
    hdr = bytearray(dds[:128])
    struct.pack_into("<III", hdr, 12, lh, lw, len(levels[k]))
    struct.pack_into("<I", hdr, 28, 1)
    im = Image.open(io.BytesIO(bytes(hdr) + levels[k]))
    im.load()
    return im.convert("RGBA")


# ---- packing -----------------------------------------------------------------------------------------------------

def shelf(cells, width, top, pad, order=None):
    """Shelf packing below `top`. cells: {code: (w, h)}. Returns ({code: (x, y)}, bottom)."""
    keys = order or sorted(cells, key=lambda c: (-cells[c][1], -cells[c][0], c))
    x, y, row, pos = pad, top + pad, 0, {}
    for c in keys:
        w, h = cells[c]
        if x + w + pad > width:
            x, y, row = pad, y + row + pad, 0
        pos[c] = (x, y)
        x += w + pad
        row = max(row, h)
    return pos, y + row + pad


def rows_for(bottom, h_old):
    return h_old + max(ROWS, (bottom - h_old + ROWS - 1) // ROWS * ROWS)


# ---- vifont ------------------------------------------------------------------------------------------------------

def sprite_font(name, dds, out_txt):
    path = os.path.join(HUD, "Fonts", name + ".txt")
    raw = open(path, encoding="utf-8", newline="").read()
    nl = "\r\n" if "\r\n" in raw else "\n"
    lines = raw.split(nl)
    if lines[-1] == "":
        lines.pop()
    head = lines[0].split()
    em = float(head[head.index("em") + 1])
    have = {int(l.split()[0]) for l in lines[1:] if l.strip()}
    ttf = os.path.join(FONTS, SPRITE[name])
    font = ImageFont.truetype(ttf, em)
    codes = [c for c in ADD if c in cmap(ttf) and c not in have]
    w, h_old, _, _, _ = tex_levels(dds)
    glyphs, cells, new = {}, {}, {}
    for c in codes:
        ch = chr(c)
        adv = font.getlength(ch)
        if c in SPACES:
            new[c] = "%d 0 0 0 0 0 0 %.2f" % (c, adv)
            continue
        x0, y0, x1, y1 = font.getbbox(ch, anchor="ls")
        gw, gh = max(1, x1 - x0), max(1, y1 - y0)
        g = Image.new("L", (gw, gh), 0)
        ImageDraw.Draw(g).text((-x0, -y0), ch, font=font, fill=255, anchor="ls")
        glyphs[c] = (g, x0, y0, adv)
        cells[c] = (gw, gh)
    pos, bottom = shelf(cells, w, h_old, SPRITE_PAD)
    h_new = rows_for(bottom, h_old)
    region = Image.new("L", (w, h_new - h_old), 0)
    for c, (g, x0, y0, adv) in glyphs.items():
        x, y = pos[c]
        region.paste(g, (x, y - h_old))
        new[c] = "%d %d %d %d %d %d %d %.2f" % (c, x, y, g.width, g.height, x0, y0, adv)
    rgba = Image.merge("RGBA", (Image.new("L", region.size, 255),) * 3 + (region,))
    i = head.index("atlas")
    head[i + 2] = str(h_new)
    body = {int(l.split()[0]): l for l in lines[1:] if l.strip()}
    body.update(new)
    text = nl.join([" ".join(head)] + [body[c] for c in sorted(body)]) + nl
    os.makedirs(os.path.dirname(out_txt), exist_ok=True)
    open(out_txt, "w", encoding="utf-8", newline="").write(text)
    return grow(dds, h_new, rgba), h_old, h_new, len(new)


# ---- the kit's hud_font ------------------------------------------------------------------------------------------

def kit_cell(ink_box, adv):
    x0, y0, x1, y1 = ink_box
    return (min(0, x0) - KIT_PAD, y0 - KIT_PAD, max(round(adv), x1) + KIT_PAD, max(0, y1) + KIT_PAD)


def kit_font(dds, gfx_path, out_txt):
    path = os.path.join(HUD, "Layout", "font_hud.txt")
    raw = open(path, encoding="utf-8", newline="").read()
    nl = "\r\n" if "\r\n" in raw else "\n"
    lines = raw.split(nl)
    if lines[-1] == "":
        lines.pop()
    have = {(l.split("\t")[0], int(l.split("\t")[1])) for l in lines
            if l and l[0] != "#" and l[0] != "@" and len(l.split("\t")) >= 9}
    lib = gfxfont.load(gfx_path)
    w, h_old, _, _, _ = tex_levels(dds)
    pieces, cells, order, new = {}, {}, [], {}
    for face in "RMBC":
        if face in KIT_TTF:
            ttf = os.path.join(FONTS, KIT_TTF[face])
            font, has = ImageFont.truetype(ttf, KIT_SIZE), cmap(ttf)
        else:
            gf = lib[KIT_GFX[face]]
            font, has = None, {c for c, s in gf.glyphs.items() if s or c in SPACES}
        for c in ADD:
            if (face, c) in have or c not in has:
                continue
            key = (face, c)
            if c in SPACES:
                sp = [l for l in lines if l.startswith(face + "\t32\t")][0].split("\t")
                new[key] = "\t".join([face, str(c)] + sp[2:])
                continue
            if font:
                adv = font.getlength(chr(c))
                box = font.getbbox(chr(c), anchor="ls")
                cx0, cy0, cx1, cy1 = kit_cell(box, adv)
                g = Image.new("L", (cx1 - cx0, cy1 - cy0), 0)
                ImageDraw.Draw(g).text((-cx0, -cy0), chr(c), font=font, fill=255, anchor="ls")
            else:
                ink, ix, iy, adv = gfxfont.render(gf, c, KIT_SIZE)
                if ink is None:
                    continue
                cx0, cy0, cx1, cy1 = kit_cell((ix, iy, ix + ink.width, iy + ink.height), adv)
                g = Image.new("L", (cx1 - cx0, cy1 - cy0), 0)
                g.paste(ink, (ix - cx0, iy - cy0))
            pieces[key] = (g, cx0, cy0, adv)
            cells[key] = g.size
            order.append(key)
    # in code order per face, as the old atlas is laid out; 1 px between cells (their 3 px margin is clear)
    pos, bottom = shelf(cells, w, h_old, 1, order)
    h_new = rows_for(bottom, h_old)
    region = Image.new("L", (w, h_new - h_old), 0)
    for key, (g, cx0, cy0, adv) in pieces.items():
        x, y = pos[key]
        region.paste(g, (x, y - h_old))
        new[key] = "\t".join([key[0], str(key[1]), str(x), str(y), str(g.width), str(g.height), str(cx0), str(cy0),
                              "%.3f" % round(adv)])
    a = np.asarray(region)
    rgb = Image.fromarray(np.where(a > 0, 255, 0).astype(np.uint8), "L")    # white ink, black under clear, as the kit
    rgba = Image.merge("RGBA", (rgb, rgb, rgb, region))
    out_lines = []
    for l in lines:
        out_lines.append("@size\t%d\t%d" % (w, h_new) if l.startswith("@size\t") else l)
    out_lines.append("# added by tools/render/font_rebake.py: Latin-1, Latin Extended-A, Cyrillic, punctuation")
    for face in "RMBC":
        out_lines += [new[k] for k in sorted(new) if k[0] == face]
    os.makedirs(os.path.dirname(out_txt), exist_ok=True)
    open(out_txt, "w", encoding="utf-8", newline="").write(nl.join(out_lines) + nl)
    return grow(dds, h_new, rgba), h_old, h_new, len(new)


# ---- proof -------------------------------------------------------------------------------------------------------

def same_old_lines(old_path, new_path, header_prefix):
    old = [l for l in open(old_path, encoding="utf-8", newline="").read().splitlines()]
    new = set(open(new_path, encoding="utf-8", newline="").read().splitlines())
    changed = [l for l in old if l not in new and not l.startswith(header_prefix)]
    return len(old), changed


def texture_same(base_dds, built_dds, h_old):
    w, _, mips, fmt, a = tex_levels(base_dds)
    w2, h2, mips2, fmt2, b = tex_levels(built_dds)
    res = []
    for k in range(mips):
        ra, rb = old_rows(fmt, w, h_old, k, a[k]), old_rows(fmt2, w2, h_old, k, b[k])
        res.append((k, len(ra), ra == rb))
    return (w2, h2, mips2, fmt2), res


def items(xml):
    return {m.group(1): m for m in re.finditer(r"<Item>\s*<Name>([^<]*)</Name>.*?</Item>", xml, re.S)}


def set_height(xml, name, h):
    m = items(xml)[name]
    it = re.sub(r'<Height value="\d+" />', '<Height value="%d" />' % h, m.group(0))
    return xml[:m.start()] + it + xml[m.end():]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--base", required=True, help="the Legacy vihudfonts dlc.rpf (only read)")
    ap.add_argument("--gfx", required=True, help="GTA VI's gfxfontlib_efigs .gfx (only read): the kit's C face")
    ap.add_argument("--out", default=os.path.join(ROOT, "build", "fontrebake"))
    a = ap.parse_args()
    out = os.path.abspath(a.out)
    if not out.startswith(os.path.join(ROOT, "build") + os.sep):
        sys.exit("--out must be inside the repo's build folder")
    shutil.rmtree(out, ignore_errors=True)
    work, ytd = os.path.join(out, "work"), os.path.join(out, "ytd")
    for d in (work, ytd):
        os.makedirs(d)
    cw(cmd="rpf_extract", rpf=os.path.abspath(a.base), entry=INNER, out_dir=os.path.join(work, "inner"))
    arc = [os.path.join(dp, f) for dp, _, fs in os.walk(os.path.join(work, "inner")) for f in fs if f == "vihudfonts.rpf"][0]
    report = ["font_rebake proof", "base pack: %s (sha256 %s)" % (a.base, hashlib.sha256(open(a.base, "rb").read()).hexdigest()[:8]), ""]
    sheets = []
    ok = True
    for txd, jobs in (("vifont", list(SPRITE)), ("vipause", ["hud_font"])):
        cw(cmd="rpf_extract", rpf=arc, entry=txd + ".ytd", out_dir=os.path.join(work, txd, "in"))
        src = [os.path.join(dp, f) for dp, _, fs in os.walk(os.path.join(work, txd, "in")) for f in fs if f == txd + ".ytd"][0]
        xml_path = os.path.join(work, txd, "x", txd + ".ytd.xml")
        cw(cmd="toxml", **{"in": src, "out": xml_path, "asset_dir": os.path.join(work, txd, "x", "a")})
        assets = os.path.join(work, txd, "x", "a", txd)
        xml = open(xml_path, encoding="utf-8").read()
        base = {}
        for tex in jobs:
            dds = open(os.path.join(assets, tex + ".dds"), "rb").read()
            base[tex] = dds
            if txd == "vifont":
                txt = os.path.join(out, "txt", "Hud", "Fonts", tex + ".txt")
                built, h_old, h_new, n = sprite_font(tex, dds, txt)
            else:
                txt = os.path.join(out, "txt", "Hud", "Layout", "font_hud.txt")
                built, h_old, h_new, n = kit_font(dds, a.gfx, txt)
            open(os.path.join(assets, tex + ".dds"), "wb").write(built)
            xml = set_height(xml, tex, h_new)
            base[tex] = (dds, h_old, txt, n)
            print("%s/%s: %d glyphs added, atlas %d -> %d rows" % (txd, tex, n, h_old, h_new))
        open(xml_path, "w", encoding="utf-8", newline="\n").write(xml)
        cw(cmd="tobin", **{"in": xml_path, "out": os.path.join(ytd, txd + ".ytd"), "asset_dir": assets})
        # the proof, on the built dictionary
        vdir = os.path.join(work, txd, "verify")
        cw(cmd="toxml", **{"in": os.path.join(ytd, txd + ".ytd"), "out": os.path.join(vdir, txd + ".ytd.xml"),
                           "asset_dir": os.path.join(vdir, "a")})
        for tex in jobs:
            dds, h_old, txt, n = base[tex]
            built = open(os.path.join(vdir, "a", txd, tex + ".dds"), "rb").read()
            shape, res = texture_same(dds, built, h_old)
            repo_txt = os.path.join(HUD, "Fonts", tex + ".txt") if txd == "vifont" else os.path.join(HUD, "Layout", "font_hud.txt")
            nold, changed = same_old_lines(repo_txt, txt, "cap " if txd == "vifont" else "@size\t")
            good = all(r[2] for r in res) and not changed
            ok &= good
            report.append("%s/%s  built %dx%d %s, %d mip levels; %d glyphs added" % (txd, tex, shape[0], shape[1], shape[3], shape[2], n))
            for k, size, same in res:
                report.append("  level %d: old rows (%d bytes) %s" % (k, size, "identical" if same else "DIFFERENT"))
            report.append("  .txt: %d old lines, %d changed (besides the size header)%s" % (nold, len(changed), "" if not changed else ": " + "; ".join(changed[:5])))
            sheets.append((txd, tex, built, txt, decode_level(dds, 0), h_old))
        report.append("")
    report.append("RESULT: " + ("old glyphs identical (texels at every level, metric lines)" if ok else "DIFFERENCES FOUND"))
    open(os.path.join(out, "proof.txt"), "w", encoding="utf-8", newline="\n").write("\n".join(report) + "\n")
    print("\n".join(report))
    english_check(sheets, out)
    shutil.rmtree(os.path.join(work, "inner"), ignore_errors=True)
    if not ok:
        sys.exit(1)


# ---- English before / after, drawn as GTA6Hud draws, and a sample sheet --------------------------------------------

ENGLISH = ["MICHAEL  FRANKLIN  TREVOR", "Stash the bag  $12,345", "Vinewood Hills, Los Santos", "0123456789 ?!&%@#()",
           "Press E to enter the vehicle.", "WEAPONS  ITEMS  POLICE IN 2:30"]
SAMPLES = ["Español: ¿Dónde está la señal? Año", "Français: Œuvre, garçon, élève, « où »", "Deutsch: Größe, Übermäßig, Straße",
           "Polski: Zażółć gęślą jaźń ŁÓDŹ", "Русский: Съешь же ещё этих мягких булок", "Português: Ação, Não, Coração"]


def kit_metrics(txt):
    g, size = {}, None
    for l in open(txt, encoding="utf-8").read().splitlines():
        p = l.split("\t")
        if p[0] == "@size":
            size = (float(p[1]), float(p[2]))
        elif len(p) >= 9 and p[0][0] not in "#@":
            g[(p[0], int(p[1]))] = [float(v) for v in p[2:9]]
    return g, size


def sprite_metrics(txt):
    g, size = {}, None
    for l in open(txt, encoding="utf-8").read().splitlines():
        p = l.split()
        if p and p[0] == "cap":
            size = (float(p[5]), float(p[6]))
        elif len(p) >= 8:
            g[int(p[0])] = [float(v) for v in p[1:8]]
    return g, size


def draw_run(atlas, glyph, s, px):
    """Each glyph's texels by its UV (x / atlas size, as GTA6Hud passes them), at 64 px per em, pen by advance."""
    img = Image.new("RGBA", (max(8, 60 * len(s)), 120), (0, 0, 0, 0))
    pen, base = 8.0, 84
    W, H = atlas.size
    for ch in s:
        gg = glyph(ch)
        if gg is None:
            pen += 20
            continue
        x, y, w, h, ox, oy, adv = gg
        u0, v0, u1, v1 = x / W, y / H, (x + w) / W, (y + h) / H     # what the game is given
        box = (round(u0 * W), round(v0 * H), round(u1 * W), round(v1 * H))
        if w > 0 and h > 0:
            img.alpha_composite(atlas.crop(box), (round(pen + ox), round(base + oy)))
        pen += adv
    return img.crop(img.getbbox() or (0, 0, 8, 8))


def english_check(sheets, out):
    lines, diffs = [], 0
    rows = []
    for txd, tex, built, txt, before, h_old in sheets:
        after = decode_level(built, 0)
        if txd == "vifont":
            gb, _ = sprite_metrics(os.path.join(HUD, "Fonts", tex + ".txt"))
            ga, _ = sprite_metrics(txt)
            faces = [(tex, lambda ch, g=gb: g.get(ord(ch)), lambda ch, g=ga: g.get(ord(ch)), lambda ch, g=ga: g.get(ord(ch)))]
        else:
            gb, _ = kit_metrics(os.path.join(HUD, "Layout", "font_hud.txt"))
            ga, _ = kit_metrics(txt)
            faces = [("hud_font " + f, lambda ch, g=gb, f=f: g.get((f, ord(ch)), g.get((f, 63))),
                      lambda ch, g=ga, f=f: g.get((f, ord(ch)), g.get((f, 63))),
                      lambda ch, g=ga, f=f: g.get((f, ord(ch)))) for f in "RMBC"]
        for label, fb, fa, fs in faces:
            for s in ENGLISH:
                b = np.asarray(draw_run(before, fb, s, 64)).astype(int)
                c = np.asarray(draw_run(after, fa, s, 64)).astype(int)
                d = int(np.abs(b - c).max()) if b.shape == c.shape else -1
                diffs += d != 0
                lines.append("%-14s %-34s %s" % (label, s, "diff 0" if d == 0 else "DIFFERENT (%d)" % d))
            for s in SAMPLES:
                rows.append((label, draw_run(after, fs, s, 64)))
    lines.append("English strings differing: %d" % diffs)
    open(os.path.join(out, "proof.txt"), "a", encoding="utf-8", newline="\n").write("\nEnglish before / after (level 0, drawn by UV):\n" + "\n".join(lines) + "\n")
    print("\n".join(lines[-1:]))
    width = max(r[1].width for r in rows) + 180
    sheet = Image.new("RGBA", (width, sum(r[1].height + 6 for r in rows)), (38, 38, 46, 255))
    d = ImageDraw.Draw(sheet)
    y = 0
    for label, img in rows:
        d.text((6, y + img.height // 3), label, fill=(255, 220, 0, 255))
        sheet.alpha_composite(img, (170, y + 3))
        y += img.height + 6
    sheet.save(os.path.join(out, "sheet.png"))


if __name__ == "__main__":
    main()
