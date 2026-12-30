"""Add Latin-1, Latin Extended-A, Cyrillic and a little punctuation to ViExtras' TextKit atlases (the customsfont
faces), without moving a pixel of the letters they already have.

    python tools/render/customs_rebake.py --base <Legacy vihudfonts dlc.rpf> --vi <folder with Lenonida_customs and
        vi_radio> [--out build/fontrebake/customs]

tools/render/customs_fonts.py made the atlases: every character rendered alone in Edge with the shop's own CSS. This
renders only the characters the faces don't have yet, the same way (its page, its slots, its cell rule), and puts
them in rows added below each atlas; the old texels, at every mip level, and the old lines of customs_glyphs.txt are
kept byte for byte (only the face line's atlas height and the manifest's sizes change). Kerning: the old pairs stay;
pairs with a new character are measured as customs_fonts.py measures them (Latin with Latin, Cyrillic with Cyrillic,
either with digits and punctuation).

Each face gets only what its own font has (the display face: Bahnschrift; body: GTAArtDeco Regular; radio: Anton),
so the CSS fallback never sneaks in another font, and the display and radio faces (upper case) only their capitals:
TextKit draws lower case with the capital. A letter a face still lacks keeps TextKit's fallback to the game font.

Writes, under --out: vix_customsfont.ytd (Legacy), customsfont_*.png and customs_glyphs.txt and
manifest_customsfont.txt (what scripts/ViExtras/Art gets when it goes live), sheet.png, proof.txt.
"""
import argparse
import hashlib
import os
import re
import shutil
import sys
import tempfile
import unicodedata

import numpy as np
from PIL import Image, ImageDraw

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
sys.path.insert(0, HERE)
sys.path.insert(0, os.path.dirname(HERE))
import customs_fonts as cf  # noqa: E402
import font_rebake as fr  # noqa: E402
import build_txd  # noqa: E402

ART = os.path.join(ROOT, "scripts", "ViExtras", "Art")
GLYPHS = os.path.join(ART, "customs_glyphs.txt")
MANIFEST = os.path.join(ART, "manifest_customsfont.txt")
CMAP_OF = {"display": r"C:\Windows\Fonts\bahnschrift.ttf", "body": None, "radio": None}   # body/radio: set in main
UPPER_ONLY = {"display", "radio"}
PROBES = "AgR5?&"      # old glyphs rendered again: today's Edge against the atlas


def read_glyphs():
    raw = open(GLYPHS, encoding="utf-8", newline="").read()
    nl = "\r\n" if "\r\n" in raw else "\n"
    lines = raw.split(nl)
    if lines[-1] == "":
        lines.pop()
    faces = {}
    for i, l in enumerate(lines):
        p = l.split()
        if not p:
            continue
        if p[0] == "face":
            faces[p[1]] = {"line": i, "atlas": p[8], "outline": p[9], "w": int(p[10]), "h": int(p[11]),
                           "glyphs": {}, "kerns": set(), "last_glyph": i, "last_kern": None}
        elif p[0] == "glyph":
            f = faces[p[1]]
            f["glyphs"][int(p[2], 16)] = [float(v) for v in p[3:10]]
            f["last_glyph"] = i
        elif p[0] == "kern":
            f = faces[p[1]]
            f["kerns"].add((int(p[2], 16), int(p[3], 16)))
            f["last_kern"] = i
    return lines, nl, faces


def wanted(face, have, cmap):
    out = []
    for c in fr.ADD:
        if c in have or c not in cmap or c in fr.SPACES and face != "body":
            continue
        ch = chr(c)
        if face in UPPER_ONLY:
            up = ch.upper()
            if ch != "\u00df" and (len(up) != 1 or up != ch):
                continue           # lower case: TextKit draws it with its capital
        if unicodedata.category(ch).startswith("C"):
            continue
        out.append(c)
    return out


def group(c):
    ch = chr(c)
    if not ch.isalpha():
        return None
    return "cyr" if 0x400 <= c < 0x530 else "lat"


KERN_PAIRS = """
async ({cls, pairs, min}) => {
    const host = document.createElement('div');
    host.className = cls;
    document.body.appendChild(host);
    const mk = t => {
        const d = document.createElement('div');
        d.className = 'g';
        d.style.left = '0px';
        d.style.top = '0px';
        d.textContent = t;
        host.appendChild(d);
        return d;
    };
    const chars = [...new Set(pairs.flat())];
    const singles = chars.map(mk);
    const ds = pairs.map(([a, b]) => mk(a + b));
    host.getBoundingClientRect();
    await document.fonts.ready;
    const w = {};
    chars.forEach((c, i) => { w[c] = singles[i].getBoundingClientRect().width; });
    const out = [];
    pairs.forEach(([a, b], i) => {
        const k = ds[i].getBoundingClientRect().width - w[a] - w[b];
        if (Math.abs(k) >= min) out.push([a, b, k]);
    });
    host.remove();
    return out;
}
"""


class Ctx:
    def __init__(self):
        self.manifest = {}


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--base", required=True)
    ap.add_argument("--vi", required=True, help="the FiveM resources folder holding Lenonida_customs and vi_radio")
    ap.add_argument("--out", default=os.path.join(ROOT, "build", "fontrebake", "customs"))
    a = ap.parse_args()
    out = os.path.abspath(a.out)
    if not out.startswith(os.path.join(ROOT, "build") + os.sep):
        sys.exit("--out must be inside the repo's build folder")
    shutil.rmtree(out, ignore_errors=True)
    work = os.path.join(out, "work")
    os.makedirs(work)
    fonts = os.path.join(a.vi, "Lenonida_customs", "html", "fonts")
    anton = os.path.join(a.vi, "vi_radio", "html", "fonts", "Anton.ttf")
    CMAP_OF["body"], CMAP_OF["radio"] = os.path.join(fonts, "GTAArtDecoRegular.ttf"), anton

    lines, nl, faces = read_glyphs()
    # the base pack's textures
    fr.cw(cmd="rpf_extract", rpf=os.path.abspath(a.base), entry=fr.INNER, out_dir=os.path.join(work, "inner"))
    arc = [os.path.join(dp, f) for dp, _, fs in os.walk(os.path.join(work, "inner")) for f in fs if f == "vihudfonts.rpf"][0]
    fr.cw(cmd="rpf_extract", rpf=arc, entry="vix_customsfont.ytd", out_dir=os.path.join(work, "in"))
    src = [os.path.join(dp, f) for dp, _, fs in os.walk(os.path.join(work, "in")) for f in fs if f == "vix_customsfont.ytd"][0]
    xml_path = os.path.join(work, "x", "vix_customsfont.ytd.xml")
    fr.cw(cmd="toxml", **{"in": src, "out": xml_path, "asset_dir": os.path.join(work, "x", "a")})
    assets = os.path.join(work, "x", "a", "vix_customsfont")
    xml = open(xml_path, encoding="utf-8").read()

    from playwright.sync_api import sync_playwright
    new_lines, new_kerns, heights, report, sheets = {}, {}, {}, [], []
    with sync_playwright() as p, tempfile.TemporaryDirectory() as tmp:
        browser = p.chromium.launch(channel="msedge")
        html = os.path.join(tmp, "customs_fonts.html")
        open(html, "w", encoding="utf-8").write(cf.page_html(fonts, anton))
        for name, cls, _, outline in cf.FACES:
            f = faces[name]
            add = wanted(name, set(f["glyphs"]), fr.cmap(CMAP_OF[name]))
            chars = "".join(chr(c) for c in add) + PROBES
            saved_kern = cf.KERN
            cf.KERN = "async () => []"            # measured below, only for pairs with a new character
            try:
                r = cf.render_face(browser, Ctx(), html, name, cls, chars, outline, tmp)
            finally:
                cf.KERN = saved_kern
            mini = {layer: Image.open(os.path.join(tmp, nm + ".png")).convert("RGBA")
                    for layer, nm in (("plain", r["atlas"]), ("outline", r["outline"])) if nm != "-"}
            # today's Edge against the atlas, on old glyphs
            old_png = {layer: Image.open(os.path.join(ART, (f["atlas"] if layer == "plain" else f["outline"]) + ".png")).convert("RGBA")
                       for layer in mini}
            drift = 0
            for c, adv, x, y, w, h, ox, oy in r["glyphs"][len(add):]:
                og = f["glyphs"].get(ord(c))
                if og is None or w == 0:
                    continue
                oadv, gx, gy, gw, gh, gox, goy = og
                if (w, h, round(ox, 3), round(oy, 3)) != (int(gw), int(gh), round(gox, 3), round(goy, 3)) or abs(adv - oadv) > 1e-3:
                    drift = max(drift, 999)
                    continue
                for layer in mini:
                    A = np.asarray(mini[layer].crop((x, y, x + w, y + h))).astype(int)
                    B = np.asarray(old_png[layer].crop((int(gx), int(gy), int(gx + gw), int(gy + gh)))).astype(int)
                    drift = max(drift, int(np.abs(A[..., 3] - B[..., 3]).max()))
            report.append("customsfont %s: Edge today vs the atlas on %s: %s" % (
                name, PROBES, "same cells and pixels" if drift == 0 else ("max alpha difference %d" % drift if drift < 999 else "CELL OR ADVANCE DIFFERS")))
            # the new glyphs into rows below the old atlas
            cells, pieces = {}, {}
            for c, adv, x, y, w, h, ox, oy in r["glyphs"][:len(add)]:
                pieces[ord(c)] = (adv, x, y, w, h, ox, oy)
                if w:
                    cells[ord(c)] = (w, h)
            pos, bottom = fr.shelf(cells, f["w"], f["h"], cf.GAP)
            h_new = f["h"] + max(64, (bottom - f["h"] + 63) // 64 * 64)
            heights[name] = h_new
            gl = []
            regions = {layer: Image.new("RGBA", (f["w"], h_new - f["h"]), (0, 0, 0, 0)) for layer in mini}
            for c in add:
                adv, x, y, w, h, ox, oy = pieces[c]
                if not w:
                    gl.append("glyph %s %04X %.4f 0 0 0 0 0.000 0.000" % (name, c, adv))
                    continue
                nx, ny = pos[c]
                for layer, img in mini.items():
                    regions[layer].paste(img.crop((x, y, x + w, y + h)), (nx, ny - f["h"]))
                gl.append("glyph %s %04X %.4f %d %d %d %d %.3f %.3f" % (name, c, adv, nx, ny, w, h, ox, oy))
            new_lines[name] = gl
            # kerning: pairs with a new character, script with script
            page = browser.new_page(viewport={"width": 800, "height": 600}, device_scale_factor=1)
            page.goto("file:///" + html.replace("\\", "/"))
            page.wait_for_load_state("load")
            page.evaluate("() => Promise.all([document.fonts.load(\"700 64px CustomsDisplay\"), document.fonts.load(\"400 64px GTAArtDeco\"), document.fonts.load(\"400 64px Anton\")])")
            allc = sorted(set(f["glyphs"]) | set(add))
            if name in UPPER_ONLY:
                allc = [c for c in allc if not ("a" <= chr(c) <= "z")]
            newset = set(add)
            pairs = [(chr(x), chr(y)) for x in allc for y in allc
                     if (x in newset or y in newset) and (group(x) is None or group(y) is None or group(x) == group(y))
                     and not chr(x).isspace() and not chr(y).isspace()]
            kerns = []
            for i in range(0, len(pairs), 4000):
                kerns += page.evaluate(KERN_PAIRS, {"cls": cls, "pairs": pairs[i:i + 4000], "min": cf.KERN_MIN})
            page.close()
            new_kerns[name] = ["kern %s %04X %04X %.4f" % (name, ord(x), ord(y), k)
                               for x, y, k in sorted(kerns, key=lambda t: (ord(t[0]), ord(t[1])))]
            report.append("customsfont %s: %d glyphs added, atlas %dx%d -> %dx%d, %d pairs measured, %d kerning pairs added"
                          % (name, len(add), f["w"], f["h"], f["w"], h_new, len(pairs), len(new_kerns[name])))
            # the textures (spliced) and the full pictures for the repo
            for layer in mini:
                tex = f["atlas"] if layer == "plain" else f["outline"]
                dds = open(os.path.join(assets, tex + ".dds"), "rb").read()
                # bled as build_txd.py bleeds the whole picture: clear pixels take the nearest ink's colour
                built = fr.grow(dds, h_new, build_txd.bleed(regions[layer]))
                open(os.path.join(assets, tex + ".dds"), "wb").write(built)
                xml = fr.set_height(xml, tex, h_new)
                full = Image.new("RGBA", (f["w"], h_new), (0, 0, 0, 0))
                full.paste(old_png[layer], (0, 0))
                full.paste(regions[layer], (0, f["h"]))
                full.save(os.path.join(out, tex + ".png"))
                sheets.append((name, layer, tex, dds, f["h"]))
        browser.close()

    open(xml_path, "w", encoding="utf-8", newline="\n").write(xml)
    fr.cw(cmd="tobin", **{"in": xml_path, "out": os.path.join(out, "vix_customsfont.ytd"), "asset_dir": assets})

    # customs_glyphs.txt: old lines as they are, the face lines' height, new glyphs after the face's glyphs, new kerns
    # after its kerns
    after = {}
    for name, f in faces.items():
        after.setdefault(f["last_glyph"], []).extend(new_lines[name])
        after.setdefault(f["last_kern"] if f["last_kern"] is not None else f["last_glyph"], []).extend(new_kerns[name])
    outl = []
    for i, l in enumerate(lines):
        p = l.split()
        if p and p[0] == "face" and p[1] in heights:
            p[11] = str(heights[p[1]])
            l = " ".join(p)
        outl.append(l)
        outl += after.get(i, [])
    open(os.path.join(out, "customs_glyphs.txt"), "w", encoding="utf-8", newline="").write(nl.join(outl) + nl)
    man = []
    for l in open(MANIFEST, encoding="utf-8").read().splitlines():
        p = l.split()
        if p and not l.startswith("#"):
            face = p[0].replace("customsfont_", "").replace("_outline", "")
            if face in heights:
                p[2] = p[6] = "%.2f" % heights[face]
                l = " ".join(p)
        man.append(l)
    open(os.path.join(out, "manifest_customsfont.txt"), "w", encoding="utf-8", newline="\n").write("\n".join(man) + "\n")

    # proof, on the built dictionary
    vdir = os.path.join(work, "verify")
    fr.cw(cmd="toxml", **{"in": os.path.join(out, "vix_customsfont.ytd"), "out": os.path.join(vdir, "v.ytd.xml"),
                          "asset_dir": os.path.join(vdir, "a")})
    ok = True
    for name, layer, tex, dds, h_old in sheets:
        built = open([os.path.join(dp, x) for dp, _, fs in os.walk(os.path.join(vdir, "a")) for x in fs
                      if x == tex + ".dds"][0], "rb").read()
        shape, res = fr.texture_same(dds, built, h_old)
        ok &= all(s for _, _, s in res)
        report.append("%s  built %dx%d %s, %d levels: old rows %s" % (tex, shape[0], shape[1], shape[3], shape[2],
                      ", ".join("L%d %s" % (k, "identical" if s else "DIFFERENT") for k, _, s in res)))
        # the old picture's pixels in the new PNG
        a0 = np.asarray(Image.open(os.path.join(ART, tex + ".png")).convert("RGBA"))
        b0 = np.asarray(Image.open(os.path.join(out, tex + ".png")).convert("RGBA"))[:a0.shape[0]]
        same_png = a0.shape == b0.shape and (a0 == b0).all()
        ok &= same_png
        report.append("  %s.png: old rows %s" % (tex, "identical" if same_png else "DIFFERENT"))
    newtxt = set(open(os.path.join(out, "customs_glyphs.txt"), encoding="utf-8", newline="").read().split(nl))
    changed = [l for l in lines if l not in newtxt and not l.startswith("face ")]
    ok &= not changed
    report.append("customs_glyphs.txt: %d old lines, %d changed besides the 3 face lines" % (len(lines), len(changed)))
    report.append("RESULT: " + ("old glyphs identical" if ok else "DIFFERENCES FOUND"))
    report.insert(0, "customs_rebake proof\nbase pack: %s (sha256 %s)\n" % (a.base, hashlib.sha256(open(a.base, "rb").read()).hexdigest()[:8]))
    open(os.path.join(out, "proof.txt"), "w", encoding="utf-8", newline="\n").write("\n".join(report) + "\n")
    print("\n".join(report))
    sheet(out)
    shutil.rmtree(os.path.join(work, "inner"), ignore_errors=True)
    if not ok:
        sys.exit(1)


def sheet(out):
    """The sample lines drawn from the new atlases and metrics, as TextKit lays them out (no kerning)."""
    rows = []
    g = {}
    for l in open(os.path.join(out, "customs_glyphs.txt"), encoding="utf-8").read().splitlines():
        p = l.split()
        if p and p[0] == "glyph":
            g[(p[1], int(p[2], 16))] = [float(v) for v in p[3:10]]
    for name, _, _, _ in cf.FACES:
        atlas = Image.open(os.path.join(out, "customsfont_%s.png" % name))
        for s in fr.SAMPLES:
            if name in UPPER_ONLY:
                s = s.upper().replace("SS", "SS")
            img = Image.new("RGBA", (60 * len(s), 120), (0, 0, 0, 0))
            pen = 8.0
            for ch in s:
                gg = g.get((name, ord(ch))) or g.get((name, ord(ch.upper()))) or g.get((name, 63))
                adv, x, y, w, h, ox, oy = gg
                if w:
                    img.alpha_composite(atlas.crop((int(x), int(y), int(x + w), int(y + h))), (round(pen + ox), round(84 - oy)))
                pen += adv
            rows.append((name, img.crop(img.getbbox() or (0, 0, 8, 8))))
    W = max(r[1].width for r in rows) + 120
    sh = Image.new("RGBA", (W, sum(r[1].height + 6 for r in rows)), (38, 38, 46, 255))
    d = ImageDraw.Draw(sh)
    y = 0
    for label, img in rows:
        d.text((6, y + img.height // 3), label, fill=(255, 220, 0, 255))
        sh.alpha_composite(img, (110, y + 3))
        y += img.height + 6
    sh.save(os.path.join(out, "sheet.png"))


if __name__ == "__main__":
    main()
