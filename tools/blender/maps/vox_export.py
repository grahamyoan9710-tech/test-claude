# Exports a voxel map set (voxset.py) for Unity: cube meshes with baked light and colours, the cloud layers as pictures
# and the camera/look constants. Lighting is baked here (sky, moon suns with one cast shadow, lanterns, corner shade), so
# the game only adds the cube edge highlight, glow, tone and fog (VoxelSet.shader). The cloud layers and previews are
# drawn by vox_view.js (the same shading in WebGL, headless Chromium); the sky picture is painted here.
# Run: python3 -I vox_export.py <map> <work_dir> <unity_dir> <sky_png>   (map: lunaire, or X for the set in vox_X.py)
import sys, os, json, math, struct, gzip, subprocess, importlib
import numpy as np
from PIL import Image
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import voxset

DIST, TILT, LENS, OVER = 19.5, math.radians(7.0), 35.0, 2.0   # the reference camera, cloud overscan
D, H_EYE = DIST * math.cos(TILT), DIST * math.sin(TILT)
GI = 1.6   # the sky light also stands in for bounces
# Per map: world = sky light (colour, strength); suns = (travel direction, colour, strength, casts a shadow); look = the
# game's tone and fog (meta.json); sky = the painted sky: gradient, stars, moon (x, y above the horizon and radius in
# picture widths), aurora ribbons, a glow low on the horizon.
MAPS = {
    "lunaire": dict(world=("#4a2a78", 0.9),
                    suns=(((-0.45, 0.35, -0.82), "#ece0ff", 4.0, True), ((-0.3, -0.75, -0.55), "#a8b0ff", 2.5, False),
                          ((0.1, 0.3, 0.95), "#d070c8", 1.5, False)),
                    look={"expo": 1.25, "fogk": 140.0, "d0": 30.0, "fog": "#8a6ad0", "edge": 0.32},
                    sky={"top": "#0c1248", "mid": "#33207a", "horizon": "#b070c0", "below": "#241052", "stars": 420,
                         "moon": ((0.68, 0.035, 0.095), "#f4e4ff", "#c8a0ff")}),
    "givre": dict(world=("#3a4cb4", 0.9),   # deep blue shade against a warm low sun: winter dusk
                  suns=(((0.75, 0.45, -0.5), "#ffc092", 3.8, True), ((-0.3, -0.6, -0.75), "#8aa4ff", 2.4, False),
                        ((0.1, 0.3, 0.95), "#b0bcff", 1.0, False)),
                  look={"expo": 1.2, "fogk": 160.0, "d0": 30.0, "fog": "#8a8ede", "edge": 0.32},
                  sky={"top": "#121848", "mid": "#363a88", "horizon": "#f0a08c", "below": "#3a3266", "stars": 260,
                       "glow": (0.18, "#ffb48c", 0.55),
                       "aurora": ((0.02, 0.58, 0.075, 0.018, 0.035, ("#5af0d8", "#8a7aff"), 0.8),
                                  (0.26, 0.84, 0.115, 0.015, 0.03, ("#7ad0ff", "#d080ff"), 0.5))}),
}
MAPS["kurenai"] = dict(world=("#28306a", 0.85),   # night: cool moonlight, red lanterns do the rest (voxset.LIGHTS)
                       suns=(((-0.35, -0.6, -0.72), "#ff9e8e", 2.2, True), ((0.4, 0.7, -0.6), "#5a70d0", 1.6, False),
                             ((0.1, 0.3, 0.95), "#a03050", 0.8, False)),
                       look={"expo": 1.3, "fogk": 90.0, "d0": 22.0, "fog": "#1e1c3a", "edge": 0.32},
                       sky={"top": "#06081a", "mid": "#161430", "horizon": "#4a2036", "below": "#0c0a1a", "stars": 90,
                            "glow": (0.62, "#ff5040", 0.25), "moon": ((0.64, 0.085, 0.055), "#e8503c", "#7a1e34")})
PIC_W = 1200   # pixel-art cloud pictures: one picture pixel = 5 screen pixels (of 1920) at zoom 1, like the set
LAYER_W = {"clouds_near": 4096, "clouds_mid": 4096, "clouds_far": 2048, "clouds_horizon": 2048}


def lin(h):
    c = np.array([int(h[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


def shadowed(P, L, grids):
    """True where the ray from P towards the light L hits a cube of one of the grids."""
    hit = np.zeros(len(P), bool)
    for k in range(1, 60):
        Q = P + L * (k * 0.084)   # steps of 0.7 old blocks: about 5 BU of reach
        for g in grids:
            i = np.floor((Q - np.array(g["lo"])) / g["b"]).astype(np.int64)
            ok = np.all((i >= 0) & (i < np.array(g["c"].shape)), 1)
            j = i[ok]
            hit[np.flatnonzero(ok)[g["c"][j[:, 0], j[:, 1], j[:, 2]] > 0]] = True
    return hit


def bake(grp, lights, casters, cfg):
    """Vertices (4F, 3), linear light per vertex (4F, 3), colour (F, 3) and glow (F,) for one group."""
    V, N, ao, col, glow = voxset.faces(grp)
    N4 = np.repeat(N, 4, 0)
    Lt = lin(cfg["world"][0]) * cfg["world"][1] * GI * ao[:, None]
    cen = V.reshape(-1, 4, 3).mean(1) + N * 0.01
    for d, c, s, casts in cfg["suns"]:
        to = -np.array(d) / np.linalg.norm(d)
        k = np.clip(N @ to, 0, None)
        if casts and casters:
            k = k * ~shadowed(cen, to, casters)
        Lt += np.repeat(k, 4)[:, None] * lin(c) * s / math.pi
    for p, c, w in lights:
        dv = np.array(p) - V
        r2 = np.maximum((dv ** 2).sum(1), 0.05)
        k = np.clip((N4 * dv).sum(1) / np.sqrt(r2), 0, None) * w / (4 * math.pi ** 2) / r2
        Lt += k[:, None] * lin(c)
    return V, Lt, col, glow


def split_y(g, y):
    """The group's cubes in front of depth y, and the ones behind it."""
    j = int(np.clip(round((y - g["lo"][1]) / g["b"]), 0, g["c"].shape[1]))
    a, b = dict(g, c=g["c"].copy()), dict(g, c=g["c"].copy())
    a["c"][:, j:] = 0
    b["c"][:, :j] = 0
    return a, b


def write_mesh(path, parts):
    """mesh.bytes, gzip: "VOX2", uint32 faces, float unit (BU); per vertex int16 x3 (units); per vertex rgba8 light
    (sqrt(light / 8)); per face rgba8 colour (sRGB) with the glow in alpha."""
    if not parts:   # a set drawn only as pictures
        parts = [(np.zeros((0, 3)), np.zeros((0, 3)), np.zeros((0, 3)), np.zeros(0))]
    P = np.concatenate([p[0] for p in parts]); L = np.concatenate([p[1] for p in parts])
    C = np.concatenate([p[2] for p in parts]); G = np.concatenate([p[3] for p in parts])
    order = np.argsort(P[:, 1].reshape(-1, 4).mean(1), kind="stable")   # near faces first: the depth test skips what they hide
    vo = (order[:, None] * 4 + np.arange(4)).ravel()
    P, L, C, G = P[vo], L[vo], C[order], G[order]
    u = voxset.B / voxset.FINE
    pi = np.round(P / u)
    assert not len(P) or (np.abs(pi * u - P).max() < 1e-6 and np.abs(pi).max() < 32767), "vertices off the cube lattice"
    li = np.concatenate([np.round(np.clip(np.sqrt(L / 8.0), 0, 1) * 255), np.full((len(L), 1), 255)], 1).astype(np.uint8)
    ci = np.round(np.concatenate([C, np.clip(G, 0, 1)[:, None]], 1) * 255).astype(np.uint8)
    with gzip.open(path, "wb", 6) as f:
        f.write(b"VOX2" + struct.pack("<If", len(C), u))
        f.write(pi.astype("<i2").tobytes()); f.write(li.tobytes()); f.write(ci.tobytes())
    return len(C)


def corners(y):
    """The overscanned cloud picture's frame at depth y, seen from the reference eye (the game draws it as this quad)."""
    d = y + D
    hw = d * 18 * OVER / LENS
    hh = hw * 9 / 16
    cz = 1.5 + H_EYE - H_EYE * d / D
    return [[-hw, y, cz - hh], [hw, y, cz - hh], [hw, y, cz + hh], [-hw, y, cz + hh]]


def sky(path, S, W=1920, H=1080):
    """Smooth painted sky: top to mid to the horizon colour, a long fall to the dark below it; stars, a moon, aurora."""
    hy = H * (0.5 - math.tan(TILT) * LENS / 36 * 16 / 9)   # the reference camera's horizon row
    y = np.arange(H, dtype=np.float64)[:, None, None]
    hx = lambda v: np.array([int(v[i:i + 2], 16) / 255 for i in (1, 3, 5)])
    c = {k: hx(S[k]) for k in ("top", "mid", "horizon", "below")}
    t1 = np.clip(y / (hy * 0.55), 0, 1); t2 = np.clip((y - hy * 0.55) / (hy * 0.45), 0, 1)
    t3 = np.clip((y - hy) / (H - hy), 0, 1) ** 0.7
    img = np.where(y < hy * 0.55, c["top"] * (1 - t1) + c["mid"] * t1,
                   np.where(y < hy, c["mid"] * (1 - t2 ** 1.6) + c["horizon"] * t2 ** 1.6, c["horizon"] * (1 - t3) + c["below"] * t3))
    img = np.broadcast_to(img, (H, W, 3)).copy()
    yy, xx = np.mgrid[0:H, 0:W].astype(np.float64)
    if "glow" in S:  # a warm glow low on the horizon (a set sun): (x in widths, colour, strength)
        gx, gc, gk = S["glow"]
        g = np.exp(-((xx - gx * W) / (0.45 * W)) ** 2 - ((yy - hy) / (0.22 * H)) ** 2) * gk
        img = img * (1 - g[..., None]) + hx(gc) * g[..., None]
    for k, (x0, x1, yc, amp, wid, cols, a) in enumerate(S.get("aurora", ())):
        # a ribbon from x0 to x1 (widths), waving around row yc (widths above the horizon): bright lower edge, soft
        # curtain rising from it, fading at both ends
        u = np.clip((xx - x0 * W) / ((x1 - x0) * W), 0, 1)
        mid_ = hy - yc * W + amp * W * (np.sin(u * 5.0 + k) * 0.6 + np.sin(u * 11.0 + 2 * k) * 0.25)
        up = mid_ - yy                                                    # rows above the lower edge
        ends = np.sin(u * math.pi) ** 1.5 * ((xx > x0 * W) & (xx < x1 * W))
        curtain = np.where(up >= 0, np.exp(-up / (wid * W)), np.exp(up / (0.004 * W)))
        rays = 0.75 + 0.25 * np.sin(xx / W * 260 + k * 7) * np.sin(xx / W * 97)
        m = np.clip(curtain * ends * rays * a, 0, 1)[..., None]
        t = np.clip(up / (wid * W * 2.5), 0, 1)[..., None]                # colour: lower edge -> top of the curtain
        col = hx(cols[0]) * (1 - t) + hx(cols[1]) * t
        img = img + m * col * (1 - img) * 1.4
    rng = np.random.default_rng(7)
    for _ in range(S.get("stars", 0)):  # stars: small, a few brighter, none below the horizon
        sx, sy, a = rng.uniform(0, W), rng.uniform(0, hy * 0.92), rng.uniform(0.25, 0.9) ** 2
        r = 0.7 if a < 0.5 else 1.1
        m = np.exp(-((xx[int(sy) - 3:int(sy) + 4, int(sx) - 3:int(sx) + 4] - sx) ** 2 +
                     (yy[int(sy) - 3:int(sy) + 4, int(sx) - 3:int(sx) + 4] - sy) ** 2) / (2 * r * r)) * a
        if m.shape == (7, 7):
            img[int(sy) - 3:int(sy) + 4, int(sx) - 3:int(sx) + 4] += m[..., None] * (1 - img[int(sy) - 3:int(sy) + 4, int(sx) - 3:int(sx) + 4])
    if "moon" in S:
        (mx, my, mr), mc, hc = S["moon"]
        mx, my, mr = mx * W, hy - my * W, mr * W
        dd = np.hypot(xx - mx, yy - my)
        halo = np.clip(1 - (dd - mr) / (mr * 2.2), 0, 1) ** 2.2 * 0.55
        img = img * (1 - halo[..., None]) + hx(hc) * halo[..., None]
        disc = np.clip(mr - dd + 0.5, 0, 1)[..., None]   # an antialiased rim
        img = img * (1 - disc) + hx(mc) * disc   # a plain disc: its soft seas read as smudges
    if voxset.FINE > 1:   # pixel art: 5 x 5 pixels, 24 bands per channel with an ordered 4 x 4 dither (as vox_view's pass)
        img = np.asarray(Image.fromarray(np.round(np.clip(img, 0, 1) * 255).astype(np.uint8)).resize((W // 5, H // 5), Image.BOX)) / 255
        bayer = np.array([0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5]).reshape(4, 4) / 16 - 0.5
        t = np.tile(bayer, (img.shape[0] // 4 + 1, img.shape[1] // 4 + 1))[:img.shape[0], :img.shape[1], None]
        img = np.floor(img * 24 + 0.5 + t) / 24
        img = np.repeat(np.repeat(img, 5, 0), 5, 1)
    Image.fromarray(np.round(np.clip(img, 0, 1) * 255).astype(np.uint8)).save(path)


def haze_below(png):
    """Under the horizon's cloud banks the eye looks down past every cloud into the painted sky, which leaves flat holes
    with straight edges between the nearer clouds. Fill it in this farthest layer instead: an opaque haze continuing the
    banks' lowest colour downwards, darkening slowly, behind the clouds (so it follows the 3D horizon as the camera moves)."""
    im = np.asarray(Image.open(png)).astype(np.float64) / 255
    a = im[:, :, 3]
    H, W = a.shape
    rows = np.flatnonzero((a > 0.99).mean(1) > 0.02)            # rows the banks really cover
    r0 = int(np.percentile(rows, 90))                             # the banks' bottom
    band = im[r0 - 12:r0][a[r0 - 12:r0] > 0.99][:, :3]
    top = np.median(band, 0)
    deep = top * 0.55 + np.array([0.07, 0.04, 0.2]) * 0.45
    t = np.clip((np.arange(H) - r0 + 6) / (H - r0), 0, 1)[:, None] ** 0.8
    fill = (top * (1 - t) + deep * t)[:, None, :]                # (H, 1, 3)
    rng = np.random.default_rng(3)                                # faint long streaks, as a far cloud sea
    streak = np.asarray(Image.fromarray(rng.normal(0, 1, (max(H // 10, 2), max(W // 80, 2))).astype(np.float32)).resize((W, H), Image.BICUBIC))
    fill = fill * (1 + 0.05 * np.clip(streak, -2, 2))[..., None]
    k = np.clip((np.arange(H) - (r0 - 30)) / 48, 0, 1)[:, None]   # it fades in softly from behind the banks: no hard line
    out = im.copy()
    out[:, :, :3] = im[:, :, :3] + (1 - a[..., None]) * fill * k[..., None]
    out[:, :, 3] = a + (1 - a) * k
    Image.fromarray(np.round(np.clip(out, 0, 1) * 255).astype(np.uint8)).save(png)


def trim(png, L, pad=4):
    """Crops a cloud layer to its clouds (most of each picture is empty air the game would still blend over the frame)
    and moves the quad's corners (BL, BR, TR, TL) to match."""
    im = Image.open(png)
    a = np.asarray(im)[:, :, 3]
    rows, cols = np.flatnonzero(a.any(1)), np.flatnonzero(a.any(0))
    H, W = a.shape
    r0, r1 = max(rows[0] - pad, 0), min(rows[-1] + 1 + pad, H)
    c0, c1 = max(cols[0] - pad, 0), min(cols[-1] + 1 + pad, W)
    im.crop((c0, r0, c1, r1)).save(png)
    k = L["corners"]
    xl, xr, y, zb, zt = k[0], k[3], k[1], k[2], k[8]
    x = lambda u: xl + (xr - xl) * u
    z = lambda v: zb + (zt - zb) * v
    u0, u1, vb, vt = c0 / W, c1 / W, 1 - r1 / H, 1 - r0 / H
    L["corners"] = [x(u0), y, z(vb), x(u1), y, z(vb), x(u1), y, z(vt), x(u0), y, z(vt)]


def main(name, wdir, udir, sky_png):
    cfg = MAPS[name]
    voxset.set_fine(int(os.environ.get("VOX_FINE", "1")))   # 3: pixel-art pictures (cubes one pixel big)
    os.makedirs(wdir, exist_ok=True); os.makedirs(udir, exist_ok=True)
    groups = voxset.build_lunaire() if name == "lunaire" else importlib.import_module("vox_" + name).build()
    lights = groups.pop("lights")
    casters = [groups[k] for k in ("stage", "near") if k in groups]
    shade = lambda k: casters if k in ("stage", "near") else []
    pics = {}   # picture name -> [(group name, group)], depth (None: the median depth of its cubes)
    if voxset.FINE > 1:   # pixel art: the whole set goes into pictures (1.5M faces is too heavy to draw live)
        front, back = split_y(groups.pop("near"), 2.5)
        pics["set_front"] = ([("stage", groups.pop("stage")), ("near", front)], 0.0)   # on the fight plane: floors stay true
        pics["set_back"] = ([("near", back)], None)
        for k in [k for k in groups if not k.startswith("clouds")]:
            pics["set_" + k] = ([(k, groups.pop(k))], None)
    parts, layers = [], []
    for name, g in groups.items():
        if name.startswith("clouds"):
            pics[name] = ([(name, g)], None)
            continue
        parts.append(bake(g, lights, shade(name), cfg))
        print(name, len(parts[-1][2]), "faces")
    for name, (gs, y) in pics.items():
        gs = [(k, g) for k, g in gs if g["c"].any()]
        if not gs:
            continue
        ps = [bake(g, lights, shade(k), cfg) for k, g in gs]
        print(name, sum(len(p[2]) for p in ps), "faces")
        write_mesh(f"{wdir}/{name}.vox", ps)
        g = gs[0][1]
        y = float(np.median(np.argwhere(g["c"] > 0)[:, 1]) * g["b"] + g["lo"][1]) if y is None else y
        layers.append({"file": name, "corners": sum(corners(y), []), "w": LAYER_W.get(name, 4096) if voxset.FINE == 1 else PIC_W})
    layers.sort(key=lambda L: L["corners"][1])   # near first: the game draws them back to front
    n = write_mesh(f"{udir}/mesh.bytes", parts)
    meta = dict(cfg["look"], dist=D, eye=H_EYE, lens=LENS, layers=layers, faces=n, pixel=voxset.FINE > 1)
    json.dump(meta, open(f"{udir}/meta.json", "w"), indent=1)
    here = os.path.dirname(os.path.abspath(__file__))
    for L in layers:   # each cloud layer drawn alone from the reference eye, onto its quad
        env = dict(os.environ, VOX_PIXEL="1" if voxset.FINE > 1 else "0")   # pixel art: one picture pixel = one art pixel
        subprocess.run(["node", f"{here}/vox_view.js", "layer", f"{wdir}/{L['file']}.vox", f"{udir}/meta.json",
                        L["file"], f"{udir}/{L['file']}.png"], check=True, env=env)
        if L is layers[-1]:
            haze_below(f"{udir}/{L['file']}.png")
        trim(f"{udir}/{L['file']}.png", L)
        os.replace(f"{udir}/{L['file']}.png", f"{udir}/{L['file']}.bytes")   # PNG bytes: the game decodes them
    json.dump(meta, open(f"{udir}/meta.json", "w"), indent=1)   # with the trimmed corners
    sky(sky_png, cfg["sky"])
    print("ok", n, "faces,", os.path.getsize(f"{udir}/mesh.bytes") // 1024, "KB mesh")


if __name__ == "__main__":
    main(*sys.argv[1:5])
