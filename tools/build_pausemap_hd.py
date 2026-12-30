"""Turn the pause map's high-detail tiles into the two texture dictionaries (C7).

    python tools/build_pausemap_hd.py <folder with h_r_c.png / hn_r_c.png> --out build/pausemap_hd

Writes <out>/vix_maphd.ytd.xml + vix_maphd/h_r_c.dds (day) and vix_maphdn (night, hn_r_c): DXT1, 4 mip levels, the
tile spec in build/c7_study/TILE_SPEC.md (2048 x 2048, opaque). Then CodeWalker turns the XML into .ytd (cwtool tobin):
<out>/legacy/vix_maphd.ytd, vix_maphdn.ytd. Enhanced needs these converted to gen9 (the vmod tool's ytd_to_gen9) and both
go into the vihudfonts pack with tools/build_hudfonts_pack.py --extra.
"""
import argparse
import io
import json
import os
import struct
import subprocess
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CW = os.environ.get("CWTOOL") or os.path.expanduser(r"~\.claude\codewalker-mcp\bin\cwtool.exe")
LEVELS = 4


def dds_dxt1(levels):
    def enc(img):
        buf = io.BytesIO()
        img.save(buf, format="DDS", pixel_format="DXT1")
        d = buf.getvalue()
        assert d[84:88] == b"DXT1", d[84:88]
        return d[:128], d[128:]
    head, first = enc(levels[0])
    hdr = bytearray(head)
    struct.pack_into("<I", hdr, 8, struct.unpack("<I", hdr[8:12])[0] | 0x20000)
    struct.pack_into("<I", hdr, 28, len(levels))
    struct.pack_into("<I", hdr, 108, struct.unpack("<I", hdr[108:112])[0] | 0x8 | 0x400000)
    return bytes(hdr) + first + b"".join(enc(l)[1] for l in levels[1:])


def item(name, w, h, mips):
    return (" <Item>\n  <Name>%s</Name>\n  <Unk32 value=\"0\" />\n  <Usage>UNKNOWN</Usage>\n  <UsageFlags>0</UsageFlags>\n"
            "  <ExtraFlags value=\"0\" />\n  <Width value=\"%d\" />\n  <Height value=\"%d\" />\n  <MipLevels value=\"%d\" />\n"
            "  <Format>D3DFMT_DXT1</Format>\n  <FileName>%s.dds</FileName>\n </Item>\n" % (name, w, h, mips, name))


def cw(**req):
    p = subprocess.run([CW], input=json.dumps(req), capture_output=True, text=True)
    r = json.loads(p.stdout)
    if not r.get("ok"):
        sys.exit("cwtool %s: %s" % (req.get("cmd"), r.get("error")))


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("tiles")
    ap.add_argument("--out", default=os.path.join(ROOT, "build", "pausemap_hd"))
    a = ap.parse_args()
    os.makedirs(os.path.join(a.out, "legacy"), exist_ok=True)
    total = 0
    for group, prefix in (("vix_maphd", "h"), ("vix_maphdn", "hn")):
        d = os.path.join(a.out, group)
        os.makedirs(d, exist_ok=True)
        items = []
        for r in range(3):
            for c in range(2):
                name = "%s_%d_%d" % (prefix, r, c)
                img = Image.open(os.path.join(a.tiles, name + ".png")).convert("RGB")
                assert img.size == (2048, 2048), (name, img.size)
                levels = [img]
                for i in range(1, LEVELS):
                    levels.append(img.resize((2048 >> i, 2048 >> i), Image.BOX))
                data = dds_dxt1(levels)
                with open(os.path.join(d, name + ".dds"), "wb") as f:
                    f.write(data)
                total += len(data)
                items.append(item(name, 2048, 2048, LEVELS))
        xml = os.path.join(a.out, group + ".ytd.xml")
        with open(xml, "w", encoding="utf-8", newline="\n") as f:
            f.write('<?xml version="1.0" encoding="UTF-8"?>\n<TextureDictionary>\n' + "".join(items) + "</TextureDictionary>")
        cw(cmd="tobin", **{"in": xml, "out": os.path.join(a.out, "legacy", group + ".ytd"), "asset_dir": d})
        print(group, "ok")
    print("DDS total %.1f MiB" % (total / 2**20))


if __name__ == "__main__":
    main()
