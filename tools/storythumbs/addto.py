"""Put texture dictionaries into a pack's inner archive, with CodeWalker (cwtool.exe, ~/.claude/codewalker-mcp).

    python addto.py <dlc.rpf> <inner archive path> <out dlc.rpf> <.ytd files or folders of them>

    python addto.py vihudfonts\\dlc.rpf x64/models/cdimages/vihudfonts.rpf out\\vihudfonts\\dlc.rpf build\\storythumbs\\legacy
    python addto.py jasonped\\dlc.rpf x64/models/cdimages/jasonped.rpf out\\jasonped\\dlc.rpf build\\storythumbs\\jason_legacy

The inner archive is taken out, the dictionaries are added to it (one already there is replaced), and it goes back in
place of the old one, in a copy of the pack. Not in one step: cwtool's rpf_add given a path through the inner
archive makes a folder of that name in the outer one, beside the archive, and GTA then doesn't load the pack.
The packs must be unencrypted (the HUD's are). The entry counts before and after are printed to check.
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile

CW = os.path.expanduser(r"~\.claude\codewalker-mcp\bin\cwtool.exe")


def cw(**req):
    r = json.loads(subprocess.run([CW], input=json.dumps(req), capture_output=True, text=True).stdout)
    if not r.get("ok"):
        sys.exit("cwtool %s: %s" % (req["cmd"], r.get("error")))
    return r


def entries(rpf):
    return [(e["path"].replace("\\", "/"), e["kind"]) for e in cw(cmd="rpf_list", rpf=rpf)["entries"]]


def main():
    src, inner, out = os.path.abspath(sys.argv[1]), sys.argv[2].replace("\\", "/").strip("/"), os.path.abspath(sys.argv[3])
    files = []
    for s in sys.argv[4:]:
        if os.path.isdir(s):
            files += [os.path.join(s, f) for f in sorted(os.listdir(s)) if f.endswith(".ytd")]
        else:
            files.append(s)
    before = entries(src)
    tmp = tempfile.mkdtemp(prefix="addto_")
    try:
        cw(cmd="rpf_extract", rpf=src, entry=inner, out_dir=tmp)
        got = [os.path.join(dp, f) for dp, _, fs in os.walk(tmp) for f in fs if f == os.path.basename(inner)]
        if len(got) != 1:
            sys.exit("couldn't take out " + inner)
        arc = got[0]
        cw(cmd="rpf_add", rpf=arc, files=[{"src": os.path.abspath(f), "dest": os.path.basename(f)} for f in files])
        os.makedirs(os.path.dirname(out), exist_ok=True)
        if out != src:
            shutil.copyfile(src, out)
        cw(cmd="rpf_add", rpf=out, files=[{"src": arc, "dest": inner}])
        after = entries(out)
        inner_n = len(entries(arc))
    finally:
        shutil.rmtree(tmp, ignore_errors=True)
    outer_b = [p for p, k in before if "/" + os.path.basename(inner) + "/" not in p]
    outer_a = [p for p, k in after if "/" + os.path.basename(inner) + "/" not in p]
    print("%d dictionaries into %s (now %d entries); outer archive %d entries before, %d after"
          % (len(files), inner, inner_n, len(outer_b), len(outer_a)))
    if len(outer_b) != len(outer_a):
        sys.exit("the outer archive changed shape: don't use " + out)


if __name__ == "__main__":
    main()
