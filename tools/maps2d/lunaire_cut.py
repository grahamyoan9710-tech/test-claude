"""Cut the old drawn Abîme Lunaire backdrop into parallax layers: sky, far islands, near islands.

The islands, torii and rocks are dark warm shapes on a cool purple sky, so the cut starts from colour and GrabCut
settles the lit rims. Usage: python3 lunaire_cut.py <old arena_lunaire_bg.png> <out_dir>
"""
import sys, os
import numpy as np, cv2
from PIL import Image

SRC, OUT = sys.argv[1], sys.argv[2]
os.makedirs(OUT, exist_ok=True)
rgb = np.array(Image.open(SRC).convert("RGB"))
H, W = rgb.shape[:2]
f = rgb.astype(np.int32)
L = f.mean(axis=2)
dark = ((L < 95) & (f[..., 2] - f[..., 0] < 25)).astype(np.uint8)
dark = cv2.morphologyEx(dark, cv2.MORPH_OPEN, np.ones((2, 2), np.uint8))

def ring(m, r):
    return cv2.dilate(m, np.ones((2 * r + 1, 2 * r + 1), np.uint8))

gc = np.full((H, W), cv2.GC_BGD, np.uint8)
gc[ring(dark, 10) == 1] = cv2.GC_PR_BGD
gc[ring(dark, 3) == 1] = cv2.GC_PR_FGD
gc[cv2.erode(dark, np.ones((3, 3), np.uint8)) == 1] = cv2.GC_FGD
bgd, fgd = np.zeros((1, 65), np.float64), np.zeros((1, 65), np.float64)
cv2.grabCut(rgb[:, :, ::-1].copy(), gc, None, bgd, fgd, 5, cv2.GC_INIT_WITH_MASK)
front = np.isin(gc, (cv2.GC_FGD, cv2.GC_PR_FGD)).astype(np.uint8)
front = cv2.morphologyEx(front, cv2.MORPH_CLOSE, np.ones((3, 3), np.uint8))
n, lab, st, _ = cv2.connectedComponentsWithStats(front, connectivity=8)
front = np.isin(lab, [i for i in range(1, n) if st[i, 4] >= 12]).astype(np.uint8)  # drop specks (stars, grain)

def zone(pts):
    m = np.zeros((H, W), np.uint8)
    cv2.fillPoly(m, [np.array(pts, np.int32)], 1)
    return m
# the cloud sea below is dark magenta too: islands only, and nothing under row 525 but the right island's hanging rocks
cloudish = (np.abs(f[..., 0] - f[..., 2]) < 35) & (f.max(axis=2) - f.min(axis=2) > 50) & (f[..., 1] < f[..., 0] - 35)
low = np.zeros((H, W), bool); low[470:] = True
front[low & cloudish] = 0
front[690:] = 0
front = cv2.morphologyEx(front, cv2.MORPH_OPEN, np.ones((3, 3), np.uint8))  # cloud grain left between rocks
n, lab, st, _ = cv2.connectedComponentsWithStats(front, connectivity=8)
front = np.isin(lab, [i for i in range(1, n) if st[i, 4] >= 25]).astype(np.uint8)
warm = (f[..., 0] - f[..., 2] > 8) & (L < 150)  # ropes, banners, rims: the sky is always bluer than red
front[warm & ~(low & cloudish)] = 1
# the islands' undersides, as magenta as the clouds below them
front |= zone([(0, 300), (330, 380), (340, 420), (262, 500), (130, 522), (0, 534)])
front |= zone([(1042, 440), (W, 380), (W, 600), (1290, 590), (1200, 545), (1110, 520), (1046, 472)])
front[440:540, 225:330] |= (dark | warm)[440:540, 225:330].astype(np.uint8)
# the torii island whole, its right tip included, up to the right island's lit rim (which stays near)
MID = zone([(385, 330), (535, 330), (565, 480), (385, 480)]) | zone([(830, 300), (1038, 300), (1044, 328), (1062, 360), (1072, 398),
                                                                    (1070, 433), (1060, 441), (1049, 449), (1036, 453), (1035, 485), (800, 480)])
RIGHT = zone([(975, 0), (W, 0), (W, 700), (1040, 700), (1040, 480), (1034, 470), (1034, 455), (1056, 300), (975, 200)])
# the thin crack hanging from the tower's side: all of it rides with the tower
ROPE = zone([(1038, 200), (1052, 200), (1058, 330), (1044, 330)])
front[(ROPE == 1) & (L < 110)] = 1
LEFT = zone([(0, 0), (460, 0), (460, 330), (380, 330), (380, 600), (0, 600)])
mid = front & MID
near = front & (LEFT | RIGHT | ROPE) & (1 - MID)
front = mid | near
near0 = near.copy()
np.save(f"{OUT}/front.npy", front)
ov = rgb.copy()
ov[front == 0] = (ov[front == 0] * 0.35 + np.array([0, 255, 0]) * 0.65).astype(np.uint8)
Image.fromarray(ov).save(f"{OUT}/front_check.png")

# --- layers -------------------------------------------------------------------------------------------------------
front = cv2.dilate(front, np.ones((5, 5), np.uint8))  # lit rims ride with their island
mid, near = mid & front, front & (1 - mid)
mid = cv2.dilate(mid, np.ones((5, 5), np.uint8)) & front & (1 - near0)  # rims only: never a near island's own pixels
near = front & (1 - mid)
sky = cv2.inpaint(rgb, front, 9, cv2.INPAINT_TELEA)
# the clouds run in horizontal bands: refill each hidden run by mirroring the sky beside it along its row (not in
# PLAIN: a pale block of cloud with a straight edge showed there, between the torii island and the right one)
PLAIN = zone([(1060, 425), (1130, 425), (1130, 452), (1060, 452)])
for y in range(H):
    row = front[y]
    x = 0
    while x < W:
        if not row[x]:
            x += 1
            continue
        a = x
        while x < W and row[x]:
            x += 1
        b = x - 1  # hidden run [a, b]
        for xi in range(a, b + 1):
            src = 2 * a - xi - 1 if (b == W - 1 or (a > 0 and xi - a < b - xi)) else 2 * b - xi + 1
            if 0 <= src < W and not row[src] and not PLAIN[y, xi]:
                sky[y, xi] = rgb[y, src]
sky = np.where(front[..., None] == 1, cv2.GaussianBlur(sky, (1, 3), 0), sky)  # soften the seams between rows

def save(name, img, a):
    Image.fromarray(np.dstack([img, (a * 255).astype(np.uint8)])).save(f"{OUT}/{name}.png")

save("lunaire_sky", sky, np.ones((H, W), np.uint8))
# the torii island goes on behind the right island: mirror its last pixels under the near layer, so the two layers
# sliding apart (about 24 px at most) show more island, not a straight edge
mid_rgb, pad = rgb.copy(), np.zeros_like(mid)
under = np.zeros_like(mid)  # columns the island spans just above: past them, above the rim, is sky
for k in range(1, 25):
    under[k:] |= mid[:-k]
for y, x in zip(*np.nonzero(mid[:, :-1] & near[:, 1:])):
    n = 0
    while n < 28 and x + 1 + n < W and near[y, x + 1 + n] and under[y, x + 1 + n] and x - n >= 0:
        n += 1
    mid_rgb[y, x + 1:x + 1 + n] = rgb[y, x - n + 1:x + 1][::-1]
    pad[y, x + 1:x + 1 + n] = 1
tip = (zone([(1034, 450), (1064, 450), (1064, 462), (1034, 462)]) == 1) & (mid_rgb.mean(axis=2) > 120)
mid_rgb[tip] = mid_rgb[452, 1050]  # the right island's lit tip, drawn over this one: it stays near
save("lunaire_mid", mid_rgb, mid | pad)
save("lunaire_near", rgb, near)
