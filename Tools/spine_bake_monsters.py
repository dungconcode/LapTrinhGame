"""Bake anim quái từ rig Spine (ArtSource/_drive_monsters) ra dải frame theo id game (enemy_*).
Mỗi quái dùng 1 tỉ lệ + 1 khung chung cho mọi anim (không bị phóng to/thu nhỏ khi đổi anim).
python Tools/spine_bake_monsters.py [--preview DIR]
Ảnh cũ được sao lưu sang ArtSource/_drive_monsters/_old_enemy_art (lần đầu)."""
import os, sys, json, glob, shutil, argparse
from PIL import Image
sys.path.insert(0, os.path.dirname(__file__))
import spine_bake as sb

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
SRC = os.path.join(ROOT, "ArtSource", "_drive_monsters")
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "enemy")
SIZE = 256

# game id -> (anim spine, số frame, loop). Quái nhìn sang TRÁI như yêu cầu manifest.
MONSTERS = {
    "quai_soi": ("enemy_melee", "bc", {
        "walk":   ("run", 8, True),
        "attack": ("attack2", 10, False),
        "hurt":   ("hit", 4, False),
        "death":  ("death", 10, False)}),
    "quai_o_xa": ("enemy_ranged", "bc", {
        "walk":   ("walk", 12, True),
        "attack": ("hit", 6, False),      # TẠM: rig chưa có anim bắn/phun
        "hurt":   ("hit", 4, False),
        "death":  ("defeat", 10, False)}),
    "quai_chim": ("enemy_flying", "c", {
        "fly":    ("fly", 8, True),
        "attack": ("fly", 8, True),       # TẠM: rig chưa có anim lao xuống
        "hurt":   ("hit", 5, False),
        "death":  ("die", 10, False)}),
}

def load(folder):
    jf = glob.glob(os.path.join(SRC, folder, "*.json"))[0]
    data = json.load(open(jf, encoding="utf-8"))
    parts = [d for d in glob.glob(os.path.join(SRC, folder, "*")) if os.path.isdir(d)][0]
    images = {os.path.splitext(f)[0]: Image.open(os.path.join(parts, f)).convert("RGBA")
              for f in os.listdir(parts) if f.lower().endswith(".png")}
    return data, images

def main():
    ap = argparse.ArgumentParser(); ap.add_argument("--preview"); args = ap.parse_args()
    backup = os.path.join(SRC, "_old_enemy_art")
    if not args.preview and not os.path.isdir(backup):
        os.makedirs(backup)
        for f in glob.glob(os.path.join(OUT, "enemy_*.png")): shutil.copy2(f, backup)
    for folder, (prefix, pivot, anims) in MONSTERS.items():
        data, images = load(folder)
        skel = sb.Skeleton(data)
        sk = data["skeleton"]
        s0 = 620 / max(sk["width"], sk["height"])       # ~2.4x supersample
        BIG = 1400; origin = (BIG / 2, BIG / 2)
        rendered = {}
        box = None
        for gid, (name, n, loop) in anims.items():
            anim = data["animations"][name]
            dur = sb.duration(anim)
            frames = []
            for i in range(n):
                t = dur * i / n if loop else dur * i / max(1, n - 1)
                skel.pose(anim, t)
                im = sb.render(skel, images, (BIG, BIG), origin, s0)
                bb = im.getchannel("A").point(lambda v: 255 if v > 8 else 0).getbbox()
                if bb: box = bb if box is None else (min(box[0], bb[0]), min(box[1], bb[1]), max(box[2], bb[2]), max(box[3], bb[3]))
                frames.append(im)
            rendered[gid] = frames
        # khung vuông chung: căn giữa ngang; đáy chạm đáy khung (bc) hoặc căn giữa (c)
        w, h = box[2] - box[0], box[3] - box[1]
        side = int(max(w, h) * 1.04) + 4
        cx = (box[0] + box[2]) / 2
        x0 = int(cx - side / 2)
        y0 = int(box[3] + 4 - side) if pivot == "bc" else int((box[1] + box[3]) / 2 - side / 2)
        for gid, frames in rendered.items():
            strip = Image.new("RGBA", (SIZE * len(frames), SIZE), (0, 0, 0, 0))
            for i, im in enumerate(frames):
                strip.alpha_composite(im.crop((x0, y0, x0 + side, y0 + side)).resize((SIZE, SIZE), Image.LANCZOS), (i * SIZE, 0))
            name = f"{prefix}_{gid}.png"
            if args.preview:
                os.makedirs(args.preview, exist_ok=True)
                bg = Image.new("RGBA", strip.size, (70, 75, 90, 255)); bg.alpha_composite(strip)
                bg.save(os.path.join(args.preview, name))
            else:
                strip.save(os.path.join(OUT, name))
            print("ok", name, len(frames), "frame")

if __name__ == "__main__":
    main()
