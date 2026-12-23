# Закат и ночь: снимки неба Poly Haven (CC0) перекрашиваются. Закат — огненный у горизонта, лиловый выше. Ночь — синяя, со звёздами и заревом города.
# python Tools/Textures/make_skies.py
import os
os.environ["OPENCV_IO_ENABLE_OPENEXR"] = "1"
import cv2, numpy as np
HERE = os.path.dirname(os.path.abspath(__file__)); SKY = os.path.join(HERE, "..", "..", "Assets", "Art", "Sky")

def load(path): return cv2.imread(path, cv2.IMREAD_UNCHANGED)[..., ::-1].astype(np.float32)
def save(name, x): cv2.imwrite(os.path.join(SKY, name), x[..., ::-1].astype(np.float32)); print(name, x.shape, x.mean((0, 1)), x.max())
def smooth(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
def mix(a, b, t): return a * (1 - t) + b * t
def blur(x, s):                                                         # панорама замкнута по кругу: без этого виден шов
    p = min(int(s * 3.5), x.shape[1] // 2)
    return cv2.GaussianBlur(np.concatenate([x[:, -p:], x, x[:, :p]], 1), (0, 0), s)[:, p:-p]

# --- Закат ---
x = load(os.path.join(HERE, "Sky", "belfast_sunset_puresky_4k.hdr")); h, w = x.shape[:2]
up = np.linspace(90, -90, h)[:, None]                                  # градусы над горизонтом
light = x @ np.float32([.2126, .7152, .0722])
low = blur(np.minimum(light, 8), 25)
place = np.unravel_index(np.argmax(np.where(up > -1, low, 0)), low.shape); side = place[1] / w
print("солнце", side, up[place[0], 0])
turn = np.abs((np.arange(w) / w - side + .5) % 1 - .5)[None, :] * 360
near = np.exp(-(turn / 62) ** 2) * np.exp(-(np.maximum(up, 0) / 26) ** 2)      # возле солнца
band = np.exp(-(np.maximum(up, 0) / 13) ** 2)                                      # полоса над горизонтом
base = light / np.median(light[: h // 2])                                             # 1 — обычная яркость этого неба
detail = np.clip(base / blur(base, 90), .3, 4)                  # облака без общей яркости
gradient = np.zeros((h, w, 3), np.float32)
zenith, middle, rose, fire, gold = [np.float32(c) for c in ((.13, .28, .58), (.52, .54, .74), (1.35, .78, .58), (1.5, .62, .18), (2.8, 1.45, .48))]
t = smooth(8, 62, up)[..., None]; gradient[:] = mix(middle, zenith, t)
gradient = mix(gradient, rose, (smooth(34, 2, up) * (.45 + .55 * np.exp(-(turn / 105) ** 2)))[..., None])
gradient = mix(gradient, fire, np.clip(near * 1.05 + band * .55 * np.exp(-(turn / 95) ** 2), 0, 1)[..., None])
gradient = mix(gradient, gold, np.clip(np.exp(-(turn / 20) ** 2) * np.exp(-(np.maximum(up, 0) / 7) ** 2), 0, 1)[..., None])
# Освещённые снизу облака горят, их тени лиловые.
bright = smooth(1.02, 1.7, detail)[..., None] * smooth(55, 5, up)[..., None]
dark = smooth(.98, .6, detail)[..., None]
sky = gradient * (detail[..., None] ** .8)
sky = mix(sky, np.float32([1.75, .62, .24]) * detail[..., None] * .75, bright * (.25 + .6 * np.exp(-(turn / 90) ** 2))[..., None])
sky = mix(sky, gradient * np.float32([.86, .66, .74]), dark * .5)
sun = np.exp(-((turn / 1.1) ** 2 + ((up - max(up[place[0], 0], 2.2)) / 1.1) ** 2))[..., None]
halo = np.exp(-np.sqrt((turn / 5) ** 2 + ((up - 2.2) / 5) ** 2))[..., None]
sky += sun * np.float32([60, 30, 9]) + halo * np.float32([3.2, 1.3, .28])
ground = np.float32([.16, .10, .10]); sky = mix(sky, ground, smooth(0, -4, up)[..., None])
save("sunset_fire_4k.hdr", np.maximum(sky, 0))
with open(os.path.join(SKY, "sunset_fire_4k.txt"), "w") as f: f.write(f"{side:.4f}")

# --- Ночь ---
x = load(os.path.join(SKY, "qwantani_night_puresky_4k.hdr")); h, w = x.shape[:2]
up = np.linspace(90, -90, h)[:, None]; light = x @ np.float32([.3, .5, .2])
glow = blur(light, 14); stars = np.maximum(light - glow * 1.25, 0)
milk = np.clip(glow / np.median(glow[: h // 2]), 0, 2.2)[..., None] * smooth(8, 40, up)[..., None]
base = mix(np.float32([.030, .045, .105]), np.float32([.012, .022, .072]), smooth(2, 60, up)[..., None])
sky = np.broadcast_to(base, (h, w, 3)) * (.75 + .5 * milk) + np.float32([.018, .02, .045]) * milk * .5
sky = sky + np.minimum(np.maximum(stars / max(np.percentile(stars, 99.97), 1e-6) - .16, 0) ** 1.25, 1.6)[..., None] * np.float32([.7, .8, 1.]) * smooth(3, 18, up)[..., None]
sky += np.float32([.085, .05, .045]) * np.exp(-(np.maximum(up, 0) / 9) ** 2)[..., None]      # зарево города
moon_x, moon_y = .30, 38; dx = np.abs((np.arange(w) / w - moon_x + .5) % 1 - .5)[None, :] * 360 * np.cos(np.radians(moon_y)); r = np.sqrt(dx ** 2 + (up - moon_y) ** 2)[..., None]
rng = np.random.default_rng(3); spots = cv2.resize(rng.random((64, 128)).astype(np.float32), (w, h), interpolation=cv2.INTER_CUBIC)[..., None]
sky += smooth(1.05, .92, r) * np.float32([5.2, 5.4, 5.8]) * (.72 + .4 * spots) + np.exp(-r / 3.2) * np.float32([.13, .16, .24]) + np.exp(-r / 14) * np.float32([.03, .04, .075])
sky = mix(sky, np.float32([.02, .018, .022]), smooth(0, -4, up)[..., None])
save("night_city_4k.hdr", np.maximum(sky, 0))
