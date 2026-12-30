"""Diffuse textures out of the extracted .ytd files, as PNG, with CodeWalker (cwtool.exe, ~/.claude/codewalker-mcp).

    python ytd2png.py <folder of .ytd, searched recursively> <out folder> [--only <substring>]

<out>/<ped folder>/<ytd name>.png, the dictionary's first texture (each *_diff_* .ytd holds one).
"""
import json
import os
import shutil
import subprocess
import sys
import tempfile
from concurrent.futures import ThreadPoolExecutor

from PIL import Image

CW = os.path.expanduser(r"~\.claude\codewalker-mcp\bin\cwtool.exe")


def load_dds(path):
    try:
        return Image.open(path).convert("RGBA")
    except NotImplementedError:
        # 8-bit one-channel DDS (alpha or luminance only): PIL doesn't read these
        import struct
        b = open(path, "rb").read()
        h, w = struct.unpack("<II", b[12:20])
        g = Image.frombytes("L", (w, h), b[128:128 + w * h])
        return Image.merge("RGBA", (g, g, g, Image.new("L", (w, h), 255)))


def one(src, dst):
    if os.path.exists(dst):
        return True
    tmp = tempfile.mkdtemp(prefix="ytd2png_")
    try:
        xml = os.path.join(tmp, "t.ytd.xml")
        r = subprocess.run([CW], input=json.dumps({"cmd": "toxml", "in": src, "out": xml, "asset_dir": tmp}),
                           capture_output=True, text=True)
        dds = [os.path.join(dp, f) for dp, _, fs in os.walk(tmp) for f in fs if f.lower().endswith(".dds")]
        if not dds:
            print("no texture:", src, r.stdout[-300:])
            return False
        os.makedirs(os.path.dirname(dst), exist_ok=True)
        load_dds(dds[0]).save(dst)
        return True
    finally:
        shutil.rmtree(tmp, ignore_errors=True)


def main():
    src, out = sys.argv[1], sys.argv[2]
    only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else ""
    work = []
    for dp, _, fs in os.walk(src):
        for f in fs:
            if f.endswith(".ytd") and "_diff_" in f and only in f:
                work.append((os.path.join(dp, f), os.path.join(out, os.path.basename(dp), f[:-4] + ".png")))
    with ThreadPoolExecutor(8) as ex:
        ok = sum(ex.map(lambda w: one(*w), work))
    print(ok, "of", len(work))


if __name__ == "__main__":
    main()
