# Комнаты за окнами: 18 картинок из Gemini приводятся к одной перспективе (дальняя стена — ровно середина кадра),
# чтобы шейдер RoomWindows мог натянуть их на стены настоящей коробки. Заодно в зелёный канал масок фасадов пишется, где стекло.
# Запуск из корня проекта: python -P Tools/Textures/make_rooms.py
import numpy as np
from PIL import Image, ImageFilter
from scipy.ndimage import map_coordinates

HERE, CITY = 'Tools/Textures/Rooms/', 'Assets/Art/Textures/City/'
CELL, SIZE = 325.3, 512
# Где на картинке дальняя стена: слева, справа, сверху, снизу (доли кадра).
HOMES = [(.26, .805, .33, .65), (.178, .82, .24, .75), (.17, .83, .25, .75), (.237, .805, .31, .68), (.18, .875, .215, .77),
         (.185, .785, .225, .77), (.26, .80, .385, .60), (.178, .825, .197, .753), (.218, .785, .185, .77)]
SHOPS = [(.26, .71, .29, .72), (.285, .715, .32, .66), (.27, .72, .31, .63), (.265, .745, .29, .66), (.29, .70, .305, .66),
         (.305, .70, .32, .675), (.40, .70, .35, .57), (.28, .72, .33, .64), (.23, .72, .31, .77)]

def straighten(picture, column, row, wall):
    x0, x1, y0, y1 = wall
    a = (np.arange(SIZE) + 0.5) / SIZE * 2 - 1
    x, y = np.meshgrid(a, a)
    ring = np.maximum(np.maximum(abs(x), abs(y)), 0.5)     # 1 — у окна, 0.5 — дальняя стена
    w = 2 * (1 - ring)
    u, v = (x / ring + 1) / 2, (y / ring + 1) / 2
    u, v = w * x0 + u * (1 - w * (1 - x1) - w * x0), w * y0 + v * (1 - w * (1 - y1) - w * y0)
    px, py = (column + 0.006 + u * 0.988) * CELL - 0.5, (row + 0.006 + v * 0.988) * CELL - 0.5
    return np.stack([map_coordinates(picture[..., c], [py, px], order=3, mode='nearest') for c in range(3)], -1)

rows = []
for name, walls in (('rooms_shot', HOMES), ('shops_shot', SHOPS)):
    picture = np.asarray(Image.open(HERE + name + '.jpg').convert('RGB')).astype(float)
    cells = [straighten(picture, i % 3, i // 3, wall) for i, wall in enumerate(walls)]
    rows += [np.concatenate(cells[i:i + 3], 1) for i in (0, 3, 6)]
sheet = Image.fromarray(np.clip(np.concatenate(rows, 0), 0, 255).astype(np.uint8))
sheet.filter(ImageFilter.UnsharpMask(1.6, 60, 2)).save(CITY + 'rooms_sheet.png')

# Стёкла витрин: на фото они разделены рамами, а внизу стоит товар — его оставляем как есть.
def panes(name, size, boxes, goods=()):
    mask = Image.open(CITY + name + '_mask.png')
    w, h = mask.size
    glass = np.zeros((h, w))
    for x0, y0, x1, y1, soft in boxes:
        a, b, c, d = [int(round(v)) for v in (x0 * w / size[0], x1 * w / size[0], y0 * h / size[1], y1 * h / size[1])]
        glass[c:d, a:b] = 1
        if soft:
            n = int(16 * h / size[1])
            glass[d - n:d, a:b] = np.linspace(1, 0, n)[:, None]
    shelf = np.zeros((h, w))
    for x0, y0, x1, y1 in goods:
        a, b, c, d = [int(round(v)) for v in (x0 * w / size[0], x1 * w / size[0], y0 * h / size[1], y1 * h / size[1])]
        shelf[c:d, a:b] = 1
        shelf[c - 10:c, a:b] = np.linspace(0, 1, 10)[:, None]
    store(name, mask, glass, shelf)

def store(name, mask, glass, shelf=None):
    pixels = np.array(mask)
    pixels[..., 1] = np.clip(glass * 255, 0, 255).astype(np.uint8)
    pixels[..., 2] = 0 if shelf is None else np.clip(shelf * 255, 0, 255).astype(np.uint8)
    Image.fromarray(pixels).save(CITY + name + '_mask.png')

old = [(35, 256, 83, 332, 0), (28, 188, 84, 240, 0), (104, 180, 207, 318, 1),
       (271, 257, 310, 355, 0), (262, 178, 316, 240, 0), (341, 246, 438, 294, 1),
       (502, 256, 546, 355, 0), (498, 186, 546, 238, 0), (573, 180, 671, 238, 0), (573, 246, 671, 306, 1),
       (732, 254, 778, 348, 0), (729, 188, 779, 240, 0), (793, 180, 848, 238, 0), (852, 180, 908, 238, 0), (793, 246, 908, 338, 1),
       (967, 254, 1010, 354, 0), (961, 178, 1017, 240, 0), (1038, 180, 1142, 306, 1),
       (1198, 254, 1243, 340, 0), (1196, 186, 1246, 238, 0), (1270, 178, 1376, 312, 1)]
# Товар на витрине лежит на полке за стеклом: это второй, ближний слой глубины. Он идёт в синий канал.
goods = [(104, 316, 207, 358), (341, 292, 438, 356), (573, 304, 671, 358), (793, 336, 908, 358), (1038, 304, 1142, 358), (1270, 310, 1376, 358)]
old = [(a, b, c, max(d, 358) if d in (318, 294, 306, 338, 312) else d, 0) for a, b, c, d, _ in old]
old += [(25, 103, 98, 157, 0), (105, 103, 208, 157, 0)]                          # верхние окна кофейни
old += [(341 + k * 25, y0, 363 + k * 25, y1, 0) for k in range(4) for y0, y1 in ((180, 206), (209, 236))]
panes('shops_old', (1400, 412), old, goods)
new = [(52, 72, 91, 189, 0), (95, 72, 176, 189, 0), (181, 72, 210, 189, 0)]
for k, x in enumerate((268, 498, 727, 958, 1190)):
    for a, b in ((0, 41), (46, 130), (134, 175)):
        new.append((x + a, 70, x + b, 188, 0))
        if k in (0, 2, 4):
            new += [(x + a, 294, x + b, 335, 0), (x + a, 340, x + b, 446, 0)]
# Холл, кино и банк: стёкла вокруг дверей и сами двери.
for x0, x1, y0, y1 in ((49, 84, 1042, 1113), (89, 160, 1042, 1113), (165, 196, 1042, 1113), (50, 84, 1133, 1221), (166, 195, 1133, 1221), (96, 118, 1136, 1221), (130, 150, 1136, 1221),
                       (463, 499, 1092, 1120), (504, 582, 1092, 1120), (588, 625, 1092, 1120), (505, 539, 1130, 1221), (544, 581, 1130, 1221),
                       (890, 928, 1083, 1120), (933, 1012, 1083, 1120), (1017, 1054, 1083, 1120), (890, 927, 1127, 1221), (936, 970, 1130, 1221), (976, 1010, 1130, 1221), (1017, 1053, 1127, 1221)):
    new.append((x0 * 1.0769, (y0 - 810) * 1.0769, x1 * 1.0769, (y1 - 810) * 1.0769, 0))
panes('shops_new', (1400, 462), new)

for name in 'brick stone loft office glass tower ribs grid bands'.split():
    mask = Image.open(CITY + name + '_mask.png')
    smooth = np.array(mask)[..., 3] / 255.0
    store(name, mask, np.clip((smooth - 0.84) / 0.07, 0, 1))
