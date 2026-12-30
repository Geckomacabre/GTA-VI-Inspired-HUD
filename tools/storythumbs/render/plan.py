"""What to render for each picture: the game's model (.ydd) and diffuse texture of each piece.

    python plan.py <jobs.txt> <models folder> <textures folder> <out plan.json>

<models folder>: the .ydd files as extracted from x64v.rpf (streamedpeds_players.rpf\\<ped>\\, streamedpedprops.rpf\\<ped>_p\\),
searched recursively; <textures folder>: ytd2png.py's output (<ped or ped_p>\\<ytd name>.png).
A component's model is <name>_<drawable>_u.ydd (or _r), its texture <name>_diff_<drawable>_<letter>_<race>.png with
letter a = texture 0; a prop's p_<anchor name>_<drawable>.ydd and p_<anchor name>_diff_<drawable>_<letter>.png.
An outfit is its pieces except the head, beard, hair and hands: just the clothes.
"""
import json
import os
import sys

COMP = ["head", "berd", "hair", "uppr", "lowr", "hand", "feet", "teef", "accs", "task", "decl", "jbib"]
PROP = {0: "p_head", 1: "p_eyes", 2: "p_ears", 6: "p_lwrist", 7: "p_rwrist"}
SKIP_IN_OUTFITS = {0, 1, 2, 5}   # head, beard, hair, hands: just the clothes


def index(folder, ext):
    out = {}
    for dp, _, fs in os.walk(folder):
        for f in fs:
            if f.endswith(ext):
                out[(os.path.basename(dp), f)] = os.path.join(dp, f)
    return out


def main():
    jobs_p, models, textures, out = (os.path.abspath(a) for a in sys.argv[1:5])
    ydd = index(models, ".ydd")
    png = index(textures, ".png")
    by_dir = {}
    for (d, f), p in png.items():
        by_dir.setdefault(d, []).append(f)

    def piece(ped, comp, anchor, drawable, tex):
        if comp >= 0:
            folder, name = ped, COMP[comp]
            model = ydd.get((folder, f"{name}_{drawable:03d}_u.ydd")) or ydd.get((folder, f"{name}_{drawable:03d}_r.ydd"))
            prefix = f"{name}_diff_{drawable:03d}_"
        else:
            folder, name = ped + "_p", PROP[anchor]
            model = ydd.get((folder, f"{name}_{drawable:03d}.ydd"))
            prefix = f"{name}_diff_{drawable:03d}_"
        variants = sorted(f for f in by_dir.get(folder, []) if f.startswith(prefix))
        want = [f for f in variants if f[len(prefix)] == chr(97 + tex)]
        if not model or not want:
            return None
        return {"ydd": model, "name": name, "tex": os.path.join(textures, folder, want[0]),
                "variants": [os.path.join(textures, folder, f) for f in variants]}

    plan, missing = [], []
    for line in open(jobs_p, encoding="utf-8"):
        f = line.strip().split("|")
        if len(f) < 5:
            continue
        dict_, tex, ped, slot = f[0], f[1], f[2], f[3]
        parts = []
        if slot == "of":
            for p in f[4].split(";"):
                c = p.split(":")
                if len(c) == 3 and int(c[0]) not in SKIP_IN_OUTFITS:
                    pc = piece(ped, int(c[0]), -1, int(c[1]), int(c[2]))
                    if pc:
                        parts.append(pc)
        else:
            pc = piece(ped, int(f[4]), int(f[5]), int(f[6]), int(f[7]))
            if pc:
                parts.append(pc)
        if not parts:
            missing.append(dict_ + "|" + tex)
            continue
        head = sorted(v for (d, n), v in png.items() if d == ped and n.startswith("head_diff_000_a_"))
        plan.append({"key": dict_ + "|" + tex, "dict": dict_, "name": tex, "slot": slot, "ped": ped,
                     "skin": head[0] if head else None, "parts": parts})
    # pictures of the same model(s) one after another: Blender imports each model once
    plan.sort(key=lambda j: (j["ped"], [p["ydd"] for p in j["parts"]], j["key"]))
    json.dump(plan, open(out, "w"), indent=0)
    print(len(plan), "to render,", len(missing), "missing:", missing[:20])


if __name__ == "__main__":
    main()
