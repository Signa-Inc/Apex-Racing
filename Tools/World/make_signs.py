# Дорожные знаки и неоновые вывески города. python -X utf8 Tools/World/make_signs.py
from PIL import Image, ImageDraw, ImageFont, ImageFilter
OUT, FONTS = 'Assets/Art/Textures/City/', 'Assets/Art/Fonts/'
BLUE, RED, WHITE, BLACK, YELLOW = (0, 72, 160), (190, 22, 28), (245, 245, 242), (16, 16, 18), (250, 186, 0)
S = 512

def cell(): 
    picture = Image.new('RGBA', (S, S), (0, 0, 0, 0)); return picture, ImageDraw.Draw(picture)
def text(d, at, line, size, color, font='SofiaSansSemiCondensed-Bold.ttf'):
    d.text(at, line, font=ImageFont.truetype(FONTS + font, size), fill=color, anchor='mm')
def square(d, color):
    d.rounded_rectangle((16, 16, S - 16, S - 16), 46, fill=WHITE); d.rounded_rectangle((32, 32, S - 32, S - 32), 34, fill=color)
def circle(d, r, color): d.ellipse((S / 2 - r, S / 2 - r, S / 2 + r, S / 2 + r), fill=color)

signs = []
p, d = cell(); square(d, BLUE); text(d, (S / 2, S / 2 + 4), 'P', 430, WHITE); signs.append(p)                          # парковка
p, d = cell(); circle(d, 240, WHITE); circle(d, 236, RED); circle(d, 178, WHITE); text(d, (S / 2, S / 2 + 6), '50', 250, BLACK); signs.append(p)   # 50 км/ч
p, d = cell(); square(d, BLUE); d.polygon([(S / 2, 74), (S - 74, S - 84), (74, S - 84)], fill=WHITE)                       # переход
d.ellipse((240, 166, 280, 206), fill=BLACK); d.line((258, 210, 250, 296), fill=BLACK, width=34); d.line((252, 290, 206, 384), fill=BLACK, width=22); d.line((252, 290, 306, 384), fill=BLACK, width=22)
d.line((258, 226, 204, 280), fill=BLACK, width=16); d.line((258, 226, 312, 270), fill=BLACK, width=16)
for x in range(118, 400, 62): d.rectangle((x, 394, x + 34, 412), fill=BLACK)
signs.append(p)
p, d = cell(); d.polygon([(S / 2, 14), (S - 14, S / 2), (S / 2, S - 14), (14, S / 2)], fill=WHITE); d.polygon([(S / 2, 84), (S - 84, S / 2), (S / 2, S - 84), (84, S / 2)], fill=YELLOW); signs.append(p)   # главная
p, d = cell(); circle(d, 240, WHITE); circle(d, 236, RED); circle(d, 186, BLUE); d.line((130, 130, 382, 382), fill=RED, width=48); signs.append(p)   # стоянка запрещена
p, d = cell(); square(d, BLUE); d.line((256, 420, 256, 170), fill=WHITE, width=62); d.polygon([(256, 80), (366, 216), (146, 216)], fill=WHITE); signs.append(p)   # прямо
sheet = Image.new('RGBA', (S * 4, S * 2), (0, 0, 0, 0))
for n, p in enumerate(signs): sheet.paste(p, (n % 4 * S, n // 4 * S))
sheet.resize((1024, 512), Image.LANCZOS).save(OUT + 'signs_diff.png')

# Вертикальные вывески: 8 штук в ряд, 256×939 каждая.
W, H = 256, 939
neon = [('HOTEL', (255, 70, 90)), ('КИНО', (255, 190, 60)), ('BAR', (70, 220, 255)), ('24/7', (120, 255, 130)), ('КАФЕ', (255, 120, 50)), ('MUSIC', (200, 110, 255)), ('СУШИ', (255, 80, 60)), ('АПТЕКА', (70, 255, 140))]
base, glow = Image.new('RGB', (W * 8, 1024), (14, 14, 17)), Image.new('RGB', (W * 8, 1024), 0)
for n, (word, color) in enumerate(neon):
    tile = Image.new('RGB', (W, H), 0); d = ImageDraw.Draw(tile)
    d.rounded_rectangle((18, 18, W - 18, H - 18), 26, outline=color, width=9)
    step = min(230, (H - 130) / len(word)); size = int(min(step * 1.06, 230))
    top = H / 2 - step * (len(word) - 1) / 2
    for k, letter in enumerate(word): text(d, (W / 2, top + k * step), letter, size, color)
    halo = tile.filter(ImageFilter.GaussianBlur(16))
    lit = Image.blend(halo, tile, 0.72); lit = lit.point(lambda v: min(255, int(v * 1.35)))
    glow.paste(lit, (n * W, 1024 - H)); base.paste(tile.point(lambda v: 14 + int(v * 0.7)), (n * W, 1024 - H))
base.save(OUT + 'neon_diff.png'); glow.save(OUT + 'neon_glow.png')
