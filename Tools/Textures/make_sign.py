# Вывеска для стены гаража. python -P Tools/Textures/make_sign.py
import os
from PIL import Image, ImageDraw, ImageFont
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
FONT = os.path.join(ROOT, "Assets", "Art", "Fonts", "RussoOne-Regular.ttf")
W, H = 2048, 512
sign = Image.new("RGB", (W, H), (0, 0, 0))
draw = ImageDraw.Draw(sign)
big = ImageFont.truetype(FONT, 300)
small = ImageFont.truetype(FONT, 92)
draw.text((W / 2, 200), "APEX RACING", font=big, fill=(255, 255, 255), anchor="mm")
draw.rectangle((90, 392, 560, 404), fill=(255, 140, 40))
draw.rectangle((W - 560, 392, W - 90, 404), fill=(255, 140, 40))
draw.text((W / 2, 398), "DRIFT  GARAGE", font=small, fill=(255, 140, 40), anchor="mm")
sign.save(os.path.join(ROOT, "Assets", "Art", "Textures", "garage_sign.png"))
