# Clash Horizon - the ultimate is ready (shockwave, then an aura) and the weapons that fall from the sky.
# Usage: python3 ult_drop_vfx.py <effect> <palette> <out_sheet.png>   (bpy module; SPP=8 for a quick look)   30 fps
# ready, ready_front: energy is sucked in, a black flash, then the burst: a wall of flames runs along the floor, the floor
#   cracks, rocks jump, a column of flames shoots up. Behind and before the fighter. Origin = between the feet.
# aura, aura_front (loop): the flames that stay on the fighter as long as the ultimate is ready.
# tear: a cut opens in the sky and lets the weapon out. comet (loop): the fire round the falling blade; origin = its tip.
# land: the blade hits the floor. planted (loop): the light round the weapon stuck in the floor. Origin = on the floor.
# hold: the energy that climbs round the weapon while its button is held; the frame follows the hold, 0 .. 100 %.
# take: the weapon bursts into light and is taken. Origin = the middle of the weapon.
# Palettes: h01 crimson and gold, h02 jade, p02 ice. References (feel only): yoyo's blue flame aura, lightning strike and
# swirl that closes into a flash.
import math, os, random, sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import h02_kit as kit
from h02_kit import G, WHITE, bolt, burst, clamp01, disc, ei, eo, lens, mk, place, ribbon_mat, setp, sliver

VAR, WHO, SHEET = sys.argv[1:4]
KIND, FRONT = VAR.split('_')[0], VAR.endswith('front')
# hot (next to the white), main, deep, ink, spark
HOT, MAIN, DEEP, INK, SPARK = {
    'h01': ((1.0, .60, .20), (1.0, .018, .020), (.20, 0.0, .018), (.010, 0, .004), (1.0, .52, .06)),
    'h02': ((.42, 1.0, .60), (.006, .62, .22), (0.0, .085, .05), (0, .012, .010), (1.0, .70, .32)),
    'p02': ((.46, .90, 1.0), (.020, .36, 1.0), (.004, .035, .22), (0, .004, .020), (.75, .95, 1.0)),
}[WHO]
kit.CRIM, kit.PINK, kit.DEEP, kit.PLUM, kit.VIOLET, kit.STREAK, kit.EMBER = MAIN, HOT, DEEP, INK, DEEP, HOT, SPARK
NF, W, H, OZ = {'ready': (34, 5.4, 4.04, -1.14), 'aura': (24, 3.0, 3.0, -1.25), 'tear': (16, 2.6, 2.6, 0), 'comet': (12, 1.6, 3.4, -1.20),
                'land': (22, 4.0, 3.4, -1.04), 'planted': (30, 1.8, 2.6, -1.05), 'hold': (32, 2.4, 2.8, -1.0), 'take': (18, 3.8, 3.4, 0)}[KIND]
W, H = (int(x * kit.PXU) // 2 * 2 for x in (W, H))
kit.stage(W, H, 0, OZ)
kit.sc.camera.data.sensor_fit = 'HORIZONTAL'               # the kit's scale is the width's, also when the sheet is taller
rng = random.Random(7)
LIGHT = [(0.0, WHITE), (.50, HOT), (.66, MAIN), (.92, DEEP)]
BACK = [(0.0, HOT), (.40, MAIN), (.80, DEEP)]
NEG = [(0.0, (0, 0, 0)), (.78, WHITE), (.90, MAIN)]
TILT = math.sin(math.radians(15))                          # the floor, seen almost from the side
FLOOR = kit.bpy.data.objects.new('floor', None)
kit.sc.collection.objects.link(FLOOR)
FLOOR.rotation_euler.x = math.radians(-75)


def lying(ob): ob.parent = FLOOR; return ob


# ------------------------------------------------------------------ flames
def loop_noise(g, x, z, t, period, scale, detail, seed):
    """Noise that climbs `period` heights per loop (t: 0 .. 1): z runs round a circle, so the loop closes."""
    a = g.op('MULTIPLY', g.op('SUBTRACT', g.op('DIVIDE', z, period), t), math.tau)
    r = period / math.tau
    return g.noise(x, g.op('MULTIPLY', g.op('COSINE', a), r), scale, detail, .5, g.op('ADD', g.op('MULTIPLY', g.op('SINE', a), r), seed))


def flame_mat(name, seed, wide, tall, foot, fx=1.0, turns=2, hot=0.0, drop=False):
    """Cel flames on a sheet that stands on the floor: x across, z up, in fighter heights. Bands of colour follow the heat;
    the tongues are torn off higher up. t: 0 .. 1 round the loop; rise: how high it has grown; eat: burns out from the foot;
    thin: narrower (the column's end)."""
    g = G(name)
    ob = g.N.new('ShaderNodeSeparateXYZ'); tc = g.N.new('ShaderNodeTexCoord'); g.L.new(tc.outputs['Object'], ob.inputs[0])
    x, z = ob.outputs[0], ob.outputs[2]
    t, rise, eat, thin, op = g.val('t'), g.val('rise', 1.0), g.val('eat', -1.0), g.val('thin', 1.0), g.val('op', 1.0)
    zz = g.op('DIVIDE', z, g.op('MULTIPLY', rise, tall))                         # 0 at the foot .. 1 at the tip
    warp = g.op('SUBTRACT', loop_noise(g, g.op('MULTIPLY', x, .8), z, t, tall * .9 * turns, 1.7, 1.0, seed + 9), .5)
    xw = g.op('ADD', x, g.op('MULTIPLY', warp, g.op('ADD', .10, g.op('MULTIPLY', zz, .95))))
    n = loop_noise(g, g.op('MULTIPLY', xw, 2.6 * fx), z, t, tall * .9 * turns, 2.1, 2.0, seed)
    n2 = loop_noise(g, g.op('MULTIPLY', xw, 5.2 * fx), z, t, tall * 1.2 * turns, 2.6, 1.0, seed + 4)
    # the envelope: a round foot, full at the hips, closing to a point; a drop has a smooth head
    calm = g.op('MINIMUM', 1.0, g.op('ADD', .12, g.op('MULTIPLY', zz, 6.0))) if drop else 1.0
    prof = g.op('MULTIPLY', g.op('POWER', g.op('SUBTRACT', 1.0, zz, True), .72), g.op('MINIMUM', 1.0, g.op('ADD', foot, g.op('SQRT', g.op('MULTIPLY', g.op('MAXIMUM', zz, 0.0), 9.0)) if drop else g.op('MULTIPLY', zz, 5.0))))
    wid = g.op('MULTIPLY', g.op('MULTIPLY', prof, wide), thin)
    d = g.op('SUBTRACT', 1.25, g.op('DIVIDE', g.op('ABSOLUTE', xw), g.op('MAXIMUM', g.op('MULTIPLY', wid, .8), .001)))
    f = g.op('ADD', d, g.op('MULTIPLY', g.op('SUBTRACT', n, .52), g.op('MULTIPLY', g.op('ADD', 1.7, g.op('MULTIPLY', zz, 3.4)), calm)))
    f = g.op('ADD', f, g.op('MULTIPLY', g.op('SUBTRACT', n2, .5), g.op('MULTIPLY', calm, .9)))
    f = g.op('SUBTRACT', f, g.op('ADD', g.op('MULTIPLY', zz, .30), g.op('MULTIPLY', g.op('MAXIMUM', g.op('SUBTRACT', zz, .82), 0.0), 12.0)))
    f = g.op('SUBTRACT', f, g.op('MULTIPLY', g.op('SUBTRACT', g.op('ADD', eat, g.op('MULTIPLY', n, .5)), zz, True), 6.0))
    alpha = g.op('MULTIPLY', g.op('GREATER_THAN', f, .10), g.op('GREATER_THAN', z, -.02))
    heat = g.op('ADD', hot, g.op('SUBTRACT', f, g.op('MULTIPLY', zz, .55)))
    col = g.bands(g.op('MULTIPLY', heat, .5), [(0.0, DEEP), (.115, MAIN), (.36, HOT), (.60, WHITE)])
    k = g.op('ADD', 1.15, g.op('MULTIPLY', g.op('MAXIMUM', heat, 0.0), 1.1))
    return g.out(col, g.op('MINIMUM', k, 3.0), g.op('MULTIPLY', alpha, op))


def flames(name, seed, wide, tall, foot, **kw):
    x, z = wide * 1.7 + .5, tall * 1.25
    return mk(name, [(-x, 0, -.05), (x, 0, -.05), (x, 0, z), (-x, 0, z)], [(0, 1, 2, 3)], None, flame_mat(name, seed, wide, tall, foot, **kw))


# ------------------------------------------------------------------ the wall of flames that runs along the floor
def wave_mat(name, seed, gaps):
    """UV.x round the ring, UV.y 0 on the floor .. 1 at the top. White-hot foot, tongues torn by noise, whole stretches missing."""
    g = G(name)
    sp = g.N.new('ShaderNodeSeparateXYZ'); tc = g.N.new('ShaderNodeTexCoord'); g.L.new(tc.outputs['UV'], sp.inputs[0])
    u, v = sp.outputs[0], sp.outputs[1]
    t, eat, op = g.val('t'), g.val('eat', 0.0), g.val('op', 1.0)
    n = g.noise(g.op('MULTIPLY', u, 26.0), g.op('SUBTRACT', g.op('MULTIPLY', v, .9), t), 1.0, 2.0, .55, seed)
    gap = g.noise(g.op('MULTIPLY', u, 5.0), 0.0, 1.0, 1.0, .5, seed + 3)
    f = g.op('SUBTRACT', g.op('ADD', .62, g.op('MULTIPLY', g.op('SUBTRACT', n, .5), 2.3)), v)
    f = g.op('SUBTRACT', f, g.op('MULTIPLY', g.op('SUBTRACT', g.op('ADD', gaps, eat), gap, True), 7.0))
    f = g.op('MULTIPLY', f, g.op('GREATER_THAN', v, g.op('MULTIPLY', g.op('SUBTRACT', g.noise(g.op('MULTIPLY', u, 60.0), t, 1.0, 1.0, .5, seed + 7), .42), 1.1)))
    col = g.bands(g.op('MULTIPLY', f, .8), [(0.0, DEEP), (.10, MAIN), (.34, HOT), (.50, WHITE)])
    return g.out(col, g.op('ADD', 1.3, g.op('MULTIPLY', g.op('MAXIMUM', f, 0.0), 2.4)), g.op('MULTIPLY', g.op('GREATER_THAN', f, 0.0), op))


class Wave:
    N, M = 120, 6

    def __init__(s, name, seed, gaps):
        uvs, fs = [], []
        for i in range(s.N + 1):
            for j in range(s.M): uvs.append((i / s.N, j / (s.M - 1)))
        for i in range(s.N):
            if (math.sin(math.pi * (2 * i + 1) / s.N) < 0) != FRONT: continue
            for j in range(s.M - 1): k = i * s.M + j; fs.append((k, k + s.M, k + s.M + 1, k + 1))
        s.ob = mk(name, [(0, 0, 0)] * len(uvs), fs, uvs, wave_mat(name, seed, gaps))
        r2 = random.Random(seed)
        s.w = [(r2.uniform(0, math.tau), k, r2.uniform(.018, .045)) for k in (2, 3, 5, 9)]

    def at(s, r, h, lean, **kw):
        co = []
        for i in range(s.N + 1):
            a = math.tau * i / s.N
            rr = r * (1 + sum(q * math.sin(k * a + p) for p, k, q in s.w))      # never a perfect ring
            tall = 1 + 9 * sum(q * math.sin(k * a - 2 * p) for p, k, q in s.w)
            for j in range(s.M):
                v = j / (s.M - 1)
                q = rr + lean * h * v ** 1.6
                co += [q * math.cos(a), q * math.sin(a), q * math.sin(a) * TILT + h * tall * v]
        s.ob.data.vertices.foreach_set('co', co); s.ob.data.update()
        s.ob.hide_render = False
        setp(s.ob, **kw)


# ------------------------------------------------------------------ pieces
def arc(name, r, a0, a1, w, seed):
    """A brush stroke round the origin, from a0 to a1: thin at both ends, its hot edge outside."""
    vs, uvs, fs, n = [], [], [], 40
    for i in range(n + 1):
        u = i / n
        a, hw = a0 + (a1 - a0) * u, w * math.sin(math.pi * min(1, .04 + u * .96)) ** .8
        for rr, v in ((r - hw, 0.0), (r, 1.0)): vs.append((rr * math.cos(a), 0, rr * math.sin(a))); uvs.append((u, v))
        if i: k = 2 * (i - 1); fs.append((k, k + 2, k + 3, k + 1))
    return mk(name, vs, fs, uvs, ribbon_mat(name, seed))


def helix(name, r0, r1, z0, z1, a0, turns, w, seed, front):
    """A brush stroke that climbs round the origin, thin at both ends; only the half behind, or the half before."""
    vs, uvs, fs, n = [], [], [], 90
    for i in range(n + 1):
        u = i / n
        a, r = a0 + math.tau * turns * u, r0 + (r1 - r0) * u
        hw = w * math.sin(math.pi * min(1, .03 + u * .97)) ** .7
        for v in (0, 1): vs.append((r * math.cos(a), r * math.sin(a), z0 + (z1 - z0) * u + r * math.sin(a) * TILT + (v - .5) * 2 * hw)); uvs.append((u, v))
        if i and (math.sin(a) < 0) == front: k = 2 * (i - 1); fs.append((k, k + 2, k + 3, k + 1))
    return mk(name, vs, fs, uvs, ribbon_mat(name, seed))


def crack(name, L, seed, w=.085):
    """A crack in the floor along +x: a broken line that thins out, with two forks. A black bed under a line of light."""
    r2, out = random.Random(seed), []
    lines = []

    def run(p, a, L, w, n, forks):
        pts = [(p, w)]
        a0 = a
        for i in range(n):
            a = a0 + (-1) ** i * r2.uniform(.15, .65)
            p = (p[0] + math.cos(a) * L / n, p[1] + math.sin(a) * L / n)
            pts.append((p, w * (1 - (i + 1) / n) + .003))
            if forks and i in (1, 3): run(p, a0 + r2.choice((-1, 1)) * r2.uniform(.5, .9), L * .38, w * .55, 3, 0)
        lines.append(pts)
    run((0, 0), 0, L, w, 7, 1)
    for grow, nm in ((1.9, 'bed'), (.62, 'lit')):
        vs, fs = [], []
        for pts in lines:
            k0 = len(vs)
            for i, ((px, pz), hw) in enumerate(pts):
                q0, q1 = pts[max(0, i - 1)][0], pts[min(len(pts) - 1, i + 1)][0]
                d = math.hypot(q1[0] - q0[0], q1[1] - q0[1]) or 1
                nx, nz = -(q1[1] - q0[1]) / d, (q1[0] - q0[0]) / d
                y = 0 if nm == 'bed' else -.002
                vs += [(px + nx * hw * grow, y, pz + nz * hw * grow), (px - nx * hw * grow, y, pz - nz * hw * grow)]
                if i: j = k0 + 2 * i; fs.append((j - 2, j, j + 1, j - 1))
        out.append(lying(mk(name + nm, vs, fs, None, kit.flat_mat(name + nm))))
    return out


def cracks(sets, t, grow, heat):
    """grow 0 .. 1 along the floor; heat 1 white .. 0 out."""
    for i, ((bed, lit), a, s) in enumerate(sets):
        if grow <= 0 or heat <= 0: continue
        for ob, op in ((bed, min(1, heat * 2)), (lit, 1)):
            place(ob, ang=a, s=s * grow, sy=s * (.35 + .65 * grow))
        setp(bed, col=INK, k=0, op=min(1, heat * 1.6))
        flick = 1 + .12 * math.sin(t * 2.1 + i * 1.7)
        m = clamp01((.62 - heat) / .22)
        setp(lit, col=WHITE if heat > .8 else tuple(h + (c - h) * m for h, c in zip(HOT, MAIN)), k=(1.6 + 3.4 * heat) * flick, op=min(1, heat * 2.2))


def rock(name, seed):
    """A chip of the floor: a lumpy block, dark, one side lit by the fire under it."""
    r2 = random.Random(seed)
    vs = [(x * r2.uniform(.6, 1.1), y * r2.uniform(.6, 1.1), z * r2.uniform(.5, 1.0)) for x in (-1, 1) for y in (-1, 1) for z in (-1, 1)]
    fs = [(0, 1, 3, 2), (4, 6, 7, 5), (0, 4, 5, 1), (2, 3, 7, 6), (0, 2, 6, 4), (1, 5, 7, 3)]
    g = G(name)
    nt = g.N.new('ShaderNodeNewGeometry'); sp = g.N.new('ShaderNodeSeparateXYZ'); g.L.new(nt.outputs['True Normal'], sp.inputs[0])
    low = g.op('ADD', g.op('MULTIPLY', sp.outputs[2], -.8), g.op('MULTIPLY', sp.outputs[0], .25))
    hot = g.val('hot', 1.0)
    col = g.bands(g.op('ADD', .5, g.op('MULTIPLY', low, .5)), [(0.0, (.050, .040, .065)), (.45, (.018, .012, .028)), (.66, MAIN), (.92, HOT)])
    k = g.op('ADD', 1.0, g.op('MULTIPLY', g.op('GREATER_THAN', low, .32), g.op('MULTIPLY', hot, 1.2)))
    return mk(name, vs, fs, None, g.out(col, k, g.op('ADD', 1.0, 0.0)))


def rocks(obs, plan, q, fall=.010):
    for ob, (x0, y0, vx, vz, s, sp, t0) in zip(obs, plan):
        j = q - t0
        if j < 0: continue
        z = vz * j - fall * j * j
        if z < 0 and j > 2: continue
        d = clamp01(z / .05) if j > 2 else 1
        ob.hide_render = False
        ob.location = (x0 + vx * j, y0 - .3, y0 * TILT + z)
        ob.rotation_euler = (sp * j, sp * .7 * j + s * 40, sp * 1.3 * j)
        ob.scale = (s * d,) * 3
        setp(ob, hot=clamp01(1 - j / 16))


def sparks(obs, plan, q):
    """plan: (x, z, vx, vz, born, life, size, drag, lift)"""
    for i, (ob, (x, z, vx, vz, t0, life, s, drag, lift)) in enumerate(zip(obs, plan)):
        j = q - t0
        if not 0 <= j < life: continue
        f, g = j / life, (1 - drag ** j) / (1 - drag)
        px, pz = x + vx * g, z + vz * g + lift * j * j
        dx, dz = vx * drag ** j, vz * drag ** j + 2 * lift * j
        sp = math.hypot(dx, dz)
        place(ob, pos=(px, pz), ang=math.atan2(dz, dx), s=(.035 + 1.5 * sp) * s, sy=.030 * s * (1 - .7 * f), y=-.5)
        ink = i % 6 == 5
        setp(ob, col=INK if ink else (WHITE, SPARK, HOT, MAIN)[i % 4], k=0 if ink else 6.5 * (1 - f) + 1.6, op=1)


def strike(sets, q, a0s, r0, s, on):
    """Lightning, struck again every two frames with another shape."""
    for (i, j, ob) in sets:
        if not on(q, i) or (q // 2 + i) % 2 != j: continue
        place(ob, pos=(r0 * math.cos(a0s[i][0]) + a0s[i][1], r0 * math.sin(a0s[i][0]) + a0s[i][2]), ang=a0s[i][0], s=s * a0s[i][3], sy=s * 1.25 * (1 - .06 * q), y=-.45)
        setp(ob, col=WHITE if q % 4 < 2 else HOT, k=5.5, op=1)


# ------------------------------------------------------------------ the effects
if KIND == 'ready':
    T0 = 6                                                                      # the frame it bursts
    C = .52                                                                     # the middle of the body
    WAVE = [Wave('w0', 3, .47), Wave('w1', 8, .52)]
    CRK = [(crack(f'c{i}', 1.0, 20 + i), a, s) for i, (a, s) in enumerate(((.10, 1.75), (.85, .95), (2.2, 1.05), (3.05, 1.65), (3.75, 1.2), (4.5, .85), (5.6, 1.35)))
           if (math.sin(a) < -.05) == FRONT]
    ROCK = [rock(f'r{i}', i) for i in range(9)]
    far = [(rng.uniform(.35, 1.5) * (-1) ** i, rng.uniform(-.5, -.1) if FRONT else rng.uniform(.1, .6), .022 * (-1) ** i * rng.uniform(.3, 1.6), rng.uniform(.085, .165),
            rng.uniform(.022, .058), rng.uniform(-.35, .35), rng.choice((0, 0, 1, 2))) for i in range(9)]
    SP = [sliver(f's{i}') for i in range(46)]
    fly = [(rng.uniform(-.35, .35), rng.uniform(.05, 1.0), rng.gauss(0, .10), rng.uniform(.04, .20), rng.choice((0, 0, 0, 1, 2, 4, 6)), rng.randint(9, 20), rng.uniform(.7, 1.7), .86, .0007) for _ in SP]
    if FRONT:
        PULL = []
        for i, (z, roll, r, w, da) in enumerate(((.30, .20, 1.45, .17, 1.6), (.62, -.24, 1.10, .13, 1.4), (.90, .10, .80, .10, 1.3))):
            rig = kit.bpy.data.objects.new(f'rig{i}', None); kit.sc.collection.objects.link(rig)
            rig.rotation_euler, rig.location = (math.radians(-68), roll, 0), (0, 0, z)
            for j in (0, 1):
                ob = arc(f'p{i}{j}', 1.0, 0, da * (1, .7)[j], w / r, 3 + 2 * i + j); ob.parent = rig
                PULL.append((ob, math.pi * j + 1.3 * i, r))
        LINE = [sliver(f'l{i}', .8) for i in range(16)]
        suck = [(math.tau * (i + rng.uniform(.1, .9)) / 16, rng.uniform(.9, 1.7), rng.uniform(0, 2.2)) for i in range(16)]
        BLACK, GLINT = burst('neg', 11, .30, NEG, 5), burst('glint', 4, .030, LIGHT, 1, 2.5)
        STAR = burst('s0', 11, .34, LIGHT, 6)
        BOLT = [(i, j, bolt(f'b{i}{j}', 1.0, 10 * i + j)) for i in range(5) for j in (0, 1)]
        bolts = [(2.5, 0, C, .95), (.55, 0, C, .90), (1.35, 0, C + .2, 1.0), (3.35, 0, C - .2, .8), (-.25, 0, C - .15, .85)]
        AIR = [(arc(f'a{i}', r, a0, a0 + da, w, 13 + i), t0) for i, (r, a0, da, w, t0) in
               enumerate(((1.05, 2.05, .95, .060, 0), (.95, .45, .70, .050, 0), (1.18, 1.45, .40, .032, 1), (.86, 3.05, .45, .035, 1), (1.10, -.15, .35, .032, 2)))]
        LICK = flames('lick', 31, .90, .34, .5, fx=1.9, turns=2)
    else:
        HALO = disc('halo', MAIN, 1.5)
        REAR = burst('s1', 13, .24, BACK, 7, 1.5)
        COLUMN = flames('col', 11, .78, 2.55, .45, fx=.9, turns=2)
        INNER = flames('col2', 17, .56, 2.10, .5, fx=1.1, turns=3, hot=.55)
        GLOW = lying(disc('pool', MAIN, 1.6))

    def frame(t):
        q = t - T0
        if q < 0 and FRONT:                                                     # sucked in, faster and faster
            f = (t + 1) / T0
            for i, (ob, a, r) in enumerate(PULL):
                place(ob, ang=a + 2.6 * f * f, s=r * (1 - .80 * ei(f))); setp(ob, head=1.01, ero=-.6 + .3 * f, cool=0, scroll=.1 * t)
            for ob, (a, r, late) in zip(LINE, suck):
                j = clamp01((t - late) / 3.6)
                if 0 < j < 1: place(ob, pos=(r * (1 - ei(j)) * math.cos(a), C + r * (1 - ei(j)) * math.sin(a) * .9), ang=a, s=.10 + .30 * j, sy=.024, y=-.3); setp(ob, col=(WHITE, HOT, MAIN)[int(late * 9) % 3], k=4, op=1)
        if FRONT and q in (-1, 0): place(BLACK, pos=(0, C), ang=.3, s=(.62, 1.30)[q + 1], y=-.6)
        if q < 0: return
        # the shockwave: two walls of flames along the floor, quick then slow
        for i, (w, t0, r1, h0) in enumerate(((WAVE[0], 0, 2.12, .50), (WAVE[1], 4, 1.50, .32))):
            j = q - t0
            if 0 <= j <= 15:
                f = j / 15
                w.at(.30 + (r1 - .30) * (1 - (1 - f) ** 3.2), h0 * (.55 + .45 * min(1, j / 2)) * (1 - .55 * f), .35 + .5 * f, t=.22 * j, eat=-.12 + .50 * clamp01((f - .30) / .70) ** 1.3)
        cracks(CRK, t, eo((q + 1) / 5), 1 - clamp01((q - 2) / 23))
        rocks(ROCK, far, q)
        sparks(SP, fly, q)
        if FRONT:
            if 1 <= q <= 5: place(STAR, pos=(0, C), s=(0, 1.25, 1.34, 1.42, 1.48, 1.52)[q], ang=.2, y=-.1); setp(STAR, inner=(-1, -1, .35, .65, .88, 1.0)[q], cool=(0, 0, 0, .3, .6, .9)[q])
            if 0 < q < 4: place(GLINT, pos=(0, C), ang=.08, s=(0, 2.1, 1.6, .9)[q], sy=(0, 1.3, .7, .3)[q], y=-.6)
            for ob, t0 in AIR:                                                  # the air is pushed away: broken arcs
                j = q - 1 - t0
                if 0 <= j <= 9: place(ob, pos=(0, C), ang=.35 * eo(j / 9) + .1 * t0, s=.75 + .95 * eo((j + 1) / 8), sy=(.75 + .95 * eo((j + 1) / 8)) * .92, y=-.05); setp(ob, head=1.01, ero=-.6 if j < 2 else -.45 + 2.0 * clamp01((j - 1) / 8), cool=(0, 0, .3, .7, 1)[min(j, 4)], scroll=.16 * j)
            strike(BOLT, q, bolts, .34 + .03 * q, 1.0, lambda q, i: 1 <= q <= 4 or (i in (0, 4) and 8 <= q <= 10) or (i in (1, 2) and 13 <= q <= 15))
            if q >= 2: place(LICK, y=-.25); setp(LICK, t=t / 24, rise=min(1, .5 + q * .15), eat=-1 + 1.6 * clamp01((q - 14) / 12), thin=1)
        else:
            g0 = clamp01(1 - q / 9)
            place(HALO, pos=(0, C + .1), s=1.7 + .06 * q, y=.9); setp(HALO, op=.55 * g0 + .18 * clamp01(1 - q / 26))
            place(GLOW, s=1.1 + .9 * eo(q / 8)); setp(GLOW, op=.75 * clamp01(1 - q / 24))
            if 1 <= q <= 5: place(REAR, pos=(0, C), s=(0, 1.75, 1.9, 2.0, 2.05, 2.08)[q], ang=-.1, y=.7); setp(REAR, inner=(-1, -1, -1, .4, .75, 1.0)[q])
            up = 1 - (1 - clamp01((q + 1) / 5)) ** 2                              # the column shoots up, then settles into the aura
            down = clamp01((q - 7) / 15); down = down * down * (3 - 2 * down)
            if q <= 25: place(COLUMN, y=.5); setp(COLUMN, t=t / 24, rise=max(.08, (.25 + .95 * up) - .55 * down), thin=(1.25 - .25 * up) * (1 - .85 * clamp01((q - 15) / 11)), eat=-1 + 1.5 * clamp01((q - 17) / 10))
            if q <= 21: place(INNER, y=.4); setp(INNER, t=t / 24, rise=max(.08, (.2 + 1.05 * up) - .62 * down), thin=1 - .85 * clamp01((q - 9) / 13), eat=-1 + 1.3 * clamp01((q - 12) / 12))

elif KIND == 'aura':
    if FRONT:
        LICK = flames('lick', 31, .62, .19, .45, fx=2.2, turns=2)
        BOLT = [bolt(f'b{i}', 1.0, 40 + i) for i in range(4)]
    else:
        HALO = disc('halo', MAIN, 1.1)
        OUT, INNER = flames('out', 12, .74, 1.78, .55, turns=2), flames('in', 23, .50, 1.30, .6, fx=1.15, turns=3, hot=.45)
        POOL = lying(disc('pool', MAIN, 1.5))
        CRK = [(crack(f'c{i}', 1.0, 30 + i, .080), a, s) for i, (a, s) in enumerate(((.25, .80), (2.9, .85), (3.7, .62), (5.5, .70), (1.7, .5)))]
    EMB = [sliver(f'e{i}', .7) for i in range(16)]
    rise = [(rng.uniform(-.62, .62), rng.uniform(.5, 1.5), rng.random(), rng.uniform(.5, 1.1), rng.uniform(-.10, .10)) for _ in EMB]
    BIT = [rock(f'r{i}', 50 + i) for i in range(4)]

    def frame(t):
        f = t / NF
        for i, (ob, (x, h, late, s, sway)) in enumerate(zip(EMB, rise)):
            if (i % 3 == 0) != FRONT: continue
            j = (f + late) % 1
            place(ob, pos=(x * (1 - .35 * j) + sway * math.sin(math.tau * j + i), .05 + h * j), ang=math.pi / 2 + .5 * math.cos(math.tau * j + i), s=.055 * s, sy=.030 * s * math.sin(math.pi * j) ** .6, y=-.4)
            setp(ob, col=(WHITE, SPARK, HOT)[i % 3], k=5, op=1)
        for i, ob in enumerate(BIT):                                            # chips of the floor float up
            if (i % 2 == 0) != FRONT: continue
            j = (f + i * .27) % 1
            ob.hide_render = False
            ob.location, ob.scale = ((-.52, .60, .44, -.66)[i], -.3 if FRONT else .6, .04 + .42 * j), (.026 * math.sin(math.pi * j) ** .5,) * 3
            ob.rotation_euler = (math.tau * f, math.tau * f + i, i)
        if FRONT:
            place(LICK, y=-.25); setp(LICK, t=f)
            for i, ob in enumerate(BOLT):                                       # a thread of lightning, twice a loop
                j = t - (5, 6, 16, 17)[i]
                if 0 <= j < 1.5:
                    a, x, z = ((2.2, -.22, .62), (2.35, -.24, .60), (.65, .22, .30), (.5, .24, .32))[i]
                    place(ob, pos=(x, z), ang=a, s=.52, sy=.62, y=-.45); setp(ob, col=WHITE if j < 1 else HOT, k=5, op=1)
        else:
            beat = 1 + .10 * math.sin(math.tau * f)
            place(HALO, pos=(0, .62), s=1.05 * beat, y=.9); setp(HALO, op=.34)
            place(POOL, s=.95 * beat); setp(POOL, op=.55)
            place(OUT, y=.5); setp(OUT, t=f)
            place(INNER, y=.4); setp(INNER, t=f)
            for i, ((bed, lit), a, s) in enumerate(CRK):
                for ob in (bed, lit): place(ob, ang=a, s=s, sy=s)
                setp(bed, col=INK, k=0, op=.9); setp(lit, col=HOT if i % 2 else WHITE, k=3.0 + 1.2 * math.sin(math.tau * f + i * 1.9), op=1)

elif KIND == 'tear':
    CUT, THIN = lens('cut', 1.75, .15, .03, LIGHT, 3), [lens(f't{i}', L, .024, .02, BACK, 4 + i) for i, L in enumerate((1.25, .95))]
    HALO, GLINT = disc('halo', MAIN, 1.4), burst('glint', 4, .032, LIGHT, 1, 2.5)
    SP = [sliver(f's{i}') for i in range(24)]
    fly = [(rng.uniform(-.06, .06), rng.uniform(-.55, .5), rng.gauss(0, .075), rng.uniform(-.13, .02), rng.randint(1, 6), rng.randint(6, 10), rng.uniform(.6, 1.3), .85, -.0012) for _ in SP]
    BOLT = [(i, j, bolt(f'b{i}{j}', 1.0, 60 + 10 * i + j)) for i in range(3) for j in (0, 1)]
    A = math.pi / 2 - .22

    def frame(t):
        if t <= 11: place(HALO, s=1.0, y=.6); setp(HALO, op=.55 * min(1, (t + 1) / 3) * clamp01((12 - t) / 6))
        if t < 3: place(GLINT, pos=(0, 0), ang=.1, s=(.9, 1.15, .6)[t], sy=(1.2, .8, .3)[t], y=-.4)
        wide = (.12, .45, 1.15, 1.30, 1.25, 1.2, 1.15, 1.05, .9, .7, .48, .28, .12)[t] if t < 13 else 0
        if wide: place(CUT, ang=A, s=min(1.05, .7 + .18 * t), sy=wide); setp(CUT, gash=1.0 if t >= 3 else 0.0, inner=-1, cool=clamp01((t - 7) / 5))
        for i, ob in enumerate(THIN):
            if 1 + i <= t <= 9: place(ob, pos=((.17, -.19)[i], (.12, -.15)[i]), ang=A + (.05, -.04)[i], s=1, sy=1 - (t - 1) / 9, y=-.1)
        sparks(SP, fly, t)
        strike(BOLT, t, [(.35, .08, .2, .55), (3.3, -.1, -.1, .5), (-.9, .1, -.4, .45)], .12, 1.0, lambda q, i: 2 <= q <= 6 or (i == 1 and q in (9, 10)))

elif KIND == 'comet':
    TAIL, CORE = flames('tail', 14, .34, 2.6, 0, fx=1.5, turns=2, drop=True), flames('core', 27, .19, 1.75, 0, fx=1.8, turns=3, hot=.7, drop=True)
    HALO = disc('halo', MAIN, 1.3)
    BOW = [lens(f'o{i}', 1.0, w, .02 * (-1) ** i, LIGHT, 5 + i) for i, w in enumerate((.034, .034))]
    LINE = [sliver(f'l{i}', 1.0) for i in range(12)]
    run = [(rng.choice((-1, 1)) * rng.uniform(.16, .52), rng.random(), rng.uniform(.14, .34)) for _ in LINE]

    def frame(t):
        f = t / NF
        place(HALO, pos=(0, .25), s=.75, sy=1.1, y=.6); setp(HALO, op=.5)
        place(TAIL, pos=(0, -.16), y=.2); setp(TAIL, t=f)
        place(CORE, pos=(0, -.08), y=.1); setp(CORE, t=f)
        for i, ob in enumerate(BOW):                                            # the air it splits: a wedge of light from the tip
            side, L = (-1) ** i, 1.35 * (1, .82, .92)[(t + i) % 3]
            a = math.pi / 2 - side * .20
            place(ob, pos=(side * .035 + .5 * L * math.cos(a), -.13 + .5 * L * math.sin(a)), ang=a, s=L, sy=(1, .75, .9)[(t + i) % 3], y=-.2)
        for i, (ob, (x, late, L)) in enumerate(zip(LINE, run)):
            j = (2 * f + late) % 1
            place(ob, pos=(x * (1 - .3 * j), -.1 + 2.4 * j), ang=math.pi / 2, s=L * math.sin(math.pi * j) + .01, sy=.020, y=-.3)
            setp(ob, col=(WHITE, HOT, MAIN)[i % 3], k=4, op=1)

elif KIND == 'land':
    WAVE = [Wave('w0', 13, .46), Wave('w1', 18, .53)]
    CRK = [(crack(f'c{i}', 1.0, 70 + i), a, s) for i, (a, s) in enumerate(((.15, 1.15), (1.0, .7), (2.3, .75), (3.0, 1.1), (3.9, .8), (4.7, .55), (5.5, .95)))
           if (math.sin(a) < -.05) == FRONT]
    ROCK = [rock(f'r{i}', 20 + i) for i in range(8)]
    far = [(rng.uniform(.1, .5) * (-1) ** i, rng.uniform(-.3, -.05) if FRONT else rng.uniform(.05, .3), .030 * (-1) ** i * rng.uniform(.4, 1.7), rng.uniform(.075, .135),
            rng.uniform(.018, .045), rng.uniform(-.4, .4), rng.choice((0, 0, 1))) for i in range(8)]
    SP = [sliver(f's{i}') for i in range(26)]
    fly = [(rng.uniform(-.1, .1), rng.uniform(0, .15), rng.gauss(0, .11), rng.uniform(.05, .20), rng.choice((0, 0, 1, 2)), rng.randint(7, 15), rng.uniform(.7, 1.5), .84, -.0016) for _ in SP]
    if FRONT:
        STAR, GLINT = burst('s0', 12, .30, LIGHT, 16), burst('glint', 4, .030, LIGHT, 1, 2.5)
        BLACK = burst('neg', 9, .30, NEG, 5)
    else:
        HALO, REAR = disc('halo', MAIN, 1.5), burst('s1', 11, .24, BACK, 9, 1.5)
        RAYS = [(lens(f'v{i}', L, w, 0, LIGHT if i == 0 else BACK, 3 + i), x, a, t0) for i, (L, w, x, a, t0) in
                enumerate(((2.7, .085, 0, 0, 0), (1.35, .045, -.20, .24, 1), (1.75, .045, .22, -.10, 1), (.80, .035, -.40, .52, 2), (1.05, .035, .50, -.36, 2)))]
        PLUME = flames('plume', 44, .42, 1.15, .5, fx=1.4, turns=2, hot=.3)
        BOLT = [(i, j, bolt(f'b{i}{j}', 1.0, 80 + 10 * i + j)) for i in range(3) for j in (0, 1)]

    if not FRONT:
        for (ob, *_), L in zip(RAYS, (2.7, 1.35, 1.75, .80, 1.05)): ob['L'] = L

    def frame(t):
        for w, t0, r1, h0 in ((WAVE[0], 0, 1.45, .40), (WAVE[1], 3, 1.0, .24)):
            j = t - t0
            if 0 <= j <= 11:
                f = j / 11
                w.at(.18 + (r1 - .18) * (1 - (1 - f) ** 3), h0 * (.6 + .4 * min(1, j)) * (1 - .55 * f), .35 + .5 * f, t=.22 * j, eat=-.12 + .50 * clamp01((f - .25) / .75) ** 1.3)
        cracks(CRK, t, eo((t + 1) / 4), 1 - .60 * clamp01((t - 2) / 12) - .40 * clamp01((t - 14) / 8))
        rocks(ROCK, far, t)
        sparks(SP, fly, t)
        if FRONT:
            if t == 0: place(BLACK, pos=(0, .10), ang=.2, s=.60, sy=.42, y=-.6)
            if 1 <= t <= 5: place(STAR, pos=(0, .10), ang=.15, s=(0, .95, 1.02, 1.08, 1.12, 1.15)[t], sy=(0, .62, .66, .70, .72, .74)[t], y=-.1); setp(STAR, inner=(-1, -1, .30, .6, .85, 1.0)[t], cool=(0, 0, 0, .3, .6, .9)[t])
            if 1 <= t <= 3: place(GLINT, pos=(0, .10), s=(0, 1.9, 1.4, .8)[t], sy=(0, .5, .3, .15)[t], y=-.7)
        else:
            if t < 10: place(HALO, pos=(0, .3), s=1.35, y=.9); setp(HALO, op=.6 * (1 - t / 10))
            if 1 <= t <= 4: place(REAR, pos=(0, .12), s=(0, 1.35, 1.45, 1.52, 1.56)[t], sy=(0, 1.0, 1.1, 1.15, 1.18)[t], y=.7); setp(REAR, inner=(-1, -1, -1, .5, .85)[t])
            for ob, x, a, t0 in RAYS:                                           # blades of light burst out of the cracks
                j = t - t0
                if not 0 <= j <= 7: continue
                L = ob['L']
                up = eo((j + 1) / 3)
                place(ob, pos=(x + math.sin(-a) * .5 * L * up, .5 * L * up * math.cos(a) - .06), ang=math.pi / 2 + a, s=up, sy=(1.5, 1.35, 1.1, .85, .6, .4, .22, .1)[j], y=.3); setp(ob, cool=clamp01((j - 3) / 4))
            if t < 17: place(PLUME, y=.4); setp(PLUME, t=t / 24, rise=.45 + .75 * eo((t + 1) / 4) - .45 * clamp01((t - 5) / 10), eat=-1 + 2.0 * clamp01((t - 7) / 10))
            strike(BOLT, t, [(.6, .1, .1, .7), (2.6, -.1, .1, .7), (1.45, 0, .5, .8)], .20, 1.0, lambda q, i: 1 <= q <= 4 or (i == 2 and 7 <= q <= 8))

elif KIND == 'planted':
    def shaft_mat(name, seed):
        """Light that stands over the weapon: brightest at the foot, streaks that climb."""
        g = G(name)
        ob = g.N.new('ShaderNodeSeparateXYZ'); tc = g.N.new('ShaderNodeTexCoord'); g.L.new(tc.outputs['Object'], ob.inputs[0])
        x, z = ob.outputs[0], ob.outputs[2]
        t = g.val('t')
        n = loop_noise(g, g.op('MULTIPLY', x, 9.0), g.op('MULTIPLY', z, .5), t, 1.0, 1.6, 1.0, seed)
        edge = g.op('SUBTRACT', 1.0, g.op('DIVIDE', g.op('ABSOLUTE', x), g.op('ADD', .17, g.op('MULTIPLY', z, .05))), True)
        fade = g.op('POWER', g.op('SUBTRACT', 1.0, g.op('DIVIDE', z, 2.1), True), 1.5)
        a = g.op('MULTIPLY', g.op('MULTIPLY', edge, fade), g.op('ADD', .24, g.op('MULTIPLY', g.op('GREATER_THAN', n, .52), .36)))
        return g.out(g.mixc(g.op('GREATER_THAN', n, .60), MAIN, HOT), 1.9, a)
    SHAFT = mk('shaft', [(-.4, 0, 0), (.4, 0, 0), (.4, 0, 2.15), (-.4, 0, 2.15)], [(0, 1, 2, 3)], None, shaft_mat('shaft', 3))
    POOL = lying(disc('pool', MAIN, 1.6))
    CRK = [(crack(f'c{i}', 1.0, 70 + i, .075), a, s) for i, (a, s) in enumerate(((.15, .62), (2.3, .42), (3.0, .60), (3.9, .46), (5.5, .52)))]
    # three thin tongues (one low wide flame reads as a lump): x, seed, width, height
    LICK = [(flames(f'lick{i}', sd, w, h, .6, fx=2.6, turns=2, hot=hot), x) for i, (x, sd, w, h, hot) in enumerate(((.02, 51, .13, .72, .15), (-.17, 57, .085, .42, 0), (.16, 64, .075, .34, 0)))]
    EMB = [sliver(f'e{i}', .7) for i in range(12)]
    rise = [(rng.uniform(-.34, .34), rng.uniform(.7, 1.7), rng.random(), rng.uniform(.5, 1.0), rng.uniform(-.08, .08)) for _ in EMB]

    def frame(t):
        f = t / NF
        beat = 1 + .12 * math.sin(math.tau * f)
        place(SHAFT, y=.6); setp(SHAFT, t=f)
        place(POOL, s=.62 * beat); setp(POOL, op=.7)
        for i, (ob, x) in enumerate(LICK): place(ob, pos=(x, 0), y=.3 + .1 * i); setp(ob, t=f)
        for i, ((bed, lit), a, s) in enumerate(CRK):
            for ob in (bed, lit): place(ob, ang=a, s=s, sy=s)
            setp(bed, col=INK, k=0, op=.9); setp(lit, col=HOT, k=2.6 + 1.3 * math.sin(math.tau * f + i * 1.9), op=1)
        for i, (ob, (x, h, late, s, sway)) in enumerate(zip(EMB, rise)):
            j = (f + late) % 1
            place(ob, pos=(x * (1 - .4 * j) + sway * math.sin(math.tau * j + i), .04 + h * j), ang=math.pi / 2 + .4 * math.cos(math.tau * j + i), s=.050 * s, sy=.028 * s * math.sin(math.pi * j) ** .6, y=-.4)
            setp(ob, col=(WHITE, SPARK, HOT)[i % 3], k=5, op=1)

elif KIND == 'hold':
    # short strokes, each on one side of it (a whole coil reads as a spring): radius, foot, side (1 before), start, width, when
    COIL = [(helix(f'h{i}', r, r * .58, z, z + .30, (math.pi if side else 0) + a, .36, w, 3 + i, FRONT), t0) for i, (r, z, side, a, w, t0) in
            enumerate(((.60, -.02, 1, .15, .036, .00), (.52, .10, 0, .40, .026, .10), (.44, .22, 1, .70, .030, .20), (.60, .20, 0, .10, .032, .30), (.50, .40, 1, .10, .026, .38),
                       (.40, .52, 0, .55, .028, .46), (.62, .06, 1, .60, .038, .52), (.48, .66, 1, .35, .028, .60), (.56, .36, 0, .20, .034, .66), (.42, .80, 0, .60, .024, .74),
                       (.54, .52, 1, .20, .036, .78))) if side == FRONT]
    SP = [sliver(f's{i}', .8) for i in range(22)]
    swirl = [(math.tau * rng.random(), rng.uniform(.65, 1.10), rng.uniform(0, .75), rng.uniform(.1, 1.3), rng.uniform(.6, 1.3)) for _ in SP]
    if FRONT:
        LICK = flames('lick', 61, .62, .20, .8, fx=2.6, turns=3)
    else:
        HALO, POOL = disc('halo', MAIN, 1.4), lying(disc('pool', MAIN, 1.7))
        FIRE = flames('fire', 62, .46, 1.55, .55, fx=1.4, turns=3, hot=.15)

    def frame(t):
        p = t / (NF - 1)
        for ob, t0 in COIL:                                                     # strokes run up round it and burn out behind them
            q = (p - t0) / .24
            if 0 < q < 1: place(ob); setp(ob, head=.08 + .94 * eo(q * 1.3), ero=-.55 + 1.9 * clamp01((q - .25) / .75), cool=.25 * q, scroll=.12 * t)
        for i, (ob, (a0, r0, late, z0, s)) in enumerate(zip(SP, swirl)):       # sparks are drawn in
            j = (p * 1.9 - late) / .45
            j = j % 1.6 if j > 0 else -1
            if not 0 < j < 1: continue
            a, r = a0 + 2.4 * j * j, r0 * (1 - ei(j)) + .08
            if (math.sin(a) < 0) != FRONT: continue
            place(ob, pos=(r * math.cos(a), z0 * (1 - j) + .62 * j + r * math.sin(a) * TILT), ang=math.atan2(.62 - z0, -math.cos(a)), s=(.05 + .15 * j) * s, sy=.026 * s, y=-.5 if FRONT else .5)
            setp(ob, col=(WHITE, SPARK, HOT)[i % 3], k=5, op=1)
        if FRONT:
            place(LICK, y=-.3); setp(LICK, t=t / 24, rise=.5 + .6 * p)
        else:
            place(HALO, pos=(0, .62), s=.7 + .5 * p, y=.9); setp(HALO, op=.20 + .55 * p ** 2)
            place(POOL, s=.55 + .35 * p); setp(POOL, op=.55 + .45 * p)
            place(FIRE, y=.4); setp(FIRE, t=t / 24, rise=.22 + .85 * p ** .8, thin=.7 + .4 * p)

elif KIND == 'take':
    BLACK, STAR, REAR = burst('neg', 10, .30, NEG, 5), burst('s0', 11, .32, LIGHT, 26), burst('s1', 13, .24, BACK, 9, 1.5)
    GLINT, HALO = burst('glint', 4, .030, LIGHT, 1, 2.5), disc('halo', MAIN, 1.5)
    ARCS = [(arc(f'a{i}', r, a0, a0 + da, w, 33 + i), t0) for i, (r, a0, da, w, t0) in
            enumerate(((.70, 2.2, 1.3, .060, 0), (.58, 5.5, 1.0, .055, 0), (.84, .7, .7, .040, 1), (.95, 4.0, .5, .034, 1)))]
    SP = [sliver(f's{i}') for i in range(34)]
    fly = [(0, 0, math.cos(a) * v, math.sin(a) * v, rng.choice((1, 1, 1, 2, 3)), rng.randint(7, 15), rng.uniform(.6, 1.5), .84, .0006) for a, v in ((rng.uniform(0, math.tau), rng.uniform(.06, .22)) for _ in SP)]
    BOLT = [(i, j, bolt(f'b{i}{j}', 1.0, 90 + 10 * i + j)) for i in range(3) for j in (0, 1)]

    def frame(t):
        if t == 0: place(BLACK, ang=.3, s=.78, y=-.6)
        if t < 8: place(HALO, s=1.2, y=.9); setp(HALO, op=.65 * (1 - t / 8))
        if 1 <= t <= 5: place(STAR, ang=.2, s=(0, .98, 1.08, 1.16, 1.20, 1.23)[t], y=-.1); setp(STAR, inner=(-1, -1, .35, .65, .88, 1.0)[t], cool=(0, 0, 0, .3, .6, .9)[t])
        if 1 <= t <= 4: place(REAR, ang=-.1, s=(0, 1.3, 1.42, 1.5, 1.54)[t], y=.7); setp(REAR, inner=(-1, -1, -1, .45, .85)[t])
        if 1 <= t <= 3: place(GLINT, ang=.06, s=(0, 1.75, 1.3, .7)[t], sy=(0, 1.35, .8, .3)[t], y=-.7)
        for ob, t0 in ARCS:
            j = t - 1 - t0
            if 0 <= j <= 10: place(ob, ang=1.1 * eo(j / 9), s=.75 + .80 * eo((j + 1) / 7), y=-.05); setp(ob, head=1.01, ero=-.6 if j < 2 else -.45 + 2.0 * clamp01((j - 1) / 9), cool=(0, 0, .2, .5, .8)[min(j, 4)], scroll=.16 * j)
        sparks(SP, fly, t)
        strike(BOLT, t, [(.7, 0, 0, 1.0), (2.4, 0, 0, 1.1), (4.0, 0, 0, .8)], .32, 1.0, lambda q, i: 1 <= q <= 4)

if __name__ == '__main__':
    kit.write_sheet(VAR, SHEET, NF, lambda t: ([setattr(o, 'hide_render', True) for o in kit.sc.collection.objects if o.type == 'MESH'], frame(t)), W, H, 0, OZ)
    kind = open(SHEET + '.line').read().split()                                 # its own name, and loop = 1 for the loops
    kind[1] = f'pfx_{VAR}_{WHO}'
    kind[8] = '1' if KIND in ('aura', 'comet', 'planted') else '0'
    open(SHEET + '.line', 'w').write(' '.join(kind) + '\n')
