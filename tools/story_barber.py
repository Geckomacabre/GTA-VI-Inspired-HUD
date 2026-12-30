"""The barber for Michael, Franklin and Trevor: their haircuts and beards as BARBER lines in wardrobe_story.txt.

GTA6Hud's GTA VI barber (GTA6Hud's wardrobe at a barber's chair) reads a character's styles from
_wStoryItems["BARBER|<ped>"]. Lucia's and Jason's are filled from their models; GTA6Hud's storyshop generator never
wrote any for the three story characters, so their list was empty, the HUD's prompt never showed and GTA's own barber
opened instead (in GTA6Hud 2.1 too). This writes the game's own lists into the file GTA6Hud already loads
(LoadStoryItems groups the lines by character, component and drawable, one menu item per drawable with its textures
as the item's styles).

Sources (both the game's own):
  - Rockstar's hairdo_shop_sp script, decompiled (calamity-inc/GTA-V-Decompiled-Scripts, decompiled_scripts/
    hairdo_shop_sp.c): one function per character and component lists each style's text label, drawable and texture
    (ped_component_data's tables; comp 2 hair, comp 1 beard).
  - The game's English text, global.gxt2 in update2.rpf x64/data/lang/american_rel.rpf: the labels' names, used for
    the item names in the file. In the menu each style's name comes from the game's text in the player's language.

  python tools/story_barber.py <hairdo_shop_sp.c> <global.gxt2> scripts/Hud/Wardrobe/wardrobe_story.txt [--price N]

Running it again replaces the lines it wrote before.
"""
import re
import struct
import sys

PEDS = {"P0": "player_zero", "P1": "player_one", "P2": "player_two"}
MARK = "# BARBER lines below: tools/story_barber.py"


def joaat(s):
    h = 0
    for c in s.lower().encode():
        h = (h + c) & 0xFFFFFFFF
        h = (h + (h << 10)) & 0xFFFFFFFF
        h ^= h >> 6
    h = (h + (h << 3)) & 0xFFFFFFFF
    h ^= h >> 11
    return (h + (h << 15)) & 0xFFFFFFFF


def read_gxt2(path):
    b = open(path, "rb").read()
    if b[:4] not in (b"2TXG", b"GXT2"):
        raise SystemExit(path + " isn't a GXT2 file")
    n = struct.unpack_from("<I", b, 4)[0]
    table = {}
    for i in range(n):
        h, off = struct.unpack_from("<II", b, 8 + i * 8)
        table[h] = b[off:b.index(b"\0", off)].decode("utf-8")
    return table


def read_tables(path):
    """Every case of the per-character hair / beard functions: (label, comp, drawable, texture, cost)."""
    s = open(path, encoding="utf-8", errors="replace").read()
    rows = []
    for m in re.finditer(r"void func_\d+\(int iParam0\)\n\{(.*?)\n\}\n", s, re.S):
        body = m.group(1)
        if not re.search(r'"(HAIR|BERD)_P\d_', body):
            continue
        defaults = dict(re.findall(r"^\t(iVar\d+|bVar\d+) = (-?\w+);", body, re.M))
        for c in re.finditer(r"case \d+:(.*?)break;", body, re.S):
            v = dict(defaults)
            v.update(re.findall(r"(iVar\d+|bVar\d+) = (-?\w+);", c.group(1)))
            lab = re.search(r'StringCopy\(&Var2, "([A-Z0-9_]+)"', c.group(1))
            if not lab or lab.group(1) == "NO_LABEL":
                continue
            rows.append((lab.group(1), int(v["iVar10"]), int(v["iVar6"]), int(v["iVar7"]), int(v["iVar1"])))
    return rows


def slug(text):
    return re.sub(r"[^A-Z0-9]+", "_", text.upper()).strip("_")


def main():
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    price = None
    if "--price" in sys.argv:
        price = int(sys.argv[sys.argv.index("--price") + 1])
        args.remove(str(price))
    src, gxt, out = args
    names = read_gxt2(gxt)
    rows = read_tables(src)
    lines = []
    first_name = {}   # (ped, comp, drawable) -> the name of its first style, so a drawable's styles share one item name
    for label, comp, drawable, texture, cost in rows:
        part = re.match(r"(HAIR|BERD)_(P[012])_", label)
        ped = PEDS[part.group(2)]
        text = names.get(joaat(label))
        if text is None:
            raise SystemExit("no English text for " + label)
        key = (ped, comp, drawable)
        first_name.setdefault(key, slug(text))
        enum = "%s_%s_%s_%d" % (part.group(1), part.group(2), first_name[key], texture)
        lines.append("item|BARBER|%s|%s|%d|-1|%d|%d|%d|%s" % (ped, enum, comp, drawable, texture,
                                                               cost if price is None else price, label))
    with open(out, encoding="utf-8", newline="") as f:
        text = f.read()
    nl = "\r\n" if "\r\n" in text else "\n"   # GTA6Hud's file is CRLF: keep it that way
    if MARK in text:
        text = text[:text.index(MARK)]
    text = text.rstrip("\r\n") + nl
    text += MARK + " (the game's hairdo_shop_sp lists: comp 2 hair, comp 1 beard)" + nl + nl.join(lines) + nl
    with open(out, "w", encoding="utf-8", newline="") as f:
        f.write(text)
    for ped in PEDS.values():
        hair = sum(1 for l in lines if "|" + ped + "|" in l and "|2|-1|" in l)
        beard = sum(1 for l in lines if "|" + ped + "|" in l and "|1|-1|" in l)
        print("%s: %d hair styles, %d beards" % (ped, hair, beard))


if __name__ == "__main__":
    main()
