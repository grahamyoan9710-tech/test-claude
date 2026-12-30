#!/usr/bin/env python3
"""Shiden's drawings, effects and portraits, from tools/pixellab/pxa/h03 to assets/sprites and its sheets.txt.

Usage: scripts/import_h03.py [EFFECTS_DIR]    (the effects are only copied when their folder is given: pfx_h03_*.png with
their .line files, as tools/blender/h03_vfx.py writes them). Running it twice changes nothing.

As scripts/import_h02.py: the last field of a sheet line is how long each drawing shows, in game ticks, and RosterH03.cs
gives the moves the same lengths (FighterArtTests checks it).
"""
import re
import shutil
import sys
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage as nd

ROOT = Path(__file__).resolve().parent.parent
PXA, OUT = ROOT / "tools/pixellab/pxa/h03", ROOT / "assets/sprites"
HEIGHT, FEET = 150, 118          # the scale of his pictures (150 pixels: 96 world units), the column between his feet

# name: ticks of each drawing, from the first one on; or (clip to take them from, drawings, ticks)
ONCE = {
    "jab": [2, 1, 4, 2, 2, 3, 4], "jab2": [2, 2, 4, 2, 2, 3, 4], "jab3": [2, 3, 1, 7, 6, 6, 6],
    "ftilt": [3, 3, 4, 5, 5, 5, 5], "utilt": [4, 2, 3, 5, 5, 5, 4], "dtilt": [3, 2, 4, 3, 4, 3, 3], "dashattack": [3, 3, 6, 8, 6, 5, 5],
    "fsmash": [5, 9, 4, 10, 7, 6, 5], "usmash": [4, 7, 4, 10, 6, 6, 5], "dsmash": [4, 4, 5, 10, 10, 7, 6],
    "nair": [3, 3, 6, 8, 6, 7, 7], "fair": [4, 6, 4, 6, 8, 7, 7], "bair": [3, 4, 3, 4, 6, 6, 6], "uair": [2, 4, 4, 5, 5, 5, 5],
    "dair": [5, 7, 5, 6, 8, 7, 6], "nspecial": ("skilla", range(7), [4, 5, 4, 7, 5, 6, 10]), "sspecial": ("skillb", range(7), [4, 5, 4, 3, 5, 5, 12]),
    "uspecial": ("skilld", range(7), [4, 3, 4, 5, 6, 7, 11]), "dspecial": ("skillc", range(7), [4, 5, 4, 3, 7, 8, 11]),
    "grab": [5, 5, 10, 10], "pummel": [3, 4, 6, 6], "fthrow": [5, 5, 4, 6, 6, 4],
    "bthrow": [6, 10, 5, 5, 6, 4], "uthrow": [4, 8, 6, 9, 5], "dthrow": [5, 6, 3, 7, 7, 6], "ledgeattack": [5, 6, 5, 6, 5, 5],
    "getupattack": ("dsmash", range(7), [5, 7, 5, 6, 4, 3, 2]),
    # he winds up, the storm of punches (one lands every 4 ticks), he winds up again and the lightning leaves his fist
    "ultimate": ("ult", [0, 1, 2, *[3, 4, 5, 6] * 6, 3, 4, 1, 2, 3, 4], [14, 10, 24, *[2] * 26, 6, 11, 31, 10]),
    "victory": ("win", range(7), [10, 10, 12, 20, 30, 40, 40]),
    "climb": [2, 4, 4, 4, 4], "getup": [4, 8, 7, 7, 5], "knockdown": [14, 3, 3, 1],   # the game starts it halfway: he is already falling
    "hurt": [3, 6, 5], "airhurt": [14], "fall": [1, 1], "jumpsquat": [1], "crouch": [1], "jump": [7, 7, 6], "land": [5, 6],
    "shield": [1, 5], "roll": [3, 4, 5, 5, 5, 6], "spotdodge": [4, 14, 6], "airdodge": [25, 9],
    # the gauntlets' ultimate: he loads, dashes and rises, holds the foe up, both fists overhead, the dive, the floor
    "w0_ultimate": ("w0_slam", range(7), [42, 5, 12, 12, 7, 26, 20]),
    "w0_jab": [3, 2, 4, 3, 2, 3, 5], "w0_jab2": [2, 3, 4, 3, 2, 3, 5], "w0_jab3": [3, 4, 1, 3, 9, 6, 10],
}
for n, v in list(ONCE.items()):    # the gauntlets: the same moves, drawn with them on
    if n[:3] != "w0_" and "w0_" + n not in ONCE and n != "victory":
        ONCE["w0_" + n] = v if isinstance(v, list) else ("w0_" + v[0], *v[1:])
ONCE.update({   # the cannon: its own moves, the shot leaves at MakeCannon's projectileFrame
    "w1_jab": [3, 4, 4, 3, 3, 3, 2], "w1_jab2": [3, 4, 2, 4, 4, 4, 3], "w1_jab3": [4, 5, 5, 7, 6, 5, 4],
    **{"w1_" + n: ONCE[n] for n in ("grab", "pummel", "fthrow", "bthrow", "uthrow", "dthrow", "ledgeattack", "climb", "getup", "knockdown", "hurt", "airhurt", "fall",
                                    "jumpsquat", "crouch", "jump", "land", "shield", "roll", "spotdodge", "airdodge")},
    "w1_utilt": [5, 8, 8, 7, 6], "w1_dtilt": [4, 8, 9, 7], "w1_nair": [4, 16, 14], "w1_fair": [4, 18, 14], "w1_bair": [4, 16, 14],
    "w1_uair": [4, 16, 12], "w1_dair": [6, 18, 14], "w1_nspecial": ("w1_shot", range(7), [4, 5, 8, 5, 8, 8, 6]),
    "w1_sspecial": ("w1_side", range(7), [5, 6, 5, 5, 6, 5, 4]), "w1_uspecial": ("w1_skilld", range(4), [3, 5, 12, 18]),
    "w1_dspecial": ("w1_skillc", range(4), [4, 8, 12, 20]), "w1_ultimate": ("w1_storm", range(7), [32, 9, 17, 14, 12, 18, 30]),
})
LOOPS = {  # drawings, frames a second (the walk and the run follow the ground covered instead)
    "idle": (12, 10), "walk": (8, 15), "run": (8, 15), "tumble": (8, 15), "ledge": (4, 6), "hold": (2, 6), "grabbed": (1, 6), "dizzy": (6, 6.67),
    **{w + n: v for w in ("w0_", "w1_") for n, v in {"idle": (12, 10), "walk": (8, 15), "run": (8, 15), "tumble": (8, 15), "ledge": (4, 6), "hold": (2, 6), "grabbed": (1, 6), "dizzy": (6, 6.67)}.items()},}

# The ledge: where his feet are, from the edge, on the approved preview; the game holds his body at HANG.
W, H = 42 / .64, HEIGHT
HANG = np.array((-(W / 2 + 2 / .64), -.75 * H))
LEDGE = (-22, -126)
CLIMB = ((-22, -122), (-17, -88), (-4, -39), (28, 0), (37, 0))


def climbing(t):
    """His body t ticks into the climb (FighterUpdate.UpdateLedge), in pixels from the edge."""
    s = t / 18
    s = s * s * (3 - 2 * s)
    return HANG + (np.array((.7 * W, 0)) - HANG) * s + (0, np.sin(np.pi * s) * 20 / .64)


def drawing(clip, i):
    return np.asarray(Image.open(PXA / clip / f"f_{i:02d}.png").convert("RGBA"))


def sheet(name, clip, order, ticks, fps, loop):
    pics = [drawing(clip, i) for i in order]
    soles = pics[0].shape[0] - 13
    moved = [(0, 0)] * len(pics)
    if name.endswith("ledge"):
        moved = [np.subtract(LEDGE, HANG)] * len(pics)
    if name.endswith("climb"):
        starts = np.cumsum([0, *ticks[:-1]])
        moved = [np.subtract(at, climbing(t + d / 2)) for at, t, d in zip(CLIMB, starts, ticks)]
    moved = [(round(x), -round(y)) for x, y in moved]
    boxes = [Image.fromarray(p).getchannel("A").getbbox() for p in pics]
    x0, y0 = (min(b[k] + m[k] for b, m in zip(boxes, moved)) - 2 for k in (0, 1))
    x1, y1 = (max(b[k + 2] + m[k] for b, m in zip(boxes, moved)) + 2 for k in (0, 1))
    w, h = x1 - x0, y1 - y0
    strip = Image.new("RGBA", (w * len(pics), h))
    for i, (p, b, m) in enumerate(zip(pics, boxes, moved)):
        strip.paste(Image.fromarray(p).crop(b), (i * w + b[0] + m[0] - x0, b[1] + m[1] - y0))
    strip.save(OUT / f"h03_{name}.png")
    line = f"sheet h03 {name} {len(pics)} {w} {h} {FEET - x0} {soles - y0} {HEIGHT} {int(loop)} -1 {fps}"
    return line if loop else line + " 0 " + ",".join(map(str, ticks))


def cut(picture, box):
    """A drawing of a reference sheet without the white round it."""
    a = np.asarray(Image.open(ROOT / "docs/refonte" / picture).convert("RGB").crop(box)).astype(int)
    lab, _ = nd.label((a.min(2) > 225) & (a.max(2) - a.min(2) < 18))
    outside = np.isin(lab, np.setdiff1d(np.unique(np.r_[lab[0], lab[:, 0], lab[:, -1]]), 0))
    keep = nd.label(~outside)[0]
    keep = keep == np.bincount(keep.ravel())[1:].argmax() + 1          # him, not his neighbours
    return Image.fromarray(np.dstack([a, keep * 255]).astype(np.uint8))


def portraits():
    shutil.copy(ROOT / "art/portraits/portrait_03.png", OUT / "h03_art.png")
    for icon, box in (("a", (680, 120, 850, 320)), ("b", (842, 100, 1040, 320))):
        im = cut("ref_armes_v2_normales.png", box)
        im.crop(im.getbbox()).save(OUT / f"h03_icon_{icon}.png")
    bust = Image.new("RGBA", (240, 286))                               # his face where Hakuen's is on his
    bust.paste(cut("ref_persos_v2.png", (660, 0, 900, 276)), (0, 10))
    bust.save(OUT / "h03_portrait.png")


def effects(src):
    out, loops = [], {"sun": 93, "stake": 0, "aura": 0, "storm": 0, "shot": 26, "dart": 19, "charge": 0}   # and what a hitbox's radius is on the shots, in pixels
    for f in sorted(src.glob("*.png.line")):
        t = f.read_text().split()[:12]
        name = t[1].removeprefix("pfx_h03_")
        if name in loops:
            t[8], t[9] = "1", str(loops[name])
        Image.open(f.with_suffix("")).save(OUT / f"fx_{t[1]}.png", optimize=True)
        out.append(" ".join(t))
    assert out, f"no effects in {src}"  # main() drops the old lines
    return out


def main():
    drawn = lambda clip: (PXA / clip).is_dir() or print("not drawn yet:", clip)
    lines = [sheet(n, n, range(d), None, fps, True) for n, (d, fps) in LOOPS.items() if drawn(n)]
    for n, v in ONCE.items():
        clip, order, ticks = (n, range(len(v)), v) if isinstance(v, list) else (n, *v) if len(v) == 2 else v
        if not drawn(clip):
            continue
        assert len(order) == len(ticks), n
        lines.append(sheet(n, clip, order, ticks, 15, False))
    portraits()
    index = OUT / "sheets.txt"
    text = index.read_text()
    text = re.sub(r"^sheet h03 .*\n", "", text, flags=re.M)
    if len(sys.argv) > 1:
        lines += effects(Path(sys.argv[1]))
        text = re.sub(r"^fx pfx_h03_.*\n", "", text, flags=re.M)
    index.write_text(text.rstrip("\n") + "\n" + "\n".join(sorted(lines)) + "\n")
    print(len(lines), "lines")


if __name__ == "__main__":
    main()
