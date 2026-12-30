"""The pause map's ground tiles in the city minimap's style, baked straight down with the minimap's own renderer.
    python citytiles.py <data folder> <out folder> [name ...]      (names: h_0_0, m_7_3, z_16_5 ...; none = all)
Same names, sizes, gutters and cells as the tiles in vix_maphd / vix_mm_ / vix_mz_; night ones get an n (hn_, mn_, zn_)."""
import os, re, subprocess, sys
from PIL import Image, ImageChops, ImageFilter
ROOT = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..')); D, O = map(os.path.abspath, sys.argv[1:3]); os.makedirs(O + '/t', exist_ok=True)
K, X0, YT = 8.724844, -4118.697, 8361.491; src = open(ROOT + '/src/ViMap3D/Scene.cs', encoding='utf-8').read()
def mask(n): return ''.join(re.findall(r'"([01]+)"', src[src.index('string ' + n):src.index(';', src.index('string ' + n))]))
mm, zm = mask('MidMask'), mask('CellMask')
def opensea(im, name, night):
    """North Yankton stands out at sea in the game's world. Where today's tile has nothing but open sea for 100 m around: sea."""
    old = Image.open(f'{ROOT}/build/c7_hd2/vi_tiles/{name}.png').convert('RGB').resize((512, 512), Image.BOX)
    d = ImageChops.difference(old, Image.new('RGB', old.size, (54, 142, 166))).split(); d = ImageChops.lighter(ImageChops.lighter(d[0], d[1]), d[2])
    m = d.point(lambda v: 255 if v <= 6 else 0).filter(ImageFilter.MinFilter(23)).resize(im.size, Image.NEAREST)
    im.paste((26, 66, 98) if night else (120, 160, 166), mask=m)
T = [('h', r, c, 2048, 512, 2048 / 516, 8 * 2048 / 2048 * 0 + 2) for r in range(3) for c in range(2)]
T += [('m', i // 8, i % 8, 1024, 128, 7.875, 8 / 7.875) for i in range(96) if mm[i] == '1'] + [('z', i // 16, i % 16, 1024, 64, 15.75, 8 / 15.75) for i in range(384) if zm[i] == '1']
want = set(sys.argv[3:]); T = [t for t in T if not want or '%s_%d_%d' % t[:3] in want]
C = 512; lines = []
for p, r, c, px, u, ppu, gut in T:
    s = ppu / K; hm = 38
    for n in (0, 1):
        for j in range(px // C):
            for i in range(px // C):
                mx = c * u - gut + (i + .5) * C / ppu; my = r * u - gut + (j + .5) * C / ppu
                lines.append(f"{p}{'n' if n else ''}_{r}_{c}.{j}.{i} x={mx * K + X0:.3f} y={YT - my * K:.3f} heading=0 s={s:.6f} pw={C} ph={C} ortho=1 tilt=0 persp=0 lift=0 haze=0 sink0=-2 sink1=-1 night={n} ss=4 hmax={hm} shadow=0.30 outline={1 if p != 'h' else .7}")
jobs = [lines[k::2] for k in range(2)]; ps = []
for k, l in enumerate(jobs):
    f = f'{O}/t/s{k}.txt'; open(f, 'w').write('\n'.join(l)); ps.append(subprocess.Popen([ROOT + '/tools/vimap/bin/preview.exe', D, O + '/t', f], stdout=open(f + '.log', 'w')))
assert all(p.wait() == 0 for p in ps)
for p, r, c, px, u, ppu, gut in T:
    for n in ('', 'n'):
        im = Image.new('RGB', (px, px))
        for j in range(px // C):
            for i in range(px // C):
                f = f'{O}/t/{p}{n}_{r}_{c}.{j}.{i}.bmp'; im.paste(Image.open(f), (i * C, j * C)); os.remove(f)
        if p == 'h': opensea(im, f'h_{r}_{c}', n)
        im.save(f'{O}/{p}{n}_{r}_{c}.png', compress_level=1)
print(len(T) * 2, 'tiles')
