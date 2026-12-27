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
W = int(os.environ.get("VOX_W", 960))
H, TILT, LENS = W * 9 // 16, math.radians(7.0), 35.0
SKY = dict(top="#26124c", mid="#452374", horizon="#9a68c0", below="#2a0e3c", fog="#8a5cb8", fogk=140, d0=30,
           sun=[0.68, -0.035, 0.095, "#efdcfc"], name="lunaire")  # moon: x, y above the horizon, radius (fractions of W)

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


PALLIN = np.array([lin(h) + (1.0,) for h, _ in voxset.PAL], np.float32)
GLOW = np.array([g for _, g in voxset.PAL], np.float32)
m = bpy.data.materials.new("blocks")
m.use_nodes = True
nt = m.node_tree
bsdf = nt.nodes["Principled BSDF"]
bsdf.inputs["Roughness"].default_value = 1.0
bsdf.inputs["Specular IOR Level"].default_value = 0.0   # no sheen: grazing floors went grey
ca, ga, mul = nt.nodes.new("ShaderNodeAttribute"), nt.nodes.new("ShaderNodeAttribute"), nt.nodes.new("ShaderNodeMath")
ca.attribute_name, ga.attribute_name, mul.operation = "col", "glow", "MULTIPLY"
mul.inputs[1].default_value = 3.0
nt.links.new(ca.outputs["Color"], bsdf.inputs["Base Color"])
nt.links.new(ca.outputs["Color"], bsdf.inputs["Emission Color"])
nt.links.new(ga.outputs["Fac"], mul.inputs[0])
nt.links.new(mul.outputs["Value"], bsdf.inputs["Emission Strength"])

# face: normal, right, up (right x up = normal, so the quad is counter-clockwise from outside)
FACES = [((1, 0, 0), (0, 1, 0), (0, 0, 1)), ((-1, 0, 0), (0, -1, 0), (0, 0, 1)), ((0, 1, 0), (-1, 0, 0), (0, 0, 1)),
         ((0, -1, 0), (1, 0, 0), (0, 0, 1)), ((0, 0, 1), (1, 0, 0), (0, 1, 0)), ((0, 0, -1), (-1, 0, 0), (0, 1, 0))]


def mesh(name, grp, index):
    """One quad per exposed block face, coloured per face from the palette (what Unity will do too)."""
    c, b, lo = grp["c"], grp["b"], np.array(grp["lo"])
    solid = c > 0
    verts, cols = [], []
    for n, r, u in FACES:
        ax = [i for i in range(3) if n[i]][0]
        here, there = [slice(None)] * 3, [slice(None)] * 3
        here[ax], there[ax] = (slice(0, -1), slice(1, None)) if n[ax] > 0 else (slice(1, None), slice(0, -1))
        open_ = solid.copy()
        open_[tuple(here)] &= ~solid[tuple(there)]
        idx = np.argwhere(open_)
        cen = lo + (idx + 0.5 + 0.5 * np.array(n)) * b
        R, U = np.array(r) * b / 2, np.array(u) * b / 2
        verts.append(np.stack([cen - R - U, cen + R - U, cen + R + U, cen - R + U], 1).reshape(-1, 3))
        cols.append(c[open_])
    V, C = np.concatenate(verts).astype(np.float32), np.concatenate(cols)
    F = len(C)
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(V))
    me.vertices.foreach_set("co", V.ravel())
    me.loops.add(4 * F)
    me.loops.foreach_set("vertex_index", np.arange(4 * F, dtype=np.int32))
    me.polygons.add(F)
    me.polygons.foreach_set("loop_start", np.arange(0, 4 * F, 4, dtype=np.int32))
    me.update(calc_edges=True)
    me.attributes.new("col", "FLOAT_COLOR", "FACE").data.foreach_set("color", PALLIN[C].ravel())
    me.attributes.new("glow", "FLOAT", "FACE").data.foreach_set("value", GLOW[C])
    me.materials.append(m)
    o = bpy.data.objects.new(name, me)
    scn.collection.objects.link(o)
    o.pass_index = index
    return F


groups = voxset.build_lunaire()
for idx, (gname, grp) in enumerate(groups.items(), 1):
    print(gname, mesh(gname, grp, idx), "faces", flush=True)

w = bpy.data.worlds.new("w")
w.use_nodes = True
w.node_tree.nodes["Background"].inputs["Color"].default_value = lin("#4a2a78") + (1,)
w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6
scn.world = w
for d, c, e in (((-0.35, -0.55, -0.75), "#f0dcff", 5.0), ((0.4, 0.7, -0.45), "#9a70d8", 2.0),
                ((0.1, 0.3, 0.95), "#c070d0", 2.0)):  # moon key, cool fill, bounce from the clouds below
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
