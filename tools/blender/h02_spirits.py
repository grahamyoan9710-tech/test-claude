# Clash Horizon - Fuyuri's spirits: what her skills are made of. Paper talismans that carry a small jade foxfire.
# Usage: python3 h02_spirits.py <effect> <out_sheet.png>   (bpy module; SPP=8 for a quick look)   30 fps
# mark: one of the papers that turn round the foe (loop). charm: the thrown talisman, flying toward +x (loop).
# pop: a mark or a charm blows up. palm: the foxfire that leaves her bare hand (loop). Origin = the middle.
# slide: foxfires light up behind her sliding palm. spiral, spiral_front: rising round her, behind and before her.
# ward: her guard before a throw. lift, lift_front: the papers that carry her up (loop). Origin = between her feet.
# storm, storm_front: a hundred papers climb round the foe and light up, one by one. final: the giant talisman falls on the foe
# and bursts. Origin = between the feet of the foe.
# trap: the seal on the floor (loop). seal: it closes and bursts. slam: the glaive hits the floor. Origin = on the floor.
# Her counter. guard: a wall of papers snaps shut in front of her palm. Origin = between her feet. catch: the blow is stopped there
# and turned round. riposte: she sends it back through the foe, toward +x. Origin = the middle.
import math, os, random, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import h02_kit as kit
from h02_kit import WHITE, burst, clamp01, disc, ei, eo, lens, mk, paper, paper_picture, place, ribbon_mat, setp, sliver

VAR, SHEET = sys.argv[1:3]
MINT, CREAM, JADE, DEEP, INK = (.42, 1.0, .60), (1.0, .70, .32), (.006, .62, .22), (0.0, .085, .05), (0.0, .012, .010)
kit.CRIM, kit.PINK, kit.DEEP, kit.PLUM, kit.VIOLET, kit.STREAK, kit.EMBER = JADE, MINT, DEEP, INK, (0, .06, .11), MINT, (.70, 1.0, .50)
KIND, FRONT = VAR.split('_')[0], VAR.endswith('front')
NF, W, H, OZ, FIRES = {'mark': (24, .8, 1.0, -.1, 1), 'charm': (8, 1.8, .9, 0, 1), 'pop': (15, 2.6, 2.8, 0, 7), 'palm': (8, 2.4, 1.2, 0, 3),
                       'slide': (15, 3.0, 1.8, -.6, 7), 'spiral': (17, 3.6, 3.8, -1.4, 4), 'ward': (26, 2.2, 2.4, -.8, 5),
                       'lift': (12, 1.8, 2.0, .3, 5), 'trap': (24, 2.2, 1.4, -.25, 4), 'seal': (18, 4.0, 4.0, -1.3, 9), 'slam': (17, 4.4, 4.0, -1.3, 9),
                       'storm': (46, 3.7, 3.3, -1.05, 8), 'final': (30, 4.6, 4.8, -.9, 12),
                       'guard': (17, 3.0, 2.8, -.76, 6), 'catch': (12, 2.8, 2.6, 0, 4), 'riposte': (15, 5.0, 3.6, 0, 14)}[KIND]
W, H = (int(x * kit.PXU) // 2 * 2 for x in (W, H))
kit.stage(W, H, 0, OZ)
rng = random.Random(5)
LIGHT = [(0.0, WHITE), (.42, MINT), (.66, JADE), (.92, DEEP)]
FIRE = [(0.0, (.80, 1.0, .84)), (.16, (.11, .80, .36)), (.64, JADE), (.90, DEEP)]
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
        for x, y in ((.10, 0), (0, .032), (-.16, 0), (0, -.032)): vs.append((-.88 - .16 * f + x * (1 - .4 * f), 0, z + y * (1 - .4 * f))); uvs.append((.74, 0))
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


FLAMES = [[wisp(f'w{s}{i}', math.tau * i / 8 + s, seed=s) for i in range(8)] for s in range(FIRES)]


FLOOR = kit.bpy.data.objects.new('floor', None)          # what lies on the floor: a plane seen almost from the side
kit.sc.collection.objects.link(FLOOR)
FLOOR.rotation_euler.x = math.radians(-75)


def lying(ob):
    ob.parent = FLOOR
    return ob


def helix(name, r0, r1, z0, z1, a0, turns, w, seed):
    """A brush stroke that climbs round her, thin at both ends; only the half behind her, or the half before her."""
    vs, uvs, fs, n = [], [], [], 90
    for i in range(n + 1):
        u = i / n
        a, r = a0 + math.tau * turns * u, r0 + (r1 - r0) * u
        hw = w * math.sin(math.pi * min(1, .03 + u * .97)) ** .7
        for v in (0, 1): vs.append((r * math.cos(a), r * math.sin(a), z0 + (z1 - z0) * u + (v - .5) * 2 * hw)); uvs.append((u, v))
        if i and (math.sin(a) < 0) == FRONT: k = 2 * (i - 1); fs.append((k, k + 2, k + 3, k + 1))
    return mk(name, vs, fs, uvs, ribbon_mat(name, seed))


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

elif VAR == 'pop':
    HALO, GLINT = disc('halo', JADE, 1.4), burst('glint', 4, .035, LIGHT, 1, 2.5)
    FORE, REAR = burst('front', 8, .34, LIGHT, 6), burst('rear', 9, .24, BACK, 7, 1.5)
    ARCS = [(arc(f'a{i}', r, a0, a0 + da, w, 3 + i), t0) for i, (r, a0, da, w, t0) in
            enumerate(((.46, 2.3, 1.5, .085, 1), (.52, 5.2, 1.25, .075, 1), (.36, .7, 1.0, .05, 2)))]
    HALF = [paper(f'h{i}', IMG, 4.0 + i, ((4, 8), (0, 4))[i]) for i in (0, 1)]
    SPARK = [sliver(f's{i}') for i in range(20)]
    DROP = [sliver(f'd{i}', .6) for i in range(5)]
    fly = [dict(a=math.tau * (i + rng.uniform(-.1, 1.1)) / 7, r=rng.uniform(.34, .88), s=rng.uniform(.22, .46), late=rng.uniform(0, 2), life=rng.uniform(8, 12)) for i in range(7)]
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
            place(FORE, s=.52 * (0, .92, 1.05, 1.12, 1.18, 1.22)[t], ang=.2, y=-.1)
            setp(FORE, inner=(-1, -1, .25, .62, .86, 1.02)[t], cool=(0, 0, 0, .2, .55, .8)[t])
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
            setp(ob, col=INK if ob in DROP else (WHITE, MINT, CREAM)[i % 3], k=0 if ob in DROP else 5.5 - 3 * f, op=1)

elif VAR == 'palm':
    SHELL = [arc(f's{i}', .30, a0, a1, w, 5 + i) for i, (a0, a1, w) in enumerate(((-1.25, .55, .045), (.75, 1.45, .028)))]
    LINE = [sliver(f'l{i}', 1.2) for i in range(5)]

    def frame(t):
        a = math.tau * t / NF
        flame(0, t, pos=(.13, 0), ang=0, s=.95, sy=1.20)
        for i in (1, 2):                                               # two small spirits turn round it
            b = a + math.pi * i
            flame(i, t + 3 * i, pos=(-.10 + .05 * math.cos(b), .20 * math.sin(b)), ang=.5 * math.cos(b), s=.40, y=-.2 * math.cos(b))
        for i, ob in enumerate(SHELL):                                 # the air it pushes: a torn stroke ahead of it
            place(ob, pos=(.02 + .012 * math.sin(a + i), 0), s=1 + .03 * math.sin(a + 2 * i), y=-.3); setp(ob, head=1.01, ero=-.6, scroll=t / NF * 1.4)
        for i, ob in enumerate(LINE):
            q = (t + i * 1.6) % NF / NF
            place(ob, pos=(-.20 - .55 * q, (.15, -.13, .04, -.20, .22)[i]), s=.13 * (1 - q) + .02, sy=.016, y=-.3)
            setp(ob, col=(WHITE, MINT)[i % 2], k=4, op=1)

elif VAR == 'slide':
    LINE = [sliver(f'l{i}', 1.5) for i in range(7)]
    ROW = [(x, s, 5 - i * .8) for i, (x, s) in enumerate(((-1.02, .40), (-.80, .62), (-.66, .34), (-.38, .74), (-.12, .46), (.02, .30), (.24, .60)))]   # the nearest to her lights last

    def frame(t):
        for i, (x, s, born) in enumerate(ROW):
            q = t - (6 - born) * .7
            if not 0 <= q < 9: continue
            f = q / 9
            k = (.7, 1.1, 1.0)[int(q)] if q < 3 else 1 - .75 * f * f
            flame(i, t + i, pos=(x - .05 * f, .05 + .10 * f), ang=-math.pi / 2 - .5 * (1 - f), s=s * k, sy=s * k * (1.25 - .7 * f), y=-.01 * i)
            setp(FLAMES[i][int(t + i) % 8], cool=clamp01((f - .55) * 1.8))
        for i, ob in enumerate(LINE):                                  # the air she cuts, low on the floor
            q = (t - i % 3) / 6
            if 0 <= q < 1: place(ob, pos=(.25 - 1.0 * q - .12 * i, (.03, .10, .30, .48, .20, .07, .38)[i]), s=.34 * (1 - q) + .02, sy=.018, y=-.4); setp(ob, col=(WHITE, MINT, JADE)[i % 3], k=4, op=1)

elif KIND == 'spiral':
    COIL = [(helix(f'c{i}', r0, r1, z0, z1, a0, 1.35, w, 3 + i), t0) for i, (r0, r1, z0, z1, a0, w, t0) in
            enumerate(((.30, .50, .02, 1.45, 3.4, .085, 0), (.38, .44, .00, 1.20, .6, .055, 2), (.24, .58, .25, 1.70, 5.0, .040, 3)))]
    BIT = [sliver(f's{i}') for i in range(12)]
    seeds = [(rng.uniform(0, math.tau), rng.uniform(.2, .55), rng.uniform(0, 1.0), rng.uniform(0, 7)) for _ in BIT]

    def frame(t):
        for ob, t0 in COIL:
            q = t - t0
            if not 0 <= q < 12: continue
            place(ob); setp(ob, head=.16 + .86 * eo((q + 1) / 6), ero=-.6 + 2.1 * clamp01((q - 2) / 9), cool=(0, 0, 0, .35, .7)[q] if q < 5 else 1, scroll=.15 * q)
        for i in range(FIRES):                                         # four spirits climb ahead of the strokes
            q = t - i * 1.5
            if not 0 <= q < 12: continue
            f = q / 12
            a, r, z = 3.4 + 1.6 * i + 8.0 * eo(f) , .36 + .16 * f, .10 + 1.45 * eo(f * 1.1)
            if (math.sin(a) < 0) != FRONT: continue
            s = .50 * min(1, .6 + q * .2) * (1 - f ** 3)
            flame(i, t + 2 * i, pos=(r * math.cos(a), z), ang=math.atan2(.55, -r * math.sin(a) * 3), s=s, sy=s * 1.15, y=r * math.sin(a))
        for i, (ob, (a, r, z, t0)) in enumerate(zip(BIT, seeds)):
            q = t - t0
            if not 0 <= q < 8 or i % 2 == FRONT: continue
            place(ob, pos=(r * math.cos(a), z + .10 * q), ang=math.pi / 2, s=.09 * (1 - q / 8) + .01, sy=.022 * (1 - q / 8), y=-.5 if FRONT else .5); setp(ob, col=(WHITE, MINT, CREAM)[i % 3], k=3.5, op=1)

elif VAR == 'ward':
    ARCS = [(arc(f'a{i}', .56, a0, a1, w, 3 + i), t0) for i, (a0, a1, w, t0) in enumerate(((1.25, .30, .040, 1), (.12, -.62, .050, 3), (-.80, -1.20, .026, 5)))]

    def frame(t):
        gone = clamp01((t - 20) / 6)
        for ob, t0 in ARCS:
            q = t - t0
            if q >= 0: place(ob, pos=(.10, .62), y=-.1); setp(ob, head=.25 + .77 * eo((q + 1) / 5), ero=-.6 + 2.2 * gone, cool=(0, 0, .3, .6)[min(q, 3)], scroll=.05 * q)
        for i in range(FIRES):                                         # five spirits answer, one after the other, along the stroke
            q = t - 1.2 * i
            if q < 0: continue
            a = 1.15 - .575 * i
            s = (.34, .42, .54, .44, .30)[i] * (min(1, .45 + q * .25) + (.25 if 1 < q <= 3 else 0)) * (1 - gone)
            if s > .02: flame(i, t + 3 * i, pos=(.10 + .56 * math.cos(a), .60 + .56 * math.sin(a) + .012 * math.sin(t * .8 + i)), ang=-math.pi / 2 + .25 * math.cos(a), s=s, sy=s * 1.25, y=-.3)

elif KIND == 'lift':
    RING = [paper(f'p{i}', IMG, 2.0 + i % 3, (0, 8)) for i in range(15)]

    def frame(t):
        for i, ob in enumerate(RING):                                  # a cloud of papers, turning like a leaf storm
            a = math.tau * (3 * t / NF + i) / len(RING)                # every third paper is alike, so it loops
            r, z = (.42, .31, .20)[i % 3], (-.01, -.10, -.19)[i % 3]
            if (math.sin(a) < 0) != FRONT: continue
            ob.hide_render = False
            ob.location, ob.scale = (r * math.cos(a), r * math.sin(a), z + .02 * math.sin(3 * a)), ((.72, .62, .54)[i % 3],) * 3
            ob.rotation_euler = (1.25 + 1.9 * (i % 3 == 1) + .3 * math.sin(a), .35 * math.cos(a), a + math.pi / 2)
            setp(ob, lit=1.5 if FRONT else 1.0)
        if not FRONT:
            for i in range(FIRES):
                x, z, s = ((-.31, -.17, .34), (.30, -.12, .42), (.04, -.24, .74), (-.15, -.22, .50), (.17, -.25, .30))[i]
                flame(i, t + 3 * i, pos=(x, z), ang=math.pi / 2 + .3 * x, s=s, sy=s * .8, y=.35)

elif VAR in ('trap', 'seal', 'slam'):
    N = 8
    SLIP = [lying(paper(f'p{i}', IMG, 2.0, (0, 8))) for i in range(N)] if VAR != 'slam' else []
    LINK = [lying(arc(f'k{i}', .52, a, a + d, w, 3 + i)) for i, (a, d, w) in enumerate(((.10, .95, .10), (1.25, .55, .06), (2.05, 1.25, .12), (3.55, .60, .07), (4.35, 1.15, .11), (5.70, .45, .06)))]
    STAR = [lying(burst('st0', 9, .30, LIGHT, 6)), lying(burst('st1', 11, .22, BACK, 7, 1.5))]
    HALO = lying(disc('halo', JADE, 1.4))

    if VAR == 'trap':
        def frame(t):
            a = math.tau * t / NF / N                                  # it turns by one paper per loop
            beat = .5 + .5 * math.sin(math.tau * t / NF)
            for i, ob in enumerate(SLIP):
                b = a + math.tau * i / N
                ob.hide_render = False
                ob.location, ob.scale = (.52 * math.cos(b), -.02, .52 * math.sin(b)), (.72,) * 3
                ob.rotation_euler = (0, math.pi / 2 - b, 0)
                setp(ob, lit=1.25 + .5 * beat)
            for i, ob in enumerate(LINK): place(ob, s=1 - .02 * beat, y=.02); setp(ob, head=1.01, ero=-.6, cool=.55 - .4 * beat, scroll=t / NF * 1.4)
            place(HALO, s=.75, y=.05); setp(HALO, op=.30 + .15 * beat)
            for i in range(FIRES):
                b = math.tau * (i + .5) / FIRES + .4
                flame(i, t + 2 * i, pos=(.40 * math.cos(b), .06 + .40 * .26 * math.sin(b)), ang=-math.pi / 2, s=.30 + .04 * math.sin(t * .8 + i), sy=.40, y=.3 * math.sin(b))
    else:
        T0 = 5 if VAR == 'seal' else 0; X = 0 if T0 else .12               # the seal closes on the foe first, then it bursts; the slam runs ahead
        UP = [(.03, 1.45, 0, .1), (-.20, 1.02, 0, -.9), (.25, .84, 1, .8), (-.36, .60, 1, -1.1), (.42, 1.00, 1, 1.1), (-.55, .74, 2, -1.2), (.60, .48, 2, 1.3), (-.74, .32, 3, -1.6), (.80, .56, 3, 1.5)]
        if VAR == 'slam': UP = [(.02, .70, 0, -1.2), (.16, 1.25, 0, .3), (.34, .82, 1, .5), (.52, 1.32, 2, .8), (.74, .66, 3, .7), (.90, 1.10, 4, 1.0), (1.12, .54, 5, 1.0), (1.26, .82, 6, 1.3), (-.16, .42, 1, -1.6)]
        BIT = [sliver(f's{i}') for i in range(22)]
        fly = [(rng.uniform(-.9, .9), rng.uniform(.5, 1.5), rng.choice((0, 0, 1, 2)), rng.randint(6, 11), rng.uniform(.7, 1.3)) for _ in BIT]
        FREE = [paper(f'f{i}', IMG, 5.0 + i, (0, 8)) for i in range(5)]
        toss = [(-.62, 1.15), (.70, 1.25), (-.25, 1.55), (.32, 1.00), (.95, .75)]

        def frame(t):
            if t < T0:
                k = 1 - ei(t / T0) * .8
                for i, ob in enumerate(SLIP):
                    b = math.tau * i / N + 1.6 * ei(t / T0)
                    ob.hide_render = False
                    ob.location, ob.scale, ob.rotation_euler = (.52 * k * math.cos(b), -.02, .52 * k * math.sin(b)), (.72,) * 3, (0, math.pi / 2 - b, 0)
                    setp(ob, lit=1.6 + .5 * t)
                for ob in LINK: place(ob, ang=1.6 * ei(t / T0), s=k); setp(ob, head=1.01, ero=-.6, cool=0, scroll=.3 * t)
                place(HALO, s=.8 * k + .2, y=.05); setp(HALO, op=.5)
                return
            q = t - T0
            if q < 6: place(HALO, s=1.0 + .2 * q, y=.05); setp(HALO, op=.6 * (1 - q / 6))
            if q <= 5:
                place(STAR[0], pos=(X, 0), s=(.75, 1.15, 1.25, 1.3, 1.34, 1.36)[q], y=-.02); setp(STAR[0], inner=(-1, -1, .2, .55, .82, 1.02)[q], cool=(0, 0, 0, .2, .55, .8)[q])
                place(STAR[1], pos=(X, 0), s=(.7, 1.3, 1.45, 1.5, 1.55, 1.58)[q], ang=.3, y=.02); setp(STAR[1], inner=(-1, -1, 0, .45, .8, 1.02)[q])
            for i, ob in enumerate(LINK):                              # torn strokes run out along the floor
                if q <= 7: place(ob, pos=(X, 0), ang=.4 * eo(q / 6), s=.9 + 1.1 * eo((q + 1) / 6), y=-.01); setp(ob, head=1.01, ero=-.6 + 2.1 * clamp01((q - 1) / 6), cool=(0, 0, .5, 1)[min(q, 3)], scroll=.2 * q)
            for i, (x, h, t0, d) in enumerate(UP):                     # a wall of foxfire, highest in the middle
                j = q - t0
                if j < 0: continue
                f = j / (8 + i % 4)
                if f >= 1: continue
                k = (.55, 1.08, 1.0, .97)[j] if j < 4 else .97 * (1 - f ** 3)
                ob = flame(i, t + 3 * i, pos=(x * (1 + .15 * f) + .05 * d * f, .08 + (.25 + .5 * (i % 3)) * h * f * f), ang=-math.pi / 2 - d * .22, s=h * k, sy=h * k * (1.25 - .75 * f) + .05, y=-.05 - .02 * (i % 3))
                setp(ob, cool=clamp01((f - .5) * 1.7))
            for i, (ob, (x, h)) in enumerate(zip(FREE, toss)):         # papers thrown up, burning
                f = q / 12
                if f > 1 or q < 1: continue
                ob.hide_render = False
                ob.location, ob.scale = (x * eo(f * 1.2), -.5, .1 + h * eo(f) - .12 * f * f), (.62,) * 3
                ob.rotation_euler = (2.2 * f * (i - 1), 1.5 * f, 2.6 * f * (-1) ** i + .4 * i)
                setp(ob, lit=1.6, burn=-.25 + 1.9 * clamp01((q - 3 - .5 * i) / 7))
            for i, (ob, (x, h, t0, life, s)) in enumerate(zip(BIT, fly)):
                j = q - t0
                if not 0 <= j < life: continue
                f = j / life
                place(ob, pos=(x * eo(f + .15), h * eo(f + .1) * .8), ang=math.atan2(h, x), s=(.13 if j < 2 else .07) * s * (1 - .5 * f), sy=.028 * s * (1 - f), y=-.6)
                setp(ob, col=INK if i % 6 == 5 else (WHITE, MINT, CREAM)[i % 3], k=0 if i % 6 == 5 else 5 - 3 * f, op=1)

elif VAR == 'guard':
    N, CX, CZ, R = 5, .06, .62, .52                                    # the wall: papers end to end on an arc, from the floor to over her head
    SLOT = [-.98 + .49 * i for i in range(N)]
    SLIP = [paper(f'p{i}', IMG, 2.0 + .3 * i, (0, 8)) for i in range(N)]
    BACKS = [(arc('b0', R + .075, -1.36, 1.34, .150, 3), 1), (arc('b1', R + .19, .85, -.30, .040, 5), 3), (arc('b2', R + .17, -1.10, -.50, .030, 8), 4)]
    BIT = [sliver(f's{i}') for i in range(9)]
    seeds = [(rng.uniform(-1.2, 1.2), rng.uniform(.05, .22), rng.randint(2, 5), rng.uniform(.7, 1.3)) for _ in BIT]
    HALO = disc('halo', JADE, 1.2)

    def frame(t):
        gone = t - 12                                                  # the guard drops, or the blow lands: the papers go up in jade fire
        if gone < 3: place(HALO, pos=(CX + .42, CZ), s=.62, sy=.95, y=.6); setp(HALO, op=.30 * min(1, t / 3) * (1 if gone < 0 else 1 - gone / 3))
        for ob, t0 in BACKS:
            q = t - t0
            if q >= 0: place(ob, pos=(CX, CZ), y=.05, s=1 + .10 * eo(gone / 5)); setp(ob, head=.30 + .72 * eo((q + 1) / 3), ero=-.6 + 2.2 * clamp01(gone / 4), cool=(0, 0, .5, 1)[min(q, 3)] if gone < 0 or gone > 1 else 0, scroll=.09 * q)
        for i, ob in enumerate(SLIP):                                  # they leave her palm one after the other and lock
            late = .5 * abs(i - 2)
            q = t - late
            if q < 0: continue
            k = eo((q + .6) / 2.6)
            a, r = SLOT[i] * k * (1 + .10 * math.sin(math.pi * clamp01(q / 4))), .30 + (R - .30) * k
            b = eo((gone - .4 * i) / 5) if gone > 0 else 0
            r += .16 * b
            ob.hide_render = False
            ob.location = (CX + r * math.cos(a), -.2 - .01 * i, CZ + r * math.sin(a) + .10 * b * b)
            ob.scale = (.74 * (1 + .10 * (1 - k)),) * 3
            ob.rotation_euler = (.12 * math.sin(.7 * t + i), -a - .5 * b * (1, -1)[i % 2], .55 * (1 - k) + .18 * math.sin(.5 * t + 1.3 * i))
            wave = max(0, 1 - abs((t * .8 - 3) % 8 - i) / 1.2)         # a light runs up the wall
            lock = q - 2.6
            setp(ob, lit=3.4 if 0 <= lock < 1 else 3.0 if 0 <= gone < 1 else 1.35 + .9 * wave, burn=-1.0 if gone < 1 else -.25 + 1.9 * clamp01((gone - .5 - .3 * i) / 4))
        for i in range(FIRES):                                         # spirits burn along its outer edge, and lick upwards
            q = t - 2 - .7 * i
            if q < 0: continue
            a = -1.02 + .40 * i
            z = (.34, .46, .40, .56, .44, .62)[i] * (min(1, .5 + q * .25) + (.2 if 1 < q <= 3 else 0)) * (1 - clamp01((gone - 1) / 4)) * (1.25 if 0 <= gone < 2 else 1)
            if z > .04: flame(i, t + 3 * i, pos=(CX + (R + .10) * math.cos(a), CZ + (R + .10) * math.sin(a)), ang=-math.pi / 2 - .75 * math.cos(a) * (1 - .35 * i / 5), s=z, sy=z * 1.15, y=.02 + .01 * i)
        for i, (ob, (a, d, t0, z)) in enumerate(zip(BIT, seeds)):
            for q in (t - t0, gone - i % 3):
                if 0 <= q < 5:
                    r = R + .06 + d * eo((q + 1) / 5) * (1.6 if gone >= 0 else 1)
                    place(ob, pos=(CX + r * math.cos(a), CZ + r * math.sin(a)), ang=a, s=.10 * z * (1 - q / 5) + .01, sy=.026 * z * (1 - q / 6), y=-.5); setp(ob, col=(WHITE, MINT, CREAM)[i % 3], k=4.5, op=1)

elif VAR == 'catch':
    DARK = [(0.0, INK), (.50, DEEP), (.70, JADE), (.86, MINT)]
    HALO, GLINT = disc('halo', JADE, 1.5), burst('glint', 4, .03, LIGHT, 1, 2.6)
    BLOT, RIMS = burst('blot', 9, .50, DARK, 4), burst('rims', 7, .30, LIGHT, 9, 1.4)
    TURN = [(arc(f'a{i}', r, a0, a0 + da, w, 3 + i), t0, z) for i, (r, a0, da, w, t0, z) in
            enumerate(((.40, 2.6, 2.3, .125, 1, 1.0), (.40, 5.75, 2.1, .110, 1, 1.0), (.60, .9, 1.35, .060, 2, 1.1), (.60, 3.9, 1.2, .050, 2, 1.1), (.22, .2, 2.4, .050, 1, 1.0)))]
    PULL = [sliver(f'l{i}', 1.6) for i in range(12)]                    # the blow's own lines, drawn into her palm
    lines = [(rng.uniform(-.85, .85), rng.uniform(.55, 1.15), rng.choice((0, 0, 1, 1, 2))) for _ in PULL]
    BIT = [sliver(f's{i}') for i in range(20)]
    fly = [(rng.uniform(0, math.tau), rng.uniform(.40, 1.05), rng.choice((2, 2, 3, 4)), rng.randint(4, 8), rng.uniform(.7, 1.4)) for _ in BIT]
    HALF = [paper(f'h{i}', IMG, 4.0 + i, ((4, 8), (0, 4), (0, 8))[i % 3]) for i in range(4)]

    def frame(t):
        if t < 8: place(HALO, s=(.55, .85, .95, .95, .9, .85, .8, .75)[t], y=.6); setp(HALO, op=(.8, .7, .6, .5, .4, .3, .2, .1)[t])
        if t < 3: place(GLINT, ang=(.12, .5, .7)[t], s=(1.05, 1.15, .6)[t], sy=(1.05, .8, .3)[t], y=-.6)
        if t < 5: place(BLOT, s=(.34, .50, .46, .40, .30)[t], ang=-.5 * t, y=-.1); setp(BLOT, inner=(-1, -1, -1, .35, .8)[t])
        if t in (0, 1, 2, 3): place(RIMS, s=(.62, .74, .80, .84)[t], ang=.25, y=.2); setp(RIMS, inner=(-1, .30, .70, .95)[t], cool=(0, 0, .3, .8)[t])
        for ob, t0, z in TURN:                                         # the force goes round her hand instead of through it
            q = t - t0
            if not 0 <= q <= 9: continue
            place(ob, ang=-(1.0 * q + .12 * q * q) if q < 6 else -(1.0 * 6 + .12 * 36 + .7 * (q - 6)), s=z * (.72 + .55 * eo((q + 1) / 6)), sy=z * (.72 + .55 * eo((q + 1) / 6)) * .92, y=-.2)
            setp(ob, head=(.7, 1.01)[min(q, 1)], ero=-.6 if q < 3 else -.45 + 2.0 * clamp01((q - 2) / 6), cool=(0, 0, .45, 1)[min(q, 3)], scroll=.25 * q)
        for i, (ob, (a, r, t0)) in enumerate(zip(PULL, lines)):
            q = t - t0
            if not 0 <= q < 4: continue
            r = r * (1 - ei((q + 1) / 5)) + .10
            place(ob, pos=(r * math.cos(a), r * math.sin(a)), ang=a, s=.17 * (1 - q / 6), sy=.022, y=-.4); setp(ob, col=(WHITE, CREAM, (1.0, .10, .04))[i % 3], k=4.5, op=1)
        for i, ob in enumerate(HALF):
            f = (t - 1) / 9
            if not 0 <= f < 1: continue
            a = (.9, 2.3, -.7, -2.4)[i] - 1.6 * eo(f)
            ob.hide_render = False
            ob.location, ob.scale = ((.30 + .50 * eo(f)) * math.cos(a), -.5, (.30 + .50 * eo(f)) * math.sin(a)), (.66,) * 3
            ob.rotation_euler = (2.0 * f * (1, -1)[i % 2], a, 1.2 * f)
            setp(ob, lit=2.8 if t < 3 else 1.4, burn=-.25 + 1.9 * clamp01((t - 3) / 6))
        for i, (ob, (a, far, t0, life, z)) in enumerate(zip(BIT, fly)):
            q = t - t0
            if not 0 <= q < life: continue
            f = q / life
            r, b = far * eo((q + 1.2) / 6), a - .9 * f                 # they spin off with it
            place(ob, pos=(r * math.cos(b), r * math.sin(b)), ang=b - .7, s=(.13 if q < 2 else .07) * z * (1 - .5 * f), sy=.028 * z * (1 - f), y=-.55)
            setp(ob, col=INK if i % 5 == 4 else (WHITE, MINT, CREAM)[i % 3], k=0 if i % 5 == 4 else 5 - 3 * f, op=1)

elif VAR == 'riposte':
    RED = (1.0, .07, .03)
    DARK = [(0.0, INK), (.42, DEEP), (.66, JADE), (.86, MINT)]
    HALO, GLINT = disc('halo', JADE, 1.5), burst('glint', 4, .03, LIGHT, 1, 2.6)
    FORE, REAR = burst('front', 9, .34, LIGHT, 6), burst('rear', 11, .30, DARK, 12, 1.4)
    SWEEP = [(arc(f'a{i}', r, a0, a0 + da, w, 3 + i), t0) for i, (r, a0, da, w, t0) in
             enumerate(((.66, 2.3, -2.2, .17, 0), (.60, 4.4, 1.5, .12, 0), (.92, 1.3, -.9, .06, 1), (.86, 5.3, .8, .05, 1)))]   # two hands of water that close past the foe
    LANCE = [sliver(f'l{i}', .5) for i in range(16)]
    spear = [(rng.uniform(-.42, .42), rng.uniform(.7, 1.9), rng.choice((0, 0, 1, 1, 2, 3)), rng.uniform(.6, 1.3)) for _ in LANCE]
    SPARK = [sliver(f's{i}') for i in range(22)]
    fly = [(rng.uniform(0, math.tau), rng.uniform(.45, 1.35), rng.choice((1, 1, 2, 3)), rng.randint(5, 11), rng.uniform(.7, 1.5)) for _ in SPARK]
    SLIPS = [paper(f'p{i}', IMG, 3.0 + i, (0, 8)) for i in range(7)]
    toss = [(rng.uniform(-.75, .75) + (math.pi if i == 6 else 0), rng.uniform(.7, 1.5), rng.uniform(-2, 2)) for i in range(7)]
    WAVE = [(0, .02, 1.75, .92, 0), (.10, .30, 1.35, .80, 0), (-.10, -.27, 1.42, .80, 0), (.16, .62, .92, .70, 1), (-.17, -.55, .98, .70, 1), (.03, .15, 1.25, .60, 2), (-.05, -.13, 1.15, .60, 3), (.12, .95, .62, .55, 2), (-.12, -.85, .60, .55, 2)]

    def frame(t):
        if t < 8: place(HALO, pos=(.10, 0), s=1.0 + .12 * t, y=.6); setp(HALO, op=.75 * (1 - t / 8))
        if t < 3: place(GLINT, ang=.04, s=(1.6, 2.1, 1.2)[t], sy=(1.0, .75, .3)[t], y=-.6)
        if t <= 3: place(FORE, pos=(.06, 0), s=(.55, .95, 1.0, .98)[t], ang=.15, y=-.1); setp(FORE, inner=(-1, -1, .40, .80)[t], cool=(0, 0, .3, .9)[t])
        if 1 <= t <= 6: place(REAR, pos=(.10, 0), s=(0, 1.0, 1.22, 1.32, 1.38, 1.42, 1.45)[t], ang=-.1, y=.1); setp(REAR, inner=(-1, -1, -1, .50, .85, 1.02, 1.1)[t])
        for ob, t0 in SWEEP:
            q = t - t0
            if not 0 <= q <= 9: continue
            place(ob, pos=(-.10 + .55 * eo(q / 7), 0), s=.62 + .75 * eo((q + 1) / 6), sy=.55 + .55 * eo((q + 1) / 6), y=-.15)
            setp(ob, head=(.62, 1.01)[min(q, 1)], ero=-.6 if q < 2 else -.45 + 2.0 * clamp01((q - 1) / 8), cool=(0, 0, .45, 1)[min(q, 3)], scroll=.22 * q)
        for i, (z0, lean, size, w, t0) in enumerate(WAVE):             # the blow goes back through the foe as one blaze
            q = t - t0
            life = 5 + (i * 2) % 3
            if not 0 <= q < life: continue
            f = q / life                                               # rooted in her palm, its tongues ahead: they shoot out, tear off and thin to threads
            x, z = -.22 + .95 * f ** 1.5 * math.cos(lean), z0 + .95 * f ** 1.5 * math.sin(lean) + .10 * f * f
            s = size * (.55, 1.05, 1.12, 1.08)[min(q, 3)]
            setp(flame(i, 2 * t + 3 * i, pos=(x, z), ang=math.pi + lean + .10 * math.sin(t + 2 * i), s=s * (1 - .35 * f * f), sy=s * w * (1 - f ** 1.5) + .012, y=-.25 - .01 * i), cool=clamp01((f - .30) * 1.8))
        for i, (x, z, h, t0) in enumerate(((.02, -.22, .52, 4), (.24, .02, .62, 5), (-.10, .10, .44, 5), (.36, -.30, .40, 6), (.14, .30, .36, 7))):
            q = t - t0                                                 # what is left of it burns on the foe
            if not 0 <= q < 9: continue
            f = q / 9
            k = h * min(1, .6 + .2 * q) * (1 - .6 * f * f)
            setp(flame(i + 9, t + 3 * i, pos=(x + .10 * f, z + .22 * f), ang=-math.pi / 2 - .5 * (1 - f), s=k, sy=k * 1.2 * (1 - f ** 2) + .01, y=-.3), cool=clamp01((f - .4) * 1.6))
        for i, (ob, (z, L, t0, w)) in enumerate(zip(LANCE, spear)):    # hard slivers along the blow, red and black among the light
            q = t - t0
            if not 0 <= q < 6: continue
            f = q / 6
            place(ob, pos=(-.35 + (L + .6) * eo((q + 1) / 5), z * (1 + .5 * f)), ang=z * .55, s=.42 * w * (1 - f) + .02, sy=.050 * w * (1 - f), y=-.45)
            setp(ob, col=(WHITE, RED, INK, MINT, RED)[i % 5], k=(5, 3.2, 0, 4, 3.2)[i % 5], op=1)
        for i, (ob, (a, far, spin)) in enumerate(zip(SLIPS, toss)):
            f = (t - .5) / 15
            if not 0 < f < 1: continue
            r = .15 + far * eo(f * 1.4)
            ob.hide_render = False
            ob.location, ob.scale = (r * math.cos(a), -.5, r * math.sin(a) * .8 - .22 * f * f), (.72,) * 3
            ob.rotation_euler = (spin * 2 * f, 1.4 * f * spin - a, spin * 3 * f)
            setp(ob, lit=2.6 if t < 3 else 1.4, burn=-.25 + 1.9 * clamp01((t - 5 - i % 4) / 7))
        for i, (ob, (a, far, t0, life, z)) in enumerate(zip(SPARK, fly)):
            q = t - t0
            if not 0 <= q < life: continue
            f = q / life
            r = far * eo((q + 1.5) / 7)
            place(ob, pos=(r * math.cos(a) + .25 * eo(q / 6), r * math.sin(a) * .8 + .08 * f * f), ang=a, s=(.15 if q < 2 else .07) * z * (1 - .5 * f), sy=.030 * z * (1 - f), y=-.5)
            setp(ob, col=INK if i % 6 == 5 else (WHITE, MINT, CREAM, RED)[i % 4], k=0 if i % 6 == 5 else 5 - 3 * f, op=1)

elif KIND == 'storm':
    LITIMG = paper_picture((1.0, 1.0, .9), 1, (.08, .85, .62))
    MODEL = [paper(f'm{i}', IMG, 2.0 + i, (0, 8)) for i in range(3)]
    LIT = [paper(f'l{i}', LITIMG, 2.0 + i, (0, 8)) for i in range(3)]
    for ob in LIT: setp(ob, lit=2.0)
    for ob in MODEL: setp(ob, lit=1.35)

    def twin(ob):
        o = ob.copy(); kit.sc.collection.objects.link(o); return o
    SLIPS = [(twin(MODEL[i % 3]), twin(LIT[i % 3])) for i in range(100)]
    COIL = [helix(f'c{i}', .78, .60, .0 + .15 * i, 1.55 + .15 * i, 2.1 * i, 1.6, w, 3 + i) for i, w in enumerate((.05, .035, .05))]
    slot = [(rng.uniform(-.13, .13), rng.uniform(-.10, .10), rng.uniform(-.9, .6), rng.uniform(-.7, .7), rng.uniform(.8, 1.25)) for _ in SLIPS]

    def frame(t):
        shut = ei((t - 30) / 10)                                       # at the end the storm closes on the foe
        for i, (dull, lit) in enumerate(SLIPS):
            q = t - i * .16
            if q < 0: continue
            dr, dz, tip, da, size = slot[i]
            come = eo(q / 11)
            a = 2.4 * i + da + .30 * t + 2.2 * come
            rad, z = (1.75 - 1.05 * come + dr) * (1 - .42 * shut), .16 + (1.75 * i / 100 + dz) * (.25 + .75 * come)
            if (math.sin(a) < 0) != FRONT: continue
            on = t - (13 + i * .17)                                    # its spirit wakes: a flash, then it stays green
            ob = lit if on >= 0 else dull
            gone = t - (33 + 12 * ((i * .4142) % 1))                   # she snaps her fingers: they burn out one by one
            if gone > 1: continue
            ob.hide_render = False
            k = .52 * size * min(1, .4 + q * .15) * (1.45 if 0 <= on < 1 else 1.2 if 0 <= on < 2 else 1) * (1.5 if gone > 0 else 1)
            ob.location, ob.scale, ob.rotation_euler = (rad * math.cos(a), rad * math.sin(a), z), (k,) * 3, (.25 * math.sin(a * 2 + i), .45 + tip, a + math.pi / 2)
        for i, ob in enumerate(COIL):
            q = t - 6 - 3 * i
            if q >= 0: place(ob, s=1 - .3 * shut); ob.rotation_euler = (0, 0, .30 * t); setp(ob, head=.1 + .92 * eo(q / 12), ero=-.6 + 1.9 * clamp01((q - 12) / 14), cool=.4, scroll=.06 * q)
        for i in range(FIRES):                                         # spirits run with the papers
            q = t - 8 - 2 * i
            if q < 0: continue
            a, rad, z = 2.4 * i + .42 * t, .92 - .35 * shut, .25 + 1.5 * ((i * .37 + .018 * t) % 1)
            if (math.sin(a) < 0) != FRONT: continue
            s = .46 * min(1, .3 + q * .12) * clamp01((45 - t) / 8) * min(1, 4 * ((i * .37 + .018 * t) % 1), 4 - 4 * ((i * .37 + .018 * t) % 1))
            if s > .03: flame(i, t + 2 * i, pos=(rad * math.cos(a), z), ang=math.atan2(.12, -math.sin(a)), s=s * max(.45, abs(math.sin(a))), sy=s * 1.1, y=rad * math.sin(a))

elif VAR == 'final':
    BIG = [paper(f'big{i}', paper_picture((.004, .23, .10), 4), 1.0, (0, 8)) for i in (0,)] + [paper('biglit', paper_picture((1.0, 1.0, .9), 4, (.03, .62, .42)), 1.0, (0, 8))]
    HALO = disc('halo', JADE, 1.5)
    STAR = [burst('s0', 11, .34, LIGHT, 6), burst('s1', 13, .24, BACK, 7, 1.5)]
    GLINT = burst('glint', 4, .03, LIGHT, 1, 2.5)
    ARCS = [(arc(f'a{i}', rr, a0, a0 + da, w, 3 + i), t0) for i, (rr, a0, da, w, t0) in
            enumerate(((.80, 2.4, 1.35, .14, 0), (.92, 5.3, 1.1, .12, 0), (.66, .5, 1.0, .09, 1), (1.0, 3.9, .8, .07, 2), (.86, 1.4, .7, .06, 2)))]
    BIT = [sliver(f'b{i}') for i in range(48)]
    fly = [(rng.uniform(0, math.tau), rng.uniform(.8, 1.95), rng.choice((0, 0, 1, 2, 3)), rng.randint(7, 17), rng.uniform(.8, 1.7)) for _ in BIT]
    SLIPS = [paper(f'p{i}', IMG, 3.0 + i, (0, 8)) for i in range(16)]
    toss = [(math.tau * (i + rng.uniform(.1, .9)) / 16, rng.uniform(.9, 1.75), rng.uniform(-2, 2)) for i in range(16)]
    out = [(math.tau * (i + rng.uniform(-.2, 1.2)) / FIRES, rng.uniform(.6, 1.75), rng.uniform(.40, 1.0), rng.uniform(0, 4)) for i in range(FIRES)]
    T0, C = 9, .85                                                     # the frame it bursts, and how high its middle is

    def frame(t):
        if t < T0 + 3:                                                 # it drops into place, its marks catch fire, it splits
            ob, land = BIG[t >= 4], min(1, t / 3)
            ob.hide_render = False
            k = (5.3 + 1.6 * (1 - land) ** 2) * (1 + (.05 if t == 3 else 0) + .10 * clamp01((t - 7) / 3))
            ob.location, ob.scale = (.012 * (-1) ** t * (4 <= t), .3, C + .5 * (1 - land) ** 2), (k, 1, k)
            ob.rotation_euler = (0, .10 * (1 - land), 0)
            setp(ob, lit=(1.0, 1.0, 1.1, 1.6, 2.6, 1.5, 1.6, 1.9, 2.4, 3.2, 2.6, 2.0)[t], burn=-.3 + 1.5 * clamp01((t - 7.5) / 4))
            place(HALO, pos=(0, C), s=.9 + .10 * t, y=.6); setp(HALO, op=min(.6, .12 * t))
        if t in (3, 4): place(GLINT, pos=(0, C), ang=.08, s=(1.9, 1.3)[t - 3], sy=(1.0, .5)[t - 3], y=-.4)
        q = t - T0
        if q < 0: return
        if q <= 7: place(HALO, pos=(0, C), s=1.9 + .1 * q, y=.6); setp(HALO, op=.8 * (1 - q / 8))
        if q < 3: place(GLINT, pos=(0, C), ang=.10, s=(2.0, 2.1, 1.2)[q], sy=(1.6, 1.2, .5)[q], y=-.6)
        if q <= 7:
            place(STAR[0], pos=(0, C), s=(.9, 1.45, 1.58, 1.66, 1.72, 1.76, 1.79, 1.8)[q], ang=.2, y=-.1)
            setp(STAR[0], inner=(-1, -1, 0, .25, .5, .72, .90, 1.02)[q], cool=(0, 0, 0, 0, .2, .45, .7, .9)[q])
            place(STAR[1], pos=(0, C), s=(1.2, 1.7, 1.85, 1.92, 1.97, 2.0, 2.02, 2.03)[q], ang=-.1, y=.1)
            setp(STAR[1], inner=(-1, -1, -1, .2, .5, .75, .92, 1.02)[q])
        for ob, t0 in ARCS:
            j = q - t0
            if 0 <= j <= 11: place(ob, pos=((-.10, .12, .16, -.05, -.14)[t0 + 1 if t0 else (0, 1)[ob.name == 'a1']], C + (.06, -.08, .05)[t0]), ang=.7 * eo(j / 9), s=.80 + .75 * eo((j + 1) / 7), y=-.05); setp(ob, head=1.01, ero=-.6 if j < 2 else -.45 + 2.0 * clamp01((j - 1) / 10), cool=(0, 0, .3, .7, 1)[min(j, 4)], scroll=.16 * j)
        for i, (a0, far, s0, late) in enumerate(out):                  # the spirits are free: out, then up
            j = q - 1 - late
            if not 0 <= j < 17: continue
            f = j / 17
            pos = lambda f: (far * eo(f * 1.7) * math.cos(a0 + .6 * f), C + far * eo(f * 1.7) * math.sin(a0 + .6 * f) * .85 + .55 * f * f)
            (x0, z0), (x1, z1) = pos(f - .02), pos(f + .02)
            s = s0 * min(1, .5 + j * .2) * (1 - f ** 3)
            setp(flame(i, t + i, pos=pos(f), ang=math.atan2(z1 - z0, x1 - x0), s=s * (1.25 - .3 * f), sy=s * (1.15 - .3 * f), y=-.2 - .01 * i), cool=clamp01((f - .6) * 1.8))
        for i, (ob, (a, far, spin)) in enumerate(zip(SLIPS, toss)):
            f = (q - .5) / 16
            if not 0 < f < 1: continue
            ob.hide_render = False
            ob.location, ob.scale = (far * eo(f * 1.3) * math.cos(a), -.5, C + far * eo(f * 1.3) * math.sin(a) * .85 - .25 * f * f), (.85,) * 3
            ob.rotation_euler = (spin * 2 * f, 1.4 * f * spin, a + spin * 3 * f)
            setp(ob, lit=2.2 if q < 3 else 1.5, burn=-.25 + 1.9 * clamp01((q - 5 - i % 4) / 8))
        for i, (ob, (a, far, t0, life, s)) in enumerate(zip(BIT, fly)):
            j = q - t0
            if not 0 <= j < life: continue
            f = j / life
            r = far * eo(f * .9 + .2)
            place(ob, pos=(r * math.cos(a), C + r * math.sin(a) * .9 + .1 * f * f), ang=a, s=(.22 if j < 2 else .10) * s * (1 - .5 * f), sy=.034 * s * (1 - f), y=-.6)
            setp(ob, col=INK if i % 7 == 6 else (WHITE, MINT, CREAM)[i % 3], k=0 if i % 7 == 6 else 5 - 3 * f, op=1)


kit.write_sheet(VAR, SHEET, NF, lambda t: ([setattr(o, 'hide_render', True) for o in kit.sc.collection.objects if o.type == 'MESH'], frame(t)), W, H, 0, OZ)
