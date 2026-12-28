"""Skeletons of Fuyuri's moves for `pxcli.py skel`: python3 movekeys.py SKELETON.json OUT_DIR [MOVE ...]

A pose is written as a coach would say it: where the hips are, how the back leans, how the shoulders turn, and where the
hands and the ankles are on the 256 canvas. Elbows and knees follow from her bone lengths, so the limbs keep their
length in every pose. Near = her right side, far = her left, the leading one. She looks to the right.
"""
import json
import sys

import numpy as np

from posekeys import SIZE, elbow
from walkguide import SHANK, THIGH, swung

HEAD = ("NOSE", "RIGHT EYE", "LEFT EYE", "RIGHT EAR", "LEFT EAR")


def P(hip, lean, turn, near, far, nfoot, ffoot, head=0, across=False, spin=0):
    """hip: (right, down) from the guard. lean: degrees forward. turn: pixels the near shoulder comes forward.
    across: the far arm is in front of the chest, not behind it. spin: then the whole of her falls backwards round her
    hips, in degrees (90: flat on her back)."""
    return locals()


# Bare hands, aikido: she never punches, she cuts and leads with the edge of an open hand, from the hips.
MOVES = {
    # 1. Slide in on the front foot, the leading hand cuts straight at the face (shomen-ate).
    "jab": [
        P((-8, 5), -7, 2, (108, 180), (132, 164), (92, 234), (142, 232), 1),
        P((5, 5), 5, 0, (108, 178), (164, 156), (92, 234), (162, 228)),
        P((18, 8), 14, -6, (112, 182), (212, 143), (92, 232), (178, 232)),
        P((19, 9), 16, -7, (108, 184), (213, 148), (93, 231), (178, 232)),
        P((13, 6), 9, -3, (114, 178), (188, 160), (93, 233), (172, 232)),
        P((6, 3), 3, 0, (120, 172), (170, 164), (94, 234), (160, 231)),
        P((1, 2), 0, 0, (124, 168), (159, 161), (95, 234), (149, 232)),
    ],
    # 2. The hips turn and the near arm comes over in a wide cut across the chest, its long sleeve sweeping behind
    # (yokomen). The hand stays under the chin: a sleeve must never hide her face.
    "jab2": [
        P((-5, 5), -4, -6, (100, 146), (160, 162), (93, 234), (147, 232)),
        P((3, 5), 3, 0, (114, 128), (160, 170), (96, 234), (156, 230)),
        P((17, 7), 12, 10, (188, 164), (138, 182), (97, 231), (174, 232)),
        P((19, 9), 15, 11, (186, 172), (133, 183), (98, 230), (175, 232)),
        P((16, 8), 11, 8, (166, 183), (140, 178), (98, 231), (173, 232)),
        P((8, 4), 5, 4, (144, 178), (154, 166), (97, 232), (161, 231)),
        P((2, 2), 1, 1, (130, 170), (156, 162), (96, 234), (150, 232)),
    ],
    # 3. Sink and gather the foe's weight in both hands, then drive off the back leg and throw it away with both palms.
    "jab3": [
        P((-6, 13), 10, 0, (120, 188), (146, 188), (92, 234), (146, 232), 1),
        P((-7, 18), 16, -3, (110, 192), (136, 190), (92, 234), (148, 232), 1),
        P((9, 13), 15, 3, (150, 182), (170, 172), (95, 232), (166, 228), 1),
        P((24, 9), 15, 6, (188, 165), (206, 146), (102, 229), (188, 232)),
        P((26, 9), 17, 7, (191, 161), (210, 141), (103, 228), (188, 232)),
        P((17, 7), 9, 3, (162, 173), (188, 162), (99, 232), (179, 232)),
        P((6, 4), 3, 1, (132, 170), (166, 163), (96, 234), (159, 231)),
    ],
    # The wind-up of 3 alone: both palms round an unseen ball in front of her belly, clear of the dark front knee.
    "jab3wind": [
        P((-4, 9), 7, 0, (124, 182), (158, 163), (92, 234), (147, 232), 1),
        P((-5, 9), 6, -2, (122, 184), (154, 160), (92, 234), (147, 232), 1),
        P((-7, 16), 13, -2, (124, 192), (156, 170), (92, 234), (148, 232), 1),
        P((-7, 16), 13, -2, (130, 190), (160, 168), (92, 234), (148, 232), 1),
        P((-6, 17), 15, 0, (128, 193), (164, 172), (92, 234), (150, 232), 1),
        P((-8, 15), 10, -3, (118, 190), (150, 166), (91, 234), (147, 232), 1),
        P((-7, 18), 12, -2, (126, 194), (158, 171), (91, 234), (149, 232), 1),
    ],
    # Glaive, 1. Thrust: the glaive is drawn back at the hip, then the whole body goes behind the point.
    "w0_jab": [
        P((-8, 6), -3, -4, (84, 176), (128, 171), (92, 234), (143, 232), 1),
        P((5, 6), 5, 0, (102, 172), (147, 168), (92, 234), (162, 228)),
        P((18, 9), 13, 4, (152, 166), (196, 163), (92, 232), (180, 232)),
        P((20, 10), 15, 5, (155, 167), (199, 164), (93, 231), (180, 232)),
        P((13, 6), 8, 2, (130, 168), (174, 170), (93, 233), (173, 232)),
        P((6, 3), 3, 0, (116, 167), (159, 177), (94, 234), (160, 231)),
        P((1, 1), 0, 0, (110, 166), (152, 182), (95, 234), (149, 232)),
    ],
    # Glaive, 2. She changes hands (near hand towards the blade), lifts it over the near shoulder and cuts down.
    "w0_jab2": [
        P((1, 5), 0, -3, (116, 148), (134, 176), (94, 234), (150, 232)),
        P((-6, 5), -6, -6, (90, 130), (122, 154), (92, 234), (146, 231)),
        P((17, 9), 13, 9, (188, 168), (151, 166), (95, 231), (178, 232)),
        P((19, 12), 17, 10, (184, 186), (149, 178), (96, 230), (179, 232)),
        P((14, 8), 10, 6, (160, 184), (140, 178), (96, 232), (174, 232)),
        P((6, 4), 4, 1, (120, 170), (158, 180), (95, 234), (160, 231)),
        P((1, 1), 0, 0, (110, 166), (152, 182), (95, 234), (149, 232)),
    ],
    # Glaive, 3. The glaive wheels in front of her, she sinks with the blade low, and rips it up through the foe. The far
    # hand leads: the near arm would lift its sleeve over her face.
    "w0_jab3": [
        P((3, 5), 3, 2, (140, 160), (152, 154), (94, 234), (154, 232)),
        P((-6, 15), 10, -2, (104, 188), (146, 198), (91, 234), (149, 232), 1),
        P((17, 10), 9, 5, (152, 178), (192, 153), (94, 231), (180, 232)),
        P((20, 6), 5, 6, (152, 168), (190, 135), (98, 229), (182, 232), -1),
        P((14, 6), 6, 3, (134, 170), (176, 156), (95, 232), (174, 232)),
        P((6, 4), 3, 0, (118, 168), (160, 174), (95, 234), (160, 231)),
        P((1, 1), 0, 0, (110, 166), (152, 182), (95, 234), (149, 232)),
    ],
    # The wind-ups of 1 and 2 again, with both fists in sight: the far arm passes in front of the chest.
    "w0_wind": [
        P((-8, 6), -3, -5, (84, 178), (138, 172), (92, 234), (143, 232), 1, True),
        P((-9, 7), -4, -5, (80, 176), (132, 168), (92, 234), (143, 232), 1, True),
        P((4, 6), 4, 0, (102, 174), (154, 168), (92, 234), (162, 228), 0, True),
        P((1, 5), 0, -4, (98, 124), (130, 160), (94, 234), (150, 232), 0, True),
        P((-6, 5), -6, -6, (84, 124), (122, 156), (92, 234), (146, 231), 0, True),
        P((-7, 6), -7, -6, (80, 130), (124, 160), (92, 234), (146, 231), 0, True),
        P((-3, 5), -3, -5, (92, 120), (128, 162), (92, 234), (148, 231), 0, True),
    ],

    # Forward tilt. Irimi: a deep step inside the foe's guard, the near palm drives from her hip at chest height.
    "ftilt": [
        P((-10, 8), 2, -8, (92, 178), (152, 158), (90, 234), (144, 232), 1),
        P((6, 9), 8, -3, (112, 176), (162, 160), (90, 234), (166, 227), 1),
        P((24, 13), 14, 10, (212, 160), (130, 180), (94, 230), (190, 232), 1),
        P((26, 14), 16, 11, (214, 162), (128, 182), (95, 229), (190, 232), 1),
        P((21, 11), 12, 8, (194, 170), (138, 176), (96, 231), (186, 232)),
        P((11, 6), 6, 4, (156, 176), (152, 166), (96, 232), (168, 231)),
        P((2, 2), 1, 1, (130, 170), (157, 162), (96, 234), (151, 232)),
    ],
    # Up tilt. Kokyu: she sinks, scoops, and the far hand rises in a wide arc over her head as she stands on her toes.
    "utilt": [
        P((-2, 16), 10, 0, (122, 190), (160, 186), (94, 234), (150, 232), 1),
        P((6, 8), 6, 0, (128, 180), (190, 156), (95, 234), (156, 232)),
        P((8, -2), -2, -2, (130, 168), (184, 104), (98, 231), (157, 232), -1),
        P((6, -6), -8, -3, (126, 164), (152, 78), (100, 230), (156, 231), -2),
        P((4, -4), -8, -2, (124, 166), (140, 80), (99, 231), (154, 231), -1),
        P((3, 0), -2, 0, (124, 170), (170, 122), (97, 233), (152, 232)),
        P((1, 2), 0, 0, (124, 169), (160, 158), (95, 234), (149, 232)),
    ],
    # Down tilt. From the crouch she slides in low, sits on the near leg, and the front leg sweeps the foe's ankles.
    "dtilt": [
        P((-8, 25), 10, 0, (118, 200), (150, 188), (98, 234), (146, 232)),
        P((-4, 28), 8, -2, (108, 202), (152, 188), (106, 234), (156, 230)),
        P((8, 33), -6, -4, (96, 206), (166, 196), (122, 234), (184, 234)),
        P((9, 33), -8, -4, (94, 208), (165, 195), (123, 234), (185, 234)),
        P((5, 31), -1, -2, (102, 205), (158, 192), (116, 234), (174, 232)),
        P((-3, 28), 6, 0, (112, 200), (150, 185), (106, 234), (158, 232)),
        P((-7, 25), 9, 0, (117, 199), (151, 187), (99, 234), (147, 232)),
    ],
    # Dash attack. The run goes into a sliding entry: far forearm under the foe's chin, near palm behind it, all her weight.
    "dashattack": [
        P((4, 10), 14, 0, (112, 182), (158, 172), (92, 230), (160, 228), 1),
        P((16, 12), 22, 2, (138, 186), (186, 168), (88, 226), (178, 230), 2),
        P((28, 14), 26, 6, (182, 176), (210, 150), (92, 224), (196, 232), 2),
        P((30, 15), 28, 7, (184, 178), (214, 146), (94, 223), (198, 232), 2),
        P((28, 13), 20, 5, (170, 180), (204, 152), (98, 228), (196, 232), 1),
        P((16, 8), 10, 2, (144, 178), (180, 162), (98, 232), (176, 232)),
        P((4, 3), 2, 0, (127, 170), (163, 162), (96, 234), (153, 232)),
    ],

    # Smashes. The second pose is the one held while the player charges.
    # Forward. Shomen: both hands rise over her head, then she steps in and cuts down with both, all her weight behind it.
    "fsmash": [
        P((-7, 7), -4, -5, (98, 160), (146, 140), (92, 234), (144, 232)),
        P((-11, 11), -9, -7, (86, 126), (124, 92), (90, 234), (142, 232)),
        P((26, 17), 18, 6, (202, 188), (216, 172), (96, 229), (194, 232), 1),
        P((28, 19), 20, 7, (200, 194), (214, 180), (97, 228), (194, 232), 1),
        P((22, 14), 14, 5, (180, 190), (200, 176), (97, 231), (188, 232), 1),
        P((11, 7), 7, 2, (146, 180), (176, 168), (96, 232), (168, 231)),
        P((2, 2), 1, 0, (126, 170), (158, 162), (96, 234), (151, 232)),
    ],
    # Up. She folds low with her hands together, then both palms push the sky, on her toes.
    "usmash": [
        P((-2, 14), 10, 0, (122, 188), (152, 186), (94, 234), (148, 232), 1),
        P((-3, 24), 16, 0, (124, 200), (148, 200), (94, 234), (148, 232), 2),
        P((5, -7), -5, 0, (98, 112), (156, 80), (101, 229), (153, 230), -2),
        P((5, -8), -6, 0, (96, 112), (152, 78), (102, 228), (153, 229), -2),
        P((4, -3), -3, 0, (88, 128), (170, 98), (99, 231), (152, 231), -1),
        P((2, 3), 0, 0, (98, 160), (172, 138), (96, 233), (150, 232)),
        P((1, 2), 0, 0, (122, 170), (159, 160), (95, 234), (149, 232)),
    ],
    # Down. Arms crossed, she drops, cuts low in front with the far hand, then low behind with the near one.
    "dsmash": [
        P((-2, 14), 8, 2, (148, 182), (128, 176), (92, 234), (148, 232)),
        P((-2, 22), 10, 3, (150, 192), (124, 188), (90, 234), (152, 232), 1),
        P((8, 25), 14, -3, (112, 198), (198, 204), (88, 234), (166, 232), 1),
        P((-4, 23), -6, -6, (66, 196), (172, 198), (82, 234), (160, 232)),
        P((-5, 23), -8, -6, (64, 199), (170, 200), (81, 234), (160, 232)),
        P((-3, 15), -2, -3, (82, 190), (168, 184), (88, 234), (154, 232)),
        P((0, 3), 0, 0, (118, 172), (159, 163), (94, 234), (149, 232)),
    ],

    # In the air: the hips stay near their usual place, the legs fold. Every air move ends in the same falling pose.
    # Neutral. She folds, then opens like a fan, both long sleeves spread.
    "nair": [
        P((0, -4), 8, 0, (122, 174), (146, 172), (112, 222), (146, 220)),
        P((0, -9), 11, 0, (126, 178), (142, 180), (117, 210), (146, 210)),
        P((0, -8), -2, 0, (74, 158), (182, 152), (98, 216), (160, 212)),
        P((0, -7), -3, 0, (73, 164), (183, 157), (95, 219), (162, 216)),
        P((0, -6), -1, 0, (76, 172), (181, 165), (98, 222), (158, 220)),
        P((0, -4), 1, 0, (92, 176), (172, 166), (102, 226), (152, 224)),
        P((0, -3), 0, 0, (110, 172), (160, 162), (106, 229), (148, 226)),
    ],
    # Forward. The far hand rises, then cuts down in front while her whole body dives behind it.
    "fair": [
        P((-2, -6), -5, -3, (106, 174), (160, 120), (106, 224), (144, 218)),
        P((-4, -8), -10, -4, (100, 176), (146, 90), (104, 220), (146, 212), -1),
        P((10, -6), 20, 2, (118, 182), (210, 164), (90, 216), (128, 222), 1),
        P((11, -5), 24, 3, (114, 186), (206, 178), (86, 215), (126, 222), 1),
        P((8, -4), 16, 2, (114, 182), (194, 186), (92, 220), (132, 224), 1),
        P((4, -3), 7, 0, (112, 176), (174, 172), (100, 226), (142, 226)),
        P((0, -3), 0, 0, (110, 172), (160, 162), (106, 229), (148, 226)),
    ],
    # Back. The near knee folds under her, then the heel drives straight behind; she leans forward against it.
    "bair": [
        P((1, -6), 8, 0, (122, 174), (156, 168), (112, 214), (144, 222)),
        P((5, -9), 17, 0, (130, 178), (164, 168), (108, 200), (144, 214), 1),
        P((9, -9), 27, 0, (136, 184), (176, 170), (66, 190), (142, 212), 1),
        P((10, -8), 28, 0, (134, 186), (176, 172), (67, 194), (142, 214), 1),
        P((7, -6), 18, 0, (126, 180), (170, 168), (84, 206), (143, 220), 1),
        P((3, -4), 8, 0, (116, 176), (164, 164), (98, 222), (146, 224)),
        P((0, -3), 0, 0, (110, 172), (160, 162), (106, 229), (148, 226)),
    ],
    # Up. Tenchi, heaven and earth: one palm to the sky, the other to the ground, the far knee high.
    "uair": [
        P((0, -3), 9, 0, (118, 184), (154, 180), (110, 224), (148, 220)),
        P((1, -8), -3, 0, (100, 186), (178, 120), (108, 222), (150, 210)),
        P((2, -12), -11, -2, (88, 194), (156, 74), (106, 228), (154, 202), -2),
        P((2, -12), -12, -2, (86, 194), (150, 74), (105, 229), (155, 203), -2),
        P((1, -8), -7, 0, (92, 188), (172, 100), (106, 228), (151, 210), -1),
        P((0, -5), -2, 0, (102, 178), (172, 138), (106, 228), (149, 219)),
        P((0, -3), 0, 0, (110, 172), (160, 162), (106, 229), (148, 226)),
    ],
    # Down. Knees to the chest, arms open like wings, then a dive kick: she leans back over one leg driven down in front,
    # the other folded under her. Two straight legs side by side look like standing on a floor.
    "dair": [
        P((0, -8), 8, 0, (104, 172), (158, 164), (116, 212), (146, 210)),
        P((0, -14), 12, 0, (80, 148), (178, 138), (122, 198), (148, 196), 1),
        P((-2, -13), -15, -2, (72, 154), (160, 128), (94, 204), (164, 232)),
        P((-1, -12), -16, -2, (70, 160), (160, 134), (93, 207), (165, 234)),
        P((-1, -10), -11, -1, (76, 168), (164, 142), (94, 212), (160, 230)),
        P((0, -6), -5, 0, (92, 174), (164, 154), (100, 222), (152, 227)),
        P((0, -3), 0, 0, (110, 172), (160, 162), (106, 229), (148, 226)),
    ],

    # Movement. Several short clips share one run of PixelLab.
    # In the air: spring, rise, rise, top, fall, fall, land.
    "air": [
        P((-2, 19), 12, 0, (92, 188), (142, 192), (94, 234), (146, 232), 1),
        P((3, -11), 5, 0, (94, 176), (166, 112), (113, 235), (136, 236), -1),
        P((2, -10), 1, 0, (90, 174), (174, 138), (106, 228), (152, 208)),
        P((0, -9), 0, 0, (82, 164), (180, 154), (103, 220), (152, 212)),
        P((0, -6), -2, 0, (76, 144), (180, 134), (106, 230), (147, 225)),
        P((0, -6), -3, 0, (79, 138), (177, 128), (104, 231), (149, 223)),
        P((0, 21), 12, 0, (84, 192), (166, 194), (92, 234), (152, 232), 1),
    ],
    # On guard: half crouch, two poses of the shield (both palms out), three of the dodge on the spot, the dodge in the air.
    "ward": [
        P((-1, 12), 6, 0, (118, 184), (154, 176), (94, 234), (148, 232)),
        P((-5, 9), -3, 2, (146, 172), (176, 152), (92, 234), (144, 232)),
        P((-9, 11), -7, 1, (138, 174), (168, 154), (91, 234), (143, 232)),
        P((-9, 7), -11, -6, (88, 176), (132, 184), (91, 234), (142, 232)),
        P((-14, 12), -19, -9, (72, 178), (118, 190), (88, 234), (139, 232)),
        P((-6, 6), -6, -4, (96, 176), (142, 178), (92, 234), (144, 232)),
        P((0, -11), 10, 0, (128, 176), (150, 174), (116, 208), (146, 206)),
    ],
    # The roll: a long low glide past the foe, sleeves trailing.
    "glide": [
        P((-1, 16), 10, 0, (100, 188), (158, 184), (92, 234), (150, 232), 1),
        P((9, 23), 18, 0, (96, 192), (176, 194), (88, 231), (172, 232), 1),
        P((14, 26), 22, 2, (92, 196), (190, 196), (84, 228), (182, 232), 1),
        P((15, 26), 23, 2, (90, 194), (192, 194), (84, 227), (183, 232), 1),
        P((10, 23), 17, 0, (98, 194), (180, 192), (90, 231), (174, 232), 1),
        P((4, 14), 9, 0, (110, 186), (168, 180), (94, 234), (160, 232)),
        P((1, 5), 2, 0, (122, 174), (160, 166), (95, 234), (151, 232)),
    ],
    # Taking hits: struck, thrown back, coming back, struck in the air, two poses of the dizzy sway, held by the collar.
    "pain": [
        P((-5, 5), -15, -4, (80, 172), (150, 188), (94, 234), (142, 231)),
        P((-9, 8), -23, -6, (66, 164), (144, 184), (92, 234), (140, 230), -1),
        P((-5, 6), -9, -3, (88, 180), (146, 188), (93, 234), (143, 232)),
        P((-4, -9), -30, -4, (66, 138), (146, 144), (134, 224), (168, 212), -1),
        P((-3, 10), 13, 0, (106, 202), (142, 200), (94, 234), (147, 232), 3),
        P((4, 11), 15, 0, (116, 204), (152, 202), (94, 234), (147, 232), 4),
        P((-3, -7), -7, 0, (126, 158), (150, 154), (108, 234), (138, 232), -1),
    ],
    # Knocked down and back up: thrown on her back, flat, flat, sits up on one hand, kneels, rises.
    "down": [
        P((-6, 4), -14, 0, (78, 146), (160, 140), (124, 220), (158, 210), 0, spin=26),
        P((0, 28), -4, 0, (92, 150), (160, 146), (134, 236), (160, 224), 0, spin=60),
        P((8, 42), 0, 0, (126, 166), (156, 190), (126, 270), (130, 254), 0, spin=90),
        P((8, 43), 0, 0, (126, 172), (150, 196), (126, 271), (130, 256), 0, spin=91),
        P((-8, 50), -26, -2, (66, 230), (148, 206), (150, 233), (172, 232), 2),
        P((-2, 22), 14, 0, (104, 200), (154, 196), (80, 230), (152, 232), 2),
        P((0, 13), 8, 0, (108, 188), (156, 180), (92, 234), (150, 232), 1),
    ],
    # The ledge: hangs by her leading hand, twice; pulls up, presses down on it, crouches on top; then a low sweep of the leg.
    "hang": [
        P((-6, -4), -6, 0, (92, 186), (164, 98), (106, 234), (130, 226), -2),
        P((-8, -3), -10, 0, (86, 182), (162, 99), (112, 232), (140, 222), -2),
        P((-2, -4), 6, 0, (138, 176), (170, 134), (108, 224), (146, 212)),
        P((2, -8), 22, 2, (156, 206), (174, 202), (106, 218), (142, 206), 1),
        P((0, 21), 26, 2, (140, 214), (166, 214), (80, 231), (144, 232), 2),
        P((-4, 25), -10, -4, (76, 218), (124, 202), (82, 230), (184, 230), 1),
        P((-3, 23), -4, -2, (84, 212), (138, 198), (82, 231), (178, 231), 1),
    ],
    # Grabs: reaches, holds, drives her knee up; then forward: gathers, enters with the near arm; up: scoops, lifts.
    "throwa": [
        P((12, 6), 12, 2, (178, 168), (204, 152), (94, 231), (166, 232)),
        P((4, 4), 4, 0, (156, 170), (178, 158), (94, 234), (154, 232)),
        P((8, -1), -6, 0, (152, 180), (174, 172), (108, 234), (158, 206)),
        P((-6, 11), -4, -6, (100, 182), (150, 184), (92, 234), (146, 232)),
        P((20, 11), 16, 10, (204, 164), (134, 192), (96, 230), (178, 232)),
        P((4, 21), 26, 2, (152, 212), (172, 206), (92, 233), (156, 232), 2),
        P((3, -7), -9, 0, (100, 112), (172, 92), (108, 234), (140, 231), -2),
    ],
    # Back: turns the foe round her, throws behind, follows through. Down: lifts the wrist, folds to one knee, pins.
    # Then her victory: she stands tall and signs a seal.
    "throwb": [
        P((2, 8), 4, 6, (146, 182), (166, 170), (94, 233), (150, 232), 0, True),
        P((-9, 9), -14, -8, (56, 164), (106, 176), (88, 233), (146, 230), 0, True),
        P((-12, 14), -18, -9, (50, 190), (98, 192), (86, 233), (146, 230), 1, True),
        P((4, 0), 0, 2, (166, 156), (182, 116), (96, 234), (152, 232), -1),
        P((8, 26), 32, 4, (170, 224), (186, 220), (86, 229), (160, 232), 3),
        P((8, 28), 35, 4, (166, 229), (183, 226), (86, 229), (160, 232), 3),
        P((-1, -7), -3, 0, (142, 160), (168, 178), (112, 234), (134, 232), -1),
    ],
}


def run():
    """Eight poses of one stride: the near leg lands, bears, pushes, leaves the floor, folds, passes, lifts, reaches."""
    leg = [(20, 231), (-2, 232), (-25, 230), (-42, 219), (-34, 205), (-13, 212), (13, 221), (30, 223)]
    near = [(100, 182), (106, 186), (126, 184), (150, 176), (160, 170), (152, 176), (130, 184), (108, 184)]
    far = [(140, 186), (146, 187), (158, 178), (168, 162), (173, 152), (169, 162), (158, 178), (146, 186)]
    for i in range(8):
        j = (i + 4) % 8
        yield P((0, (6, 9, 4, 0)[i % 4]), 14, round(4 * np.cos(np.pi * (i - 4) / 4)), near[i], far[j],
                (116 + leg[i][0], leg[i][1]), (132 + leg[j][0], leg[j][1]), 1)


MOVES["run"] = [*run()]



def knee(hip, ankle):
    """The knee bends forward. A foot out of reach is brought closer to the hip."""
    v, reach = ankle - hip, THIGH + SHANK - .3
    d = np.hypot(*v)
    if d > reach:
        ankle, v, d = hip + v * reach / d, v * reach / d, reach
    along = (d * d + THIGH ** 2 - SHANK ** 2) / (2 * d)
    side = np.sqrt(max(THIGH ** 2 - along ** 2, 0))
    return hip + v / d * along + np.array([v[1], -v[0]]) / d * side, ankle


def pose(src, hip, lean, turn, near, far, nfoot, ffoot, head, across, spin):
    S = {j["label"]: np.array([j["x"], j["y"]]) * SIZE for j in src}
    mid = (S["RIGHT HIP"] + S["LEFT HIP"]) / 2
    at = mid + np.array(hip, float)
    out = {}

    def up(p):                                      # a point of the upper body, leaning from the hips
        f = swung(-lean, ((p - mid)[0], -(p - mid)[1]))
        return at + [f[0], -f[1]]
    for n in HEAD:                                  # the head stays level: her eyes stay on the foe
        out[n] = up(S["NECK"]) + (S[n] - S["NECK"]) + [0, head]
    out["NECK"] = up(S["NECK"])
    for s, z, hand, foot in (("RIGHT", 1, near, nfoot), ("LEFT", -1, far, ffoot)):
        sh = up(S[f"{s} SHOULDER"] + [z * turn * (.75 if s == "LEFT" else 1), 0])
        e, h = elbow(sh, np.array(hand, float), s == "RIGHT")
        hp = at + S[f"{s} HIP"] - mid + [z * turn * .3, 0]
        k, a = knee(hp, np.array(foot, float))
        for n, p in (("SHOULDER", sh), ("ELBOW", e), ("ARM", h), ("HIP", hp), ("KNEE", k), ("LEG", a)):
            out[f"{s} {n}"] = p
    if spin:
        out = {n: at + [f[0], -f[1]] for n, p in out.items() for f in [swung(spin, ((p - at)[0], -(p - at)[1]))]}
    z = {"LEFT ELBOW": 1, "LEFT ARM": 1} if across else {}
    return [{**j, "z_index": z.get(j["label"], j["z_index"]), "x": round(float(out[j["label"]][0]) / SIZE, 4),
             "y": round(float(out[j["label"]][1]) / SIZE, 4)} for j in src]


if __name__ == "__main__":
    src = json.load(open(sys.argv[1]))
    for name in sys.argv[3:] or MOVES:
        frames = [pose(src, **p) for p in MOVES[name]]
        assert len(frames) <= 14 and all(0 < j[c] < 1 for f in frames for j in f for c in "xy"), name
        # 14 poses cost the same as 7: every pose is drawn twice when there is room, and the better drawing is kept
        json.dump({"first": src, "frames": (frames * 2)[:14]}, open(f"{sys.argv[2]}/{name}.json", "w"))
        for i, (f, p) in enumerate(zip(frames, MOVES[name])):
            got = {j["label"]: (j["x"] * SIZE, j["y"] * SIZE) for j in f}
            off = [f"{n} short by {d:.0f}" for n, w in (("RIGHT ARM", "near"), ("LEFT ARM", "far"), ("RIGHT LEG", "nfoot"),
                   ("LEFT LEG", "ffoot")) if not p["spin"] and (d := np.hypot(*np.subtract(got[n], p[w]))) > 1]
            off += [f"{n} under the floor" for n in ("RIGHT KNEE", "LEFT KNEE") if got[n][1] > 239]
            print(name, i, *off)
