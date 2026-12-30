"""Jason's pictures: his model (jdfinal.ydd/.ytd/.ymt, 4 files) made ready for plan.py / render_blender.py.

    python jason.py <folder with jdfinal.ydd, .ytd, .ymt> <name, e.g. jasonA> <assets> <tex> <jobs out>

Jason is someone else's model, not in the release; the Jason kit's README sends players to two versions (jdfinal and
Jason Duval Extended Look), with different clothes. GTA6Hud lists his pieces from the model itself (ViPieces: every
drawable and texture of components 3, 4, 6 in the clothes stores, 2 and 1 at the barber), so the pictures are named
after what the model has:
    dict     vist_j<hash>, <hash> = joaat("<n1>.<n2>.<n3>.<n4>.<n6>") as x8, n<c> = his number of drawables of
             component c (GET_NUMBER_OF_PED_DRAWABLE_VARIATIONS): each version has its own dictionary
    texture  c<comp>_<drawable>_<texture>
His drawables sit in one .ydd under hashed names (joaat("uppr_000_u")); each is written out as a .ydd of its own,
<assets>/<name>/<comp>_<ddd>_<u|r>.ydd, and every texture of his .ytd as <tex>/<name>/<texture>.png.
"""
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import xml.etree.ElementTree as ET

from PIL import Image

CW = os.path.expanduser(r"~\.claude\codewalker-mcp\bin\cwtool.exe")
COMP = ["head", "berd", "hair", "uppr", "lowr", "hand", "feet", "teef", "accs", "task", "decl", "jbib"]
LISTED = [3, 4, 6, 2, 1]          # ViPieces: TOP, LEGS, SHOES, HAIR (hair and beard)
SIG = [1, 2, 3, 4, 6]


def joaat(s):
    h = 0
    for c in s.lower().encode():
        h = (h + c) & 0xFFFFFFFF
        h = (h + (h << 10)) & 0xFFFFFFFF
        h ^= h >> 6
    h = (h + (h << 3)) & 0xFFFFFFFF
    h ^= h >> 11
    return (h + (h << 15)) & 0xFFFFFFFF


def cw(**req):
    r = subprocess.run([CW], input=json.dumps(req), capture_output=True, text=True)
    out = json.loads(r.stdout)
    if not out.get("ok"):
        raise SystemExit(f"cwtool {req.get('cmd')}: {out.get('error')}")
    return out


def counts(ymt_xml):
    """Drawables per component and textures per drawable, from the .ymt."""
    r = ET.parse(ymt_xml).getroot()
    avail = [int(x) for x in r.find("availComp").text.split()]
    comps = r.find("aComponentData3").findall("Item")
    out = {}
    for c, i in enumerate(avail):
        if i != 255:
            out[c] = [len(d.find("aTexData").findall("Item")) for d in comps[i].find("aDrawblData3").findall("Item")]
    return out


def main():
    src, name, assets, tex, jobs_out = sys.argv[1:6]
    src, assets, tex = os.path.abspath(src), os.path.abspath(assets), os.path.abspath(tex)
    work = tempfile.mkdtemp(prefix="jason_")
    try:
        for ext in ("ymt", "ydd", "ytd"):
            cw(cmd="toxml", **{"in": os.path.join(src, "jdfinal." + ext), "out": os.path.join(work, "jdfinal.%s.xml" % ext),
                               "asset_dir": os.path.join(work, ext)})
        info = counts(os.path.join(work, "jdfinal.ymt.xml"))
        sig = ".".join(str(len(info.get(c, []))) for c in SIG)
        dict_ = "vist_j%08x" % joaat(sig)
        print(name, "drawables", {COMP[c]: v for c, v in info.items()}, "signature", sig, "->", dict_)

        # one .ydd per drawable
        x = open(os.path.join(work, "jdfinal.ydd.xml"), encoding="utf-8").read()
        items = re.findall(r"^ <Item>\n.*?^ </Item>\n", x, re.M | re.S)
        by_hash = {}
        for it in items:     # CodeWalker writes the names it knows, hash_XXXXXXXX the others
            nm = re.search(r"<Name>([^<]*)</Name>", it).group(1)
            by_hash[int(nm[5:], 16) if re.fullmatch(r"hash_[0-9A-F]{8}", nm) else joaat(nm)] = it
        os.makedirs(os.path.join(assets, name), exist_ok=True)
        lines = []
        for c in LISTED:
            for d, ntex in enumerate(info.get(c, [])):
                for suf in ("u", "r"):
                    it = by_hash.get(joaat("%s_%03d_%s" % (COMP[c], d, suf)))
                    if it:
                        break
                if not it:
                    print("  no model for", COMP[c], d)
                    continue
                stem = "%s_%03d_%s" % (COMP[c], d, suf)
                xml = os.path.join(work, stem + ".ydd.xml")
                open(xml, "w", encoding="utf-8").write('<?xml version="1.0" encoding="UTF-8"?>\n<DrawableDictionary>\n' + it + "</DrawableDictionary>\n")
                cw(cmd="tobin", **{"in": xml, "out": os.path.join(assets, name, stem + ".ydd"),
                                   "asset_dir": os.path.join(work, "ydd", "jdfinal")})
                for t in range(ntex):
                    lines.append("%s|c%d_%d_%d|%s|c%d|%d|-1|%d|%d" % (dict_, c, d, t, name, c, c, d, t))
        # every texture as PNG
        os.makedirs(os.path.join(tex, name), exist_ok=True)
        n = 0
        for dp, _, fs in os.walk(os.path.join(work, "ytd")):
            for f in fs:
                if f.lower().endswith(".dds"):
                    try:
                        Image.open(os.path.join(dp, f)).convert("RGBA").save(os.path.join(tex, name, f[:-4] + ".png"))
                        n += 1
                    except Exception as e:
                        print("  texture", f, e)
        with open(jobs_out, "a", encoding="utf-8", newline="\n") as fh:
            fh.write("\n".join(lines) + "\n")
        print(name, len(lines), "pictures,", n, "textures")
    finally:
        shutil.rmtree(work, ignore_errors=True)


if __name__ == "__main__":
    main()
