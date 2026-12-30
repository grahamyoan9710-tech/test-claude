# Clash Horizon - Shiden's bare-hand hits: violet lightning, one recipe. Every picture is drawn anew, as in hand-drawn anime:
# broken bolts with a white-hot heart, a lavender then violet rim and a dark indigo outline, over a jagged flash.
# hit1 (jab): a short crackle. hit2 (cross): bolts that go straight through the foe. hit3 (uppercut): lightning that climbs
# from the floor through the fist. crit: a black flash first, gold edges, bolts all round. trailN: the fist's path.
# g1, g2, g3: the same three hits with the power gauntlets: heavier, gold edges, and the shock leaves in broken arcs.
# The skills: stake_in, stake (loop), stake_out, boom (the stake set off by the cannon), bolt (from the sky onto the foe),
# aura (loop, the full gauge), over (its discharge), geyser (down skill), quake (up skill), storm (loop, the punches of the
# ultimate), tower, meteor (loop), cataclysm (the gauntlets' ultimate: the climb, the dive, the floor that blows up), sun (loop)
# and nova (the cannon's ultimate: the storm it fires, its end), wrap (fists struck together), beam (its cannon shot), shot and dart (loops, charged and plain), muzzle, charge (loop).
# Usage: python3 h03_vfx.py <any of these, a trail of WAYS, or hit1 .. trail3> <out_sheet.png>   (bpy module)
# Writes the sheet and its .line, 30 fps, frame 0 = the contact. Origin: the hit point, knockback toward +x (trails: between
# his feet, frame 0 = the drawing before the one that hits).
import math, os, random, sys
import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import h02_kit as kit
from h02_kit import WHITE, clamp01, disc, eo, flat_mat, mk, place, setp

VAR, SHEET = sys.argv[1], sys.argv[2]
kit.PREFIX = 'pfx_h03_'
ALOFT = VAR in ('hit3a', 'g3a')   # the rising hit in the air: no floor under it
if ALOFT: VAR = VAR[:-1]
GAUNT = VAR in ('g1', 'g2', 'g3')
NAME = VAR
if GAUNT: VAR = 'hit' + VAR[1]
CRIT, TRAIL = VAR == 'crit', VAR.startswith('trail')
VIO, LAV, DEEP = (.17, .010, .95), (.60, .34, 1.0), (.030, .0, .13)
GOLD, PINK = (1.0, .40, .03), (1.0, .22, .85)
# the other fist trails: the path of the fist, px from his feet (clips.py); how far it is at each picture; how wide (1 = bare fist)
WAYS = dict(
    trail_g1=([(-20, 76), (26, 87), (62, 93), (98, 94)], (.62, 1, 1, 1, 1), 2.0),
    trail_g2=([(22, 78), (59, 60), (88, 82), (112, 97)], (.55, 1, 1, 1, 1), 2.0),
    trail_g3=([(-32, 58), (-6, 40), (40, 54), (68, 90), (70, 126), (60, 154)], (.22, .5, .85, 1, 1, 1, 1, 1), 1.7),
)
# t_<move>, t_w0_<move>: read from the poses of the move (pxa/h03/skel): the fist (N near, F far) and the poses it goes through
FAST, ROUND = (.6, 1, 1, 1, 1), (.3, .62, .9, 1, 1, 1, 1)
FISTS = dict(ftilt=('N', 1, 2, FAST), utilt=('F', 0, 4, ROUND), dtilt=('F', 0, 2, FAST), dashattack=('N', 1, 2, FAST), fsmash=('N', 1, 3, FAST),
             usmash=('NF', 1, 2, FAST), dsmash=('NF', 1, 2, FAST), nair=('NF', 1, 2, FAST), fair=('N', 1, 4, ROUND), bair=('N', 1, 3, FAST),
             uair=('F', 0, 3, FAST), dair=('N', 1, 2, FAST), skillb=('N', 2, 4, FAST), skillc=('N', 0, 4, ROUND), skilld=('F', 2, 4, FAST), side=('F', 1, 2, FAST))


def fists(name):
    import json
    w0 = name[2:5] == 'w0_'
    move = name[5:] if w0 or name[2:5] == 'w1_' else name[2:]
    hands, a, b, head = FISTS[move]
    fs = [{j['label']: np.array([j['x'], j['y']]) * 256 for j in f} for f in json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'pixellab', 'pxa', 'h03', 'skel', name[2:] + '.json')))['frames']]
    ways = []
    for h in hands:
        side = 'RIGHT' if h == 'N' else 'LEFT'; p = []
        for f in fs[a:b + 1]:
            v = f[side + ' ARM'] - f[side + ' ELBOW']
            q = f[side + ' ARM'] + v / max(np.hypot(*v), 1) * (12 if w0 else 6)   # the middle of the fist
            p.append((q[0] - 118.5, 243 - q[1]))
        ways.append(p)
    return ways, head, 2.0 if w0 else 1.15


if VAR.startswith('t_'): WAYS[VAR] = fists(VAR); TRAIL = True
# pictures, canvas, where the origin is from its middle (floor effects: the origin is on the floor)
SKILLS = dict(stake_in=(10, 520, 520, 0, -1.2), stake=(8, 300, 300, 0, -.5), stake_out=(8, 360, 360, 0, -.5), boom=(14, 900, 900, 0, -1.6),
              bolt=(9, 640, 640, 0, -.9), aura=(12, 360, 360, 0, -.6), over=(12, 860, 860, 0, 0), geyser=(12, 760, 760, 0, -1.6),
              quake=(11, 860, 600, 0, -1.1), storm=(12, 520, 460, -.75, -.65), wrap=(16, 760, 760, 0, -1.0), beam=(16, 1300, 420, -3.6, 0),
              shot=(8, 420, 420, .5, 0), dart=(6, 260, 260, .3, 0), muzzle=(8, 420, 420, -.6, 0), charge=(10, 420, 420, 0, 0),
              tower=(12, 700, 700, 0, -1.65), meteor=(6, 540, 540, -.2, -1.15), cataclysm=(17, 1420, 680, 0, -1.5), sun=(12, 380, 380, 0, 0), nova=(16, 1000, 1000, 0, 0))
NF = dict(hit1=11, hit2=13, hit3=16, crit=18, trail1=5, trail2=5, trail3=9, **{k: len(v[1]) for k, v in WAYS.items()}, **{k: v[0] for k, v in SKILLS.items()})[VAR]
W, H, OX, OZ = dict(hit1=(360, 340, 0, 0), hit2=(560, 380, -.35, 0), hit3=(620, 620, 0, -.20), crit=(720, 680, 0, 0),
                    trail1=(420, 300, -.3, -.55), trail2=(420, 300, -.3, -.55), trail3=(420, 360, -.3, -.70), **{k: (640, 640, -.2, -.5) for k in WAYS}, **{k: v[1:] for k, v in SKILLS.items()})[VAR]
if GAUNT: W, H, NF = dict(g1=(480, 460, 12), g2=(700, 480, 14), g3=(720, 680, 17))[NAME]
kit.stage(W, H, OX, OZ)
SEED = dict(hit1=4, hit2=17, hit3=8, crit=23).get(VAR, 1)

# ---- a drawing: shapes go into colour layers, dark ones behind, so that crossing bolts share one outline
LAYERS = {'deep': (DEEP, .7, .30), 'vio': (VIO, 1.7, .20), 'lav': (LAV, 1.15, .10), 'gold': (GOLD, 1.1, .05), 'pink': (PINK, 2.6, .04),
          'white': (WHITE, 4.2, 0.0), 'ink': ((0, 0, 0), 0.0, -.10)}
MAT = {}
for n, (col, k, _) in LAYERS.items():
    MAT[n] = flat_mat(n)
    MAT[n].node_tree.nodes['col'].outputs[0].default_value = (*col, 1)
    MAT[n].node_tree.nodes['k'].outputs[0].default_value = k
shapes, drawn = {}, []
RIMS = (('deep', .027), ('vio', .018), ('lav', .008), ('white', 0.0))   # layer, how far it goes past the heart of the shape
HEAT = {3: (0, 1, 2, 3), 2: (0, 1, 2), 1: (0, 1), 0: (0,)}             # a bolt cools from white to lavender to violet


def poly(layer, vs, fs):
    V, F = shapes.setdefault(layer, ([], []))
    F += [tuple(i + len(V) for i in f) for f in fs]; V += vs


def strip(layer, pts, hw):
    """A ribbon along pts, hw wide on each side, its corners kept sharp."""
    p, vs, n = np.array(pts, float), [], len(pts)
    d = np.diff(p, axis=0); d /= np.maximum(np.hypot(d[:, 0], d[:, 1]), 1e-6)[:, None]
    for i in range(n):
        a, b = d[max(i - 1, 0)], d[min(i, n - 2)]
        m = np.array([-(a + b)[1], (a + b)[0]]); m /= max(np.hypot(*m), 1e-6)
        m *= hw[i] / max(.55, m @ np.array([-b[1], b[0]]))
        vs += [(*(p[i] + m)[[0]], 0, (p[i] + m)[1]), (*(p[i] - m)[[0]], 0, (p[i] - m)[1])]
    poly(layer, vs, [(2 * i, 2 * i + 2, 2 * i + 3, 2 * i + 1) for i in range(n - 1)])


def rimmed(pts, hw, heat=3, rims=RIMS, k=1.0):
    if heat < 2: k *= .55; hw = [h * .7 for h in hw]                # a dying bolt is thin
    p = np.array(pts, float)
    for j in HEAT[heat]:
        layer, g = rims[j]
        g *= k
        q = p.copy()
        for e, i in ((0, 1), (-1, -2)): q[e] += (p[e] - p[i]) / max(np.hypot(*(p[e] - p[i])), 1e-6) * g * 2.2   # the outline goes past the points
        w = [h + g for h in hw]
        w[0] = min(w[0], hw[0] + g * .4); w[-1] = min(w[-1], hw[-1] + g * .3)
        strip(layer, q, w)


def path(p0, a, L, r, n, jag):
    """A broken line from p0 toward a: long and short steps, left then right."""
    s = [r.uniform(.55, 1.45) for _ in range(n)]; side = r.choice((-1, 1)); u, out = 0.0, [p0]
    for i in range(n):
        u += s[i] / sum(s)
        off = 0 if i == n - 1 else side * (-1) ** i * r.uniform(.45, 1.0) * jag * L
        out.append((p0[0] + math.cos(a) * u * L - math.sin(a) * off, p0[1] + math.sin(a) * u * L + math.cos(a) * off))
    return out


def zap(p0, a, L, w, r, heat=3, n=6, jag=.075, forks=1, fat=.0, k=1.0):
    """One bolt: thin where it starts (fat: how thick there), full in its first third, a needle at the end, with forks."""
    pts = path(p0, a, L, r, n, jag)
    hw = [w * (fat + (1 - fat) * min(1, 3.2 * i / n)) * (1 - i / n) ** .7 * r.uniform(.75, 1.15) for i in range(n + 1)]
    for f in r.sample(range(1, n - 1), min(forks, n - 2)):
        b = a + r.choice((-1, 1)) * r.uniform(.45, .95)
        zap(pts[f], b, L * r.uniform(.26, .46), w * .55, r, heat, 4, .10, 0, .8, k * .8)
    rimmed(pts, hw, heat, k=k)


def star(spikes, size, valley, r, heat=3, inner=0.0, layers=RIMS, stretch=1.0):
    """The flash: a star whose points are broken like lightning, in bands that follow its outline. inner: hollow from the middle."""
    ring = []
    for i in range(spikes):
        a = math.tau * (i + r.uniform(-.25, .25)) / spikes
        L = size * (1.0 if i % 2 == 0 else .62) * r.uniform(.78, 1.05)
        h, kink = math.pi / spikes, r.choice((-1, 1)) * r.uniform(.10, .20)
        v = valley * size
        ring += [(a - h, v * r.uniform(.8, 1.1)), (a - h * .30 + kink, v + (L - v) * .40), (a - h * .28 - kink * .5, v + (L - v) * .46), (a, L),
                 (a + h * .20 - kink * .2, v + (L - v) * .52), (a + h * .34 + kink, v + (L - v) * .34)]
    n = len(ring)
    for j in HEAT[heat]:
        layer, g = layers[j]
        b = 1 if heat < 3 else (1, 1, .84, .50 if GAUNT else .64)[j]
        g = (.022 if j == 0 else 0) if heat > 1 else .012 * (j == 0)
        o = [(math.cos(a) * (q * b + g * (2.4 if i % 6 == 3 else 1)) * stretch, 0, math.sin(a) * (q * b + g * (2.4 if i % 6 == 3 else 1))) for i, (a, q) in enumerate(ring)]
        if not inner: poly(layer, [(0, 0, 0)] + o, [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)])
        else:
            c = [(math.cos(a) * max(0, q * (inner + .10 * (j == 2)) - g) * stretch, 0, math.sin(a) * max(0, q * (inner + .10 * (j == 2)) - g)) for a, q in ring]
            poly(layer, o + c, [(i, (i + 1) % n, n + (i + 1) % n, n + i) for i in range(n)])


def needle(layer, p, a, L, w, back=.3):
    c, s = math.cos(a), math.sin(a)
    f = lambda x, z: (p[0] + c * x - s * z, 0, p[1] + s * x + c * z)
    poly(layer, [f(-back * L, 0), f(0, w), f(L, 0), f(0, -w)], [(0, 1, 2, 3)])


def show():
    """Puts the drawing in the scene (its layers at their depth) in place of the last one."""
    for ob in drawn: kit.bpy.data.objects.remove(ob)
    drawn.clear()
    if VAR in ('stake_in', 'stake', 'boom', 'geyser', 'quake', 'wrap'):  # nothing goes under the floor
        for vs, _ in shapes.values(): vs[:] = [(x, y, max(z, -.035)) for x, y, z in vs]
    for n, (vs, fs) in shapes.items():
        ob = mk(n, vs, fs, None, MAT[n]); place(ob, y=LAYERS[n][2]); drawn.append(ob)
    shapes.clear()


# ------------------------------------------------------------------ the hits
glow = disc('glow', VIO, 1.5)
rng = random.Random(SEED)
S = dict(hit1=.46, hit2=.52, hit3=.62, crit=.78).get(VAR, 1) * dict(g1=1.02, g2=1.12, g3=1.22).get(NAME, 1)
FLOOR = -.30 if ALOFT else -.775                                  # hit3: how far the floor is under the fist
AIM = dict(hit1=0, hit2=0, hit3=1.25, crit=.1).get(VAR, 0)
WIDE = dict(hit1=1.0, hit2=.40, hit3=.60, crit=1.7).get(VAR, 1)
SPARK = []
for i in range(dict(hit1=12, hit2=20, hit3=26, crit=36).get(VAR, 0) * (3 if GAUNT else 2) // 2):
    a, v = AIM + rng.gauss(0, WIDE), rng.uniform(.07, .21) * (.7 + .5 * S)
    SPARK.append(dict(p=np.array([0.0, 0.0]), v=np.array([math.cos(a) * v, math.sin(a) * v + .012]), born=rng.choice((0, 1, 1, 2)), life=rng.randint(5, NF - 3),
                      c=('white', 'lav', 'vio', 'gold' if CRIT or GAUNT or i % 8 == 3 else 'pink')[i % 4], s=rng.uniform(.6, 1.2)))
# where the bolts go: (angle, length, width, first frame, last frame)
BOLTS = dict(
    hit1=[(.42, .50, .020, 0, 4), (-.50, .46, .020, 1, 5), (1.75, .34, .014, 1, 4), (2.9, .30, .012, 1, 3), (-1.9, .36, .014, 0, 3)],
    hit2=[(.03, 1.05, .040, 0, 5), (.26, .80, .022, 1, 6), (-.24, .86, .024, 1, 5), (2.75, .40, .016, 0, 3), (-2.6, .38, .014, 1, 4), (1.5, .36, .013, 1, 3)],
    hit3=[(1.95, .62, .022, 1, 6), (.75, .66, .024, 1, 6), (.12, .50, .016, 1, 4), (-.35, .40, .014, 1, 4), (2.9, .46, .015, 1, 4)],
    crit=[(.05, 1.25, .046, 0, 7), (.40, 1.05, .030, 1, 7), (-.62, .80, .026, 1, 5), (1.30, .95, .026, 1, 6), (1.72, .55, .016, 2, 4), (2.70, .85, .022, 1, 5), (-2.75, .60, .020, 2, 6), (-1.15, .90, .024, 2, 7), (-.30, .70, .018, 2, 4)]).get(VAR, [])
if GAUNT: BOLTS = [(a, L * dict(g1=.95, g2=1.05, g3=1.12)[NAME], w * 1.12, t0, t1 + 1) for a, L, w, t0, t1 in BOLTS]
# the shock of a gauntlet: a few broken arcs that open from the hit (angle, how wide, first radius, speed)
ARCS = dict(g1=[(.1, .9, .34, .075), (2.6, .5, .30, .05)], g2=[(.0, .8, .40, .13), (.05, .5, .62, .15), (-2.7, .5, .34, .05)],
            g3=[(1.35, .8, .42, .12), (1.9, .4, .66, .10), (-.2, .5, .40, .06), (-2.9, .5, .40, .06)]).get(NAME, [])
CRACKLE = [(rng.uniform(0, math.tau), rng.uniform(.18, .55) * S * 1.1, rng.randint(3, max(4, NF - 5)), rng.uniform(-1, 1)) for _ in range(dict(hit1=4, hit2=7, hit3=8, crit=12).get(VAR, 0))]


def hit(t):
    c = t - (1 if CRIT else 0)
    r = random.Random(SEED * 100 + max(c, 0) // 2 * 7)           # the bolts change shape every two pictures
    if c < 0:                                                    # the black flash of a critical
        star(9, S * .85, .34, random.Random(SEED), 3, layers=(('vio', 0), ('lav', 0), ('white', 0), ('ink', 0)))
        place(glow, s=S * 1.2, y=.6); setp(glow, op=.4)
        return
    if c <= 5: place(glow, s=S * (1.0 + .3 * eo(c / 3)), y=.6); setp(glow, op=(1 - c / 6) * .34)
    rims = (('deep', .027), ('vio', .019), ('gold' if CRIT or GAUNT else 'lav', .009), ('white', 0.0))
    # the flash: full, then torn open from the middle, then only its points
    sr = random.Random(SEED + (c > 0))
    sq = 1.18 if VAR == 'hit2' else 1.0
    if c == 0: star(9 if CRIT else 7, S * .80, .40, sr, 3, layers=rims, stretch=sq)
    if c == 1: star(9 if CRIT else 7, S * 1.0, .30, sr, 3, layers=rims, stretch=sq)
    if c == 2: star(9 if CRIT else 7, S * 1.08, .32, sr, 2, .78 if CRIT else .62, layers=rims, stretch=sq)
    if c == 3: star(9 if CRIT else 7, S * 1.14, .34, sr, 1, .86, layers=rims, stretch=sq)
    for i, (a, L, w, t0, t1) in enumerate(BOLTS):
        if not t0 <= c <= t1: continue
        f = (c - t0) / (t1 - t0 + 1)
        r0 = S * (.10 + .55 * f)                                 # it leaves the fist and thins out on the way
        heat = 3 if f < .45 else 2 if f < .7 else 1
        zap((r0 * math.cos(a), r0 * math.sin(a)), a + r.uniform(-.08, .08), L * (1 - .45 * f) * (.75 if c == t0 else 1), w * (1.25 - f), r, heat,
            7 if L > .7 else 5, .07 if L > .7 else .10, 2 if L > .7 and f < .6 else int(f < .6), .5 if f < .3 else .15, .55 + .8 * min(1, w / .03))
    if VAR == 'hit3' and c <= 6:                                 # the strike: from the floor up through the fist
        f = c / 7
        lo = FLOOR if c < 3 else FLOOR + (.95 * (c - 2) / 4)
        top = (.35, .85, .95, .98, 1.0, 1.0, 1.0)[c]
        w = (.034, .062, .050, .036, .026, .017, .010)[c]
        zap((-.05 + .05 * f, lo), math.pi / 2 - .06, top - lo, w, r, 3 if c < 4 else 2 if c < 6 else 1, 11, .042, 4 if c < 5 else 2, .12, 1.25 - .6 * f)
        if c < 6 and not ALOFT:
            for sd in (-1, 1):                                   # and along the floor
                zap((-.02, FLOOR + .015), math.pi / 2 - sd * (math.pi / 2 - .10), (.26, .46, .52, .46, .36, .24)[c], .017 * (1 - f), r, 3 if c < 3 else 2, 6, .07, 1, .5, .7)
    if VAR == 'hit2' and 1 <= c <= 5:                            # air split by the punch: thin lines, no ring
        for z, L, x in ((.20, .62, .30), (-.17, .74, .20), (.31, .34, .62), (-.29, .40, .55)):
            needle('lav' if c < 4 else 'vio', (x + .10 * c, z * (1 + .05 * c)), z * .25, L * (1 - c / 7), .008 * (1 - c / 7), .6)
    for a, span, r0, v in ARCS:
        if not 1 <= c <= 6: continue
        f, rr = (c - 1) / 6, r0 + v * (c - 1) * (1 - .05 * c)
        u, n = [], 9
        for i in range(n):
            b = a + (i / (n - 1) - .5) * span * 2 * (1 - .3 * f)
            q = rr * (1 + (.035 if i % 2 else -.035) * r.uniform(.5, 1.3))
            u.append((math.cos(b) * q, math.sin(b) * q))
        rimmed(u, [.017 * (1 - .75 * f) * math.sin(math.pi * (i + .3) / (n - .4)) for i in range(n)], 3 if c < 3 else 2 if c < 5 else 1, k=.7)
    for a, d, t0, bend in CRACKLE:                               # what is left in the air: small arcs that jump and go out
        q = c - t0
        if not 0 <= q <= 2: continue
        rr = random.Random(int(a * 1000) + q)
        p = (math.cos(a) * d + (.45 if VAR == 'hit2' else .25) * S, math.sin(a) * d + (.25 * S if VAR == 'hit3' else 0))
        zap(p, a + bend, .20 * (1 - .2 * q), .009 * (1 - .25 * q), rr, 3 - q, 4, .16, 0, .4, .45)
    for d in SPARK:
        age = c - d['born']
        if not 0 <= age < d['life']: continue
        if age: d['p'] = d['p'] + d['v']; d['v'] = d['v'] * .80; d['v'][1] -= .007
        f = age / d['life']
        needle(d['c'] if f < .6 else 'vio', d['p'], math.atan2(d['v'][1], d['v'][0]), (.04 + 1.1 * np.hypot(*d['v'])) * d['s'] * (1 - .4 * f), .012 * d['s'] * (1 - .75 * f), .6)


# ------------------------------------------------------------------ the fist's path, px from his feet (see clips.py)
def spline(ks, n=40):
    k = np.array(ks, float); u = np.linspace(0, len(k) - 1, n)
    out = []
    for x in u:
        i = min(int(x), len(k) - 2); f = x - i
        a, b, c, d = k[max(i - 1, 0)], k[i], k[i + 1], k[min(i + 2, len(k) - 1)]
        out.append(.5 * (2 * b + (c - a) * f + (2 * a - 5 * b + 4 * c - d) * f * f + (3 * b - a - 3 * c + d) * f ** 3))
    return np.array(out) / kit.PXU


FIST = {'trail1': [(22, 92), (50, 98), (84, 101)], 'trail2': [(-6, 84), (30, 88), (80, 92)], 'trail3': [(22, 66), (30, 58), (66, 80), (70, 112), (60, 134), (52, 148)]}
HEAD = {'trail1': (.62, 1, 1, 1, 1), 'trail2': (.5, 1, 1, 1, 1), 'trail3': (.22, .42, .85, 1, 1, 1, 1, 1, 1)}


def trail(t):
    fist, head, wide = WAYS.get(VAR) or (FIST[VAR], HEAD[VAR], 1)
    ways = fist if isinstance(fist[0], list) else [fist]
    for k, w in enumerate(ways): fist_trail(t, spline(w), head, wide, k)


def fist_trail(t, p, head, wide, seed):
    n = len(p)
    rise = NF > 6
    late = max(0, t - (2 if rise else 1)) / (NF - (2 if rise else 1))
    i1, i0 = int(head[t] * (n - 1)) + 1, int(late ** .8 * (n - 6))
    q = p[i0:i1]
    if len(q) < 4: return
    u = np.linspace(0, 1, len(q))
    w = min(1, len(q) / 26) * (.034 if rise else .024) * wide * (1 - .7 * late) * u ** .8 * np.clip((1.02 - u) * 3.2, 0, 1)
    rimmed(q[::3], list(w[::3]), 3 if late < .35 else 2 if late < .65 else 1, k=.9)
    r = random.Random(t // 2 + 5 + seed * 9)
    for j in range(4 if rise else 2):                            # small arcs jump off the path
        i = r.randint(len(q) // 3, len(q) - 2); d = q[i + 1] - q[i]
        zap(tuple(q[i]), math.atan2(d[1], d[0]) + r.choice((-1, 1)) * r.uniform(.5, 1.3) + math.pi * (r.random() < .4), r.uniform(.10, .22), .008, r, 3 if late < .5 else 2, 4, .14, 0, .6, .45)


# ------------------------------------------------------------------ the skills
GOLDEN = (('deep', .027), ('vio', .019), ('gold', .009), ('white', 0.0))
UP = math.pi / 2


def cool(t, n, hot=.35):
    """How hot a thing of n pictures is at picture t: white, lavender, violet."""
    f = t / n
    return 3 if f < hot else 2 if f < hot + .3 else 1


def flash(p, size, c, spikes=8, seed=3, stretch=1.0, layers=GOLDEN):
    """The star of the hits, anywhere: c = its picture, 0 to 3."""
    if not 0 <= c <= 3: return
    before = {n: len(v[0]) for n, v in shapes.items()}
    star(spikes, size * (.8, 1, 1.08, 1.14)[c], (.40, .30, .32, .34)[c], random.Random(seed + (c > 0)), (3, 3, 2, 1)[c], (0, 0, .68, .86)[c], layers, stretch)
    for n, (vs, _) in shapes.items():
        for i in range(before.get(n, 0), len(vs)): vs[i] = (vs[i][0] + p[0], 0, vs[i][2] + p[1])


def lit(p, s, op):
    place(glow, pos=p, s=s, y=.6); setp(glow, op=op)


def sparks(p, a, wide, n, speed, t, r, born=0, colours=('white', 'lav', 'vio', 'gold')):
    """Needles thrown from p around a: where they are t pictures later (drag and weight in closed form)."""
    for i in range(n):
        b, v, life = r.gauss(a, wide), speed * r.uniform(.5, 1.3), r.randint(5, 11)
        age = t - born - i % 3
        if not 0 <= age < life: continue
        q = (1 - .8 ** age) / .2
        x, z = p[0] + math.cos(b) * v * q, p[1] + math.sin(b) * v * q - .0035 * age * age
        f = age / life
        needle(colours[i % len(colours)] if f < .6 else 'vio', (x, z), math.atan2(math.sin(b) * v * .8 ** age - .007 * age, math.cos(b) * v * .8 ** age), (.05 + v * .8 ** age) * (1 - .4 * f), .012 * (1 - .7 * f), .6)


def shock(p, a, span, rr, hw, heat, r, n=9):
    """A broken arc: a piece of a shock, never a ring."""
    u = []
    for i in range(n):
        b = a + (i / (n - 1) - .5) * span * 2; q = rr * (1 + (.035 if i % 2 else -.035) * r.uniform(.5, 1.3))
        u.append((p[0] + math.cos(b) * q, p[1] + math.sin(b) * q))
    rimmed(u, [hw * math.sin(math.pi * (i + .3) / (n - .4)) for i in range(n)], heat, k=.8)


def floor(x, L, w, heat, r, sides=(-1, 1), n=7):
    for sd in sides: zap((x - sd * .02, .015), UP - sd * (UP - .06), L, w, r, heat, n, .06, 1 if L > .3 else 0, .5, .7)


def banded(pts, hw, heat=3, mid='lav', white=.36):
    """A thick body of lightning: violet, then lavender or gold, then a thin white heart (rimmed() alone would be all white)."""
    strip('deep', pts, [h + .020 for h in hw]); strip('vio', pts, hw)
    if heat > 1: strip(mid, pts, [h * .66 for h in hw])
    if heat > 2: strip('white', pts, [h * white for h in hw])


def rod(s, heat, r, k=1.0):
    """The stake: a bolt of lightning planted in the floor, with its zigzag."""
    j = lambda: r.uniform(-.008, .008)
    pts = [(.085 * s + j(), .86 * s), (-.050 * s + j(), .46 * s), (.055 * s + j(), .50 * s), (.0, .0)]
    banded(pts, [.006 * s, .058 * s, .062 * s, .003], heat)


def stake_in(t):
    r = random.Random(40 + t // 2)
    if t <= 4: zap((.10 - .02 * t, 2.35), -UP - .03, 2.36, (.03, .055, .040, .024, .012)[t], r, (3, 3, 3, 2, 1)[t], 13, .035, 4 if t < 4 else 1, .5, 1.1)
    if t >= 1: rod((0, .62, 1.16, 1.05, 1.0, 1, 1, 1, 1, 1)[t], 3, random.Random(t))
    flash((0, .05), .34, t - 1, 7)
    if 1 <= t <= 7: floor(0, (0, .22, .42, .50, .44, .34, .24, .14)[t], .017 * (1 - t / 9), cool(t, 8), r)
    sparks((0, .05), UP, .8, 16, .13, t, random.Random(7), 1)
    if t < 6: lit((0, .3), .5, .3 * (1 - t / 6))


def crawl(t, r, n=3):
    for i in range(n):                                           # arcs that climb the stake
        z = r.uniform(.08, .8); zap((r.uniform(-.03, .03), z), r.choice((0, math.pi)) + r.uniform(-.8, .8), r.uniform(.10, .22), .009, r, r.choice((3, 2)), 4, .15, 0, .6, .45)


def stake(t):
    rod((1, 1.02, 1.03, 1.02, 1, .99, .98, .99)[t], 3, random.Random(t // 2))
    r = random.Random(t // 2 * 11 + 3); crawl(t, r)
    floor(0, r.uniform(.14, .24), .009, 2, r, (r.choice((-1, 1)),), 5)
    lit((0, .45), .42, .16 + .03 * math.sin(math.tau * t / 8))


def stake_out(t):
    r = random.Random(60 + t // 2)
    if t < 3: rod(1 + .05 * t, 3 - t, random.Random(t))
    if t < 5: crawl(t, r, 5 - t)
    for i in range(7):                                           # it breaks into splinters
        rr = random.Random(i); f = t / 8
        needle(('lav', 'vio', 'white')[i % 3] if t < 5 else 'vio', (rr.uniform(-.05, .05) * (1 + 3 * f), .1 + i * .11 + .10 * f), rr.uniform(.9, 2.2), .11 * (1 - f), .013 * (1 - f), .6)


def boom(t):
    r = random.Random(80 + t // 2 * 3); c = t - 1
    if t == 0: rod(1.2, 3, r); star_ink(.5, (0, .45)); return
    flash((0, .45), .92, c, 9)
    for i, (x, L, w, t0) in enumerate(((0, 2.1, .070, 0), (-.30, 1.45, .036, 1), (.32, 1.55, .038, 1), (-.62, .95, .024, 2), (.64, 1.0, .026, 2), (.95, .6, .016, 3), (-.93, .6, .016, 3))):
        q = c - t0
        if 0 <= q <= 6: zap((x, 0), UP + x * -.10, L * (.5, 1, 1.04, 1.06, 1.06, 1, .9)[q], w * (.8, 1, .8, .6, .42, .3, .2)[q], r, (3, 3, 3, 2, 2, 1, 1)[q], 11 if L > 1 else 7, .045, 4 if q < 4 and L > 1 else 1, .3, 1.2 if L > 1 else .8)
    if c <= 8: floor(0, 1.25 * eo((c + 1) / 4) * (1 - .05 * c), .030 * (1 - c / 9.5), cool(c, 9), r, n=11)
    for a, sp in ((.25, .45), (2.85, .45), (1.0, .35), (2.1, .35)):
        if 1 <= c <= 4: shock((0, .3), a, sp * (1 - .05 * c), .75 + .12 * c, .024 * (1 - c / 9), cool(c, 8, .3), r)
    sparks((0, .3), UP, 1.0, 44, .21, c, random.Random(5))
    if c < 7: lit((0, .5), 1.2, .34 * (1 - c / 7))


def star_ink(size, p):
    """The black flash that opens the biggest blows."""
    before = {n: len(v[0]) for n, v in shapes.items()}
    star(9, size, .34, random.Random(5), 3, layers=(('vio', 0), ('lav', 0), ('white', 0), ('ink', 0)))
    for n, (vs, _) in shapes.items():
        for i in range(before.get(n, 0), len(vs)): vs[i] = (vs[i][0] + p[0], 0, vs[i][2] + p[1])


def bolt(t):
    r = random.Random(100 + t // 2 * 5)
    if t <= 6: zap((-.16 + .02 * t, 1.95), -UP + .08, 1.96 if t else 1.5, (.034, .062, .048, .034, .022, .013, .007)[t], r, (3, 3, 3, 2, 2, 1, 1)[t], 12, .042, 5 if t < 4 else 2, .45, 1.15)
    flash((0, 0), .46, t - 1, 7)
    for i, (a, L) in enumerate(((.2, .5), (2.8, .5), (-.7, .4), (-2.5, .38))):
        if 1 <= t <= 5: zap((.1 * math.cos(a), .1 * math.sin(a)), a, L * (1 - .1 * t), .018 * (1.2 - t / 6), r, cool(t, 6), 5, .10, 1 if t < 4 else 0, .4, .7)
    sparks((0, 0), UP, 1.2, 20, .15, t, random.Random(9), 1)
    if t < 6: lit((0, 0), .6, .3 * (1 - t / 6))


def aura(t):
    for i in range(6):                                           # arcs that jump along his outline, each lives three pictures
        q = (t + i * 2) % 12
        if q > 3: continue
        r = random.Random(i * 31 + 7); side = -1 if i % 2 else 1
        z = r.uniform(.12, .85); x = side * r.uniform(.20, .30) * (1.1 - .4 * abs(z - .5))
        rr = random.Random(i * 17 + q); zap((x, z), UP + side * r.uniform(-.2, .7), r.uniform(.22, .38), .013 * (1 - .15 * q), rr, (3, 3, 2, 1)[q], 5, .12, 1 if q < 2 else 0, .5, .55)
    for i in range(8):                                           # and slivers of light that rise
        r = random.Random(i + 50); f = ((t + i * 1.5) % 12) / 12
        needle(('gold', 'lav', 'vio')[i % 3] if f < .7 else 'vio', (r.uniform(-.32, .32), .05 + r.uniform(0, .35) + .75 * f), UP + r.uniform(-.1, .1), .10 * math.sin(math.pi * min(1, f + .1)), .009 * (1 - f), .8)
    r = random.Random(t // 2 + 9); floor(r.uniform(-.1, .1), .24, .009, 2, r, (r.choice((-1, 1)),), 5)


def over(t):
    r = random.Random(120 + t // 2 * 3); c = t - 1
    if t == 0: star_ink(.62, (0, 0)); return
    flash((0, 0), .88, c, 10)
    for i in range(9):
        a = math.tau * i / 9 + .2; L = (1.15, .75, .95)[i % 3]; q = c - i % 2
        if 0 <= q <= 5: zap((.18 * math.cos(a), .18 * math.sin(a)), a, L * (.7, 1, .95, .85, .7, .5)[q], .032 * (1, 1, .8, .55, .4, .25)[q], r, (3, 3, 3, 2, 2, 1)[q], 8, .08, 2 if q < 3 else 1, .4, .95)
    for a, sp, d in ((.35, .55, 0), (2.3, .40, .16), (3.7, .50, -.06), (5.3, .28, .22)):
        if 1 <= c <= 5: shock((0, 0), a + .04 * c, sp, .60 + d + .11 * c * (1 - .03 * c), .026 * (1 - c / 10), cool(c, 9, .3), r)
    sparks((0, 0), UP, 1.7, 46, .22, c, random.Random(15))
    if c < 7: lit((0, 0), 1.2, .32 * (1 - c / 7))


def geyser(t):
    r = random.Random(140 + t // 2 * 3)
    for i, (x, L, w, t0) in enumerate(((.0, 1.15, .034, 0), (.24, 1.75, .056, 1), (.52, 1.25, .036, 2), (.78, .8, .022, 3), (-.22, .6, .016, 1))):
        q = t - t0
        if 0 <= q <= 6: zap((x, 0), UP - .08 * (i > 0), L * (.45, 1, 1.05, 1.08, 1.08, 1.02, .9)[q], w * (.8, 1, .85, .62, .42, .28, .18)[q], r, (3, 3, 3, 2, 2, 1, 1)[q], 10 if L > 1 else 6, .05, 3 if q < 4 and L > 1 else 1, .25, 1.1 if L > 1 else .75)
    flash((.22, .06), .42, t - 1, 7, stretch=1.3)
    if t <= 8: floor(.22, .72 * eo((t + 1) / 4) * (1 - .06 * t), .022 * (1 - t / 9.5), cool(t, 9), r, n=8)
    sparks((.25, .1), UP, .5, 30, .19, t, random.Random(25), 1)
    if t < 7: lit((.25, .3), .8, .3 * (1 - t / 7))


def quake(t):
    r = random.Random(160 + t // 2 * 3)
    flash((0, .06), .62, t, 9, stretch=1.35)
    if t <= 8: floor(0, 1.30 * eo((t + 1) / 4) * (1 - .05 * t), .034 * (1 - t / 9.5), cool(t, 9), r, n=11)
    for i, (x, L, w, t0) in enumerate(((-.12, 1.0, .030, 0), (.12, 1.15, .034, 0), (-.42, .62, .020, 1), (.42, .66, .020, 1), (-.75, .40, .014, 2), (.75, .40, .014, 2))):
        q = t - t0
        if 0 <= q <= 5: zap((x, 0), UP - x * .5, L * (.6, 1, 1.05, 1.05, 1, .8)[q], w * (1, 1, .8, .55, .36, .2)[q], r, (3, 3, 3, 2, 2, 1)[q], 7, .06, 2 if q < 4 and L > .7 else 0, .3, .9)
    sparks((0, .08), UP, .9, 34, .19, t, random.Random(35))
    if t < 6: lit((0, .15), .9, .32 * (1 - t / 6))


def storm(t):
    for i in range(9):                                           # each punch lives four pictures: a straight streak, then its burst
        q = (t + i * 4) % 12 if i < 3 else (t + i * 5 + 1) % 12
        if q > 3: continue
        r = random.Random(i * 13 + 5); z = (.36, .58, .80, .45, .70, .92, .30, .52, .75)[i]; x1 = r.uniform(.82, 1.12); a = r.uniform(-.10, .10)
        x0 = (.10, .34, .62, .80)[q]; tip = (.55, 1, 1, 1)[q] * x1
        w = (.040, .044, .026, .012)[q] * r.uniform(.8, 1.2)
        n = 6; pts = [(x0 + (tip - x0) * k / n, z + a * (x0 + (tip - x0) * k / n) + (.012 * (-1) ** k if q else 0)) for k in range(n + 1)]
        rimmed(pts, [w * (k / n) ** .8 for k in range(n)] + [w * .35], (3, 3, 2, 1)[q], k=.8)
        if q: flash((x1 + .02, z + a * x1), .26 * r.uniform(.8, 1.15), q - 1, 6, i, 1.1, GOLDEN if i % 3 == 0 else RIMS)
    r = random.Random(t // 2 * 7 + 1)
    for _ in range(3): zap((r.uniform(.2, .9), r.uniform(.25, .95)), r.uniform(-.6, .6), r.uniform(.2, .4), .012, r, 3, 5, .12, 1, .5, .5)


def wrap(t):
    r = random.Random(200 + t // 2 * 3); f = (.22, .56)
    flash(f, .50, t, 8)
    for i in range(5):                                           # bolts wind round him, one after the other, from the floor up
        q = t - 1 - i * 2
        if not 0 <= q <= 6: continue
        rr = random.Random(i + 70 + q // 2); side = -1 if i % 2 else 1; z = .08 + .17 * i
        pts = [(side * .40 * math.cos(math.pi * k / 9) * (1.05 - .3 * abs(z - .4)), z + .17 * k / 9 - .07 * math.sin(math.pi * k / 9) + (.028 if k % 2 else -.028) * rr.uniform(.5, 1.4)) for k in range(10)]
        e = max(3, int(10 * min(1, (q + 1) / 2.5)))
        rimmed(pts[:e], [.024 * (1 - q / 8) * math.sin(math.pi * (k + .6) / (e + .2)) for k in range(e)], cool(q, 7), k=.8)
    if t >= 8:                                                   # then everything goes up at once
        q = t - 8
        if q <= 7:
            for x, L, w in ((-.30, 1.2, .030), (.30, 1.3, .032), (-.55, .7, .018), (.56, .75, .018), (.02, 1.7, .044)):
                zap((x, 0), UP - x * .25, L * (.5, 1, 1.05, 1.06, 1, .9, .8, .7)[q], w * (1, 1, .85, .65, .45, .3, .2, .12)[q], r, (3, 3, 3, 2, 2, 1, 1, 1)[q], 9, .05, 2 if q < 4 else 0, .3, .95)
            floor(0, .95 * eo((q + 1) / 3) * (1 - .06 * q), .026 * (1 - q / 8.5), cool(q, 8), r, n=9)
    sparks((0, .3), UP, .9, 30, .18, t, random.Random(45), 8)
    if t < 14: lit(f if t < 8 else (0, .5), .5 if t < 8 else .9, .3 * (1 - (t % 8) / 9))


def beam(t):
    L, r = 7.6, random.Random(220 + t // 2 * 3)
    grow = (.35, 1, 1, 1)[min(t, 3)]; w = (.10, .30, .36, .33, .35, .32, .34, .30, .24, .16, .10, .06, .035, .02, .012, .006)[t]
    if t < 13:
        n = 34; heat = 3 if t < 10 else 2 if t < 12 else 1
        for j in HEAT[heat]:                                     # the body: four ragged bands, one inside the other
            layer, b = (('deep', 1.0), ('vio', .90), ('gold' if t < 9 else 'lav', .62), ('white', .30))[j]
            up = [w * b * min(1, .35 + k / 3) * (1 + (.30 if k % 2 else -.16) * r.uniform(.2, 1.3)) + (.02 if j == 0 else 0) for k in range(n + 1)]
            dn = [w * b * min(1, .35 + k / 3) * (1 + (.30 if k % 2 else -.16) * r.uniform(.2, 1.3)) + (.02 if j == 0 else 0) for k in range(n + 1)]
            xs = [L * grow * (k / n) + (0 if k in (0, n) else r.uniform(-.05, .05)) for k in range(n + 1)]
            poly(layer, [(x, 0, u) for x, u in zip(xs, up)] + [(x, 0, -d) for x, d in zip(xs, dn)], [(k, k + 1, n + 2 + k, n + 1 + k) for k in range(n)])
        for i in range(7 if t < 10 else 3):                      # bolts that jump along it
            sd = r.choice((-1, 1)); x = r.uniform(.2, 6.0) * grow
            zap((x, sd * w * .9), sd * r.uniform(.12, .5), r.uniform(.6, 1.3) * (.6 if t > 9 else 1), .024 * min(1, w * 5), r, 3 if t < 9 else 2, 7, .11, 2, .4, .8)
        for i in range(8):                                       # lines of speed inside
            needle('lav', (r.uniform(.5, 6.5) * grow, r.uniform(-.5, .5) * w), 0, r.uniform(.5, 1.0), .010 * min(1, w * 4), .5)
    flash((.02, 0), .62, t if t < 2 else t - 7, 9)
    sparks((.1, 0), 0, .9, 26, .20, t, random.Random(55), 1)
    if t < 10: lit((.2, 0), .8, .3)


def tower(t):
    """The rocket uppercut: two bolts wind round his way up, 3 units high; the foot of it dies first."""
    top = (.62, 1.25, 1.85, 2.35, 2.65, 2.85, 2.95, 3, 3, 3, 3, 3, 3, 3)[t]; foot = max(0, t - 5) * .33
    r = random.Random(300 + t // 2 * 3)
    if top > foot + .1:
        w = 1 - max(0, t - 6) / 9; h = cool(t, 14, .4)
        if t < 11: zap((0, foot), UP, top - foot, .092 * w, r, h, 13, .040, 4 if t < 8 else 1, .4, 1.25)
        for sd in (-1, 1): zap((sd * .14, foot), UP - sd * .05, (top - foot) * r.uniform(.55, .8), .034 * w, r, h, 9, .06, 2 if t < 8 else 0, .3, .9)
        for i in range(5):                                       # short arcs thrown round it as he goes past
            z = .35 + i * .55; q = t - 1 - i
            if 0 <= q <= 5 and z > foot: shock((0, z - .30), UP + (.5 if i % 2 else -.5), .75, .42 + .05 * q, .030 * (1 - q / 6.5), cool(q, 6, .4), r, 7)
    flash((0, .06), .60, t, 9, stretch=1.35)
    if t <= 8: floor(0, 1.2 * eo((t + 1) / 4) * (1 - .06 * t), .030 * (1 - t / 9.5), cool(t, 9), r, n=10)
    sparks((0, .1), UP, .45, 34, .26, t, random.Random(75))
    if t < 9: lit((0, top * .5), .9, .28 * (1 - t / 10))


def meteor(t):
    """The dive: the fists lead, the lightning is torn off upward behind them."""
    r = random.Random(320 + t); fx, fz = .37, .27
    for i, (dx, L, hw) in enumerate(((.02, 2.1, .125), (-.17, 1.55, .062), (.18, 1.7, .058))):
        n = 10; k = r.uniform(.85, 1.1); j = lambda e: r.uniform(-.055, .055) * min(1, e / 3)
        pts = [(fx + dx * min(1, .3 + e / 3) * (1 - .5 * e / n) + j(e), fz - .10 + .3 * abs(dx) + L * k * e / n) for e in range(n + 1)]
        banded(pts, [hw * min(1, .5 + e / 2) * (1 - e / n) ** .8 for e in range(n + 1)], 3, 'lav' if i else 'gold', .40)
    for sd in (-1, 1): zap((fx + sd * .12, fz + .2), UP - sd * r.uniform(.15, .4), r.uniform(.8, 1.2), .026, r, 3, 7, .09, 2, .4, .8)
    flash((fx, fz), .28, 1, 8, t // 2, 1.2)
    for i in range(9):
        q = random.Random(i + 330); f = ((t + i * .67) % 6) / 6
        needle(('lav', 'gold', 'vio')[i % 3], (fx + q.uniform(-.5, .5), .1 + 1.9 * f), UP, .34 * (1 - .5 * f), .010, .5)
    lit((fx, fz + .3), .8, .26)


def cataclysm(t):
    """Both fists on the floor: it opens under them, then the eruption runs away on both sides."""
    r = random.Random(340 + t // 2 * 3); c = t - 1
    if t == 0: star_ink(.95, (0, .12)); floor(0, .9, .03, 3, r, n=9); return
    flash((0, .16), 1.10, c, 11, stretch=1.3)
    rows = [(0, 3.1, .115, 0), (-.30, 2.2, .055, 0), (.32, 2.35, .058, 0), (-.72, 1.6, .036, 1), (.74, 1.7, .038, 1)]
    for sd in (-1, 1): rows += [(sd * 1.56, 2.3, .070, 2), (sd * 1.95, 1.2, .028, 3), (sd * 2.70, 1.9, .056, 4), (sd * 3.05, 1.0, .024, 5), (sd * 3.85, 1.5, .044, 6)]
    for x, L, w, t0 in rows:
        q = c - t0
        if 0 <= q <= 8:
            rr = random.Random(round(x * 100) + (t // 2) * 7)
            zap((x, 0), UP - x * .045, L * (.55, 1, 1.03, 1.05, 1.05, 1.02, .97, .9, .8)[q], w * (.8, 1, .92, .75, .55, .40, .27, .17, .10)[q], rr, (3, 3, 3, 3, 2, 2, 1, 1, 1)[q], 12 if L > 1.4 else 7, .045, (5 if L > 2.5 else 3 if L > 1.4 else 1) if q < 5 else 0, .3, 1.25 if L > 1.4 else .8)
            if t0 in (2, 4, 6): flash((x, .05), .42, q, 7, stretch=1.3)
    if c <= 15:                                                  # the cracks: they open with the eruption and cool down slowly
        far = min(4.1, .9 + .52 * c)
        for sd in (-1, 1):
            rr = random.Random(7 + sd); n = 22
            pts = [(sd * far * k / n, .012 + (.035 if k % 2 else -.01) * rr.uniform(.4, 1.4)) for k in range(n + 1)]
            rimmed(pts, [.036 * (1 - c / 17) * (1 - k / n) ** .35 for k in range(n)] + [0], cool(c, 16, .45), k=.8)
    for a, sp, d in ((.30, .42, 0), (2.84, .42, 0), (1.05, .30, .12), (2.05, .32, .08)):
        if 1 <= c <= 6: shock((0, .1), a, sp, .95 + d + .22 * c * (1 - .05 * c), .030 * (1 - c / 10), cool(c, 9, .3), r)
    for i in range(26):                                          # pieces of the floor thrown up: ink with a violet edge
        q = random.Random(i + 350); x0 = q.uniform(-1, 1) * 3.6; age = c - 1 - abs(x0) * 1.6
        if not 0 <= age < 13: continue
        z = q.uniform(.14, .27) * age - .0125 * age * age
        if z < -.02: continue
        g, sz = q.uniform(0, 6) + .5 * age * q.choice((-1, 1)), q.uniform(.03, .075)
        pts = [(x0 + .03 * age * (1 if x0 > 0 else -1) + sz * m * math.cos(g + b), z + sz * m * math.sin(g + b)) for b, m in ((0, 1.2), (1.9, .8), (3.4, 1), (4.7, .7))]
        poly('vio', [(x, 0, z) for x, z in pts], [(0, 1, 2, 3)])
        cx, cz = sum(p[0] for p in pts) / 4, sum(p[1] for p in pts) / 4
        poly('ink', [(cx + (x - cx) * .72, 0, cz + (z - cz) * .72) for x, z in pts], [(0, 1, 2, 3)])
    sparks((0, .1), UP, .95, 60, .30, c, random.Random(85))
    if c < 9: lit((0, .5), 1.7, .34 * (1 - c / 9))


def swirl(R, t, heat, r, arms=5, k=1.0):
    """The storm the cannon holds: a dark heart, arms of lightning wound round it. Never a smooth ball."""
    turn = math.tau / arms * t / 12
    n = 26; q = random.Random(40 + t // 2)
    m = [R * (1 + (.09 if i % 2 else -.05) * q.uniform(.2, 1.4)) for i in range(n)]
    poly('deep', [(m[i] * math.cos(math.tau * i / n - turn), 0, m[i] * math.sin(math.tau * i / n - turn)) for i in range(n)], [tuple(range(n))])
    for a in range(arms):
        q = random.Random(a * 9 + t // 2 * 5); b = math.tau * a / arms - turn; n = 11
        pts = [((.16 + .84 * i / n) * R * math.cos(b + 2.3 * i / n) * (1 + q.uniform(-.10, .10)), (.16 + .84 * i / n) * R * math.sin(b + 2.3 * i / n) * (1 + q.uniform(-.10, .10))) for i in range(n + 1)]
        banded(pts, [.074 * R / .62 * k * math.sin(math.pi * (i + .6) / (n + 1.0)) for i in range(n + 1)], heat, 'gold' if a % 2 else 'lav', .24)


def sun(t):
    r = random.Random(380 + t // 2 * 5); R = .62
    swirl(R, t, 3, r)
    star(9, .34 * (1 + .08 * (-1) ** (t // 2)), .36, random.Random(t // 2 + 3), 3)
    for i in range(6):                                           # it throws bolts, each three pictures long
        q = (t + i * 2) % 12
        if q > 3: continue
        a = math.tau * i * .382 + .6
        zap((R * .92 * math.cos(a), R * .92 * math.sin(a)), a + .5, (.30, .42, .36, .26)[q], (.026, .030, .018, .010)[q], random.Random(i * 7 + q), (3, 3, 2, 1)[q], 6, .13, 2 if q < 2 else 0, .4, .8)
    for i in range(10):                                          # and swallows slivers of light
        f = ((t + i * 1.2) % 12) / 12; a = math.tau * i * .382; d = 1.08 - .5 * f
        needle(('gold', 'lav', 'vio')[i % 3], (math.cos(a + f) * d, math.sin(a + f) * d), a + f + .5, .13 * math.sin(math.pi * min(1, f + .08)), .011, .5)
    lit((0, 0), .95, .20)


def nova(t):
    r = random.Random(400 + t // 2 * 3); c = t - 2
    if t < 2: swirl((.52, .34)[t], t * 5, 3, r); star_ink((.30, .85)[t], (0, 0)); return   # it falls in on itself first
    flash((0, 0), 1.45, c, 12)
    for i in range(13):
        a = math.tau * i / 13 + .13; L = (2.0, 1.25, 1.65)[i % 3]; q = c - i % 2
        if 0 <= q <= 7: zap((.25 * math.cos(a), .25 * math.sin(a)), a, L * (.7, 1, 1, .95, .88, .78, .65, .5)[q], .058 * (1, 1, .85, .66, .48, .34, .22, .13)[q], r, (3, 3, 3, 3, 2, 2, 1, 1)[q], 10, .07, 3 if q < 4 else 1, .4, 1.15)
    for a, sp, d in ((.35, .50, 0), (2.3, .38, .22), (3.7, .46, -.08), (5.3, .28, .30), (1.35, .22, .42)):
        if 1 <= c <= 8: shock((0, 0), a + .05 * c, sp * (1 - .03 * c), 1.0 + d + .17 * c * (1 - .04 * c), .036 * (1 - c / 11), cool(c, 11, .35), r)
    sparks((0, 0), UP, 1.8, 70, .32, c, random.Random(95))
    if c < 9: lit((0, 0), 1.8, .34 * (1 - c / 9))


def lance(t, n, s, seed):
    """The cannon's shot: a dart of lightning, its point ahead, arcs torn off behind it."""
    r = random.Random(seed + t // 2 * 5); b = 1 + .06 * math.sin(math.tau * t / n)
    pts = [(-1.15 * s, r.uniform(-.03, .03) * s), (-.62 * s, .05 * s * r.choice((-1, 1))), (-.34 * s, -.03 * s), (-.10 * s, .02 * s), (.10 * s, 0), (.46 * s * b, 0)]
    banded(pts, [0, .030 * s, .060 * s, .105 * s * b, .125 * s, 0], 3, 'gold')
    for sd in (-1, 1):
        for x, L in ((.06, .62), (-.20, .46)):
            zap((x * s, sd * .10 * s), math.pi - sd * r.uniform(.22, .50), L * s * r.uniform(.8, 1.1), .022 * s, r, r.choice((3, 3, 2)), 6, .11, 1, .5, .8 * max(.6, s))
    for i in range(6):
        q = random.Random(i + seed); f = ((t + i * n / 6) % n) / n
        needle(('gold', 'lav', 'vio')[i % 3], ((-.1 - .9 * f) * s, q.uniform(-.24, .24) * s * (1 + .5 * f)), math.pi, .16 * s * (1 - f), .012 * s * (1 - f), .4)
    lit((0, 0), .42 * s, .22)


def shot(t): lance(t, 8, 1.0, 240)
def dart(t): lance(t, 6, .52, 260)


def muzzle(t):
    r = random.Random(280 + t // 2)
    flash((.10, 0), .40, t, 7, stretch=1.35)
    for a, L, w in ((0, .85, .036), (.38, .62, .022), (-.38, .62, .022), (1.0, .34, .013), (-1.0, .34, .013)):
        if t <= 4: zap((.08, 0), a, L * (.8, 1, .95, .8, .6)[t], w * (1, 1, .7, .45, .25)[t], r, (3, 3, 2, 2, 1)[t], 6, .07, 1 if t < 3 else 0, .4, .8)
    sparks((.1, 0), 0, .5, 14, .15, t, random.Random(65))
    if t < 4: lit((.1, 0), .45, .3 * (1 - t / 4))


def charge(t):
    for i in range(10):                                          # slivers and arcs that fall into the barrel
        r = random.Random(i + 90); f = ((t + i) % 10) / 10; a = math.tau * i * .382 + .3; d = .62 * (1 - f) ** 1.3 + .05
        p = (math.cos(a) * d, math.sin(a) * d)
        if i % 3: needle(('lav', 'gold', 'vio')[i % 3], p, a, .15 * (.3 + f), .010 * (.4 + f), .5)
        elif f < .8: zap(p, a + math.pi, d * .8, .012, random.Random(i + t), 3 if f > .3 else 2, 5, .13, 0, .3, .5)
    star(7, .17 * (1 + .12 * (-1) ** t), .42, random.Random(t // 2), 3, layers=GOLDEN)
    lit((0, 0), .4, .24)


def frame(t):
    glow.hide_render = True
    (globals()[VAR] if VAR in SKILLS else trail if TRAIL else hit)(t)
    show()


kit.write_sheet(NAME + 'a' * ALOFT, SHEET, NF, frame, W, H, OX, OZ)
