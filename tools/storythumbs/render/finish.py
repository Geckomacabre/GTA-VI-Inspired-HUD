"""render_blender.py's transparent renders -> the 96 x 96 pictures pack.py packs, on Lucia's thumbnails' grey.

    python finish.py <render folder> <out thumbs folder> [--sheet <sheet.png>]

The grey is luth_00's background, (90, 93, 99). --sheet also writes every picture side by side, named, to look at.
"""
import os
import sys

from PIL import Image, ImageDraw

GREY = (90, 93, 99)
SIZE = 96


def main():
    src, out = sys.argv[1], sys.argv[2]
    sheet = sys.argv[sys.argv.index("--sheet") + 1] if "--sheet" in sys.argv else None
    made = []
    for d in sorted(os.listdir(src)):
        if not os.path.isdir(os.path.join(src, d)):
            continue
        os.makedirs(os.path.join(out, d), exist_ok=True)
        for f in sorted(os.listdir(os.path.join(src, d))):
            if not f.endswith(".png"):
                continue
            im = Image.open(os.path.join(src, d, f)).convert("RGBA")
            if sum(im.getchannel("A").histogram()[129:]) < im.width * im.height * 0.005:
                print("  empty, no picture:", d, f)   # nothing to show (no beard): the menu keeps the number
                continue
            bg = Image.new("RGBA", im.size, GREY + (255,))
            bg.alpha_composite(im)
            pic = bg.convert("RGB").resize((SIZE, SIZE), Image.LANCZOS)
            pic.save(os.path.join(out, d, f))
            made.append((d + "|" + f[:-4], pic))
    print(len(made), "pictures")
    if sheet and made:
        cols = 12
        rows = (len(made) + cols - 1) // cols
        s = Image.new("RGB", (cols * SIZE, rows * (SIZE + 12)), (30, 30, 30))
        dr = ImageDraw.Draw(s)
        for i, (k, pic) in enumerate(made):
            x, y = (i % cols) * SIZE, (i // cols) * (SIZE + 12)
            s.paste(pic, (x, y))
            dr.text((x + 2, y + SIZE), k.replace("vist_", "")[:16], fill=(220, 220, 220))
        s.save(sheet)


if __name__ == "__main__":
    main()
