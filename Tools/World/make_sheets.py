# Режет листы, нарисованные в Gemini, на бесшовные картинки стен, крыш и полей и вырезает растения из фона.
# python -P Tools/World/make_sheets.py стены.png поля.png растения.png
import sys
import numpy as np
from PIL import Image
from scipy import ndimage as nd
OUT = 'Assets/Art/Textures/World/'

def closed(tile, over, axis):
    """Край плавно переходит в начало: повторов не видно."""
    tile = np.moveaxis(tile, axis, 0); n = len(tile)
    w = np.linspace(0, 1, over).reshape(-1, *[1] * (tile.ndim - 1))
    tile = np.concatenate([tile[n - over:] * (1 - w) + tile[:over] * w, tile[over:n - over]])
    return np.moveaxis(tile, 0, axis)

def save(name, a, bump, even=0.0):
    if even:                                                       # убираем пятна света, иначе повтор бросается в глаза
        low = np.stack([nd.gaussian_filter(a[..., k], a.shape[0] / 6, mode='wrap') for k in range(3)], -1)
        a = a - (low - low.mean((0, 1))) * even
    size = 1024
    Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).resize((size, size), Image.LANCZOS).save(OUT + name + '_diff.jpg', quality=93)
    if not bump: return
    g = np.asarray(Image.fromarray(np.clip(a, 0, 255).astype(np.uint8)).convert('L').resize((size, size), Image.LANCZOS)).astype(float) / 255
    g = nd.gaussian_filter(g, 1.2, mode='wrap')
    dy, dx = nd.sobel(g, 0, mode='wrap'), nd.sobel(g, 1, mode='wrap')
    n = np.stack([-dx * bump, dy * bump, np.ones_like(g)], -1); n /= np.linalg.norm(n, axis=-1, keepdims=True)
    Image.fromarray(((n * .5 + .5) * 255).astype(np.uint8)).save(OUT + name + '_nor_gl.jpg', quality=93)

walls = np.asarray(Image.open(sys.argv[1]).convert('RGB')).astype(float)
save('siding', closed(walls[48:464, 2:510], 40, 1), 2.2, 0.6)
save('rooftile', closed(walls[54:463, 516:1020], 8, 1), 2.6, 0.7)
save('logs', closed(walls[572:972, 2:510], 60, 1), 2.6, 0.5)
save('shingles', closed(walls[565:973, 518:1022], 30, 1), 2.0, 0.7)
fields = np.asarray(Image.open(sys.argv[2]).convert('RGB')).astype(float)
for name, y, x in (('field_wheat', 0, 0), ('field_soil', 0, 512), ('field_sunflower', 512, 0), ('field_cabbage', 512, 512)):
    t = fields[y + 3:y + 509, x + 3:x + 509]
    save(name, closed(closed(t, 60 if 'wheat' in name or 'soil' in name else 14, 1), 60, 0), 1.6, 0.9)

# Растения: фон розовый, прозрачность — насколько пиксель от него далёк.
im = np.asarray(Image.open(sys.argv[3]).convert('RGB')).astype(float); H, W = im.shape[:2]
sheet = Image.new('RGBA', (2048, 512), (0, 0, 0, 0))
for k in range(4):
    a = im[:, k * W // 4 + 3:(k + 1) * W // 4 - 3]
    pink = np.minimum(a[..., 0], a[..., 2]) - a[..., 1]             # у фона 255, у листьев около нуля
    alpha = np.clip(1.25 - pink / 90, 0, 1)
    rgb = a.copy(); spill = np.clip(pink, 0, None)
    rgb[..., 0] -= spill * 0.8; rgb[..., 2] -= spill
    solid = alpha > .6; index = nd.distance_transform_edt(~solid, return_indices=True)[1]; rgb = rgb[index[0], index[1]]
    ys, xs = np.where(alpha > .6)
    y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    part = Image.fromarray(np.dstack([rgb, alpha * 255])[y0:y1, x0:x1].clip(0, 255).astype(np.uint8), 'RGBA')
    scale = min(500 / part.width, 508 / part.height)
    part = part.resize((int(part.width * scale), int(part.height * scale)), Image.LANCZOS)
    back = Image.fromarray(np.dstack([np.full((512, 512, 3), rgb[solid].mean(0)), np.zeros((512, 512))]).astype(np.uint8), 'RGBA')
    back.paste(part, ((512 - part.width) // 2, 512 - part.height))
    sheet.paste(back, (k * 512, 0)); print(k, part.size)
sheet.save(OUT + 'crops.png')
Image.fromarray(np.full((4, 4, 3), (235, 165, 92), np.uint8)).save(OUT + 'warm_diff.jpg')
