# Картинки для дыма и следов шин. python Tools/Textures/make_effects.py Assets/Art/Effects
import os, sys
import numpy as np
from PIL import Image
from scipy.ndimage import gaussian_filter

out = sys.argv[1]
os.makedirs(out, exist_ok=True)

# Дым: четыре разных клуба, прозрачность в альфа-канале.
rng = np.random.default_rng(1)
N = 512
sheet = np.zeros((1024, 1024, 4), np.uint8)
y, x = np.mgrid[-1:1:N * 1j, -1:1:N * 1j]
for k in range(4):
    n = sum(gaussian_filter(rng.standard_normal((N, N)), s) * s * w for s, w in [(48, 1), (22, .7), (10, .45), (5, .25)])
    n /= n.std()
    r = np.sqrt(x * x + y * y) + n * .09
    a = np.clip((.82 - r) / .6, 0, 1)
    a = a * a * (3 - 2 * a) * np.clip(.85 + n * .12, 0, 1)
    cell = (slice(k // 2 * N, k // 2 * N + N), slice(k % 2 * N, k % 2 * N + N))
    sheet[cell][..., :3] = (np.clip(.9 + n * .05, 0, 1) * 255)[..., None]
    sheet[cell][..., 3] = a * 255
Image.fromarray(sheet).save(os.path.join(out, "Smoke.png"))

# След шины: мягкие края, дорожки протектора, неровности вдоль.
rng = np.random.default_rng(4)
W, H = 128, 512
x = np.linspace(-1, 1, W)
edge = np.clip((1 - np.abs(x)) / .18, 0, 1)
edge = edge * edge * (3 - 2 * edge)
ribs = .82 + .18 * np.cos(x * np.pi * 5)
long = gaussian_filter(rng.standard_normal((H, W)), (60, 1.2), mode="wrap")
fine = gaussian_filter(rng.standard_normal((H, W)), (3, 1), mode="wrap")
a = np.clip(edge * ribs * (.82 + .13 * long / long.std() + .09 * fine / fine.std()), 0, 1)
Image.fromarray(np.dstack([np.full((H, W, 3), 255, np.uint8), (a * 255).astype(np.uint8)])).save(os.path.join(out, "TireMark.png"))

# Рисунок ближнего света фар: яркая полоса под горизонтом, справа выше, у самого бампера темнее.
v, u = np.mgrid[1:-1:256j, -1:1:256j]             # v вверх, u вправо
line = np.where(u > 0, np.minimum(u * .26, .10), 0) - .02
cut = np.clip((line - v) / .035, 0, 1)             # выше линии света почти нет
beam = np.exp(-((v - line) / .17) ** 2) + .16 * np.exp(-((v + .35) / .4) ** 2)
beam *= np.minimum(1, .17 / np.maximum(.01, line - v)) ** 1.7        # чем ближе к бамперу, тем слабее: иначе асфальт выгорает
beam *= np.exp(-(np.abs(u) / .52) ** 2) * (cut * .985 + .015)
beam *= np.clip((1 - np.hypot(u, v)) / .15, 0, 1)
beam = gaussian_filter(beam, 1.5); beam /= beam.max()
Image.fromarray((beam ** (1 / 2.2) * 255).astype(np.uint8)).convert("RGB").save(os.path.join(out, "Headlight.png"))

# Мягкое пятно: огонь из выхлопа, искры.
yy, xx = np.mgrid[-1:1:128j, -1:1:128j]
spot = np.clip(1 - np.hypot(xx, yy), 0, 1) ** 2.2
Image.fromarray(np.dstack([np.full((128, 128, 3), 255, np.uint8), (spot * 255).astype(np.uint8)])).save(os.path.join(out, "Glow.png"))
