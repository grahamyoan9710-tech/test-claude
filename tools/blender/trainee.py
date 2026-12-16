# Clash Horizon - the launch trail's ribbon, Blender (yoyo, 8 Dec: "a beautiful trail behind launched fighters, like
# Brawlhalla or Smash, unique to Clash Horizon"). One brush stroke seen flat: the head (left, where the fighter is) is a
# full, bright stroke with a white-hot core line; along it the body breaks into streaks, a dark ink rim frays, and the tail
# (right) splits into a few dry bristles. 6 boil frames at 15 fps, looped: the streaks crawl so the ribbon never sits still.
# No bloom (owner, 10/11: the trail was too bright). The game stretches it along the fighter's last 18 positions (u = age)
# and tints it in the fighter's colour. Frames 512x128, head at x=0, the stroke's axis at y=64.
# Row 0 is the whole stroke (drawn tinted), row 1 only its core line (the game adds it in white: the white-hot value).
# Usage: blender -b -P trainee.py -- <out_dir> [samples]   -> out_dir/fNN.png, cNN.png and out_dir/sheet.png
import bpy, sys, os, math, random
import numpy as np

argv = sys.argv[sys.argv.index("--") + 1:]
OUT = argv[0]
SAMPLES = int(argv[1]) if len(argv) > 1 else 16
W, H, N = 512, 128, 6
rnd = random.Random(5)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.device = 'CPU'
sc.cycles.samples = SAMPLES
sc.cycles.use_denoising = False
sc.cycles.max_bounces = 0
sc.cycles.transparent_max_bounces = 64
sc.render.film_transparent = True
sc.render.resolution_x, sc.render.resolution_y, sc.render.resolution_percentage = W, H, 100
sc.view_settings.view_transform = 'Standard'
sc.render.image_settings.file_format = 'OPEN_EXR'
sc.render.image_settings.color_mode = 'RGBA'
sc.render.image_settings.color_depth = '32'
sc.world = bpy.data.worlds.new("Noir")
sc.world.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.0
cam = bpy.data.cameras.new("Camera")
cam.type = 'ORTHO'
cam.sensor_fit = 'HORIZONTAL'
cam.ortho_scale = W / 100
co = bpy.data.objects.new("Camera", cam)
sc.collection.objects.link(co)
co.location = (W / 200, -20, 0)
co.rotation_euler = (math.pi / 2, 0, 0)
sc.camera = co
LEN = W / 100  # the stroke runs from x=0 (head) to x=LEN (tail)


def nodes(name):
    m = bpy.data.materials.new(name)
    nt = m.node_tree
    for n in list(nt.nodes):
        nt.nodes.remove(n)
    return m, nt


def link(nt, a, b):
    nt.links.new(a, b)


def mathn(nt, op, a, b=0.0):
    n = nt.nodes.new('ShaderNodeMath')
    n.operation = op
    for i, v in enumerate((a, b)):
        if isinstance(v, (int, float)):
            n.inputs[i].default_value = v
        else:
            link(nt, v, n.inputs[i])
    return n.outputs[0]


def ramp(nt, x, a, b):
    n = nt.nodes.new('ShaderNodeMapRange')
    n.interpolation_type = 'SMOOTHSTEP'
    link(nt, x, n.inputs['Value'])
    for k, v in (('From Min', a), ('From Max', b)):
        if isinstance(v, (int, float)):
            n.inputs[k].default_value = v
        else:
            link(nt, v, n.inputs[k])
    return n.outputs['Result']


def stroke_mat(name, grey, strength, across_pow, sa, sv, wear, ink=False):
    """Streaks along the stroke (u across, v along): solid at the head, worn into streaks toward the tail ('wear')."""
    m, nt = nodes(name)
    tc = nt.nodes.new('ShaderNodeTexCoord')
    sp = nt.nodes.new('ShaderNodeSeparateXYZ')
    link(nt, tc.outputs['UV'], sp.inputs[0])
    u, v = sp.outputs['X'], sp.outputs['Y']
    seed = nt.nodes.new('ShaderNodeValue')
    seed.name = 'seed'
    c = nt.nodes.new('ShaderNodeCombineXYZ')
    link(nt, mathn(nt, 'MULTIPLY', u, sa), c.inputs[0])
    link(nt, mathn(nt, 'MULTIPLY', v, sv), c.inputs[1])
    link(nt, seed.outputs[0], c.inputs[2])
    nz = nt.nodes.new('ShaderNodeTexNoise')
    nz.inputs['Scale'].default_value = 1.0
    nz.inputs['Detail'].default_value = 4.0
    nz.inputs['Roughness'].default_value = 0.6
    nz.inputs['Distortion'].default_value = 0.3
    link(nt, c.outputs[0], nz.inputs['Vector'])
    edge = mathn(nt, 'POWER', mathn(nt, 'ABSOLUTE', mathn(nt, 'SUBTRACT', mathn(nt, 'MULTIPLY', u, 2.0), 1.0)), 2.5)
    thr = mathn(nt, 'ADD', mathn(nt, 'ADD', mathn(nt, 'MULTIPLY', mathn(nt, 'POWER', v, 1.3), wear), mathn(nt, 'MULTIPLY', edge, 0.4)), 0.2)  # worn toward the tail and the edges
    st = ramp(nt, nz.outputs['Fac'], thr, mathn(nt, 'ADD', thr, 0.12))
    ac = mathn(nt, 'POWER', mathn(nt, 'SUBTRACT', 1.0, mathn(nt, 'ABSOLUTE', mathn(nt, 'SUBTRACT', mathn(nt, 'MULTIPLY', u, 2.0), 1.0))), across_pow)
    val = mathn(nt, 'MULTIPLY', st, ac)
    e = nt.nodes.new('ShaderNodeEmission')
    e.inputs['Color'].default_value = (grey, grey, grey, 1)
    t = nt.nodes.new('ShaderNodeBsdfTransparent')
    o = nt.nodes.new('ShaderNodeOutputMaterial')
    if ink:  # alpha-blended dark rim: it covers, it does not shine
        e.inputs['Strength'].default_value = 1.0
        mx = nt.nodes.new('ShaderNodeMixShader')
        link(nt, mathn(nt, 'MINIMUM', mathn(nt, 'MULTIPLY', val, strength), 1.0), mx.inputs['Fac'])
        link(nt, t.outputs[0], mx.inputs[1])
        link(nt, e.outputs[0], mx.inputs[2])
        link(nt, mx.outputs[0], o.inputs['Surface'])
    else:
        link(nt, mathn(nt, 'MULTIPLY', val, strength), e.inputs['Strength'])
        a = nt.nodes.new('ShaderNodeAddShader')
        link(nt, e.outputs[0], a.inputs[0])
        link(nt, t.outputs[0], a.inputs[1])
        link(nt, a.outputs[0], o.inputs['Surface'])
    return m, seed


def ribbon(name, hw, mat, y, bend=0.0, n=64):
    """A flat strip along +x, half-width hw(t); u across, v along (0 at the head)."""
    verts, uvs, faces = [], [], []
    for i in range(n + 1):
        t = i / n
        w, off = hw(t), bend * math.sin(math.pi * t) * t
        for s in (-1, 1):
            verts.append((t * LEN, y, off + s * w))
            uvs.append(((s + 1) / 2, t))
    for i in range(n):
        faces.append((2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2))
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    uvl = me.uv_layers.new(name="UV")
    for lp in me.loops:
        uvl.data[lp.index].uv = uvs[lp.vertex_index]
    me.materials.append(mat)
    ob = bpy.data.objects.new(name, me)
    sc.collection.objects.link(ob)
    return ob


def head(t, w0, p):
    """Full at the head (a rounded start over the first 4%), tapering to a point at the tail."""
    return w0 * min(1.0, math.sqrt(t / 0.04) if t < 0.04 else 1.0) * (1 - t) ** p


seeds = []
m, s = stroke_mat("Encre", 0.035, 1.3, 0.35, 5.0, 2.2, 0.55, ink=True); seeds.append(s)
ribbon("Encre", lambda t: head(t, 0.58, 0.75), m, 0.0)
m, s = stroke_mat("Corps", 1.0, 0.75, 0.8, 7.0, 2.6, 0.62); seeds.append(s)
ribbon("Corps", lambda t: head(t, 0.44, 0.9), m, -0.1)
m, s = stroke_mat("Coeur", 1.0, 2.2, 2.0, 3.0, 1.6, 0.5); seeds.append(s)
ribbon("Coeur", lambda t: head(t, 0.12, 1.4), m, -0.2)
for i in range(5):  # the dry bristles of the split tail, each a thin worn strand of its own
    m, s = stroke_mat("Soie%d" % i, 1.0, 1.1, 1.2, 2.0, 3.0, 0.35); seeds.append(s)
    off = (i - 2) * 0.13 + rnd.uniform(-0.04, 0.04)
    ob = ribbon("Soie%d" % i, lambda t, off=off: 0.03 * (1 - t) ** 0.5 * min(1.0, t / 0.3), m, -0.15, bend=rnd.uniform(-0.25, 0.25))
    ob.location.z = off
    ob.location.x = LEN * 0.18
    ob.scale.x = rnd.uniform(0.7, 0.82)


def to_png(exr):
    im = bpy.data.images.load(exr)
    px = np.array(im.pixels[:], dtype=np.float64).reshape(H, W, 4)[::-1]
    bpy.data.images.remove(im)
    P, a = np.clip(px[..., :3], 0, 1), np.clip(px[..., 3], 0, 1)
    S = np.where(P <= 0.0031308, 12.92 * P, 1.055 * np.power(P, 1 / 2.4) - 0.055)
    al = np.maximum(a, np.minimum(1.0, S.max(axis=2) * 1.6))  # no bloom; dim light keeps alpha so the tint shows
    C = np.where(al[..., None] > 1e-4, S / np.maximum(al[..., None], 1e-4), 0)
    return np.dstack([np.clip(C, 0, 1), al])


def save_png(arr, path):
    h, w = arr.shape[:2]
    im = bpy.data.images.new(os.path.basename(path), w, h, alpha=True)
    im.alpha_mode = 'STRAIGHT'
    im.pixels.foreach_set(arr[::-1].astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = 'PNG'
    im.save()
    bpy.data.images.remove(im)


os.makedirs(OUT, exist_ok=True)
sheet = np.zeros((2 * H, W * N, 4))
for f in range(N):
    for k, sd in enumerate(seeds):  # each boil frame: the streaks crawl a little (a slow walk through the noise)
        sd.outputs[0].default_value = 0.35 * f + 3.1 * k
    for row, tag in ((0, "f"), (1, "c")):
        for ob in sc.collection.objects:
            ob.hide_render = row == 1 and ob.type == 'MESH' and ob.name != "Coeur"
        exr = os.path.join(OUT, "%s%02d.exr" % (tag, f))
        sc.render.filepath = exr
        bpy.ops.render.render(write_still=True)
        a = to_png(exr)
        os.remove(exr)
        save_png(a, os.path.join(OUT, "%s%02d.png" % (tag, f)))
        sheet[row * H:(row + 1) * H, f * W:(f + 1) * W] = a
    print("IMAGE", f, flush=True)
save_png(sheet, os.path.join(OUT, "sheet.png"))
print("FIN", OUT)
