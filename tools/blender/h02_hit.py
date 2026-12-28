# Clash Horizon - Fuyuri's bare-hand hit: a palm strike breaks a paper seal. Same family as Hakuen's approved hit
# (hit_r11.py: white-hot star, cel bands, ink, baked bloom) with her own shapes: broken brush strokes standing across the
# knockback like a shock wave, and cream paper talismans thrown off the impact, tumbling in 3D and burning to ash.
# Usage: python3 h02_hit.py <light|heavy> <out_sheet.png>   (bpy module)
# Writes the sheet and <out_sheet.png>.line (its sheets.txt line + px per fighter height).
# Sheet: knockback toward +x, origin = the hit point (the anchor in the .line file), P['px'] px per fighter height, 30 fps.
import math, os, random, sys
import bpy
import numpy as np
from mathutils import Vector

ARGS = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]  # bpy module or blender -b -P
VAR, SHEET = ARGS[0], ARGS[1]
P = {
    'light': dict(nf=14, S=0.72, px=150, sw=2, papers=4, streaks=4, sparks=12, ink=6, rays=6, seed=3),
    'heavy': dict(nf=20, S=1.0, px=150, sw=3, papers=8, streaks=8, sparks=26, ink=13, rays=10, seed=8),
}[VAR]
S, NF = P['S'], P['nf']
PXU = P['px']  # sheet px per fighter height; the game scales by height / PXU
W = H = int(4.4 * S * PXU) // 2 * 2  # render canvas; the sheet is cropped to what the frames use
OUT = os.path.splitext(SHEET)[0] + '_tmp'
os.makedirs(OUT, exist_ok=True)
rng = random.Random(P['seed'])

WHITE = (1.0, 1.0, 1.0)
PINK = (1.0, 0.72, 0.42)  # warm cream: the paper lit from behind
CRIM = (1.0, 0.07, 0.03)
DEEP = (0.24, 0.005, 0.01)
GOLD = (1.0, 0.55, 0.12)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.samples = 24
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
cam.location = (0, -10, 0)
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
    alpha = g.op('MULTIPLY', g.op('MULTIPLY', g.op('MULTIPLY', m_head, m_ero), m_in), g.op('SUBTRACT', 1.0, g.op('MULTIPLY', ink, 0.15)))
    hot = g.op('ADD', g.op('MULTIPLY', v, 0.56), g.op('MULTIPLY', n, 0.30))
    hot = g.op('ADD', hot, g.op('MULTIPLY', g.op('GREATER_THAN', u, g.op('SUBTRACT', head, 0.10)), 0.12))
    col = g.bands(hot, [(0.0, DEEP), (0.36, CRIM), (0.58, PINK), (0.68, WHITE)])
    colc = g.bands(hot, [(0.0, (0.07, 0.0, 0.01)), (0.42, DEEP), (0.62, CRIM)])
    col = g.mixc(cool, col, colc)
    col = g.mixc(ink, col, (0.0, 0.0, 0.0))
    k = g.op('ADD', 1.3, g.op('MULTIPLY', hot, 3.0))
    k = g.op('MULTIPLY', k, g.op('SUBTRACT', 1.0, g.op('MULTIPLY', cool, 0.7)))
    k = g.op('MULTIPLY', k, g.op('SUBTRACT', 1.0, ink))
    return g.out(col, k, alpha)


def radial_mat(name, stops, k_in, k_out, soft=False, seed=0.0):
    """Object-space radius r (1 = the mesh's design radius): cel bands from the centre out.
    op: opacity; inner: hollow out r < inner (the core becoming a ring); cool: -> crimson; soft: a glow disc."""
    g = G(name)
    tc = g.N.new('ShaderNodeTexCoord')
    vm = g.N.new('ShaderNodeVectorMath'); vm.operation = 'LENGTH'; g.L.new(tc.outputs['Object'], vm.inputs[0])
    r = vm.outputs['Value']
    opv, inner, cool = g.val('op', 1.0), g.val('inner', -1.0), g.val('cool', 0.0)
    if soft:
        a = g.op('POWER', g.op('SUBTRACT', 1.0, r, True), 2.2)
        alpha = g.op('MINIMUM', g.op('MULTIPLY', a, opv), 1.0)
        col = g.mixc(cool, stops[0][1], CRIM)
        return g.out(col, g.op('MULTIPLY', k_in, opv), alpha)
    sep = g.N.new('ShaderNodeSeparateXYZ'); g.L.new(tc.outputs['Object'], sep.inputs[0])
    n = g.noise(sep.outputs[0], sep.outputs[2], 6.0, 2.0, 0.5, seed)
    alpha = g.op('MULTIPLY', g.op('GREATER_THAN', g.op('ADD', r, g.op('MULTIPLY', n, 0.12)), inner), g.op('MINIMUM', opv, 1.0))
    col = g.bands(g.op('ADD', r, g.op('MULTIPLY', n, 0.08)), stops)
    col = g.mixc(cool, col, CRIM)
    k = g.op('ADD', k_out, g.op('MULTIPLY', g.op('SUBTRACT', 1.0, r, True), k_in - k_out))
    return g.out(col, k, alpha)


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


def ribbon(name, a, b, th0, th1, wd, seed, taper=0.75, ring=False):
    """A tapered crescent on an ellipse (a, b) in the XZ plane, from angle th0 to th1, thickness outward."""
    n = 96
    vs, fs, uvs = [], [], []
    for i in range(n + 1):
        u = i / n
        t = th0 + (th1 - th0) * u
        w = wd if ring else wd * math.sin(math.pi * u ** 1.6) ** taper + 0.004  # comet: thickest near the head
        c, s_ = math.cos(t), math.sin(t)
        nx, nz = b * c, a * s_  # outward normal of the ellipse
        ln = math.hypot(nx, nz); nx, nz = nx / ln, nz / ln
        for off, v in ((-w, 0.0), (0.0, 1.0)):
            vs.append((a * c + nx * off, 0.0, b * s_ + nz * off)); uvs.append((u, v))
        if i:
            k = 2 * (i - 1); fs.append((k, k + 2, k + 3, k + 1))
    return mk(name, vs, fs, uvs, ribbon_mat(name, seed))


def star(name, rays, seed):
    """Sunburst: 4 long glint rays (the one along the knockback longest) + thin rays of random length; r = 1 at the
    longest tip. A filled core disc in the middle."""
    r2 = random.Random(seed)
    vs, fs = [(0, 0, 0)], []
    spec = [(0.0, 1.0, 0.045), (math.pi / 2, 0.66, 0.04), (math.pi, 0.72, 0.04), (-math.pi / 2, 0.66, 0.04)]
    for i in range(rays):
        spec.append((r2.uniform(0, math.tau), r2.uniform(0.28, 0.5), r2.uniform(0.012, 0.022)))
    for ang, L, hw in spec:
        c, s_ = math.cos(ang), math.sin(ang)
        k = len(vs)
        vs += [(-s_ * hw, 0, c * hw), (c * L, 0, s_ * L), (s_ * hw, 0, -c * hw)]
        fs.append((0, k, k + 1)); fs.append((0, k + 1, k + 2))
    k = len(vs)
    for i in range(32):
        t = math.tau * i / 32; vs.append((0.14 * math.cos(t), 0.0, 0.14 * math.sin(t)))
    for i in range(32):
        fs.append((0, k + i, k + (i + 1) % 32))
    stops = [(0.0, WHITE), (0.11, PINK), (0.14, WHITE), (0.34, PINK), (0.55, CRIM)]
    return mk(name, vs, fs, None, radial_mat(name, stops, 3.6, 1.6, seed=seed))


def disc(name, soft, col=CRIM, k=3.0):
    vs, fs = [(0, 0, 0)], []
    for i in range(48):
        t = math.tau * i / 48; vs.append((math.cos(t), 0.0, math.sin(t)))
    for i in range(48): fs.append((0, 1 + i, 1 + (i + 1) % 48))
    return mk(name, vs, fs, None, radial_mat(name, [(0.0, col), (0.5, col)], k, k, soft=soft))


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
    for s in ((13, 18, 35, 16, 3), (24, 12, 23, 40, 3.2), (14, 30, 34, 28, 2.6), (15, 41, 33, 38, 2.8), (32, 40, 14, 58, 3),
              (17, 47, 35, 60, 2.8), (24, 58, 24, 98, 3.4), (13, 70, 35, 67, 2.8), (13, 84, 21, 77, 2.6), (28, 77, 36, 86, 2.6),
              (15, 97, 34, 95, 2.8)):
        red |= stroke(*s)
    a = np.ones((h, w, 4), np.float32)
    a[..., :3] = (1.0, .86, .62)
    a[(y > h * .55) & ~red, :3] = (.96, .74, .48)      # one cel shade across the lower half
    a[red, :3] = (.80, .012, .012)
    im = bpy.data.images.new('paper', w, h, alpha=True)
    im.pixels.foreach_set(a[::-1].ravel()); im.pack()
    return im


def paper(name, img, seed):
    """One slip, 0.40 long, 0.17 wide, curled. burn eats it from the foot with a hot edge; ash: it turns to ink."""
    vs, fs, uvs, n = [], [], [], 8
    for i in range(n + 1):
        v = i / n
        for u in (0, 1):
            vs.append(((u - .5) * .17, .045 * math.sin(v * 4.2 + seed), (v - .5) * .40)); uvs.append((u, v))
        if i: k = 2 * (i - 1); fs.append((k, k + 1, k + 3, k + 2))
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
glow = disc('glow', True, CRIM, 1.6)
core = star('core', P['rays'], P['seed'])
# brush strokes: tall broken arcs across the knockback, none of them a closed ring, each with its own width and gap
SW = []
for i in range(P['sw']):
    a, b = [(0.30, 0.74), (0.24, 0.56), (0.36, 0.92)][i]
    th0, th1 = [(-118, 128), (150, -62), (-96, 74)][i]
    ob = ribbon(f'sw{i}', a, b, math.radians(th0), math.radians(th1), [0.17, 0.11, 0.13][i], 21 + i, taper=0.6)
    echo = ribbon(f'sw{i}e', a * 1.25, b * 1.10, math.radians(th0), math.radians(th1), 0.022, 41 + i)
    SW.append((ob, echo, math.radians([-9, 14, -20][i]), i))
STREAK = [sliver(f'st{i}', 0.05) for i in range(P['streaks'])]
SPARK = [sliver(f'sp{i}') for i in range(P['sparks'])]
INK = [sliver(f'ink{i}', 0.6) for i in range(P['ink'])]
IMG = paper_picture()
PAPER = [paper(f'pa{i}', IMG, 7.0 + 3 * i) for i in range(P['papers'])]

streaks = [dict(z=rng.uniform(-0.32, 0.32), x0=rng.uniform(-0.1, 0.1), L=rng.uniform(0.5, 0.9), d=rng.choice((0, 0, 1)),
                col=rng.choice((WHITE, WHITE, PINK))) for _ in STREAK]
streaks[0].update(z=0.03, x0=-1.0, L=1.25, d=0, col=WHITE)
sparks, inks, papers = [], [], []
for i in range(P['sparks']):
    a = rng.gauss(0, 0.6)
    spd = rng.uniform(0.07, 0.19) * S
    sparks.append(dict(p=Vector((0, 0)), v=Vector((math.cos(a) * spd, math.sin(a) * spd + 0.02)), born=rng.choice((0, 0, 1, 1, 2)),
                       life=rng.randint(7, NF - 2), col=(WHITE, GOLD, CRIM, PINK)[i % 4], s=rng.uniform(0.6, 1.2)))
for i in range(P['ink']):
    a = rng.gauss(0, 0.8)
    spd = rng.uniform(0.035, 0.10) * S
    inks.append(dict(p=Vector((rng.uniform(-0.1, 0.25), rng.uniform(-0.15, 0.15))), v=Vector((math.cos(a) * spd, math.sin(a) * spd + 0.015)),
                     born=rng.randint(2, 5), life=rng.randint(7, NF - 5), s=rng.uniform(0.5, 1.2)))
for i in range(P['papers']):                   # a fan around the knockback, evenly spread so that they never pile up
    a = math.radians(-78 + 156 * (i + .5) / P['papers'] + rng.uniform(-9, 9))
    spd = (0.20, 0.125, 0.165)[i % 3] * rng.uniform(.92, 1.08) * (1 + .3 * math.cos(a))
    papers.append(dict(p=Vector((0.05, 0)), v=Vector((math.cos(a) * spd, math.sin(a) * spd + 0.02)), r=[rng.uniform(-.5, .5), rng.uniform(-.6, .6), a - math.pi / 2],
                       w=[rng.uniform(.10, .24) * rng.choice((-1, 1)), rng.uniform(.22, .42) * rng.choice((-1, 1)), rng.uniform(.05, .13) * rng.choice((-1, 1))],
                       s=(1.12, .82, .97)[i % 3], late=rng.uniform(0, NF * .16)))


def frame(t):
    for ob in sc.collection.objects:
        if ob.type == 'MESH': ob.hide_render = True
    if t <= 6:
        place(glow, s=S * (0.9 + 0.25 * eo(t / 3)), y=0.5)
        setp(glow, op=(1 - t / 7) * 0.32, cool=clamp01(t / 4))
    # core: the star, struck on contact, then hollowed and gone: shorter than Hakuen's, a palm is not a blade
    sz = [0.86, 0.98, 0.62, 0.40, 0.24]
    if t < len(sz):
        place(core, ang=[0.0, 0.0, 0.2, 0.2, -0.1][t], s=S * sz[t], y=-0.1)
        setp(core, op=1.0, inner=[-1, -1, 0.10, 0.17, 0.2][t], cool=clamp01((t - 2) / 3))
    # brush strokes: drawn in 2 frames, pushed along the knockback, cooling to red, then dry ink eaten from the tail
    for ob, echo, tilt, i in SW:
        tt = t - i
        if tt < 0: continue
        head = [0.5, 0.88, 1.01][min(tt, 2)]
        ero = -0.6 if tt < 3 else -0.6 + 2.2 * clamp01((tt - 3) / max(1, NF - 6 - i)) ** 1.2
        grow = S * (0.55 + 0.55 * eo(tt / 6))
        x = S * (0.02 + (0.42 + 0.20 * i) * eo(tt / 8))
        for o, e in ((ob, 0), (echo, 1)):
            place(o, pos=(x + .05 * e * S, 0), ang=tilt, s=grow, y=0.05 * i)
            setp(o, head=head, ero=ero + 0.15 * e, cool=clamp01((tt - 2 + e) / 4), ink=clamp01((tt - 6 + e) / 3), scroll=0.2 * tt)
    for ob, d in zip(STREAK, streaks):
        tt = t - d['d']
        if tt < 0 or tt > 3: continue
        L = S * d['L'] * (0.6 + 0.5 * eo(tt / 2))
        x = S * (d['x0'] + 0.25 + 0.45 * eo(tt / 3))
        place(ob, pos=(x, d['z'] * S), s=L, sy=S * (0.05 if d is streaks[0] else 0.04) * (1 - tt / 4), y=-0.2)
        setp(ob, col=d['col'] if tt < 2 else CRIM, k=7.0 if tt < 2 else 4.0, op=1 - tt / 4)
    for ob, d in zip(SPARK, sparks):
        age = t - d['born']
        if age < 0 or age >= d['life']: continue
        if age > 0:
            d['p'] += d['v']; d['v'] *= 0.82; d['v'].y -= 0.008
        f = age / d['life']
        ln = S * (0.05 + 1.4 * d['v'].length) * d['s']
        place(ob, pos=(d['p'].x, d['p'].y), ang=math.atan2(d['v'].y, d['v'].x), s=ln, sy=S * 0.028 * d['s'] * (1 - 0.5 * f), y=-0.3)
        setp(ob, col=d['col'], k=7.0 * (1 - f) + 2, op=1 - ei(f))
    for ob, d in zip(INK, inks):
        age = t - d['born']
        if age < 0 or age >= d['life']: continue
        if age > 0:
            d['p'] += d['v']; d['v'] *= 0.86; d['v'].y -= 0.004
        f = age / d['life']
        place(ob, pos=(d['p'].x, d['p'].y), ang=math.atan2(d['v'].y, d['v'].x), s=S * 0.20 * d['s'] * (1 - 0.6 * f),
              sy=S * 0.07 * d['s'] * (1 - f), y=0.3)
        setp(ob, col=(0, 0, 0), k=0.0, op=1.0)
    # talismans: thrown hard, stopped by the air, tumbling, then burnt from the foot up
    for ob, d in zip(PAPER, papers):
        if t < 1: continue
        d['p'] += d['v'] * S; d['v'] *= 0.82; d['v'].y -= 0.0028
        d['r'] = [r + w * (0.90 ** t + .25) for r, w in zip(d['r'], d['w'])]
        ob.hide_render = False
        ob.location = (d['p'].x, -0.45, d['p'].y)
        ob.rotation_euler = (d['r'][0], -d['r'][2], d['r'][1])
        ob.scale = (S * d['s'] * min(1, .55 + .25 * t),) * 3
        b0 = NF * .22 + d['late']
        setp(ob, burn=-0.25 + 2.0 * clamp01((t - b0) / (NF * .46)), lit=1.0 + 1.6 * clamp01(1 - (t - 1) / 3), ash=clamp01((t - b0 - 3) / 5) * .5)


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
AX, AY = W / 2 - x0, H / 2 - y0  # the hit point inside the cropped tile
W, H = x1 - x0, y1 - y0
cols = min(NF, 2048 // W)
rows = (NF + cols - 1) // cols
if rows * H > 2048: print('WARNING sheet taller than 2048', cols * W, rows * H, flush=True)
big = np.zeros((rows * H, cols * W, 4), np.float32)
for i, tl in enumerate(tiles):
    big[i // cols * H:(i // cols + 1) * H, i % cols * W:(i % cols + 1) * W] = tl
im = bpy.data.images.new('s', cols * W, rows * H, alpha=True)
im.pixels.foreach_set(big[::-1].astype(np.float32).ravel())
im.filepath_raw = SHEET; im.file_format = 'PNG'; im.save()
os.rmdir(OUT)
name = 'pfx_h02_hit' if VAR == 'light' else 'pfx_h02_hit_' + VAR
print('SHEETLINE fx', name, NF, W, H, AX, AY, 30, 0, 0, 0, 1, '# px per height', PXU, flush=True)
open(SHEET + '.line', 'w').write(f'fx {name} {NF} {W} {H} {AX:.1f} {AY:.1f} 30 0 0 0 1 {PXU}\n')
