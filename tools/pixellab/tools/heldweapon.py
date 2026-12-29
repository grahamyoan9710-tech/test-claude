"""Puts Fuyuri's weapons in her hands, the same ones in every frame: python3 heldweapon.py runs its test

The approved pictures (pxa/h02/weapons/) are turned with RotSprite sampling (Scale2x three times, then the most
common colour under each pixel), so they stay crisp pixel art at any angle. The tassel always hangs down. The fists of
the body picture are drawn again on top, so she really holds them.
"""
import os
import sys

import numpy as np
from PIL import Image
from scipy import ndimage as nd

ART = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "pxa", "h02", "weapons")
INK = (1, 1, 5)
UP = np.array([.4368, -.8996])               # the shaft in the picture, from the spike to the blade
RIGHT = np.array([-UP[1], UP[0]])            # the side of the cutting edge
RING = np.array([129., 128.])                # where the shaft meets the upper rings: 0 along the glaive
SCALE, THICK = .46, .34                      # blade and rings; the shaft is a little thinner, for her small hands
SHAFT_ART, SHAFT = 69, 76                    # its length in the picture and in the game
LENGTH = (-SHAFT - 67 * SCALE, 137 * SCALE)  # spike and tip of the blade, from the ring
SUB = 6


def scale2x(a):
    p = np.pad(a, 1, mode="edge")
    b, d, f, h, e = p[:-2, 1:-1], p[1:-1, :-2], p[1:-1, 2:], p[2:, 1:-1], a
    out = np.repeat(np.repeat(a, 2, 0), 2, 1)
    ok = (b != h) & (d != f)
    out[::2, ::2] = np.where(ok & (d == b), d, e)
    out[::2, 1::2] = np.where(ok & (b == f), f, e)
    out[1::2, ::2] = np.where(ok & (d == h), d, e)
    out[1::2, 1::2] = np.where(ok & (h == f), f, e)
    return out


def load(name, colours, part=None):
    """The picture (or part of it) as colour numbers (0 = empty), without its outline, and its colours."""
    a = np.asarray(Image.open(os.path.join(ART, name)).convert("RGBA")).copy()
    op = (a[:, :, 3] > 128) & (True if part is None else part)
    a[~op] = 0
    im = Image.fromarray(a)
    q = im.convert("RGB").quantize(colours, dither=0)
    pal = np.array(q.getpalette()[:colours * 3]).reshape(-1, 3)
    n = np.asarray(q).astype(int) + 1
    dark = pal[np.asarray(q)].sum(2) < 100
    n[~op | (dark & ~nd.binary_erosion(op, iterations=2))] = 0
    return n, pal


def big(part):
    for _ in range(3):
        part = scale2x(part)
    return part


def glaive_parts():
    y, x = np.mgrid[:256, :256]
    side = (x - RING[0]) * RIGHT[0] + (y - RING[1]) * RIGHT[1]
    along = (x - RING[0]) * UP[0] + (y - RING[1]) * UP[1]
    tassel = (side > 9) & (along < 0) & (y > 124) & (y < 206)
    return load("glaive.png", 24, ~tassel), load("glaive.png", 16, tassel)


(GLAIVE, GOLD), (TASSEL, SILK) = ((big(n), pal) for n, pal in glaive_parts())
PAPER, CREAM = load("talismans.png", 24)
PAPER = big(PAPER)


def sampled(part, pal, size, to_art):
    """Each pixel of a size x size layer takes the most common colour of its SUB x SUB points in the picture."""
    s = (np.arange(size * SUB) + .5) / SUB
    X, Y = np.meshgrid(s, s)
    ax, ay = to_art(X, Y)
    ix, iy = np.floor(ax * 8).astype(int), np.floor(ay * 8).astype(int)
    ok = (ix >= 0) & (iy >= 0) & (ix < 2048) & (iy < 2048)
    v = np.where(ok, part[np.clip(iy, 0, 2047), np.clip(ix, 0, 2047)], 0)
    v = v.reshape(size, SUB, size, SUB).transpose(0, 2, 1, 3).reshape(size, size, -1)
    count = np.stack([(v == c).sum(2) for c in range(len(pal) + 1)], 2)
    best = count[:, :, 1:].argmax(2)
    out = np.zeros((size, size, 4), np.uint8)
    full = count[:, :, 0] < SUB * SUB * .5
    out[full, :3] = pal[best[full]]
    out[full, 3] = 255
    return out


def outlined(a):
    ring = nd.binary_dilation(a[:, :, 3] > 0) & (a[:, :, 3] == 0)
    a = a.copy()
    a[ring] = (*INK, 255)
    return a


def over(top, base):
    return np.where(top[:, :, 3:] > 0, top, base)


def glaive(angle, hand, at, size=256, flip=False, swing=0):
    """angle: where the blade points, in degrees (0 = right, 90 = up). hand: a point of the canvas on the shaft, and at:
    how far that point is from the ring (negative, down the shaft). flip turns the cutting edge to the other side."""
    r = np.radians(angle)
    u = np.array([np.cos(r), -np.sin(r)])
    w = np.array([-u[1], u[0]]) * (-1 if flip else 1)
    ring = np.asarray(hand, float) - u * at

    def blade_to_art(X, Y):
        a, s = (X - ring[0]) * u[0] + (Y - ring[1]) * u[1], (X - ring[0]) * w[0] + (Y - ring[1]) * w[1]
        art = np.where(a >= 0, a / SCALE, np.where(a > -SHAFT, a * SHAFT_ART / SHAFT, (a + SHAFT) / SCALE - SHAFT_ART))
        s = s / np.where((a < -1) & (a > -SHAFT), THICK, SCALE)
        return RING[0] + art * UP[0] + s * RIGHT[0], RING[1] + art * UP[1] + s * RIGHT[1]

    hook = ring + u * 1 + w * 5              # the tassel hangs from here
    t = np.radians(swing)

    def tassel_to_art(X, Y):
        dx, dy = (X - hook[0]) / SCALE, (Y - hook[1]) / SCALE
        return 144 + dx * np.cos(t) - dy * np.sin(t), 124 + dx * np.sin(t) + dy * np.cos(t)

    return over(outlined(sampled(GLAIVE, GOLD, size, blade_to_art)), outlined(sampled(TASSEL, SILK, size, tassel_to_art)))


def slip(angle, foot, length=20, width=8, size=256):
    """One paper talisman standing on the point foot, its top towards angle."""
    r = np.radians(angle)
    u, w = np.array([np.cos(r), -np.sin(r)]), np.array([np.sin(r), np.cos(r)])

    def to_art(X, Y):                        # the middle paper of the bundle gets wider downwards: made straight
        t = 1 - ((X - foot[0]) * u[0] + (Y - foot[1]) * u[1]) / length
        s = ((X - foot[0]) * w[0] + (Y - foot[1]) * w[1]) / width
        ok = (t > 0) & (t < 1) & (abs(s) < .5)
        t = .16 + .8 * t
        half = (18 + 42 * t) * .92
        ax, ay = 143 - 61 * t + s * half * .95, 66 + 136 * t + s * half * .22
        return np.where(ok, ax, -1), np.where(ok, ay, -1)

    return outlined(sampled(PAPER, CREAM, size, to_art))


def bundle(hook, scale=.2, swing=0, size=256):
    """The ring with its papers and tassel, hanging from the point hook."""
    t = np.radians(swing)

    def to_art(X, Y):
        dx, dy = (X - hook[0]) / scale, (Y - hook[1]) / scale
        return 158 + dx * np.cos(t) - dy * np.sin(t), 14 + dx * np.sin(t) + dy * np.cos(t)

    return outlined(sampled(PAPER, CREAM, size, to_art))


def fist(body, at, radius=7):
    """The hand at a point: the skin nearest to it (not a pink pattern of the sleeve) and its dark outline."""
    c = body[:, :, :3].astype(int)
    skin = (body[:, :, 3] > 0) & (c[:, :, 0] > 120) & (c[:, :, 0] - c[:, :, 2] > 25) & (c[:, :, 1] > 60)
    y, x = np.mgrid[:body.shape[0], :body.shape[1]]
    near = (x - at[0]) ** 2 + (y - at[1]) ** 2 <= radius ** 2
    lab, n = nd.label(skin & near)
    if not n:
        return np.zeros_like(body)
    ids = range(1, n + 1)
    gap = nd.minimum(np.hypot(x - at[0], y - at[1]), lab, ids) + 99 * (nd.sum(skin & near, lab, ids) < 12)
    hand = lab == 1 + np.argmin(gap)
    hand = nd.binary_fill_holes(hand)
    keep = hand | (nd.binary_dilation(hand) & (c.sum(2) < 330))
    return np.where(keep[:, :, None] & (body[:, :, 3:] > 0), body, 0).astype(np.uint8)


def held(body, rear, front, at=-32, **k):
    """The body picture with the glaive through both fists (rear hand first); at = the front hand on the shaft."""
    d = np.subtract(front, rear)
    g = glaive(np.degrees(np.arctan2(-d[1], d[0])), front, at, body.shape[0], **k)
    out = over(g, body)
    for p in (front, rear):
        out = over(fist(body, p), out)
    return out


def test():
    for ang in (0, 20, 137):
        g = glaive(ang, (128, 128), -40)
        y, x = np.nonzero(g[:, :, 3])
        r = np.radians(ang)
        far = ((x - 128) * np.cos(r) - (y - 128) * np.sin(r))
        assert abs(far.max() - (LENGTH[1] + 40)) < 6 and abs(far.min() - (LENGTH[0] + 40)) < 4, (ang, far.min(), far.max())
        assert len(np.unique(g[g[:, :, 3] > 0][:, :3], axis=0)) <= 41
    print("ok")


if __name__ == "__main__":
    test()
