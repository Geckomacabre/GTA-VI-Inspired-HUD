"""High-detail tiles for the VI pause map (C7: "the pause map is pixelated").

The pause map is drawn from 512 x 512 px tiles (m_<row>_<col>, 1 px per map unit) with 1024 px detail tiles (d_, 2 px
per unit) over them, and it zooms up to 14x. This makes 2048 px tiles (4 px per unit): h_<row>_<col> for the day map and
hn_<row>_<col> for the night map, which GTA6Hud draws over the detail tiles (ViMapTex wrapper, chain step 25).

Look: GTA VI's pause map as a clean 3D-style map (the author's reference video, measured for colours only; nothing
copied): muted green land with soft hill shading, teal water lighter in the shallows, pale beaches, pale roads with a
fine darker edge, pale yellow highways, thin rails and paths, and grey-blue buildings with a baked 2.5D extrusion (the
roof raised to the north, the south-facing walls darker).

Where it all comes from:
  * terrain, water, shallows, rivers, beach glows and the hill shading: the current tiles (m_ + d_), with their roads
    and buildings painted out first (filled in from their surroundings) and the colours moved to the new palette. Smooth
    upscale, nothing invented.
  * roads (layers 2, 3), rails (1), paths (4) and the buildings (layer 0 footprints with BLD1's heights): ViMinimap's own
    vector data (MiniMap.Data, the resource inside ViMinimap.dll), drawn at 4 px per unit. The data has no coastline
    or rivers, so those stay the tile art's.
  * night: the same drawing with the night palette.

    python pausemap_hd.py --data MiniMap.Data.gz --day <folder with m_*.dds d_*.dds> --out <folder> [--tiles r,c ...]
        [--window x y w h --night]   (a window of the map in map units, for checks)
Writes h_<r>_<c>.png and hn_<r>_<c>.png (2048 x 2048, opaque).
"""
import argparse
import gzip
import os
import struct
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as ndi

K = 8.724844                  # metres per map unit (GTA6Hud's WorldToMap)
WX0, WY1 = -4118.697, 8361.491
PPU = 4                       # output pixels per map unit
SRC_PPU = 2                   # the d_ tiles
TILE = 512                    # map units per tile
ROWS, COLS = 3, 2
SS = 2                        # supersampling of the vector drawing
MARGIN = 14                   # map units of context round a tile (walls lean up to this far)
SEA_DAY = (72, 160, 192)

# ---- palettes -------------------------------------------------------------------------------------------------------
# tile colour -> new colour, for terrain and water (inverse-distance weighted in colour space, as the night map is).
TERRAIN = {
    "day": [
        ((78, 162, 198), (50, 148, 176)), ((90, 174, 210), (60, 160, 186)), ((102, 186, 210), (72, 172, 194)),
        ((126, 198, 210), (94, 188, 202)), ((138, 210, 222), (110, 202, 212)),      # sea, deeper to shallows
        ((114, 162, 138), (80, 120, 102)), ((126, 162, 138), (87, 126, 108)), ((138, 162, 150), (95, 133, 116)),
        ((150, 174, 162), (103, 141, 124)), ((162, 186, 174), (113, 151, 134)),     # grass, hills
        ((162, 174, 174), (92, 128, 112)), ((174, 174, 186), (98, 134, 118)), ((162, 174, 186), (95, 131, 115)),  # built up
        ((186, 198, 198), (150, 168, 160)), ((210, 222, 222), (176, 190, 184)), ((222, 222, 222), (186, 198, 192)),
        ((210, 210, 222), (176, 188, 184)), ((255, 255, 255), (206, 214, 208)),     # stray light linework
        ((212, 212, 196), (208, 202, 172)), ((196, 196, 164), (198, 190, 152)), ((188, 188, 156), (192, 184, 148)),
        ((180, 188, 148), (186, 178, 142)),                                          # beaches
        ((0, 0, 0), (0, 0, 0)),
    ],
    "night": [
        ((78, 162, 198), (16, 38, 70)), ((90, 174, 210), (20, 46, 82)), ((102, 186, 210), (26, 56, 94)),
        ((126, 198, 210), (34, 68, 108)), ((138, 210, 222), (42, 78, 118)),
        ((114, 162, 138), (24, 44, 52)), ((126, 162, 138), (27, 48, 56)), ((138, 162, 150), (30, 52, 60)),
        ((150, 174, 162), (34, 57, 66)), ((162, 186, 174), (39, 63, 72)),
        ((162, 174, 174), (26, 44, 54)), ((174, 174, 186), (28, 47, 58)), ((162, 174, 186), (27, 45, 56)),
        ((186, 198, 198), (74, 82, 110)), ((210, 222, 222), (90, 98, 128)), ((222, 222, 222), (96, 104, 134)),
        ((210, 210, 222), (90, 98, 128)), ((255, 255, 255), (112, 120, 150)),
        ((212, 212, 196), (84, 80, 82)), ((196, 196, 164), (76, 72, 72)), ((188, 188, 156), (70, 66, 66)),
        ((180, 188, 148), (66, 62, 62)),
        ((0, 0, 0), (0, 0, 0)),
    ],
}
# vector things: (fill, edge)
STYLE = {
    "day": dict(road=((194, 207, 201), (146, 163, 157)), high=((228, 218, 174), (184, 168, 120)),
                path=((176, 191, 185), (176, 191, 185)), rail=((150, 162, 158), (150, 162, 158)),
                roof=(138, 160, 170), wall=(96, 116, 130), shadow=(40, 58, 56)),
    "night": dict(road=((104, 112, 142), (62, 68, 94)), high=((148, 136, 104), (98, 88, 64)),
                  path=((84, 92, 120), (84, 92, 120)), rail=((70, 76, 100), (70, 76, 100)),
                  roof=(66, 78, 110), wall=(36, 44, 68), shadow=(8, 16, 22)),
}
WARM = 1.6
LAND = {"day": (92, 130, 114), "night": (28, 48, 56)}
LAND_K = 0.8
LAND_CLAMP = 15.0
HIGHWAY_LUM = 184.0
# a highway is wide (a freeway's two carriageways, closed over the median); a ramp is a bright road that runs on from
# one for a short way. The tiles' art is bright on every avenue and on the port's container-yard roads too, so
# brightness alone (HIGHWAY_LUM) is no test. Sizes in output px (4 per map unit).
HW_WIDE = 8.0                 # half-width of a freeway after closing the median (avenues 6-10 at their junctions only, freeways 8-22 all along)
HW_RAMP = 2.6                 # half-width of the narrowest ramp
HW_RAMP_MAX = 5.8             # and of the widest: an avenue (6-10) that crosses a freeway isn't a ramp
RAMP_REACH = 70               # px a ramp is followed from the freeway (17 map units)
WATER_BLUR = 6.5              # at 2 px per unit: the sea's depth bands blend into one soft gradient


def feat(rgb):
    return np.concatenate([rgb, WARM * (rgb[..., :1] - rgb[..., 2:3])], axis=-1)


def recolour(rgb, palette):
    """rgb: (h, w, 3) uint8 -> palette-mapped uint8."""
    day = feat(np.array([p[0] for p in palette], dtype=np.float32))
    new = np.array([p[1] for p in palette], dtype=np.float32)
    flat = rgb.reshape(-1, 3).astype(np.float32)
    out = np.empty_like(flat)
    step = 1 << 18
    for s in range(0, len(flat), step):
        c = feat(flat[s:s + step])
        d2 = ((c[:, None, :] - day[None, :, :]) ** 2).sum(-1)
        w = 1.0 / (d2 ** 3 + 1e-6)
        out[s:s + step] = (w[..., None] * new[None]).sum(1) / w.sum(1, keepdims=True)
    return np.clip(out + 0.5, 0, 255).astype(np.uint8).reshape(rgb.shape)


# ---- data -----------------------------------------------------------------------------------------------------------
class Data:
    def __init__(self, path):
        d = gzip.open(path).read()
        n = struct.unpack_from("<i", d, 20)[0]
        o = 24
        self.layers = {}
        for _ in range(n):
            li = d[o]
            o += 1
            nv, nt = struct.unpack_from("<ii", d, o)
            o += 8
            xy = np.frombuffer(d, "<f4", nv * 2, o).reshape(-1, 2).astype(np.float64)
            o += nv * 8
            tri = np.frombuffer(d, "<i4", nt * 3, o).reshape(-1, 3)
            o += nt * 12
            mx = (xy[:, 0] - WX0) / K
            my = (WY1 - xy[:, 1]) / K
            self.layers[li] = (np.stack([mx, my], 1), tri)
        i = d.index(b"BLD1", o)
        p = i + 4
        nb = struct.unpack_from("<I", d, p)[0]
        p += 4
        self.height = np.frombuffer(d, "<f4", nb, p).copy()
        p += nb * 4
        nt = struct.unpack_from("<I", d, p)[0]
        p += 4
        self.comp = np.frombuffer(d, "<u4", nt, p).copy()
        self.buildings = self._buildings()

    def _buildings(self):
        """per building: footprint triangles (map units) and its south-facing wall edges."""
        xy, tri = self.layers[0]
        out = []
        order = np.argsort(self.comp, kind="stable")
        comps = self.comp[order]
        bounds = np.flatnonzero(np.diff(comps)) + 1
        for grp in np.split(order, bounds):
            b = int(self.comp[grp[0]])
            tris = xy[tri[grp]]                       # (k, 3, 2)
            edges = {}
            for t in tris:
                c = t.mean(0)
                for a in range(3):
                    p, q = t[a], t[(a + 1) % 3]
                    key = tuple(sorted(((round(p[0], 3), round(p[1], 3)), (round(q[0], 3), round(q[1], 3)))))
                    e = edges.get(key)
                    if e is None:
                        edges[key] = [p, q, c, 1]
                    else:
                        e[3] += 1
            walls = []
            for p, q, c, cnt in edges.values():
                if cnt != 1:
                    continue
                ex, ey = q[0] - p[0], q[1] - p[1]
                ln = (ex * ex + ey * ey) ** 0.5
                if ln < 1e-6:
                    continue
                nx, ny = ey / ln, -ex / ln
                m = (p + q) * 0.5
                if nx * (m[0] - c[0]) + ny * (m[1] - c[1]) < 0:
                    nx, ny = -nx, -ny
                if ny > 0.05:                         # faces south (map y grows downward)
                    walls.append((p[0], p[1], q[0], q[1], nx, ny))
            lo = tris.reshape(-1, 2).min(0)
            hi = tris.reshape(-1, 2).max(0)
            out.append((b, float(self.height[b]), tris, walls, lo, hi))
        out.sort(key=lambda e: (e[4][1] + e[5][1]))   # north first, south last: the south ones paint over
        return out


# ---- source tiles -----------------------------------------------------------------------------------------------------
def load_mosaic(folder):
    """the current day map at 2 px per unit: m_ (bicubic x2) with d_ over it, on the sea colour."""
    W, H = COLS * TILE * SRC_PPU, ROWS * TILE * SRC_PPU
    mos = Image.new("RGBA", (W, H), SEA_DAY + (255,))
    for r in range(ROWS):
        for c in range(COLS):
            m = Image.open(os.path.join(folder, "m_%d_%d.dds" % (r, c))).convert("RGBA").resize((1024, 1024), Image.BICUBIC)
            d = Image.open(os.path.join(folder, "d_%d_%d.dds" % (r, c))).convert("RGBA")
            t = Image.new("RGBA", (1024, 1024), SEA_DAY + (255,))
            t = Image.alpha_composite(t, m)
            t = Image.alpha_composite(t, d)
            mos.paste(t, (c * 1024, r * 1024))
    return np.asarray(mos.convert("RGB"))


def poly_mask(data, layers, x0, y0, w, h, ppu, ss=1):
    im = Image.new("L", (int(w * ppu * ss), int(h * ppu * ss)), 0)
    dr = ImageDraw.Draw(im)
    for li in layers:
        xy, tri = data.layers[li]
        P = np.stack([(xy[:, 0] - x0) * ppu * ss, (xy[:, 1] - y0) * ppu * ss], 1)[tri]
        ok = (P[:, :, 0].max(1) >= 0) & (P[:, :, 0].min(1) <= im.width) & (P[:, :, 1].max(1) >= 0) & (P[:, :, 1].min(1) <= im.height)
        for T in P[ok]:
            dr.polygon([tuple(p) for p in T], fill=255)
    return np.asarray(im) > 127


def inpaint(rgb, hole):
    """fill the hole from what's round it: normalised blurs at growing scales."""
    out = rgb.astype(np.float32).copy()
    todo = hole.copy()
    keep = (~hole).astype(np.float32)
    for sig in (1.5, 3.0, 6.0, 12.0, 24.0):
        if not todo.any():
            break
        wsum = ndi.gaussian_filter(keep, sig)
        ok = todo & (wsum > 0.04)
        if not ok.any():
            continue
        for ch in range(3):
            num = ndi.gaussian_filter(rgb[..., ch].astype(np.float32) * keep, sig)
            out[..., ch][ok] = num[ok] / wsum[ok]
        todo &= ~ok
    return out


def terrain(mosaic, data, x0, y0, w, h, style):
    """the window's terrain and water at 4 px per unit, smooth."""
    sx0, sy0 = int(round(x0 * SRC_PPU)), int(round(y0 * SRC_PPU))
    sw, sh = int(round(w * SRC_PPU)), int(round(h * SRC_PPU))
    pad = 24
    H0, W0 = mosaic.shape[:2]
    ys, xs = np.arange(sy0 - pad, sy0 + sh + pad), np.arange(sx0 - pad, sx0 + sw + pad)
    crop = mosaic[np.clip(ys, 0, H0 - 1)[:, None], np.clip(xs, 0, W0 - 1)[None, :]]
    # the vector things the tiles also draw come out first
    ox, oy = (sx0 - pad) / SRC_PPU, (sy0 - pad) / SRC_PPU
    cw, ch = crop.shape[1] / SRC_PPU, crop.shape[0] / SRC_PPU
    hole = poly_mask(data, (0, 1, 2, 3, 4), ox, oy, cw, ch, SRC_PPU, 1)
    hole = ndi.binary_dilation(hole, iterations=2)
    filled = inpaint(crop, hole)
    f8 = np.clip(filled + 0.5, 0, 255).astype(np.uint8)
    mapped = recolour(f8, TERRAIN[style]).astype(np.float32)
    # land: one clean muted green with soft hill shading in place of the tiles' blotchy ground
    R, G, B = filled[..., 0], filled[..., 1], filled[..., 2]
    sea_p = 1 / (1 + np.exp(-(B - G - 5) / 3.0)) * (R < 165)
    sand_p = 1 / (1 + np.exp(-(R - B - 9) / 3.0))
    land_p = np.clip(1 - np.maximum(sea_p, sand_p), 0, 1)
    land_p = ndi.gaussian_filter(land_p, 0.6)
    lum = ndi.gaussian_filter(0.3 * R + 0.59 * G + 0.11 * B, 5.0)
    shade = np.clip((lum - 152) * LAND_K, -LAND_CLAMP, LAND_CLAMP)
    base = np.array(LAND[style], np.float32)
    land = base[None, None, :] + shade[..., None] * np.array([0.9, 1.0, 0.9], np.float32)
    wat = (1 - land_p)
    wb = ndi.gaussian_filter(wat, WATER_BLUR)
    mb = np.stack([ndi.gaussian_filter(mapped[..., i] * wat, WATER_BLUR) for i in range(3)], -1) / np.maximum(wb, 1e-3)[..., None]
    mapped = np.where((wb > 0.02)[..., None], mb, mapped)      # the sea's stair steps and the beach speckle, smoothed
    mapped = mapped * (1 - land_p[..., None]) + land * land_p[..., None]
    mapped = np.clip(mapped + 0.5, 0, 255).astype(np.uint8)
    # highways are the tiles' white roads: the brightness of the tile art along each road
    rm = poly_mask(data, (2,), ox, oy, cw, ch, SRC_PPU, 1).astype(np.float32)
    lum0 = crop.astype(np.float32).mean(2)
    den = ndi.gaussian_filter(rm, 1.5)
    score = np.where(den > 0.03, ndi.gaussian_filter(lum0 * rm, 1.5) / np.maximum(den, 1e-3), 0)
    hi = np.clip((score - HIGHWAY_LUM) / 8.0, 0, 1)
    hi = ndi.gaussian_filter(hi, 1.0)
    hi = np.asarray(Image.fromarray(hi.astype(np.float32), "F").resize((crop.shape[1] * 2, crop.shape[0] * 2), Image.BILINEAR))
    big = Image.fromarray(mapped).resize((crop.shape[1] * 2, crop.shape[0] * 2), Image.BICUBIC)
    k = pad * 2
    box = (k, k, k + int(w * PPU), k + int(h * PPU))
    return np.asarray(big.crop(box)).astype(np.float32), hi[box[1]:box[3], box[0]:box[2]]


# ---- vector drawing ----------------------------------------------------------------------------------------------------
def over(base, rgb, alpha):
    a = alpha[..., None]
    return base * (1 - a) + np.array(rgb, np.float32) * a


def reduce_mask(m):
    """SS x SS boolean/uint8 -> float alpha."""
    h, w = m.shape
    return m.reshape(h // SS, SS, w // SS, SS).mean((1, 3)).astype(np.float32)


def highway_gate(road, lum_hi):
    """road: (H, W) bool at the output size; lum_hi: the tile-art brightness test (0..1). Returns 0..1: 1 on freeways and
    their ramps only, so avenues and the port's yard roads stay pale grey."""
    if not road.any():
        return np.zeros(road.shape, np.float32)
    closed = ndi.binary_closing(road, iterations=4) | road
    dt = ndi.distance_transform_edt(closed)
    hw = ndi.grey_dilation(dt, size=(15, 15)) * road          # each road pixel gets its road's half-width
    wide = (hw >= HW_WIDE) & road
    # a freeway is wide all along: a blob at an avenue's junction isn't (about 15 x 15 px), a freeway is far longer
    lab, n = ndi.label(wide)
    if n:
        sizes = ndi.sum(wide, lab, range(1, n + 1))
        ok = np.zeros(n + 1, bool)
        ok[1:] = sizes >= 1500
        wide = ok[lab]
    cand = road & (hw >= HW_RAMP) & (hw <= HW_RAMP_MAX)
    keep = ndi.binary_dilation(wide, iterations=RAMP_REACH, mask=cand) | wide
    return ndi.gaussian_filter(keep.astype(np.float32), 1.0)


def vectors(img, data, x0, y0, w, h, style, hi):
    st = STYLE[style]
    W, H = int(w * PPU), int(h * PPU)
    ppu = PPU * SS
    # rails and paths: thin
    for li, key in ((1, "rail"), (4, "path"), (3, "path")):
        m = poly_mask(data, (li,), x0, y0, w, h, PPU, SS)
        if li != 1 and li != 4:
            pass
        img = over(img, st[key][0], reduce_mask(m))
    # roads: edge, fill, highways
    road = poly_mask(data, (2,), x0, y0, w, h, PPU, SS)
    if road.any():
        # overlapping road pieces (interchanges, bridges over roads) leave hairline gaps between them: close those, or they
        # show as dark stripes inside the road
        road = ndi.binary_closing(road, iterations=1)
        dt = ndi.distance_transform_edt(road)
        a_edge = reduce_mask(road)
        edge_w = 0.55 * SS                              # px at the output size x SS
        a_fill = reduce_mask(np.clip(dt - edge_w + 0.5, 0, 1) > 0.5)
        img = over(img, st["road"][1], a_edge)
        img = over(img, st["road"][0], a_fill)
        hi = highway_gate(reduce_mask(road) > 0.5, hi)      # by width, not by the tile art's brightness
        a_hi = hi * a_fill
        a_hie = hi * a_edge
        img = over(img, st["high"][1], a_hie * (1 - a_fill) * 1.0)
        img = over(img, st["high"][0], a_hi)
    return img


def buildings(img, data, x0, y0, w, h, style, kappa=0.55, cap=12.0):
    st = STYLE[style]
    ppu = PPU * SS
    W, H = int(w * ppu), int(h * ppu)
    over_ = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    dr = ImageDraw.Draw(over_)
    lift_max = cap
    for b, hm, tris, walls, lo, hi in data.buildings:
        lift = min(cap, hm / K * kappa * 1.9)          # map units the roof is raised
        if hi[0] < x0 - 1 or lo[0] > x0 + w + 1 or hi[1] < y0 - 1 or lo[1] - lift > y0 + h + 1 or hi[1] < y0 - 1:
            continue

        def P(x, y, up=0.0):
            return ((x - x0) * ppu, (y - up - y0) * ppu)
        # soft shadow to the south-east of the foot: a darker tone under the walls
        for (ax, ay, bx, by, nx, ny) in walls:
            shade = 0.82 + 0.18 * abs(nx)
            col = tuple(int(c * shade) for c in st["wall"])
            dr.polygon([P(ax, ay), P(bx, by), P(bx, by, lift), P(ax, ay, lift)], fill=col + (255,))
        for t in tris:
            dr.polygon([P(t[0][0], t[0][1], lift), P(t[1][0], t[1][1], lift), P(t[2][0], t[2][1], lift)], fill=st["roof"] + (255,))
    pm = over_.convert("RGBa").reduce(SS).convert("RGBA")
    a = np.asarray(pm).astype(np.float32)
    al = a[..., 3:4] / 255.0
    return img * (1 - al) + a[..., :3] * al


def render_window(mosaic, data, x0, y0, w, h, style):
    img, hi = terrain(mosaic, data, x0, y0, w, h, style)
    img = vectors(img, data, x0, y0, w, h, style, hi)
    img = buildings(img, data, x0, y0, w, h, style)
    return np.clip(img + 0.5, 0, 255).astype(np.uint8)


def render_tile(mosaic, data, r, c, style):
    x0, y0 = c * TILE - MARGIN, r * TILE - MARGIN
    n = TILE + 2 * MARGIN
    img = render_window(mosaic, data, x0, y0, n, n, style)
    k = MARGIN * PPU
    return img[k:k + TILE * PPU, k:k + TILE * PPU]


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--data", required=True)
    ap.add_argument("--day", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--tiles", nargs="*", default=None, help="r,c ... (default: all six)")
    ap.add_argument("--window", nargs=4, type=float, metavar=("X", "Y", "W", "H"))
    ap.add_argument("--night", action="store_true")
    ap.add_argument("--styles", nargs="*", default=["day", "night"])
    a = ap.parse_args()
    os.makedirs(a.out, exist_ok=True)
    data = Data(a.data)
    mosaic = load_mosaic(a.day)
    if a.window:
        x, y, w, h = a.window
        style = "night" if a.night else "day"
        img = render_window(mosaic, data, x, y, w, h, style)
        Image.fromarray(img).save(os.path.join(a.out, "window_%s_%d_%d.png" % (style, x, y)))
        return
    tiles = [tuple(int(v) for v in t.split(",")) for t in a.tiles] if a.tiles else [(r, c) for r in range(ROWS) for c in range(COLS)]
    for r, c in tiles:
        for style in a.styles:
            img = render_tile(mosaic, data, r, c, style)
            name = ("h_%d_%d" if style == "day" else "hn_%d_%d") % (r, c)
            Image.fromarray(img).save(os.path.join(a.out, name + ".png"))
            print(name, img.shape, flush=True)


if __name__ == "__main__":
    main()
