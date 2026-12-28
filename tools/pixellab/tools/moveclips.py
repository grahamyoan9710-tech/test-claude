"""Fuyuri's moves, from the PixelLab takes: python3 moveclips.py [MOVE ...]   (reads pxa/h02/<take>, writes pxa/h02/<move>)

Each move names the drawings kept, one per pose of movekeys.py. PixelLab closes her fists, and aikido strikes with an
open hand: on the hit frames the fist is replaced by the open hand below, turned to follow her forearm.
"""
import os
import sys

import numpy as np
from PIL import Image

from heldweapon import big, fist, outlined, over, sampled
from weaponclips import FLOOR, PXA, body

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
MOVES = {  # move: (take, drawing[, wrist, degrees upwards[, far: the darker hand, hair: in front of her hair]]) for each frame
    "jab": [("jab_b2", 7), ("jab_b2", 8), ("jab_b2", 9, (197, 151), 40, "far"), ("jab_b2", 10, (199, 153), 36, "far"),
            ("jab_b2", 11, (185, 157), 36, "far"), ("jab_b2", 12), ("jab_b2", 13)],
    "jab2": [("jab2_b1", 7), ("jab2_b1", 8, (111, 132), 66, "hair"), ("jab2_b1", 9, (178, 160), -4), ("jab2_b1", 3, (181, 165), -8),
             ("jab2_b1", 11), ("jab2_b1", 12), ("jab2_b1", 13)],
    "jab3": [("jab3wind_a1", 8), ("jab3wind_a1", 11), ("jab3_b2", 9), ("jab3_b2", 3), ("jab3_b2", 11), ("jab3_b2", 12), ("jab3_b2", 13)],
}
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


def frame(take, i, wrist=None, angle=0, where=""):
    b, drop = body(take, i)
    if (take, i) in FISTS:
        other, j, at = FISTS[take, i]
        b = over(fist(body(other, j)[0], at, 8), b)
    if wrist:                                 # the fist is all there is past the wrist, but the sleeve under it stays
        wrist = np.add(wrist, (0, drop))
        y, x = np.mgrid[:256, :256] - wrist[::-1, None, None]
        t = np.radians(angle)
        hand = open_hand(wrist, angle, where == "far")
        if where != "hair":
            b[(x * np.cos(t) - y * np.sin(t) > 0) & (x * np.sin(t) + y * np.cos(t) < 7) & (np.hypot(x, y) < 20)] = 0
        else:
            b[(fist(b, wrist + 8 * np.array([np.cos(t), -np.sin(t)]), 11)[:, :, 3] > 0)] = HAIR
        b = over(hand, b)
    return b.astype(np.uint8)


if __name__ == "__main__":
    for m in sys.argv[1:] or MOVES:
        os.makedirs(os.path.join(PXA, m), exist_ok=True)
        for n, spec in enumerate(MOVES[m]):
            f = frame(*spec)
            y, x = np.nonzero(f[:, :, 3])
            assert y.max() == FLOOR and y.min() > 0 and 0 < x.min() and x.max() < 255, (m, n)
            Image.fromarray(f).save(os.path.join(PXA, m, f"f_{n:02d}.png"))
        print(m, len(MOVES[m]))
