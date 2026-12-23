# Хвоя и трава из атласов Poly Haven (CC0): цвет и прозрачность сводятся в один файл.
# Запуск из корня проекта: python -P Tools/Textures/make_plants.py <папка с исходниками>
import sys
import numpy as np
from PIL import Image
from scipy.ndimage import distance_transform_edt
src, out = sys.argv[1] + '/', 'Assets/Art/Textures/World/'

def gray(path):
    a = np.array(Image.open(path)).astype(float)
    if a.ndim == 3: a = a[..., 0]
    return a / a.max()

def spread(color, alpha):
    """Под прозрачными местами — цвет ближайшего листа, иначе вокруг хвои видна тёмная кайма."""
    near = distance_transform_edt(alpha < 0.5, return_distances=False, return_indices=True)
    return color[near[0], near[1]]

a = gray(src + 'fir_tree_01_twig_alpha.png'); c = np.array(Image.open(src + 'fir_tree_01_twig_diff.jpg').convert('RGB')).astype(float)
c = spread(c, a) * [1.15, 1.25, 1.1]
Image.fromarray(np.dstack([np.clip(c, 0, 255), a * 255]).astype(np.uint8)).resize((1024, 1024), Image.LANCZOS).save(out + 'fir_twig.png')

a = gray(src + 'grass_medium_01_Alpha.png'); c = np.array(Image.open(src + 'grass_medium_01_Diffuse.jpg').convert('RGB')).astype(float)
k = 2048 / 396
sheet = Image.new('RGBA', (1024, 256))
for i, (x0, y0, x1, y1) in enumerate([(78, 296, 200, 349), (230, 296, 322, 346), (100, 352, 202, 395), (232, 344, 318, 395)]):
    box = [int(v * k) for v in (x0, y0, x1, y1)]
    aa, cc = a[box[1]:box[3], box[0]:box[2]], c[box[1]:box[3], box[0]:box[2]]
    cc = spread(cc, aa) * 1.5
    tile = Image.fromarray(np.dstack([np.clip(cc, 0, 255), aa * 255]).astype(np.uint8)).resize((252, 250), Image.LANCZOS)
    sheet.paste(tile, (i * 256 + 2, 6))
s = np.array(sheet).astype(float); s[..., :3] = spread(s[..., :3], s[..., 3] / 255)
Image.fromarray(s.astype(np.uint8)).save(out + 'grass_tufts.png')
