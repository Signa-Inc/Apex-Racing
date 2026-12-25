# Драг-полоса на склоне к востоку от города: ровная терраса и съезд к ней с сельского кольца.
# Правит готовые файлы make_world.py, повторный запуск ничего не портит. Полосу строит DragwayBuilder.cs, числа там те же.
# Запуск из корня проекта после make_world.py: python -P Tools/World/make_dragway.py, потом draw_map.py
import os
import numpy as np
from scipy import ndimage as nd

OUT = os.environ.get('WORLD_OUT', 'Assets/Art/World/')
N, STEP, LEVEL, HEIGHT = 2049, 2.0, 4096, 420.0
X0, Z0 = 290 - 2048, 320 - 2048
MIDDLE, UP, START, END, FLAT = 2030.0, 22.0, -1450.0, 800.0, 27.0      # середина полосы, её высота, концы, половина ровной площадки

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)

axis = np.arange(N) * STEP
Z, X = np.meshgrid(Z0 + axis, X0 + axis, indexing='ij')
land = (np.fromfile(OUT + 'height.bytes', '<u2').reshape(N, N).astype(float) - LEVEL) * HEIGHT / 32766
before = land.copy()

# --- Терраса: выше неё склон срезан, ниже подсыпан ---
out = np.hypot(np.maximum(abs(X - MIDDLE) - FLAT, 0), np.maximum(np.maximum(START - 16 - Z, Z - END - 24), 0))
rng = np.random.default_rng(5)
def noise(scale):
    cells = int(np.ceil(N * STEP / scale)) + 4
    at = np.arange(N) * STEP / scale + 1
    return nd.map_coordinates(rng.random((cells, cells)), np.meshgrid(at, at, indexing='ij'), order=3, mode='nearest') - 0.5
bumps = (noise(46) * 9 + noise(17) * 3) * smooth(4, 45, out)
land = np.minimum(land, UP - 0.12 + out * 0.60 + np.maximum(bumps, -out * 0.3))
land = np.maximum(land, UP - 0.12 - out * 0.58)

# --- Съезд: от сельского кольца вверх к полосе ---
ring = np.fromfile(OUT + 'country.bytes', '<f4').reshape(-1, 3)
corners = np.array([(1973.5, -1088.0), (1990.0, -1078.0), (2004.0, -1050.0), (2008.0, -1005.0), (2014.0, -972.0), (MIDDLE, -962.0)])
begin = ring[np.argmin(np.hypot(ring[:, 0] - corners[0, 0], ring[:, 2] - corners[0, 1]))]
corners[0] = begin[[0, 2]]
Q, dense = np.vstack([2 * corners[0] - corners[1], corners, 2 * corners[-1] - corners[-2]]), []
for i in range(1, len(Q) - 2):
    for u in np.linspace(0, 1, 60, endpoint=False):
        a, b, c, d = Q[i - 1:i + 3]
        dense.append(0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3))
dense = np.array(dense + [corners[-1]]); ran = np.r_[0, np.cumsum(np.linalg.norm(np.diff(dense, axis=0), axis=1))]
count = int(round(ran[-1] / 4)) + 1; at = np.linspace(0, ran[-1], count)
line = np.stack([np.interp(at, ran, dense[:, k]) for k in (0, 1)], 1)
tall = begin[1] + (UP - begin[1]) * smooth(0.06, 0.86, at / ran[-1])
fine = np.linspace(0, count - 1, count * 8)
road = np.stack([np.interp(fine, np.arange(count), line[:, k]) for k in (0, 1)], 1); roadUp = np.interp(fine, np.arange(count), tall)
near = (abs(X - 2000) < 90) & (abs(Z + 1025) < 130)
d2 = (X[near][:, None] - road[None, :, 0]) ** 2 + (Z[near][:, None] - road[None, :, 1]) ** 2
i = d2.argmin(1); d = np.sqrt(d2.min(1)); hold = smooth(15, 6.5, d)
ringFar = np.hypot(X[near][:, None] - ring[None, :, 0], Z[near][:, None] - ring[None, :, 2]).min(1)
hold *= np.where(ringFar < 9, 0, 1)
away = np.full(X.shape, 1e3); away[near] = d
land[near] = land[near] * (1 - hold) + (roadUp[i] - 0.15) * hold

level = np.clip(np.round(land / HEIGHT * 32766).astype(int) + LEVEL, 0, 32766)
level.astype('<u2').tofile(OUT + 'height.bytes')
np.column_stack([line[:, 0], tall, line[:, 1]]).astype('<f4').tofile(OUT + 'stripway.bytes')
print(f'dragway link {ran[-1]:.0f} m, {begin[1]:.1f}..{UP} m, steepest {100 * np.diff(tall).max() / (ran[-1] / (count - 1)):.1f}%')
print(f'cut up to {(before - land).max():.0f} m, filled up to {(land - before).max():.0f} m')

# --- Слои, трава, деревья ---
slope = np.hypot(*np.gradient(nd.gaussian_filter(land, 0.7), STEP))
dug = np.clip(abs(land - before) / 3, 0, 1)
layers = np.fromfile(OUT + 'layers.bytes', np.uint8).reshape(1024, 1024, 4).astype(float) / 255
half = lambda a: a[:2048, :2048].reshape(1024, 2, 1024, 2).mean((1, 3))
patch = half(noise(24)) + 0.5
bare = np.stack([0.35 + 0.4 * patch, 0.10 * patch, smooth(0.42, 0.62, half(slope) + (patch - .5) * .3) * 0.9, 0.18 + 0.35 * (1 - patch)], -1)
bare /= bare.sum(-1, keepdims=True)
part = half(dug * smooth(0, 6, out))[..., None]
verge = half(smooth(3, 0, out))[..., None]
layers = layers * (1 - part) + bare * part
layers = layers * (1 - verge) + np.array([0.72, 0, 0, 0.28]) * verge
np.round(layers / layers.sum(-1, keepdims=True) * 255).astype(np.uint8).tofile(OUT + 'layers.bytes')
grass = np.fromfile(OUT + 'grass.bytes', np.uint8).reshape(2048, 2048)
x, z = X[:2048, :2048] + 1, Z[:2048, :2048] + 1
grass[(abs(x - MIDDLE) < 24) & (z > START - 8) & (z < END + 16)] = 0
grass[away[:2048, :2048] < 7.5] = 0
grass.tofile(OUT + 'grass.bytes')
items = np.fromfile(OUT + 'items.bytes', '<f4').reshape(-1, 3)
a, b = np.clip(((items[:, 1] - Z0) / STEP).round().astype(int), 0, N - 1), np.clip(((items[:, 0] - X0) / STEP).round().astype(int), 0, N - 1)
keep = (out[a, b] > 9) & (away[a, b] > 13)
items[keep].astype('<f4').tofile(OUT + 'items.bytes')
print('trees and rocks removed', (~keep).sum())
# Поля, на которые легла насыпь, убираем.
fields = np.fromfile(OUT + 'fields.bytes', '<f4').reshape(-1, 6)
def spoiled(f):
    c, s = np.cos(np.radians(f[4])), np.sin(np.radians(f[4])); u, v = (X - f[0]) * c - (Z - f[1]) * s, (X - f[0]) * s + (Z - f[1]) * c
    return abs((land - before)[(abs(u) < f[2] / 2) & (abs(v) < f[3] / 2)]).max() > 0.4
bad = np.array([spoiled(f) for f in fields]); fields[~bad].tofile(OUT + 'fields.bytes'); print('fields removed', fields[bad][:, :2].round())
