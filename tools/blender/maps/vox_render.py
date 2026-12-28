# Preview renders of a voxel map set (voxset.py) in Blender: the same blocks Unity will mesh, seen by the fight camera.
# Run: python3 vox_render.py -- <out_dir> <samples> <cx,dist> [<cx,dist> ...]   (one EXR + JSON per camera)
import bpy, math, os, sys, json
import numpy as np
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import voxset

args = sys.argv[sys.argv.index("--") + 1:]
OUT, SAMPLES, CAMS = args[0], int(args[1]), [tuple(map(float, a.split(","))) for a in args[2:]] or [(0.0, 18.0)]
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


col_img, glow_img = voxset.atlas()
ATL, GLW = image("atlas", col_img), image("glow", glow_img)
AH, AW = col_img.shape[:2]
m = bpy.data.materials.new("blocks")
m.use_nodes = True
nt = m.node_tree
bsdf = nt.nodes["Principled BSDF"]
bsdf.inputs["Roughness"].default_value = 1.0
bsdf.inputs["Specular IOR Level"].default_value = 0.0   # no sheen: grazing floors went grey
for img, sock in ((ATL, "Base Color"), (GLW, "Emission Color")):
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image, t.interpolation = img, "Closest"
    nt.links.new(t.outputs["Color"], bsdf.inputs[sock])
bsdf.inputs["Emission Strength"].default_value = 3.0

# face: normal, right, up (right x up = normal, so the quad is counter-clockwise from outside), atlas face (top/side/bottom)
FACES = [((1, 0, 0), (0, 1, 0), (0, 0, 1), 1), ((-1, 0, 0), (0, -1, 0), (0, 0, 1), 1), ((0, 1, 0), (-1, 0, 0), (0, 0, 1), 1),
         ((0, -1, 0), (1, 0, 0), (0, 0, 1), 1), ((0, 0, 1), (1, 0, 0), (0, 1, 0), 0), ((0, 0, -1), (-1, 0, 0), (0, 1, 0), 2)]


def mesh(name, grp, index):
    """One textured quad per exposed block face: atlas row = material, column = variant x face (what Unity will do)."""
    c, b, lo = grp["c"], grp["b"], np.array(grp["lo"])
    gi = np.round(lo / b).astype(np.int64)  # global block index offset: variants line up across groups of one size
    solid = c > 0
    verts, uvs = [], []
    for n, r, u, face in FACES:
        ax = [i for i in range(3) if n[i]][0]
        here, there = [slice(None)] * 3, [slice(None)] * 3
        here[ax], there[ax] = (slice(0, -1), slice(1, None)) if n[ax] > 0 else (slice(1, None), slice(0, -1))
        open_ = solid.copy()
        open_[tuple(here)] &= ~solid[tuple(there)]
        idx = np.argwhere(open_)
        cen = lo + (idx + 0.5 + 0.5 * np.array(n)) * b
        R, U = np.array(r) * b / 2, np.array(u) * b / 2
        verts.append(np.stack([cen - R - U, cen + R - U, cen + R + U, cen - R + U], 1).reshape(-1, 3))
        mat = c[open_].astype(np.float64)
        var = voxset.variant(idx[:, 0] + gi[0], idx[:, 1] + gi[1], idx[:, 2] + gi[2])
        e = 0.02  # stay inside the tile
        u0 = ((var * 3 + face) * voxset.TEX + e) / AW
        u1 = ((var * 3 + face + 1) * voxset.TEX - e) / AW
        v1 = 1 - (mat * voxset.TEX + e) / AH
        v0 = 1 - ((mat + 1) * voxset.TEX - e) / AH
        uvs.append(np.stack([np.stack([u0, v0], 1), np.stack([u1, v0], 1), np.stack([u1, v1], 1), np.stack([u0, v1], 1)], 1).reshape(-1, 2))
    V, UV = np.concatenate(verts).astype(np.float32), np.concatenate(uvs).astype(np.float32)
    F = len(V) // 4
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(V))
    me.vertices.foreach_set("co", V.ravel())
    me.loops.add(4 * F)
    me.loops.foreach_set("vertex_index", np.arange(4 * F, dtype=np.int32))
    me.polygons.add(F)
    me.polygons.foreach_set("loop_start", np.arange(0, 4 * F, 4, dtype=np.int32))
    me.update(calc_edges=True)
    me.uv_layers.new().data.foreach_set("uv", UV.ravel())
    me.materials.append(m)
    o = bpy.data.objects.new(name, me)
    scn.collection.objects.link(o)
    o.pass_index = index
    return F


groups = voxset.build_lunaire()
for (p, c, watts) in groups.pop("lights"):  # lanterns: warm pools of light, Minecraft Dungeons style
    ld = bpy.data.lights.new("lamp", "POINT")
    ld.energy, ld.color, ld.shadow_soft_size = watts, lin(c), 0.08
    o = bpy.data.objects.new("lamp", ld)
    scn.collection.objects.link(o)
    o.location = p
for idx, (gname, grp) in enumerate(groups.items(), 1):
    print(gname, mesh(gname, grp, idx), "faces", flush=True)

w = bpy.data.worlds.new("w")
w.use_nodes = True
w.node_tree.nodes["Background"].inputs["Color"].default_value = lin("#4a2a78") + (1,)
w.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
scn.world = w
for d, c, e in (((-0.45, 0.35, -0.82), "#ece0ff", 4.0), ((-0.3, -0.75, -0.55), "#c8a0ff", 2.5),
                ((0.1, 0.3, 0.95), "#c070d0", 1.5)):  # key from the front right, moon rim from behind, bounce from below  # moon key, cool fill, bounce from the clouds below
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
scn.cycles.filter_width = 0.01  # point sampling: one texel per pixel, no smooth AA (pixel-art look)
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
                fighters=[{"foot": px((x, 0, z)), "head": px((x, 0, z + 1.56))} for x, z in ((-2.85, 1.7), (2.2, 0.0))])
    json.dump(meta, open(os.path.join(OUT, tag + ".json"), "w"))
    scn.render.filepath = os.path.join(OUT, tag + ".exr")
    bpy.ops.render.render(write_still=True)
    print("rendered", tag)
