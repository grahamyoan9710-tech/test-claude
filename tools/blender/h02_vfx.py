# Clash Horizon - Fuyuri's hits and glaive trails, one recipe. A palm hits as a fat white star that throws paper talismans;
# the glaive leaves a cut along its swing: a white slash that opens into a black gash with a red edge. Critical versions:
# a black flash first, a bigger star or three crossed cuts, gold edges and lightning. Cel bands, ink, baked bloom.
# Usage: python3 h02_vfx.py <star|star_crit|cut|cut_crit|trail1|trail2|trail3> <out_sheet.png>   (bpy module)
# Writes the sheet and <out_sheet.png>.line (its sheets.txt line + px per fighter height). 30 fps, frame 0 = the contact.
# star: knockback toward +x. cut: the blade moves toward +x (the game turns the sheet with the swing). Origin = the hit
# point. trailN: the blade's path in w0_jab, w0_jab2, w0_jab3, origin = between her feet; frame 0 = TRAIL's first drawing.
import math, os, random, sys
import bpy
import numpy as np
from mathutils import Vector
from scipy.ndimage import gaussian_filter1d

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', 'pixellab', 'tools'))
import moveclips  # where the glaive is in every drawing

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]  # bpy module or blender -b -P
VAR, SHEET = ARGS[0], ARGS[1]
P = {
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
PXU = 150      # sheet px per fighter height; the game scales by height / PXU
UNIT = 150.0   # px of her 256 / 320 canvas per fighter height
W = H = int((3.0 if KIND == 'trail' else 3.8 * S) * PXU) // 2 * 2  # render canvas; the sheet is cropped to what is used
OUT = os.path.splitext(SHEET)[0] + '_tmp'
os.makedirs(OUT, exist_ok=True)
rng = random.Random(P['seed'])

WHITE = (1.0, 1.0, 1.0)
PINK = (1.0, 0.72, 0.42)  # warm cream: the paper lit from behind
CRIM = (1.0, 0.07, 0.03)
DEEP = (0.24, 0.005, 0.01)
GOLD = (1.0, 0.55, 0.12)
RIM = GOLD if CRIT else PINK
PLUM = (0.012, 0.0, 0.012)  # the inside of a cut, once the white has burnt out
VIOLET = (0.11, 0.008, 0.36)   # the inlay of her blade

OX, OZ = (-0.45, -0.72) if KIND == 'trail' else (0, 0)  # origin on the picture: her feet are low, the blade reaches far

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
    col = g.mixc(g.op('GREATER_THAN', b, 0.585), PLUM, VIOLET)
    col = g.mixc(g.op('GREATER_THAN', a, 0.605), col, CRIM)
    return g.mixc(g.op('GREATER_THAN', a, 0.665), col, (1.0, 0.62, 0.40))


def ribbon_mat(name, seed):
    """u along the ribbon (0 tail .. 1 head), v across (0 inner .. 1 outer = leading, white-hot edge).
    head: drawn up to u<head; ero: eaten from the tail with ragged streak noise; cool: white-hot -> crimson;
    ink: -> black ink (opaque, no glow)."""
    g = G(name)
    tc = g.N.new('ShaderNodeTexCoord')
    sp = g.N.new('ShaderNodeSeparateXYZ'); g.L.new(tc.outputs['UV'], sp.inputs[0])
    u, v = sp.outputs[0], sp.outputs[1]
    head, ero, cool, ink, scroll = (g.val(k) for k in ('head', 'ero', 'cool', 'ink', 'scroll'))
    n = g.noise(g.op('SUBTRACT', g.op('MULTIPLY', u, 1.6), scroll), g.op('MULTIPLY', v, 7.0), 2.2, 4.0, 0.55, seed)
    m_head = g.op('LESS_THAN', u, head)
    m_ero = g.op('GREATER_THAN', g.op('ADD', u, g.op('MULTIPLY', n, 0.55)), ero)
    m_in = g.op('GREATER_THAN', g.op('ADD', v, g.op('MULTIPLY', n, 0.5)), g.op('ADD', g.op('ADD', 0.10, g.op('MULTIPLY', ink, 0.55)), g.op('MULTIPLY', g.op('MAXIMUM', ero, 0.0), 0.45)))
    m_in = g.op('MULTIPLY', m_in, g.op('GREATER_THAN', g.op('ADD', v, g.op('SQRT', g.op('MULTIPLY', g.op('SUBTRACT', head, u), 7.0, True))), 1.0))  # a round head
    alpha = g.op('MULTIPLY', g.op('MULTIPLY', g.op('MULTIPLY', m_head, m_ero), m_in), g.op('SUBTRACT', 1.0, g.op('MULTIPLY', ink, 0.15)))
    hot = g.op('ADD', g.op('MULTIPLY', v, 0.56), g.op('MULTIPLY', n, 0.30))
    hot = g.op('ADD', hot, g.op('MULTIPLY', g.op('GREATER_THAN', u, g.op('SUBTRACT', head, 0.10)), 0.12))
    col = g.bands(hot, [(0.0, DEEP), (0.36, CRIM), (0.58, PINK), (0.68, WHITE)])
    vn = g.op('ADD', v, g.op('MULTIPLY', g.op('SUBTRACT', n, 0.5), 0.10))
    colc = g.mixc(g.op('GREATER_THAN', vn, 0.86), flow(g, g.op('SUBTRACT', g.op('MULTIPLY', u, 2.0), scroll), g.op('MULTIPLY', v, 15.0), seed + 3.0), CRIM)
    colc = g.mixc(g.op('GREATER_THAN', vn, 0.92), colc, (1.0, 0.86, 0.74))
    col = g.mixc(cool, col, colc)
    col = g.mixc(ink, col, (0.0, 0.0, 0.0))
    k = g.op('ADD', 1.3, g.op('MULTIPLY', hot, 3.0))
    k = g.op('ADD', g.op('MULTIPLY', k, g.op('SUBTRACT', 1.0, cool)), g.op('MULTIPLY', cool, g.op('ADD', 1.7, g.op('MULTIPLY', g.op('GREATER_THAN', vn, 0.92), 2.2))))
    k = g.op('MULTIPLY', k, g.op('SUBTRACT', 1.0, ink))
    return g.out(col, k, alpha)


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
    fork = arm((0, 0), 0, L, .022, 8)
    arm(fork[0], fork[1], L * .38, .012, 4)
    return mk(name, vs, fs, None, flat_mat(name))


# the glaive in a drawing: its ring and angle, in px of the 320 canvas
def glaive_at(move, i):
    take, j, rear, front, o = (*moveclips.GLAIVE[move][i], {})[:5]
    d = np.subtract(front, rear)
    a = math.radians(o.get('angle', math.degrees(math.atan2(-d[1], d[0]))))
    at = o.get('at', min(np.hypot(*d) - 77, -18))
    return np.array([front[0] - math.cos(a) * at, front[1] + moveclips.PAD + math.sin(a) * at, a])


FEET = np.array([128.0, moveclips.FLOOR + moveclips.PAD])


LEFT = []  # thin slivers that a sweep leaves behind: (mesh, centre, angle, drift, first frame)


def swept(name, keys, w, seed, taper=1.0, born=None):
    """The path of the blade through keys [ring x, ring y, angle]: its tip outside, the tail thin."""
    keys, vs, uvs, fs, n = np.array(keys, float), [], [], [], 96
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
            vs.append((q[0], 0, -q[1])); uvs.append((u, v))
        if i: k = 2 * (i - 1); fs.append((k, k + 2, k + 3, k + 1))
    for j in range(7 if born is not None else 0):
        i = int((.30 + .62 * rng.random()) * n)
        d = (ring[i] - tips[i]) / np.hypot(*(ring[i] - tips[i]))
        q = (tips[i] + d * rng.uniform(w * .7, w * 1.25) - FEET) / UNIT
        t = tips[min(i + 1, n)] - tips[i - 1]
        L = rng.uniform(.10, .30)
        LEFT.append((lens(f'{name}s{j}', L, L * .055 + .004, .02, LIGHT, seed + j), q, math.atan2(-t[1], t[0]), d, born + rng.choice((0, 1, 1, 2))))
    return mk(name, vs, fs, uvs, ribbon_mat(name, seed))


def sliver(name, back=0.25):
    """A diamond spindle along +x (tip at x=1, tail at x=-back): sparks, streaks, ink."""
    vs = [(-back, 0, 0), (0, 0, 0.5), (1, 0, 0), (0, 0, -0.5)]
    return mk(name, vs, [(0, 1, 2, 3)], None, flat_mat(name))


def paper_picture():
    """A paper talisman: cream, a red border, red brush marks (invented, no real writing). 48 x 112."""
    w, h = 48, 112
    y, x = np.mgrid[:h, :w].astype(np.float32)
    r = np.random.default_rng(4)
    red = np.zeros((h, w), bool)
    red |= ((x < 6) & (x > 2)) | ((x > w - 7) & (x < w - 3)) | ((y < 6) & (y > 2)) | ((y > h - 7) & (y < h - 3))

    def stroke(x0, y0, x1, y1, t):
        d = np.array([x1 - x0, y1 - y0], float); L = np.hypot(*d); d /= L
        a, c = (x - x0) * d[0] + (y - y0) * d[1], (x - x0) * -d[1] + (y - y0) * d[0]
        return (a > -1) & (a < L + 1) & (np.abs(c) < t * (1.15 - .5 * a / L))
    ring = np.hypot(x - 24, y - 24)            # an eye, a lightning zigzag, three claw marks: not letters
    red |= ((ring < 11) & (ring > 7.5) & (x - 24 < 9 - (y - 24) * .5)) | (ring < 3.4)
    for s in ((30, 41, 15, 52, 3.4), (15, 52, 33, 60, 3.4), (33, 60, 18, 76, 3.2), (18, 76, 27, 82, 2.6),
              (14, 98, 19, 86, 3), (23, 101, 28, 87, 3), (32, 100, 37, 89, 3)):
        red |= stroke(*s)
    a = np.ones((h, w, 4), np.float32)
    a[..., :3] = (1.0, .86, .62)
    a[(y > h * .55) & ~red, :3] = (.96, .74, .48)      # one cel shade across the lower half
    a[red, :3] = (.80, .012, .012)
    im = bpy.data.images.new('paper', w, h, alpha=True)
    im.pixels.foreach_set(a[::-1].ravel()); im.pack()
    return im


def paper(name, img, seed, rows):
    """One slip (or half of it, cut by the blade: rows), 0.40 long, 0.17 wide, curled. burn eats it from the foot with a hot edge; ash: it turns to ink."""
    vs, fs, uvs, n = [], [], [], 8
    for i in range(rows[0], rows[1] + 1):
        v = i / n
        for u in (0, 1):
            vs.append(((u - .5) * .17, .045 * math.sin(v * 4.2 + seed), (v - .5) * .40)); uvs.append((u, v))
        if i > rows[0]: k = 2 * (i - rows[0] - 1); fs.append((k, k + 1, k + 3, k + 2))
    g = G(name)
    tc = g.N.new('ShaderNodeTexCoord'); tx = g.N.new('ShaderNodeTexImage'); tx.image = img; tx.interpolation = 'Closest'
    g.L.new(tc.outputs['UV'], tx.inputs[0])
    sp = g.N.new('ShaderNodeSeparateXYZ'); g.L.new(tc.outputs['UV'], sp.inputs[0])
    burn, lit, ash = g.val('burn', -1.0), g.val('lit', 1.0), g.val('ash', 0.0)
    e = g.op('SUBTRACT', g.op('ADD', sp.outputs[1], g.op('MULTIPLY', g.noise(sp.outputs[0], g.op('MULTIPLY', sp.outputs[1], 2.3), 4.0, 3.0, 0.6, seed), 0.7)), burn)
    rim = g.op('LESS_THAN', e, 0.20)
    hot = g.op('LESS_THAN', e, 0.09)
    col = g.mixc(ash, tx.outputs[0], (0.05, 0.004, 0.004))
    col = g.mixc(rim, col, CRIM); col = g.mixc(hot, col, (1.0, 0.62, 0.22))
    k = g.op('ADD', lit, g.op('ADD', g.op('MULTIPLY', rim, 1.6), g.op('MULTIPLY', hot, 2.4)))
    return mk(name, vs, fs, uvs, g.out(col, k, g.op('GREATER_THAN', e, 0.0)))


def place(ob, pos=(0, 0), ang=0.0, s=1.0, sy=None, tilt=None, y=0.0):
    ob.hide_render = False
    ob.location = (pos[0], y, pos[1])
    ob.rotation_euler = tilt if tilt else (0, -ang, 0)  # ang: radians, counter-clockwise on screen
    ob.scale = (s, 1, s if sy is None else sy)


# ------------------------------------------------------------------ the effect
if KIND == 'trail':
    K = lambda m, i, da=0: glaive_at(m, i) + [0, 0, math.radians(da)]
    if VAR == 'trail1':    # the thrust: a long flash along the shaft, with two speed lines
        x, y, a = glaive_at('w0_jab', 2)
        tip = (np.array([x, y]) + 63 * np.array([math.cos(a), -math.sin(a)]) - FEET) / UNIT
        TH = [lens('thrust', 1.55, .075, 0, LIGHT, 3)] + [lens(f'line{i}', (.95, .70)[i], .018, 0, BACK, 5 + i) for i in (0, 1)]
    elif VAR == 'trail2':  # the overhead cut: from behind her head down to the front
        SWEEP = [(swept('cut', [K('w0_jab2', 1, -8), K('w0_jab2', 2), K('w0_jab2', 3)], 50, 4, 1.0, 1), 0, [.52, 1.01, 1.01]),
                 (swept('echo', [K('w0_jab2', 1, -30), K('w0_jab2', 2), K('w0_jab2', 3)], 9, 9), 0, [.40, .97, 1.01])]
        SWEEP[1][0].scale = (1.05, 1, 1.05)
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
    for ob in sc.collection.objects:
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
    if VAR == 'trail1':
        for i, ob in enumerate(TH):
            q = t - (i > 0)
            if q < 0 or q > 6: continue
            L = (1.55, .95, .70)[i]
            reach = (.22, .10, .02)[i] + .06 * eo(q / 3)
            off = (0, .10, -.085)[i]
            x = tip[0] + reach - L / 2 * (1 - .35 * clamp01((q - 1) / 5))  # the tail catches up with the point
            place(ob, pos=(x, -tip[1] + off + math.sin(a) * (x - tip[0])), ang=a, s=1 - .35 * clamp01((q - 1) / 5),
                  sy=[.8, 1.1, .8, .55, .35, .2, .1][q])
            setp(ob, gash=float(i == 0 and q >= 2), cool=clamp01((q - 3) / 3))
        return
    for ob, t0, heads in SWEEP:
        q = t - t0
        life = 3 if ob.name == 'wheel' else 7
        if q < 0 or q > life: continue
        ob.hide_render, ob.location.y = False, (.1 if ob.name == 'wheel' else 0)
        setp(ob, head=heads[min(q, 2)], ero=-0.6 if q < 2 else -0.45 + 2.0 * clamp01((q - 1) / life) ** 1.1, cool=(0, .0, .85, 1)[min(q, 3)],
             ink=0.0, scroll=0.22 * q)
    for ob, (x, z), ang, (dx, dz), t0 in LEFT:
        q = t - t0
        if 0 <= q <= 5:
            place(ob, pos=(x + .012 * q * dx, -z - .012 * q * dz), ang=ang, s=1, sy=(1, 1.1, .9, .7, .45, .2)[q], y=-.1)
            setp(ob, cool=min(1, q / 3))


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
x1 = x0 + (x1 - x0 + 1) // 2 * 2; y1 = y0 + (y1 - y0 + 1) // 2 * 2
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
name = 'pfx_h02_' + VAR
print('SHEETLINE fx', name, NF, W, H, AX, AY, 30, 0, 0, 0, 1, '# px per height', PXU, flush=True)
open(SHEET + '.line', 'w').write(f'fx {name} {NF} {W} {H} {AX:.1f} {AY:.1f} 30 0 0 0 1 {PXU}\n')
