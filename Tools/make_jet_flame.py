"""Redraw the Spine jetpack attachments and their comparison sheet, offline."""

from pathlib import Path
from shutil import copy2

import numpy as np
from PIL import Image, ImageDraw, ImageFont


PARTS = Path(__file__).resolve().parents[1] / "ArtSource/spine_player/parts"
BACKUP = PARTS / "_old_flame"
SIZES = {
    "ngoai": [(387, 618), (243, 388)],
    "giua": [(189, 772), (165, 487)],
    "trong": [(154, 173), (119, 134), (76, 86)],
}
SEED = 380240


def smooth(x):
    x = np.clip(x, 0, 1)
    return x * x * (3 - 2 * x)


def curve(y, knots, samples):
    """Monotone cubic interpolation preserves pointed tips and width extrema."""
    secants = np.diff(samples) / np.diff(knots)
    slopes = np.zeros_like(samples)
    slopes[0], slopes[-1] = secants[0], secants[-1]
    a, b = secants[:-1], secants[1:]
    agree = a * b > 0
    slopes[1:-1][agree] = 2 * a[agree] * b[agree] / (a[agree] + b[agree])
    lo = np.clip(np.searchsorted(knots, y) - 1, 0, len(knots) - 2)
    hi = lo + 1
    step = knots[hi] - knots[lo]
    t = np.clip((y - knots[lo]) / step, 0, 1)
    return ((1 - smooth(t)) * samples[lo] + smooth(t) * samples[hi]
            + step * t * (1 - t) * ((1 - t) * slopes[lo] - t * slopes[hi]))


def rgb(code):
    return np.frombuffer(bytes.fromhex(code), dtype=np.uint8).astype(np.float32) / 255


class Flame:
    def __init__(self, size, frame, seed):
        self.size = size
        w, h = size
        self.w, self.h = 2 * w, 2 * h
        self.y = ((np.arange(self.h, dtype=np.float32) + .5) / self.h)[:, None]
        x = (2 * (np.arange(self.w, dtype=np.float32) + .5) / self.w - 1)[None, :]
        rng = np.random.default_rng(seed)
        phases = rng.uniform(-np.pi, np.pi, 3)
        y = self.y
        # Một luồng khí chung uốn tất cả các nét. Miệng phụt luôn nằm giữa.
        bend = (.065 * np.sin(11 * y + phases[0]) + .031 * np.sin(23 * y + phases[1])
                + .014 * np.sin(45 * y + phases[2])) * smooth(y / .38)
        sign = -1 if frame == 2 else 1
        self.x = sign * (x - bend)
        # Brush grain is stretched along the flow, like strokes on the armor.
        grain = Image.fromarray(rng.uniform(-1, 1, (43, 54)).astype(np.float32))
        grain = np.asarray(grain.resize((self.w, self.h), Image.Resampling.BICUBIC))
        self.grain = grain
        self.x += .010 * grain * smooth(y / .15)
        self.frame = frame
        self.ink = np.zeros((self.h, self.w, 3), dtype=np.float32)
        self.alpha = np.zeros((self.h, self.w), dtype=np.float32)

    def stroke(self, points, colors, opacity=1., feather=.09, lean=0.):
        """Sweep a tapered brush through (height, horizontal center, half-width)."""
        knots, centers, radii = np.array(points, dtype=np.float32).T
        rows = slice(max(0, int(knots[0] * self.h)), min(self.h, int(knots[-1] * self.h) + 1))
        y = self.y[rows]
        x = self.x[rows]
        t = np.clip((y - knots[0]) / (knots[-1] - knots[0]), 0, 1)
        radius = curve(y, knots, radii)
        offset = x - curve(y, knots, centers)
        soft = feather * radius + 1.3 / self.w
        alpha = smooth(.5 + (radius - np.abs(offset)) / (2 * soft))
        # Slant the color transition across the stroke to give it a lit face.
        cross = np.clip(offset / np.maximum(radius, .005), -1, 1)
        color_t = np.clip(t + lean * cross + .024 * self.grain[rows], 0, 1)
        stops = np.linspace(0, 1, len(colors))
        palette = np.stack([rgb(c) for c in colors])
        color = np.stack([np.interp(color_t, stops, c) for c in palette.T],
                         axis=-1).astype(np.float32)
        alpha *= opacity * (1 - .085 * t + .035 * self.grain[rows])
        alpha *= 1 - .23 * smooth(np.abs(cross))
        alpha *= smooth(t / .019) * smooth((1 - t) / .065)
        alpha = np.clip(alpha, 0, 1)
        self.ink[rows] *= 1 - alpha[..., None]
        self.ink[rows] += color * alpha[..., None]
        self.alpha[rows] *= 1 - alpha
        self.alpha[rows] += alpha

    def image(self, fade_from):
        w, h = self.size
        # Fade premultiplied coverage at the canvas edges before downsampling.
        y, x = np.ogrid[:self.h, :self.w]
        edge = smooth((np.minimum(x, self.w - 1 - x) - 3) / max(5, .025 * self.w))
        edge = edge * smooth((np.minimum(y, self.h - 1 - y) - 3) / max(5, .009 * self.h))
        tail = smooth((1 - self.y) / (1 - fade_from))
        rgba = np.dstack((self.ink / np.maximum(self.alpha[..., None], 1e-8),
                          self.alpha * edge * tail))
        image = Image.fromarray(np.uint8(np.clip(rgba * 255 + .5, 0, 255)))
        return image.resize((w, h), Image.Resampling.BOX)


def outer(f):
    s = f.stroke
    # Bloom and two rolling sheets of cooler gas peeling away from the core.
    s([(0,0,.12),(.09,0,.42),(.24,-.01,.58),(.4,.025,.53),
       (.63,-.04,.33),(.82,.04,.18),(1,0,0)],
      ["379be4","246ee2","393db1","283799"], .44, .79)
    s([(.008,0,.09),(.105,0,.28),(.24,.025,.35),(.40,-.06,.29),
       (.58,-.01,.20),(.78,.045,.065),(.94,-.01,0)],
      ["42dceb","238de5","385ac9"], .48, .48, .12)
    s([(.022,-.07,.02),(.12,-.26,.12),(.23,-.51,.16),(.32,-.61,.097),
       (.43,-.49,.094),(.52,-.405,.104),(.65,-.37,.066),(.79,-.46,0)],
      ["40cadd","1f91ec","405fcf","353a9c"], .34, .72, .18)
    s([(.12,-.31,0),(.22,-.57,.048),(.30,-.70,.028),(.37,-.67,.012),
       (.44,-.55,0)], ["4cc7ed","448deb","544fbb"], .37, .55)
    s([(.034,.10,.01),(.13,.30,.113),(.24,.48,.11),(.34,.57,.070),
       (.43,.51,.087),(.53,.42,.063),(.67,.45,0)],
      ["48d3e9","298fea","4458be"], .32, .68, -.14)
    s([(.22,.42,0),(.30,.47,.043),(.38,.59,.048),(.46,.63,.022),(.54,.58,0)],
      ["37b2ea","4679d8","524ab0"], .29, .40)
    s([(.38,-.21,0),(.49,-.33,.063),(.63,-.22,.072),(.75,-.14,.043),
       (.89,-.18,0)], ["2fa6dc","4266d4","373fa0"], .31, .52)
    s([(.45,.21,0),(.55,.31,.063),(.67,.24,.059),(.81,.11,.027),(.985,.07,0)],
      ["2eb1e2","396fda","4645a9"], .29, .50)


def middle(f):
    s = f.stroke
    s([(.002,0,.24),(.052,0,.59),(.14,-.01,.66),(.32,.01,.53),
       (.54,-.02,.37),(.76,.01,.18),(.99,0,0)],
      ["44bfe9","1d8fe6","3058cd","383b9d"], .63, .38)
    # Long silhouette, split at the shoulders into individually tapered tongues.
    s([(.007,0,.19),(.036,0,.44),(.096,0,.63),(.18,-.015,.56),
       (.27,.035,.47),(.34,.035,.49),(.45,-.075,.35),(.53,-.05,.34),
       (.66,.06,.22),(.73,.075,.17),(.84,-.015,.093),(.985,.012,0)],
      ["81f5ff","15b9ed","198adb","354bc3","343db1"], .98, .065, .18)
    s([(.055,-.30,0),(.12,-.48,.12),(.18,-.57,.13),(.25,-.66,.084),
       (.32,-.64,.046),(.43,-.73,0)], ["54e2fb","248de2","3954c5"], .90, .08)
    s([(.15,.33,0),(.23,.44,.095),(.30,.54,.097),(.37,.49,.064),
       (.42,.45,.038),(.49,.485,0)], ["30cdef","1c8de1","3753c5"], .86, .08)
    s([(.36,-.22,0),(.45,-.32,.086),(.55,-.40,.062),(.64,-.32,.046),
       (.72,-.32,0)], ["27b4ed","2977db","414cbd"], .86, .09)

    # A luminous ribbon buckles around the compression cells.
    s([(.01,0,.11),(.046,-.012,.39),(.105,-.055,.44),(.18,.025,.31),
       (.25,.105,.17),(.305,-.015,.29),(.365,-.09,.235),(.44,-.06,.105),
       (.505,.015,.16),(.57,.09,.104),(.65,.03,.053),(.79,.015,0)],
      ["edffff","62f4ff","16d5f2","19b3ee","2879d8"], .98, .09, .15)
    s([(.06,-.24,0),(.127,-.34,.105),(.183,-.255,.078),(.244,-.24,.064),
       (.315,-.36,0)], ["adffff","45edf4","1eb2e8"], .97, .085)
    s([(.012,0,.12),(.043,.005,.28),(.108,-.013,.21),(.16,.045,.12),
       (.225,.13,0)], ["ffffff","dbfffb","79f7fa"], .99, .11)
    # Broad, oblique shock facets dwindle into the blue slipstream.
    shift = .018 if f.frame == 2 else 0
    for y, length, width, cx, strength in [
            (.22, .114, .208, .045, .72), (.397, .088, .153, -.066, .55),
            (.545, .063, .104, .03, .38), (.687, .04, .065, .045, .22)]:
        y += shift
        s([(y,cx+.65*width,0),(y+.36*length,cx,width),
           (y+length,cx-.72*width,0)],
          ["cefffa","75f9ff","21bef0"], strength, .33, -.24)
    s([(.22,.205,0),(.266,.12,.042),(.306,-.01,.051),(.37,-.15,.028),
       (.423,-.10,0)], ["76f6ff","59f3fa","15c8ee"], .82, .13)
    s([(.435,-.09,0),(.48,-.014,.038),(.535,.065,.028),(.591,.104,0)],
      ["65f3fd","3ad7f2","24b2ee"], .68, .14)
    # Slender glints leave a dark gap between the main jet and its shed streaks.
    s([(.134,-.55,0),(.181,-.655,.024),(.23,-.731,.014),(.28,-.735,0)],
      ["a4f9ff","46c9ff"], .85, .12)
    s([(.297,.61,0),(.337,.575,.018),(.404,.495,0)],
      ["66ebff","349beb"], .74, .13)
    s([(.52,-.28,0),(.58,-.315,.026),(.68,-.26,0)],
      ["52cef8","428ae3"], .70, .15)


def inner(f):
    s = f.stroke
    s([(.002,0,.19),(.09,0,.59),(.22,0,.72),(.42,0,.56),(.68,.03,.30),
       (.97,0,0)], ["c6ffff","40e5f6","1c9be5"], .62, .34)
    s([(.008,0,.20),(.066,0,.49),(.17,-.02,.64),(.30,-.035,.59),
       (.46,.025,.43),(.62,-.035,.27),(.76,-.015,.19),(.974,.035,0)],
      ["ddffff","72fafa","24d6ed","21abe7"], .98, .08, .19)
    s([(.11,-.30,0),(.235,-.46,.13),(.38,-.50,.09),(.56,-.45,.051),
       (.713,-.50,0)], ["b7ffff","59eef8","25b9f1"], .97, .07)
    s([(.21,.33,0),(.31,.495,.085),(.46,.51,.071),(.635,.385,0)],
      ["a7fffe","42dcf6"], .97, .085)
    tip = [.82, .74, .68][f.frame - 1]
    s([(.012,0,.23),(.080,-.025,.45),(.19,-.045,.49),(.31,.012,.36),
       (.46,.04,.225),(.56,-.03,.143),(tip,-.05,0)],
      ["ffffff","f0fffa","c3fffb","80f6ff"], 1., .09, .16)
    s([(.081,-.17,0),(.16,-.28,.093),(.28,-.28,.088),(.435,-.365,0)],
      ["ffffff","e4ffff","9effff"], .92, .09)


def preview():
    sheet = Image.new("RGB", (1120, 694), "#141421")
    draw = ImageDraw.Draw(sheet)

    def label(x, y, text, size=15, color="#aeb6ca"):
        draw.text((x, y), text, font=ImageFont.load_default(size=size), fill=color)

    for col, (folder, heading) in enumerate([(BACKUP, "Original"), (PARTS, "Redraw")]):
        x = col * 560
        draw.rectangle((x + 12, 12, x + 547, 681), fill="#202031")
        label(x + 32, 26, heading, 29, "#eef3f8")
        for frame, cx in [(1, x + 158), (2, x + 397)]:
            canvas = Image.new("RGBA", (387, 772))
            for family in ("ngoai", "giua", "trong"):
                with Image.open(folder / f"lua {family} {frame}.png") as layer:
                    canvas.alpha_composite(layer, ((canvas.width - layer.width) // 2, 0))
            canvas = canvas.resize((188, 375), Image.Resampling.LANCZOS)
            sheet.paste(canvas, (cx - canvas.width // 2, 80), canvas)
            label(cx - 26, 59, "Frame " + "AB"[frame - 1], 14)
        draw.line((x + 32, 466, x + 526, 466), fill="#414054")
        for family, name, centers, scale in [
                ("ngoai", "Outer", [77, 155], .205),
                ("giua", "Middle", [236, 294], .205),
                ("trong", "Inner", [371, 440, 499], .38)]:
            label(x + centers[0] - 19, 478, name, 17, "#d7e3ef")
            for i, cx in enumerate(centers):
                with Image.open(folder / f"lua {family} {i + 1}.png") as part:
                    thumb = part.resize(tuple(round(n * scale) for n in part.size),
                                        Image.Resampling.LANCZOS)
                sheet.paste(thumb, (x + cx - thumb.width // 2, 509), thumb)
    sheet.save(BACKUP / "preview.png")


def main():
    BACKUP.mkdir(exist_ok=True)
    attachments = [(family, frame, size, PARTS / f"lua {family} {frame}.png")
                   for family, sizes in SIZES.items()
                   for frame, size in enumerate(sizes, 1)]
    # Back up the complete set before replacing any attachment. Preserve it on reruns.
    for _, _, size, path in attachments:
        original = BACKUP / path.name
        if not original.exists():
            copy2(path, original)
        with Image.open(original) as im:
            if im.size != size or im.mode != "RGBA":
                raise ValueError(f"Unexpected original format: {original}")
    for idx, (family, frame, size, path) in enumerate(attachments):
        flame = Flame(size, frame, SEED + idx)
        {"ngoai": outer, "giua": middle, "trong": inner}[family](flame)
        fade_from = {"ngoai": .51, "giua": .59, "trong": .66}[family]
        flame.image(fade_from).save(path)
    preview()


if __name__ == "__main__":
    main()
