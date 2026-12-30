# Preview pictures made by the game-side code itself: tools\vimap\hooktest runs the patched ViMinimap.dll's own
# Renderer.Render outside the game (map picture through ViMap3D + vimap.dll, then the route, opacity, marker and north badge
# exactly as the game would draw them). No presenter, blips or frosted glass.
#   python truepreviews.py <b12 work folder> <baked data folder> <out folder>
import os, subprocess, sys, shutil
from PIL import Image, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
B, DATA, OUT = [os.path.abspath(p) for p in sys.argv[1:4]]
HOOK = os.path.join(HERE, 'hooktest', 'bin', 'Release', 'hooktest.exe')
NEW, OLD = os.path.join(B, 'jit', 'new', 'ViMinimap.dll'), os.path.join(B, 'jit', 'old', 'ViMinimap.dll')
BRIDGE = os.path.join(B, 'stage', 'scripts', 'ViMap3D.dll')
BASE = os.path.join(B, 'run', 'off', 'MiniMap.settings')       # the settings file as installed today
WORK = os.path.join(B, 'true'); os.makedirs(WORK, exist_ok=True); os.makedirs(OUT, exist_ok=True)
SHOT = Image.open(os.path.join(HERE, '..', '..', 'screenshots', 'day-drive.jpg')).convert('RGB').crop((380, 792, 750, 1000))
R = lambda n: os.path.join(DATA, n + '.route.txt')
PLACES = {
    'vinewood': (247.5, -173.5, -21.8, R('downtown')), 'alta': (187.5, -338.8, -2.5, R('downtown')), 'legion': (269.0, -885.8, -19.8, R('downtown')),
    'rockford': (-744.3, -97.3, -62.9, R('rockford')), 'mirror': (1043.8, -523.8, -76.9, R('mirror')), 'hills': (-683.3, 489.8, -74.7, R('hills')),
    'sandy': (1855.5, 3726.8, -59.7, R('sandy')), 'grove': (28.8, -1876.3, 50.0, R('grove')), 'paleto': (-262.3, 6272.5, -45.0, R('paleto')),
    'sea': (-1490.0, -1390.0, 165.0, '-'), 'downtown': (197.5, -748.8, -20.0, R('downtown')),
}

def settings(name, **keys):
    d = os.path.join(WORK, 'set_' + name); os.makedirs(d, exist_ok=True)
    text = open(BASE, encoding='utf-8', errors='replace').read()
    lines = [l for l in text.splitlines() if l.split('=')[0].strip() not in keys]
    open(os.path.join(d, 'MiniMap.settings'), 'w', encoding='utf-8').write('\n'.join(lines + ['%s=%s' % kv for kv in keys.items()]) + '\n')
    return d
OFF = settings('off', CityMap=0)
ON = settings('on', CityMap=1)
SOFT = settings('soft', CityMap=1, CityColours=2, CityOutlines=30, CityShadows=42, CityHaze=75)
GPS = settings('gps', CityMap=1, CityColours=1)
FRONT = settings('front', CityMap=1, CityRouteBehind=0)

def run(name, place, sets, dll=NEW, hour=12, unit=3.0, more=()):
    x, y, h, route = PLACES[place]; out = os.path.join(WORK, name + '.png')
    r = subprocess.run([HOOK, dll, BRIDGE if dll == NEW else '-', sets, out, str(x), str(y), str(h), str(unit), str(hour), route] + list(more), capture_output=True, text=True)
    if r.returncode != 0 or not os.path.isfile(out): raise SystemExit('hooktest failed for %s: %s %s' % (name, r.stdout[-400:], r.stderr[-400:]))
    if dll == NEW and sets != OFF and 'bound: True' not in r.stdout: raise SystemExit('city map not used for %s: %s' % (name, r.stdout[-300:]))
    im = Image.open(out).convert('RGBA'); night = hour >= 20 or hour < 6
    bg = SHOT.resize(im.size, Image.BICUBIC)
    if night: bg = Image.eval(bg, lambda v: int(v * 0.32))
    bg = bg.convert('RGBA'); bg.alpha_composite(im); return bg.convert('RGB')

def font(px, bold=True):
    for f in (('segoeuib.ttf', 'arialbd.ttf') if bold else ('segoeui.ttf', 'arial.ttf')):
        try: return ImageFont.truetype(f, px)
        except OSError: pass
    return ImageFont.load_default()

def sheet(path, title, rows, note=None, cols=2):
    cw, ch = rows[0][1].size; gap = 26; top = 96; lab = 44; nrows = (len(rows) + cols - 1) // cols
    W = cols * cw + (cols + 1) * gap; H = top + nrows * (ch + lab + gap) + (54 if note else 10)
    im = Image.new('RGB', (W, H), (18, 18, 22)); dr = ImageDraw.Draw(im)
    dr.text((gap, 26), title, font=font(40), fill=(255, 255, 255))
    for i, (label, pic) in enumerate(rows):
        x = gap + (i % cols) * (cw + gap); y = top + (i // cols) * (ch + lab + gap)
        im.paste(pic, (x, y)); dr.text((x + 2, y + ch + 8), label, font=font(24, False), fill=(214, 214, 222))
    if note: dr.text((gap, H - 44), note, font=font(21, False), fill=(150, 150, 160))
    im.save(path); print('wrote', path)

NAMES = {'vinewood': 'Vinewood', 'alta': 'Downtown, Alta Street', 'legion': 'Legion Square', 'rockford': 'Rockford Hills', 'mirror': 'Mirror Park',
         'hills': 'Vinewood Hills', 'sandy': 'Sandy Shores', 'grove': 'Grove Street', 'paleto': 'Paleto Bay', 'sea': 'Vespucci Beach', 'downtown': 'FIB plaza'}
NOTE = 'Drawn by the patched minimap code itself, run outside the game: real route, marker, badge and opacity. Not yet seen in the game.'
NOTE2 = 'Drawn by the patched minimap code, run outside the game; not yet seen in the game. Beta 11 is shown without its water and sand.'
rows = []
for p in ('vinewood', 'alta', 'legion', 'rockford', 'mirror', 'grove'):
    rows += [(NAMES[p] + ': beta 11', run('old_' + p, p, OFF, OLD)), (NAMES[p] + ': new', run('new_' + p, p, ON))]
sheet(os.path.join(OUT, '10 same street, old and new (game code).png'), 'Same street, beta 11 and the new map', rows, NOTE2)
rows = []
for p in ('hills', 'sandy', 'paleto', 'downtown'):
    rows += [(NAMES[p] + ': beta 11', run('old_' + p, p, OFF, OLD)), (NAMES[p] + ': new', run('new_' + p, p, ON))]
sheet(os.path.join(OUT, '11 hills and country, old and new (game code).png'), 'Hills, country and the FIB plaza, beta 11 and the new map', rows, NOTE2)
sheet(os.path.join(OUT, '12 night, wanted, height, colours (game code).png'), 'Night, wanted, height view and colours, through the game code', [
    ('Night, beta 11', run('old_night', 'vinewood', OFF, OLD, hour=23)), ('Night, new (50% see-through at night, as today)', run('new_night', 'vinewood', ON, hour=23)),
    ('Night, Rockford Hills, new', run('new_night_rock', 'rockford', ON, hour=23)), ('Night, Sandy Shores, new', run('new_night_sandy', 'sandy', ON, hour=23)),
    ('Night, colours B (GPS)', run('new_night_gps', 'vinewood', GPS, hour=23)), ('Night, new, map 70% solid (MapOpacityNight=70)', run('new_night_70', 'vinewood', ON, hour=23, more=('s:_viOpNight=70',))),
    ('Wanted, police told: today\'s tint on the new map', run('want_1', 'vinewood', ON, more=('s:_viStarMode=1', 't:Stars=2', 't:WantedMs=9000'))), ('Wanted, pursuit', run('want_2', 'vinewood', ON, more=('s:_viStarMode=2', 't:Stars=2', 't:WantedMs=9000'))),
    ('Height view, 60 m up (a roof): beta 11', run('alt_old', 'vinewood', OFF, OLD, more=('s:_viAltGathered=1', 's:_viAltOver=60', 's:_viAltNow=60'))), ('Height view, 60 m up: new (stays solid; beta 11 goes pale)', run('alt_new', 'vinewood', ON, more=('s:_viAltGathered=1', 's:_viAltOver=60', 's:_viAltNow=60'))),
    ('Colours A (live)', run('col_a', 'vinewood', ON)), ('Colours B (GPS)', run('col_b', 'vinewood', GPS)),
    ('Colours C (soft)', run('col_c', 'vinewood', SOFT)), ('Colours C, map 55% solid (MapOpacity=55; GTA VI: 50)', run('col_c_see', 'vinewood', SOFT, more=('s:_viOpDay=55',))),
    ('Route behind buildings 70% hidden (default)', run('route_behind', 'legion', ON)), ('Route always on top (CityRouteBehind=0)', run('route_front', 'legion', FRONT))], NOTE)
