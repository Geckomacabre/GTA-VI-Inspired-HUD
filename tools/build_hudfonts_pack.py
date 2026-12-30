"""Rebuild the vihudfonts pack (Legacy or Enhanced) with the repo's art, into the repo's build folder only.

    python tools/build_hudfonts_pack.py --base <Legacy vihudfonts dlc.rpf> [--out build/hudfonts]

What it does, all of it under --out (default build/hudfonts, which git ignores):
  1. tools/build_txd.py writes every Art/manifest_<group>.txt as CodeWalker XML (vix_<group>.ytd.xml + .dds).
  2. CodeWalker (cwtool.exe; CWTOOL, or ~/.claude/codewalker-mcp/bin) turns each into a .ytd (tobin).
  3. The base pack's inner archive (x64/models/cdimages/vihudfonts.rpf) is taken out, every vix_ dictionary goes
     in (one already there is replaced), any listed in LOCAL_ONLY (none now) are taken out, and the archive goes back
     into a copy of the pack:
     <out>/legacy/vihudfonts/dlc.rpf. Not in one step: cwtool's rpf_add given a path through the inner archive
     makes a folder of that name beside it, and GTA then doesn't load the pack (tools/storythumbs/addto.py).

Temporary files go to <out>/tmp (TMP and TEMP point there while it runs): nothing is written outside --out. The
base pack is only read. Nothing is installed anywhere.

Enhanced: build Legacy first, convert its <out>/ytd to gen9 (the vmod tool's ytd_to_gen9, or CodeWalker), then
    python tools/build_hudfonts_pack.py --edition enhanced --base <Enhanced vihudfonts dlc.rpf> --ytd <gen9 folder>
Either edition takes --extra <.ytd ...> for dictionaries made elsewhere (the night map, vix_mapnight).
The binoculars picture is in the vihud pack's vihud_equipment, not this pack: tools/build_vihud_equipment.py.
"""
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CW = os.environ.get("CWTOOL") or os.path.expanduser(r"~\.claude\codewalker-mcp\bin\cwtool.exe")
INNER = "x64/models/cdimages/vihudfonts.rpf"
# Dictionaries never shipped: none now. vix_temperament (the criminal profile faces) was local only until the author
# said they drew them (2026-11-29, tools/render/temperament_art.py); it's built and shipped like the rest.
LOCAL_ONLY = ()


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
    return sorted(e["path"].replace("\\", "/").split("/")[-1] for e in cw(cmd="rpf_list", rpf=rpf)["entries"])


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--base", required=True, help="the Legacy vihudfonts dlc.rpf to start from (only read)")
    ap.add_argument("--out", default=os.path.join(ROOT, "build", "hudfonts"))
    ap.add_argument("--edition", choices=("legacy", "enhanced"), default="legacy")
    ap.add_argument("--ytd", help="use the .ytd files in this folder instead of building them (Enhanced: the gen9 ones)")
    ap.add_argument("--extra", nargs="*", default=[], help="more .ytd files to add (e.g. the night map's)")
    ap.add_argument("--only", nargs="*", help="build only these groups (the rest of the base pack's stay as they are)")
    a = ap.parse_args()
    base = os.path.abspath(a.base)
    out = os.path.abspath(a.out)
    if not out.startswith(os.path.join(ROOT, "build") + os.sep):
        sys.exit("--out must be inside the repo's build folder")
    tmp, txd, inner = (os.path.join(out, d) for d in ("tmp", "txd", "inner_" + a.edition))
    ytd = os.path.abspath(a.ytd) if a.ytd else os.path.join(out, "ytd")
    for d in (tmp, inner) + (() if a.ytd else (txd, ytd)):
        shutil.rmtree(d, ignore_errors=True)
        os.makedirs(d)
    env = dict(os.environ, TMP=tmp, TEMP=tmp, TMPDIR=tmp)

    # 1-2: the vix_ dictionaries
    if not a.ytd:
        r = subprocess.run([sys.executable, os.path.join(ROOT, "tools", "build_txd.py"), "--out", txd]
                           + (["--only"] + a.only if a.only else []), env=env, cwd=ROOT)
        if r.returncode:
            sys.exit("build_txd.py failed")
        for f in sorted(os.listdir(txd)):
            if f.endswith(".ytd.xml"):
                group = f[:-len(".ytd.xml")]
                cw(cmd="tobin", **{"in": os.path.join(txd, f), "out": os.path.join(ytd, group + ".ytd"),
                                   "asset_dir": os.path.join(txd, group)})
    made = sorted(f for f in os.listdir(ytd) if f.endswith(".ytd"))
    extra = [os.path.abspath(x) for x in a.extra]
    print(len(made), "dictionaries:", " ".join(made))

    # 3: into the inner archive, then into a copy of the pack
    cw(cmd="rpf_extract", rpf=base, entry=INNER, out_dir=inner)
    arcs = [os.path.join(dp, f) for dp, _, fs in os.walk(inner) for f in fs if f == "vihudfonts.rpf"]
    if len(arcs) != 1:
        sys.exit("couldn't take out " + INNER)
    arc = arcs[0]
    before = names(arc)
    for f in LOCAL_ONLY:
        if f in before:
            cw(cmd="rpf_delete", rpf=arc, entry=f)
            print("taken out (local only):", f)
    cw(cmd="rpf_add", rpf=arc, files=[{"src": os.path.join(ytd, f), "dest": f} for f in made]
       + [{"src": x, "dest": os.path.basename(x)} for x in extra])
    after = names(arc)
    dst = os.path.join(out, a.edition, "vihudfonts", "dlc.rpf")
    os.makedirs(os.path.dirname(dst), exist_ok=True)
    shutil.copyfile(base, dst)
    outer_before = [n for n in names(dst)]
    cw(cmd="rpf_add", rpf=dst, files=[{"src": arc, "dest": INNER}])
    outer_after = names(dst)
    added = sorted(set(after) - set(before))
    print("inner archive: %d entries before, %d after; new: %s" % (len(before), len(after), " ".join(added) or "none"))
    if len(set(outer_after) - set(after)) != len(set(outer_before) - set(before)):
        sys.exit("the outer archive changed shape: don't use " + dst)
    shutil.rmtree(tmp, ignore_errors=True)
    h = hashlib.sha256(open(dst, "rb").read()).hexdigest()[:8]
    print("pack:", dst, "sha256", h)


if __name__ == "__main__":
    main()
