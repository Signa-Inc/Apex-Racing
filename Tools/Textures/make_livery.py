# Маска раскраски: R — основной цвет, G — второй цвет, B — белое и серое. По ней игра собирает наклейки любых цветов.
# python Tools/Textures/make_livery.py [S15|R34]
import os, sys
sys.stdout.reconfigure(encoding="utf-8")
import numpy as np
from PIL import Image

car = sys.argv[1] if len(sys.argv) > 1 else "S15"
FOLDER = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Art", "Cars", car, "Textures")
image = np.asarray(Image.open(os.path.join(FOLDER, "Paint_diff.png")).convert("RGB")).astype(np.float64) / 255
flat = (image.reshape(-1, 3) * 255).astype(int)
colors, counts = np.unique(flat, axis=0, return_counts=True)
order = np.argsort(-counts)
blue = next(colors[i] for i in order if colors[i][2] > colors[i][0] + 60) / 255
if car == "R34":                                    # серебро — основной цвет, синий — второй, белого нет
    silver = next(colors[i] for i in order if abs(int(colors[i][2]) - int(colors[i][0])) < 25 and colors[i][0] > 120) / 255
    print("основной", silver, "второй", blue)
    way = silver - blue
    main = np.clip(((image - blue) @ way) / (way @ way), 0, 1)
    weights = np.stack([main, 1 - main, np.zeros_like(main)], axis=-1)
else:
    orange = next(colors[i] for i in order if colors[i][0] > colors[i][2] + 100) / 255
    print("основной", blue, "второй", orange)
    weights = np.linalg.solve(np.array([blue, orange, [1, 1, 1]]).T, image.reshape(-1, 3).T).T
    weights = np.clip(weights, 0, 1).reshape(image.shape)
Image.fromarray((weights * 255).round().astype(np.uint8)).save(os.path.join(FOLDER, "Paint_mask.png"))
