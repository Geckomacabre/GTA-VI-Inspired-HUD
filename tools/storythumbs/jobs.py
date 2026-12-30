"""The list of story clothes pictures to make, from scripts\\Hud\\Wardrobe\\wardrobe_story.txt.

    python tools/storythumbs/jobs.py <out jobs.txt>

One line per picture (by character, then body part, outfits last), for render\\plan.py:
    <dict>|<texture>|<ped model>|<slot>|<comp>|<anchor>|<drawable>|<texture index>      a piece
    <dict>|<texture>|<ped model>|of|<comp:drawable:texture;...>                         an outfit
The names are the ones the patched GTA6Hud.DrawThumb looks for (tools\\il_patch\\gta6hud_thumbs\\StoryThumbs.cs):
    dict    vist_<m|f|t>_<slot>   m Michael (player_zero), f Franklin (player_one), t Trevor (player_two);
                                  slot c<comp> for a component, p<anchor> for a prop, of for the outfits
    texture <drawable>_<texture>  a piece; an outfit's is its enum, lower case (outfit_p2_cheapsuit_0)
The same piece sold in several stores is one picture.
"""
import os
import sys

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
STORY = os.path.join(ROOT, "scripts", "Hud", "Wardrobe", "wardrobe_story.txt")
PEDS = {"player_zero": "m", "player_one": "f", "player_two": "t"}
SLOT_ORDER = ["c3", "c11", "c4", "c6", "c1", "c2", "p0", "p1", "p2", "p6", "p7", "of"]


def slot_of(comp, anchor):
    return "c%d" % comp if comp >= 0 else "p%d" % anchor


def read_jobs():
    pieces, outfits = {}, {}
    for line in open(STORY, encoding="utf-8"):
        f = line.rstrip("\r\n").split("|")
        if f[0] == "item" and len(f) >= 10 and f[2] in PEDS:
            comp, anchor, drawable, tex = int(f[4]), int(f[5]), int(f[6]), int(f[7])
            slot = slot_of(comp, anchor)
            key = ("vist_%s_%s" % (PEDS[f[2]], slot), "%d_%d" % (drawable, tex))
            pieces.setdefault(key, (f[2], slot, comp, anchor, drawable, tex))
        elif f[0] == "outfit" and len(f) >= 7 and f[2] in PEDS:
            key = ("vist_%s_of" % PEDS[f[2]], f[3].lower())
            outfits.setdefault(key, (f[2], f[6]))
    jobs = []
    for (d, t), (ped, slot, comp, anchor, drawable, tex) in pieces.items():
        jobs.append((ped, slot, "%s|%s|%s|%s|%d|%d|%d|%d" % (d, t, ped, slot, comp, anchor, drawable, tex)))
    for (d, t), (ped, comps) in outfits.items():
        jobs.append((ped, "of", "%s|%s|%s|of|%s" % (d, t, ped, comps)))
    peds = list(PEDS)
    jobs.sort(key=lambda j: (peds.index(j[0]), SLOT_ORDER.index(j[1]) if j[1] in SLOT_ORDER else 99, j[2]))
    return [j[2] for j in jobs]


if __name__ == "__main__":
    lines = read_jobs()
    with open(sys.argv[1], "w", encoding="utf-8", newline="\n") as f:
        f.write("\n".join(lines) + "\n")
    print(len(lines), "pictures ->", sys.argv[1])
