"""Render the two Upgrade Tree review images with Pillow."""

from functools import lru_cache
from pathlib import Path

from PIL import Image, ImageColor, ImageDraw, ImageFont


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / 'Assets/_Game/Art/ui'
FONT = ROOT / 'Assets/_Game/Resources/Fonts/Roboto-Bold.ttf'
WIDTH, VIEW_HEIGHT, SCALE = 960, 540, 2
TOP, FOOTER = 69, 42
OUTLINE, PINK, GOLD = '#150F30', '#E83E8C', '#FFCA58'
PAPER, MUTED, LOCK = '#FFF0F2', '#C5A8DF', '#C73882'

# Mỗi nhánh có loại icon, tài nguyên, giá từng cấp và số cấp đã mua.
GROUPS = (
    ('PLAYER', 'miner', (
        ('Khoan', 'drill', 'iron', (5, 12, 20, 34), 1),
        ('Di chuyển', 'boot', 'mg', (4, 9, 16, 26), 0),
        ('Bình Oxy', 'oxygen', 'water', (3, 7, 12, 20), 0),
        ('Sức mang', 'pack', 'iron', (5, 10, 18, 28), 0),
    )),
    ('CĂN CỨ', 'dome', (
        ('Tăng máu Base', 'shield', 'iron', (6, 12, 22, 36), 0),
        ('Sửa Base', 'wrench', 'iron', (5,), 0),
        ('Tốc độ bắn', 'bolt', 'kcl', (4, 9, 16, 25), 0),
    )),
    ('TẤN CÔNG · PHÁO', 'turret', (
        ('Sát thương đạn', 'burst', 'iron', (7, 14, 24, 38), 0),
        ('Tốc độ bắn', 'bolt', 'mg', (5, 11, 19, 30), 0),
        ('Tốc độ xoay', 'rotate', 'kcl', (4, 9, 16, 25), 0),
    )),
    ('HỖ TRỢ', 'module', (
        ('Tự động bắn', 'radar', 'kcl', (18,), 0),
        ('Boom', 'bomb', 'mg', (12,), 0),
        ('Di chuyển', 'portal', 'water', (14,), 0),
        ('Thang máy', 'lift', 'iron', (22,), 0),
    )),
)


@lru_cache(maxsize=None)
def font(size):
    return ImageFont.truetype(FONT, size)


def text(draw, xy, content, size, color=PAPER, anchor='la'):
    draw.fontmode = '1'
    draw.text(xy, content, font=font(size), fill=color, anchor=anchor)


def shape(draw, box, color, cut=4):
    x, y, right, bottom = box
    draw.polygon(((x + cut, y), (right - cut, y), (right, y + cut), (right, bottom - cut),
                  (right - cut, bottom), (x + cut, bottom), (x, bottom - cut), (x, y + cut)), fill=color)


def frame(draw, box, surface, rim=PINK, cut=5):
    x, y, right, bottom = box
    shape(draw, (x + 1, y + 2, right + 1, bottom + 2), OUTLINE, cut)
    shape(draw, box, rim, cut)
    shape(draw, (x + 1, y + 1, right - 1, bottom - 1), surface, cut)


@lru_cache(maxsize=None)
def icon(kind):
    """Draw original 24 px silhouettes, matching the palette of the review screens."""
    img = Image.new('RGBA', (24, 24))
    draw = ImageDraw.Draw(img)

    def poly(color, *points):
        draw.polygon(list(zip(points[::2], points[1::2])), fill=color)

    def box(color, x, y, right, bottom):
        draw.rectangle((x, y, right, bottom), fill=color)

    def line(color, *points, width=1):
        draw.line(list(zip(points[::2], points[1::2])), fill=color, width=width)

    metal, light, shade = '#DAADED', '#FFF2D2', '#8F579A'
    glow, warm, dark = '#FFCB58', '#F57D78', '#341643'
    cyan, blue = '#96E7EE', '#519BCF'

    if kind == 'miner':
        poly(OUTLINE, 4, 22, 4, 16, 7, 14, 5, 11, 5, 5, 9, 1, 16, 1, 20, 5, 20, 12, 17, 15, 21, 17, 21, 22)
        poly(warm, 6, 21, 6, 17, 9, 15, 16, 15, 19, 18, 19, 21)
        poly(light, 7, 11, 7, 5, 10, 3, 16, 3, 18, 6, 18, 11, 15, 14, 10, 14)
        box(dark, 8, 6, 17, 11)
        box(blue, 9, 7, 16, 10)
        line(cyan, 10, 8, 13, 8, 15, 9)
        box(glow, 9, 18, 15, 19)
        box(dark, 12, 17, 14, 20)
    elif kind == 'dome':
        poly(OUTLINE, 1, 19, 3, 11, 7, 6, 12, 3, 17, 6, 21, 11, 23, 19, 23, 22, 1, 22)
        poly(blue, 3, 18, 5, 11, 8, 7, 12, 5, 16, 7, 19, 11, 21, 18)
        line(cyan, 5, 14, 8, 9, 12, 6, 16, 9, 19, 14)
        line(dark, 6, 13, 18, 13)
        line(dark, 12, 7, 12, 17)
        box(metal, 3, 18, 21, 20)
        box(glow, 10, 15, 14, 20)
    elif kind == 'turret':
        poly(OUTLINE, 1, 22, 1, 17, 5, 15, 5, 9, 14, 9, 19, 4, 23, 4, 23, 9, 15, 14, 15, 17, 20, 18, 20, 22)
        poly(metal, 7, 15, 7, 10, 13, 10, 20, 6, 22, 6, 22, 8, 13, 13, 13, 15)
        line(light, 8, 11, 12, 11, 20, 7)
        box(shade, 4, 17, 17, 20)
        box(glow, 7, 18, 9, 19)
        box(glow, 12, 18, 14, 19)
    elif kind == 'module':
        poly(OUTLINE, 4, 5, 8, 5, 8, 2, 15, 2, 15, 5, 19, 5, 22, 9, 22, 17, 18, 21, 6, 21, 2, 17, 2, 9)
        poly(shade, 5, 7, 19, 7, 20, 10, 20, 16, 17, 19, 7, 19, 4, 16, 4, 10)
        box(light, 10, 4, 13, 6)
        box(dark, 7, 9, 17, 16)
        line(cyan, 8, 13, 10, 13, 12, 10, 14, 14, 16, 12)
        box(glow, 6, 17, 7, 18)
        box(glow, 17, 17, 18, 18)
    elif kind == 'drill':
        poly(OUTLINE, 2, 14, 9, 7, 23, 1, 17, 15, 10, 22, 6, 22, 2, 18)
        poly(metal, 8, 10, 13, 6, 21, 3, 18, 11, 14, 16)
        line(light, 10, 10, 16, 6, 20, 4)
        line(shade, 13, 7, 17, 12, width=2)
        line(shade, 10, 10, 14, 15, width=2)
        poly(warm, 3, 15, 8, 11, 13, 16, 9, 21, 6, 21, 3, 18)
        box(glow, 6, 15, 8, 17)
    elif kind == 'boot':
        poly(OUTLINE, 6, 2, 15, 2, 15, 10, 19, 14, 22, 15, 22, 19, 19, 22, 4, 22, 4, 12, 6, 9)
        poly(metal, 8, 4, 13, 4, 13, 11, 18, 16, 20, 16, 20, 19, 6, 19, 6, 13, 8, 9)
        line(light, 8, 5, 12, 5)
        box(warm, 7, 11, 12, 15)
        line(glow, 3, 10, 1, 12)
        line(glow, 3, 16, 0, 18)
        line(shade, 7, 20, 19, 20)
    elif kind == 'oxygen':
        box(OUTLINE, 6, 5, 17, 20)
        box(OUTLINE, 8, 3, 15, 22)
        box(glow, 9, 2, 14, 5)
        box(blue, 8, 6, 15, 20)
        box(cyan, 9, 6, 11, 20)
        box(dark, 7, 10, 16, 16)
        draw.ellipse((9, 11, 14, 15), fill=light)
        box(blue, 11, 12, 12, 14)
        line(metal, 16, 7, 20, 7, 20, 16)
    elif kind == 'pack':
        poly(OUTLINE, 4, 7, 8, 7, 8, 3, 15, 3, 15, 7, 19, 7, 21, 11, 21, 20, 18, 22, 6, 22, 3, 19, 3, 11)
        box(light, 9, 4, 14, 6)
        poly(shade, 6, 8, 18, 8, 19, 11, 19, 19, 17, 20, 7, 20, 5, 18, 5, 11)
        box(warm, 6, 9, 18, 13)
        box(metal, 8, 15, 16, 19)
        box(glow, 10, 11, 14, 14)
    elif kind == 'shield':
        poly(OUTLINE, 3, 5, 12, 2, 21, 5, 21, 12, 19, 17, 12, 22, 5, 17, 3, 12)
        poly(metal, 5, 6, 12, 4, 19, 6, 19, 12, 17, 16, 12, 20, 7, 16, 5, 12)
        poly(shade, 12, 5, 18, 7, 18, 12, 16, 16, 12, 19)
        poly(warm, 8, 10, 10, 8, 12, 10, 14, 8, 16, 10, 16, 12, 12, 16, 8, 12)
        line(light, 6, 7, 11, 5)
    elif kind == 'wrench':
        poly(OUTLINE, 2, 18, 12, 9, 12, 5, 15, 2, 20, 2, 17, 6, 18, 8, 21, 8, 23, 6, 23, 11, 19, 14, 16, 14, 7, 23, 3, 23, 1, 21)
        poly(metal, 3, 19, 14, 9, 13, 6, 16, 3, 18, 3, 16, 6, 17, 9, 21, 9, 22, 8, 22, 11, 18, 13, 16, 12, 6, 22, 4, 22)
        line(light, 6, 19, 14, 11)
        box(dark, 4, 20, 5, 21)
    elif kind == 'bolt':
        poly(OUTLINE, 5, 12, 14, 4, 22, 3, 22, 11, 13, 19)
        poly(warm, 7, 12, 15, 5, 21, 4, 20, 10, 12, 17)
        line(light, 12, 12, 18, 6)
        line(glow, 3, 15, 1, 17)
        line(glow, 7, 17, 2, 22, width=2)
        line(warm, 10, 19, 7, 22)
    elif kind == 'burst':
        poly(OUTLINE, 11, 1, 15, 6, 21, 3, 19, 9, 23, 13, 18, 15, 21, 21, 14, 19, 10, 23, 8, 18, 2, 20, 4, 14, 0, 11, 6, 9, 5, 4, 9, 6)
        poly(warm, 11, 3, 14, 8, 19, 6, 17, 10, 21, 13, 16, 14, 18, 19, 13, 17, 10, 21, 9, 16, 4, 18, 6, 13, 3, 11, 8, 10, 7, 6, 10, 8)
        poly(glow, 11, 7, 14, 10, 17, 11, 14, 14, 14, 17, 11, 15, 8, 16, 9, 13, 7, 11, 10, 10)
        box(light, 11, 11, 12, 13)
    elif kind in ('rotate', 'radar', 'portal'):
        draw.ellipse((2, 2, 21, 21), fill=OUTLINE)
        draw.ellipse((4, 4, 19, 19), fill=cyan if kind == 'radar' else metal)
        draw.ellipse((6, 6, 17, 17), fill=dark)
        if kind == 'rotate':
            box(dark, 14, 2, 22, 8)
            poly(glow, 14, 3, 21, 8, 14, 10)
            box(light, 10, 10, 13, 13)
        elif kind == 'radar':
            line(blue, 5, 12, 18, 12)
            line(blue, 12, 5, 12, 18)
            line(cyan, 12, 12, 17, 7)
            box(glow, 11, 11, 12, 12)
        else:
            poly(blue, 12, 6, 17, 12, 12, 17, 7, 12)
            poly(cyan, 12, 8, 15, 12, 12, 15, 9, 12)
            line(light, 11, 11, 12, 12)
    elif kind == 'bomb':
        line(OUTLINE, 12, 10, 12, 5, 17, 4, 20, 2, width=3)
        line(glow, 12, 9, 12, 5, 17, 4, 20, 2)
        box(warm, 20, 1, 22, 3)
        draw.ellipse((2, 7, 19, 23), fill=OUTLINE)
        draw.ellipse((4, 9, 17, 21), fill=shade)
        draw.ellipse((6, 10, 14, 17), fill=metal)
        line(light, 7, 12, 9, 11)
        box(warm, 10, 17, 14, 18)
    elif kind == 'lift':
        box(OUTLINE, 3, 2, 20, 22)
        box(shade, 5, 4, 18, 21)
        box(dark, 8, 5, 15, 20)
        line(light, 6, 5, 6, 20)
        line(light, 17, 5, 17, 20)
        box(glow, 11, 5, 12, 12)
        box(warm, 8, 12, 15, 17)
        line(glow, 8, 16, 15, 16)
    else:
        hues = {'iron': ('#DCD1E4', '#877790'), 'mg': ('#8DE2BE', '#398C83'),
                'kcl': ('#F2BAEE', '#A762AD'), 'water': (cyan, blue)}
        bright, shadow = hues[kind]
        points = (4, 16, 5, 9, 11, 3, 16, 6, 20, 12, 18, 19, 12, 22, 7, 20)
        poly(OUTLINE, *points)
        poly(shadow, 6, 16, 7, 10, 11, 5, 16, 8, 18, 12, 16, 18, 12, 20, 8, 18)
        poly(bright, 7, 10, 11, 5, 16, 8, 15, 13, 10, 16, 6, 16)
        line(light, 9, 10, 11, 7)
        line(dark, 10, 16, 12, 19)
    return img


@lru_cache(maxsize=None)
def scaled_icon(kind, size, muted):
    art = icon(kind).resize((size, size), Image.Resampling.NEAREST)
    if muted:
        shaded = Image.blend(art, Image.new('RGBA', art.size, '#432357'), 0.34)
        shaded.putalpha(art.getchannel('A'))
        return shaded
    return art


def stamp(image, kind, center, size, muted=False):
    art = scaled_icon(kind, size, muted)
    x, y = center
    image.paste(art, (x - size // 2, y - size // 2), art)


def dotted(draw, x1, x2, y, bright=False):
    color = '#E4AA66' if bright else '#845394'
    for x in range(x1, x2, 5):
        draw.rectangle((x, y, min(x + 2, x2), y + 1), fill=color)


def ring(draw, x, y, radius, border, face):
    draw.ellipse((x - radius - 2, y - radius, x + radius + 2, y + radius + 3), fill=OUTLINE)
    draw.ellipse((x - radius, y - radius, x + radius, y + radius), fill=border)
    draw.ellipse((x - radius + 2, y - radius + 2, x + radius - 2, y + radius - 2), fill=face)


def node(image, draw, x, y, kind, currency, price, tier, owned, selected=False):
    locked = tier > owned
    purchased = tier < owned
    rim = LOCK if locked else GOLD
    face = '#3B1E5E' if locked else '#FF4FA3'
    if selected:
        frame(draw, (x - 22, y - 23, x + 84, y + 23), '#603159', '#FFF0A9', cut=8)
        draw.polygon(((x - 4, y - 27), (x + 4, y - 27), (x, y - 23)), fill=GOLD)
    frame(draw, (x + 11, y - 12, x + 79, y + 12), '#34214E' if locked else '#50224C', rim)
    ring(draw, x, y, 17, rim, face)
    stamp(image, kind, (x, y), 18 + 2 * tier, locked)
    stamp(image, currency, (x + 30, y), 14, locked)
    text(draw, (x + 49, y), str(price), 13, MUTED if locked else PAPER, 'mm')
    if kind == 'wrench':
        text(draw, (x + 67, y), '∞', 15, GOLD, 'mm')
    elif purchased:
        draw.line((x + 64, y, x + 67, y + 3, x + 72, y - 3), fill=GOLD, width=2)
    else:
        for index in range(tier + 1):
            draw.point((x + 68 - index * 2, y + 5), fill=LOCK if locked else GOLD)


def scroll_content():
    height = sum(54 + 47 * len(rows) + 12 for _, _, rows in GROUPS)
    image = Image.new('RGBA', (677, height))
    draw = ImageDraw.Draw(image)
    top = 2
    for group, root, rows in GROUPS:
        bottom = top + 48 + 47 * len(rows)
        frame(draw, (2, top, 674, bottom), '#2B1E56', PINK, cut=6)
        draw.line((12, top + 30, 664, top + 30), fill='#5B316D')
        draw.line((14, top + 30, 110, top + 30), fill=PINK)
        text(draw, (16, top + 5), group, 15, '#FFB1D3')
        ys = [top + 65 + index * 47 for index in range(len(rows))]
        center = (ys[0] + ys[-1]) // 2
        draw.line((64, center, 81, center), fill='#D19877', width=2)
        draw.line((81, ys[0], 81, ys[-1]), fill='#B76D9C', width=2)
        ring(draw, 39, center, 25, GOLD, '#713354')
        stamp(image, root, (39, center), 36)

        for (label, kind, currency, prices, owned), y in zip(rows, ys):
            draw.rectangle((79, y - 2, 83, y + 2), fill='#DD81AF')
            text(draw, (93, y - 22), label, 12, PAPER)
            dotted(draw, 85, 188, y, kind == 'drill')
            xs = [207 + index * 118 for index in range(len(prices))]
            for index, x in enumerate(xs[1:]):
                dotted(draw, xs[index] + 80, x - 18, y, index < owned)
            for tier, (x, price) in enumerate(zip(xs, prices)):
                node(image, draw, x, y, kind, currency, price, tier, owned, kind == 'drill' and tier == 1)
        top = bottom + 11
    return image.crop((0, 0, image.width, bottom + 4))


def backdrop(height):
    image = Image.new('RGB', (WIDTH, height))
    draw = ImageDraw.Draw(image)
    start, end = ImageColor.getrgb('#241B4B'), ImageColor.getrgb('#322361')
    for y in range(height):
        mix = (y // 6 * 6) / height
        color = tuple(round(a + (b - a) * mix) for a, b in zip(start, end))
        draw.line((0, y, WIDTH, y), fill=color)
    for y in range(68, height - FOOTER, 12):
        for x in range(6, WIDTH, 12):
            if (x // 12 + y // 12) % 2 == 0:
                draw.point((x, y), fill='#49316C')
    return image


def header(draw):
    draw.rectangle((0, 0, WIDTH, 59), fill='#261747')
    draw.line((0, 59, WIDTH, 59), fill='#B43A88')
    draw.line((22, 59, 266, 59), fill=PINK, width=2)
    draw.line((26, 23, 26, 40, 39, 40), fill=GOLD, width=2)
    draw.line((26, 27, 39, 27), fill=GOLD, width=2)
    for x, y in ((26, 19), (42, 27), (42, 40)):
        draw.rectangle((x - 2, y - 2, x + 2, y + 2), fill=PINK)
    text(draw, (55, 30), 'CÂY NÂNG CẤP', 28, GOLD, 'lm')
    for x, name, color in ((653, 'Đã mua', GOLD), (741, 'Khả dụng', GOLD), (841, 'Đang khóa', LOCK)):
        draw.ellipse((x, 24, x + 12, 36), fill=color)
        draw.ellipse((x + 2, 26, x + 10, 34), fill='#FF4FA3' if color == GOLD else '#3B1E5E')
        if name == 'Đã mua':
            draw.line((x + 3, 29, x + 5, 32, x + 9, 27), fill=PAPER)
        text(draw, (x + 19, 30), name, 12, PAPER, 'lm')


def sidebar(image, draw):
    frame(draw, (20, 71, 244, 298), '#2B1C50')
    ring(draw, 54, 106, 19, GOLD, '#FF4FA3')
    stamp(image, 'drill', (54, 106), 23)
    text(draw, (81, 87), 'KHOAN CẤP II', 19, GOLD)
    text(draw, (82, 111), 'PLAYER  /  KHOAN', 10, MUTED)
    draw.line((34, 135, 230, 135), fill='#6C367A')
    text(draw, (34, 145), 'Mũi khoan gia cố phá được', 13)
    text(draw, (34, 163), 'lớp đá cứng hơn.', 13)
    text(draw, (163, 198), 'Hiện tại', 10, MUTED, 'ma')
    text(draw, (216, 198), 'Sau mua', 10, MUTED, 'ma')
    for y, label, now, after in ((216, 'Sức khoan', '2', '3'), (244, 'Tốc độ khoan', '100%', '120%')):
        draw.rectangle((33, y, 231, y + 23), fill='#37245C')
        text(draw, (40, y + 11), label, 11, PAPER, 'lm')
        text(draw, (163, y + 11), now, 11, PAPER, 'mm')
        text(draw, (216, y + 11), after, 11, GOLD, 'mm')

    frame(draw, (20, 310, 244, 483), '#2B1C50')
    text(draw, (34, 321), 'KHO TÀI NGUYÊN', 15, '#FFB1D3')
    draw.line((34, 344, 230, 344), fill='#6C367A')
    text(draw, (161, 348), 'Hiện có', 10, MUTED, 'ma')
    text(draw, (216, 348), 'Tốn', 10, MUTED, 'ma')
    for index, (kind, label, count, cost) in enumerate((('iron', 'Sắt', 32, 12), ('mg', 'Magiê', 18, 0),
                                                        ('kcl', 'Kali clorua', 12, 0), ('water', 'Nước', 8, 0))):
        y = 370 + index * 28
        draw.rectangle((33, y - 10, 231, y + 12), fill='#37245C')
        stamp(image, kind, (47, y + 1), 16)
        text(draw, (61, y + 1), label, 11, PAPER, 'lm')
        text(draw, (161, y + 1), str(count), 12, PAPER, 'mm')
        text(draw, (216, y + 1), str(cost) if cost else '—', 12, GOLD if cost else MUTED, 'mm')


def scrollbar(draw, end, content_height):
    x, start = 944, TOP + 12
    end -= 11
    frame(draw, (x - 3, start, x + 3, end), '#1F163F', '#713268', cut=2)
    visible = end - start - 4
    thumb = min(visible, round(visible * (visible + 27) / content_height))
    draw.rectangle((x - 1, start + 2, x + 1, start + 2 + thumb), fill=PINK)
    draw.line((x - 1, start + 3, x - 1, start + 1 + thumb), fill=GOLD)
    draw.polygon(((x - 3, TOP + 6), (x + 3, TOP + 6), (x, TOP + 2)), fill=PINK)
    draw.polygon(((x - 3, end + 5), (x + 3, end + 5), (x, end + 9)), fill=PINK)


def footer(draw, top):
    draw.rectangle((0, top, WIDTH, top + FOOTER), fill='#201639')
    draw.line((0, top, WIDTH, top), fill='#BD4386')
    for x, key, caption, width in ((22, 'Q', 'Đóng', 25), (106, 'Space / Click', 'Mua', 93)):
        frame(draw, (x, top + 11, x + width, top + 31), '#34214B', '#8B477F', cut=3)
        text(draw, (x + width // 2, top + 21), key, 12, GOLD, 'mm')
        text(draw, (x + width + 8, top + 21), caption, 13, PAPER, 'lm')


def compose(content, height, viewport):
    image = backdrop(height)
    draw = ImageDraw.Draw(image)
    header(draw)
    sidebar(image, draw)
    bottom = height - FOOTER
    visible = min(content.height, bottom - TOP - 6)
    view = content.crop((0, 0, content.width, visible))
    image.paste(view, (255, TOP), view)
    if viewport:
        scrollbar(draw, bottom, content.height)
    footer(draw, bottom)
    return image.resize((WIDTH * SCALE, height * SCALE), Image.Resampling.NEAREST)


def main():
    OUTPUT.mkdir(parents=True, exist_ok=True)
    content = scroll_content()
    full_height = TOP + content.height + FOOTER + 9
    for name, height, viewport in (('upgrade_mockup_preview.png', VIEW_HEIGHT, True),
                                   ('upgrade_mockup_full_scroll.png', full_height, False)):
        path = OUTPUT / name
        compose(content, height, viewport).save(path)
        with Image.open(path) as check:
            check.load()
            if check.format != 'PNG' or check.size != (WIDTH * SCALE, height * SCALE):
                raise ValueError(f'Unexpected image format or dimensions: {path}')
            print(f'{path} ({check.width} x {check.height} px)')


if __name__ == '__main__':
    main()
