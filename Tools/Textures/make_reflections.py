# Небо для отражений: нижняя половина снимка — зеркальная копия неба, а под машиной должен отражаться асфальт.
# python Tools/Textures/make_reflections.py
import os
import cv2
import numpy as np

SKY = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "Assets", "Art", "Sky")

# снимок, результат, цвет асфальта (B, G, R), предел яркости: само солнце рисует свет в игре
for source, target, ground, limit in [
    ("kloofendal_48d_partly_cloudy_puresky_4k", "SkyReflectionDay", (0.30, 0.29, 0.28), 14.0),
    ("qwantani_night_puresky_4k", "SkyReflectionNight", (0.10, 0.10, 0.10), 6.0),
    ("autoshop_01_2k", "GarageReflection", None, 40.0)]:
    image = cv2.imread(os.path.join(SKY, source + ".hdr"), cv2.IMREAD_UNCHANGED)
    image = cv2.resize(np.minimum(image, limit), (2048, 1024), interpolation=cv2.INTER_AREA)
    if ground:
        height = np.linspace(1, -1, 1024, dtype=np.float32)[:, None, None]
        blend = np.clip((height + 0.03) / 0.04, 0, 1)
        shade = 1 - 0.6 * np.clip(-height / 0.5, 0, 1)      # прямо под машиной асфальт в её тени
        image = np.array(ground, np.float32) * shade * (1 - blend) + image * blend
    cv2.imwrite(os.path.join(SKY, target + ".hdr"), image.astype(np.float32))
