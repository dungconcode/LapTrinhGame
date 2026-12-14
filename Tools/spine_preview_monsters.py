"""Xem thử anim của các rig quái (Spine 3.8) bằng bộ dựng của spine_bake.py.
python Tools/spine_preview_monsters.py <out_dir>  -> mỗi quái 1 ảnh: mỗi hàng 1 anim, 8 frame."""
import os, sys, json, glob
from PIL import Image, ImageDraw
sys.path.insert(0, os.path.dirname(__file__))
import spine_bake as sb

ROOT = os.path.join(os.path.dirname(__file__), "..", "ArtSource", "_drive_monsters")
OUT = sys.argv[1]
os.makedirs(OUT, exist_ok=True)
FR, CELL = 8, 300

for jf in sorted(glob.glob(os.path.join(ROOT, "*", "*.json"))):
    folder = os.path.dirname(jf)
    data = json.load(open(jf, encoding="utf-8"))
    parts = [d for d in glob.glob(os.path.join(folder, "*")) if os.path.isdir(d)][0]
    images = {os.path.splitext(f)[0]: Image.open(os.path.join(parts, f)).convert("RGBA")
              for f in os.listdir(parts) if f.lower().endswith(".png")}
    skel = sb.Skeleton(data)
    anims = list(data["animations"])
    # khung chung: lấy bao của mọi frame để quái không bị cắt
    sk = data["skeleton"]
    scale = CELL * 0.8 / max(sk["width"], sk["height"])
    origin = (CELL / 2 - (sk["x"] + sk["width"] / 2) * scale, CELL / 2 + (sk["y"] + sk["height"] / 2) * scale)
    sheet = Image.new("RGBA", (CELL * FR, CELL * len(anims) + 0), (60, 64, 78, 255))
    d = ImageDraw.Draw(sheet)
    for r, name in enumerate(anims):
        dur = sb.duration(data["animations"][name])
        for i in range(FR):
            skel.pose(data["animations"][name], dur * i / FR)
            im = sb.render(skel, images, (CELL * 2, CELL * 2), (origin[0] * 2, origin[1] * 2), scale * 2).resize((CELL, CELL), Image.LANCZOS)
            sheet.alpha_composite(im, (i * CELL, r * CELL))
        d.text((6, r * CELL + 4), f"{name} {dur:.2f}s", fill=(255, 200, 120, 255))
    out = os.path.join(OUT, os.path.basename(folder) + ".png")
    sheet.convert("RGB").save(out)
    print("ok", out, anims)
