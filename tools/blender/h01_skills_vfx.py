# Clash Horizon - what Hakuen's katana skills leave behind, in the colours and with the recipe of the approved hits
# (h01_vfx_v2.py); the helpers are the ones of h02_kit.py, turned crimson. Cuts are seen AFTER the motion: thin line, then it opens.
# Usage: python3 h01_skills_vfx.py <effect> <out_sheet.png>   (bpy module, or blender -b -P; SPP=8 for a quick look)   30 fps
# Units: fighter heights. Tick = the tick of the move when frame 0 plays (1 frame = 2 ticks). Origin:
# fente_eclat (8) the hand; fente (8) the far hit point; fente_declic (37) the mouth of the scabbard.
# ruee (8) the middle of Hakuen where the vanish starts, the path goes toward +x. spirale (4) the middle of Hakuen at take-off;
# the crescents stay in the world. presc_lueur (4, loop) the middle of the hilt; presc_parade the guard, on each parry;
# eclair: where Hakuen arrives (the blink, the dive), her path coming from -x; the game turns it along the path.
# presc_riposte (26) the middle of Hakuen. crepuscule (44) the middle of the foe, the click is frame 19 (tick 82).
import math, os, random, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import h02_kit as kit
from h02_kit import WHITE, bolt, burst, cel_mat, clamp01, disc, eo, lens, mk, place, setp, sliver

VAR, SHEET = (sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:])[:2]
PALE, CRIM, GOLD, DEEP = (1.0, .74, .34), (1.0, .006, .009), (1.0, .52, .06), (.22, 0.0, .02)
kit.CRIM, kit.PINK, kit.DEEP, kit.PLUM, kit.VIOLET, kit.STREAK = CRIM, PALE, DEEP, (.010, 0.0, .004), (.17, 0.0, .012), (1.0, .70, .32)
LIGHT = [(0.0, WHITE), (.60, PALE), (.74, CRIM), (.93, DEEP)]
GILT = [(0.0, WHITE), (.50, PALE), (.72, GOLD), (.94, DEEP)]
RED = [(0.0, WHITE), (.22, PALE), (.36, CRIM), (.86, DEEP)]
PATH = 1.875                                    # Ruée-iaï: 150 units, 25 % further, for a fighter of 100
ECL = 1.5                                       # Pas-éclair's blink and the Chute's dive: the streak behind her, at most
NF, W, H, OX, OZ = {'fente_eclat': (6, 1.2, 1.0, 0, 0), 'fente': (22, 3.2, 2.6, 0, 0), 'fente_declic': (7, 1.0, .9, 0, 0),
                    'ruee': (16, 3.6, 1.8, -PATH / 2, 0), 'spirale': (19, 3.4, 4.8, 0, -1.45), 'presc_lueur': (12, .9, .7, 0, 0),
                    'presc_parade': (10, 2.2, 2.2, 0, 0), 'eclair': (7, ECL + .5, .7, ECL / 2, 0), 'presc_riposte': (12, 3.8, 1.8, -.75, 0), 'crepuscule': (34, 4.6, 4.0, 0, 0)}[VAR]
W, H = (int(x * kit.PXU) // 2 * 2 for x in (W, H))
kit.stage(W, H, OX, OZ)
kit.sc.camera.data.sensor_fit = 'HORIZONTAL'   # ortho_scale = w / PXU is a width: tall canvases (spirale) were drawn 1.4x too big
rng = random.Random(7)
rad = math.radians


def arc(name, R, a0, a1, flat, w, stops, seed):
    """A crescent along a flattened circle, from a0 to a1 degrees, fuller past the middle, pointed at both ends."""
    vs, uvs, fs, n = [], [], [], 72
    for i in range(n + 1):
        u = i / n
        a, hw = rad(a0 + (a1 - a0) * u), w * math.sin(math.pi * u ** 1.35) ** 1.15
        for v in (-1, -.5, 0, .5, 1): vs.append((math.cos(a) * (R + v * hw), 0, math.sin(a) * (R * flat + v * hw))); uvs.append((abs(v), u))
        if i:
            for q in range(4): k = 5 * (i - 1) + q; fs.append((k, k + 5, k + 6, k + 1))
    return mk(name, vs, fs, uvs, cel_mat(name, stops, seed))


def cut(ob, q, life, pos=(0, 0), ang=0.0, s=1.0, th=1.0, y=0.0, draw=1):
    """The life of a cut: a white line (drawn over `draw` frames), then an open dark gash with a crimson edge that closes and tears."""
    if not 0 <= q <= life: return
    f = clamp01((q - draw - 1) / (life - draw - .4))
    thin = .14 if q < draw else (1.25 if q == draw else 1.15) * (1 - f ** 1.5)
    place(ob, pos=pos, ang=ang, s=s * (1 + .05 * eo(q / 4)), sy=s * th * thin, y=y)
    setp(ob, head=(q + 1) / draw + .01 if q < draw else 2, gash=float(q > draw), cool=clamp01((f - .45) / .55), inner=-1 if f < .55 else .05 + .3 * f)


def wink(ob, t, seq, pos=(0, 0), ang=.12, y=-.4):
    """A glint: its size on each frame."""
    if 0 <= t < len(seq): place(ob, pos=pos, ang=ang + .05 * t, s=seq[t], sy=seq[t] * .8, y=y)


BITS = []
FLOOR = -.51                                   # the soles, from a fighter's middle (every origin is at or above it)


def throw(n, p, a, v, born, life, cols, size=1.0, wide=.028, fall=.008, drag=.82, back=.5, y=-.3):
    """n sparks, drops or slivers. p, a, v, born: functions of i. Each position is worked out from its age."""
    for i in range(n):
        ob = sliver(f'bit{len(BITS)}', back)
        ang, sp = a(i), v(i)
        BITS.append((ob, p(i), (math.cos(ang) * sp, math.sin(ang) * sp), born(i), rng.randint(*life), cols[i % len(cols)],
                     size * rng.uniform(.6, 1.25), wide, fall, drag, y))


def bits(t):
    for ob, p, v, born, life, col, size, wide, fall, drag, y in BITS:
        age = t - born
        if not 0 <= age < life: continue
        run, f = (1 - drag ** age) / (1 - drag), age / life
        g = fall * (age - run) / (1 - drag)          # the same drag on the fall
        vx, vz = v[0] * drag ** age, v[1] * drag ** age - fall * run
        if p[1] + v[1] * run - g < FLOOR: continue      # the stage hides what falls past the soles
        place(ob, pos=(p[0] + v[0] * run, p[1] + v[1] * run - g), ang=math.atan2(vz, vx), s=(.045 + 1.1 * math.hypot(vx, vz)) * size,
              sy=wide * size * (1 - f) + .003, y=y)
        ink = col == (0, 0, 0)
        setp(ob, col=col, k=0.0 if ink else 6 * (1 - f) + 1.5, op=1 if ink else 1 - f * f)


def along(ang, L, off=(0, 0)):
    """A random point on a cut."""
    d = rng.uniform(-.42, .42) * L
    return off[0] + math.cos(ang) * d, off[1] + math.sin(ang) * d


# ------------------------------------------------------------------ the effects: each sets `draw(t)`
if VAR in ('fente_eclat', 'fente_declic'):
    gold = VAR == 'fente_declic'
    star, hair = burst('star', 4, .035, GILT if gold else LIGHT, 1, 2.5), lens('hair', 1.0, .010, 0, GILT if gold else LIGHT, 2)
    throw(6 if gold else 3, lambda i: (0, 0), lambda i: rng.uniform(.2, 2.6) if gold else rng.gauss(0, .5), lambda i: rng.uniform(.03, .07),
          lambda i: 1, (3, 5), (GOLD, PALE), .8, .018)

    def draw(t):
        wink(star, t, [.26, .20, .11, .05] if gold else [.40, .28, .13, .05])
        if t < 3: place(hair, ang=.12, s=[.55, .7, .5][t] * (.6 if gold else 1), sy=[1, .8, .4][t], y=-.3)

elif VAR == 'fente':
    first = lens('first', 2.3, .10, .03, LIGHT, 3)
    tear = lens('tear', 1.5, .12, .05, LIGHT, 4)       # thin enough to keep the foe's face in sight
    SET = [(rad(a), (x, z), L, b) for a, x, z, L, b in ((26, -.32, .03, 1.10, 2), (-20, .26, -.03, 1.20, 2), (42, .06, .01, .85, 3),
                                                         (-34, -.10, -.05, .95, 4), (-8, .36, .08, 1.00, 7), (13, -.42, -.08, .90, 7))]
    LINES = [lens(f'l{i}', L, .030, .03 * (-1) ** i, LIGHT, 10 + i) for i, (_, _, L, _) in enumerate(SET)]
    HITS, OUT = (0, 7, 14), 15
    glint = burst('glint', 4, .035, LIGHT, 1, 2.5)
    for h in HITS:
        throw(9, lambda i: along(*(SET[i % 6][0], SET[i % 6][2], SET[i % 6][1])), lambda i: SET[i % 6][0] + rng.gauss(0, .25) + (i % 2) * math.pi,
              lambda i: rng.uniform(.03, .10), lambda i: h + 2 + i % 2, (5, 8), (CRIM, WHITE, CRIM, (0, 0, 0), GOLD), 1.0, .030, .003)
    PIECES = [(sliver(f'p{i}{j}', .8), i, (j - 2.5) / 6, rng.uniform(-1, 1), rng.uniform(.6, 1.3)) for i in range(6) for j in range(6)]

    def draw(t):
        cut(first, t, 5, ang=rad(4), th=.8, y=-.3, draw=2)
        if 2 <= t < OUT + 2:
            f = clamp01((t - OUT + 2) / 4)
            place(tear, ang=rad(4), s=1 + .05 * eo((t - 2) / 4), sy=[.5, 1.1][min(t - 2, 1)] * (1 + (.22 if t in HITS else .06 * math.sin(t * 1.9))) * (1 - f), y=.2)
            setp(tear, gash=1, cool=0 if t in HITS else .5, inner=-1)
        for ob, (a, p, L, b) in zip(LINES, SET):
            q = t - b
            if q < 0 or t >= OUT: continue
            since = min(t - h for h in (*HITS, b) if t >= h)     # white-hot on each of the three hits, crimson between them
            place(ob, pos=p, ang=a, s=1.12 if q == 0 else 1, sy=[.45, 1.35, 1.1][since] if since < 3 else .80, y=-.05 - .01 * b)
            setp(ob, cool=clamp01((since - 1) / 2), inner=-1)
        for h in HITS: wink(glint, t - h, [.75, .5, .25] if h else [0.01, .4, .2])
        for ob, i, d, side, turn in PIECES:                     # then they shatter: each line breaks into six
            q = t - OUT
            if not 0 <= q <= 6: continue
            a, p, L, _ = SET[i]
            r, f = d * L * (1 + .18 * eo(q / 5)), q / 7
            dr = .16 * side * eo(q / 6)
            place(ob, pos=(p[0] + math.cos(a) * r - math.sin(a) * dr, p[1] + math.sin(a) * r + math.cos(a) * dr - .004 * q * q), ang=a + .5 * side * f * turn,
                  s=L / 11 * (1 - f) * turn, sy=.050 * (1 - f) + .003, y=-.2)
            setp(ob, col=WHITE if q == 0 else CRIM, k=5.5 * (1 - f) + 1, op=1 - f * f)

elif VAR == 'ruee':
    mid = PATH / 2
    trail = [lens(f't{i}', L, w, .004, RED, 3 + i) for i, (L, w) in enumerate(((PATH, .020), (1.1, .010), (.8, .008)))]
    gash, thin = lens('gash', PATH + .35, .105, .035, LIGHT, 8), lens('thin', 1.2, .020, .02, RED, 9)
    glint = burst('glint', 4, .035, LIGHT, 1, 2.5)
    throw(22, lambda i: (rng.uniform(.05, PATH), rng.gauss(0, .05)), lambda i: rng.gauss(math.pi if i % 3 else 0, .28), lambda i: rng.uniform(.02, .09),
          lambda i: 4 + i % 4, (5, 9), (CRIM, WHITE, CRIM, (0, 0, 0), GOLD, CRIM), 1.1, .034, .002)

    def draw(t):
        for ob, (x, z), b in zip(trail, ((mid, 0), (mid - .3, .16), (mid + .35, -.13)), (0, 0, 1)):
            q = t - b
            if 0 <= q <= 3:
                place(ob, pos=(x, z), s=1, sy=[1.2, 1, .6, .25][q], y=.1); setp(ob, head=.7 if q == 0 else 2, cool=[0, .5, 1, 1][q], inner=-1)
        cut(gash, t - 3, 11, (mid, .02), rad(2), y=-.05, draw=1)       # the cut opens once Hakuen stands beyond it
        cut(thin, t - 4, 6, (mid + .15, .17), rad(-1), y=-.02)
        wink(glint, t - 3, [.7, .45, .2], (PATH + .05, .04))

elif VAR == 'eclair':   # no cut along the path (that is the Ruée): only the speed lines she leaves, a few embers falling behind
    trail = [lens(f't{i}', L, w, .004, RED, 3 + i) for i, (L, w) in enumerate(((ECL, .018), (.72 * ECL, .010), (.5 * ECL, .008)))]
    throw(7, lambda i: (-rng.uniform(.1, ECL * .9), rng.gauss(0, .05)), lambda i: rng.gauss(math.pi, .12), lambda i: rng.uniform(.05, .10),
          lambda i: 1 + i % 3, (3, 5), (CRIM, WHITE, CRIM, GOLD), .8, .018, 0.0)   # fast slivers, never dots that hang

    def draw(t):
        for ob, (x, z), b in zip(trail, ((-ECL / 2, 0), (-.36 * ECL - .08, .11), (-.25 * ECL - .2, -.09)), (0, 0, 1)):
            q = t - b
            if 0 <= q <= 4:
                place(ob, pos=(x, z), s=1, sy=[1.2, 1, .7, .4, .2][q], y=.1); setp(ob, head=.7 if q == 0 else 2, cool=[0, .3, .6, 1, 1][q], inner=-1)

elif VAR == 'spirale':
    climb = lambda n: (15.5 * n - .165 * n * n) / 100                 # Rise: vy 15.5, half gravity
    TURNS = [(0, 1), (2, -1), (4, 1), (6, -1)]                          # (frame, side), one per hit
    CRES = [arc(f'c{i}', .74 + .03 * i, 188, 372, .30, .070, LIGHT, 20 + i) for i in range(4)]
    BACKS = [arc(f'k{i}', .70 + .03 * i, 20, 128, .30, .030, RED, 30 + i) for i in range(4)]
    last, echo = arc('last', 1.0, -72, 112, 1.12, .150, LIGHT, 40), arc('echo', .84, -40, 88, 1.12, .035, RED, 41)
    glint = burst('glint', 4, .035, LIGHT, 1, 2.5)
    top = climb(18)
    for b, side in TURNS:
        z = climb(2 * b)
        throw(8, lambda i: (side * rng.uniform(.35, .75), z + rng.uniform(-.2, .05)), lambda i: math.pi / 2 - side * rng.uniform(.3, 1.4),
              lambda i: rng.uniform(.05, .13), lambda i: b + i % 2, (5, 9), (GOLD, PALE, GOLD, CRIM), .9, .026)
    throw(20, lambda i: (.1 + math.cos(rad(6 * i - 40)) * .95, top + math.sin(rad(6 * i - 40)) * 1.0), lambda i: rad(6 * i + 35) + rng.gauss(0, .2),
          lambda i: rng.uniform(.05, .14), lambda i: 9 + i % 3, (6, 9), (GOLD, CRIM, PALE, GOLD, WHITE), 1.1, .030)

    def draw(t):
        for i, (b, side) in enumerate(TURNS):
            for ob, d, life, y in ((CRES[i], 0, 7, -.1), (BACKS[i], 1, 5, .1)):
                cut(ob, t - b - d, life, (0, climb(2 * b) - .02), rad(9 * side), y=y)
                ob.scale = (side * (1 + .04 * eo((t - b) / 4)), 1, 1)
                thick(ob, t - b - d, life)
        cut(last, t - 9, 9, (.05, top), 0, y=-.2); last.scale = (1, 1, 1); thick(last, t - 9, 9)
        cut(echo, t - 10, 6, (.05, top), 0, y=-.15); echo.scale = (1, 1, 1); thick(echo, t - 10, 6)
        wink(glint, t - 9, [.8, .5, .2], (.35, top + 1.02))

    def thick(ob, q, life):
        """A crescent cannot be squashed like a straight cut: it is drawn along its length, then eaten from its middle line."""
        f = clamp01((q - 2) / (life - 1.4))
        if 0 <= q <= life: setp(ob, head=.62 if q == 0 else 2, gash=float(q >= 2), inner=-1 if q < 3 else 1.15 * f, cool=clamp01((f - .3) / .5))

elif VAR == 'presc_lueur':
    star, hair = burst('star', 4, .05, RED, 1, 2.5), lens('hair', .24, .012, 0, RED, 2)

    def draw(t):
        k = math.sin(math.pi * clamp01((t + .5) / 9))                  # runs along the hilt, then three dark frames
        if t < 9:
            place(star, pos=(-.11 + .22 * t / 8, .0), ang=.1 * t, s=.05 + .15 * k, y=-.2)
            place(hair, s=1, sy=k, y=0); setp(hair, head=(t + 1) / 8, cool=.6)

elif VAR == 'presc_parade':
    ARCS = [(arc(f'a{i}', 1.0, a, a + w, 1, .045, GILT, 5 + i), r, b) for i, (a, w, r, b) in enumerate(((-62, 34, .46, 0), (-14, 44, .58, 0), (30, 26, .36, 1),
                                                                                                      (58, 40, .52, 0), (104, 30, .42, 1)))]   # thin, on the foe's side: not a ring
    glint = burst('glint', 4, .04, GILT, 1, 2.5)
    throw(26, lambda i: (0, 0), lambda i: rng.gauss(.25, .9), lambda i: rng.uniform(.06, .17), lambda i: i % 2, (4, 8), (WHITE, GOLD, PALE, GOLD, CRIM), .95, .026)

    def draw(t):
        for ob, r, b in ARCS:
            q = t - b
            if not 0 <= q <= 5: continue
            place(ob, ang=.10 * q, s=r * [.62, .88, 1, 1.06, 1.10, 1.13][q], y=-.1)
            setp(ob, inner=[-1, -1, .1, .45, .75, .98][q], cool=0)
        wink(glint, t, [1.0, .8, .45, .2])

elif VAR == 'presc_riposte':
    line, thin = lens('line', 2.4, .075, .05, LIGHT, 3), lens('thin', 1.3, .016, .03, RED, 4)
    glint = burst('glint', 4, .035, LIGHT, 1, 2.5)
    p, a = (.80, .10), rad(9)
    throw(16, lambda i: along(a, 2.2, p), lambda i: a + rng.gauss(0, .3), lambda i: rng.uniform(.03, .12), lambda i: 1 + i % 3, (5, 8),
          (CRIM, WHITE, GOLD, (0, 0, 0), CRIM), 1.0, .030, .003)

    def draw(t):
        cut(line, t, 9, p, a, y=-.1)
        cut(thin, t - 1, 5, (p[0] + .1, p[1] - .13), a - .03, y=-.05)
        wink(glint, t, [.6, .5, .25], (p[0] + 1.05, p[1] + .16))

elif VAR == 'crepuscule':
    CLICK = 19
    SET = [(rad(a), (x, z), L, b) for a, x, z, L, b in ((18, -.10, .40, 2.5, 0), (-27, .15, .20, 2.4, 2), (52, -.35, .05, 1.4, 5), (-12, .05, -.12, 2.6, 7),
                                                         (-38, -.25, .45, 1.8, 10), (8, .30, .28, 2.0, 12), (31, .40, .02, 1.8, 15))]
    THIN = [lens(f'n{i}', L, .013, .02 * (-1) ** i, [(0.0, WHITE), (.80, PALE), (.94, CRIM)], i) for i, (_, _, L, _) in enumerate(SET)]
    OPEN = [lens(f'o{i}', L * 1.08, (.085, .100, .075, .080, .090, .080, .125)[i], .05 * (-1) ** i, LIGHT, 20 + i) for i, (_, _, L, _) in enumerate(SET)]
    glint = burst('glint', 4, .035, LIGHT, 1, 2.5)    # no flare or glow disc on the click: the cuts opening white-hot are the payoff
    BOLT_A = (.25, 1.15, 1.95, 2.75, 3.3)              # uneven (or they read as a target), none into the floor
    BOLTS = [(bolt(f'b{i}{j}', 1.0, 10 * i + j), i, j) for i in range(5) for j in (0, 1)]
    for a, p, L, b in SET:                                             # a few bright slivers as each line passes
        throw(3, lambda i: along(a, L, p), lambda i: a + rng.gauss(0, .2), lambda i: rng.uniform(.03, .08), lambda i: b + 1, (4, 6), (WHITE, CRIM), .8, .020, 0)
    throw(46, lambda i: along(*(SET[i % 7][0], 1.4, SET[i % 7][1])), lambda i: rng.uniform(0, math.tau), lambda i: rng.uniform(.06, .22),
          lambda i: CLICK + 1 + i % 2, (8, 14), (CRIM, CRIM, WHITE, CRIM, GOLD), 1.1, .046, .005, .84, .3)      # drops: they fall, but stay above the floor
    throw(26, lambda i: along(*(SET[i % 7][0], 2.2, SET[i % 7][1])), lambda i: SET[i % 7][0] + (i % 2) * math.pi + rng.gauss(0, .15), lambda i: rng.uniform(.08, .20),
          lambda i: CLICK + 1 + i % 3, (6, 11), (CRIM, (0, 0, 0), PALE, CRIM), 1.7, .060, .002, .80, .7)      # shards: along the cuts

    def draw(t):
        c = t - CLICK
        for i, (a, p, L, b) in enumerate(SET):
            q = t - b
            if q >= 0 and c < 0:
                place(THIN[i], pos=p, ang=a, s=1.05 if q == 0 else 1, sy=[1.2, 1.9, 1.2][q] if q < 3 else .85, y=-.1 - .01 * i)
                setp(THIN[i], head=.72 if q == 0 else 2)
                wink(glint, q, [.35, .5, .2], (p[0] + math.cos(a) * L * .46, p[1] + math.sin(a) * L * .46)) if q < 3 else None
            cut(OPEN[i], c, 11 + i % 3, p, a, y=-.1 - .01 * i, draw=0)
            if c == 0: setp(OPEN[i], gash=0, inner=-1)
        for ob, i, j in BOLTS:
            if not 0 <= c <= 7 or (c + i) % 2 != j or (c > 4 and (i + c) % 3 == 0): continue
            a = BOLT_A[i]
            r = .40 + .08 * c
            place(ob, pos=(r * math.cos(a), r * math.sin(a)), ang=a, s=(.55 + .04 * c) * (1, .8, 1.15, .7, .95)[i], sy=1.3 - .12 * c, y=-.45)
            setp(ob, col=WHITE if c < 1 else (1.0, .30, .32) if c < 3 else CRIM, k=5.0, op=1)


def frame(t):
    for ob in kit.sc.collection.objects:
        if ob.type == 'MESH': ob.hide_render = True
    draw(t); bits(t)


kit.write_sheet(VAR, SHEET, NF, frame, W, H, OX, OZ)
line = open(SHEET + '.line').read().replace('pfx_h02_', 'pfx_h01_')      # the kit names its sheets after Fuyuri
open(SHEET + '.line', 'w').write(line)
print(line)
