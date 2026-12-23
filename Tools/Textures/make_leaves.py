# Ветка с листьями для крон: раскладывает отдельные листья ambientCG по прутикам. Рядом — карта нормалей не нужна: объём кроне дают нормали сетки.
# python -P Tools/Textures/make_leaves.py <папка LeafSet> <столбцов> <строк> <имя>
from PIL import Image, ImageDraw, ImageFilter
import glob, math, os, random, sys
folder, columns, rows, name = sys.argv[1], int(sys.argv[2]), int(sys.argv[3]), sys.argv[4]
random.seed(4)
color = Image.open(glob.glob(folder + "/*_Color.jpg")[0]).convert("RGB")
shape = Image.open(glob.glob(folder + "/*_Opacity.jpg")[0]).convert("L")
leaves = []
w, h = color.width // columns, color.height // rows
for i in range(columns * rows):
    box = (i % columns * w, i // columns * h, (i % columns + 1) * w, (i // columns + 1) * h)
    leaf = color.crop(box); leaf.putalpha(shape.crop(box)); leaves.append(leaf.crop(leaf.getbbox()))
size = 1024
sheet = Image.new("RGBA", (size, size), (0, 0, 0, 0)); draw = ImageDraw.Draw(sheet)
def twig(x, y, angle, length, thick, depth):
    steps = int(length / 26)
    for i in range(steps):
        nx, ny = x + math.cos(angle) * 26, y - math.sin(angle) * 26
        if math.hypot((nx - size / 2) / (size * 0.44), (ny - size * 0.52) / (size * 0.44)) > 1 and ny < size * 0.8: return
        draw.line((x, y, nx, ny), fill=(70, 52, 36, 255), width=max(2, int(thick * (1 - i / steps * 0.6))))
        x, y = nx, ny; angle += random.uniform(-0.12, 0.12)
        if depth and i > 2 and i % 5 == 0: twig(x, y, angle + random.choice((-1, 1)) * random.uniform(0.5, 1.0), length * random.uniform(0.35, 0.55), thick * 0.5, depth - 1)
        if i > 2 and i % 2 == 0: spots.append((x, y, angle + random.choice((-1, 1)) * random.uniform(0.5, 1.3)))
    spots.append((x, y, angle))
spots = []
for a in (0.5, 1.1, 1.7, 2.3): twig(size / 2, size * 0.98, a, size * 0.9, 9, 2)
random.shuffle(spots)
for n, (x, y, angle) in enumerate(spots):
    leaf = random.choice(leaves); long = random.uniform(74, 112)
    leaf = leaf.resize((int(leaf.width * long / leaf.height), int(long)), Image.LANCZOS)
    dark = random.uniform(0.55, 1.0) * (0.6 + 0.4 * n / len(spots))          # нижние листья в тени верхних
    r, g, b, a = leaf.split(); leaf = Image.merge("RGBA", [c.point(lambda v: int(v * dark)) for c in (r, g, b)] + [a])
    leaf = leaf.rotate(math.degrees(angle) - 90, expand=True, resample=Image.BICUBIC)
    cx, cy = x + math.cos(angle) * long * 0.45, y - math.sin(angle) * long * 0.45
    if not (long * 0.5 < cx < size - long * 0.5 and long * 0.5 < cy < size - long * 0.5): continue
    sheet.alpha_composite(leaf, (int(cx - leaf.width / 2), int(cy - leaf.height / 2)) if cx - leaf.width / 2 >= 0 and cy - leaf.height / 2 >= 0 else (0, 0)) if cx - leaf.width / 2 >= 0 and cy - leaf.height / 2 >= 0 else None
# Под прозрачными точками — цвет листвы, иначе на краях листьев вылезет чёрная кайма.
fill = Image.new("RGBA", (size, size), (62, 84, 34, 255)); alpha = sheet.getchannel("A")
fill.alpha_composite(sheet); fill.putalpha(alpha)
fill.save(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Art", "Textures", "City", name + "_diff.png"))
print("coverage", sum(alpha.histogram()[128:]) / size / size, len(spots))
bg = Image.new("RGB", (size, size), (170, 190, 220)); bg.paste(fill, mask=alpha); bg.save(sys.argv[5])
