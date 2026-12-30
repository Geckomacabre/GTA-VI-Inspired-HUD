"""Blanks the letter µ (U+00B5) in the VI movies' fonts. GTA's help texts pad with µ to leave room for a button picture,
and GTA's own text fonts draw it as nothing, as wide as a space; ours drew it ("µµµ Pres[Home] µµµµ").

    python movie_mu.py <out folder> <movie.gfx> ...
"""
import hashlib
import os
import struct
import sys
import types

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.modules.setdefault("pathops", types.ModuleType("pathops"))  # movie_fonts needs it only to draw letters
import movie_fonts as m  # noqa: E402



def main():
    out_dir = sys.argv[1]
    os.makedirs(out_dir, exist_ok=True)
    for p in sys.argv[2:]:
        d = open(p, "rb").read()
        head, ts = m.tags(d)
        end = len(head) + sum(len(t) for _, t, _ in ts)
        out, n = [head], 0
        for code, whole, body in ts:
            if code == 75:
                f = m.Font(body)
                assert f.pack() == body, p
                i, sp = f.codes.index(0xB5), f.codes.index(0x20)
                f.shapes[i], f.adv[i], f.rects[i] = f.shapes[sp], f.adv[sp], f.rects[sp]
                body = f.pack()
                g = m.Font(body)
                assert g.codes == f.codes and all(a == b for k, (a, b) in enumerate(zip(g.shapes, f.shapes)) if k != i)
                whole = struct.pack("<HI", 75 << 6 | 63, len(body)) + body
                n += 1
            out.append(whole)
        new = b"".join(out) + d[end:]
        new = new[:4] + struct.pack("<I", struct.unpack_from("<I", d, 4)[0] + len(new) - len(d)) + new[8:]
        assert [t for c, t, _ in ts if c != 75] == [t for c, t, _ in m.tags(new)[1] if c != 75]
        o = os.path.join(out_dir, os.path.basename(p))
        open(o, "wb").write(new)
        print(f"{os.path.basename(p):42} fonts {n}  {hashlib.md5(new).hexdigest()[:8]}  {len(d)} -> {len(new)}")


main()
