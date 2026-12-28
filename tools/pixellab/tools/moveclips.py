"""Fuyuri's moves, from the PixelLab takes: python3 moveclips.py [MOVE ...]   (reads pxa/h02/<take>, writes pxa/h02/<move>)

Bare hands: 256 x 256, soles on row 243. Glaive (w0_...): 320 x 320, the same picture with PAD more pixels on top and on
the right for the blade, soles on row 307.

Each move names the drawings kept, one per pose of movekeys.py. PixelLab closes her fists, and aikido strikes with an
open hand: on the hit frames the fist is replaced by the open hand below, turned to follow her forearm.
"""
import json
import os
import sys

import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage as nd

from heldweapon import big, fist, glaive, outlined, over, sampled
from weaponclips import FLOOR, INK, PXA, body

SKIN = np.array([(251, 219, 180), (246, 186, 158), (240, 148, 134), (232, 116, 104), (170, 80, 82), (112, 50, 66)])
HAIR = (44, 32, 50, 255)
HAND = [list(map(int, r)) for r in (          # pointing right, seen from its back; 0 = empty, else a colour of SKIN
    "000222200000000",
    "112222222222000",
    "111222222333330",
    "111122444444433",
    "211122222222223",
    "222223344444430",
    "333333333333300",
    "004444000000000")]
FACES = {  # over her eyes and mouth: k ink, s skin, p its shade, d the dark of the mouth, w teeth, . as drawn
    "hurt": ("kksssssss.....", ".skkssssssskks", "..sskkssskksss", ".sskkssssskkss", ".sksssssssss..", "...sssssssss..", "...ssskkkss...",
             "...sskwwwks...", "...sskdddks...", "...ssskkkss..."),
    "dazed": ("sssssssss.....", ".sssssssssssss", ".sssssssssssss", ".kkkkksssskkks", ".sssssssssss..", "...sssssssss..", "...sssssssss..",
              "...sskkssss...", "...skddksss...", "....skksss...."),
}
INKS = {"k": (30, 12, 28), "s": (253, 217, 184), "p": (190, 66, 72), "d": (92, 10, 34), "w": (255, 246, 240)}
MOVES = {  # move: (take, drawing[, wrist, degrees upwards[, far: the darker hand, hair: in front of her hair, add: a hand PixelLab left out]]) for each frame
    "jab": [("jab_b2", 7), ("jab_b2", 8), ("jab_b2", 9, (197, 151), 40, "far"), ("jab_b2", 10, (199, 153), 36, "far"),
            ("jab_b2", 11, (185, 157), 36, "far"), ("jab_b2", 12), ("jab_b2", 13)],
    "jab2": [("jab2_b1", 7), ("jab2_b1", 8, (111, 132), 66, "hair"), ("jab2_b1", 9, (178, 160), -4), ("jab2_b1", 3, (181, 165), -8),
             ("jab2_b1", 11), ("jab2_b1", 12), ("jab2_b1", 13)],
    "ftilt": [("ftilt_a1", 0), ("ftilt_a1", 1), ("ftilt_a1", 4, (188, 161), 50), ("ftilt_a1", 11, (188, 161), 46), ("ftilt_a1", 12),
              ("ftilt_a1", 13)],
    "utilt": [("jab3wind_a1", 11), ("utilt_a2", 1), ("utilt_a2", 2), ("utilt_a2", 3), ("utilt_a2", 5), ("ftilt_a1", 13)],
    "dtilt": [("dtilt_a1", 7), ("dtilt_a1", 1), ("dtilt_a1", 2), ("dtilt_a1", 3), ("dtilt_a1", 11), ("dtilt_a1", 12), ("dtilt_a1", 6)],
    "dashattack": [("dashattack_a1", 7), ("dashattack_a1", 8), ("dashattack_a1", 9), ("dashattack_a1", 3), ("dashattack_a1", 11),
                   ("dashattack_a1", 12), ("dashattack_a1", 13)],
    "fsmash": [("fsmash_a1", 7), ("fsmash_a1", 8), ("fsmash_a1", 9, (204, 169), 6, "far"), ("fsmash_a1", 3, (204, 172), 2, "far"),
               ("fsmash_a1", 11), ("fsmash_a1", 12), ("fsmash_a1", 13)],
    "usmash": [("usmash_a1", 7), ("usmash_a1", 8), ("usmash_a1", 2, (99, 110), 72, "add"), ("usmash_a1", 3, (99, 111), 68, "add"),
               ("usmash_a1", 11), ("usmash_a1", 12), ("usmash_a1", 13)],
    "dsmash": [("dsmash_a1", 7), ("dsmash_a1", 8), ("dsmash_a1", 2, (188, 195), -8, "far"), ("dsmash_a1", 3, (171, 192), -10, "far"),
               ("dsmash_a1", 11, (163, 191), -10, "far"), ("dsmash_a1", 12), ("dsmash_a1", 13)],
    "nair": [("nair_a1", 7), ("nair_a1", 8), ("nair_a1", 9, (172, 149), 4, "far"), ("nair_a1", 10, (172, 154), -4, "far"), ("nair_a1", 11),
             ("nair_a1", 12), ("nair_a1", 13)],
    "fair": [("fair_a1", 7), ("fair_a1", 8), ("fair_a1", 9, (194, 159), -2, "far"), ("fair_a1", 10, (188, 175), -30, "far"), ("fair_a1", 11),
             ("fair_a1", 12), ("nair_a1", 13)],
    "bair": [("bair_a1", 7), ("bair_a1", 8), ("bair_a1", 9), ("bair_a1", 3), ("bair_a1", 4), ("bair_a1", 12), ("nair_a1", 13)],
    "uair": [("uair_a1", 7), ("uair_a1", 8), ("uair_a1", 9, (145, 100), 90, "far"), ("uair_a1", 10, (145, 100), 90, "far"), ("uair_a1", 11),
             ("uair_a1", 12), ("nair_a1", 13)],
    "dair": [("dair_b1", 7), ("dair_b2", 8), ("dair_b1", 9), ("dair_b1", 10), ("dair_b1", 11), ("dair_b1", 12), ("nair_a1", 13)],
    "run": [("run_a1", 8), ("run_a1", 1), ("run_a1", 2), ("run_a1", 3), ("run_a1", 12), ("run_a1", 5), ("run_a1", 6), ("run_a1", 7)],
    "jumpsquat": [("air_a2", 7)], "jump": [("air_a2", 8), ("air_a2", 9), ("air_a2", 10)], "fall": [("air_a2", 11), ("air_a2", 12)],
    "land": [("air_a2", 13), ("ward_a1", 7)],
    "shield": [("ward_a2", 8), ("ward_a2", 9)],
    "spotdodge": [("ward_a1", 3), ("ward_a1", 4), ("ward_a1", 12)], "airdodge": [("ward_a1", 13), ("air_a2", 10)],
    "roll": [("glide_a1", 7), ("glide_a1", 8), ("glide_a1", 9), ("glide_a2", 9), ("glide_a1", 4), ("glide_a1", 12)],
    "hurt": [("pain_a1", 0), ("pain_a1", 1), ("pain_a1", 2)], "airhurt": [("pain_a1", 10)], "dizzy": [("pain_a1", 5), ("pain_a1", 12), ("pain_a1", 5), ("pain_a1", 12), ("pain_a1", 5), ("pain_a1", 12)],
    "grabbed": [("pain_a1", 6)],
    "jab3": [("jab3wind_a1", 8), ("jab3wind_a1", 11), ("jab3_b2", 9), ("jab3_b2", 3), ("jab3_b2", 11), ("jab3_b2", 12), ("jab3_b2", 13)],
}
TRIM = {  # scraps of ribbon that PixelLab left beside a leg: boxes (x0, y0, x1, y1) or outlines to erase
    ("dtilt_a1", 7): [(156, 214, 172, 230)], ("dtilt_a1", 1): [(163, 221, 172, 231)], ("dtilt_a1", 11): [(175, 214, 186, 223), (178, 214, 186, 227)],
    ("dtilt_a1", 12): [(162, 214, 178, 231)], ("dtilt_a1", 6): [(156, 214, 172, 230)],
    ("dashattack_a1", 8): [(157, 211, 165, 230), (181, 198, 186, 210)],
    ("dashattack_a1", 11): [(170, 216, 181, 215, 185, 223, 180, 230, 170, 230), (191, 196, 204, 209)],
    ("usmash_a1", 8): [(166, 199, 173, 204)], ("usmash_a1", 12): [(56, 137, 68, 143)],
    ("dsmash_a1", 8): [(166, 206, 172, 203, 172, 226, 160, 230, 157, 226)], ("dsmash_a1", 12): [(165, 211, 173, 211, 173, 232, 160, 231, 160, 222)],
    ("nair_a1", 12): [(158, 183, 168, 183)], ("bair_a1", 12): [(133, 227, 139, 231)],
    ("air_a2", 13): [(150, 157, 171, 184)], ("run_a1", 6): [(146, 214, 151, 232)], ("glide_a1", 9): [(161, 227, 175, 242)],
    ("ftilt_a1", 4): [(112, 181, 119, 191), (189, 150, 204, 169)], ("ftilt_a1", 11): [(189, 150, 204, 169)],
}
AIR = "nair", "fair", "bair", "uair", "dair"          # these takes keep the height they were drawn at, and so do these drawings
FLYING = {("run_a1", 3), ("run_a1", 7), ("ward_a1", 13), ("pain_a1", 10), *(("air_a2", i) for i in range(8, 13))}
FEET = {  # a foot drawn flat, as on a floor: the hanging foot of another drawing, its box, and where that goes; below: what to erase
    k: [(("uair_a1", 8), (96, 225, 110, 242), (x, y), (x - 5, y, x + 17, 250))] for k, x, y in (
        (("uair_a1", 9), 97, 230), (("uair_a1", 10), 97, 230), (("uair_a1", 11), 96, 232), (("uair_a1", 12), 96, 232),
        (("air_a2", 8), 105, 229), (("air_a2", 9), 97, 230), (("air_a2", 11), 97, 232), (("air_a2", 12), 96, 231))}
FEET["air_a2", 8].append((("air_a2", 12), (141, 224, 160, 240), (127, 226), (125, 227, 148, 250)))
FELT = {**{("pain_a1", i): "hurt" for i in (0, 1, 2, 6, 10)}, ("pain_a1", 5): "dazed", ("pain_a1", 12): "dazed"}
SWAY = {"dizzy": (0, 4, 5, 0, -4, -5)}         # pixels her head leans, her feet stay
PAD = 64
# Glaive: (take, drawing, rear fist, front fist[, options]). angle: where the blade points, else from fist to fist; at:
# the front fist on the shaft; up: the edge leads upwards; head: the shaft passes behind her head; hidden: PixelLab hid
# this fist (0 rear, 1 front), it is drawn again; swing: the
# tassel drags behind the blade, in degrees; blot: a box of stray pixels to erase.
GLAIVE = {
    "w0_jab": [("w0_wind_a1", 7, (88, 176), (143, 169)), ("w0_wind_a1", 9, (105, 175), (158, 164)),
               ("w0_jab_a1", 9, (155, 161), (200, 158), dict(swing=-40)), ("w0_jab_a1", 10, (157, 163), (203, 160), dict(swing=-18)),
               ("w0_jab_a1", 11, (131, 165), (177, 164), dict(swing=14)), ("w0_jab_a1", 12, (118, 165), (163, 173)),
               ("w0_jab_a1", 13, (110, 165), (155, 182))],
    "w0_jab2": [("w0_wind_a1", 10, (141, 151), (97, 119), dict(head=1, swing=25)), ("w0_wind_a1", 12, (131, 151), (80, 123), dict(head=1, swing=10)),
                ("w0_jab2_a1", 3, (174, 189), (185, 160), dict(at=-34, swing=-60)), ("w0_jab2_a1", 10, (178, 186), (179, 177), dict(angle=-10, swing=-100)),
                ("w0_jab2_a1", 11, (163, 180), (170, 184), dict(angle=-15, swing=-25)), ("w0_jab2_a1", 12, (123, 168), (161, 181), dict(at=-32)),
                ("w0_jab2_a1", 13, (110, 165), (155, 183))],
    "w0_jab3": [("w0_jab3_b1", 7, (137, 155), (150, 153), dict(angle=270, at=-20)), ("w0_jab3_b1", 0, (137, 155), (150, 153), dict(angle=195, at=-20)),
                ("w0_jab3_b1", 7, (137, 155), (150, 153), dict(angle=80, at=-20)),
                ("w0_jab3_b1", 8, (105, 186), (149, 197), dict(up=1, hidden=1, blot=(78, 104, 95, 124))),
                ("w0_jab3_b1", 2, (153, 176), (194, 149), dict(up=1, swing=-30)), ("w0_jab3_b1", 10, (150, 168), (188, 133), dict(up=1, swing=-12)),
                ("w0_jab3_b1", 11, (135, 167), (177, 150), dict(up=1, swing=15)), ("w0_jab3_b1", 12, (120, 165), (162, 169), dict(up=1)),
                ("w0_jab3_b1", 13, (110, 165), (155, 183))],
}
STAMPS = ("w0_jab_a1", 12, (118, 165)), ("w0_jab2_a1", 12, (161, 181))   # a clean near fist, a clean far fist
FISTS = {  # a round stump: the fist of the same pose in the other take, and where it is
    ("jab_b2", 8): ("jab_b1", 8, (109, 178)), ("jab_b2", 9): ("jab_b1", 9, (112, 183)),
    ("jab_b2", 10): ("jab_b1", 10, (107, 184)), ("jab_b2", 11): ("jab_b1", 11, (114, 178)),
}
_art = np.zeros((256, 256), int)
_art[:len(HAND), :len(HAND[0])] = HAND
_art = big(_art)


def open_hand(wrist, angle, far):
    t = np.radians(angle)

    def to_art(X, Y):
        dx, dy = X - wrist[0], Y - wrist[1]
        return dx * np.cos(t) - dy * np.sin(t), 4 + dx * np.sin(t) + dy * np.cos(t)
    return outlined(sampled(_art, SKIN[[1, 2, 3, 4, 5, 5]] if far else SKIN, 256, to_art))


def trimmed(b, shapes):
    """The picture without these shapes, its outline closed again where they touched it."""
    m = Image.new("1", b.shape[1::-1])
    for s in shapes:
        (ImageDraw.Draw(m).rectangle if len(s) == 4 else ImageDraw.Draw(m).polygon)(s, fill=1)
    gone = np.asarray(m) & (b[:, :, 3] > 0)
    b[gone] = 0
    b[nd.binary_dilation(gone) & (b[:, :, 3] > 0), :3] = INK
    return b


def degreyed(b):
    """PixelLab leaves olive grey patches, a colour she does not have: they take the colour around them."""
    c = b[:, :, :3].astype(int)
    grey = (b[:, :, 3] > 0) & (abs(c[:, :, 0] - c[:, :, 1]) < 24) & (c[:, :, 0] >= c[:, :, 2]) & (abs(c.sum(2) - 320) < 110)
    lab, n = nd.label(b[:, :, 3] == 0)
    grey |= np.isin(lab, 1 + np.nonzero(nd.sum(lab > 0, lab, range(1, n + 1)) < 4)[0])            # and pinholes: the same
    b[grey, 3] = 255
    known = (b[:, :, 3] > 0) & ~grey
    b[:, :, :3] = b[(*nd.distance_transform_edt(~known, return_distances=False, return_indices=True), )][:, :, :3]
    b[b[:, :, 3] == 0] = 0
    return b


def faced(b, kind):
    """Another face. PixelLab gives her the same one in every drawing: find it, then draw over it."""
    model, d = body("pain_a1", 0)
    model = np.roll(model, -d, 0)[133:147, 109:125, :3].astype(int)
    at = min(((y, x) for y in range(95, 165) for x in range(85, 165)),
             key=lambda p: abs(b[p[0]:p[0] + 14, p[1]:p[1] + 16, :3].astype(int) - model).sum())
    for y, row in enumerate(FACES[kind]):
        for x, c in enumerate(row):
            if c != ".":
                b[at[0] + 3 + y, at[1] + 1 + x, :3] = INKS[c]
    return b


def frame(take, i, wrist=None, angle=0, where=""):
    b, drop = body(take, i)
    if take.split("_")[0] in AIR or (take, i) in FLYING:
        b, drop = np.roll(b, -drop, 0), 0
    for source, (x0, y0, x1, y1), (x, y), (a0, b0, a1, b1) in FEET.get((take, i), []):
        foot, d = body(*source)
        foot = np.roll(foot, -d, 0)[y0:y1, x0:x1]
        b[b0:b1, a0:a1] = 0
        b[y:y + y1 - y0, x:x + x1 - x0] = over(foot, b[y:y + y1 - y0, x:x + x1 - x0])
    b = degreyed(trimmed(b, TRIM.get((take, i), [])))
    if (take, i) in FISTS:
        other, j, at = FISTS[take, i]
        b = over(fist(body(other, j)[0], at, 8), b)
    if (take, i) in FELT:
        b = faced(b, FELT[take, i])
    if wrist:                                 # the fist is all there is past the wrist, but the sleeve under it stays
        wrist = np.add(wrist, (0, drop))
        y, x = np.mgrid[:256, :256] - wrist[::-1, None, None]
        t = np.radians(angle)
        hand = open_hand(wrist, angle, where == "far")
        if where == "add":
            pass
        elif where != "hair":
            b[(x * np.cos(t) - y * np.sin(t) > 0) & (x * np.sin(t) + y * np.cos(t) < 7) & (np.hypot(x, y) < 20)] = 0
        else:
            b[(fist(b, wrist + 8 * np.array([np.cos(t), -np.sin(t)]), 11)[:, :, 3] > 0)] = HAIR
        b = over(hand, b)
        lab, n = nd.label(b[:, :, 3], np.ones((3, 3)))
        b[lab != 1 + np.argmax(nd.sum(b[:, :, 3] > 0, lab, range(1, n + 1)))] = 0     # crumbs of the fist
    return b.astype(np.uint8)


def armed(take, i, rear, front, o={}):
    b, _ = body(take, i)
    if "blot" in o:
        x0, y0, x1, y1 = o["blot"]
        b[y0:y1, x0:x1] = 0
    fists = []
    for k, p in enumerate((rear, front)):
        if o.get("hidden") == k:
            t, j, q = STAMPS[k]
            p, b0 = np.subtract(p, q), fist(body(t, j)[0], q)
            fists.append(np.roll(b0, (p[1], p[0]), (0, 1)))
        else:
            fists.append(fist(b, p, 9))
    d = np.subtract(front, rear)
    wide = lambda a: np.pad(a, ((PAD, 0), (0, PAD), (0, 0)))
    g = glaive(o.get("angle", np.degrees(np.arctan2(-d[1], d[0]))), np.add(front, (0, PAD)), o.get("at", min(np.hypot(*d) - 77, -18)),
               256 + PAD, flip="up" in o, swing=o.get("swing", 0))
    out = over(g, wide(b))
    if "head" in o:
        nose = next(j for j in json.load(open(f"{PXA}/skel/{take.rsplit('_', 1)[0]}.json"))["frames"][i] if j["label"] == "NOSE")
        y, x = np.mgrid[:256, :256]
        head = np.hypot((x - nose["x"] * 256 + 7) / 23, (y - nose["y"] * 256 + 13) / 25) < 1
        out = over(wide(np.where(head[:, :, None], b, 0)), out)
    for f in fists[::-1]:
        out = over(wide(f), out)
    return out.astype(np.uint8)


if __name__ == "__main__":
    for m in sys.argv[1:] or [*MOVES, *GLAIVE]:
        make, specs = (armed, GLAIVE[m]) if m in GLAIVE else (frame, MOVES[m])
        os.makedirs(os.path.join(PXA, m), exist_ok=True)
        for n, spec in enumerate(specs):
            f = make(*spec)
            if m in SWAY:
                f = np.stack([np.roll(row, round(SWAY[m][n] * (FLOOR - y) / 130), 0) for y, row in enumerate(f)])
            y, x = np.nonzero(f[:, :, 3])
            assert (y.max() == FLOOR + (PAD if m in GLAIVE else 0) or specs[n][:2] in FLYING or m in AIR and y.max() < FLOOR + 5) and y.min() > 0 and 0 < x.min() and x.max() < len(f) - 1, (m, n)
            Image.fromarray(f).save(os.path.join(PXA, m, f"f_{n:02d}.png"))
        print(m, len(specs))
