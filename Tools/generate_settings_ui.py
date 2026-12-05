"""Draw and verify the Settings sprites with Pillow at their native resolution."""

from pathlib import Path

from PIL import Image, ImageColor, ImageDraw, ImageOps


OUTPUT = Path(__file__).resolve().parents[1] / "Assets" / "_Game" / "Art" / "ui"
OUTLINE = "#14071F"
DARK = "#230E36"
PINK = "#FF4FA3"
LIGHT_PINK = "#FF99CC"
CREAM = "#FFE680"
RECESSED = "#C22B76"
EMPTY = "#D4A5E8"


def stepped_box(draw, bounds, cut, fill):
    """Cut square pixel steps into all four corners of an inclusive box."""
    left, top, right, bottom = bounds
    for y in range(top, bottom + 1):
        inset = max(0, cut - min(y - top, bottom - y))
        draw.line((left + inset, y, right - inset, y), fill=fill)


def panel(size):
    image = Image.new("RGBA", size)
    draw = ImageDraw.Draw(image)
    stepped_box(draw, (0, 0, 127, 127), 7, OUTLINE)
    stepped_box(draw, (2, 2, 125, 125), 6, PINK)
    stepped_box(draw, (3, 3, 124, 124), 5, LIGHT_PINK)
    stepped_box(draw, (4, 4, 123, 123), 5, DARK)
    stepped_box(draw, (6, 6, 121, 121), 4, PINK)
    stepped_box(draw, (7, 7, 120, 120), 4, "#A039B1")

    # Gradient theo hàng để hai cạnh dọc co giãn cùng phần giữa khi 9-slice.
    edge = ImageColor.getrgb("#4A1C6B")
    center = ImageColor.getrgb("#6B2D8F")
    for y in range(8, 120):
        distance = min(y - 8, 119 - y)
        color = tuple(start + round((end - start) * distance / 55)
                      for start, end in zip(edge, center))
        inset = 8 + max(0, 4 - distance)
        draw.line((inset, y, 127 - inset, y), fill=color)
    return image


def divider(size):
    half = Image.new("RGBA", (size[0] // 2, size[1]))
    draw = ImageDraw.Draw(half)
    draw.line((1, 10, 5, 10), fill=RECESSED)
    draw.rectangle((6, 10, 77, 11), fill=PINK)
    draw.rectangle((16, 9, 77, 11), fill=PINK)
    draw.line((20, 10, 75, 10), fill=LIGHT_PINK)

    flourishes = (
        [(85, 13), (82, 13), (80, 11), (80, 9), (83, 6), (90, 6),
         (95, 8), (100, 11), (104, 12), (108, 10), (112, 7), (116, 7), (118, 9)],
        [(88, 14), (90, 12), (94, 12), (100, 15), (105, 15), (109, 13)],
        [(107, 8), (104, 8), (102, 6), (102, 4), (104, 2), (107, 2), (108, 4), (106, 5)],
        [(115, 14), (114, 12), (116, 10), (119, 10), (121, 12), (120, 14), (118, 15)],
    )
    for index, points in enumerate(flourishes):
        draw.line([(x, y + 1) for x, y in points], fill=RECESSED, width=2)
        draw.line(points, fill=LIGHT_PINK if index == 0 else PINK)

    draw.line([(127, 5), (124, 9), (124, 12), (127, 16)], fill=PINK)
    draw.line([(127, 14), (125, 17), (125, 19), (127, 22)], fill=LIGHT_PINK)
    draw.point((127, 10), fill=CREAM)

    image = Image.new("RGBA", size)
    image.paste(half, (0, 0))
    image.paste(ImageOps.mirror(half), (half.width, 0))
    return image


def slider(size, filled):
    image = Image.new("RGBA", size)
    draw = ImageDraw.Draw(image)
    stepped_box(draw, (0, 2, 63, 13), 3, OUTLINE)
    stepped_box(draw, (2, 4, 61, 11), 2, PINK if filled else EMPTY)
    draw.line((4, 4, 59, 4), fill=LIGHT_PINK if filled else "#EFD3FA")
    draw.line((4, 11, 59, 11), fill=RECESSED if filled else "#9969B3")
    if filled:
        # Lõi 48 px giữa hai cap 8 px chứa đủ ba chu kỳ vạch 16 px.
        for x in range(11, 56, 8):
            draw.line((x, 5, x, 10), fill=CREAM if x % 16 == 3 else LIGHT_PINK)
    return image


def handle(size):
    image = Image.new("RGBA", size)
    draw = ImageDraw.Draw(image)
    stepped_box(draw, (1, 0, 14, 23), 2, OUTLINE)
    stepped_box(draw, (3, 2, 12, 21), 1, PINK)
    draw.rectangle((4, 3, 11, 19), fill=LIGHT_PINK)
    draw.rectangle((5, 4, 10, 18), fill="#FFE2F2")
    draw.line((5, 4, 5, 18), fill="#FFF6FC")
    draw.line((4, 20, 11, 20), fill=RECESSED)
    return image


def right_arrow(size):
    image = Image.new("RGBA", size)
    draw = ImageDraw.Draw(image)
    draw.polygon([(2, 0), (14, 6), (15, 7), (15, 8), (14, 9), (2, 15)], fill=OUTLINE)
    draw.polygon([(4, 3), (13, 7), (13, 8), (4, 12)], fill=RECESSED)
    draw.polygon([(4, 3), (12, 7), (4, 10)], fill=PINK)
    draw.line([(4, 3), (10, 6)], fill=LIGHT_PINK)
    return image


def button(size, surface, rim, light, shadow, pressed=False):
    image = Image.new("RGBA", size)
    draw = ImageDraw.Draw(image)
    stepped_box(draw, (0, 0, 95, 31), 4, OUTLINE)
    stepped_box(draw, (2, 2, 93, 29), 3, rim)
    stepped_box(draw, (4, 4, 91, 27), 2, surface)
    draw.line((5, 2, 90, 2), fill=shadow if pressed else light)
    draw.line((5, 29, 90, 29), fill=light if pressed else shadow)
    if pressed:
        stepped_box(draw, (4, 4, 91, 27), 2, OUTLINE)
        stepped_box(draw, (5, 6, 90, 27), 2, surface)
    return image


def main():
    panel_size = (128, 128)
    divider_size = (256, 24)
    track_size = (64, 16)
    handle_size = (16, 24)
    arrow_size = (16, 16)
    button_size = (96, 32)
    arrow = right_arrow(arrow_size)
    sprites = (
        ("ui_panel_settings_bg", panel_size, panel(panel_size)),
        ("ui_title_divider", divider_size, divider(divider_size)),
        ("ui_slider_track_bg", track_size, slider(track_size, filled=False)),
        ("ui_slider_fill", track_size, slider(track_size, filled=True)),
        ("ui_slider_handle", handle_size, handle(handle_size)),
        ("ui_arrow_left", arrow_size, ImageOps.mirror(arrow)),
        ("ui_arrow_right", arrow_size, arrow),
        ("ui_btn_normal", button_size, button(button_size, DARK, PINK, LIGHT_PINK, RECESSED)),
        ("ui_btn_hover", button_size, button(button_size, "#3D185C", CREAM, "#FFF6B9", "#B87B53")),
        ("ui_btn_pressed", button_size, button(button_size, "#180826", RECESSED, "#E34E97", "#70224F", pressed=True)),
    )

    OUTPUT.mkdir(parents=True, exist_ok=True)
    for name, _, sprite in sprites:
        sprite.save(OUTPUT / f"{name}.png")

    print(OUTPUT)
    for name, size, _ in sprites:
        path = OUTPUT / f"{name}.png"
        with Image.open(path) as exported:
            exported.load()
            if exported.format != "PNG" or exported.mode != "RGBA" or exported.size != size:
                raise ValueError(f"Invalid PNG format or dimensions: {path}")
            if set(exported.getchannel("A").tobytes()) != {0, 255}:
                raise ValueError(f"Expected transparent and opaque pixels only: {path}")
            print(f"{path.name:28} {exported.width:3} x {exported.height:3} px")
    print(f"Verified {len(sprites)} PNG sprites.")


if __name__ == "__main__":
    main()
