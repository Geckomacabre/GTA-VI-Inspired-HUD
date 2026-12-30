"""Split the Slim Jim and Poo Bag weapons out of the vihudanims pack into their own pack, vihudweapons.

    python tools/build_weapons_pack.py --anims <vihudanims dlc.rpf of the edition> --edition legacy|enhanced [--out build/weapons/out]

Why: a player's game crashed while loading with the weapons' metas in vihudanims' startup changeset, and the
anims, props and the rest of the HUD went down with it. In their own pack a crash there is cured by taking one
line out of dlclist.xml (or the folder), and the HUD, the animations and the props keep working.

What it does (all under --out, which must be inside the repo's build folder; --anims is only read):
  vihudweapons/dlc.rpf   tools/vihudweapons/ (content.xml, setup2.xml order 103, the six metas, dlctext.meta,
                         americandlc.rpf with WT_SLIMJIM / WT_POOBAG) + x64/models/cdimages/vihudweapons.rpf with the
                         weapon models and the poo bag's particle asset taken out of the anims pack's clip archive
  vihudanims/dlc.rpf     what stays: the clip archive without those files, setup2.xml order 102, a content.xml
                         that only lists the archive and the three props
The resources are copied as they are (the Enhanced edition's are already gen9 in its --anims pack).
"""
import argparse
import json
import os
import shutil
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CW = os.environ.get("CWTOOL") or os.path.expanduser(r"~\.claude\codewalker-mcp\bin\cwtool.exe")
SRC = os.path.join(ROOT, "tools", "vihudweapons")
CLIP = "x64/anim/ingame/clip_arthur_rdr2.rpf"
MOVED = ("w_ex_poobag.ydr", "w_ex_poobag.ytd", "w_ex_poobag_hi.ydr", "w_me_slimjim.ydr", "w_me_slimjim.ytd",
         "proj_vihud_poobag.ypt")
METAS = ("common/data/dlctext.meta", "common/data/weaponarchetypes_poobag.meta",
         "common/data/weaponarchetypes_slimjim.meta", "common/data/ai/weaponanimations_poobag.meta",
         "common/data/ai/weaponanimations_slimjim.meta", "common/data/ai/weaponpoobag.meta",
         "common/data/ai/weaponslimjim.meta")


def cw(**req):
    p = subprocess.run([CW], input=json.dumps(req), capture_output=True, text=True)
    try:
        r = json.loads(p.stdout)
    except ValueError:
        sys.exit("cwtool %s: %s %s" % (req.get("cmd"), p.stdout[:400], p.stderr[:400]))
    if not r.get("ok"):
        sys.exit("cwtool %s: %s" % (req["cmd"], r.get("error")))
    return r


def names(rpf):
    return sorted(e["name"] for e in cw(cmd="rpf_list", rpf=rpf)["entries"] if e.get("name") and "." in e["name"])


def find(folder, name):
    for dp, _, fs in os.walk(folder):
        if name in fs:
            return os.path.join(dp, name)
    sys.exit("not found: " + name)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--anims", required=True)
    ap.add_argument("--edition", required=True, choices=("legacy", "enhanced"))
    ap.add_argument("--out", default=os.path.join(ROOT, "build", "weapons", "out"))
    a = ap.parse_args()
    out = os.path.abspath(a.out)
    if not out.startswith(os.path.join(ROOT, "build") + os.sep):
        sys.exit("--out must be inside the repo's build folder")
    work = os.path.join(out, "work_" + a.edition)
    shutil.rmtree(work, ignore_errors=True)
    src, clip_all, models = (os.path.join(work, d) for d in ("src", "clip", "models"))
    for d in (src, clip_all, models):
        os.makedirs(d)

    cw(cmd="rpf_extract", rpf=os.path.abspath(a.anims), out_dir=src)
    clip = find(src, "clip_arthur_rdr2.rpf")
    setup2 = find(src, "setup2.xml")
    before = names(clip)
    cw(cmd="rpf_extract", rpf=clip, out_dir=clip_all)
    for n in MOVED:
        if n not in before:
            sys.exit(n + " isn't in the anims pack's archive")
        shutil.move(find(clip_all, n), os.path.join(models, n))

    # vihudanims: the archive without the weapon files
    keep = sorted(f for f in os.listdir(clip_all))
    dst_a = os.path.join(out, a.edition, "vihudanims", "dlc.rpf")
    dst_w = os.path.join(out, a.edition, "vihudweapons", "dlc.rpf")
    for d in (dst_a, dst_w):
        os.makedirs(os.path.dirname(d), exist_ok=True)
    clip_new = os.path.join(work, "clip_arthur_rdr2.rpf")
    cw(cmd="pack", rpf=clip_new, overwrite=True, files=[{"src": os.path.join(clip_all, f), "dest": f} for f in keep])
    cw(cmd="pack", rpf=dst_a, overwrite=True, files=[
        {"src": os.path.join(SRC, "anims_content.xml"), "dest": "content.xml"},
        {"src": setup2, "dest": "setup2.xml"},
        {"src": clip_new, "dest": CLIP}])

    # vihudweapons
    inner = os.path.join(work, "vihudweapons.rpf")
    cw(cmd="pack", rpf=inner, overwrite=True, files=[{"src": os.path.join(models, n), "dest": n} for n in MOVED])
    gxt = os.path.join(work, "americandlc.rpf")
    cw(cmd="pack", rpf=gxt, overwrite=True, files=[{"src": os.path.join(SRC, "lang", "global.gxt2"), "dest": "global.gxt2"}])
    files = [{"src": os.path.join(SRC, "content.xml"), "dest": "content.xml"},
             {"src": os.path.join(SRC, "setup2.xml"), "dest": "setup2.xml"}]
    files += [{"src": os.path.join(SRC, *m.split("/")), "dest": m} for m in METAS]
    files += [{"src": inner, "dest": "x64/models/cdimages/vihudweapons.rpf"},
              {"src": gxt, "dest": "x64/data/lang/americandlc.rpf"}]
    cw(cmd="pack", rpf=dst_w, overwrite=True, files=files)

    after = names(clip_new)
    assert sorted(set(before) - set(after)) == sorted(MOVED), "the archive lost something else"
    print("anims archive: %d -> %d entries; weapons archive: %d" % (len(before), len(after), len(names(inner))))
    for d in (dst_a, dst_w):
        print(d, os.path.getsize(d), "bytes;", len(names(d)), "entries")


if __name__ == "__main__":
    main()
