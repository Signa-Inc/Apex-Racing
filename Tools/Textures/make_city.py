# Готовит текстуры города: витрины первых этажей и фасады. Рядом с цветом кладёт свечение окон ночью.
# python -P Tools/Textures/make_city.py <папка с распакованными фасадами ambientCG>
from PIL import Image, ImageFilter
import numpy as np, os, sys
here = os.path.dirname(os.path.abspath(__file__)); out = os.path.join(here, "..", "..", "Assets", "Art", "Textures", "City")

def shops(name, top, bottom, windows, height):
    parts = [Image.open(os.path.join(here, "City", f"{name}_{i}.jpg")).convert("RGB").crop((0, top, 1148, bottom)) for i in (1, 2)]
    row = Image.new("RGB", (2296, bottom - top)); row.paste(parts[0], (0, 0)); row.paste(parts[1], (1148, 0))
    row = row.resize((2048, height), Image.LANCZOS); row.save(os.path.join(out, name + "_diff.jpg"), quality=92)
    color = np.asarray(row).astype(float) / 255; mask = np.zeros(color.shape[:2])
    for i in range(6):
        for x0, y0, x1, y1, power in windows:
            a = lambda x: int((i + x / 382.7) / 6 * 2048); b = lambda y: int((y - top) / (bottom - top) * height)
            mask[b(y0):b(y1), a(x0):a(x1)] = power
    mask = np.asarray(Image.fromarray((mask * 255).astype("uint8")).filter(ImageFilter.GaussianBlur(2))) / 255
    glow = color * mask[..., None] * (0.35 + 0.65 * color.mean(2, keepdims=True))
    Image.fromarray((glow.clip(0, 1) * 255).astype("uint8")).save(os.path.join(out, name + "_glow.jpg"), quality=90)
    # Окна блестят, стены нет: гладкость в альфе, металла нет.
    smooth = (0.2 + 0.7 * (mask > 0.8)) * 255
    pack = np.zeros((height, 2048, 4), "uint8"); pack[..., 1] = 255; pack[..., 3] = smooth.astype("uint8")
    Image.fromarray(pack).save(os.path.join(out, name + "_mask.png"))

shops("shops_old", 180, 856, [(48, 470, 345, 768, 1.0), (30, 245, 350, 315, 0.25)], 603)
shops("shops_new", 74, 832, [(42, 184, 345, 378, 0.9), (42, 552, 345, 808, 1.0), (42, 472, 345, 545, 0.6)], 676)

if len(sys.argv) > 1:
    source = sys.argv[1]
    names = {"brick": "018B", "stone": "019B", "loft": "020B", "ribs": "021B", "office": "022C", "glass": "023C", "tower": "024C", "grid": "025B", "bands": "006"}
    plain = {"018B": "018A", "019B": "019A", "020B": "020A"}   # днём окна тёмные, ночью светятся
    for name, code in names.items():
        def load(kind, which=code, mode="RGB"):
            path = os.path.join(source, "Facade" + which, f"Facade{which}_2K-JPG_{kind}.jpg")
            return Image.open(path).convert(mode).resize((1024, 1024), Image.LANCZOS) if os.path.exists(path) else None
        load("Color", plain.get(code, code)).save(os.path.join(out, name + "_diff.jpg"), quality=92)
        load("NormalGL").save(os.path.join(out, name + "_nor.jpg"), quality=92)
        glow = load("Emission")
        if glow: glow.save(os.path.join(out, name + "_glow.jpg"), quality=90)
        rough = np.asarray(load("Roughness", mode="L")); metal = load("Metalness", mode="L")
        pack = np.zeros((1024, 1024, 4), "uint8"); pack[..., 0] = np.asarray(metal) if metal else 0; pack[..., 3] = 255 - rough
        Image.fromarray(pack).save(os.path.join(out, name + "_mask.png"))
    for name, code in {"sidewalk": "PavingStones070", "plaza": "PavingStones139", "concrete": "Concrete047A"}.items():
        for kind, end in (("Color", "diff"), ("NormalGL", "nor")):
            Image.open(os.path.join(source, code, f"{code}_2K-JPG_{kind}.jpg")).convert("RGB").resize((1024, 1024), Image.LANCZOS).save(os.path.join(out, f"{name}_{end}.jpg"), quality=92)
print(sorted(os.listdir(out)))
