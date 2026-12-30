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

from heldweapon import big, bundle, fist, glaive, outlined, over, sampled, slip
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
    "run": [("lowrun_a1", 8), ("lowrun_a1", 9), ("lowrun_a1", 10), ("lowrun_a1", 11), ("lowrun_a1", 12), ("lowrun_a1", 13), ("lowrun_a1", 6), ("lowrun_a1", 7)],
    "jumpsquat": [("air_a2", 7)], "jump": [("air_a2", 8), ("air_a2", 9), ("air_a2", 10)], "fall": [("air_a2", 11), ("air_a2", 12)],
    "land": [("air_a2", 13), ("ward_a1", 7)],
    "shield": [("ward_a2", 8), ("ward_a2", 9)],
    "spotdodge": [("ward_a1", 3), ("ward_a1", 4), ("ward_a1", 12)], "airdodge": [("ward_a1", 13), ("air_a2", 10)],
    "roll": [("glide_a1", 7), ("glide_a1", 8), ("glide_a1", 9), ("glide_a2", 9), ("glide_a1", 4), ("glide_a1", 12)],
    "hurt": [("pain_a1", 0), ("pain_a1", 1), ("pain_a1", 2)], "airhurt": [("pain_a1", 10)], "dizzy": [("pain_a1", 5), ("pain_a1", 12), ("pain_a1", 5), ("pain_a1", 12), ("pain_a1", 5), ("pain_a1", 12)],
    "grabbed": [("pain_a1", 6)],
    "tumble": [("down_a1", 7), ("down_a1", 8)] * 4, "knockdown": [("down_a1", 8)] + [("down_a1", 10)] * 3,
    "getup": [("down_a1", 10), ("down_a1", 11), ("down_a1", 12), ("down_a1", 13), ("ward_a1", 7)],
    "ledge": [("hang_a1", 7)] * 4, "climb": [("hang_a1", 7), ("hang_a1", 9), ("hang_a1", 3), ("hang_a2", 11), ("ward_a1", 7)],
    "ledgeattack": [("hang_a2", 3), ("hang_a2", 11), ("hang_a1", 13), ("hang_a1", 6), ("dtilt_a1", 12), ("dtilt_a1", 6)],
    "grab": [("throwb_a1", 7), ("throwa_a2", 7), ("throwa_a2", 1), ("throwb_a2", 13)], "hold": [("throwa_a2", 1), ("throwa_a2", 8)],
    "pummel": [("throwa_a2", 8), ("throwa_a1", 9), ("throwa_a1", 2), ("throwa_a2", 1)],
    "fthrow": [("throwa_a2", 3), ("throwa_a1", 3), ("throwa_a2", 11), ("throwa_a1", 4), ("throwa_a2", 1), ("throwb_a2", 13)],
    "bthrow": [("throwb_a1", 7), ("throwb_a1", 1), ("throwb_a1", 2), ("throwb_a1", 8), ("throwa_a2", 3), ("throwb_a2", 13)],
    "uthrow": [("throwa_a2", 8), ("throwb_a1", 12), ("throwa_a1", 6), ("throwa_a1", 13), ("throwb_a2", 13)],
    "dthrow": [("throwb_a1", 3), ("throwb_a1", 10), ("throwb_a2", 11), ("throwb_a1", 12), ("throwb_a1", 5), ("down_a1", 13)],
    "nspecial": [("skilla_a1", 8), ("skilla_a1", 8), ("skilla_a1", 9, (197, 148), 14, "far"), ("skilla_a1", 10, (202, 152), 8, "far"), ("jab_b2", 12), ("jab_b2", 13)],
    "sspecial": [("glide_a1", 7), ("glide_a1", 9), ("glide_a2", 9), ("throwa_a1", 8, (180, 153), 20, "far"), ("throwa_a1", 1, (180, 153), 16, "far"), ("jab_b2", 12), ("jab_b2", 13)],
    "uspecial": [("usmash_a1", 8), ("air_a1", 8), ("air_a1", 10), ("air_a1", 11), ("air_a1", 12)],
    "dspecial": [("skilla_a1", 7, (155, 164), 30), ("skilla_a2", 7, (155, 164), 34), ("skillb_a1", 8, (179, 163), 8), ("skillb_a1", 9, (175, 177), -28), ("jab2_b1", 12), ("jab2_b1", 13)],
    "ultimate": [("spirita_a1", 7), ("spirita_a1", 8), ("spirita_a1", 2), ("spirita_a1", 3), ("ultfix_a1", 9), ("ultfix_a1", 3), ("spirita_a1", 5), ("spirita_a2", 13),
                 ("spiritb_a1", 7), ("ultfix_a1", 7, (202, 177), 64), ("ultfix_a1", 8, (207, 182), 64), ("spiritb_a1", 3, (184, 173), 52), ("spiritb_a1", 11), ("spiritb_a1", 12), ("jab_b2", 13)],
    "w1_ultimate": [("skillc_a1", 0), ("skillc_a1", 1), ("skillc_a2", 2), ("skillc_a2", 9), ("skillc_a2", 3), ("skillc_a2", 10), ("skillc_a2", 4), ("skillc_a2", 11)],
    "victory": [("throwb_a2", 7), ("throwb_a2", 13), ("skillc_a2", 12), ("skillc_a2", 6), ("skillc_a2", 13), ("skillc_a2", 12), ("throwb_a2", 13)],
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
    ("down_a1", 10): [(110, 160, 130, 160, 142, 185, 139, 200, 128, 200, 120, 185)], **{("hang_a1", i): [(134, 178, 149, 175, 149, 198, 139, 198, 139, 191, 134, 186)] for i in (6, 13)}, ("hang_a2", 11): [(92, 118, 98, 129)], ("throwb_a1", 12): [(138, 227, 151, 240)],
    ("throwa_a2", 11): [(122, 161, 136, 172), (80, 135, 88, 148)], ("throwa_a1", 4): [(164, 184, 179, 183, 179, 193, 167, 194)],
    ("throwa_a1", 1): [(183, 157, 200, 165)], ("throwa_a1", 8): [(183, 157, 200, 165)], ("skillb_a2", 11): [(157, 212, 164, 223)],
    ("spiritb_a1", 7): [(177, 189, 188, 199)], ("spiritb_a1", 3): [(161, 187, 168, 189, 178, 188, 180, 186, 188, 186, 188, 196, 172, 195, 166, 192)], ("ultfix_a1", 8): [(206, 184, 214, 185)],
    ("ftilt_a1", 4): [(112, 181, 119, 191), (189, 150, 204, 169)], ("ftilt_a1", 11): [(189, 150, 204, 169)],
}
AIR = "nair", "fair", "bair", "uair", "dair"          # these takes keep the height they were drawn at, and so do these drawings
FLYING = {("run_a1", 3), ("run_a1", 7), ("lowrun_a1", 11), ("lowrun_a1", 7), ("ward_a1", 13), ("pain_a1", 10), *((t, i) for t in ("air_a1", "air_a2") for i in range(8, 13)), ("down_a1", 7), ("down_a1", 8),
          ("hang_a1", 3), ("hang_a1", 7), ("hang_a1", 9), ("hang_a2", 3)}
FEET = {  # a foot drawn flat, as on a floor: the hanging foot of another drawing, its box, and where that goes; below: what to erase
    k: [(("uair_a1", 8), (96, 225, 110, 242), (x, y), (x - 5, y, x + 17, 250))] for k, x, y in (
        (("uair_a1", 9), 97, 230), (("uair_a1", 10), 97, 230), (("uair_a1", 11), 96, 232), (("uair_a1", 12), 96, 232),
        (("air_a2", 8), 105, 229), (("air_a2", 9), 97, 230), (("air_a2", 11), 97, 232), (("air_a2", 12), 96, 231), (("hang_a1", 7), 98, 228))}
FEET["air_a2", 8].append((("air_a2", 12), (141, 224, 160, 240), (127, 226), (125, 227, 148, 250)))
FEET.update({("air_a1", i): [(("uair_a1", 8), (96, 225, 110, 242), (x, 229), (x - 5, 229, x + 17, 250))] for i, x in ((8, 104), (11, 98), (12, 98))})
FEET["glaivec_a1", 12] = [(("uair_a1", 8), (96, 225, 110, 242), (101, 225), (96, 225, 119, 250))]
FEET["glaivec_a1", 13] = [(("uair_a1", 8), (96, 225, 110, 242), (102, 225), (97, 225, 120, 250))]
FELT = {**{("pain_a1", i): "hurt" for i in (0, 1, 2, 6, 10)}, ("pain_a1", 5): "dazed", ("pain_a1", 12): "dazed"}
SWAY = {"dizzy": (0, 4, 5, 0, -4, -5)}         # pixels her head leans, her feet stay
SWING = {"ledge": (0, 2, 3, 1)}                # pixels her feet swing, her hand on the ledge stays
LIFT = {"knockdown": (0, -6, 1, -6), "getup": (-6, 0, 0, 0, 0)}   # she bounces once on her back; her sleeve lies nearer to us
SPIN = {"tumble": (0, 0, 1, 1, 2, 2, 3, 3)}    # quarter turns backwards round her belt: no pixel is redrawn
BELT = {("down_a1", 7): (113, 171), ("down_a1", 8): (112, 200)}
PAINT = {  # eyes shut, mouth open, on the faces that lie too far back for FACES: colour of INKS, then its pixels
    ("down_a1", 7): dict(s="90,140 91,140 90,142 91,142 92,142 90,143 91,143 92,143 98,140 99,140 100,140 98,141 99,141 100,141 95,146",
                         k="90,141 91,141 92,141 93,140 98,139 99,139 100,139 96,145 98,145", d="97,145 96,146 97,146"),
    ("down_a1", 8): dict(s="79,184 80,184 81,185 81,186 81,187 80,188 81,188 86,180 84,182 85,182 86,182 86,187 86,188 85,188 87,188",
                         k="80,185 80,186 80,187 79,188 84,181 85,181 86,181 88,185 87,187", d="88,186 87,186"),
    ("down_a1", 10): dict(s="81,209 81,210 83,210 81,211 83,211 81,212 83,212 78,217 79,217 78,218 79,218 78,219 77,219 79,220 78,220 85,215 83,219 84,219 83,218",
                          k="82,209 82,210 82,211 82,212 79,216 80,217 80,218 79,219 85,216 84,218", d="85,217 84,217"),
    ("skillc_a2", 13): dict(s="138,147 139,147 140,147 141,147 142,147 143,147 138,148 143,148 139,149 140,149 141,149 142,149",
                            k="138,149 139,148 140,148 141,148 142,148 143,149"),  # her wink, for the victory
}
PAD = 64
# Glaive: (take, drawing, rear fist, front fist[, options]). angle: where the blade points, else from fist to fist; at:
# the front fist on the shaft; up: the edge leads upwards; head: the shaft passes behind her head; hidden: PixelLab hid
# this fist (0 rear, 1 front), it is drawn again (stamp: from the other model); swing: the tassel drags behind the blade,
# in degrees; blot: a box of stray pixels to erase; cover: an outline of her sleeve, the shaft passes behind it; air: keeps
# the height it was drawn at; turned: her back to us, in a spin. No rear fist: her sleeve hides it.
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
    "w0_ftilt": [("glaivea_a1", 8, None, (114, 196), dict(angle=196, at=-30, up=1, swing=-55)),
                 ("glaivea_a1", 9, None, (185, 167), dict(angle=8, at=-30, up=1, swing=-50, cover=(134, 160, 182, 158, 184, 172, 166, 199, 146, 198, 134, 178))),
                 ("glaivea_a2", 3, None, (185, 161), dict(angle=18, at=-30, up=1, swing=-15, cover=(134, 152, 181, 150, 183, 168, 168, 192, 148, 192, 134, 172))),
                 ("glaivea_a1", 11, (120, 194), (160, 186), dict(swing=10)), ("w0_jab_a1", 13, (110, 165), (155, 182))],
    "w0_utilt": [("glaivea_a1", 8, None, (114, 196), dict(angle=-14, at=-46, up=1)), ("glaivea_a1", 11, (120, 194), (160, 186), dict(up=1, swing=-40)),
                 ("glaivea_a1", 12, (135, 172), (172, 145), dict(up=1, swing=-40)),
                 ("glaivea_a1", 13, (151, 157), (163, 113), dict(up=1, swing=-25, hidden=1, blot=(153, 96, 174, 118))),
                 ("glaiveb_a1", 7, (149, 158), (160, 108), dict(up=1, swing=-8)), ("w0_jab_a1", 13, (110, 165), (155, 182))],
    "w0_dtilt": [("glaiveb_a1", 8, (148, 178), (86, 200), dict(hidden=1, stamp=0, angle=197, at=-22, up=1, swing=-60)),
                 ("glaiveb_a1", 9, None, (170, 208), dict(angle=-2, at=-34, up=1, swing=-50, hidden=1, stamp=0, cover=(118, 176, 150, 172, 168, 200, 166, 212, 128, 214))),
                 ("glaiveb_a1", 10, None, (170, 207), dict(angle=6, at=-34, up=1, swing=-15, hidden=1, stamp=0, cover=(118, 176, 150, 172, 168, 200, 166, 212, 128, 214))),
                 ("glaivea_a1", 11, (120, 194), (160, 186)), ("w0_jab_a1", 13, (110, 165), (155, 182))],
    "w0_nair": [("glaiveb_a1", i, None, p, dict(angle=a, at=-24, swing=a - 200, air=1, head=1)) for i, p, a in (
        (11, (147, 166), 45), (12, (161, 171), -10), (13, (156, 165), -60), (12, (161, 171), -122), (11, (147, 166), 180), (12, (161, 171), 118),
        (13, (156, 165), 58), (13, (156, 165), -8))],
    "w0_fair": [("glaivec_a1", 7, (172, 113), (97, 126), dict(head=1, hidden=0, stamp=1, swing=15, air=1)),
                ("glaivec_a1", 8, None, (173, 159), dict(angle=62, at=-52, swing=-110, air=1, cover=(122, 135, 168, 143, 170, 166, 134, 168, 122, 150))),
                ("glaivec_a1", 2, None, (175, 162), dict(angle=-6, at=-40, swing=-130, air=1, cover=(122, 135, 168, 146, 170, 170, 134, 172, 122, 150))),
                ("glaivec_a1", 9, None, (166, 178), dict(angle=-30, at=-50, swing=-50, air=1, cover=(118, 142, 150, 145, 165, 172, 158, 188, 134, 184, 122, 170))),
                ("glaivec_a1", 9, None, (166, 178), dict(angle=-35, at=-50, swing=-5, air=1, cover=(118, 142, 150, 145, 165, 172, 158, 188, 134, 184, 122, 170))),
                ("glaiveb_a1", 13, None, (156, 165), dict(angle=-25, at=-40, air=1))],
    "w0_uspecial": [("glaivec_a2", 11, None, (105, 202), dict(angle=192, at=-24, up=1, swing=-60)), ("glaiveb_a1", 11, None, (147, 166), dict(angle=-42, at=-34, up=1, swing=-50, air=1, head=1)),
                    ("glaivec_a1", 12, (153, 150), (162, 103), dict(up=1, swing=-30, air=1)), ("glaivec_a1", 13, (151, 153), (157, 103), dict(up=1, air=1)),
                    ("glaiveb_a1", 12, None, (161, 171), dict(angle=165, at=-24, up=1, swing=-175, air=1, head=1)), ("glaiveb_a1", 11, None, (147, 166), dict(angle=238, at=-24, up=1, swing=-102, air=1)),
                    ("glaiveb_a1", 12, None, (161, 171), dict(angle=310, at=-24, up=1, swing=-30, air=1, head=1)), ("glaiveb_a1", 13, None, (156, 165), dict(angle=12, at=-34, up=1, swing=-20, air=1))],
    "w0_nspecial": [("w0_jab3_b1", i % 2 * 7, (137, 155), (150, 153), dict(angle=(60 - 45 * i) % 360, at=-20, head=1, swing=(60 - 45 * i) % 360 - 200)) for i in range(8)] + [
        ("w0_jab_a1", 11, (131, 165), (177, 164), dict(swing=14)), ("w0_jab_a1", 13, (110, 165), (155, 182))],
    "w0_sspecial": [("w0_wind_a1", 7, (88, 176), (143, 169)), ("w0_wind_a1", 9, (105, 175), (158, 164), dict(swing=20)),
                    ("glide_a1", 9, None, (194, 188), dict(angle=3, at=-45, swing=-60)), ("glide_a2", 9, None, (194, 188), dict(angle=2, at=-45, swing=-35)),
                    ("glaivea_a1", 11, (120, 194), (160, 186), dict(swing=10)), ("w0_jab_a1", 13, (110, 165), (155, 182))],
    "w0_dspecial": [("w0_wind_a1", 10, (141, 151), (97, 119), dict(head=1, swing=25)), ("w0_wind_a1", 12, (131, 151), (80, 123), dict(head=1, swing=10)),
                    ("w0_jab2_a1", 3, (174, 189), (185, 160), dict(at=-34, swing=-60)), ("w0_jab2_a1", 10, (178, 186), (179, 177), dict(angle=-45, at=-28, swing=-100, head=1)),
                    ("w0_jab2_a1", 11, (163, 180), (170, 184), dict(angle=-45, at=-24, swing=-20, head=1)), ("w0_jab2_a1", 12, (123, 168), (161, 181), dict(at=-32)),
                    ("w0_jab2_a1", 13, (110, 165), (155, 183))],
    "w0_ultimate": [("moona_a1", 7, None, (74, 186), dict(angle=189, at=-8, up=1, hidden=1, stamp=0, head=1)),
                    ("moona_a1", 8, None, (194, 187), dict(angle=2, at=-34, swing=-60, cover=(150, 166, 192, 180, 188, 197, 150, 198))),
                    ("moona_a1", 2, None, (71, 194), dict(angle=203, at=-14, up=1, swing=-40, head=1)),
                    ("ultfix_a1", 4, (135, 198), (195, 152), dict(up=1, swing=-40)), ("ultfix_a1", 12, (141, 187), (183, 126), dict(up=1, swing=-15)),
                    ("moona_a1", 4, (147, 173), (167, 187), dict(angle=75, at=-34, swing=-50, air=1, blot=(172, 180, 184, 194))),
                    ("moona_a1", 12, None, (175, 191), dict(angle=-6, at=-34, swing=-60, blot=(176, 196, 188, 208), cover=(132, 170, 172, 184, 172, 200, 134, 204))),
                    ("moona_a1", 13, None, (99, 196), dict(angle=203, at=-14, up=1, head=1)),
                    ("ultfix_a2", 13, None, (106, 174), dict(angle=215, at=-30, up=1, swing=30)),
                    ("moonb_a1", 7, None, (76, 134), dict(angle=140, at=-24, air=1, head=1)),
                    ("moonb_a1", 8, None, (170, 172), dict(angle=-50, at=-30, swing=-110, air=1, cover=(118, 136, 150, 134, 168, 158, 168, 172, 124, 172))),
                    ("moonb_a1", 9, None, (177, 205), dict(angle=-30, at=-18, swing=-60, cover=(132, 172, 160, 176, 176, 200, 172, 214, 136, 216))),
                    ("moonb_a1", 10, None, (182, 194), dict(angle=-30, at=-18, swing=-50, head=1, cover=(128, 178, 160, 182, 172, 198, 166, 214, 132, 220))),
                    ("moonb_a1", 11, None, (155, 187), dict(angle=-26, at=-30, swing=20, cover=(112, 170, 126, 162, 150, 182, 148, 214, 122, 212))),
                    ("moonb_a1", 12, (128, 173), (166, 178), dict(swing=10)), ("w0_jab_a1", 13, (110, 165), (155, 182))],
}
# Talismans: (take, drawing, options). near: the fist that holds the bundle, else it hangs from her belt; swing: its
# sway; slips: the papers in a hand, that fist first, then (degrees, foot) of each; air: keeps the height it was drawn at
PAPERS = {
    "w1_nspecial": [("skilla_a1", 8, dict(near=(96, 183), slips=((124, 164), (22, (128, 161))))), ("skilla_a2", 8, dict(near=(96, 183), slips=((124, 164), (22, (128, 161))), swing=-4)),
                    ("skilla_a1", 9, dict(near=(88, 159), swing=-22)), ("skilla_a1", 10, dict(near=(88, 159), swing=-8)),
                    ("skilla_a1", 1, dict(near=(96, 183), swing=8)), ("jab_b2", 13, {})],
    "w1_sspecial": [("jab2_a1", 7, dict(slips=((91, 136), (142, (88, 131)), (117, (90, 130)), (92, (92, 130))))), ("skillb_a1", 8, dict(belt=(124, 172), swing=-18)),
                    ("skillb_a1", 9, dict(belt=(124, 172), swing=-8)), ("skillb_a1", 3, dict(belt=(120, 172), swing=10)), ("jab2_b1", 13, dict(swing=4))],
    "w1_uspecial": [("skillb_a2", 11, dict(belt=(114, 186))), *(("skillb_a1", i, dict(near=p, swing=w, air=1)) for i, p, w in ((5, (77, 160), 14), (6, (70, 150), 8), (12, (77, 160), -4), (13, (70, 150), -10)))],
    "w1_jab": [("jab_b2", 7, dict(near=(109, 176), slips=((134, 153), (70, (135, 149))), swing=6)), ("jab_b2", 8, dict(near=(106, 177), slips=((159, 146), (74, (160, 142))), swing=10)),
               ("jab_b2", 9, dict(near=(109, 182), slips=((200, 148), (28, (204, 146))), swing=-22)), ("jab_b2", 10, dict(near=(106, 183), slips=((202, 150), (22, (206, 148))), swing=-10)),
               ("jab_b2", 11, dict(near=(112, 177), slips=((188, 154), (40, (191, 152))), swing=6)), ("jab_b2", 12, dict(near=(120, 167), swing=4)), ("jab_b2", 13, {})],
    "w1_jab2": [("jab2_b1", 7, dict(belt=(112, 173), swing=6)), ("jab2_b1", 8, dict(belt=(113, 175), slips=((111, 127), (106, (110, 122))), swing=10)),
                ("jab2_b1", 9, dict(belt=(131, 177), slips=((182, 160), (2, (187, 160))), swing=-20)), ("jab2_b1", 3, dict(belt=(136, 180), slips=((186, 165), (-4, (191, 165))), swing=-10)),
                ("jab2_b1", 11, dict(belt=(130, 178), slips=((169, 184), (-24, (173, 186))), swing=8)), ("jab2_b1", 12, dict(belt=(116, 178), swing=4)), ("jab2_b1", 13, {})],
    "w1_jab3": [("jab3wind_a1", 8, dict(belt=(108, 182), slips=((156, 157), (78, (157, 151))), swing=6)), ("jab3wind_a1", 11, dict(belt=(114, 190), slips=((165, 164), (78, (166, 158))), swing=10)),
                ("jab3_b2", 9, dict(belt=(124, 188), slips=((171, 167), (66, (173, 161))), swing=-16)), ("jab3_b2", 3, dict(belt=(130, 184), slips=((197, 147), (58, (200, 141)), (10, (197, 162))), swing=-20)),
                ("jab3_b2", 11, dict(belt=(139, 178), slips=((203, 137), (58, (206, 131)), (10, (207, 151))), swing=-8)), ("jab3_b2", 12, dict(belt=(131, 180), swing=8)), ("jab3_b2", 13, dict(belt=(117, 178)))],
    "w1_nair": [("nair_a1", 7, dict(near=(121, 172), air=1)), ("nair_a1", 8, dict(near=(127, 174), swing=10, air=1)),
                ("nair_a1", 9, dict(near=(66, 160), slips=((177, 149), (4, (182, 149))), swing=-40, air=1)), ("nair_a1", 10, dict(near=(72, 167), slips=((177, 155), (-2, (182, 155))), swing=-24, air=1)),
                ("nair_a1", 11, dict(near=(77, 172), slips=((176, 162), (-10, (181, 163))), swing=-8, air=1)), ("nair_a1", 12, dict(near=(86, 177), swing=6, air=1)), ("nair_a1", 13, dict(near=(109, 174), swing=4, air=1))],
    "w1_dspecial": [("skilla_a1", 4, dict(near=(96, 183), slips=((161, 117), (78, (159, 113))))), ("skilla_a1", 12, dict(near=(110, 189), swing=-25)),
                    ("skilla_a1", 12, dict(near=(110, 189), swing=8)), ("ward_a1", 7, dict(swing=6))],
}
CARRY = {f"w{w}_{m}": {} for w in (0, 1) for m in ("run", "jumpsquat", "jump", "fall", "land", "shield", "spotdodge", "airdodge", "roll", "hurt",
                                                   "airhurt", "getup", "dashattack", "ledgeattack")}   # drawing: options, as above
CARRY["w0_fall"] = CARRY["w0_airhurt"] = {"all": dict(head=1)}          # across her shoulders, behind her neck
CARRY["w0_getup"], CARRY["w1_getup"] = {0: None}, {0: None, 1: dict(swing=-64)}     # on her back, her hands are empty
CARRY["w1_ledgeattack"] = {1: dict(swing=48), 2: dict(swing=-52), 3: dict(swing=-46), 4: dict(swing=-12)}
CARRY["w0_dashattack"] = {n: dict(up=1) for n in range(1, 5)}
CARRY["w0_ledgeattack"] = {0: dict(angle=-6), 1: dict(angle=-5)}
STAMPS = ("w0_jab_a1", 12, (118, 165)), ("w0_jab2_a1", 12, (161, 181))   # a clean near fist, a clean far fist
FISTS = {  # a round stump: the fist of the same pose in the other take, and where it is
    ("jab_b2", 8): ("jab_b1", 8, (109, 178)), ("jab_b2", 9): ("jab_b1", 9, (112, 183)),
    ("jab_b2", 10): ("jab_b1", 10, (107, 184)), ("jab_b2", 11): ("jab_b1", 11, (114, 178)),
}
_art = np.zeros((256, 256), int)
_art[:len(HAND), :len(HAND[0])] = HAND
_art = big(_art)


def toned(a):
    """PixelLab draws the poses a little paler than the guard: the same blacks and whites again. For the game and the previews."""
    lut = np.interp(np.arange(256), [0, 22, 41, 72, 119, 160, 201, 231, 255], [0, 10, 33, 69, 121, 169, 214, 241, 255])
    a = a.copy()
    a[:, :, :3] = lut[a[:, :, :3]].round()
    return a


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


def cleaned(b, take, i):
    for source, (x0, y0, x1, y1), (x, y), (a0, b0, a1, b1) in FEET.get((take, i), []):
        foot, d = body(*source)
        foot = np.roll(foot, -d, 0)[y0:y1, x0:x1]
        b[b0:b1, a0:a1] = 0
        b[y:y + y1 - y0, x:x + x1 - x0] = over(foot, b[y:y + y1 - y0, x:x + x1 - x0])
    return degreyed(trimmed(b, TRIM.get((take, i), [])))


def frame(take, i, wrist=None, angle=0, where=""):
    b, drop = body(take, i)
    if take.split("_")[0] in AIR or (take, i) in FLYING:
        b, drop = np.roll(b, -drop, 0), 0
    b = cleaned(b, take, i)
    if (take, i) in FISTS:
        other, j, at = FISTS[take, i]
        b = over(fist(body(other, j)[0], at, 8), b)
    for ink, dots in PAINT.get((take, i), {}).items():
        for dot in dots.split():
            x, y = map(int, dot.split(","))
            b[y + drop, x, :3] = INKS[ink]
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
    if wrist is not None or (take, i) in FEET:
        lab, n = nd.label(b[:, :, 3], np.ones((3, 3)))
        b[lab != 1 + np.argmax(nd.sum(b[:, :, 3] > 0, lab, range(1, n + 1)))] = 0     # crumbs of the fist or of the foot
    return b.astype(np.uint8)


def armed(take, i, rear, front, o={}):
    b, drop = body(take, i)
    if not take.startswith("w0_"):
        b = np.roll(b, -drop, 0) if "air" in o else b
        b = cleaned(b, take, i)
    if "blot" in o:
        x0, y0, x1, y1 = o["blot"]
        b[y0:y1, x0:x1] = 0
    fists = []
    for k, p in enumerate((rear, front)):
        if p is None:
            continue
        if o.get("hidden") == k:
            t, j, q = STAMPS[o.get("stamp", k)]
            p, b0 = np.subtract(p, q), fist(body(t, j)[0], q)
            fists.append(np.roll(b0, (p[1], p[0]), (0, 1)))
        else:
            fists.append(fist(b, p, 9))
    d = np.subtract(front, rear or front)
    wide = lambda a: np.pad(a, ((PAD, 0), (0, PAD), (0, 0)))
    g = glaive(o.get("angle", np.degrees(np.arctan2(-d[1], d[0]))), np.add(front, (0, PAD)), o.get("at", min(np.hypot(*d) - 77, -18)),
               256 + PAD, flip="up" in o, swing=o.get("swing", 0))
    out = over(g, wide(b))
    if "head" in o:
        x0, y0 = o["head"] if o["head"] != 1 else next((j["x"] * 256, j["y"] * 256) for j in json.load(open(f"{PXA}/skel/{take.rsplit('_', 1)[0]}.json"))["frames"][i] if j["label"] == "NOSE")
        y, x = np.mgrid[:256, :256]
        head = np.hypot((x - x0 + 7) / 23, (y - y0 + 13) / 25) < 1
        out = over(wide(np.where(head[:, :, None], b, 0)), out)
    if "cover" in o:
        m = Image.new("1", (256, 256))
        ImageDraw.Draw(m).polygon(o["cover"], fill=1)
        out = over(wide(np.where(np.asarray(m)[:, :, None], b, 0)), out)
    for f in fists[::-1]:
        out = over(wide(f), out)
    if "turned" in o:
        out = np.roll(out[:, ::-1], 257 - len(out), 1)
    return out.astype(np.uint8)


def papered(take, i, o):
    b, drop = body(take, i)
    b = cleaned(np.roll(b, -drop, 0) if "air" in o else b, take, i)
    at = o.get("near")
    if at:                                    # the ring sits in the middle of her fist
        at = [np.mean(v) for v in np.nonzero(fist(b, at, 9)[:, :, 3])[::-1]]
    out = over(bundle(np.add(at or o.get("belt", (113, 174)), (0, 1)), .19 if at else .16, o.get("swing", 0)), b)
    out = over(fist(b, at, 9), out) if at else out
    if "slips" in o:
        held, *papers = o["slips"]
        for angle, foot in papers:
            out = over(slip(angle, foot), out)
        out = over(fist(b, held, 9), out)
    return out.astype(np.uint8)


def hands(move, n):
    """Her near fist, her far fist and her nose in a finished drawing of a bare-hand clip, from the wrists of its pose file."""
    take, i = MOVES[move][n][:2]
    joints = {j["label"]: j for j in json.load(open(f"{PXA}/skel/{take.rsplit('_', 1)[0]}.json"))["frames"][i]}
    dy = (0 if take.split("_")[0] in AIR or (take, i) in FLYING else body(take, i)[1]) - LIFT.get(move, [0] * 99)[n]
    out, b = [], np.asarray(Image.open(f"{PXA}/{move}/f_{n:02d}.png").convert("RGBA"))
    for k in ("RIGHT ARM", "LEFT ARM"):
        p = joints[k]["x"] * 256, joints[k]["y"] * 256 + dy
        y, x = np.nonzero(fist(b, p, 9)[:, :, 3])
        out.append((round(x.mean()), round(y.mean())) if len(x) > 20 else tuple(map(round, p)))
    return *out, (joints["NOSE"]["x"] * 256, joints["NOSE"]["y"] * 256 + dy)


def carried(m):
    """A finished bare-hand clip with her weapon in it: the glaive from fist to fist, or the bundle in her near fist."""
    move, notes = m[3:], CARRY[m]
    for n in range(len(MOVES[move])):
        note = notes.get(n, notes.get("all", {}))
        if note is None:
            b = np.asarray(Image.open(f"{PXA}/{move}/f_{n:02d}.png").convert("RGBA"))
            yield np.pad(b, ((PAD, 0), (0, PAD), (0, 0))) if m[1] == "0" else b
            continue
        near, far, nose = hands(move, n)
        note = dict(note, head=nose) if "head" in note else note
        yield armed(move, n, near, far, dict(air=1, **note)) if m[1] == "0" else papered(move, n, dict(near=near, air=1, **note))


if __name__ == "__main__":
    for m in sys.argv[1:] or [*MOVES, *GLAIVE, *PAPERS, *CARRY]:
        if m in CARRY:
            for n, f in enumerate(carried(m)):
                os.makedirs(os.path.join(PXA, m), exist_ok=True)
                Image.fromarray(f).save(os.path.join(PXA, m, f"f_{n:02d}.png"))
            print(m, n + 1)
            continue
        make, specs = (armed, GLAIVE[m]) if m in GLAIVE else (papered, PAPERS[m]) if m in PAPERS else (frame, MOVES[m])
        os.makedirs(os.path.join(PXA, m), exist_ok=True)
        for n, spec in enumerate(specs):
            f = make(*spec)
            if m in SWAY:
                f = np.stack([np.roll(row, round(SWAY[m][n] * (FLOOR - y) / 130), 0) for y, row in enumerate(f)])
            if m in SWING:
                f = np.stack([np.roll(row, round(SWING[m][n] * max(0, y - 110) / 130), 0) for y, row in enumerate(f)])
            if m in LIFT:
                f = np.roll(f, -LIFT[m][n], 0)
            if m in SPIN:
                bx, by = BELT[spec]
                f = np.roll(np.rot90(np.roll(f, (128 - by, 128 - bx), (0, 1)), SPIN[m][n]), 42, 0)
            y, x = np.nonzero(f[:, :, 3])
            assert (y.max() == FLOOR + (PAD if m in GLAIVE else 0) - LIFT.get(m, [0] * 99)[n] or m in SPIN or m not in MOVES and "air" in str(spec) or specs[n][:2] in FLYING or m in AIR and y.max() < FLOOR + 5) and y.min() > 0 and 0 < x.min() and x.max() < len(f) - 1, (m, n)
            Image.fromarray(f).save(os.path.join(PXA, m, f"f_{n:02d}.png"))
        print(m, len(specs))
