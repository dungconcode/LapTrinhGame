"""Export the approved Upgrade Tree mockup as separate Unity sprites."""

import csv
from PIL import Image, ImageDraw

from generate_upgrade_mockup import (
    GOLD, GROUPS, LOCK, PAPER, PINK, ROOT, SCALE,
    backdrop, dotted, frame, icon, ring, scaled_icon,
)


OUTPUT = ROOT / 'Assets/_Game/Art/UIUpdate'
MANIFEST = OUTPUT.parent / 'asset_manifest.csv'


def export():
    rows = []

    def write(name, image, border=None):
        name = f'ui_upg_{name}'
        image = image.convert('RGBA').resize((image.width * SCALE, image.height * SCALE), Image.Resampling.NEAREST)
        path = OUTPUT / f'{name}.png'
        image.save(path)
        with Image.open(path) as saved:
            saved.load()
            if saved.size != image.size or saved.mode != 'RGBA' or set(saved.getchannel('A').tobytes()) - {0, 255}:
                raise ValueError(f'Invalid RGBA sprite: {path}')
        size = f'{image.width}x{image.height}'
        slices = ';'.join(str(side * SCALE) for side in border) if border else ''
        rows.append(f'{name},UIUpdate,ui,1,0,0,c,{size},P0,final,PROC,Upgrade Tree sprite,{slices}')

    def draw_sprite(name, size, paint, border=None):
        image = Image.new('RGBA', size)
        paint(ImageDraw.Draw(image))
        write(name, image, border)

    def panel(name, size, surface, rim, cut=5):
        width, height = size
        draw_sprite(name, size, lambda d: frame(d, (1, 0, width - 3, height - 4), surface, rim, cut),
                    (cut + 3,) * 4)

    write('background', backdrop(160).crop((0, 60, 160, 156)))
    panel('category', (80, 42), '#2B1E56', PINK, 6)
    panel('details', (80, 42), '#2B1C50', PINK)
    panel('inventory', (80, 42), '#2B1C50', PINK)
    panel('inventory_row', (40, 16), '#37245C', '#37245C', 2)
    panel('header', (64, 24), '#261747', '#B43A88', 2)
    panel('footer', (64, 24), '#201639', '#BD4386', 2)
    panel('keycap', (45, 24), '#34214B', '#8B477F', 3)
    panel('selection', (112, 50), '#603159', '#FFF0A9', 8)
    panel('price_available', (72, 28), '#50224C', GOLD)
    panel('price_locked', (72, 28), '#34214E', LOCK)
    draw_sprite('scroll_track', (9, 28), lambda d: frame(d, (1, 0, 6, 24), '#1F163F', '#713268', 2),
                (0, 6, 0, 4))

    draw_sprite('root', (56, 57), lambda d: ring(d, 27, 26, 25, GOLD, '#713354'))
    for state, rim, face in (('owned', GOLD, '#FF4FA3'), ('available', GOLD, '#FF4FA3'),
                             ('locked', LOCK, '#3B1E5E')):
        def node(d):
            ring(d, 19, 18, 17, rim, face)
            if state == 'owned':
                d.line((25, 27, 28, 30, 33, 25), fill=PAPER, width=2)
        draw_sprite(f'node_{state}', (40, 40), node)

    def thumb(d):
        d.rectangle((1, 1, 5, 22), fill=PINK)
        d.line((1, 2, 1, 21), fill=GOLD)

    draw_sprite('scroll_thumb', (7, 24), thumb, (0, 3, 0, 3))
    draw_sprite('scroll_up', (9, 7), lambda d: d.polygon(((1, 5), (7, 5), (4, 1)), fill=PINK))
    draw_sprite('scroll_down', (9, 7), lambda d: d.polygon(((1, 1), (7, 1), (4, 5)), fill=PINK))
    draw_sprite('selection_pointer', (9, 6), lambda d: d.polygon(((0, 0), (8, 0), (4, 5)), fill=GOLD))
    draw_sprite('owned_check', (12, 9), lambda d: d.line((1, 4, 4, 7, 10, 1), fill=GOLD, width=2))
    draw_sprite('repeat', (16, 10), lambda d: d.line((7, 5, 4, 2, 2, 2, 1, 4, 1, 6, 2, 8, 4, 8, 11, 2,
                                                     13, 2, 14, 4, 14, 6, 13, 8, 11, 8, 7, 5), fill=GOLD))
    draw_sprite('connector_dim', (10, 4), lambda d: dotted(d, 0, 9, 1))
    draw_sprite('connector_lit', (10, 4), lambda d: dotted(d, 0, 9, 1, True))
    draw_sprite('connector_vertical', (4, 10), lambda d: d.rectangle((1, 0, 2, 9), fill='#B76D9C'))
    draw_sprite('connector_joint', (5, 5), lambda d: d.rectangle((0, 0, 4, 4), fill='#DD81AF'))
    draw_sprite('title_mark', (24, 26), lambda d: title_mark(d))

    for _, root, _ in GROUPS:
        write(f'root_icon_{root}', icon(root))
    tiers = {}
    currencies = set()
    for _, _, branches in GROUPS:
        for _, kind, currency, prices, _ in branches:
            tiers[kind] = len(prices)
            currencies.add(currency)
    for currency in sorted(currencies):
        write(f'resource_{currency}', icon(currency))
    for kind, count in tiers.items():
        for index in range(count):
            for locked in (False, True):
                art = scaled_icon(kind, 18 + 2 * index, locked)
                image = Image.new('RGBA', (24, 24))
                offset = (24 - art.width) // 2
                image.paste(art, (offset, offset))
                suffix = '_locked' if locked else ''
                write(f'icon_{kind}_{index + 1}{suffix}', image)
    return rows


def title_mark(draw):
    draw.line((4, 7, 4, 22, 18, 22), fill=GOLD, width=2)
    draw.line((4, 10, 18, 10), fill=GOLD, width=2)
    for x, y in ((4, 3), (20, 10), (20, 22)):
        draw.rectangle((x - 2, y - 2, x + 2, y + 2), fill=PINK)


def register(rows):
    with MANIFEST.open(encoding='utf-8-sig', newline='') as file:
        current = {row[0]: row for row in csv.reader(file) if row}
    missing = []
    for line in rows:
        row = line.split(',')
        previous = current.get(row[0])
        if previous is None:
            missing.append(line)
        elif previous != row:
            raise ValueError(f'Manifest already defines {row[0]} with different settings')
    if missing:
        raw = MANIFEST.read_bytes()
        newline = b'\r\n' if raw.splitlines(keepends=True)[0].endswith(b'\r\n') else b'\n'
        with MANIFEST.open('ab') as file:
            if raw and not raw.endswith(b'\n'):
                file.write(newline)
            file.write(newline.join(line.encode('utf-8') for line in missing) + newline)


if __name__ == '__main__':
    OUTPUT.mkdir(parents=True, exist_ok=True)
    sprites = export()
    register(sprites)
    print(f'Verified {len(sprites)} PNG sprites in {OUTPUT}')
