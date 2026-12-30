"""Pack the story clothes pictures (grab.py's <out>/thumbs) into texture dictionaries for the vihudfonts pack.

    python tools/storythumbs/pack.py <grab out>/thumbs <folder>

One dictionary per character and body part, vist_<m|f|t>_<slot>, as GTA6Hud's DrawThumb looks them up
(tools\\il_patch\\gta6hud_thumbs\\StoryThumbs.cs); a texture per picture, <drawable>_<texture> (outfits: the enum).
96 x 96 DXT1 with one level, as Lucia's luth_ pictures: they are drawn at 100 px and have no transparency (the grey
is in the picture). Writes CodeWalker XML, <folder>/vist_*.ytd.xml beside a folder of .dds files each, for
CodeWalker's XML import (cw_to_binary); the .ytd files then go into vihudfonts.rpf, next to the vix_ ones, and are
converted to gen9 for Enhanced.
"""
import io
import os
import sys
from xml.sax.saxutils import escape

from PIL import Image

SIZE = 96


def dxt1(img):
    buf = io.BytesIO()
    img.convert("RGB").save(buf, format="DDS", pixel_format="DXT1")
    d = buf.getvalue()
    assert d[84:88] == b"DXT1", d[84:88]
    return d


def item(name):
    return (" <Item>\n"
            f"  <Name>{escape(name)}</Name>\n"
            "  <Unk32 value=\"0\" />\n"
            "  <Usage>UNKNOWN</Usage>\n"
            "  <UsageFlags>0</UsageFlags>\n"
            "  <ExtraFlags value=\"0\" />\n"
            f"  <Width value=\"{SIZE}\" />\n"
            f"  <Height value=\"{SIZE}\" />\n"
            "  <MipLevels value=\"1\" />\n"
            "  <Format>D3DFMT_DXT1</Format>\n"
            f"  <FileName>{escape(name)}.dds</FileName>\n"
            " </Item>\n")


def main():
    src, out = sys.argv[1], sys.argv[2]
    os.makedirs(out, exist_ok=True)
    total = count = 0
    for txd in sorted(os.listdir(src)):
        d = os.path.join(src, txd)
        if not (txd.startswith("vist_") and os.path.isdir(d)):
            continue
        tex_dir = os.path.join(out, txd)
        os.makedirs(tex_dir, exist_ok=True)
        items = []
        for f in sorted(os.listdir(d)):
            if not f.endswith(".png"):
                continue
            name = f[:-4]
            img = Image.open(os.path.join(d, f))
            assert img.size == (SIZE, SIZE), (txd, f, img.size)
            data = dxt1(img)
            with open(os.path.join(tex_dir, name + ".dds"), "wb") as fh:
                fh.write(data)
            total += len(data) - 128
            items.append(item(name))
        with open(os.path.join(out, txd + ".ytd.xml"), "w", encoding="utf-8", newline="\n") as fh:
            fh.write('<?xml version="1.0" encoding="UTF-8"?>\n<TextureDictionary>\n' + "".join(items) + "</TextureDictionary>")
        count += len(items)
        print(f"{txd}: {len(items)}")
    print(f"{count} pictures, {total / 2**20:.2f} MiB of texture data")


if __name__ == "__main__":
    main()
