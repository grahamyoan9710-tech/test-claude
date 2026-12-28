# Clash Horizon - Fuyuri's spirits: what her skills are made of. Paper talismans that carry a small jade foxfire.
# Usage: python3 h02_spirits.py <mark|charm|pop> <out_sheet.png>   (bpy module; SPP=8 for a quick look)
# mark: one of the papers that turn round the foe (loop). charm: the thrown talisman, flying toward +x (loop).
# pop: a mark or a charm blows up. 30 fps, origin = the middle of the paper.
import math, os, random, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import h02_kit as kit
from h02_kit import WHITE, burst, clamp01, disc, eo, lens, mk, paper, paper_picture, place, ribbon_mat, setp, sliver

VAR, SHEET = sys.argv[1:3]
MINT, JADE, DEEP, INK = (.42, 1.0, .60), (.006, .62, .22), (0.0, .085, .05), (0.0, .012, .010)
kit.CRIM, kit.PINK, kit.DEEP, kit.PLUM, kit.VIOLET, kit.STREAK, kit.EMBER = JADE, MINT, DEEP, INK, (0, .06, .11), MINT, (.70, 1.0, .50)
NF, SIZE = {'mark': (24, .8), 'charm': (8, 1.4), 'pop': (15, 2.2)}[VAR]
W = H = int(SIZE * kit.PXU) // 2 * 2
kit.stage(W, H)
rng = random.Random(5)
LIGHT = [(0.0, WHITE), (.42, MINT), (.66, JADE), (.92, DEEP)]
FIRE = [(0.0, (.90, 1.0, .92)), (.24, MINT), (.64, JADE), (.90, DEEP)]
BACK = [(0.0, MINT), (.40, JADE), (.80, DEEP)]
IMG = paper_picture((.004, .23, .10))


def wisp(name, phase, seed=1):
    """A foxfire along +x: a round head at 0 and three tongues that lick back from it, the long one 1 long. A dark jade skin
    behind, a mint heart in front, a small white core; now and then the long tongue drops its tip."""
    vs, uvs, fs = [], [], []

    def leaf(L, w, lean, lag, x0, depth, b0, b1, head=.24, cut=1.0):
        n, first = 26, len(vs)
        for i in range(n + 1):
            u = i / n * cut
            hw = w * (math.sqrt(max(0, 1 - (1 - u / head) ** 2)) if u < head else (1 - (u - head) / (1 - head)) ** 1.25)
            sway = .20 * L * u ** 1.6 * math.sin(phase + lag - u * 3.6)
            x, z = x0 - L * u, lean * L * u ** .8 + sway
            for v in (-1, -.5, 0, .5, 1):
                vs.append((x, depth, z + v * hw)); uvs.append((b0 + (b1 - b0) * max(abs(v), 1 - u / .12 if u < .12 else 0, (u - .35) / .65), u))
            if i:
                for q in range(4): k = first + 5 * (i - 1) + q; fs.append((k, k + 5, k + 6, k + 1))
    beat = .5 + .5 * math.sin(phase + seed)
    for L, w, lean, lag, x0 in ((1.0, .165, 0, 0, .16), (.62 + .10 * beat, .110, .30, 1.7, .13), (.50 + .12 * (1 - beat), .105, -.34, 3.4, .13)):
        leaf(L, w, lean, lag, x0, 0, .70, 1.0)
        leaf(L * .66, w * .60, lean, lag, x0 - .045, -.02, .28, .62)
    leaf(.24, .055, 0, 0, .085, -.04, 0, .2)
    if beat > .55:                                                     # a tip that lets go
        f = (beat - .55) / .45
        z = .20 * math.sin(phase - 3.6)
        k = len(vs)
        for x, y in ((.10, 0), (0, .032), (-.16, 0), (0, -.032)): vs.append((-.92 - .22 * f + x * (1 - .4 * f), 0, z + y * (1 - .4 * f))); uvs.append((.74, 0))
        fs.append((k, k + 1, k + 2, k + 3))
    return mk(name, vs, fs, uvs, kit.cel_mat(name, FIRE, seed))


def arc(name, r, a0, a1, w, seed):
    """A brush stroke round the origin, from a0 to a1: thin at both ends, its hot edge outside."""
    vs, uvs, fs, n = [], [], [], 40
    for i in range(n + 1):
        u = i / n
        a, hw = a0 + (a1 - a0) * u, w * math.sin(math.pi * min(1, .04 + u * .96)) ** .8
        for rr, v in ((r - hw, 0.0), (r, 1.0)): vs.append((rr * math.cos(a), 0, rr * math.sin(a))); uvs.append((u, v))
        if i: k = 2 * (i - 1); fs.append((k, k + 2, k + 3, k + 1))
    return mk(name, vs, fs, uvs, ribbon_mat(name, seed))


FLAMES = [[wisp(f'w{s}{i}', math.tau * i / 8 + s, seed=s) for i in range(8)] for s in range(1 if VAR != 'pop' else 7)]


def flame(which, t, **kw):
    ob = FLAMES[which][int(t) % 8]
    place(ob, **kw)
    return ob


if VAR == 'mark':
    P0, HALO = paper('p', IMG, 2.0, (0, 8)), disc('halo', JADE, 1.2)

    def frame(t):
        a = math.tau * t / NF
        P0.hide_render = False
        P0.rotation_euler, P0.scale = (.10 * math.sin(a), .10 * math.sin(a), a), (.70,) * 3
        P0.location = (0, -.2, .014 * math.sin(a))
        setp(P0, lit=1.25 + .25 * math.sin(2 * a))
        flame(0, t, pos=(0, .02), ang=-math.pi / 2, s=.34, sy=.42)     # the foxfire burns behind the paper, its tail up
        place(HALO, s=.21, y=.5); setp(HALO, op=.35)

elif VAR == 'charm':
    P0 = paper('p', IMG, 2.0, (0, 8))
    LINE = [sliver(f'l{i}', 1.2) for i in range(4)]

    def frame(t):
        a = math.tau * t / NF
        P0.hide_render = False                                         # it flies like a blade, top first
        P0.rotation_euler, P0.scale = (.75 + .35 * math.sin(a), math.pi / 2 + .05 * math.sin(a), 0), (.80,) * 3
        P0.location = (.02, -.2, 0)
        setp(P0, lit=1.5)
        flame(0, t, pos=(.11, 0), ang=0, s=.68, sy=.95)
        for i, ob in enumerate(LINE):
            q = (t + i * 2.0) % NF / NF
            place(ob, pos=(-.10 - .42 * q, (.085, -.075, .05, -.105)[i]), s=.10 * (1 - q) + .02, sy=.014, y=-.3)
            setp(ob, col=(WHITE, MINT)[i % 2], k=4, op=1)

else:
    HALO, GLINT = disc('halo', JADE, 1.4), burst('glint', 4, .035, LIGHT, 1, 2.5)
    FRONT, REAR = burst('front', 8, .34, LIGHT, 6), burst('rear', 9, .24, BACK, 7, 1.5)
    ARCS = [(arc(f'a{i}', r, a0, a0 + da, w, 3 + i), t0) for i, (r, a0, da, w, t0) in
            enumerate(((.46, 2.3, 1.5, .085, 1), (.52, 5.2, 1.25, .075, 1), (.36, .7, 1.0, .05, 2)))]
    HALF = [paper(f'h{i}', IMG, 4.0 + i, ((4, 8), (0, 4))[i]) for i in (0, 1)]
    SPARK = [sliver(f's{i}') for i in range(20)]
    DROP = [sliver(f'd{i}', .6) for i in range(5)]
    fly = [dict(a=math.tau * (i + rng.uniform(.2, .8)) / 7, r=rng.uniform(.50, .82), s=rng.uniform(.26, .42), late=i % 3 * .5, life=rng.uniform(8, 12)) for i in range(7)]
    bits = [dict(a=rng.uniform(0, math.tau), r=rng.uniform(.35, .95), s=rng.uniform(.6, 1.3), born=rng.choice((1, 1, 2, 3)), life=rng.randint(5, 10)) for _ in range(25)]

    def frame(t):
        if t <= 6: place(HALO, s=.50 + .25 * eo(t / 4), y=.5); setp(HALO, op=.32 * (1 - t / 7))
        for i, h in enumerate(HALF):                                   # the paper flares, then its two halves burn away
            q, d = eo((t - 1) / 7), (1, -1)[i]
            h.hide_render = False
            h.location, h.scale = (d * .20 * q, -.4, d * .16 * q + .05 * q), (.78,) * 3
            h.rotation_euler = (.9 * q * d, .35 * d * q * 2, 1.4 * q)
            setp(h, lit=(3.4, 3.0, 2.2)[t] if t < 3 else 1.3, burn=-.25 + 1.9 * clamp01((t - 2) / 7))
        if t < 3: place(GLINT, ang=.10, s=(.62, .95, .55)[t], sy=(.62, .60, .30)[t], y=-.6)
        if 1 <= t <= 5:
            place(FRONT, s=.52 * (0, .92, 1.05, 1.12, 1.18, 1.22)[t], ang=.2, y=-.1)
            setp(FRONT, inner=(-1, -1, .25, .62, .86, 1.02)[t], cool=(0, 0, 0, .2, .55, .8)[t])
        if 1 <= t <= 4: place(REAR, s=.62 * (0, .80, 1.10, 1.2, 1.26)[t], ang=-.1, y=.1); setp(REAR, inner=(-1, -1, -1, .5, .85)[t])
        for ob, t0 in ARCS:                                            # torn strokes that open round the blast
            q = t - t0
            if 0 <= q <= 6:
                place(ob, ang=.55 * eo(q / 5), s=.80 + .42 * eo(q / 4), y=-.05)
                setp(ob, head=(.6, 1.01)[min(q, 1)], ero=-.6 if q < 2 else -.45 + 2.0 * clamp01((q - 1) / 6), cool=(0, 0, .6, 1)[min(q, 3)], scroll=.2 * q)
        for i, d in enumerate(fly):                                    # the spirits get out and curl upwards
            q = t - 1 - d['late']
            if not 0 <= q < d['life']: continue
            f = q / d['life']
            r, a = d['r'] * eo(q / 7), d['a'] + .9 * f
            x, z = r * math.cos(a), r * math.sin(a) + .30 * f * f
            dr = max(.03, d['r'] * 3 / 7 * (1 - min(1, q / 7)) ** 2)
            da = r * .9 / d['life']
            vx, vz = dr * math.cos(a) - da * math.sin(a), dr * math.sin(a) + da * math.cos(a) + .60 * f / d['life']
            s = d['s'] * min(1, .55 + q * .25) * (1 - f ** 3)
            setp(flame(i, t, pos=(x, z), ang=math.atan2(vz, vx), s=s * 1.15, sy=s * (1.1 - .5 * f), y=-.2 - .01 * i), cool=clamp01((f - .5) * 1.6))
        for i, (ob, d) in enumerate(zip(SPARK + DROP, bits)):
            q = t - d['born']
            if not 0 <= q < d['life']: continue
            f = q / d['life']
            r = d['r'] * eo((q + 1.5) / 7)
            place(ob, pos=(r * math.cos(d['a']), r * math.sin(d['a']) + .10 * f * f), ang=d['a'], s=(.11 if q < 2 else .055) * d['s'] * (1 - .5 * f), sy=.026 * d['s'] * (1 - f), y=-.3)
            setp(ob, col=INK if ob in DROP else (WHITE, MINT, JADE)[i % 3], k=0 if ob in DROP else 5.5 - 3 * f, op=1)


kit.write_sheet(VAR, SHEET, NF, lambda t: ([setattr(o, 'hide_render', True) for o in kit.sc.collection.objects if o.type == 'MESH'], frame(t)), W, H)
