# Clash Horizon - Fuyuri's hits and glaive trails, one recipe. A palm hits as a fat white star that throws paper talismans;
# the glaive leaves a cut along its swing: a white slash that opens into a black gash with a red edge. Critical versions:
# a black flash first, a bigger star or three crossed cuts, gold edges and lightning. Cel bands, ink, baked bloom.
# Usage: python3 h02_vfx.py <star|star_crit|cut|cut_crit|trail1|trail2|trail3|trail_MOVE> <out_sheet.png>   (bpy module)
# Writes the sheet and <out_sheet.png>.line (its sheets.txt line + px per fighter height). 30 fps, frame 0 = the contact.
# star: knockback toward +x. cut: the blade moves toward +x (the game turns the sheet with the swing). Origin = the hit
# point. trailN: the blade's path in w0_jab, w0_jab2, w0_jab3; trail_MOVE: in w0_MOVE (see SWINGS). Origin = between her feet;
# frame 0 = the trail's first drawing.
import math, os, random, sys
import numpy as np
from scipy.ndimage import gaussian_filter1d

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'pixellab', 'tools'))
import h02_kit as kit
import moveclips  # where the glaive is in every drawing
from h02_kit import CRIM, DEEP, PINK, PXU, WHITE, bolt, burst, clamp01, disc, ei, eo, lens, mk, paper, paper_picture, place, ribbon_mat, setp, sliver
from mathutils import Vector  # comes with bpy, so after the kit

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]  # bpy module or blender -b -P
VAR, SHEET = ARGS[0], ARGS[1]
# A swing of the glaive: the drawings it goes through (or [ring x, ring y, angle] of the 320 canvas where the drawings are too
# far apart), how wide the trail is and its first frame; then, for each frame, how far the blade is, and how far the tail is eaten.
SWINGS = {
    'ftilt': [((0, [122, 248, 248], [172, 246, 304], 1, 2), 50, 0, (.72, .97, 1.01), None)],
    'utilt': [((0, 1, 2, 3, 4), 50, 0, (.42, .74, 1.01), None)],
    'dtilt': [((0, [112, 254, 243], [170, 256, 302], 1, 2), 42, 0, (.74, .98, 1.01), None)],
    'nair': [((0, 1, 2, 3, 4, 5, 6, 7), 34, 0, (.15, .29, .43, .57, .71, .85, 1.01), .62)],
    'fair': [((0, 1, 2, 3), 50, 0, (.66, .90, .92, 1.01), None)],
    'uspecial': [((0, 1, 2, 3), 50, 0, (.62, 1.01), None), ((3, 4, 5, 6, 7), 30, 6, (.12, .28, .48, .62, .82, 1.01), .62)],
    'nspecial': [((7, *range(8), *range(8)), 34, 0, tuple((i + 1) / 16 + .01 for i in range(16)), .34)],   # the wheel, turned twice
    'dspecial': [((1, 2, 3), 52, 0, (.52, 1.01), None)],
}
THRUST = {'trail1': ('w0_jab', 2, 1.55), 'trail_sspecial': ('w0_sspecial', 2, 2.3)}   # the drawing that hits, how long the flash is
P = {
    **{f'trail_{m}': dict(nf=max(t + len(h) for _, _, t, h, _ in v) + 6, S=1.0, papers=0, sparks=0, ink=0, bolts=0, seed=2) for m, v in SWINGS.items()},
    'trail_sspecial': dict(nf=9, S=1.0, papers=0, sparks=0, ink=0, bolts=0, seed=2),
    'star': dict(nf=13, S=0.80, papers=4, sparks=14, ink=6, bolts=0, seed=3),
    'star_crit': dict(nf=18, S=1.20, papers=8, sparks=30, ink=8, bolts=5, seed=11),
    'cut': dict(nf=13, S=0.85, papers=3, sparks=18, ink=5, bolts=0, seed=5),
    'cut_crit': dict(nf=18, S=1.20, papers=6, sparks=34, ink=7, bolts=4, seed=9),
    'trail1': dict(nf=8, S=1.0, papers=0, sparks=0, ink=0, bolts=0, seed=2),
    'trail2': dict(nf=10, S=1.0, papers=0, sparks=0, ink=0, bolts=0, seed=2),
    'trail3': dict(nf=11, S=1.0, papers=0, sparks=0, ink=0, bolts=0, seed=2),
}[VAR]
KIND, CRIT = VAR.split('_')[0].rstrip('123'), VAR.endswith('crit')
S, NF = P['S'], P['nf']
UNIT = 150.0   # px of her 256 / 320 canvas per fighter height
W = H = int((3.0 if KIND == 'trail' else 3.8 * S) * PXU) // 2 * 2  # render canvas; the sheet is cropped to what is used
rng = random.Random(P['seed'])

GOLD = (1.0, 0.55, 0.12)
RIM = GOLD if CRIT else PINK

OX, OZ = (-0.45, -0.72) if KIND == 'trail' else (0, 0)  # origin on the picture: her feet are low, the blade reaches far
kit.stage(W, H, OX, OZ)

LIGHT = [(0.0, WHITE), (0.60, RIM), (0.74, CRIM), (0.93, DEEP)]
BACK = [(0.0, RIM), (0.45, CRIM), (0.80, DEEP)]
NEGATIVE = [(0.0, (0.0, 0.0, 0.0)), (0.78, WHITE), (0.90, CRIM)]


# the glaive in a drawing: its ring and angle, in px of the 320 canvas
def glaive_at(move, i):
    take, j, rear, front, o = (*moveclips.GLAIVE[move][i], {})[:5]
    d = np.subtract(front, rear or front)
    a = math.radians(o.get('angle', math.degrees(math.atan2(-d[1], d[0]))))
    at = o.get('at', min(np.hypot(*d) - 77, -18))
    return np.array([front[0] - math.cos(a) * at, front[1] + moveclips.PAD + math.sin(a) * at, a])


FEET = np.array([128.0, moveclips.FLOOR + moveclips.PAD])


LEFT = []  # thin slivers that a sweep leaves behind: (mesh, centre, angle, drift, first frame)


def swept(name, keys, w, seed, taper=1.0, born=None):
    """The path of the blade through keys [ring x, ring y, angle]: its tip outside, the tail thin."""
    keys, vs, uvs, fs, n = np.array(keys, float), [], [], [], 320 if VAR == 'trail_nspecial' else 160 if '_' in VAR else 96
    keys[:, 2] = np.unwrap(keys[:, 2])
    span = np.concatenate([[0], np.cumsum(np.abs(np.diff(keys[:, 2])) + 1e-3)]); span /= span[-1]
    path = np.stack([np.interp(np.arange(n + 1) / n, span, keys[:, c]) for c in range(3)], 1)
    ring, a = path[:, :2], path[:, 2]
    tips = ring + 63 * np.stack([np.cos(a), -np.sin(a)], 1)
    ease = lambda p: p + gaussian_filter1d(p - np.linspace(p[0], p[-1], n + 1), 9, axis=0, mode='nearest') - (p - np.linspace(p[0], p[-1], n + 1))
    ring, tips = ease(ring), ease(tips)      # the drawings are far apart: a round path through them, not a broken line
    for i in range(n + 1):
        u = i / n
        for off, v in ((w * u ** taper / 63, 0.0), (0, 1.0)):
            q = (tips[i] + (ring[i] - tips[i]) * off - FEET) / UNIT
            vs.append((q[0], -.02 * u, -q[1])); uvs.append((u, v))
        if i: k = 2 * (i - 1); fs.append((k, k + 2, k + 3, k + 1))
    for j in range(7 if born is not None else 0):
        i = int((.30 + .62 * rng.random()) * n)
        d = (ring[i] - tips[i]) / np.hypot(*(ring[i] - tips[i]))
        q = (tips[i] + d * rng.uniform(w * .7, w * 1.25) - FEET) / UNIT
        t = tips[min(i + 1, n)] - tips[i - 1]
        L = rng.uniform(.10, .30)
        LEFT.append((lens(f'{name}s{j}', L, L * .055 + .004, .02, LIGHT, seed + j), q, math.atan2(-t[1], t[0]), d, born + rng.choice((0, 1, 1, 2))))
    return mk(name, vs, fs, uvs, ribbon_mat(name, seed))


# ------------------------------------------------------------------ the effect
if KIND == 'trail':
    K = lambda m, i, da=0: glaive_at(m, i) + [0, 0, math.radians(da)]
    if VAR in THRUST:      # the thrust: a long flash along the shaft, with two speed lines
        x, y, a = glaive_at(*THRUST[VAR][:2]); LONG = THRUST[VAR][2]
        tip = (np.array([x, y]) + 63 * np.array([math.cos(a), -math.sin(a)]) - FEET) / UNIT
        TH = [lens('thrust', LONG, .075, 0, LIGHT, 3)] + [lens(f'line{i}', (.95, .70)[i] * LONG / 1.55, .018, 0, BACK, 5 + i) for i in (0, 1)]
    elif VAR == 'trail2':  # the overhead cut: from behind her head down to the front
        SWEEP = [(swept('cut', [K('w0_jab2', 1, -8), K('w0_jab2', 2), K('w0_jab2', 3)], 50, 4, 1.0, 1), 0, [.52, 1.01, 1.01]),
                 (swept('echo', [K('w0_jab2', 1, -30), K('w0_jab2', 2), K('w0_jab2', 3)], 9, 9), 0, [.40, .97, 1.01])]
        SWEEP[1][0].scale = (1.05, 1, 1.05)
    elif '_' in VAR:
        SWEEP = []
        for n, (keys, w, t0, heads, wheel) in enumerate(SWINGS[VAR[6:]]):
            keys = [[*k[:2], math.radians(k[2])] if isinstance(k, list) else K('w0_' + VAR[6:], k) for k in keys]
            SWEEP.append((swept(f'cut{n}', keys, w, 4 + n, .2 if VAR == 'trail_nspecial' else 1.0, None if wheel else t0 + 1), t0, heads, wheel))
    else:                  # the wheel, then the big rising cut
        SWEEP = [(swept('wheel', [K('w0_jab3', 0, -30), K('w0_jab3', 1), K('w0_jab3', 2), K('w0_jab3', 3)], 22, 4, 1.4), 0, [.30, .72, 1.01]),
                 (swept('rise', [K('w0_jab3', 3, -22), K('w0_jab3', 3), K('w0_jab3', 4), K('w0_jab3', 5)], 50, 6, .8, 4), 3, [.80, 1.01, 1.01]),
                 (swept('echo', [K('w0_jab3', 3, -6), K('w0_jab3', 4), K('w0_jab3', 5)], 9, 9), 3, [.8, 1.01, 1.01])]
        SWEEP[2][0].scale = (1.05, 1, 1.05)
else:
    glow = disc('glow', GOLD if CRIT else CRIM, 1.6)
    front = burst('front', 11 if CRIT else 9, .36, LIGHT, P['seed'])
    back = burst('back', 13 if CRIT else 10, .26, BACK, P['seed'] + 1, 1.5)
    neg = burst('neg', 10, .34, NEGATIVE, P['seed'] + 2)
    glint = burst('glint', 4, .035, LIGHT, 1, 2.5)
CUTS = []
if KIND == 'cut':  # (mesh, turn, offset, first frame)
    CUTS = [(lens('c0', 2.35 if CRIT else 2.05, .125, .05, LIGHT, 3), 0.0, (0, 0), 0), (lens('c1', 1.25, .030, .03, BACK, 4), .02, (.12, .17), 1),
            (lens('c2', 1.0, .022, .02, BACK, 5), -.02, (-.10, -.15), 1)]
    if CRIT: CUTS += [(lens('c3', 1.75, .075, -.05, LIGHT, 6), math.radians(34), (.10, .02), 1), (lens('c4', 1.50, .065, .05, LIGHT, 7), math.radians(-27), (-.06, .02), 2)]
TIPS = list(zip(*[iter(front['tips'])] * 2)) if KIND == 'star' else []
SHARD = [sliver(f'sh{i}', .5) for i in range(len(TIPS))]
RAY = [sliver(f'ray{i}', .7) for i in range(12 if CRIT else 9)]
DASH = [sliver(f'da{i}', 1.0) for i in range(28 if CRIT else 20)] if KIND == 'star' else []
SPARK = [sliver(f'sp{i}') for i in range(P['sparks'])]
INK = [sliver(f'ink{i}', 0.6) for i in range(P['ink'])]
BOLT = [(bolt(f'b{i}{j}', 1.0, 10 * i + j + P['seed']), i, j) for i in range(P['bolts']) for j in (0, 1)]
IMG = paper_picture()
PAPER = [paper(f'pa{i}', IMG, 7.0 + 3 * i, (0, 4) if KIND == 'cut' and i % 2 else (4, 8) if KIND == 'cut' else (0, 8)) for i in range(P['papers'])]

sparks, inks, papers = [], [], []
rays = [dict(a=rng.gauss(0, .42 if KIND == 'star' else .13) + (math.pi if KIND == 'cut' and i % 4 == 3 else 0), L=rng.uniform(.26, .56), far=rng.uniform(.75, 1.25),
             w=rng.uniform(.020, .042), z=rng.uniform(-.06, .06), col=(CRIM, (0, 0, 0), CRIM, RIM)[i % 4], born=1 + i % 2) for i in range(len(RAY))]
dashes = []
for i in range(len(DASH) // 4):               # uneven rays: a few long ones, mostly ahead of the hit
    a, far = math.tau * (i + rng.uniform(.15, .85)) / (len(DASH) // 4), rng.uniform(.70, 1.15)
    step = [rng.uniform(.13, .24) for _ in range(4)]
    dashes += [(a, sum(step[:j]), far * (1 + .15 * math.cos(a)), step[j] * rng.uniform(.18, .34)) for j in range(4)]
for i in range(P['sparks']):
    a = rng.gauss(0, 0.34) + (math.pi if KIND == 'cut' and i % 5 == 0 else 0) if KIND == 'cut' else rng.gauss(0, 1.0)
    spd = rng.uniform(0.07, 0.20) * S
    x0 = rng.uniform(-.3, .6) * S if KIND == 'cut' else 0
    sparks.append(dict(p=Vector((x0, 0)), v=Vector((math.cos(a) * spd, math.sin(a) * spd + 0.015)), born=rng.choice((0, 0, 1, 1, 2)),
                       life=rng.randint(6, NF - 2), col=(WHITE, GOLD, CRIM, PINK)[i % 4], s=rng.uniform(0.6, 1.2)))
for i in range(P['ink']):
    a = rng.gauss(0, 0.8)
    spd = rng.uniform(0.04, 0.11) * S
    inks.append(dict(p=Vector((rng.uniform(-0.1, 0.25), rng.uniform(-0.12, 0.12))), v=Vector((math.cos(a) * spd, math.sin(a) * spd + 0.012)),
                     born=rng.randint(1, 4), life=rng.randint(5, 9), s=rng.uniform(0.5, 1.2)))
for i in range(P['papers']):                   # a fan around the knockback, evenly spread so that they never pile up
    a = math.radians(-84 + 168 * (i + .5) / P['papers'] + rng.uniform(-6, 6))
    spd = (0.20, 0.135, 0.17)[i % 3] * rng.uniform(.95, 1.05) * (1 + .3 * math.cos(a)) * (1.15 if CRIT else 1)
    papers.append(dict(p=Vector((0.05, 0)), v=Vector((math.cos(a) * spd, math.sin(a) * spd + 0.02)), r=[rng.uniform(-.5, .5), rng.uniform(-.6, .6), a - math.pi / 2],
                       w=[rng.uniform(.10, .24) * rng.choice((-1, 1)), rng.uniform(.22, .42) * rng.choice((-1, 1)), rng.uniform(.05, .13) * rng.choice((-1, 1))],
                       s=(1.12, .82, .97)[i % 3], late=rng.uniform(0, NF * .16)))


def at(seq, t): return seq[t] if 0 <= t < len(seq) else None


def frame(t):
    for ob in kit.sc.collection.objects:
        if ob.type == 'MESH': ob.hide_render = True
    if KIND == 'trail': return trail(t)
    c = t - (1 if CRIT else 0)  # a critical starts with one black frame
    if c < 0:
        place(neg, s=S * (.95 if KIND == 'star' else .50), y=-.1)
        place(glow, s=S * 1.2, y=.5); setp(glow, op=.35)
    if 0 <= c <= 6: place(glow, s=S * (0.95 + 0.25 * eo(c / 3)), y=0.5); setp(glow, op=(1 - c / 7) * 0.30)
    # the star: struck at full size, then hollowed from the middle into a torn red outline
    k = 1.0 if KIND == 'star' else .40
    sz = at([.92, 1.0, 1.05, 1.10, 1.14], c)
    if sz and (KIND == 'star' or c < 3):
        place(front, s=S * sz * k, y=-.1)
        setp(front, inner=[-1, -1, .50, .80, 1.0][c], cool=[0, 0, 0, .35, .7][c])
    sz = at([.70, 1.12, 1.18, 1.20], c)
    if sz: place(back, s=S * sz * k * (1 if KIND == 'star' else 1.3), y=.1); setp(back, inner=[-1, -1, .35, .85][c])
    sz = at([1.15, .85, .45], c)
    if sz: place(glint, ang=.12, s=S * sz * (1.15 if KIND == 'star' else .8), sy=S * sz * .75, y=-.2)
    for ob, (a, L) in zip(SHARD, TIPS):  # its points fly off
        if 2 <= c <= 8:
            f = (c - 2) / 7
            r = S * L * (.92 + .60 * eo(f))
            place(ob, pos=(r * math.cos(a), r * math.sin(a)), ang=a, s=S * .24 * L * (1 - f), sy=S * .07 * (1 - f) + .004, y=-.15)
            setp(ob, col=RIM if c < 4 else CRIM, k=5 - 3 * f, op=1)
    # the cuts: drawn in one or two frames, white, then an open black gash with a red edge that closes from the tail
    for ob, ang, (x, z), t0 in CUTS:
        q = c - t0
        if q < 0: continue
        big = ob.name in ('c0', 'c3', 'c4')
        life = 8 if big else 5
        if q > life: continue
        thin = [.14, 1.25, 1.15][min(q, 2)] * (1 - clamp01((q - 2) / (life - 2 + .6)) ** 1.5)
        place(ob, pos=(x * S, z * S), ang=ang, s=S * ((1.25 if big else 1) if q == 0 else 1 + .06 * eo(q / 4)), sy=S * thin, y=-.05 - .02 * t0)
        setp(ob, gash=1.0 if big and q >= 2 else 0.0, cool=0 if q < 5 else clamp01((q - 4) / 5), inner=-1 if q < 6 else .05)
    for ob, d in zip(RAY, rays):               # red and black shards thrown along the hit
        q = c - d['born']
        if not 0 <= q <= 6: continue
        x = S * d['far'] * (.25 + .85 * eo((q + 1) / 5))
        place(ob, pos=(x * math.cos(d['a']), x * math.sin(d['a']) + d['z'] * S), ang=d['a'], s=S * d['L'] * (1 - q / 8), sy=S * d['w'] * 2 * (1 - q / 7), y=-.12)
        setp(ob, col=d['col'], k=0.0 if d['col'] == (0, 0, 0) else 3.2 - .3 * q, op=1)
    for ob, (a, off, far, L) in zip(DASH, dashes):  # long thin rays, broken into dashes that shrink where they are
        if not 1 <= c <= 6: continue
        r0 = S * (far * .78 + off + .06 * eo((c - 1) / 4))
        place(ob, pos=(r0 * math.cos(a), r0 * math.sin(a)), ang=a, s=S * L * (1.7 if c == 1 else 1 - (c - 1) / 6), sy=S * .020, y=-.05)
        setp(ob, col=RIM if c < 3 else CRIM, k=4.5, op=1)
    for ob, i, j in BOLT:
        if not 0 <= c <= 6 or (c + i) % 2 != j or (c > 3 and (i + c) % 3 == 0): continue
        a = math.tau * i / P['bolts'] + .5 if KIND == 'star' else (.38, math.pi - .3, 1.75, -1.35)[i]
        r0 = S * (.30 + .10 * c)
        place(ob, pos=(r0 * math.cos(a), r0 * math.sin(a)), ang=a, s=S * (.75 + .05 * c), sy=S * (1.0 - .10 * c), y=-.25)
        setp(ob, col=WHITE if c < 2 else GOLD if c < 4 else CRIM, k=5.0, op=1)
    for ob, d in zip(SPARK, sparks):
        age = c - d['born']
        if age < 0 or age >= d['life']: continue
        if age > 0:
            d['p'] += d['v']; d['v'] *= 0.82; d['v'].y -= 0.008
        f = age / d['life']
        ln = S * (0.05 + 1.4 * d['v'].length) * d['s']
        place(ob, pos=(d['p'].x, d['p'].y), ang=math.atan2(d['v'].y, d['v'].x), s=ln, sy=S * 0.030 * d['s'] * (1 - 0.5 * f), y=-0.3)
        setp(ob, col=d['col'], k=7.0 * (1 - f) + 2, op=1 - ei(f))
    for ob, d in zip(INK, inks):
        age = c - d['born']
        if age < 0 or age >= d['life']: continue
        if age > 0:
            d['p'] += d['v']; d['v'] *= 0.86; d['v'].y -= 0.004
        f = age / d['life']
        place(ob, pos=(d['p'].x, d['p'].y), ang=math.atan2(d['v'].y, d['v'].x), s=S * 0.20 * d['s'] * (1 - 0.6 * f),
              sy=S * 0.07 * d['s'] * (1 - f), y=0.3)
        setp(ob, col=(0, 0, 0), k=0.0, op=1.0)
    # talismans: thrown hard, stopped by the air, tumbling, then burnt from the foot up
    for ob, d in zip(PAPER, papers):
        if c < 1: continue
        d['p'] += d['v'] * S; d['v'] *= 0.82; d['v'].y -= 0.0028
        d['r'] = [r + w * (0.90 ** c + .25) for r, w in zip(d['r'], d['w'])]
        ob.hide_render = False
        ob.location = (d['p'].x, -0.45, d['p'].y)
        ob.rotation_euler = (d['r'][0], -d['r'][2], d['r'][1])
        ob.scale = (S * d['s'] * min(1, .55 + .25 * c),) * 3
        b0 = NF * .22 + d['late']
        setp(ob, burn=-0.25 + 2.0 * clamp01((c - b0) / (NF * .46)), lit=1.0 + 1.6 * clamp01(1 - (c - 1) / 3), ash=clamp01((c - b0 - 3) / 5) * .5)


def trail(t):
    if VAR in THRUST:
        for i, ob in enumerate(TH):
            q = t - (i > 0)
            if q < 0 or q > 6: continue
            L = (1.55, .95, .70)[i] * LONG / 1.55
            reach = (.22, .10, .02)[i] + .06 * eo(q / 3)
            off = (0, .10, -.085)[i]
            x = tip[0] + reach - L / 2 * (1 - .35 * clamp01((q - 1) / 5))  # the tail catches up with the point
            place(ob, pos=(x, -tip[1] + off + math.sin(a) * (x - tip[0])), ang=a, s=1 - .35 * clamp01((q - 1) / 5),
                  sy=[.8, 1.1, .8, .55, .35, .2, .1][q])
            setp(ob, gash=float(i == 0 and q >= 2), cool=clamp01((q - 3) / 3))
        return
    for ob, t0, heads, *wheel in SWEEP:
        q = t - t0
        life = 3 if ob.name == 'wheel' else 7
        if any(wheel):                         # a spin: the tail follows the blade, then is eaten
            if 0 <= q < len(heads) + 4:
                ob.hide_render, ob.location.y, late = False, .1, max(0, q - len(heads) + 1)
                setp(ob, head=heads[min(q, len(heads) - 1)], ero=heads[min(q, len(heads) - 1)] - wheel[0] + .28 + .22 * late, cool=min(1, .3 * late), ink=0.0, scroll=.1 * q)
            continue
        if q < 0 or q > life: continue
        ob.hide_render, ob.location.y = False, (.1 if ob.name == 'wheel' else 0)
        setp(ob, head=heads[min(q, len(heads) - 1)], ero=-0.6 if q < 2 else -0.45 + 2.0 * clamp01((q - 1) / life) ** 1.1, cool=(0, .0, .85, 1)[min(q, 3)],
             ink=0.0, scroll=0.22 * q)
    for ob, (x, z), ang, (dx, dz), t0 in LEFT:
        q = t - t0
        if 0 <= q <= 5:
            place(ob, pos=(x + .012 * q * dx, -z - .012 * q * dz), ang=ang, s=1, sy=(1, 1.1, .9, .7, .45, .2)[q], y=-.1)
            setp(ob, cool=min(1, q / 3))


kit.write_sheet(VAR, SHEET, NF, frame, W, H, OX, OZ)
