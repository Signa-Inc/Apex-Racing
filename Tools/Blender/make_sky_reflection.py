# Небо для отражений: нижняя половина снимка — зеркальная копия неба, а под машиной должен отражаться асфальт.
# blender -b --python Tools/Blender/make_sky_reflection.py -- <исходный.hdr> <результат.hdr>
import bpy, sys, os
import numpy as np

source, target = [os.path.abspath(a) for a in sys.argv[sys.argv.index("--") + 1:]]
image = bpy.data.images.load(source)
image.scale(2048, 1024)
pixels = np.empty(2048 * 1024 * 4, np.float32)
image.pixels.foreach_get(pixels)
pixels = pixels.reshape(1024, 2048, 4)
height = np.linspace(-1, 1, 1024)[:, None, None]         # снизу вверх
blend = np.clip((height + 0.03) / 0.04, 0, 1)            # мягкий горизонт
ground = np.array([0.085, 0.085, 0.09], np.float32)
pixels[..., :3] = ground * (1 - blend) + pixels[..., :3] * blend
result = bpy.data.images.new("result", 2048, 1024, float_buffer=True)
result.pixels.foreach_set(pixels.ravel())
result.filepath_raw = target
result.file_format = "HDR"
result.save()
print("[SKY] saved", target)
