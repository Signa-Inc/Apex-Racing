# Готовит модели Poly Haven для Unity: цвет, нормали и карта "металл + затенение + гладкость".
# python Tools/Assets/prepare_props.py
import glob, os, shutil
import cv2
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "..", "Assets", "Art", "Props")

for color in glob.glob(os.path.join(HERE, "raw", "*", "*_diff.jpg")):
    if "graffiti" in color: continue
    folder, part = os.path.dirname(color), os.path.basename(color)[:-len("_diff.jpg")]
    target = os.path.join(OUT, os.path.basename(folder))
    os.makedirs(target, exist_ok=True)
    shutil.copy(os.path.join(folder, os.path.basename(folder) + ".fbx"), target)
    for kind in ("diff", "nor_gl", "emission"):
        source = os.path.join(folder, f"{part}_{kind}.jpg")
        if os.path.exists(source): shutil.copy(source, target)
    arm = cv2.imread(os.path.join(folder, part + "_arm.jpg"))              # B — металл, G — шершавость, R — затенение
    mask = np.dstack([arm[..., 0] * 0, arm[..., 2], arm[..., 0], 255 - arm[..., 1]])
    cv2.imwrite(os.path.join(target, part + "_mask.png"), mask)
