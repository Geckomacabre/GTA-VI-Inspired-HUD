"""Key caps for keys GTA6Hud's art doesn't have (scripts/Hud/Keys/key_vi_<NAME>.png and _pressed.png).

GTA6Hud draws a keyboard prompt with the picture for its key. Prompts now show the key the player bound, which can be one
the HUD has no picture for (F1-F12, mouse 4/5, the numpad, punctuation). These are drawn the way his are, matched pixel for pixel
against key_vi_E / W / ESC / LMB / SPACE: his disc and ring with the label cleared, Segoe UI Bold, 107 px for one
character, otherwise the largest size up to 63 px that fits 112 px across. Existing files are never overwritten.

    python tools/render/keys.py
"""
import os
from PIL import Image, ImageDraw, ImageFont

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
KEYS = os.path.join(ROOT, "scripts", "Hud", "Keys")
FONT = os.path.join(os.environ.get("WINDIR", "C:/Windows"), "Fonts", "segoeuib.ttf")

# file name -> label (GTA6Hud's ViBoundKey turns GTA's key names into these file names)
LABELS = {f"F{i}": f"F{i}" for i in range(1, 13)}
LABELS.update({f"MOUSE{i}": f"M{i}" for i in range(4, 9)})
LABELS.update({f"NUM{i}": f"NUM{i}" for i in range(10)})
LABELS.update({"NUMMINUS": "NUM-", "NUMPLUS": "NUM+", "NUMSTAR": "NUM*", "NUMSLASH": "NUM/", "NUMDOT": "NUM.",
               "CAPS": "CAPS", "HOME": "HOME", "END": "END", "INS": "INS", "PGUP": "PGUP", "PGDN": "PGDN",
               "GRAVE": "`", "MINUS": "-", "EQUALS": "=", "LBRACKET": "[", "RBRACKET": "]", "BACKSLASH": "\\",
               "SEMICOLON": ";", "QUOTE": "'", "COMMA": ",", "PERIOD": ".", "SLASH": "/"})

STYLES = {  # label colour, disc fill; GTA6Hud's E and E_pressed give the disc and the ring
    "": ((22, 22, 22, 255), (243, 243, 243, 255), "key_vi_E.png"),
    "_pressed": ((164, 164, 164, 255), (212, 212, 212, 255), "key_vi_E_pressed.png"),
}


def size_for(text):
    if len(text) == 1:
        return 107
    for s in range(63, 10, -1):
        l, _, r, _ = ImageFont.truetype(FONT, s).getbbox(text)
        if r - l <= 112:
            return s
    return 11


def main():
    made = 0
    for suffix, (ink, fill, base_name) in STYLES.items():
        base = Image.open(os.path.join(KEYS, base_name)).convert("RGBA")
        ImageDraw.Draw(base).ellipse([54, 54, 202, 202], fill=fill)   # clear GTA6Hud's label inside the ring
        for name, label in LABELS.items():
            path = os.path.join(KEYS, f"key_vi_{name}{suffix}.png")
            if os.path.exists(path):
                continue
            im = base.copy()
            ImageDraw.Draw(im).text((128, 128), label, font=ImageFont.truetype(FONT, size_for(label)), fill=ink, anchor="mm")
            im.save(path)
            made += 1
    print(f"{made} key caps written to {KEYS}")


if __name__ == "__main__":
    main()
