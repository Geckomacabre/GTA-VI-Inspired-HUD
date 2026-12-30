"""Light glows, drawn clean-room from measured numbers: no picture, frame or pixel of the game's goes in.

The game has short looping "light card" videos for its flashing lights (GTA VI's 512 x 512 FFX clips). They were
used only as a measuring reference, the way the trailer was for police.py: what each glow's colours are, where its
blobs sit and how big they are, and how its brightness moves over time. The numbers are below; this draws new
frames from them with numpy: soft Gaussian blobs of light, a little slow drift, added up and put through the same
film tone curve as police.py (bright blue goes cyan-white, bright red pink-white, the two together violet-white).

  glow_police_000..024   the police glow: blue and red taking turns, 2 cycles of 0.417 s at 30 fps (25 frames).
      Measured (clip 081): a cycle of 0.417 s; red lit for ~5 of every 12.5 frames, blue the other ~8; blue about
      1.6x as strong as red; blue's centre at (0.28, 0.38) of the card, red's at (0.53, 0.49); spread (sigma) blue
      0.20 x 0.23, red 0.30 x 0.26 of the card; colours red (185, 40, 55), blue (38, 54, 188).
      Not drawn by any script: PoliceLights keeps its own Round (the trailer's) and Wide lights unchanged.
  heli_light_000..149    a helicopter's light, the measured 5 s loop at 30 fps (the mod gets every other frame at 64 px:
      --mod). ViExtras HeliLights draws it towards a police helicopter. Measured (clip 078): a red glow brightest near the bottom (rows rise from
      ~0.07 a fifth of the way down to ~0.43 at 0.85), even across the middle 25-75 %, core (214, 56, 62), its red
      flickering all the time (strongest beat 5 Hz); a small grey-white patch at the base nearly all the time, brightest
      for 1-3 frames at frames 42, 66-68 and 144-146 of the loop.

Every picture is 128 x 128, light over black stored as colour + alpha (alpha = the strongest channel), so drawn over
the scene it adds light, as police.py's pictures do.

    python tools/render/glowfx.py                      -> build/glowfx (glow_police_*), for review only
    python tools/render/glowfx.py --heli <folder>      -> also the helicopter light frames, into <folder>
    python tools/render/glowfx.py --mod                -> scripts/ViExtras/Art: heli_light_* + manifest_helilight.txt
Only the helicopter light goes into the mod (ViExtras HeliLights); the police glow stays a review render.
"""
import argparse
import math
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.environ.get('VI_ART_OUT') or os.path.join(ROOT, 'build', 'glowfx')   # review renders: not the mod
N = 128
FPS = 30.0

# ---- measured (see above) ----
POLICE_PERIOD = 0.417
POLICE_RED_SHARE = 5.0 / 12.5
POLICE_BLUE_GAIN = 1.6
POLICE_RED = (185, 40, 55)
POLICE_BLUE = (38, 54, 188)
POLICE_RED_AT, POLICE_RED_SIG = (0.60, 0.48), (0.09, 0.17)
POLICE_BLUE_AT, POLICE_BLUE_SIG = (0.40, 0.44), (0.12, 0.15)
FLARE_CORE = (214, 56, 62)
FLARE_FLICKER, FLARE_HZ = 0.09, 5.0


def aces(x):
    a, b, c, d, e = 2.51, 0.03, 2.43, 0.59, 0.14
    return np.clip((x * (a * x + b)) / (x * (c * x + d) + e), 0.0, 1.0)


YS, XS = np.mgrid[0:N, 0:N] / (N - 1.0)


def blob(at, sig, gain=1.0):
    return gain * np.exp(-(((XS - at[0]) / sig[0]) ** 2 + ((YS - at[1]) / sig[1]) ** 2) * 0.5)


def smooth_noise(t, seed, rate=1.3):
    """A slow, smooth wobble in -1..1 (sums of incommensurate sines: no pixels, no randomness between runs)."""
    return (math.sin(2 * math.pi * rate * t + seed) * 0.6 + math.sin(2 * math.pi * rate * 2.37 * t + seed * 1.7) * 0.4)


def edge(phase, start, end, soft=0.06):
    """1 inside [start, end) of a cycle, with soft edges (a lamp doesn't switch in zero time)."""
    def ramp(x):
        return min(1.0, max(0.0, x / soft))
    if start <= phase < end:
        return min(ramp(phase - start), ramp(end - phase))
    return 0.0


def to_rgba(light):
    rgb = aces(light * 1.35)
    a = rgb.max(axis=2)
    out = np.zeros((N, N, 4), np.uint8)
    safe = np.where(a > 1e-4, a, 1.0)[..., None]
    out[..., :3] = np.clip(rgb / safe * 255, 0, 255).astype(np.uint8)
    out[..., 3] = np.clip(a * 255, 0, 255).astype(np.uint8)
    # transparent pixels keep a light colour, not black (no dark rims when filtered)
    out[..., :3][out[..., 3] == 0] = (120, 80, 160)
    return Image.fromarray(out, 'RGBA')


def police_frames():
    frames = []
    count = int(round(2 * POLICE_PERIOD * FPS))   # 25: two whole cycles, so the loop is seamless
    red_c = np.array(POLICE_RED, float) / 255
    blue_c = np.array(POLICE_BLUE, float) / 255
    for f in range(count):
        t = f / FPS
        phase = (t / POLICE_PERIOD) % 1.0
        r = 0.10 + 0.90 * edge(phase, 0.0, POLICE_RED_SHARE)
        b = 0.18 + 0.82 * edge(phase, POLICE_RED_SHARE, 1.0)
        dr = smooth_noise(t, 0.7) * 0.025
        db = smooth_noise(t, 2.1) * 0.025
        R = blob((POLICE_RED_AT[0] + dr, POLICE_RED_AT[1] - dr), POLICE_RED_SIG) * r * 0.8
        B = blob((POLICE_BLUE_AT[0] + db, POLICE_BLUE_AT[1] + db), POLICE_BLUE_SIG) * b * POLICE_BLUE_GAIN
        light = R[..., None] * red_c + B[..., None] * blue_c
        frames.append(to_rgba(light * 0.95))
    return frames


# the helicopter light (clip 078): white strobe pops at these frames of its 5 s loop (30 fps), each 1-3 frames
HELI_WHITE = {42: 0.6, 66: 0.6, 67: 1.0, 68: 0.85, 144: 0.7, 145: 1.0, 146: 1.0, 147: 0.15}


def heli_frames():
    """A helicopter's anti-collision light: a red glow, bottom-heavy under a faint haze, flickering all the time,
    with short white strobe pops (1-3 frames) at the measured moments. 150 frames, the measured 5 s loop."""
    frames = []
    core = np.array(FLARE_CORE, float) / 255
    haze_c = np.array([0.42, 0.40, 0.44])
    body = np.exp(-((YS - 0.80) / 0.22) ** 2) * np.exp(-((XS - 0.48) / 0.30) ** 4)
    haze = np.exp(-((YS - 0.45) / 0.22) ** 2) * np.exp(-((XS - 0.48) / 0.26) ** 4)
    strobe = np.exp(-(((XS - 0.50) / 0.09) ** 2 + ((YS - 0.80) / 0.07) ** 2))
    for f in range(150):
        t = f / FPS
        k = 1.0 + 2.5 * FLARE_FLICKER * (0.7 * math.sin(2 * math.pi * FLARE_HZ * t) + 0.3 * math.sin(2 * math.pi * 8.0 * t + 1.0))
        w = HELI_WHITE.get(f, 0.0)
        white = 0.22 + 0.08 * math.sin(2 * math.pi * 1.2 * t) + 0.45 * w   # a grey-white patch at the base, brighter on the pops
        light = (body[..., None] * core * 0.75 * k + haze[..., None] * haze_c * 0.16
                 + strobe[..., None] * np.array([0.85, 0.85, 0.92]) * white)
        frames.append(to_rgba(light))
    return frames


def heli_mod(out):
    """The helicopter light for ViExtras' HeliLights: every other frame of the 5 s loop (15 fps, 75 frames), 64 px
    (it's a soft glow drawn far bigger, and 128 px x 150 frames would be 10 MB of uncompressed textures)."""
    frames = heli_frames()
    os.makedirs(out, exist_ok=True)
    with open(os.path.join(out, 'manifest_helilight.txt'), 'w', newline='\n') as m:
        m.write('# name  width height  boxX boxY  boxWidth boxHeight   (CSS px at 1080p)\n')
        m.write("# a police helicopter's light, drawn clean-room from measured numbers (tools/render/glowfx.py --mod); "
                "ViExtras HeliLights\n")
        for i in range(0, len(frames), 2):
            name = 'heli_light_%03d' % (i // 2)
            frames[i].resize((64, 64), Image.LANCZOS).save(os.path.join(out, name + '.png'))
            m.write('%s 64.00 64.00 0.00 0.00 64.00 64.00\n' % name)
    print(len(frames) // 2, 'helicopter light frames (64 px, 15 fps) ->', out)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--heli', help='also write the helicopter light frames into this folder')
    ap.add_argument('--mod', action='store_true', help='write the helicopter light for the mod: scripts/ViExtras/Art')
    a = ap.parse_args()
    if a.mod:
        heli_mod(os.environ.get('VI_ART_OUT') or os.path.join(ROOT, 'scripts', 'ViExtras', 'Art'))
        return
    os.makedirs(OUT, exist_ok=True)
    pf = police_frames()
    with open(os.path.join(OUT, 'manifest_glowfx.txt'), 'w', newline='\n') as m:
        m.write('# name  width height  boxX boxY  boxWidth boxHeight   (CSS px at 1080p)\n')
        m.write('# light glows drawn clean-room from measured numbers (tools/render/glowfx.py); PoliceLights Shape = Glow\n')
        for i, im in enumerate(pf):
            name = 'glow_police_%03d' % i
            im.save(os.path.join(OUT, name + '.png'))
            m.write('%s 128.00 128.00 0.00 0.00 128.00 128.00\n' % name)
    print(len(pf), 'police glow frames ->', OUT)
    if a.heli:
        os.makedirs(a.heli, exist_ok=True)
        for i, im in enumerate(heli_frames()):
            im.save(os.path.join(a.heli, 'heli_light_%03d.png' % i))
        print('150 helicopter light frames ->', a.heli)


if __name__ == '__main__':
    main()
