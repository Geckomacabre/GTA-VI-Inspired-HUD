"""Put the repo's newer HUD pictures into the vihud pack, into the repo's build folder only.

    python tools/build_vihud_pack.py --base <Legacy vihud dlc.rpf> [--out build/vihud]
    (Enhanced) python tools/build_vihud_pack.py --edition enhanced --base <Enhanced vihud dlc.rpf> --ytd <gen9 folder>

GTA6Hud draws its pictures from the vihud pack's dictionaries (x64/data/cdimages/vihud.rpf), looked up through
scripts/Hud/Data/hudpack.txt (relPath -> dictionary, texture). Enhanced can only draw from dictionaries; Legacy falls
back to the loose PNG. This rebuilds the dictionaries that have newer pictures in the repo:
  - every picture named in --changed (hudpack relPaths): 3.0.2's GTA VI art (tools/render/vi_artswap.py), into
    the dictionary and texture hudpack.txt gives it;
  - vihud_keys:      every Keys/key_vi_*.png not in it yet (3.0's bound-key pictures, tools/render/keys.py),
                     and hudpack.txt gets a line for each.
Each dictionary is taken out of the base pack, turned into CodeWalker XML, its textures replaced or added (DXT5 with
a half-size mip, as tools/build_txd.py writes), turned back (Legacy v13) and put into a copy of the pack:
<out>/<edition>/vihud/dlc.rpf. For Enhanced, convert <out>/legacy/ytd to gen9 (vmod ytd_to_gen9) and pass it as --ytd.
Temporary files stay under --out; the base pack is only read; nothing is installed.
"""
import argparse
import glob
import hashlib
import json
import os
import re
import shutil
import subprocess
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(ROOT, "tools"))
import build_txd  # noqa: E402

CW = os.environ.get("CWTOOL") or os.path.expanduser(r"~\.claude\codewalker-mcp\bin\cwtool.exe")
INNER = "x64/data/cdimages/vihud.rpf"
HUD = os.path.join(ROOT, "scripts", "Hud")
PACKLIST = os.path.join(HUD, "Data", "hudpack.txt")


def cw(**req):
    p = subprocess.run([CW], input=json.dumps(req), capture_output=True, text=True)
    r = json.loads(p.stdout)
    if not r.get("ok"):
        sys.exit("cwtool %s: %s" % (req["cmd"], r.get("error")))
    return r


def find(root, name):
    got = [os.path.join(dp, f) for dp, _, fs in os.walk(root) for f in fs if f == name]
    if len(got) != 1:
        sys.exit("expected one %s under %s, found %d" % (name, root, len(got)))
    return got[0]


def edits(changed=None):
    """{dictionary: [(texture, png path, hudpack relPath or None)]}: the pictures named in changed (hudpack relPaths,
    one a line: 3.0.2's GTA VI art, tools/render/vi_artswap.py), each into the dictionary hudpack.txt gives it, and
    the key pictures not in vihud_keys yet. (3.0 also put its own binoculars and blips 50 / 500 here; 3.0.2 has 2.8.2's
    binoculars back and GTA VI's blips, which come in through changed.)"""
    e = {}
    listed = open(PACKLIST, encoding="utf-8").read()
    where = {}
    for line in listed.splitlines():
        f = line.split("\t")
        if len(f) >= 3 and not line.startswith("#"):
            where[f[0].lower()] = (f[1], f[2])
    for rel in (changed or []):
        rel = rel.strip().replace("/", "\\")
        if not rel:
            continue
        if rel.lower() not in where:
            sys.exit("not in hudpack.txt: " + rel)
        txd, tex = where[rel.lower()]
        e.setdefault(txd, []).append((tex, os.path.join(HUD, rel), rel))
    keys = []
    for png in sorted(glob.glob(os.path.join(HUD, "Keys", "key_vi_*.png"))):
        rel = "Keys\\" + os.path.basename(png)
        tex = os.path.splitext(os.path.basename(png))[0]
        if ("\n" + rel + "\t") not in ("\n" + listed):
            keys.append((tex, png, rel))
    e.setdefault("vihud_keys", []).extend(k for k in keys if k[0] not in {t for t, _, _ in e.get("vihud_keys", [])})
    return e


def rebuild(arc, txd, items, work, ytd_out):
    cw(cmd="rpf_extract", rpf=arc, entry=txd + ".ytd", out_dir=os.path.join(work, txd, "in"))
    src = find(os.path.join(work, txd, "in"), txd + ".ytd")
    xml = os.path.join(work, txd, "x", txd + ".ytd.xml")
    assets = os.path.join(work, txd, "x", "a")
    cw(cmd="toxml", **{"in": src, "out": xml, "asset_dir": assets})
    assets = os.path.join(assets, txd)   # toxml writes the textures one folder down
    x = open(xml, encoding="utf-8").read()
    for tex, png, _ in items:
        img = build_txd.bleed(Image.open(png).convert("RGBA"))
        w, h = img.size
        w4, h4 = w - w % 4, h - h % 4
        if (w4, h4) != (w, h):
            img = img.crop((0, 0, w4, h4))
            w, h = w4, h4
        levels = [img]
        if w >= 8 and h >= 8 and (w // 2) % 4 == 0 and (h // 2) % 4 == 0:
            levels.append(img.resize((w // 2, h // 2), Image.LANCZOS))
        with open(os.path.join(assets, tex + ".dds"), "wb") as f:
            f.write(build_txd.dds_dxt5(levels))
        new = build_txd.item(tex, w, h, len(levels), "D3DFMT_DXT5").strip()
        m = re.search(r"<Item>\s*<Name>%s</Name>.*?</Item>" % re.escape(tex), x, re.S)
        x = x[:m.start()] + new + x[m.end():] if m else x.replace("</TextureDictionary>", " " + new + "\n</TextureDictionary>")
    open(xml, "w", encoding="utf-8", newline="\n").write(x)
    out = os.path.join(ytd_out, txd + ".ytd")
    cw(cmd="tobin", **{"in": xml, "out": out, "asset_dir": assets})
    return out


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--base", required=True)
    ap.add_argument("--edition", choices=("legacy", "enhanced"), default="legacy")
    ap.add_argument("--out", default=os.path.join(ROOT, "build", "vihud"))
    ap.add_argument("--ytd", help="Enhanced: the gen9 dictionaries to put in")
    ap.add_argument("--no-packlist", action="store_true", help="don't add the new keys to hudpack.txt")
    ap.add_argument("--changed", help="a file of hudpack relPaths (one a line) whose pictures replace the pack's")
    a = ap.parse_args()
    base, out = os.path.abspath(a.base), os.path.abspath(a.out)
    if not out.startswith(os.path.join(ROOT, "build") + os.sep):
        sys.exit("--out must be inside the repo's build folder")
    work = os.path.join(out, "work_" + a.edition)
    shutil.rmtree(work, ignore_errors=True)
    os.makedirs(work)
    cw(cmd="rpf_extract", rpf=base, entry=INNER, out_dir=os.path.join(work, "inner"))
    arc = find(os.path.join(work, "inner"), "vihud.rpf")
    e = edits(open(a.changed, encoding="utf-8").read().splitlines() if a.changed else None)
    if a.edition == "legacy":
        ytd_dir = os.path.join(out, "legacy", "ytd")
        shutil.rmtree(ytd_dir, ignore_errors=True)
        os.makedirs(ytd_dir)
        made = [rebuild(arc, txd, items, work, ytd_dir) for txd, items in e.items() if items]
        for txd, items in e.items():
            print("%s: %d textures replaced or added" % (txd, len(items)))
        if not a.no_packlist and e.get("vihud_keys"):
            raw = open(PACKLIST, "rb").read().decode("utf-8")
            nl = "\r\n" if "\r\n" in raw else "\n"
            add = "".join("%s\tvihud_keys\t%s\t%d\t%d%s" % (rel, tex, *Image.open(png).size, nl) for tex, png, rel in e["vihud_keys"])
            if not raw.endswith(nl):
                raw += nl
            open(PACKLIST, "wb").write((raw + add).encode("utf-8"))
            print("hudpack.txt: %d lines added" % len(e["vihud_keys"]))
    else:
        if not a.ytd:
            sys.exit("Enhanced needs --ytd (the gen9 conversion of <out>/legacy/ytd)")
        made = sorted(glob.glob(os.path.join(os.path.abspath(a.ytd), "*.ytd")))
    cw(cmd="rpf_add", rpf=arc, files=[{"src": f, "dest": os.path.basename(f)} for f in made])
    dst = os.path.join(out, a.edition, "vihud", "dlc.rpf")
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copyfile(base, dst)
    cw(cmd="rpf_add", rpf=dst, files=[{"src": arc, "dest": INNER}])
    shutil.rmtree(work, ignore_errors=True)
    print("pack:", dst, "sha256", hashlib.sha256(open(dst, "rb").read()).hexdigest()[:8])


if __name__ == "__main__":
    main()
