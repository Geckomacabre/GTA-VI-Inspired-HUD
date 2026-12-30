# Makes the preview pictures of the 3D minimap: runs the renderer (bin/preview.exe) for a list of shots, then dresses each
# picture the way the HUD shows it (rounded panel over the game, marker, north badge) and lays them out on labelled sheets.
#   python previews.py <baked data folder> <out folder> [folder of crops from real GTA VI footage, for sheets 03 and 09]
import os, subprocess, sys, math
from PIL import ImageOps, Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
DATA, OUT = sys.argv[1], sys.argv[2]
WORK = os.path.join(DATA, 'shots'); os.makedirs(WORK, exist_ok=True); os.makedirs(OUT, exist_ok=True)
SHOTS = os.path.join(HERE, '..', '..', 'screenshots')
U = 2.0                      # pictures are made at twice the 1080p size: 604 x 337
PW, PH = int(302 * U), int(168.5 * U)
ZOOM = 2.58 * 1.5 * U        # the minimap's default on-foot zoom, pixels a metre
R = lambda n: os.path.join(DATA, n + '.route.txt')

PLACES = {
    'downtown': dict(x=197.5, y=-748.8, heading=-20.0, route=R('downtown')),
    'vinewood': dict(x=247.5, y=-173.5, heading=-21.8, route=R('downtown')),
    'beach':    dict(x=-1438.0, y=-1008.8, heading=-139.8, route=R('beach')),
    'sea':      dict(x=-1490.0, y=-1390.0, heading=165.0),
    'canals':   dict(x=-1276.5, y=-1241.8, heading=-160.0, route=R('beach')),
    'hills':    dict(x=-683.3, y=489.8, heading=-74.7, route=R('hills')),
    'sandy':    dict(x=1855.5, y=3726.8, heading=-59.7, route=R('sandy')),
    'grove':    dict(x=28.8, y=-1876.3, heading=50.0, route=R('grove')),
    'paleto':   dict(x=-262.3, y=6272.5, heading=-45.0, route=R('paleto')),
    'mirror':   dict(x=1043.8, y=-523.8, heading=-76.9, route=R('mirror')),
    'rockford': dict(x=-744.3, y=-97.3, heading=-62.9, route=R('rockford')),
    'pillbox':  dict(x=292.0, y=-505.5, heading=-20.0, route=R('downtown')),
    'legion':   dict(x=269.0, y=-885.8, heading=-19.8, route=R('downtown')),
    'alta':     dict(x=187.5, y=-338.8, heading=-2.5, route=R('downtown')),
    'freeway':  dict(x=-430.5, y=-1849.0, heading=122.9, route=R('freeway')),
    'south':    dict(x=-98.3, y=-1272.8, heading=136.8, route=R('freeway')),
}
shots = {}
def shot(name, place, **kw):
    d = dict(PLACES[place]); d.update(pw=PW, ph=PH, s=ZOOM, routew=5.0 * U); d.update(kw); shots[name] = d

def render():
    path = os.path.join(WORK, 'shots.txt')
    with open(path, 'w') as f:
        for n, d in shots.items():
            parts = [n]
            for k, v in d.items():
                if k.startswith('_'): continue
                if k == 'route': v = '@' + v if v else None
                if v is None: continue
                parts.append('%s=%s' % (k, ','.join(str(c) for c in v) if isinstance(v, (tuple, list)) else v))
            f.write(' '.join(parts) + '\n')
    r = subprocess.run([os.path.join(HERE, 'bin', 'preview.exe'), DATA, WORK, path], capture_output=True, text=True)
    print(r.stdout[-400:])
    if r.returncode: raise SystemExit('renderer failed')

def font(px, bold=True):
    for n in (['segoeuib.ttf', 'arialbd.ttf'] if bold else ['segoeui.ttf', 'arial.ttf']):
        try: return ImageFont.truetype(n, px)
        except Exception: pass
    return ImageFont.load_default()

def backdrop(w, h, night, seed):
    # plain road from one of the mod's own screenshots, as the game shows through the panel
    src = Image.open(os.path.join(SHOTS, 'day-drive.jpg')).convert('RGB')
    x = 372 + (seed * 37) % 40; y = 772
    b = src.crop((x, y, x + 300, y + 190)).resize((w, h), Image.BICUBIC).filter(ImageFilter.GaussianBlur(1.2))
    if night > 0.25: b = Image.eval(b, lambda v: int(v * (1 - 0.62 * min(1.0, night))))
    return b

def dress(name, d, pad=None, opacity=None, frost=0.0, under=None):
    """the map picture as the HUD shows it: rounded, see-through, with the marker and the north badge"""
    m = Image.open(os.path.join(WORK, name + '.bmp')).convert('RGB'); w, h = m.size; u = w / 302.0
    pad = int(14 * u) if pad is None else pad; night = d.get('night', 0)
    if opacity is None: opacity = 0.85 + (0.50 - 0.85) * min(1.0, max(0.0, night))       # the game's MapOpacity 85 by day, MapOpacityNight 50
    W, H = w + 2 * pad, h + 2 * pad
    bg = under.copy() if under is not None else backdrop(W, H, night, sum(map(ord, name)))
    S = 3; big = Image.new('L', (w * S, h * S), 0)
    ImageDraw.Draw(big).rounded_rectangle((0, 0, w * S - 1, h * S - 1), radius=int(16 * u * S), fill=255)
    mask = big.resize((w, h), Image.LANCZOS)
    under = bg.crop((pad, pad, pad + w, pad + h))
    if frost > 0: under = Image.blend(under, under.filter(ImageFilter.GaussianBlur(10 * u)), 1.0)
    panel = Image.blend(under, m, opacity)
    bg.paste(panel, (pad, pad), mask)
    # border, marker, north
    ov = Image.new('RGBA', (W * S, H * S), (0, 0, 0, 0)); dr = ImageDraw.Draw(ov)
    dr.rounded_rectangle((pad * S, pad * S, (pad + w) * S - 1, (pad + h) * S - 1), radius=int(16 * u * S), outline=(255, 255, 255, 105), width=max(2, int(1.0 * u * S)))
    ax, ay = (pad + w / 2) * S, (pad + h * d.get('anchor', 0.85)) * S; r = 9 * u * S
    dr.ellipse((ax - r, ay - r, ax + r, ay + r), fill=(22, 22, 26, 255), outline=(255, 255, 255, 60), width=max(1, int(0.6 * u * S)))
    a = r * 0.62; dr.polygon([(ax, ay - a), (ax + a * 0.78, ay + a * 0.72), (ax, ay + a * 0.34), (ax - a * 0.78, ay + a * 0.72)], fill=(255, 255, 255, 255))
    # north: where the ray from the marker toward north leaves the panel
    th = math.radians(d['heading']); nx, ny = math.sin(th), -math.cos(th)      # screen direction of north (map turned by the heading)
    t = 1e9
    for (px0, py0, qx, qy) in ((pad * S, 0, 1, 0), ((pad + w) * S, 0, 1, 0), (0, pad * S, 0, 1), (0, (pad + h) * S, 0, 1)):
        if qx and abs(nx) > 1e-6:
            k = (px0 - ax) / nx
            if k > 0: t = min(t, k)
        if qy and abs(ny) > 1e-6:
            k = (py0 - ay) / ny
            if k > 0: t = min(t, k)
    bx, by = ax + nx * t, ay + ny * t; br = 7.2 * u * S
    dr.ellipse((bx - br, by - br, bx + br, by + br), fill=(12, 12, 14, 255))
    f = font(int(9.5 * u * S)); tb = dr.textbbox((0, 0), 'N', font=f)
    dr.text((bx - (tb[0] + tb[2]) / 2, by - (tb[1] + tb[3]) / 2), 'N', font=f, fill=(255, 255, 255, 255))
    bg = Image.alpha_composite(bg.convert('RGBA'), ov.resize((W, H), Image.LANCZOS)).convert('RGB')
    return bg

def sheet(path, title, rows, note=None, cols=None):
    """rows: list of (label, image); laid out left to right"""
    cols = cols or (2 if len(rows) > 3 or len(rows) == 2 else len(rows)); cw, ch = rows[0][1].size
    gap = 26; top = 96; lab = 44; nrows = (len(rows) + cols - 1) // cols
    W = cols * cw + (cols + 1) * gap; H = top + nrows * (ch + lab + gap) + (54 if note else 10)
    im = Image.new('RGB', (W, H), (18, 18, 22)); dr = ImageDraw.Draw(im)
    dr.text((gap, 26), title, font=font(40), fill=(255, 255, 255))
    for i, (label, pic) in enumerate(rows):
        x = gap + (i % cols) * (cw + gap); y = top + (i // cols) * (ch + lab + gap)
        im.paste(pic, (x, y)); dr.text((x + 2, y + ch + 8), label, font=font(24, False), fill=(214, 214, 222))
    if note: dr.text((gap, H - 44), note, font=font(21, False), fill=(150, 150, 162))
    im.save(path); print('wrote', path)

# ---------------------------------------------------------------- the shots
RED, BLUE = (108 / 255, 36 / 255, 50 / 255), (38 / 255, 76 / 255, 140 / 255)        # measured from GTA VI recordings (flood on screen about 112,44,57 and 50,84,140)
for p in PLACES: shot('day_' + p, p)
shot('day_freeway', 'freeway', s=ZOOM * 0.75); shot('day_south', 'south', s=ZOOM * 0.75)
for n, v in (('dusk', 0.5), ('night', 1.0)):
    shot(n + '_downtown', 'downtown', night=v); shot(n + '_beach', 'beach', night=v)
shot('night_hills', 'hills', night=1.0); shot('night_sandy', 'sandy', night=1.0); shot('night_rockford', 'rockford', night=1.0); shot('dusk_rockford', 'rockford', night=0.5)
shot('want_blue', 'canals', flood=BLUE + (0.88,)); shot('want_red', 'canals', flood=RED + (0.88,))
shot('want_blue_soft', 'canals', flood=BLUE + (0.55,)); shot('want_red_soft', 'canals', flood=RED + (0.55,))
# choices
shot('h_flat', 'rockford', hmax=0.5, shadow=0); shot('h_low', 'rockford', hmax=14); shot('h_default', 'rockford'); shot('h_tall', 'rockford', hmax=90, persp=0.6)
shot('soft_sea', 'sea', pal=2, outline=0.3, shadow=0.42, haze=0.75); shot('pal_soft', 'vinewood', pal=2, outline=0.3, shadow=0.42, haze=0.75); shot('soft_beach', 'beach', pal=2, outline=0.3, shadow=0.42, haze=0.75); shot('soft_sandy', 'sandy', pal=2, outline=0.3, shadow=0.42, haze=0.75);
shot('pal_live', 'vinewood'); shot('pal_gps', 'vinewood', pal=1); shot('pal_live_n', 'vinewood', night=1.0); shot('pal_gps_n', 'vinewood', pal=1, night=1.0)
shot('cam_now', 'paleto'); shot('cam_vi', 'paleto', anchor=0.777, tk=0.657, s=ZOOM * 1.47); shot('cam_vi_far', 'paleto', anchor=0.777, tk=0.657); shot('cam_wide', 'paleto', s=ZOOM * 0.55)
shot('fx_all', 'hills'); shot('fx_noshadow', 'hills', shadow=0); shot('fx_nooutline', 'hills', outline=0); shot('fx_nohaze', 'hills', haze=0, hill=0)
MW, MH = 290, 160
shot('mock', 'vinewood', pw=MW, ph=MH, s=2.58 * MW / 201.33, routew=5.0 * MW / 302)
shot('after', 'vinewood', s=ZOOM * 0.8)
render()
D = lambda n, **k: dress(n, shots[n], **k)

sheet(os.path.join(OUT, '01 places by day.png'), 'New 3D minimap: Los Santos by day', [
    ('Downtown (Alta Street), on foot', D('day_alta')), ('Legion Square, on foot', D('day_legion')), ('Grove Street, on foot', D('day_grove')),
    ('Vinewood, on foot', D('day_vinewood')), ('Rockford Hills, on foot', D('day_rockford')), ('Mirror Park, on foot', D('day_mirror')),
    ('Del Perro beach, on foot', D('day_beach')), ('Vespucci Beach, at the water', D('day_sea')), ('Vinewood Hills, on foot', D('day_hills')),
    ('Sandy Shores, on foot', D('day_sandy')), ('Paleto Bay, on foot', D('day_paleto')), ('South Los Santos, driving (zoomed out)', D('day_south'))],
    'Offline pictures at twice the 1080p size. Buildings are the game\'s own far-distance models (plain blocks where it has none). The thin route is a stand-in: sheets 10 to 12 show the game\'s own.', cols=3)
sheet(os.path.join(OUT, '02 day, dusk, night.png'), 'Day, dusk and night', [
    ('Day', D('day_rockford')), ('Dusk (the fade)', D('dusk_rockford')), ('Night', D('night_rockford')),
    ('Day', D('day_beach')), ('Dusk (the fade)', D('dusk_beach')), ('Night', D('night_beach')),
    ('Night, Vinewood Hills', D('night_hills')), ('Night, Sandy Shores', D('night_sandy')), ('Night, FIB plaza', D('night_downtown'))], cols=3)
REF = sys.argv[3] if len(sys.argv) > 3 else ''   # optional: a folder of crops from real GTA VI footage (sheets 03 and 09)
def refw(n):
    a = D('want_blue'); im = Image.open(os.path.join(REF, n)).convert('RGB'); return ImageOps.fit(im, (a.width, a.height), Image.LANCZOS)
wrows = [('GTA VI (recording): police told', refw('w_f_061.png')), ('GTA VI (recording): pursuit', refw('w_f_096.png'))] if os.path.isfile(os.path.join(REF, 'w_f_061.png')) else []
sheet(os.path.join(OUT, '03 wanted.png'), 'Wanted: GTA VI\'s flood (idea, not built)', wrows + [
    ('A. Idea: full flood, colours matched to the recording', D('want_blue')), ('A. Idea: pursuit', D('want_red')),
    ('B. Idea: softer, streets kept readable', D('want_blue_soft')), ('B. Idea: softer, pursuit', D('want_red_soft'))],
    'Not built. The staged build keeps today\'s wanted colours (sheet 12). Say A or B and I build it, with a switch back.', cols=2)
sheet(os.path.join(OUT, '04 choice - building height.png'), 'Choice: how tall the buildings stand', [
    ('A. Flat (footprints only)', D('h_flat')), ('B. Low', D('h_low')), ('C. Default', D('h_default')), ('D. Tall, stronger perspective', D('h_tall'))],
    'Towers are always squeezed under a ceiling so they cannot cover the map. A building you stand in or right against lies flat so it cannot hide you.')
sheet(os.path.join(OUT, '05 choice - colours.png'), 'Choice: colours', [
    ('A. Live: slate buildings, clear lines', D('pal_live')), ('B. GPS: white streets, teal water (the IV fork\'s colours)', D('pal_gps')),
    ('C. Soft: paler, faint outlines, softer shadows', D('pal_soft')), ('C with a frosted panel (idea, not built; sheet 09)', D('pal_soft', opacity=0.62, frost=1)),
    ('Night, A and C', D('pal_live_n')), ('Night, B (nearly the same by design)', D('pal_gps_n'))], cols=2)
sheet(os.path.join(OUT, '06 choice - camera.png'), 'Choice: camera', [
    ('A. As now: marker 85% down, about 78 m across at your feet', D('cam_now')), ('B. Not built: IV fork\'s camera, 78% down, 1.5x closer', D('cam_vi')),
    ('C. Not built: that camera at today\'s zoom', D('cam_vi_far')), ('D. Not built: today\'s camera zoomed out (x0.55)', D('cam_wide'))],
    'GTA VI\'s own marker sits about 78% down (measured), so B or C is the closer match. Only A is in the staged build.')
sheet(os.path.join(OUT, '07 choice - effects.png'), 'Each effect has its own switch', [
    ('All on', D('fx_all')), ('No shadows', D('fx_noshadow')), ('No outlines', D('fx_nooutline')), ('No haze, no hill shading', D('fx_nohaze'))])

# the new map where the old one sits in one of the mod's own screenshots, at its real size
scr = Image.open(os.path.join(SHOTS, 'day-drive.jpg')).convert('RGB'); pad = 14
box = (42 - pad, 818 - pad, 42 + MW + pad, 818 + MH + pad)
clean = scr.copy(); patch = scr.crop((380, 792, 750, 1000)).resize((MW + 2 * pad + 60, MH + 2 * pad + 110))
pm = Image.new('L', patch.size, 0); ImageDraw.Draw(pm).rectangle((14, 14, patch.width - 15, patch.height - 15), fill=255); pm = pm.filter(ImageFilter.GaussianBlur(7))
clean.paste(patch.filter(ImageFilter.GaussianBlur(0.6)), (box[0] - 30, box[1] - 80), pm)        # paint road over the old minimap and its icons
new = dress('mock', shots['mock'], pad=pad, under=clean.crop(box)); out = clean.copy(); out.paste(new, (box[0], box[1]))
both = Image.new('RGB', (scr.width, scr.height * 2 + 150), (18, 18, 22)); dr = ImageDraw.Draw(both)
dr.text((26, 16), 'In the game, at its real size (mock: the picture is pasted into a screenshot)', font=font(40), fill=(255, 255, 255))
both.paste(out, (0, 80)); dr.text((26, 80 + scr.height + 8), 'Above: the new map. Below: the same screenshot as it is today.', font=font(26, False), fill=(214, 214, 222))
both.paste(scr, (0, 80 + scr.height + 60)); both.save(os.path.join(OUT, '08 in the game, real size (mock).png')); print('wrote 08')

old = Image.open(os.path.join(SHOTS, 'minimap.jpg')).convert('RGB').crop((36, 60, 716, 452)); a = D('after')
old = ImageOps.fit(old, (a.width, a.height), Image.LANCZOS, centering=(0.5, 0.0))
sheet(os.path.join(OUT, '00 before and after.png'), 'Before and after', [('Before: the minimap in beta 11 (plain blocks)', old), ('After: the game\'s own buildings, shadows, haze, sharp roads', a)],
      'Not the same street: the left picture is one of the mod\'s published screenshots.')

# beside the real thing: frames of GTA VI's own minimap (the author's recordings) next to ours
REF = sys.argv[3] if len(sys.argv) > 3 else ''   # optional: a folder of crops from real GTA VI footage (sheets 03 and 09)
if os.path.isdir(REF):
    def ref(n, box):
        im = Image.open(os.path.join(REF, n)).convert('RGB').crop(box); a = D('day_vinewood')
        return im.resize((a.width, a.height), Image.LANCZOS)
    sheet(os.path.join(OUT, '09 next to the real GTA VI.png'), 'Next to GTA VI\'s own minimap', [
        ('GTA VI (recording): town, driving', ref('rec1_25.png', (20, 40, 1040, 640))), ('Ours, colours A on today\'s panel (85% solid, no blur)', D('day_vinewood')),
        ('GTA VI (recording): town by the sea', ref('rec1_30.png', (20, 40, 1040, 640))), ('Ours, colours C (soft), frosted panel (not built)', D('pal_soft', opacity=0.62, frost=1)),
        ('GTA VI (recording): beach, on foot', ref('r3_1.png', (90, 100, 1080, 690))), ('Ours, shore, colours C, frosted panel (not built)', D('soft_sea', opacity=0.62, frost=1))],
        'GTA VI blurs the game behind a half see-through panel. Ours cannot yet: that needs a blur step in the presenter plugin, which is not built.', cols=2)
