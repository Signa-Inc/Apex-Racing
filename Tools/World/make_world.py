# Холмы вокруг полигона, раллийная дорога, перевал, лесное кольцо, деревья, трава и камни. Результат читает WorldBuilder.cs.
# Запуск из корня проекта: python -P Tools/World/make_world.py [картинка для просмотра]
import re, sys
import numpy as np
from scipy import ndimage as nd
from scipy.spatial import cKDTree
from PIL import Image

OUT = 'Assets/Art/World/'
N, STEP = 2049, 2.0                       # точек по стороне, м между ними
X0, Z0 = 290 - 2048, 320 - 2048           # угол карты
HEIGHT, GROUND = 420.0, -0.03             # полная высота карты и уровень плоской части
LEVEL = 4096                              # ступень (из 32766), на которой лежит плоская часть
ROAD = 4.6                                # половина ширины раллийной дороги
rng = np.random.default_rng(20)

def loop_points(name):
    text = open('Assets/Scripts/Editor/ProvingGroundBuilder.cs', encoding='utf-8').read()
    body = text[text.index('Vector2[] ' + name):]
    body = body[:body.index('};')]
    return np.array([[float(a), float(b)] for a, b in re.findall(r'new Vector2\((-?[\d.]+)f?, (-?[\d.]+)f?\)', body)])

def spline(points, step):
    """Замкнутая гладкая линия с точками через равные промежутки (та же, что в ProvingGroundBuilder)."""
    n, dense = len(points), []
    for i in range(n):
        p0, p1, p2, p3 = (points[(i + k) % n] for k in (-1, 0, 1, 2))
        t0 = 0; t1 = t0 + np.linalg.norm(p1 - p0) ** .5; t2 = t1 + np.linalg.norm(p2 - p1) ** .5; t3 = t2 + np.linalg.norm(p3 - p2) ** .5
        for u in np.linspace(t1, t2, 60, endpoint=False):
            a1 = ((t1 - u) * p0 + (u - t0) * p1) / (t1 - t0); a2 = ((t2 - u) * p1 + (u - t1) * p2) / (t2 - t1); a3 = ((t3 - u) * p2 + (u - t2) * p3) / (t3 - t2)
            b1 = ((t2 - u) * a1 + (u - t0) * a2) / (t2 - t0); b2 = ((t3 - u) * a2 + (u - t1) * a3) / (t3 - t1)
            dense.append(((t2 - u) * b1 + (u - t1) * b2) / (t2 - t1))
    dense = np.array(dense)
    way = np.r_[0, np.cumsum(np.linalg.norm(np.roll(dense, -1, 0) - dense, axis=1))]
    count = int(round(way[-1] / step))
    at = np.arange(count) * way[-1] / count
    ring = np.vstack([dense, dense[:1]])
    return np.stack([np.interp(at, way, ring[:, k]) for k in (0, 1)], 1), way[-1] / count

def noise(scale, octaves, gain=0.5, ridged=False):
    """Гладкий шум: scale — размер холма в метрах."""
    total, power, amount = np.zeros((N, N), np.float32), 0, 1.0
    for _ in range(octaves):
        cells = int(np.ceil(N * STEP / scale)) + 4
        grid = rng.random((cells, cells)).astype(np.float32)
        at = np.arange(N) * STEP / scale + 1 + rng.random()
        layer = nd.map_coordinates(nd.spline_filter(grid, 3), np.meshgrid(at, at, indexing='ij'), order=3, prefilter=False, mode='nearest')
        layer = np.clip(layer, 0, 1)
        total += amount * (1 - abs(2 * layer - 1) if ridged else layer)
        power += amount; amount *= gain; scale *= 0.5
    return total / power

def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)

axis = np.arange(N) * STEP
Z, X = np.meshgrid(Z0 + axis, X0 + axis, indexing='ij')       # строки — z, столбцы — x

# --- Где земля должна остаться плоской: расстояние до всего построенного ---
flat = np.ones((N, N), bool)
def cell(x, z): return np.clip(np.round((np.asarray(z) - Z0) / STEP).astype(int), 0, N - 1), np.clip(np.round((np.asarray(x) - X0) / STEP).astype(int), 0, N - 1)
def block(x0, x1, z0, z1):
    a, b = cell(x0, z0), cell(x1, z1)
    flat[a[0]:b[0] + 1, a[1]:b[1] + 1] = False
for name in ('Loop', 'DriftLoop'):
    line, _ = spline(loop_points(name), 2.0)
    flat[cell(line[:, 0], line[:, 1])] = False
roads = flat.copy()
block(-180, -5, -20, 140); block(-314, -179, -7, 7); block(0, 45, -30, 115); block(-570, -520, -70, -20)
block(470, 675, 440, 460)
paved = nd.distance_transform_edt(flat).astype(np.float32) * STEP      # до асфальта полигона
CITY = (640, 1853, -212, 633)                # x от и до, z от и до: те же числа, что в CityBuilder
block(*CITY)
away = nd.distance_transform_edt(flat).astype(np.float32) * STEP       # до любой постройки
GARAGE = 60

# --- Рельеф: пологие холмы рядом, горы к краям ---
edge = np.minimum(np.minimum(X - X0, X0 + 4096 - X), np.minimum(Z - Z0, Z0 + 4096 - Z))
hills = noise(620, 5, 0.42) * 0.72 + noise(1500, 3) * 0.28
hills = smooth(0.28, 0.80, hills) * 105
mountains = (noise(900, 6, 0.5, ridged=True) ** 1.6) * 300 * smooth(560, 60, edge)
# Расстояние размыто, иначе посередине между дорогами остаются острые гребни.
rise = smooth(35, 420, nd.gaussian_filter(away, 22)) * smooth(28, 110, away)
land = (hills + mountains) * rise + noise(90, 3) * 2.2 * smooth(25, 90, away)

# --- Раллийная дорога ---
RALLY = np.array([(60, 1215), (300, 1225), (540, 1175), (740, 1040), (960, 930), (1180, 935), (1370, 1040), (1420, 1210), (1300, 1345), (1120, 1350),
    (960, 1420), (900, 1580), (985, 1720), (1080, 1850), (980, 1985), (780, 2010), (640, 1930), (590, 1770), (470, 1640), (300, 1620),
    (190, 1730), (60, 1865), (-140, 1915), (-330, 1850), (-390, 1700), (-330, 1560), (-400, 1420), (-570, 1375), (-740, 1290), (-770, 1120),
    (-660, 985), (-480, 975), (-340, 1075), (-160, 1170)], float)
way, step = spline(RALLY, 4.0)
count = len(way)
heading = np.unwrap(np.arctan2(*(np.roll(way, -1, 0) - np.roll(way, 1, 0)).T))
curve = nd.gaussian_filter1d(np.r_[np.diff(heading), heading[0] - heading[-1] + 2 * np.pi * np.round((heading[-1] - heading[0]) / 2 / np.pi)], 2, mode='wrap') / step
soft = nd.gaussian_filter(land, 14)
up = nd.map_coordinates(soft, [(way[:, 1] - Z0) / STEP, (way[:, 0] - X0) / STEP], order=1)
up = nd.gaussian_filter1d(up, 14, mode='wrap')
# Круче 12% дорога не идёт: берём середину между самой высокой и самой низкой линией с таким уклоном.
gap = np.abs(np.arange(count)[:, None] - np.arange(count)[None]); gap = np.minimum(gap, count - gap) * step * 0.12
up = ((up[None] + gap).min(1) + (up[None] - gap).max(1)) / 2
up = nd.gaussian_filter1d(up, 6, mode='wrap')
# Трамплины: на самых прямых местах, не ближе 300 м друг от друга и не у старта.
# В воздухе машина летит прямо, поэтому смотрим 40 м до гребня и 130 м после него.
bend = nd.maximum_filter1d(abs(curve), 43, mode='wrap', origin=-11)
jumps = []
for i in np.argsort(bend):
    if min(i, count - i) * step < 260: continue
    if all(min(abs(i - j), count - abs(i - j)) * step > 300 for j in jumps): jumps.append(int(i))
    if len(jumps) == 9 or bend[i] > 1 / 260: break
jumps.sort()
for k, j in enumerate(jumps):
    length, tall = (58, 2.3) if k % 3 == 1 else (46, 1.5)
    d = ((np.arange(count) - j + count // 2) % count - count // 2) * step
    # Въезд пологий, за гребнем земля уходит вниз.
    up += np.where(abs(d) < length / 2, tall * 0.5 * (1 + np.cos(2 * np.pi * d / length)), 0) - tall * 0.6 * np.exp(-((d - length * 0.95) / (length * 0.42)) ** 2)
# Гребень прямо в повороте выбрасывает с дороги: в поворотах профиль сглаживаем сильнее, на прямых оставляем острым.
turning = smooth(1 / 420, 1 / 240, nd.maximum_filter1d(abs(curve), 9, mode='wrap'))
for j in jumps: turning[(np.arange(j - 9, j + 16)) % count] = 0
turning = nd.gaussian_filter1d(turning, 5, mode='wrap')
for _ in range(2): up = up + (nd.gaussian_filter1d(up, 13, mode='wrap') - up) * turning
crest = -(np.roll(up, 3) - 2 * up + np.roll(up, -3)) / (3 * step) ** 2
print('jumps at', jumps, 'sharpest crest in a bend %.4f' % (crest * (turning > 0.8)).max())
near0 = np.exp(-(((np.arange(count) + count // 2) % count - count // 2) * step / 70.0) ** 2)
up = up * (1 - near0) + up[0] * near0                             # у старта ровно
print(f'rally {count * step:.0f} m, height {up.min():.0f}..{up.max():.0f} m, steepest {100 * abs(np.diff(up)).max() / step:.0f}%, jumps {len(jumps)}, tightest R {1 / abs(curve).max():.0f} m')

# Земля подходит к дороге: рядом — чуть ниже полотна, дальше плавно возвращается к холму.
fine = np.arange(0, count, 0.25)
road = np.stack([np.interp(fine, np.arange(count + 1), np.r_[way[:, k], way[0, k]]) for k in (0, 1)], 1)
roadUp = np.interp(fine, np.arange(count + 1), np.r_[up, up[0]])
far, nearest = cKDTree(road).query(np.stack([X.ravel(), Z.ravel()], 1), distance_upper_bound=90, workers=2)
far = far.reshape(N, N).astype(np.float32); nearest = np.minimum(nearest.reshape(N, N), len(roadUp) - 1)
target = roadUp[nearest].astype(np.float32)
pull = 1 - smooth(ROAD + 2.2, 60, np.where(np.isinf(far), 1e3, far))
side = np.clip(land - target, -14, 14)                            # выемки и насыпи не глубже 14 м
land = np.where(pull > 0, target - 0.12 * smooth(ROAD + 7, ROAD + 2, far) + side * (1 - pull) + (land - target - side) * smooth(0.55, 0, pull), land)

# --- Асфальтовые дороги: горный перевал и лесное кольцо ---
def rounded(corners, step):
    """Ломаная со скруглёнными углами: (x, z, радиус). Шпилька — два угла подряд на расстоянии двух радиусов."""
    dense, n = [], len(corners)
    P = np.array([c[:2] for c in corners], float)
    for i in range(n):
        a, b, c = P[i - 1], P[i], P[(i + 1) % n]
        u, v = (a - b), (c - b)
        lu, lv = np.linalg.norm(u), np.linalg.norm(v); u /= lu; v /= lv
        half = np.arccos(np.clip(u @ v, -1, 1)) / 2
        cut = min(corners[i][2] / np.tan(half), lu * .5, lv * .5)          # сколько срезать от угла
        radius = cut * np.tan(half)
        middle = b + (u + v) / np.linalg.norm(u + v) * radius / np.sin(half)
        from_, to = b + u * cut - middle, b + v * cut - middle
        a0 = np.arctan2(from_[1], from_[0]); da = (np.arctan2(to[1], to[0]) - a0 + np.pi) % (2 * np.pi) - np.pi
        for q in np.linspace(0, 1, max(3, int(abs(da) * radius / 1.0))): dense.append(middle + radius * np.array([np.cos(a0 + da * q), np.sin(a0 + da * q)]))
    def even(line, gap):
        ring = np.vstack([line, line[:1]]); way = np.r_[0, np.cumsum(np.linalg.norm(np.diff(ring, axis=0), axis=1))]
        count = int(round(way[-1] / gap)); at = np.arange(count) * way[-1] / count
        return np.stack([np.interp(at, way, ring[:, k]) for k in (0, 1)], 1), way[-1] / count
    fine, gap = even(np.array(dense), 1.0)
    fine = nd.gaussian_filter1d(fine, 7, axis=0, mode='wrap')               # руль поворачивается плавно, а не рывком
    return even(fine, step)

def bends(line, step):
    a, b = np.roll(line, 3, 0), np.roll(line, -3, 0)
    u, v = line - a, b - line
    return np.arctan2(u[:, 0] * v[:, 1] - u[:, 1] * v[:, 0], (u * v).sum(1)) / (3 * step)

PASS = [(-150, -560, 60), (360, -545, 70), (600, -600, 60), (680, -700, 45),
    (390, -745, 17), (384, -780, 17), (690, -815, 17), (694, -851, 17), (420, -900, 17), (416, -935, 17), (730, -965, 18), (734, -1002, 18),
    (560, -1050, 50), (430, -1025, 40), (300, -1110, 40), (370, -1230, 35), (250, -1330, 45), (120, -1270, 35), (30, -1375, 40), (-110, -1385, 50),
    (-210, -1300, 30), (-120, -1200, 22), (-160, -1165, 22), (-390, -1250, 17), (-415, -1222, 17), (-190, -1100, 17), (-212, -1068, 17), (-450, -1130, 18),
    (-478, -1100, 18), (-265, -965, 17), (-285, -932, 17), (-500, -960, 40), (-560, -840, 40), (-420, -790, 30), (-440, -690, 35), (-330, -580, 45)]
FOREST = [(-1020, 640, 60), (-1020, 250, 45), (-930, 150, 30), (-1010, 60, 28), (-930, -60, 40), (-960, -250, 60), (-870, -390, 45), (-930, -520, 24), (-1050, -470, 22),
    (-1120, -560, 32), (-1290, -540, 45), (-1330, -390, 18), (-1230, -330, 18), (-1260, -215, 26), (-1400, -200, 40), (-1480, -60, 60), (-1360, 40, 24), (-1420, 150, 24),
    (-1300, 230, 30), (-1200, 130, 26), (-1130, 230, 30), (-1210, 380, 35), (-1420, 380, 30), (-1470, 500, 24), (-1360, 570, 24), (-1340, 720, 45), (-1150, 800, 60)]

def grade(up, step, most):
    """Профиль без подъёмов круче most."""
    n = len(up); gap = np.abs(np.arange(n)[:, None] - np.arange(n)[None]); gap = np.minimum(gap, n - gap) * step * most
    return ((up[None] + gap).min(1) + (up[None] - gap).max(1)) / 2

def carve(land, line, up, half, reach):
    """Подгоняет холм под дорогу: рядом земля вровень с полотном, дальше склон без ступенек между соседними витками."""
    lo, hi = line.min(0) - reach - 40, line.max(0) + reach + 40
    a, b = cell(lo[0], lo[1]), cell(hi[0], hi[1])
    part = (slice(a[0], b[0] + 1), slice(a[1], b[1] + 1))
    x, z = X[part], Z[part]
    coarse = (slice(None, None, 4), slice(None, None, 4))
    spots = np.stack([x[coarse].ravel(), z[coarse].ravel()], 1)
    base = np.empty(len(spots))
    for k in range(0, len(spots), 4000):
        d2 = ((spots[k:k + 4000, None] - line[None]) ** 2).sum(-1) + 60
        w = d2 ** -2.0
        base[k:k + 4000] = (w * up).sum(1) / w.sum(1)
    shape = x[coarse].shape
    base = nd.map_coordinates(base.reshape(shape), [np.arange(x.shape[0])[:, None] / 4 * np.ones(x.shape), np.arange(x.shape[1])[None] / 4 * np.ones(x.shape)], order=1, mode='nearest')
    ring = np.vstack([line, line[:1]]); n = len(line); at = np.arange(0, n, 0.25)
    road = np.stack([np.interp(at, np.arange(n + 1), ring[:, k]) for k in (0, 1)], 1); tall = np.interp(at, np.arange(n + 1), np.r_[up, up[0]])
    d, i = cKDTree(road).query(np.stack([x.ravel(), z.ravel()], 1), workers=2)
    d = d.reshape(x.shape).astype(np.float32); target = tall[i].reshape(x.shape)
    old = land[part]
    rough = (old - nd.gaussian_filter(old, 25)) * smooth(18, 120, d)            # мелкий рельеф старых холмов остаётся
    hill = base + np.clip(rough, -14, 22) + noise(150, 3)[part] * 9 * smooth(14, 80, d)
    hill = old + (hill - old) * smooth(reach, reach * 0.3, d)
    hill += (target - hill) * smooth(half + 13, half + 4, d)
    hill -= 0.14 * smooth(half + 9, half + 3, d)
    land[part] = hill
    whole = np.full(land.shape, 1e3, np.float32); whole[part] = d
    return whole

paths = {}
soft = nd.gaussian_filter(land, 18)
def natural(line): return nd.map_coordinates(soft, [(line[:, 1] - Z0) / STEP, (line[:, 0] - X0) / STEP], order=1)
for name, corners, half, most, reach in (('pass', PASS, 4.6, 0.10, 330), ('forest', FOREST, 5.6, 0.07, 190)):
    line, gap = rounded(corners, 4.0)
    if name == 'pass':
        # Подъём задаём сами: от старта в долине до вершины и обратно.
        meters = np.arange(len(line)) * gap
        def spot(x, z): return float(meters[np.argmin(((line - (x, z)) ** 2).sum(1))])
        keys = [(-150, -560, 6), (360, -545, 8), (680, -700, 22), (694, -835, 66), (416, -915, 90), (734, -985, 118), (430, -1025, 148), (300, -1110, 160), (250, -1330, 186), (30, -1375, 196),
                (-210, -1300, 190), (-140, -1180, 178), (-400, -1236, 152), (-200, -1084, 128), (-465, -1115, 100), (-275, -950, 74), (-560, -840, 44), (-440, -690, 22), (-330, -580, 10)]
        s = np.array([spot(x, z) for x, z, _ in keys]); h = np.array([k[2] for k in keys], float); order = np.argsort(s); s, h = s[order], h[order]
        total = len(line) * gap
        tall = np.interp(meters, np.r_[s[-1] - total, s, s[0] + total], np.r_[h[-1], h, h[0]])
    else: tall = np.minimum(natural(line) * 0.8 + 4, 70)
    tall = nd.gaussian_filter1d(grade(nd.gaussian_filter1d(tall, 8, mode='wrap'), gap, most), 9, mode='wrap')
    near0 = np.exp(-(((np.arange(len(line)) - 6 + len(line) // 2) % len(line) - len(line) // 2) * gap / 45.0) ** 2)
    tall = tall * (1 - near0) + tall[6] * near0
    k = bends(line, gap)
    paths[name] = (line, tall, half, carve(land, line, tall, half, reach))
    print(f'{name}: {len(line) * gap:.0f} m, height {tall.min():.0f}..{tall.max():.0f} m, steepest {100 * abs(np.diff(tall)).max() / gap:.1f}%, tightest R {1 / abs(k).max():.1f} m, bends tighter than 40 m: {nd.label(abs(k) > 1 / 40)[1]}')
# Общее расстояние до ближайшей дороги, приведённое к ширине раллийной: ниже им пользуются лес, трава и камни.
tarmac = np.full((N, N), 1e3, np.float32)
for line, tall, half, d in paths.values(): tarmac = np.minimum(tarmac, d - half + ROAD)
pull = np.maximum(pull, smooth(26, 9, tarmac))

# Склоны не круче 36 градусов: на отвесных скалах картинка земли растягивается в полосы. Возле дороги ничего не трогаем.
gentle, tilt = land.copy(), 0.72 * STEP
for _ in range(220):
    before = gentle
    calm = np.pad(gentle, 1, mode='edge')
    straight = np.minimum(np.minimum(calm[:-2, 1:-1], calm[2:, 1:-1]), np.minimum(calm[1:-1, :-2], calm[1:-1, 2:])) + tilt
    corner = np.minimum(np.minimum(calm[:-2, :-2], calm[2:, 2:]), np.minimum(calm[:-2, 2:], calm[2:, :-2])) + tilt * 1.414
    gentle = np.minimum(gentle, np.minimum(straight, corner))
    if np.abs(before - gentle).max() < 0.02: break
gentle = nd.gaussian_filter(gentle, 1.6)
land = gentle + (land - gentle) * smooth(0.35, 0.8, pull)
land = np.maximum(land, 0)
land[away < 30] = 0

level = np.round(land / HEIGHT * 32766).astype(int) + LEVEL
level = np.clip(level, 0, 32766)
height = (level - LEVEL) * HEIGHT / 32766
slope = np.hypot(*np.gradient(nd.gaussian_filter(height, 0.7), STEP))

# --- Слои земли: трава, лесная подстилка, скала, грунт ---
patch, wood = noise(140, 3), noise(330, 4)
far = np.where(np.isinf(far), 1e3, far)
gravel = far
far = np.minimum(far, tarmac)
forest = smooth(0.50, 0.60, wood) * smooth(40, 110, away) * smooth(0.75, 0.55, slope)
rock = smooth(0.46, 0.72, slope + (patch - .5) * .3)
dirt = np.maximum(np.maximum(smooth(ROAD + 7 + patch * 6, ROAD + 1, gravel), smooth(ROAD + 2 + patch * 3, ROAD + 1, tarmac)), smooth(0.70, 0.82, patch) * 0.6)
dirt = np.maximum(dirt, smooth(12, 7, np.where(away < 40, nd.distance_transform_edt(roads) * STEP, 99)) * 0.35)
layers = np.stack([np.ones_like(rock), forest * 0.95, rock, dirt], -1)
for top in (3, 2, 1):                                             # верхний слой забирает своё у нижних
    layers[..., :top] *= (1 - layers[..., top:top + 1])
layers /= layers.sum(-1, keepdims=True)
half = layers[:2048, :2048].reshape(1024, 2, 1024, 2, 4).mean((1, 3))

# --- Трава: сколько кустиков на клетке 2×2 м ---
open_ = smooth(7.5, 11, paved) * smooth(ROAD + 1.2, ROAD + 3.2, far) * (away > 0) * smooth(0.6, 0.4, slope) * (1 - 0.75 * forest) * (1 - 0.8 * smooth(.3, .8, layers[..., 3]))
grass = np.round(np.clip(open_ * (0.45 + 0.9 * noise(26, 2)) * 4, 0, 6)).astype(np.uint8)[:2048, :2048]
grass[(X[:2048, :2048] > CITY[0]) & (X[:2048, :2048] < CITY[1]) & (Z[:2048, :2048] > CITY[2]) & (Z[:2048, :2048] < CITY[3])] = 0

# --- Деревья и камни ---
def scatter(amount, chance, gap):
    x, z = X0 + 20 + rng.random(amount) * 4056, Z0 + 20 + rng.random(amount) * 4056
    c = cell(x, z)
    keep = rng.random(amount) < chance[c]
    x, z = x[keep], z[keep]
    order, tree, taken = np.arange(len(x)), cKDTree(np.stack([x, z], 1)), np.zeros(len(x), bool)
    for i in order:
        if taken[i]: continue
        for j in tree.query_ball_point((x[i], z[i]), gap):
            if j > i: taken[j] = True
    return x[~taken], z[~taken]

safe = smooth(ROAD + 5.5, ROAD + 9, far) * smooth(24, 34, away)
border = smooth(ROAD + 45, ROAD + 12, far) * smooth(0.42, 0.52, wood)       # вдоль ралли лес стоит гуще: так скорость заметнее
view = smooth(1900, 900, np.hypot(X - 290, Z - 900))
trees = scatter(260000, np.clip(forest * (0.30 + 0.50 * view) + border * 0.7 + 0.016, 0, 1) * safe * smooth(0.8, 0.6, slope) * smooth(230, 170, height), 4.6)
rocks = scatter(26000, np.clip(rock * 0.25 + smooth(ROAD + 30, ROAD + 8, far) * 0.10 + 0.006, 0, 1) * smooth(ROAD + 3.5, ROAD + 5, far) * smooth(24, 34, away), 6.0)
kind = nd.map_coordinates(noise(260, 3), [(trees[1] - Z0) / STEP, (trees[0] - X0) / STEP], order=1)
kinds = np.where(kind + rng.normal(0, 0.06, len(kind)) > 0.52, rng.integers(0, 3, len(kind)), 3 + rng.integers(0, 3, len(kind)))
print(f'trees {len(trees[0])}, rocks {len(rocks[0])}, grass tufts {int(grass.sum())}')

import os
os.makedirs(OUT, exist_ok=True)
level.astype('<u2').tofile(OUT + 'height.bytes')
np.round(half * 255).astype(np.uint8).tofile(OUT + 'layers.bytes')
grass.tofile(OUT + 'grass.bytes')
items = np.concatenate([np.stack([trees[0], trees[1], kinds], 1), np.stack([rocks[0], rocks[1], 6 + rng.integers(0, 3, len(rocks[0]))], 1)])
items.astype('<f4').tofile(OUT + 'items.bytes')
np.concatenate([np.stack([way[:, 0], up + GROUND + 0.02, way[:, 1]], 1).ravel(), np.array(jumps + [len(jumps)], float)]).astype('<f4').tofile(OUT + 'rally.bytes')

for name, (line, tall, half, _) in paths.items():
    np.stack([line[:, 0], tall + GROUND + 0.02, line[:, 1]], 1).astype('<f4').tofile(OUT + name + '.bytes')

if len(sys.argv) > 1:
    light = np.clip(0.55 + 0.9 * (np.gradient(height, STEP)[1] - np.gradient(height, STEP)[0]), 0.1, 1.2)
    tone = layers @ np.array([[.42, .55, .28], [.25, .33, .18], [.55, .53, .5], [.6, .45, .3]])
    picture = np.clip(tone * light[..., None] * 255, 0, 255).astype(np.uint8)
    picture[paved < 8] = (40, 40, 45); picture[gravel < ROAD] = (230, 190, 120); picture[tarmac < ROAD] = (250, 250, 255)
    picture[cell(trees[0], trees[1])] = (20, 60, 20)
    for j in jumps: picture[cell(*(way[j] + rng.normal(0, 6, (60, 2))).T)] = (255, 0, 0)
    Image.fromarray(picture[::-1]).resize((1200, 1200)).save(sys.argv[1])
    line = np.zeros((220, count, 3), np.uint8)
    for i in range(count): line[219 - int(np.clip(up[i] * 1.8, 0, 219)):, i] = (120, 160, 90)
    Image.fromarray(line).resize((1200, 220)).save(sys.argv[1].replace('.png', '_line.png'))
