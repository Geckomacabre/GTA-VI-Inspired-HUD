"""3.0.3 (ledger 41): the GTA V logo in the corner of the new-game loading screen becomes the VI logo.

The corner logo is loadingscreen_newgame.ytd's one texture, loadingscreen_gtav_logo (256 x 256, A8R8G8B8, one mip),
drawn by Rockstar's loadingscreen_newgame.gfx. This writes a loadingscreen_newgame.ytd holding the same texture name,
size and format with the VI logo in it (the logo the GTA VI loading screens already use: viload_logo.ytd's "logo",
512 x 388), scaled to the texture's width and set at its top, where GTA V's logo starts. The movie is not touched.

    python tools/render/vi_newgame_logo.py <loadingscreen_newgame.ytd> <viload_logo.ytd> <out folder>
        -> <out>/loadingscreen_newgame.ytd (Legacy). Enhanced: convert it to gen9 (vmod ytd_to_gen9).
"""
import json
import os
import re
import subprocess
import sys

from PIL import Image

sys.path.insert(0, os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
from build_txd import dds_rgba  # noqa: E402

CW = os.environ.get("CWTOOL") or os.path.expanduser(r"~\.claude\codewalker-mcp\bin\cwtool.exe")


def cw(**req):
    p = subprocess.run([CW], input=json.dumps(req), capture_output=True, text=True)
    r = json.loads(p.stdout)
    if not r.get("ok"):
        sys.exit("cwtool %s: %s" % (req["cmd"], r.get("error")))
    return r


def main():
    newgame, logo_ytd, out = (os.path.abspath(a) for a in sys.argv[1:4])
    work = os.path.join(out, "tmp_newgame")
    os.makedirs(work, exist_ok=True)
    cw(cmd="toxml", **{"in": logo_ytd, "out": os.path.join(work, "logo.ytd.xml"), "asset_dir": os.path.join(work, "l")})
    logo = Image.open(os.path.join(work, "l", "viload_logo", "logo.dds")).convert("RGBA")
    xml = os.path.join(work, "loadingscreen_newgame.ytd.xml")
    assets = os.path.join(work, "a")
    cw(cmd="toxml", **{"in": newgame, "out": xml, "asset_dir": assets})
    x = open(xml, encoding="utf-8").read()
    names = re.findall(r"<Name>([^<]*)</Name>", x)
    assert names == ["loadingscreen_gtav_logo"], names
    assert '<Width value="256" />' in x and '<Height value="256" />' in x and "D3DFMT_A8R8G8B8" in x and '<MipLevels value="1" />' in x
    w = 256
    h = round(logo.height * w / logo.width)
    img = Image.new("RGBA", (256, 256), (0, 0, 0, 0))
    img.alpha_composite(logo.resize((w, h), Image.LANCZOS), (0, 0))
    open(os.path.join(assets, "loadingscreen_newgame", "loadingscreen_gtav_logo.dds"), "wb").write(dds_rgba([img]))
    img.save(os.path.join(work, "preview.png"))
    dst = os.path.join(out, "loadingscreen_newgame.ytd")
    cw(cmd="tobin", **{"in": xml, "out": dst, "asset_dir": os.path.join(assets, "loadingscreen_newgame")})
    print("wrote", dst)


if __name__ == "__main__":
    main()
