# Clash Horizon - Hakuen's hits, made like Fuyuri's approved v2 hits (tools/blender/h02_vfx.py) in Hakuen's colours:
# white, crimson #c8242c and gold #e8b240, red lightning, small flame tongues and embers where Fuyuri throws talismans.
# A punch hits as a fat white star; a blade leaves a cut along its swing: a white slash that opens into a black gash with
# a crimson edge. Critical versions: a black flash first, a bigger star or three crossed cuts, gold edges, red lightning.
# Usage: python3 h01_vfx_v2.py <star|star_crit|cut|cut_crit|flames|flames_crit> <out_sheet.png>   (bpy module)
# flames: the flame tongues, a sheet of their own that the game plays with every hit WITHOUT rotation (flipped with the
# facing), so they always rise and lean toward the knockback whatever the angle of the cut.
# Writes the sheet and <out_sheet.png>.line (its sheets.txt line + px per fighter height). 30 fps, frame 0 = the contact.
# star: knockback toward +x. cut: the blade moves toward +x (the game turns the sheet with the swing). Origin = the hit point.
import math, os, random, sys
import bpy
import numpy as np
from mathutils import Vector


ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]  # bpy module or blender -b -P
VAR, SHEET = ARGS[0], ARGS[1]
P = {
    'star': dict(nf=13, S=0.80, flames=0, sparks=14, ink=6, bolts=0, seed=3),
    'star_crit': dict(nf=14, S=1.20, flames=0, sparks=30, ink=8, bolts=5, seed=11),
    'cut': dict(nf=13, S=0.85, flames=0, sparks=18, ink=5, bolts=0, seed=5),
    'cut_crit': dict(nf=14, S=1.20, flames=0, sparks=34, ink=7, bolts=4, seed=9),
    'flames': dict(nf=12, S=0.80, flames=4, sparks=0, ink=0, bolts=0, seed=3),      # played with star and cut, never rotated
    'flames_crit': dict(nf=13, S=1.20, flames=7, sparks=0, ink=0, bolts=0, seed=11),
}[VAR]
KIND, CRIT = VAR.split('_')[0], VAR.endswith('crit')
S, NF = P['S'], P['nf']
PXU = 150      # sheet px per fighter height; the game scales by height / PXU
W = H = int(3.8 * S * PXU) // 2 * 2  # render canvas; the sheet is cropped to what is used
OUT = os.path.splitext(SHEET)[0] + '_tmp'
os.makedirs(OUT, exist_ok=True)
rng = random.Random(P['seed'])

WHITE = (1.0, 1.0, 1.0)
PALE = (1.0, 0.74, 0.34)    # pale gold: the band between the white core and the crimson
CRIM = (1.0, 0.006, 0.009)   # Hakuen's crimson #c8242c once lit (green/blue kept tiny: bright emission turns them pink)
DEEP = (0.22, 0.0, 0.02)
GOLD = (1.0, 0.52, 0.06)     # Hakuen's gold #e8b240
RIM = GOLD if CRIT else PALE
PLUM = (0.010, 0.0, 0.004)   # the inside of a cut, once the white has burnt out: black wine
WINE = (0.17, 0.0, 0.012)    # dark red streaks in it (Fuyuri's are violet, the inlay of her blade)

OX, OZ = 0, 0

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.samples = int(os.environ.get('SPP', 24))  # SPP=8 for a quick look
sc.cycles.use_denoising = False
sc.cycles.max_bounces = 0
sc.cycles.transparent_max_bounces = 64
sc.render.filter_size = 1.0
sc.render.film_transparent = True
sc.render.resolution_x, sc.render.resolution_y = W, H
sc.render.image_settings.file_format = 'OPEN_EXR'
sc.view_settings.view_transform = 'Standard'
sc.world = bpy.data.worlds.new('w')
cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
cam.data.type = 'ORTHO'
cam.data.ortho_scale = W / PXU
cam.location = (-OX, -10, -OZ)
cam.rotation_euler = (math.pi / 2, 0, 0)
sc.collection.objects.link(cam)
sc.camera = cam


def clamp01(x): return max(0.0, min(1.0, x))
def eo(x): x = clamp01(x); return 1 - (1 - x) ** 3
def ei(x): x = clamp01(x); return x * x


# ------------------------------------------------------------------ materials
class G:
    """Tiny node-graph helper."""
    def __init__(s, name):
        s.m = bpy.data.materials.new(name); s.m.use_nodes = True
        s.N = s.m.node_tree.nodes; s.L = s.m.node_tree.links; s.N.clear()

    def val(s, nm, v=0.0):
        x = s.N.new('ShaderNodeValue'); x.name = nm; x.outputs[0].default_value = v; return x.outputs[0]

    def op(s, o, a, b=0.0, clamp=False):
        x = s.N.new('ShaderNodeMath'); x.operation = o; x.use_clamp = clamp
        for i, v in enumerate((a, b)):
            if isinstance(v, (int, float)): x.inputs[i].default_value = v
            else: s.L.new(v, x.inputs[i])
        return x.outputs[0]

    def noise(s, x, y, scale, detail=3.0, rough=0.6, z=0.0):
        c = s.N.new('ShaderNodeCombineXYZ')
        for i, v in enumerate((x, y, z)):
            if isinstance(v, (int, float)): c.inputs[i].default_value = v
            else: s.L.new(v, c.inputs[i])
        n = s.N.new('ShaderNodeTexNoise'); n.inputs['Scale'].default_value = scale
        n.inputs['Detail'].default_value = detail; n.inputs['Roughness'].default_value = rough
        s.L.new(c.outputs[0], n.inputs['Vector'])
        return n.outputs['Fac']

    def bands(s, hot, stops):
        r = s.N.new('ShaderNodeValToRGB'); s.L.new(hot, r.inputs[0])
        cr = r.color_ramp; cr.interpolation = 'CONSTANT'
        cr.elements[0].position, cr.elements[0].color = stops[0][0], (*stops[0][1], 1)
        cr.elements[1].position, cr.elements[1].color = stops[1][0], (*stops[1][1], 1)
        for p, c in stops[2:]:
            e = cr.elements.new(p); e.color = (*c, 1)
        return r.outputs[0]

    def mixc(s, f, a, b):
        x = s.N.new('ShaderNodeMix'); x.data_type = 'RGBA'
        s.L.new(f, x.inputs['Factor'])
        for i, v in ((6, a), (7, b)):
            if isinstance(v, tuple): x.inputs[i].default_value = (*v, 1)
            else: s.L.new(v, x.inputs[i])
        return x.outputs[2]

    def out(s, col, strength, alpha):
        em = s.N.new('ShaderNodeEmission'); s.L.new(col, em.inputs[0])
        if isinstance(strength, (int, float)): em.inputs[1].default_value = strength
        else: s.L.new(strength, em.inputs[1])
        tr = s.N.new('ShaderNodeBsdfTransparent')
        mx = s.N.new('ShaderNodeMixShader'); s.L.new(alpha, mx.inputs[0])
        s.L.new(tr.outputs[0], mx.inputs[1]); s.L.new(em.outputs[0], mx.inputs[2])
        o = s.N.new('ShaderNodeOutputMaterial'); s.L.new(mx.outputs[0], o.inputs[0])
        return s.m


def flow(g, along, across, seed):
    """The dark inside of a blade cut: plum, with fine red, violet and white-hot streaks along the swing."""
    a = g.noise(g.op('MULTIPLY', along, 0.9), across, 1.0, 1.5, 0.5, seed)
    b = g.noise(g.op('MULTIPLY', along, 0.7), across, 0.8, 1.5, 0.5, seed + 31.0)
    col = g.mixc(g.op('GREATER_THAN', b, 0.585), PLUM, WINE)
    col = g.mixc(g.op('GREATER_THAN', a, 0.605), col, CRIM)
    return g.mixc(g.op('GREATER_THAN', a, 0.665), col, (1.0, 0.70, 0.32))


def cel_mat(name, stops, seed=0.0):
    """Bands that follow the outline of the shape. UV.x: 0 in the middle .. 1 on the outline, UV.y: 0 .. 1 along a cut.
    head: drawn up to it; inner: hollowed from the middle, ragged; gash: the middle turns dark, with streaks; cool: -> crimson."""
    g = G(name)
    tc = g.N.new('ShaderNodeTexCoord')
    sp = g.N.new('ShaderNodeSeparateXYZ'); g.L.new(tc.outputs['UV'], sp.inputs[0])
    ob = g.N.new('ShaderNodeSeparateXYZ'); g.L.new(tc.outputs['Object'], ob.inputs[0])
    r, u = sp.outputs[0], sp.outputs[1]
    head, inner, gash, cool, op = g.val('head', 2.0), g.val('inner', -1.0), g.val('gash'), g.val('cool'), g.val('op', 1.0)
    n = g.op('SUBTRACT', g.noise(ob.outputs[0], ob.outputs[2], 7.0, 2.0, 0.5, seed), 0.5)
    rn = g.op('ADD', r, g.op('MULTIPLY', n, 0.16))
    alpha = g.op('MULTIPLY', g.op('LESS_THAN', u, head), g.op('GREATER_THAN', g.op('ADD', r, g.op('MULTIPLY', n, 0.6)), inner))
    col = g.mixc(cool, g.bands(rn, stops), CRIM)
    dark = g.op('MULTIPLY', gash, g.op('LESS_THAN', rn, 0.66))
    col = g.mixc(dark, col, flow(g, ob.outputs[0], g.op('MULTIPLY', ob.outputs[2], 62.0), seed + 5.0))
    k = g.op('MULTIPLY', g.op('ADD', 1.5, g.op('MULTIPLY', g.op('SUBTRACT', 1.0, r, True), 2.6)), g.op('SUBTRACT', 1.0, g.op('MULTIPLY', cool, 0.4)))
    return g.out(col, k, g.op('MULTIPLY', alpha, g.op('MINIMUM', op, 1.0)))


def glow_mat(name, col, k):
    """A soft disc of light behind the hit."""
    g = G(name)
    tc = g.N.new('ShaderNodeTexCoord')
    vm = g.N.new('ShaderNodeVectorMath'); vm.operation = 'LENGTH'; g.L.new(tc.outputs['Object'], vm.inputs[0])
    op = g.val('op', 1.0)
    rgb = g.N.new('ShaderNodeRGB'); rgb.outputs[0].default_value = (*col, 1)
    return g.out(rgb.outputs[0], k, g.op('MULTIPLY', g.op('POWER', g.op('SUBTRACT', 1.0, vm.outputs['Value'], True), 2.2), op))


def flat_mat(name):
    """Plain emissive sliver; col/k/op on the material. k = 0 -> black ink."""
    g = G(name)
    opv, k = g.val('op', 1.0), g.val('k', 4.0)
    rgb = g.N.new('ShaderNodeRGB'); rgb.name = 'col'
    return g.out(rgb.outputs[0], k, g.op('MINIMUM', opv, 1.0))


def setp(ob, **kw):
    nd = ob.active_material.node_tree.nodes
    for key, x in kw.items():
        if key == 'col': nd['col'].outputs[0].default_value = (*x, 1)
        else: nd[key].outputs[0].default_value = x


# ------------------------------------------------------------------ meshes
def mk(name, vs, fs, uvs=None, mat=None):
    me = bpy.data.meshes.new(name); me.from_pydata(vs, [], fs)
    if uvs:
        uv = me.uv_layers.new()
        for pg in me.polygons:
            for li in pg.loop_indices: uv.data[li].uv = uvs[me.loops[li].vertex_index]
    ob = bpy.data.objects.new(name, me); sc.collection.objects.link(ob)
    if mat: me.materials.append(mat)
    ob.hide_render = True
    return ob


LIGHT = [(0.0, WHITE), (0.60, RIM), (0.74, CRIM), (0.93, DEEP)]
BACK = [(0.0, RIM), (0.45, CRIM), (0.80, DEEP)]
NEGATIVE = [(0.0, (0.0, 0.0, 0.0)), (0.78, WHITE), (0.90, CRIM)]


def burst(name, spikes, valley, stops, seed, thin=1.15):
    """A hand-cut star: spikes of uneven length and angle with hollow sides, longer along the knockback. r = 1: longest."""
    r2 = random.Random(seed)
    tips = []
    for i in range(spikes):
        a = math.tau * (i + r2.uniform(-.24, .24)) / spikes
        L = (1.0 if i % 2 == 0 else 0.60) * r2.uniform(.80, 1.0) * (0.80 + 0.20 * abs(math.cos(a)) + .08 * math.cos(a))
        tips.append((a, L))
    ring = []
    for (a0, l0), (a1, l1) in zip(tips, tips[1:] + [(tips[0][0] + math.tau, tips[0][1])]):
        va, vr = (a0 + a1) / 2 + r2.uniform(-.05, .05), valley * r2.uniform(.85, 1.15)
        for k in range(6): f = k / 6; ring.append((a0 + (va - a0) * f ** thin, l0 + (vr - l0) * f ** .6))
        for k in range(6): f = k / 6; ring.append((va + (a1 - va) * (1 - (1 - f) ** thin), vr + (l1 - vr) * (1 - (1 - f) ** .6)))
    vs, uvs, fs = [(0, 0, 0)], [(0, 0)], []
    n, bands = len(ring), 6
    for b in range(1, bands + 1):
        for a, r in ring: vs.append((math.cos(a) * r * b / bands, 0, math.sin(a) * r * b / bands)); uvs.append((b / bands, 0))
    for i in range(n):
        j = (i + 1) % n
        fs.append((0, 1 + i, 1 + j))
        for b in range(bands - 1): fs.append((1 + b * n + i, 1 + (b + 1) * n + i, 1 + (b + 1) * n + j, 1 + b * n + j))
    ob = mk(name, vs, fs, uvs, cel_mat(name, stops, seed))
    ob['tips'] = [x for t in tips for x in t]
    return ob


def lens(name, L, w, bend, stops, seed):
    """A cut from -L/2 to L/2: a thin leaf, fuller past the middle, on a slight curve."""
    vs, uvs, fs, n = [], [], [], 72
    for i in range(n + 1):
        u = i / n
        hw = w * math.sin(math.pi * u ** 1.25) ** 1.15
        x, z = (u - .5) * L, -bend * (2 * u - 1) ** 2
        for v in (-1, -.5, 0, .5, 1): vs.append((x, 0, z + v * hw)); uvs.append((abs(v), u))
        if i:
            for q in range(4): k = 5 * (i - 1) + q; fs.append((k, k + 5, k + 6, k + 1))
    return mk(name, vs, fs, uvs, cel_mat(name, stops, seed))


def disc(name, col, k):
    vs = [(0, 0, 0)] + [(math.cos(math.tau * i / 48), 0, math.sin(math.tau * i / 48)) for i in range(48)]
    return mk(name, vs, [(0, 1 + i, 1 + (i + 1) % 48) for i in range(48)], None, glow_mat(name, col, k))


def bolt(name, L, seed):
    """Lightning along +x: a broken line that thins out, with one fork."""
    r2 = random.Random(seed)
    vs, fs = [], []

    def arm(p, a, L, w, n):
        a0, k = a, len(vs)
        for i in range(n + 1):
            f = i / n
            nx, nz = -math.sin(a), math.cos(a)
            hw = w * (1 - f) + .002
            vs.extend([(p[0] + nx * hw, 0, p[1] + nz * hw), (p[0] - nx * hw, 0, p[1] - nz * hw)])
            if i: j = k + 2 * i; fs.append((j - 2, j, j + 1, j - 1))
            if n > 5 and i == n // 2: fork = (p, a0 + r2.choice((-1, 1)) * r2.uniform(.5, .8))
            a = a0 + (-1) ** i * r2.uniform(.35, .85)
            p = (p[0] + math.cos(a) * L / n, p[1] + math.sin(a) * L / n)
        return n > 5 and fork
    fork = arm((0, 0), 0, L, .034, 8)
    arm(fork[0], fork[1], L * .38, .020, 4)
    return mk(name, vs, fs, None, flat_mat(name))


def sliver(name, back=0.25):
    """A diamond spindle along +x (tip at x=1, tail at x=-back): sparks, streaks, ink."""
    vs = [(-back, 0, 0), (0, 0, 0.5), (1, 0, 0), (0, 0, -0.5)]
    return mk(name, vs, [(0, 1, 2, 3)], None, flat_mat(name))


def flame_mat(name, seed):
    """A flame tongue: UV.x 0 on its middle line .. 1 on its outline, UV.y 0 at the round head .. 1 at the tip.
    White-hot head, pale gold, crimson, a deep red tip. burn: eaten from the tip, ragged; cool: -> crimson."""
    g = G(name)
    tc = g.N.new('ShaderNodeTexCoord')
    sp = g.N.new('ShaderNodeSeparateXYZ'); g.L.new(tc.outputs['UV'], sp.inputs[0])
    ob = g.N.new('ShaderNodeSeparateXYZ'); g.L.new(tc.outputs['Object'], ob.inputs[0])
    r, u = sp.outputs[0], sp.outputs[1]
    burn, cool, op = g.val('burn', 0.0), g.val('cool'), g.val('op', 1.0)
    n = g.op('SUBTRACT', g.noise(ob.outputs[0], ob.outputs[2], 9.0, 2.0, 0.5, seed), 0.5)
    h = g.op('ADD', g.op('MAXIMUM', r, g.op('MULTIPLY', u, 0.92)), g.op('MULTIPLY', n, 0.14))
    alpha = g.op('LESS_THAN', g.op('ADD', u, g.op('MULTIPLY', n, 0.25)), g.op('SUBTRACT', 1.1, burn))
    col = g.mixc(cool, g.bands(h, [(0.0, WHITE), (0.13, PALE), (0.27, CRIM), (0.90, DEEP)]), CRIM)
    k = g.op('MULTIPLY', g.op('ADD', 1.4, g.op('MULTIPLY', g.op('SUBTRACT', 1.0, h, True), 3.2)), g.op('SUBTRACT', 1.0, g.op('MULTIPLY', cool, 0.35)))
    return g.out(col, k, g.op('MULTIPLY', alpha, g.op('MINIMUM', op, 1.0)))


def flame(name, L, w, seed, phase):
    """One flame tongue along -x: a small round head at the origin, a wavy pointed tip at x = -L, and a thinner second
    lick that forks off it. Three phases flicker."""
    vs, uvs, fs = [], [], []

    def lick(x0, z0, L, w, phase, turn, u0, a, b):   # a lick from u = a to b of a tongue that starts at (x0, z0)
        n, k0 = 36, len(vs)
        for i in range(n + 1):
            u = a + (b - a) * i / n
            hw = w * math.sqrt(max(0.0, 1 - ((u0 - u) / u0) ** 2)) if u < u0 else w * (1 - (u - u0) / (1 - u0)) ** 1.7
            x = x0 + (u0 - u) * L
            z = z0 + 1.5 * w * math.sin(phase + u * math.pi * 1.25) * u ** 1.6 + turn * L * (u - a) ** 2
            for v in (-1, -.5, 0, .5, 1): vs.append((x, 0, z + v * hw)); uvs.append((abs(v), u))
            if i:
                for q in range(4): k = k0 + 5 * (i - 1) + q; fs.append((k, k + 5, k + 6, k + 1))
    lick(0, 0, L, w, phase, 0, .18, 0, 1)
    fork = random.Random(seed).choice((-1, 1))
    lick(-.20 * L, fork * .4 * w, L * .58, w * .50, phase + 1.3, fork * .45, .08, .10, 1)
    return mk(name, vs, fs, uvs, flame_mat(name, seed))


def place(ob, pos=(0, 0), ang=0.0, s=1.0, sy=None, tilt=None, y=0.0):
    ob.hide_render = False
    ob.location = (pos[0], y, pos[1])
    ob.rotation_euler = tilt if tilt else (0, -ang, 0)  # ang: radians, counter-clockwise on screen
    ob.scale = (s, 1, s if sy is None else sy)


# ------------------------------------------------------------------ the effect
glow = disc('glow', GOLD if CRIT else CRIM, 1.6)
front = burst('front', 11 if CRIT else 9, .36, LIGHT, P['seed'])
back = burst('back', 13 if CRIT else 10, .26, BACK, P['seed'] + 1, 1.5)
neg = burst('neg', 10, .34, NEGATIVE, P['seed'] + 2)
glint = burst('glint', 4, .035, LIGHT, 1, 2.5)
CUTS = []
if KIND == 'cut':  # (mesh, turn, offset, first frame)
    CUTS = [(lens('c0', 1.95 if CRIT else 1.70, .15, .05, LIGHT, 3), 0.0, (0, 0), 0), (lens('c1', 1.25, .030, .03, BACK, 4), .02, (.12, .17), 1),
            (lens('c2', 1.0, .022, .02, BACK, 5), -.02, (-.10, -.15), 1)]
    if CRIT: CUTS += [(lens('c3', 1.75, .075, -.05, LIGHT, 6), math.radians(34), (.10, .02), 1), (lens('c4', 1.50, .065, .05, LIGHT, 7), math.radians(-27), (-.06, .02), 2)]
TIPS = list(zip(*[iter(front['tips'])] * 2)) if KIND == 'star' else []
SHARD = [sliver(f'sh{i}', .5) for i in range(len(TIPS))]
RAY = [sliver(f'ray{i}', .7) for i in range(12 if CRIT else 9)]
DASH = [sliver(f'da{i}', 1.0) for i in range(28 if CRIT else 20)] if KIND == 'star' else []
SPARK = [sliver(f'sp{i}') for i in range(P['sparks'])]
INK = [sliver(f'ink{i}', 0.6) for i in range(P['ink'])]
BOLT = [(bolt(f'b{i}{j}', 1.0, 10 * i + j + P['seed']), i, j) for i in range(P['bolts']) for j in (0, 1)]
FLAME = [[flame(f'fl{i}{j}', .42, .056, 7.0 + 3 * i + j, 2.1 * j + i) for j in range(3)] for i in range(P['flames'])]

sparks, inks, flames = [], [], []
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
                       life=rng.randint(6, NF - 2), col=(WHITE, GOLD, CRIM, PALE)[i % 4], s=rng.uniform(0.6, 1.2)))
for i in range(P['ink']):
    a = rng.gauss(0, 0.8)
    spd = rng.uniform(0.04, 0.11) * S
    inks.append(dict(p=Vector((rng.uniform(-0.1, 0.25), rng.uniform(-0.12, 0.12))), v=Vector((math.cos(a) * spd, math.sin(a) * spd + 0.012)),
                     born=rng.randint(1, 4), life=rng.randint(5, 9), s=rng.uniform(0.5, 1.2)))
for i in range(P['flames']):                   # a fan around the knockback, evenly spread so that they never pile up
    a = math.radians(-25 + 90 * (i + .5) / P['flames'] + rng.uniform(-6, 6))   # lean toward the knockback, off the faces
    spd = 1.25 * (0.20, 0.135, 0.17)[i % 3] * rng.uniform(.95, 1.05) * (1 + .3 * math.cos(a))
    flames.append(dict(p=Vector((math.cos(a), math.sin(a))) * .16 * S, v=Vector((math.cos(a) * spd, math.sin(a) * spd + 0.02)), s=(1.12, .82, .97)[i % 3],
                       life=min(NF * rng.uniform(.55, .75), 10)))

def at(seq, t): return seq[t] if 0 <= t < len(seq) else None


def frame(t):
    for ob in sc.collection.objects:
        if ob.type == 'MESH': ob.hide_render = True
    c = t - (1 if CRIT else 0)  # a critical starts with one black frame
    if KIND == 'flames': return flames_at(c)
    if c < 0:
        place(neg, s=S * (.95 if KIND == 'star' else .75), y=-.1)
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
        setp(ob, col=GOLD if c < 3 else CRIM, k=4.5, op=1)
    for ob, i, j in BOLT:
        if not 0 <= c <= 6 or (c + i) % 2 != j or (c > 3 and (i + c) % 3 == 0): continue
        a = math.tau * i / P['bolts'] + .5 if KIND == 'star' else (.38, math.pi - .3, 1.75, -1.35)[i]
        r0 = S * (.30 + .10 * c)
        place(ob, pos=(r0 * math.cos(a), r0 * math.sin(a)), ang=a, s=S * (.75 + .05 * c), sy=S * (1.0 - .10 * c), y=-.25)
        setp(ob, col=WHITE if c < 1 else (1.0, 0.30, 0.32) if c < 3 else CRIM, k=5.0, op=1)  # red lightning: Hakuen's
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
        place(ob, pos=(d['p'].x, d['p'].y), ang=math.atan2(d['v'].y, d['v'].x), s=S * 0.30 * d['s'] * (1 - 0.6 * f),
              sy=S * 0.10 * d['s'] * (1 - f), y=0.3)
        setp(ob, col=(0, 0, 0), k=0.0, op=1.0)


def flames_at(c):
    # flame tongues: thrown hard, the tip trailing behind, slowed by the air, then they rise, flicker and burn out from the tip
    for i, (obs, d) in enumerate(zip(FLAME, flames)):
        age = c - 1
        if age < 0 or age > d['life']: continue
        if age > 0:
            d['p'] += d['v'] * S; d['v'] *= 0.80; d['v'].y += 0.003
        spd = d['v'].length
        bk = -d['v'] / max(spd, 1e-6)
        wup = clamp01(1 - spd / 0.12)
        tip = bk * (1 - wup) + Vector((0, 1)) * wup
        f = age / d['life']
        sz = S * d['s'] * (0.6 + 0.4 * eo(age / 2)) * (1 - 0.5 * clamp01((f - .4) / .6))
        ob = obs[(c + i) % 3]
        place(ob, pos=(d['p'].x, d['p'].y), ang=math.atan2(tip.y, tip.x) - math.pi, s=sz * (1 + 2.0 * spd), sy=sz, y=-0.45)
        setp(ob, burn=1.05 * clamp01((f - .35) / .65), cool=0.8 * clamp01((f - .45) / .45), op=1)

# ------------------------------------------------------------------ post: bloom baked into straight RGBA
def load_px(path):
    im = bpy.data.images.load(path)
    a = np.empty(im.size[0] * im.size[1] * 4, np.float32)
    im.pixels.foreach_get(a)
    a = a.reshape(im.size[1], im.size[0], 4)[::-1].copy()
    bpy.data.images.remove(im)
    return a


def box(a, r, ax):
    c = np.cumsum(np.pad(a, [(r + 1, r) if i == ax else (0, 0) for i in range(a.ndim)], mode='edge'), axis=ax)
    sl = lambda s, e: tuple(slice(s, e) if i == ax else slice(None) for i in range(a.ndim))
    return (c[sl(2 * r + 1, None)] - c[sl(0, -2 * r - 1)]) / (2 * r + 1)


def blur(a, r):
    for _ in range(3): a = box(box(a, r, 0), r, 1)
    return a


def post_sheet(exr):
    px = load_px(exr)
    rgb, a = px[..., :3], px[..., 3]
    bright = np.maximum(rgb - 1.0, 0)
    tot = rgb + 0.30 * blur(bright, 3) + 0.16 * blur(bright, 8) + 0.07 * blur(bright, 18)
    col = np.where(tot < 0.85, tot, 0.85 + 0.15 * (1 - np.exp(-(tot - 0.85) / 0.15)))
    al = np.clip(np.maximum(a, col.max(-1)), 0, 1)
    st = np.where(al[..., None] > 1e-4, col / np.maximum(al[..., None], 1e-4), 0)
    return np.concatenate([np.clip(st, 0, 1) ** (1 / 2.2), al[..., None]], -1)


tiles = []
for t in range(NF):
    frame(t)
    exr = os.path.join(OUT, f'r{t:02d}.exr')
    sc.render.filepath = exr
    bpy.ops.render.render(write_still=True)
    tl = post_sheet(exr)
    edge = max(tl[0, :, 3].max(), tl[-1, :, 3].max(), tl[:, 0, 3].max(), tl[:, -1, 3].max())
    if edge > 0.01: print('WARNING clipped at the canvas edge, frame', t, round(float(edge), 3), flush=True)
    tiles.append(tl)
    os.remove(exr)
    print('frame', t, flush=True)
used = np.max([tl[..., 3] for tl in tiles], 0) > 0.004
ys, xs = np.nonzero(used)
x0, x1 = max(0, xs.min() - 6), min(W, xs.max() + 7)
y0, y1 = max(0, ys.min() - 6), min(H, ys.max() + 7)
if (x1 - x0) % 2: x1, x0 = (x1 + 1, x0) if x1 < W else (x1, x0 - 1)   # even size, inside the render
if (y1 - y0) % 2: y1, y0 = (y1 + 1, y0) if y1 < H else (y1, y0 - 1)
tiles = [tl[y0:y1, x0:x1] for tl in tiles]
AX, AY = W / 2 + OX * PXU - x0, H / 2 - OZ * PXU - y0  # the origin inside the cropped tile
W, H = x1 - x0, y1 - y0
cols = min(NF, 4096 // W)
rows = (NF + cols - 1) // cols
if rows * H > 4096: print('WARNING sheet taller than 4096', cols * W, rows * H, flush=True)
big = np.zeros((rows * H, cols * W, 4), np.float32)
for i, tl in enumerate(tiles):
    big[i // cols * H:(i // cols + 1) * H, i % cols * W:(i % cols + 1) * W] = tl
im = bpy.data.images.new('s', cols * W, rows * H, alpha=True)
im.pixels.foreach_set(big[::-1].astype(np.float32).ravel())
im.filepath_raw = SHEET; im.file_format = 'PNG'; im.save()
os.rmdir(OUT)
name = 'pfx_h01_' + VAR
print('SHEETLINE fx', name, NF, W, H, AX, AY, 30, 0, 0, 0, 1, '# px per height', PXU, flush=True)
open(SHEET + '.line', 'w').write(f'fx {name} {NF} {W} {H} {AX:.1f} {AY:.1f} 30 0 0 0 1 {PXU}\n')
