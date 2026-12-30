"""Adds to masks.bin what the far-away models don't show: canals, ponds and pools, parks and beaches, read from the pause
map's own day tiles (h_r_c.png, 2048 px for 516 map units).   python addwater.py <masks.bin> <tiles folder> <out masks.bin>"""
import struct, sys, numpy as np, scipy.ndimage as nd
from PIL import Image
K, X0, YT = 8.724844, -4118.697, 8361.491
d = open(sys.argv[1], 'rb').read(); x0, y0, mc, W, H = struct.unpack_from('<fffii', d, 4)
px = np.frombuffer(d, np.uint8, W * H * 4, 24).reshape(H, W, 4).copy()
SS = 3      # samples a cell side
big = np.zeros((3 * 2048, 2 * 2048, 3), np.int16)
wx = x0 + (np.arange(W * SS) + .5) * mc / SS; wy = y0 + (np.arange(H * SS) + .5) * mc / SS
mx, my = (wx - X0) / K, (YT - wy) / K; out = np.zeros((3, H, W), np.float32)
s = 2048 / 516
for r in range(3):
    for c in range(2):
        im = np.asarray(Image.open('%s/h_%d_%d.png' % (sys.argv[2], r, c)).convert('RGB')).astype(np.int16)
        ix = np.nonzero((mx >= c * 512) & (mx < c * 512 + 512))[0]; iy = np.nonzero((my >= r * 512) & (my < r * 512 + 512))[0]
        a = im[((my[iy] - r * 512 + 2) * s).astype(int)][:, ((mx[ix] - c * 512 + 2) * s).astype(int)]
        R, G, B = a[..., 0], a[..., 1], a[..., 2]
        for k, m in enumerate(((B - R > 60) & (G - R > 60), (R - B > 30) & (R > 195) & (G - B > 20), (G - R > 30) & (G - B > 15))):
            np.add.at(out[k], (iy[:, None] // SS, ix[None, :] // SS), m.astype(np.float32) / (SS * SS))
blur = lambda a: nd.gaussian_filter(a, .6)
w, sand, park = map(blur, out)
old = px.astype(np.float32) / 255
nw = np.maximum(old[..., 0], w); n0, n1 = (old[..., 0] > .5).sum(), (nw > .5).sum()
px[..., 0] = (nw * 255 + .5).clip(0, 255)
px[..., 1] = (np.maximum(old[..., 1], sand) * (1 - nw) * 255 + .5).clip(0, 255)
px[..., 2] = (np.maximum(old[..., 2] * .55, park) * 255 + .5).clip(0, 255)
px[..., 3] = np.where(nw > .5, 128, px[..., 3])
open(sys.argv[3], 'wb').write(d[:24] + px.tobytes())
print(W, H, 'water cells', n0, '->', n1, 'park', (park > .5).sum(), 'sand', (sand > .5).sum())
