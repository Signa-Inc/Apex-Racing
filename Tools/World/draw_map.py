# Рисует рельеф для карты мира (клавиша M) по тем же данным, из которых собрана земля.
# Запуск из корня проекта после make_world.py и сборки сцены: python -P Tools/World/draw_map.py
import os, re
import numpy as np
from scipy import ndimage as nd
from PIL import Image

IN, OUT = 'Assets/Art/World/', 'Assets/Resources/Map/relief.png'
N, STEP, LEVEL, HEIGHT = 2049, 2.0, 4096, 420.0
X0, Z0 = 290 - 2048, 320 - 2048
S = 2048

height = ((np.fromfile(IN + 'height.bytes', '<u2').reshape(N, N).astype(float) - LEVEL) * HEIGHT / 32766)[:S, :S]
layers = np.fromfile(IN + 'layers.bytes', np.uint8).reshape(1024, 1024, 4).astype(float)
layers = np.stack([nd.zoom(layers[..., k], 2, order=1) for k in range(4)], -1); layers /= layers.sum(-1, keepdims=True)
items = np.fromfile(IN + 'items.bytes', '<f4').reshape(-1, 3)
trees = items[items[:, 2] < 6]

def rgb(text): return np.array([int(text[i:i + 2], 16) for i in (0, 2, 4)], float) / 255
GRASS, HIGH, WOOD, ROCK, DIRT = rgb('55624d'), rgb('87846f'), rgb('33473b'), rgb('8b8a84'), rgb('7a705c')
low = np.clip(height / 190, 0, 1)[..., None]
grass = GRASS * (1 - low) + HIGH * low
tone = layers[..., :1] * grass + layers[..., 1:2] * WOOD + layers[..., 2:3] * ROCK + layers[..., 3:] * DIRT

# Лес: по настоящим деревьям, мягким пятном и крапом крон.
spots = np.zeros((S, S))
np.add.at(spots, (np.clip((trees[:, 1] - Z0) / STEP, 0, S - 1).astype(int), np.clip((trees[:, 0] - X0) / STEP, 0, S - 1).astype(int)), 1)
wood = np.clip(nd.gaussian_filter(spots, 7) * 26, 0, 1)[..., None]
tone = tone * (1 - wood * 0.75) + WOOD * wood * 0.75
crown = np.clip(nd.gaussian_filter(spots, 0.9) * 3.2, 0, 1)[..., None]
tone = tone * (1 - crown * 0.45) + rgb('24362c') * crown * 0.45

# Поля приходят из make_world.py, дома записывает сборщик сцены.
def rects(name):
    path = IN + name
    return np.fromfile(path, '<f4').reshape(-1, 6) if os.path.exists(path) else np.zeros((0, 6))
def paint(x, z, wide, deep, angle, color, amount=1.0, shift=(0, 0)):
    reach = np.hypot(wide, deep) / 2 + 3
    a0, a1 = [int(np.clip((v - Z0) / STEP, 0, S)) for v in (z - reach, z + reach)]; b0, b1 = [int(np.clip((v - X0) / STEP, 0, S)) for v in (x - reach, x + reach)]
    if a1 <= a0 or b1 <= b0: return
    zz, xx = np.meshgrid(Z0 + np.arange(a0, a1) * STEP - z - shift[1], X0 + np.arange(b0, b1) * STEP - x - shift[0], indexing='ij')
    c, s = np.cos(np.radians(angle)), np.sin(np.radians(angle))
    u, v = xx * c - zz * s, xx * s + zz * c
    mask = np.clip((wide / 2 - abs(u)) / STEP + .5, 0, 1) * np.clip((deep / 2 - abs(v)) / STEP + .5, 0, 1) * amount
    tone[a0:a1, b0:b1] = tone[a0:a1, b0:b1] * (1 - mask[..., None]) + np.asarray(color) * mask[..., None]
CROPS = [rgb('b0954f'), rgb('6b5643'), rgb('a98f35'), rgb('6f8045')]          # пшеница, пашня, подсолнухи, зелёные грядки
CROPS.append(rgb('5f7a3c'))                                                  # кукуруза: каждая вторая пашня, как в WorldBuilder.Fields
seen = [0, 0]
for x, z, wide, deep, angle, kind in rects('fields.bytes'):
    if kind == 1:
        if seen[0] > seen[1]: kind = 4
        seen[int(kind == 4)] += 1
    paint(x, z, wide, deep, angle, CROPS[int(kind)], 0.85)

# Свет с северо-запада и горизонтали через 20 м.
soft = nd.gaussian_filter(height, 1.2)
dz, dx = np.gradient(soft, STEP)
light = (1 + 0.9 * (dx * 0.7 - dz * 0.7)) / np.sqrt(1 + dx * dx + dz * dz)
tone *= np.clip(light, 0.45, 1.5)[..., None]
steep = np.maximum(np.hypot(dx, dz) * STEP, 0.02)
for gap, amount in ((20, 0.16), (100, 0.34)):
    to = abs((soft + gap / 2) % gap - gap / 2) / steep
    line = np.clip(1.15 - to, 0, 1) * (soft > 6) * amount
    tone = tone * (1 - line[..., None]) + rgb('e8e2d4') * line[..., None]

# Вода с тёмной кромкой.
text = open('Assets/Scripts/Editor/RallyScenery.cs', encoding='utf-8-sig').read()
body = text[text.index('Lakes ='):]; body = body[:body.index('};')]
zz, xx = np.meshgrid(Z0 + np.arange(S) * STEP, X0 + np.arange(S) * STEP, indexing='ij')
for found in re.findall(r'\(\s*(-?[\d.]+)f?, (-?[\d.]+)f?, (-?[\d.]+)f?, (-?[\d.]+)f?, (-?[\d.]+)f?\)', body):
    x, z, wide, deep, level = map(float, found)
    wet = (abs(xx - x) < wide / 2) & (abs(zz - z) < deep / 2) & (height < level)
    depth = np.clip(nd.distance_transform_edt(wet) / 14, 0, 1)[..., None]
    water = rgb('41636c') * (1 - depth) + rgb('2c4a55') * depth
    edge = nd.gaussian_filter(wet.astype(float), 0.8)[..., None]
    tone = tone * (1 - edge) + water * edge

# Город: светлая подложка, дома тем светлее, чем выше.
blocks = rects('blocks.bytes')
for x, z, wide, deep, angle, tall in blocks: paint(x, z, wide, deep, angle, rgb('1c2022'), 0.5, (1.5 + tall * 0.05, -1.5 - tall * 0.05))
for x, z, wide, deep, angle, tall in blocks: paint(x, z, wide, deep, angle, rgb('8f8a80') + (rgb('d9d3c6') - rgb('8f8a80')) * min(tall / 90, 1))

# К краям карта уходит в темноту: за ними мира нет.
side = np.arange(S); far = np.minimum(np.minimum(side[:, None], S - 1 - side[:, None]), np.minimum(side[None], S - 1 - side[None]))
fade = np.clip(far / 150, 0, 1)[..., None]; fade = fade * fade * (3 - 2 * fade)
tone = rgb('13161a') * (1 - fade) + tone * 1.02 * fade
Image.fromarray((np.clip(tone, 0, 1) * 255).astype(np.uint8)[::-1]).save(OUT)
print('relief', S, 'blocks', len(blocks), 'fields', len(rects('fields.bytes')))
