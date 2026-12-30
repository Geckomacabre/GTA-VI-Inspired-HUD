"""The screen-edge light glows, from the author's own clips of GTA VI's light movies (Desktop\\FX, 512 x 512, 5 s, 30 fps).

The author (2026-12-11) said which clip is which:
  movies_081  police (a siren car near you)                  -> fx_police_000..   ViExtras PoliceLights (Shape = Movie)
  movies_078  police helicopters                             -> heli_light_000..  ViExtras HeliLights (EdgeGlow)
  movies_039  the police being alerted (a crime reported)    -> fx_alert_000..    ViExtras AlertGlow
  movies_040  the police on their way (still far)            -> fx_far_000..      ViExtras AlertGlow
  movies_025  the police getting close                       -> fx_near_000..     ViExtras AlertGlow
  movies_041  alerted people where you shouldn't be, guards  -> fx_guard_000..    ViExtras ThreatRing (Glow)
(movies_042 is the same file as movies_025.)

Each clip: 15 fps (75 frames for the 5 s loop), SIZE x SIZE. The clips' grey canvas round the black (flat 128, 128, 128,
an export matte) is found in each frame (it changes shape), from the border inward over grey, and made black. Light over black is stored as colour + alpha (alpha = the strongest channel, colour divided by it), so
drawn over the scene with DRAW_SPRITE it adds light, as the other glows do.

    python tools/render/fx_movies.py [--src <folder of the clips>]   -> scripts/ViExtras/Art: the frames + manifests
Then the pictures go into the vihudfonts pack like all ViExtras art (tools/build_hudfonts_pack.py).
"""
import argparse
import glob
import os
import subprocess

import numpy as np
from PIL import Image
from scipy import ndimage

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
ART = os.path.join(ROOT, 'scripts', 'ViExtras', 'Art')
SRC = os.path.join(os.path.expanduser('~'), 'OneDrive', 'Desktop', 'FX')
FFMPEG = os.environ.get('FFMPEG', 'ffmpeg')
FPS = 15
FRAMES = 75
SIZE = 64          # soft light: 64 px scales up cleanly, and stays uncompressed A8R8G8B8 in the dictionary

# clip number -> (picture prefix, manifest group, what it is)
CLIPS = [
    ('081', 'fx_police_', 'fxpolice', 'police (a siren car near you); ViExtras PoliceLights, Shape = Movie'),
    ('078', 'heli_light_', 'helilight', "a police helicopter's light; ViExtras HeliLights, EdgeGlow"),
    ('039', 'fx_alert_', 'fxalert', 'the police being alerted (a crime reported); ViExtras AlertGlow'),
    ('040', 'fx_far_', 'fxalert', 'the police on their way, still far; ViExtras AlertGlow'),
    ('025', 'fx_near_', 'fxalert', 'the police getting close; ViExtras AlertGlow'),
    ('041', 'fx_guard_', 'fxguard', "alerted people where you shouldn't be, security guards; ViExtras ThreatRing, Glow"),
]


def frames(path):
    """The clip at FPS as an (n, 512, 512, 3) uint8 array."""
    raw = subprocess.run([FFMPEG, '-v', 'error', '-i', path, '-vf', 'fps=%d' % FPS, '-f', 'rawvideo', '-pix_fmt', 'rgb24', '-'],
                         capture_output=True, check=True).stdout
    a = np.frombuffer(raw, np.uint8)
    n = a.size // (512 * 512 * 3)
    return a[:n * 512 * 512 * 3].reshape(n, 512, 512, 3)


def matte(frame):
    """This frame's grey canvas (it changes shape from frame to frame): the grey regions (low chroma, 40..210) that
    touch the border, closed over the small gaps h.264 leaves in it, and 3 px more for its anti-aliased rim."""
    f = frame.astype(np.int16)
    mx, mn = f.max(axis=2), f.min(axis=2)
    grey = (mx - mn < 16) & (mx > 40) & (mx < 210)
    lab, _ = ndimage.label(grey)
    edge = set(np.unique(np.concatenate([lab[0], lab[-1], lab[:, 0], lab[:, -1]]))) - {0}
    out = np.isin(lab, list(edge))
    out = ndimage.binary_closing(out, iterations=8, border_value=1)
    return ndimage.binary_dilation(out, iterations=3)


def picture(rgb):
    """Light over black -> RGBA: alpha = the strongest channel, colour divided by it."""
    f = rgb.astype(np.float32)
    a = f.max(axis=2)
    a = np.where(a < 3.0, 0.0, a)                     # the clip's black isn't quite 0 (h.264)
    col = np.where(a[..., None] > 0, f * 255.0 / np.maximum(a[..., None], 1.0), 0.0)
    out = np.dstack([np.clip(col, 0, 255), a]).astype(np.uint8)
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--src', default=SRC)
    ap.add_argument('--out', default=ART)
    args = ap.parse_args()
    groups = {}
    for num, prefix, group, what in CLIPS:
        found = sorted(glob.glob(os.path.join(args.src, 'movies_%s_*.mp4' % num)))
        if not found:
            raise SystemExit('no movies_%s clip in %s' % (num, args.src))
        clip = frames(found[0])
        n = min(FRAMES, len(clip))
        masked = 0
        for i in range(n):
            f = clip[i].copy()
            m = matte(f)
            masked += int(m.sum())
            f[m] = 0
            img = Image.fromarray(picture(f), 'RGBA').resize((SIZE, SIZE), Image.LANCZOS)
            img.save(os.path.join(args.out, '%s%03d.png' % (prefix, i)))
        groups.setdefault(group, []).append((prefix, n, what, os.path.basename(found[0]), masked // n))
        print('%s: %d frames from %s (grey canvas %d px a frame)' % (prefix, n, os.path.basename(found[0]), masked // n))
    for group, items in groups.items():
        for prefix, n, _, _, _ in items:
            if prefix in SIDES:
                side_frames(args.out, prefix, n)
    write_manifests(args.out, groups)


# The glows that can show on the screen's sides (all but the helicopter's, which keeps to the top): a second set of
# frames already turned a quarter (the source, the card's bottom, on the left), <prefix>l_NNN. The game can't turn a
# picture a quarter itself (it turns in its 0..1 screen units, so a turned one comes out squashed); the right edge
# draws these half turned, which it does draw true.
SIDES = ('fx_police_', 'fx_alert_', 'fx_far_', 'fx_near_', 'fx_guard_')


def side_frames(out, prefix, n):
    for i in range(n):
        img = Image.open(os.path.join(out, '%s%03d.png' % (prefix, i)))
        img.transpose(Image.ROTATE_270).save(os.path.join(out, '%sl_%03d.png' % (prefix, i)))


def glow_box(out, prefix, n):
    """The glow's extent over the whole loop (alpha >= 24 in any frame): the layout box, which EdgeGlow uses to put
    only the glow's inner end on screen (the author 2026-12-11: "only the top should pop out around 25-30%")."""
    acc = None
    for i in range(n):
        a = np.asarray(Image.open(os.path.join(out, '%s%03d.png' % (prefix, i))).convert('RGBA'))[:, :, 3]
        acc = a if acc is None else np.maximum(acc, a)
    ys, xs = np.where(acc >= 24)
    return xs.min(), ys.min(), xs.max() + 1 - xs.min(), ys.max() + 1 - ys.min()


def write_manifests(out, groups):
    for group, items in groups.items():
        with open(os.path.join(out, 'manifest_%s.txt' % group), 'w', newline='\n') as mf:
            mf.write('# name  width height  boxX boxY  boxWidth boxHeight   (CSS px at 1080p)\n')
            for prefix, n, what, clipname, _ in items:
                mf.write("# %s: the author's clip of GTA VI's movie (%s, %d fps, %d px, grey canvas removed); "
                         "tools/render/fx_movies.py\n" % (what, clipname, FPS, SIZE))
                for pre in (prefix, prefix + 'l_') if prefix in SIDES else (prefix,):
                    bx, by, bw, bh = glow_box(out, pre, n)
                    for i in range(n):
                        mf.write('%s%03d %.2f %.2f %.2f %.2f %.2f %.2f\n' % (pre, i, SIZE, SIZE, bx, by, bw, bh))


if __name__ == '__main__':
    main()
