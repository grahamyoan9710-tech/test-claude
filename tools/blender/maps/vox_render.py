# Preview renders of a voxel map set (voxset.py) in Blender: the same blocks Unity will mesh, seen by the fight camera.
# Run: python3 vox_render.py -- <out_dir> <samples> <cx,dist> [<cx,dist> ...]   (one EXR + JSON per camera)
import bpy, math, os, sys, json
import numpy as np
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import voxset

args = sys.argv[sys.argv.index("--") + 1:]
OUT, SAMPLES, CAMS = args[0], int(args[1]), [tuple(map(float, a.split(","))) for a in args[2:]] or [(0.0, 16.5)]
W, H, TILT, LENS = 960, 540, math.radians(10.0), 35.0
SKY = dict(top="#160e32", mid="#4a2470", horizon="#b46ac4", below="#6a3a8e", fog="#8e5ab0", fogk=90, d0=24,
           sun=[0.7, -70, 44, "#f2e6ff"], name="lunaire")

bpy.ops.wm.read_factory_settings(use_empty=True)
scn = bpy.context.scene


def lin(h):
    c = [int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)]
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def image(name, arr):
    h, w, _ = arr.shape
    im = bpy.data.images.new(name, w, h, alpha=True)
    px = np.concatenate([arr[::-1], np.ones((h, w, 1))], -1).astype(np.float32)
    im.pixels.foreach_set(px.ravel())
    im.pack()
    return im


col, glow = voxset.atlas()
ATL, GLW = image("atlas", col), image("glow", glow)
N = len(voxset.NAMES)
m = bpy.data.materials.new("blocks")
m.use_nodes = True
nt = m.node_tree
bsdf = nt.nodes["Principled BSDF"]
bsdf.inputs["Roughness"].default_value = 0.85
bsdf.inputs["Specular IOR Level"].default_value = 0.2
for img, sock in ((ATL, "Base Color"), (GLW, "Emission Color")):
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image, t.interpolation = img, "Closest"
    nt.links.new(t.outputs["Color"], bsdf.inputs[sock])
bsdf.inputs["Emission Strength"].default_value = 3.0

# face: normal, right, up (right = -normal x up, so the quad is counter-clockwise from outside), atlas column
FACES = [((1, 0, 0), (0, 1, 0), (0, 0, 1), 1), ((-1, 0, 0), (0, -1, 0), (0, 0, 1), 1),
         ((0, 1, 0), (-1, 0, 0), (0, 0, 1), 1), ((0, -1, 0), (1, 0, 0), (0, 0, 1), 1),
         ((0, 0, 1), (1, 0, 0), (0, 1, 0), 0), ((0, 0, -1), (-1, 0, 0), (0, 1, 0), 2)]


def mesh(name, grp, index):
    b, cells = grp["b"], grp["cells"]
    verts, faces, uvs = [], [], []
    for (i, j, k), t in cells.items():
        row = voxset.NAMES.index(t)
        v0, v1 = 1 - (row * 16 + 15.5) / (16 * N), 1 - (row * 16 + 0.5) / (16 * N)
        for n, r, u, colm in FACES:
            if (i + n[0], j + n[1], k + n[2]) in cells:
                continue
            c = Vector(((i + 0.5 + n[0] * 0.5) * b, (j + 0.5 + n[1] * 0.5) * b, (k + 0.5 + n[2] * 0.5) * b))
            R, U = Vector(r) * b / 2, Vector(u) * b / 2
            s = len(verts)
            verts += [c - R - U, c + R - U, c + R + U, c - R + U]
            faces.append((s, s + 1, s + 2, s + 3))
            u0, u1 = (colm * 16 + 0.5) / 48, (colm * 16 + 15.5) / 48
            uvs += [(u0, v0), (u1, v0), (u1, v1), (u0, v1)]
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    uv = me.uv_layers.new()
    uv.data.foreach_set("uv", np.array(uvs, np.float32).ravel())
    me.materials.append(m)
    o = bpy.data.objects.new(name, me)
    scn.collection.objects.link(o)
    o.pass_index = index
    return len(faces)


groups = voxset.build_lunaire()
for idx, (gname, grp) in enumerate(groups.items(), 1):
    print(gname, mesh(gname, grp, idx), "faces")

w = bpy.data.worlds.new("w")
w.use_nodes = True
w.node_tree.nodes["Background"].inputs["Color"].default_value = lin("#7a4aa8") + (1,)
w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.55
scn.world = w
for d, c, e in (((-0.45, 0.65, -0.6), "#efe4ff", 2.6), ((-0.5, -0.6, -0.55), "#c49aff", 2.2)):
    ld = bpy.data.lights.new("sun", "SUN")
    ld.energy, ld.color, ld.angle = e, lin(c), math.radians(3)
    o = bpy.data.objects.new("sun", ld)
    scn.collection.objects.link(o)
    o.rotation_euler = Vector(d).normalized().to_track_quat("-Z", "Y").to_euler()

cd = bpy.data.cameras.new("cam")
cd.lens, cd.sensor_width, cd.sensor_fit, cd.clip_end = LENS, 36, "HORIZONTAL", 2000
cam = bpy.data.objects.new("cam", cd)
scn.collection.objects.link(cam)
scn.camera = cam
cam.rotation_euler = (math.pi / 2 - TILT, 0, 0)

scn.render.engine = "CYCLES"
scn.cycles.device = "CPU"
scn.cycles.samples = SAMPLES
scn.cycles.use_denoising = True
scn.cycles.max_bounces = 4
scn.cycles.pixel_filter_type = "BOX"
scn.cycles.filter_width = 1.0
scn.render.resolution_x, scn.render.resolution_y, scn.render.resolution_percentage = W, H, 100
scn.render.film_transparent = True
scn.view_settings.view_transform = "Standard"
vl = scn.view_layers[0]
for p in ("use_pass_z", "use_pass_object_index", "use_pass_diffuse_color", "use_pass_normal"):
    setattr(vl, p, True)
im = scn.render.image_settings
try:
    im.media_type = "MULTI_LAYER_IMAGE"
except Exception:
    pass
im.file_format = "OPEN_EXR_MULTILAYER" if "OPEN_EXR_MULTILAYER" in [i.identifier for i in im.bl_rna.properties["file_format"].enum_items] else "OPEN_EXR"
im.color_depth = "32"
os.makedirs(OUT, exist_ok=True)


def px(p):
    v = world_to_camera_view(scn, cam, Vector(p))
    return [v.x * W, (1 - v.y) * H]


for n, (cx, dist) in enumerate(CAMS):
    d = Vector((0, math.cos(TILT), -math.sin(TILT)))
    cam.location = Vector((cx, 0, 1.5)) - d * dist
    bpy.context.view_layer.update()
    tag = "lunaire_%02d" % n
    meta = dict(SKY, horizon_y=px(cam.location + Vector((0, 1000, 0)))[1],
                fighters=[{"foot": px((x, 0, 0)), "head": px((x, 0, 1.56))} for x in (-2.0, 2.0)])
    json.dump(meta, open(os.path.join(OUT, tag + ".json"), "w"))
    scn.render.filepath = os.path.join(OUT, tag + ".exr")
    bpy.ops.render.render(write_still=True)
    print("rendered", tag)
