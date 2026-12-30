"""Shiden's finished clips from the chosen PixelLab drawings: python3 clips.py [CLIP ...]   -> h03/<clip>/f_NN.png

Edges cleaned, outline closed, loose bits dropped, the lowest sole on the floor. With the gauntlets PixelLab opens his top
at the neck: the bare chest gets his violet top back.
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as nd

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "..", "tools"))
from edgeclean import clean  # noqa: E402

INK, FLOOR = (4, 1, 12), 243
STEP = (8, 9, 10, 11, 12, 13, 6, 7)
CLIPS = {"idle": ("idle_a2", range(12)), "w0_idle": ("w0_idle_a3", range(12)), "w1_idle": ("w1_idle_a2", range(12)),
         "walk": ("walk_a5", STEP), "w0_walk": ("w0_walk_a5", (0, 1, 2, 3, 4, 13, 6, 7)), "w1_walk": ("w1_walk_a5", STEP),
         "jab": ("jab_a5", range(7)), "jab2": ("jab2_a1", range(7)), "jab3": ("jab3_a5", (0, 1, 2, 3, 11, 12, 13))}
# the moves, one drawing per pose: seed/drawing of the move's own takes, or move:seed/drawing
SAME = "5/7 5/8 5/9 5/10 5/11 5/12 5/13"
MOVES = {
    "ftilt": SAME,
    "utilt": "5/7 5/8 5/2 5/10 5/11 5/12 5/13",
    "dtilt": "5/7 5/8 5/9 5/10 5/11 5/12 5/7",
    "dashattack": SAME,
    "fsmash": SAME,
    "usmash": "5/7 5/8 5/2 5/3 5/11 5/12 5/13",
    "dsmash": SAME,
    **{n: SAME for n in ("nair", "fair", "bair", "uair", "dair")},
    "skilla": "1/7 1/8 1/9 1/10 1/11 1/12 1/13", "skillb": "1/7 5/8 5/9 5/3 5/11 5/12 5/13", "skillc": "5/0 5/8 5/2 1/10 1/11 1/12 1/13",
    "skilld": "5/0 skillc:5/2 1/9 1/10 1/11 1/12 1/13", "ult": "1/7 1/8 1/9 1/10 1/11 1/12 1/13", "win": "1/7 1/8 1/9 1/3 1/11 1/12 1/13",
    "run": "5/8 5/9 5/10 5/11 5/12 5/13 5/6 5/7",
    "jumpsquat": "ward:5/7", "crouch": "dtilt:5/7", "jump": "air:5/8 air:5/9 air:5/10", "fall": "air:5/11 air:5/12", "land": "usmash:5/8 ward:5/7",
    "shield": "ward:5/8 ward:5/9", "spotdodge": "ward:5/3 ward:5/11 ward:5/12", "airdodge": "ward:5/13 air:5/10",
    "roll": "glide:5/7 glide:5/8 glide:5/9 glide:5/10 glide:5/11 glide:5/12",
    "hurt": "pain:5/7 pain:5/8 pain:5/9", "airhurt": "pain:5/10", "dizzy": "pain:5/4 pain:5/12 " * 3, "grabbed": "pain:5/13",
    "tumble": "down:1/7 down:1/8 " * 4, "knockdown": "down:1/8 down:5/9 down:5/9 down:5/9",
    "getup": "down:5/9 down:1/11 down:1/12 down:1/13 ward:5/7",
    "ledge": "hang:5/7 " * 4, "climb": "hang:5/7 hang:5/9 hang:1/10 hang:1/11 ward:5/7",
    "ledgeattack": "hang:1/10 hang:1/11 dtilt:5/9 dtilt:5/10 dtilt:5/11 dtilt:5/7",
    "grab": "throwb:5/7 throwa:5/7 throwa:5/8 throwb:5/13", "hold": "throwa:5/8 throwa:5/1", "pummel": "throwa:5/8 throwa:5/10 throwa:5/11 throwa:5/8",
    "fthrow": "throwa:5/10 throwa:5/3 throwa:5/11 throwa:5/4 throwa:5/8 throwb:5/13",
    "bthrow": "throwb:5/7 throwb:5/8 throwb:5/1 throwb:5/1 throwa:5/10 throwb:5/13",
    "uthrow": "throwa:5/8 throwa:5/12 throwa:5/6 throwa:5/13 throwb:5/13",
    "dthrow": "throwb:5/3 throwb:5/10 throwb:5/11 throwb:5/12 throwb:5/12 down:5/13",
    "w0_jab": SAME,
    "w0_jab2": SAME,
    "w0_jab3": "5/7 5/8 5/2 5/3 5/4 1/12 5/13",
    **{"w0_" + n: "1/7 1/8 1/9 1/10 1/11 1/12 1/13" for n in ("ftilt", "fsmash", "usmash", "dsmash", "fair", "uair", "dair")},
    "w0_run": "5/8 5/9 5/10 5/11 5/12 5/13 5/6 5/7", "w0_dizzy": "w0_pain:5/4 w0_pain:5/12 " * 3, "w0_tumble": "w0_down:1/7 w0_down:1/8 " * 4, "w0_ledge": "w0_hang:1/7 " * 4,
    "w0_jump": "w0_air:5/8 w0_air:5/9 w0_air:5/10",
    "w0_fall": "w0_air:5/11 w0_air:5/12",
    "w0_airdodge": "w0_ward:5/13 w0_air:5/10",
    "w0_hurt": "w0_pain:5/7 w0_pain:5/8 w0_pain:5/9",
    "w0_airhurt": "w0_pain:5/10",
    "w0_grabbed": "w0_pain:5/13",
    "w0_knockdown": "w0_down:1/8 w0_down:1/9 w0_down:1/9 w0_down:1/9",
    "w0_getup": "w0_down:1/9 w0_down:1/11 w0_down:1/12 w0_down:1/13 w0_glide:5/7",
    "w0_climb": "w0_hang:1/7 w0_hang:1/2 w0_hang:1/3 w0_hang:1/11 w0_glide:5/7",
    "w0_ledgeattack": "w0_hang:1/3 w0_hang:1/11 w0_dtilt:1/9 w0_dtilt:1/2 w0_dtilt:1/11 w0_dtilt:1/7",
    "w0_grab": "w0_throwb:5/7 w0_throwa:5/7 w0_throwa:5/8 w0_throwb:5/13",
    "w0_hold": "w0_throwa:5/8 w0_throwa:5/1",
    "w0_pummel": "w0_throwa:5/8 w0_throwa:5/3 w0_throwa:5/11 w0_throwa:5/8",
    "w0_fthrow": "w0_throwa:5/10 w0_throwa:5/3 w0_throwa:5/11 w0_throwa:1/4 w0_throwa:5/8 w0_throwb:5/13",
    "w0_bthrow": "w0_throwb:5/7 w0_throwb:5/8 w0_throwb:5/2 w0_throwb:5/2 w0_throwa:5/3 w0_throwb:5/13",
    "w0_uthrow": "w0_throwa:5/8 w0_throwa:5/12 w0_throwa:5/6 w0_throwa:5/13 w0_throwb:5/13",
    "w0_skilla": "1/7 1/8 5/10 1/10 1/11 1/12 1/13", "w0_skillb": "5/7 5/8 1/9 5/3 5/11 5/12 5/13", "w0_skillc": "1/7 1/8 1/2 1/3 1/11 1/12 1/13",
    "w0_skilld": "1/7 w0_skillc:1/2 5/2 5/10 5/11 5/12 5/13", "w0_ult": "1/7 1/8 1/9 1/10 1/11 1/12 1/13", "w0_win": "5/7 5/8 5/9 5/10 5/11 5/12 5/13",
    "w1_jab": SAME, "w1_jab2": "1/7 1/8 w1_jab3:1/4 w1_aim:5/1 w1_jab3:1/11 1/12 1/13", "w1_jab3": "1/0 1/1 1/2 1/3 1/4 1/12 1/13",
    "w1_shot": "1/7 1/8 5/2 1/3 1/4 1/12 5/13", "w1_side": "1/7 1/1 5/2 5/3 5/11 1/12 1/13",
    "w1_utilt": "w1_aim:5/7 w1_aim:5/8 w1_aim:5/9 w1_jab3:1/11 w1_jab:5/13", "w1_dtilt": "w1_aim:5/3 w1_aim:5/4 w1_aim:5/11 w1_jab:5/13",
    "w1_nair": "w1_airaim:5/7 w1_airaim:1/0 w1_airaim:5/7", "w1_fair": "w1_airaim:5/7 w1_airaim:5/2 w1_airaim:5/13",
    "w1_bair": "w1_airaim:5/7< w1_airaim:1/0< w1_airaim:5/7<",   # < turned the other way: he looks back and fires
    "w1_uair": "w1_airaim:5/7 w1_airaim:1/11 w1_airaim:5/7", "w1_dair": "w1_airaim:5/13 w1_airaim:5/12 w1_airaim:5/13",
    "w1_ult": "w1_shot:1/7 w1_shot:1/8 w1_shot:5/2 w1_jab:5/9 w1_jab:5/11 w1_jab3:1/4 w1_jab:5/12",
    "w1_run": "1/8 1/9 1/10 1/11 1/12 1/13 1/6 1/7", "w1_jump": "w1_air:1/8 w1_air:1/9 w1_air:1/10", "w1_fall": "w1_air:1/11 w1_air:1/12",
    "w1_jumpsquat": "w1_ward:5/7", "w1_crouch": "w1_air:1/13", "w1_land": "w1_air:1/7 w1_ward:5/7", "w1_shield": "w1_ward:5/8 w1_ward:5/9",
    "w1_spotdodge": "w1_ward:5/3 w1_ward:5/11 w1_ward:5/12", "w1_airdodge": "w1_ward:5/13 w1_air:1/10",
    "w1_roll": "w1_glide:5/7 w1_glide:5/8 w1_glide:5/9 w1_glide:5/10 w1_glide:5/11 w1_glide:5/12",
    "w1_hurt": "w1_pain:5/7 w1_pain:5/8 w1_pain:5/9", "w1_airhurt": "w1_pain:5/10", "w1_grabbed": "w1_pain:5/13", "w1_dizzy": "w1_pain:1/11 w1_pain:1/12 " * 3,
    "w1_tumble": "w1_down:5/7 w1_down:5/8 " * 4, "w1_knockdown": "w1_down:5/8 w1_down:5/9 w1_down:5/9 w1_down:5/9",
    "w1_getup": "w1_down:5/9 w1_down:5/11 w1_down:5/12 w1_down:5/13 w1_ward:5/7",
    "w1_ledge": "w1_hang:1/7 " * 4, "w1_climb": "w1_hang:1/7 w1_hang:1/2 w1_hang:1/3 w1_hang:1/11 w1_ward:5/7",
    "w1_ledgeattack": "w1_hang:1/3 w1_hang:1/11 w1_jab:5/9 w1_jab:5/10 w1_jab:5/11 w1_jab:5/13",
    # he holds the foe at the muzzle, and throws with a shot
    "w1_grab": "w1_jab:5/7 w1_jab:5/9 w1_jab:5/10 w1_jab:5/13", "w1_hold": "w1_jab:5/9 w1_jab:5/10", "w1_pummel": "w1_jab:5/9 w1_shot:1/3 w1_shot:1/12 w1_jab:5/9",
    "w1_fthrow": "w1_shot:1/8 w1_shot:5/2 w1_shot:1/3 w1_shot:1/4 w1_shot:1/12 w1_shot:5/13",
    "w1_bthrow": "w1_ward:5/7 w1_glide:5/8 w1_shot:1/3< w1_shot:1/4< w1_shot:5/13< w1_jab:5/13",
    "w1_uthrow": "w1_jab2:1/8 w1_jab2:1/8 w1_aim:5/8 w1_aim:5/9 w1_jab3:1/11", "w1_dthrow": "w1_aim:5/9 w1_aim:5/12 w1_aim:5/12 w1_aim:5/13 w1_jab:5/12 w1_jab:5/13",
    "w1_skillc": "w1_shot:1/7 w1_aim:5/12 w1_aim:5/13 w1_airaim:5/13", "w1_skilld": "w1_shot:1/7 w1_aim:5/12 w1_airaim:5/12 w1_airaim:5/13",
    "w0_dthrow": "w0_throwb:5/3 w0_throwb:5/3 w0_throwb:5/11 w0_throwb:5/12 w0_throwb:5/12 w0_down:1/13",
    "w0_nair": SAME, "w0_bair": "1/7 1/8 1/2 1/3 1/4 1/12 1/13",
    "w0_jumpsquat": "w0_glide:5/7", "w0_crouch": "w0_dtilt:1/7", "w0_land": "w0_usmash:1/8 w0_glide:5/7", "w0_shield": "w0_ward:5/8 w0_ward:5/9",
    "w0_spotdodge": "w0_ward:5/3 w0_ward:1/11 w0_ward:5/12", "w0_roll": "w0_glide:5/7 w0_glide:5/8 w0_glide:5/9 w0_glide:5/10 w0_glide:5/11 w0_glide:5/12",
    "w0_utilt": "1/7 1/8 1/2 1/3 1/11 1/12 1/13", "w0_dtilt": "1/7 1/8 1/9 1/2 1/11 1/12 1/13", "w0_dashattack": "5/7 5/8 5/9 5/10 5/11 1/12 5/13",
}
AIR = {"w1_run", "w1_jump", "w1_fall", "w1_airdodge", "w1_airhurt", "w1_tumble", ("w1_knockdown", 0), "w1_ledge", ("w1_climb", 0), ("w1_climb", 1), ("w1_climb", 2), ("w1_ledgeattack", 0),
       "w1_nair", "w1_fair", "w1_bair", "w1_uair", "w1_dair", ("w1_side", 2), ("w1_side", 3), ("w1_skillc", 3), ("w1_skilld", 2), ("w1_skilld", 3), *((s, k) for s in ("skilld", "w0_skilld") for k in (3, 4, 5, 6)), "run", "jump", "fall", "airdodge", "airhurt", "tumble", ("knockdown", 0), "ledge", ("climb", 0), ("climb", 1), ("climb", 2), ("ledgeattack", 0),
       "nair", "fair", "bair", "uair", "dair", ("w0_jab3", 4), ("dashattack", 2), ("dashattack", 3), ("usmash", 2), ("usmash", 3), ("w0_dashattack", 2), ("w0_dashattack", 3), ("w0_usmash", 2), ("w0_usmash", 3), "w0_nair", "w0_fair", "w0_bair", "w0_uair", "w0_dair",
       "w0_run", "w0_jump", "w0_fall", "w0_airdodge", "w0_airhurt", "w0_tumble", ("w0_knockdown", 0), "w0_ledge", ("w0_climb", 0), ("w0_climb", 1), ("w0_climb", 2), ("w0_ledgeattack", 0)}  # clips whose drawings keep their height: "clip" or ("clip", k)
TOP = np.array([(47, 18, 84), (78, 29, 134), (112, 44, 178)])
# a grey, ragged tail end: the tail of another drawing of the take, moved (right, down)
TAIL = {("w1_run_a1", 7): (11, (-11, 0), (153, 166, 185, 206)), ("w1_run_a1", 8): (11, (-12, 5), (152, 171, 184, 211)),   # a stray hand on the muzzle
        ("w1_run_a1", 9): (11, (-12, 9), (152, 175, 184, 215)),
        ("w0_walk_a5", 7): (1, (0, 0), (56, 164, 97, 206))}
# a gold mark that PixelLab invents on his plain violet top: where it is
MARK = {("w0_jab2_a5", 9): (147, 168), ("w0_jab2_a5", 10): (147, 168), ("w0_jab2_a5", 11): (138, 162), ("w0_jab2_a5", 12): (129, 155),
        ("w0_skilla_a1", 7): (115, 154), ("w0_skilla_a1", 8): (111, 154), ("w0_skilla_a1", 12): (114, 149), ("w0_skilla_a1", 13): (115, 150),
        ("w1_side_a1", 7): (118, 162), ("w1_side_a1", 1): (122, 166)}


def dressed(a, must=True):
    r, g, b = (a[:, :, k].astype(int) for k in range(3))
    lab, n = nd.label((a[:, :, 3] > 0) & (r > 120) & (r - g > 25) & (g >= b - 25) & (r - b > 45), np.ones((3, 3)))
    done = 0
    for i in range(1, n + 1):
        ys, xs = np.nonzero(lab == i)
        if 116 <= xs.mean() <= 126 and 137 <= ys.mean() <= 150 and ys.min() >= 133 and len(xs) >= 6:
            a[ys, xs, :3] = TOP[np.digitize(g[ys, xs], (90, 140))]
            done += len(xs)
    assert not must or 10 <= done <= 60, done
    return a


def picked(clip):
    """The drawings of a clip: (take, number)."""
    if clip in CLIPS:
        return [(CLIPS[clip][0], i) for i in CLIPS[clip][1]]
    out = []
    for p in MOVES[clip].split():
        move, _, p = p.rpartition(":")
        seed, i = p.split("/")
        out.append((f"{move or clip}_a{seed}" + "<" * i.endswith("<"), int(i.rstrip("<"))))
    return out


# PixelLab keeps his grin whatever the prompt: his face when he is hit is painted, k ink, s skin, p shade, w teeth, d mouth,
# v iris, . as drawn. FACE: the grid and where its corner goes, in the finished clip.
INKS = {"k": (20, 4, 26), "s": (252, 210, 179), "p": (247, 181, 148), "w": (250, 250, 250), "d": (98, 22, 50), "v": (156, 49, 214)}
FACES = {
    "hurt": """kksssss........k
sskkss.......kk.
ssskkks.....kks.
sskkssssssss.kks
kkssssssssss.sk.
..ssssssssssss..
....ssskkkkkss..
.....skwwwwwk...
.....skdddddk...
.....skwwwwwk...
.....sskkkkks...""",
    "dazed": """ssssssss........
kkkkkkks....ssss
.skvvkss....kkkk
.sssssss....svks
.ssssssssss.sss.
...ssssssssssss.
....sssssssss...
.....skkssskk...
.....kssksskss..
.....sssskkss...""",
    "wink": """ssssssss
sssssssss
sskkkkkss
skksssskk
ksssssssk""",
    "up": """...........ss
..ss.........
sss..........
.............
.............
......kkkkk..
.....kwwwwwk.
.....kdddddk.
......kkkkk..""",
    "back": """........kk.
.......kwwk
ss....kwdwk
sss..kwdwk.
sss..kwwk..
s.....kk...""",
    "flat": """....skks.
kk..kddk.
ks..kddk.
ks..kddk.
ks..skks.
ks.......
ks.......""",
}
FACE = {("hurt", 0): ("hurt", 103, 131), ("hurt", 1): ("hurt", 93, 137), ("hurt", 2): ("hurt", 105, 131), ("airhurt", 0): ("hurt", 96, 123),
        ("grabbed", 0): ("hurt", 110, 119), **{("dizzy", k): ("dazed", 128 - (k + 1) % 2 * 5, 141) for k in range(6)},
        **{("tumble", k): ("back", 74, 181) if k % 2 else ("up", 83, 139) for k in range(8)}, ("win", 4): ("wink", 114, 118), ("win", 5): ("wink", 114, 118), ("w0_win", 4): ("wink", 115, 121), ("w0_win", 5): ("wink", 115, 121),
        ("knockdown", 0): ("back", 74, 181),
        ("w1_hurt", 0): ("hurt", 104, 130), ("w1_hurt", 1): ("hurt", 92, 138), ("w1_hurt", 2): ("hurt", 104, 131), ("w1_airhurt", 0): ("hurt", 95, 123),
        ("w1_grabbed", 0): ("hurt", 110, 119), **{("w1_dizzy", k): ("dazed", 131, 139) if k % 2 else ("dazed", 123, 139) for k in range(6)},
        **{("w1_tumble", k): ("back", 72, 185) if k % 2 else ("up", 85, 139) for k in range(8)}, ("w1_knockdown", 0): ("back", 72, 185),
        ("w0_hurt", 0): ("hurt", 105, 130), ("w0_hurt", 1): ("hurt", 95, 136), ("w0_hurt", 2): ("hurt", 107, 130), ("w0_airhurt", 0): ("hurt", 97, 123),
        ("w0_grabbed", 0): ("hurt", 110, 119), **{("w0_dizzy", k): ("dazed", 131, 141) if k % 2 else ("dazed", 125, 140) for k in range(6)},
        **{("w0_tumble", k): ("back", 78, 184) if k % 2 else ("up", 86, 140) for k in range(8)}, ("w0_knockdown", 0): ("back", 78, 184),
        **{k: ("flat", 74, 211) for k in [("knockdown", 1), ("knockdown", 2), ("knockdown", 3), ("getup", 0)]}}


def finished(path, air=False, must=True):
    if "<" in path:
        a, rim, drop = finished(path.replace("<", ""), air, must)
        return np.roll(a[:, ::-1], 2 * 118 - 255, 1), rim, drop   # about his feet
    a = np.asarray(Image.open(path).convert("RGBA")).copy()
    take, i = os.path.basename(os.path.dirname(path)), int(path[-6:-4])
    if (take, i) in TAIL:
        j, move, (x0, y0, x1, y1) = TAIL[take, i]
        other = np.asarray(Image.open(path[:-6] + f"{j:02d}.png").convert("RGBA"))
        a[y0:y1, x0:x1] = np.roll(other, move[::-1], (0, 1))[y0:y1, x0:x1]
    if take.startswith("w0") and (must or "usmash" in take):   # elsewhere the gold is his shoulder patch or a gauntlet
        a = dressed(a, must)
    if (take, i) in MARK:
        x, y = MARK[take, i]
        w, h = (6, 6) if "skill" in take else (8, 6) if "side" in take else (11, 9)
        part = a[y - h:y + h, x - w:x + w]
        r, g, b = (part[:, :, k].astype(int) for k in range(3))
        gold = (part[:, :, 3] > 0) & (r > g) & (g >= b - 12) & (r > 70)
        assert 4 <= gold.sum() <= 90, (path, gold.sum())
        part[gold, :3] = TOP[1 if "jab" in take else 2]
    a = clean(a)[0]
    op = a[:, :, 3] > 0
    lab, n = nd.label(op, np.ones((3, 3)))
    a[lab != 1 + np.argmax(nd.sum(op, lab, range(1, n + 1)))] = 0
    op = a[:, :, 3] > 0
    out = nd.label(~op)[0]
    rim = op & nd.binary_dilation(out == out[0, 0]) & (a[:, :, :3].astype(int).sum(2) > 180)
    a[rim, :3] = INK
    drop = 0 if air else FLOOR - np.nonzero(op.any(1))[0].max()
    assert abs(drop) <= (7 if "down" in take else 4) and not (op[:, 0].any() or op[:, -1].any()), (path, drop)
    return np.roll(a, drop, 0), int(rim.sum()), int(drop)


if __name__ == "__main__":
    for clip in sys.argv[1:] or [*CLIPS, *MOVES]:
        os.makedirs(os.path.join(HERE, clip), exist_ok=True)
        notes = []
        for k, (take, i) in enumerate(picked(clip)):
            a, rim, drop = finished(os.path.join(HERE, take, f"f_{i:02d}.png"), clip in AIR or (clip, k) in AIR, clip in CLIPS)
            if (clip, k) in FACE:
                kind, x, y = FACE[clip, k]
                for j, row in enumerate(FACES[kind].split()):
                    for c, ink in enumerate(row):
                        if ink != ".":
                            a[y + j, x + c] = (*INKS[ink], 255)
            Image.fromarray(a).save(os.path.join(HERE, clip, f"f_{k:02d}.png"))
            notes.append((rim, drop))
        print(clip, "outline pixels closed, drop:", notes)
