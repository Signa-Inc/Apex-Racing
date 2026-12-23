# Полевые цветы: четыре кустика 256×256 (маки, лютики, ромашки, васильки). Рисуем крупно и уменьшаем, чтобы края были мягкими.
# Запуск из корня проекта: python -X utf8 -P Tools/Textures/make_flowers.py
import math, random
import numpy as np
from PIL import Image, ImageDraw
from scipy.ndimage import distance_transform_edt
random.seed(4)
K, W = 4, 256
sheet = Image.new('RGBA', (W * 4, W))
kinds = [((214, 34, 20), (30, 12, 14), 4, 21), ((250, 196, 18), (190, 120, 8), 5, 13), ((246, 246, 240), (244, 186, 24), 13, 17), ((72, 84, 214), (40, 34, 110), 9, 16)]
for n, (petal, heart, petals, size) in enumerate(kinds):
    im = Image.new('RGBA', (W * K, W * K)); d = ImageDraw.Draw(im)
    blooms = []
    for k in range(9):
        x0, x1, top = random.uniform(70, 186), random.uniform(28, 228), random.uniform(34, 130)
        points = [(x0 + (x1 - x0) * t ** 1.6, W - (W - top) * t) for t in np.linspace(0, 1, 14)]
        g = random.randint(-14, 14)
        d.line([(x * K, y * K) for x, y in points], fill=(70 + g, 112 + g, 38, 255), width=int(2.6 * K), joint='curve')
        for t in (4, 7):                                   # узкие листья на стебле
            x, y = points[t]; s = random.choice((-1, 1)); l = random.uniform(16, 30)
            d.polygon([(x * K, y * K), ((x + s * l * .6) * K, (y - l * .5) * K), ((x + s * l) * K, (y - l * 1.1) * K), ((x + s * l * .4) * K, (y - l * .75) * K)], fill=(78 + g, 124 + g, 42, 255))
        blooms.append((x1, top))
    for x, y in blooms:
        s, tilt = size * random.uniform(.8, 1.2), random.uniform(.5, .85)
        for k in range(petals):
            a = k / petals * math.tau + random.uniform(-.1, .1); wide = math.pi / petals * (1.25 if petals < 8 else .85)
            ring = [(x, y)] + [(x + math.cos(a + u * wide) * s * (1 - .25 * u * u), y + math.sin(a + u * wide) * s * tilt * (1 - .25 * u * u)) for u in np.linspace(-1, 1, 7)]
            shade = random.uniform(.8, 1.05)
            d.polygon([(px * K, py * K) for px, py in ring], fill=tuple(min(255, int(c * shade)) for c in petal) + (255,))
        r = s * (.3 if petals > 8 else .22)
        d.ellipse([(x - r) * K, (y - r * tilt) * K, (x + r) * K, (y + r * tilt) * K], fill=heart + (255,))
    im = im.resize((W, W), Image.LANCZOS)
    a = np.array(im); near = distance_transform_edt(a[..., 3] < 128, return_distances=False, return_indices=True)
    a[..., :3] = a[near[0], near[1], :3]                  # под прозрачным — цвет ближайшего лепестка
    a[:2, :, 3] = 0; a[:, :2, 3] = 0; a[:, -2:, 3] = 0
    sheet.paste(Image.fromarray(a), (n * W, 0))
sheet.save('Assets/Art/Textures/World/flowers.png')
b = Image.new('RGBA', sheet.size, (70, 100, 50, 255)); b.alpha_composite(sheet)
import sys
if len(sys.argv) > 1: b.convert('RGB').save(sys.argv[1])
