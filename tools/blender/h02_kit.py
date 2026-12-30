# Clash Horizon - what all of Fuyuri's effects are made with: cel-banded materials, hand-cut meshes, paper talismans, baked
# bloom and the sheet writer. Used by h02_vfx.py (hits, trails) and h02_spirits.py (marks, seals). Colours: change them in
# this module before making a material (h02_spirits.py turns them jade).
import math, os, random
import bpy
import numpy as np

PXU = 150      # sheet px per fighter height; the game scales by height / PXU
WHITE = (1.0, 1.0, 1.0)
CRIM = (1.0, 0.07, 0.03)
PINK = (1.0, 0.72, 0.42)  # warm cream: the paper lit from behind
DEEP = (0.24, 0.005, 0.01)
PLUM = (0.012, 0.0, 0.012)  # the inside of a cut, once the white has burnt out
VIOLET = (0.11, 0.008, 0.36)   # the inlay of her blade
STREAK = (1.0, 0.62, 0.40)
EMBER = (1.0, 0.62, 0.22)
sc = None


def stage(w, h, ox=0, oz=0):
    """An empty scene seen from the front, w x h px, with the origin of the effect at (ox, oz) heights from the middle."""
    global sc
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'
    sc.cycles.samples = int(os.environ.get('SPP', 24))  # SPP=8 for a quick look
    sc.cycles.use_denoising = False
    sc.cycles.max_bounces = 0
    sc.cycles.transparent_max_bounces = 64
    sc.render.filter_size = 1.0
    sc.render.film_transparent = True
    sc.render.resolution_x, sc.render.resolution_y = w, h
    sc.render.image_settings.file_format = 'OPEN_EXR'
    sc.view_settings.view_transform = 'Standard'
    sc.world = bpy.data.worlds.new('w')
    cam = bpy.data.objects.new('cam', bpy.data.cameras.new('cam'))
    cam.data.type = 'ORTHO'
    cam.data.ortho_scale = w / PXU
    cam.location = (-ox, -10, -oz)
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
    return g.mixc(g.op('GREATER_THAN', a, 0.665), col, STREAK)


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


def sliver(name, back=0.25):
    """A diamond spindle along +x (tip at x=1, tail at x=-back): sparks, streaks, ink."""
    vs = [(-back, 0, 0), (0, 0, 0.5), (1, 0, 0), (0, 0, -0.5)]
    return mk(name, vs, [(0, 1, 2, 3)], None, flat_mat(name))


def wisp(name, phase, seed, stops):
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
    return mk(name, vs, fs, uvs, cel_mat(name, stops, seed))


def arc(name, r, a0, a1, w, seed):
    """A brush stroke round the origin, from a0 to a1: thin at both ends, its hot edge outside."""
    vs, uvs, fs, n = [], [], [], 40
    for i in range(n + 1):
        u = i / n
        a, hw = a0 + (a1 - a0) * u, w * math.sin(math.pi * min(1, .04 + u * .96)) ** .8
        for rr, v in ((r - hw, 0.0), (r, 1.0)): vs.append((rr * math.cos(a), 0, rr * math.sin(a))); uvs.append((u, v))
        if i: k = 2 * (i - 1); fs.append((k, k + 2, k + 3, k + 1))
    return mk(name, vs, fs, uvs, ribbon_mat(name, seed))


def paper_picture(ink=(.80, .012, .012), res=1, light=None):
    """A paper talisman: cream, a border, brush marks (invented, no real writing). 48 x 112, times res. light: its colour once lit."""
    w, h = 48, 112
    y, x = np.mgrid[:h * res, :w * res].astype(np.float32) / res
    r = np.random.default_rng(4)
    red = np.zeros(x.shape, bool)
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
    a = np.ones((*x.shape, 4), np.float32)
    a[..., :3] = (1.0, .86, .62)
    a[(y > h * .55) & ~red, :3] = (.96, .74, .48)      # one cel shade across the lower half
    if light: a[..., :3] *= light
    a[red, :3] = ink
    im = bpy.data.images.new('paper', w * res, h * res, alpha=True)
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
    col = g.mixc(rim, col, CRIM); col = g.mixc(hot, col, EMBER)
    k = g.op('ADD', lit, g.op('ADD', g.op('MULTIPLY', rim, 1.6), g.op('MULTIPLY', hot, 2.4)))
    return mk(name, vs, fs, uvs, g.out(col, k, g.op('GREATER_THAN', e, 0.0)))


def place(ob, pos=(0, 0), ang=0.0, s=1.0, sy=None, tilt=None, y=0.0):
    ob.hide_render = False
    ob.location = (pos[0], y, pos[1])
    ob.rotation_euler = tilt if tilt else (0, -ang, 0)  # ang: radians, counter-clockwise on screen
    ob.scale = (s, 1, s if sy is None else sy)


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


def write_sheet(var, sheet, nf, frame, w, h, ox=0, oz=0):
    """Renders frame(0) .. frame(nf - 1), crops them to what is used and writes the sheet with its .line."""
    out = os.path.splitext(sheet)[0] + '_tmp'
    os.makedirs(out, exist_ok=True)
    tiles = []
    for t in range(nf):
        frame(t)
        exr = os.path.join(out, f'r{t:02d}.exr')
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
    x0, x1 = max(0, xs.min() - 6), min(w, xs.max() + 7)
    y0, y1 = max(0, ys.min() - 6), min(h, ys.max() + 7)
    x0 -= (x1 - x0) % 2 and x0 > 0; y0 -= (y1 - y0) % 2 and y0 > 0  # even sizes
    x1 += (x1 - x0) % 2; y1 += (y1 - y0) % 2
    tiles = [tl[y0:y1, x0:x1] for tl in tiles]
    AX, AY = w / 2 + ox * PXU - x0, h / 2 - oz * PXU - y0  # the origin inside the cropped tile
    w, h = x1 - x0, y1 - y0
    cols = min(nf, 4096 // w)
    rows = (nf + cols - 1) // cols
    if rows * h > 4096: print('WARNING sheet taller than 4096', cols * w, rows * h, flush=True)
    big = np.zeros((rows * h, cols * w, 4), np.float32)
    for i, tl in enumerate(tiles):
        big[i // cols * h:(i // cols + 1) * h, i % cols * w:(i % cols + 1) * w] = tl
    im = bpy.data.images.new('s', cols * w, rows * h, alpha=True)
    im.pixels.foreach_set(big[::-1].astype(np.float32).ravel())
    im.filepath_raw = sheet; im.file_format = 'PNG'; im.save()
    os.rmdir(out)
    name = 'pfx_h02_' + var
    print('SHEETLINE fx', name, nf, w, h, AX, AY, 30, 0, 0, 0, 1, '# px per height', PXU, flush=True)
    open(sheet + '.line', 'w').write(f'fx {name} {nf} {w} {h} {AX:.1f} {AY:.1f} 30 0 0 0 1 {PXU}\n')
