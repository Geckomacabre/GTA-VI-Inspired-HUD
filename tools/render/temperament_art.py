"""The character cards' criminal profile faces (GTA VI's "temperament"), from the author's own GIFs.

The author drew these themselves (2026-11-29: the Discord set and the change animations are their own art), so they
ship. Sources, beside this script in art/criminal_profile/:
  discord/vi_<kind>.gif   128 x 128 faces that play once (angel, professional, hardened, violent, psycho,
                          irredeemable), transparent
  change/<name>.gif       200 x 200 change animations on a flat dark backdrop (34, 34, 40), one per tier: what a card
                          plays when that character's profile moves to the tier (the art matches the tier's face):
                          positive = professional, very_positive = angel, small_negative = hardened,
                          negative = violent, very_negative = psycho, irredeemable = irredeemable

Writes, into scripts/ViExtras/Art (dictionary vix_temperament, packed by tools/build_txd.py):
  temper_<kind>.png          the resting face, 128 x 128: the Discord GIF's first frame (its last is the same face),
                             but the angel's frame 17 (REST), the first with its halo whole: its GIF grows the halo,
                             then takes it away again
  temper_anim_<kind>.png     the Discord clip, up to the resting face (the angel's frames 0-17, the rest all of it):
                             every frame at 64 x 64 in 68 px cells, 10 a row
  temper_vi_<kind>.png       GTA VI's own icon for the tier (ProfileFaces = GtaVi), 128 x 128
  temper_change_<kind>.png   the change clip, the same grid, each frame covering a 144 px square (CHANGE_CANVAS)
                             round the 128 px face, so its pops past the edge aren't cut off
  manifest_temperament.txt   the texture list
  anim_temperament.txt       per clip: "<kind> <frames> <ms>..." and "change_<kind> <frames> <ms>..."

The change GIFs' backdrop is keyed out by its exact colour (the faces' dark rim is (32, 32, 44), so it stays), and each
is scaled so its last frame sits exactly where the Discord still's face does: the change ends on the resting face.
Their first frame was held about 2 s and the last up to 2 s as recorded; both are cut to one frame (30 ms), as the card
waits its own second before a change (Switcher.cs).

    python tools/render/temperament_art.py
"""
import os

from PIL import Image, ImageSequence

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
SRC = os.path.join(HERE, "art", "criminal_profile")
ART = os.path.join(ROOT, "scripts", "ViExtras", "Art")
KINDS = ["angel", "professional", "hardened", "violent", "psycho", "irredeemable"]
CHANGE = {"angel": "very_positive", "professional": "positive", "hardened": "small_negative",
          "violent": "negative", "psycho": "very_negative", "irredeemable": "irredeemable"}
BACKDROP = (34, 34, 40)
FACE, FRAME, CELL, PER_ROW = 128, 64, 68, 10
CHANGE_CANVAS = 144            # Switcher.cs ChangeCanvas: 144 / 128 of the face's size
END_MS = 30
REST = {"angel": 17}
# GTA VI's own profile icons (the dump's blip_emoji_temperament_*, 64 px, in art/criminal_profile/gtavi):
# [Switcher] ProfileFaces = GtaVi. GTA VI has no angel; its second yellow face (05) stands in for it.
GTAVI = {"professional": "04", "angel": "05", "hardened": "03", "violent": "02", "psycho": "01",
         "irredeemable": "irredeemable"}         # the resting face's frame in the Discord GIF, where it isn't the first


def frames_of(path):
    gif = Image.open(path)
    out = []
    for f in ImageSequence.Iterator(gif):
        out.append((f.copy().convert("RGBA"), int(f.info.get("duration") or 33)))
    return out


def sheet_of(frames):
    rows = (len(frames) + PER_ROW - 1) // PER_ROW
    w, h = CELL * PER_ROW, CELL * rows
    sheet = Image.new("RGBA", ((w + 3) // 4 * 4, (h + 3) // 4 * 4), (0, 0, 0, 0))
    pad = (CELL - FRAME) // 2
    for i, f in enumerate(frames):
        sheet.alpha_composite(f.resize((FRAME, FRAME), Image.LANCZOS), ((i % PER_ROW) * CELL + pad, (i // PER_ROW) * CELL + pad))
    return sheet


def keyed(img):
    """The backdrop's exact colour made clear."""
    px = img.load()
    for y in range(img.height):
        for x in range(img.width):
            r, g, b, _ = px[x, y]
            if (r, g, b) == BACKDROP:
                px[x, y] = (0, 0, 0, 0)
    return img


def solid_box(img):
    return img.getchannel("A").point(lambda v: 255 if v > 128 else 0).getbbox()


def main():
    os.makedirs(ART, exist_ok=True)
    man = ["# name width height content-x content-y content-w content-h (tools/render/temperament_art.py)"]
    anim = ["# clip frames ms... (64 px frames in 68 px cells, 10 a row; change_ clips cover %d px round the %d px face)"
            % (CHANGE_CANVAS, FACE)]
    for kind in KINDS:
        disc = frames_of(os.path.join(SRC, "discord", "vi_%s.gif" % kind))
        rest = REST.get(kind, 0)
        still = disc[rest][0]
        if rest:
            disc = disc[:rest + 1]
        assert still.size == (FACE, FACE), (kind, still.size)
        still.save(os.path.join(ART, "temper_%s.png" % kind))
        man.append("temper_%s %d.00 %d.00 0.00 0.00 %d.00 %d.00" % (kind, FACE, FACE, FACE, FACE))
        sheet = sheet_of([f for f, _ in disc])
        sheet.save(os.path.join(ART, "temper_anim_%s.png" % kind))
        man.append("temper_anim_%s %d.00 %d.00 0.00 0.00 %d.00 %d.00" % (kind, sheet.width, sheet.height, sheet.width, sheet.height))
        anim.append("%s %d %s" % (kind, len(disc), " ".join(str(t) for _, t in disc)))

        # the change clip, fitted so its last frame lands on the still
        ch = [(keyed(f), t) for f, t in frames_of(os.path.join(SRC, "change", CHANGE[kind] + ".gif"))]
        sb, lb = solid_box(still), solid_box(ch[-1][0])
        k = (sb[2] - sb[0]) / float(lb[2] - lb[0])
        off = (CHANGE_CANVAS - FACE) / 2.0
        size = ch[0][0].size
        scaled = (round(size[0] * k), round(size[1] * k))
        fx, fy = round(off + sb[0] - lb[0] * k), round(off + sb[1] - lb[1] * k)
        fitted, worst = [], [CHANGE_CANVAS, CHANGE_CANVAS, 0, 0]
        for f, _ in ch:
            canvas = Image.new("RGBA", (CHANGE_CANVAS, CHANGE_CANVAS), (0, 0, 0, 0))
            # the scaled frame can start left of or above the canvas: composite the part that's on it
            canvas.alpha_composite(f.resize(scaled, Image.LANCZOS), dest=(max(fx, 0), max(fy, 0)), source=(max(-fx, 0), max(-fy, 0)))
            bb = canvas.getchannel("A").getbbox()
            if bb:
                worst = [min(worst[0], bb[0]), min(worst[1], bb[1]), max(worst[2], bb[2]), max(worst[3], bb[3])]
            fitted.append(canvas)
        times = [t for _, t in ch]
        times[0] = END_MS
        times[-1] = END_MS
        sheet = sheet_of(fitted)
        sheet.save(os.path.join(ART, "temper_change_%s.png" % kind))
        man.append("temper_change_%s %d.00 %d.00 0.00 0.00 %d.00 %d.00" % (kind, sheet.width, sheet.height, sheet.width, sheet.height))
        anim.append("change_%s %d %s" % (kind, len(fitted), " ".join(str(t) for t in times)))
        print("%-13s clip %2d frames %5d ms | change %-14s %2d frames %5d ms, scale %.3f, drawn %s of %d"
              % (kind, len(disc), sum(t for _, t in disc), CHANGE[kind], len(fitted), sum(times), k, worst, CHANGE_CANVAS))
    for kind in KINDS:
        vi = Image.open(os.path.join(SRC, "gtavi", "blip_emoji_temperament_%s.png" % GTAVI[kind])).convert("RGBA")
        vi.resize((FACE, FACE), Image.LANCZOS).save(os.path.join(ART, "temper_vi_%s.png" % kind))
        man.append("temper_vi_%s %d.00 %d.00 0.00 0.00 %d.00 %d.00" % (kind, FACE, FACE, FACE, FACE))
    open(os.path.join(ART, "manifest_temperament.txt"), "w", encoding="utf-8", newline="\n").write("\n".join(man) + "\n")
    open(os.path.join(ART, "anim_temperament.txt"), "w", encoding="utf-8", newline="\n").write("\n".join(anim) + "\n")


if __name__ == "__main__":
    main()
