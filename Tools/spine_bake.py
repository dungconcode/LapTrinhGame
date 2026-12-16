"""
Spine 3.8 JSON -> dai frame PNG cho pipeline ArtSprite (khong can spine-unity).

Ho tro dung nhung gi rig nhan vat dung: bone (normal / noRotationOrReflection),
IK 2 xuong, transform constraint (rotate), region + weighted mesh attachment,
timeline rotate/translate/scale + slot attachment, bezier curve.

Animation moi viet trong ArtSource/spine_player/player_anims.json (dung format Spine),
gop vao skeleton luc bake. File gop cung duoc ghi ra *_full.json de mo lai trong Spine.

    python Tools/spine_bake.py                 # bake tat ca anim trong BAKE ra Assets/_Game/Art/char
    python Tools/spine_bake.py --preview DIR   # chi ghi anh xem thu (sheet) vao DIR
"""
import argparse, json, math, os, sys
from PIL import Image, ImageDraw

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
RIGS = {
    # 3/4: rig cu (idle_34) + anim tu soan
    "34":   ("spine_player", "idle_34_animated.json", "player_anims.json"),
    # 1/2 (nhin ngang): rig move 12 cua ban + anim bo sung
    "side": ("spine_side", "move 12.json", "side_anims.json"),
}
RIG = "34"
SRC = os.path.join(ROOT, "ArtSource", RIGS[RIG][0])
OUT = os.path.join(ROOT, "Assets", "_Game", "Art", "char")

# game id -> (anim spine, so frame, kich thuoc frame)
BAKE = {
    "char_player_idle":       ("idle",       8, (256, 256)),
    "char_player_walk":       ("walk",       8, (256, 256)),
    "char_player_carry":      ("carry",      8, (256, 256)),
    "char_player_jetpack":    ("jetpack",    6, (256, 256)),
    "char_player_drill":      ("drill",      4, (256, 256)),
    "char_player_drill_down": ("drill_down", 4, (256, 256)),
    "char_player_drill_up":   ("drill_up",   4, (256, 384)),
    "char_player_fall":       ("fall",       4, (256, 256)),
    "char_player_stop":       ("stop",       5, (256, 256)),
    "char_player_takeoff":    ("takeoff",    8, (256, 256)),
    "char_player_land":       ("land",       4, (256, 256)),
    "char_player_hurt":       ("hurt",       2, (256, 256)),
    "char_player_choke":      ("choke",      4, (256, 256)),
    "char_player_death":      ("death",      6, (256, 256)),
}
# rig 1/2: game id -> anim spine
# rig 1/2 chi dung cho anim chay; con lai giu rig 3/4
BAKE_SIDE = {
    "char_player_walk":       ("run_strong",   12, (256, 256)),
}
META = {}  # anim -> {"loop": False, "offsetX": ...} (khong ghi vao json Spine)
SS = 2              # supersample: render o 1/SS ti le spine roi thu nho
PX_PER_SPINE = 0.40  # 1 don vi spine = 0.40 px frame (nhan vat ~560 => ~225 px)

def cosd(a): return math.cos(math.radians(a))
def sind(a): return math.sin(math.radians(a))
def wrap180(a):
    while a > 180: a -= 360
    while a < -180: a += 360
    return a

# ---------------------------------------------------------------- curve
def bezier_y(cx1, cy1, cx2, cy2, x):
    lo, hi = 0.0, 1.0
    for _ in range(30):
        t = (lo + hi) / 2
        bx = 3 * (1 - t) ** 2 * t * cx1 + 3 * (1 - t) * t * t * cx2 + t ** 3
        if bx < x: lo = t
        else: hi = t
    t = (lo + hi) / 2
    return 3 * (1 - t) ** 2 * t * cy1 + 3 * (1 - t) * t * t * cy2 + t ** 3

def sample(keys, time, fields, defaults):
    """Gia tri timeline tai time. keys: list frame spine."""
    def val(k): return [k.get(f, d) for f, d in zip(fields, defaults)]
    if not keys: return defaults
    if time <= keys[0].get("time", 0): return val(keys[0])
    for i in range(len(keys) - 1):
        a, b = keys[i], keys[i + 1]
        ta, tb = a.get("time", 0), b.get("time", 0)
        if ta <= time < tb:
            p = (time - ta) / (tb - ta)
            c = a.get("curve")
            if c == "stepped": p = 0
            elif isinstance(c, (int, float)):
                p = bezier_y(c, a.get("c2", 0), a.get("c3", 1), a.get("c4", 1), p)
            va, vb = val(a), val(b)
            return [x + (y - x) * p for x, y in zip(va, vb)]
    return val(keys[-1])

# ---------------------------------------------------------------- skeleton
class Bone:
    def __init__(s, data, parent):
        s.data, s.parent = data, parent
        s.name = data["name"]
        s.inherit = data.get("transform", "normal")
        s.length = data.get("length", 0)
        s.reset()
    def reset(s):
        d = s.data
        s.x, s.y = d.get("x", 0), d.get("y", 0)
        s.rotation = d.get("rotation", 0)
        s.sx, s.sy = d.get("scaleX", 1), d.get("scaleY", 1)
        s.shx, s.shy = d.get("shearX", 0), d.get("shearY", 0)
    def update(s, x=None, y=None, rot=None, sx=None, sy=None, shx=None, shy=None):
        x = s.x if x is None else x; y = s.y if y is None else y
        rot = s.rotation if rot is None else rot
        sx = s.sx if sx is None else sx; sy = s.sy if sy is None else sy
        shx = s.shx if shx is None else shx; shy = s.shy if shy is None else shy
        s.ax, s.ay, s.arot, s.asx, s.asy, s.ashx, s.ashy = x, y, rot, sx, sy, shx, shy
        p = s.parent
        if p is None:
            s.a, s.b = cosd(rot + shx) * sx, cosd(rot + 90 + shy) * sy
            s.c, s.d = sind(rot + shx) * sx, sind(rot + 90 + shy) * sy
            s.wx, s.wy = x, y
            return
        pa, pb, pc, pd = p.a, p.b, p.c, p.d
        s.wx = pa * x + pb * y + p.wx
        s.wy = pc * x + pd * y + p.wy
        if s.inherit == "noRotationOrReflection":
            q = pa * pa + pc * pc
            if q > 0.0001:
                q = abs(pa * pd - pb * pc) / q
                pb, pd = pc * q, pa * q
                prx = math.degrees(math.atan2(pc, pa))
            else:
                pa = pc = 0
                prx = 90 - math.degrees(math.atan2(pd, pb))
            rx, ry = rot + shx - prx, rot + shy - prx + 90
            la, lb, lc, ld = cosd(rx) * sx, cosd(ry) * sy, sind(rx) * sx, sind(ry) * sy
            s.a, s.b = pa * la - pb * lc, pa * lb - pb * ld
            s.c, s.d = pc * la + pd * lc, pc * lb + pd * ld
            return
        la, lb = cosd(rot + shx) * sx, cosd(rot + 90 + shy) * sy
        lc, ld = sind(rot + shx) * sx, sind(rot + 90 + shy) * sy
        s.a, s.b = pa * la + pb * lc, pa * lb + pb * ld
        s.c, s.d = pc * la + pd * lc, pc * lb + pd * ld

class Skeleton:
    def __init__(s, data):
        s.data = data
        s.bones, s.by = [], {}
        for bd in data["bones"]:
            b = Bone(bd, s.by.get(bd.get("parent")))
            s.bones.append(b); s.by[b.name] = b
        s.children = {b.name: [c for c in s.bones if c.parent is b] for b in s.bones}
        s.slots = data["slots"]
        skins = data["skins"]
        s.skin = skins[0]["attachments"] if isinstance(skins, list) else skins["default"]
        s.ik = sorted(data.get("ik", []), key=lambda c: c.get("order", 0))
        s.tc = sorted(data.get("transform", []), key=lambda c: c.get("order", 0))

    def pose(s, anim, t):
        for b in s.bones: b.reset()
        att = {sl["name"]: sl.get("attachment") for sl in s.slots}
        for bname, tl in anim.get("bones", {}).items():
            b = s.by[bname]
            if "rotate" in tl:
                b.rotation += sample(tl["rotate"], t, ["angle"], [0])[0]
            if "translate" in tl:
                dx, dy = sample(tl["translate"], t, ["x", "y"], [0, 0])
                b.x += dx; b.y += dy
            if "scale" in tl:
                kx, ky = sample(tl["scale"], t, ["x", "y"], [1, 1])
                b.sx *= kx; b.sy *= ky
            if "shear" in tl:
                kx, ky = sample(tl["shear"], t, ["x", "y"], [0, 0])
                b.shx += kx; b.shy += ky
        for sname, tl in anim.get("slots", {}).items():
            keys = tl.get("attachment", [])
            cur = att.get(sname)
            for k in keys:
                if k.get("time", 0) <= t + 1e-6: cur = k.get("name")
            att[sname] = cur
        s.attachments = att
        s.order = list(s.slots)
        keys = [k for k in anim.get("drawOrder", []) if k.get("time", 0) <= t + 1e-6]
        if keys and keys[-1].get("offsets"):
            s.order = s.draw_order(keys[-1]["offsets"])
        for b in s.bones: b.update()
        for c in s.ik: s.apply_ik(c)
        for c in s.tc: s.apply_tc(c)

    def draw_order(s, offsets):
        """Thuat toan DrawOrderTimeline cua Spine 3.8."""
        names = [sl["name"] for sl in s.slots]
        n = len(names)
        out = [None] * n
        unchanged = []
        orig = 0
        for off in offsets:
            idx = names.index(off["slot"])
            while orig != idx:
                unchanged.append(orig); orig += 1
            out[orig + off["offset"]] = orig
            orig += 1
        while orig < n:
            unchanged.append(orig); orig += 1
        for i in range(n - 1, -1, -1):
            if out[i] is None: out[i] = unchanged.pop()
        return [s.slots[i] for i in out]

    def refresh_children(s, bone):
        for c in s.children[bone.name]:
            c.update(c.ax, c.ay, c.arot, c.asx, c.asy, c.ashx, c.ashy)
            s.refresh_children(c)

    def apply_ik(s, c):
        if len(c["bones"]) == 1:
            # IK 1 xương: xoay xương hướng về target (Spine apply1)
            bone, target = s.by[c["bones"][0]], s.by[c["target"]]
            pp = bone.parent
            idt = 1 / (pp.a * pp.d - pp.b * pp.c)
            x, y = target.wx - pp.wx, target.wy - pp.wy
            tx = (x * pp.d - y * pp.b) * idt - bone.ax
            ty = (y * pp.a - x * pp.c) * idt - bone.ay
            rot = math.degrees(math.atan2(ty, tx)) - bone.ashx - bone.arot
            if bone.asx < 0: rot += 180
            bone.update(bone.ax, bone.ay, bone.arot + wrap180(rot) * c.get("mix", 1), bone.asx, bone.asy, bone.ashx, bone.ashy)
            s.refresh_children(bone)
            return
        parent, child = s.by[c["bones"][0]], s.by[c["bones"][1]]
        target = s.by[c["target"]]
        bend = 1 if c.get("bendPositive", True) else -1
        mix = c.get("mix", 1)
        px, py = parent.ax, parent.ay
        cx, cy = child.ax, child.ay
        cwx = parent.a * cx + parent.b * cy + parent.wx
        cwy = parent.c * cx + parent.d * cy + parent.wy
        pp = parent.parent
        a, b, cc, d = pp.a, pp.b, pp.c, pp.d
        idt = 1 / (a * d - b * cc)
        x, y = cwx - pp.wx, cwy - pp.wy
        dx, dy = (x * d - y * b) * idt - px, (y * a - x * cc) * idt - py
        l1 = math.hypot(dx, dy)
        l2 = child.length * child.asx * parent.asx
        x, y = target.wx - pp.wx, target.wy - pp.wy
        tx, ty = (x * d - y * b) * idt - px, (y * a - x * cc) * idt - py
        dd = tx * tx + ty * ty
        cos = max(-1, min(1, (dd - l1 * l1 - l2 * l2) / (2 * l1 * l2)))
        a2 = math.acos(cos) * bend
        aa, bb = l1 + l2 * cos, l2 * math.sin(a2)
        a1 = math.atan2(ty * aa - tx * bb, tx * aa + ty * bb)
        os_ = math.atan2(cy, cx)
        r1 = wrap180(math.degrees(a1 - os_) - parent.arot)
        parent.update(px, py, parent.arot + r1 * mix, parent.asx, parent.asy, 0, 0)
        r2 = wrap180(math.degrees(a2 + os_) - child.ashx - child.arot)
        child.update(cx, cy, child.arot + r2 * mix, child.asx, child.asy, child.ashx, child.ashy)
        s.refresh_children(child)

    def apply_tc(s, c):
        target = s.by[c["target"]]
        rmix = c.get("rotateMix", 1)
        ta, tc_ = target.a, target.c
        refl = 1 if target.a * target.d - target.b * target.c > 0 else -1
        off = math.radians(c.get("rotation", 0)) * refl
        for bn in c["bones"]:
            b = s.by[bn]
            if rmix:
                r = math.atan2(tc_, ta) - math.atan2(b.c, b.a) + off
                while r > math.pi: r -= 2 * math.pi
                while r < -math.pi: r += 2 * math.pi
                r *= rmix
                co, si = math.cos(r), math.sin(r)
                a, bb, cc, d = b.a, b.b, b.c, b.d
                b.a, b.b = co * a - si * cc, co * bb - si * d
                b.c, b.d = si * a + co * cc, si * bb + co * d

    # ---- danh sach tam giac: (anh, [(u,v)...3 pixel nguon], [(x,y)...3 world])
    def triangles(s, images):
        out = []
        for sl in getattr(s, "order", s.slots):
            name = s.attachments.get(sl["name"])
            if not name: continue
            a = s.skin.get(sl["name"], {}).get(name)
            if a is None: continue
            img = images[a.get("path", name)]
            W, H = img.size
            bone = s.by[sl["bone"]]
            if a.get("type", "region") == "region":
                w, h = a["width"], a["height"]
                sx, sy = a.get("scaleX", 1), a.get("scaleY", 1)
                r = a.get("rotation", 0)
                ox, oy = a.get("x", 0), a.get("y", 0)
                def lw(lx, ly):
                    lx, ly = lx * sx, ly * sy
                    x = ox + lx * cosd(r) - ly * sind(r)
                    y = oy + lx * sind(r) + ly * cosd(r)
                    return (bone.a * x + bone.b * y + bone.wx, bone.c * x + bone.d * y + bone.wy)
                # goc trai duoi spine = goc trai duoi anh
                bl, br = lw(-w / 2, -h / 2), lw(w / 2, -h / 2)
                tr, tl = lw(w / 2, h / 2), lw(-w / 2, h / 2)
                out.append((img, [(0, H), (W, H), (W, 0)], [bl, br, tr], [bl, br, tr, tl]))
                out.append((img, [(0, H), (W, 0), (0, 0)], [bl, tr, tl], None))
            elif a["type"] == "mesh":
                uvs, verts = a["uvs"], a["vertices"]
                n = len(uvs) // 2
                world = []
                if len(verts) == len(uvs):
                    for i in range(n):
                        x, y = verts[2 * i], verts[2 * i + 1]
                        world.append((bone.a * x + bone.b * y + bone.wx, bone.c * x + bone.d * y + bone.wy))
                else:
                    i = 0
                    while i < len(verts):
                        cnt = int(verts[i]); i += 1
                        wx = wy = 0
                        for _ in range(cnt):
                            bi, x, y, w = int(verts[i]), verts[i + 1], verts[i + 2], verts[i + 3]
                            bb = s.bones[bi]
                            wx += (bb.a * x + bb.b * y + bb.wx) * w
                            wy += (bb.c * x + bb.d * y + bb.wy) * w
                            i += 4
                        world.append((wx, wy))
                tri = a["triangles"]
                for k in range(0, len(tri), 3):
                    ids = tri[k:k + 3]
                    out.append((img, [(uvs[2 * j] * W, uvs[2 * j + 1] * H) for j in ids],
                                [world[j] for j in ids], None))
        return out

# ---------------------------------------------------------------- render
def affine_inv(src, dst):
    """He so PIL AFFINE: map diem dich -> diem nguon (giai 6 an)."""
    (x0, y0), (x1, y1), (x2, y2) = dst
    (u0, v0), (u1, v1), (u2, v2) = src
    det = (x1 - x0) * (y2 - y0) - (x2 - x0) * (y1 - y0)
    if abs(det) < 1e-9: return None
    def solve(a0, a1, a2):
        p = ((a1 - a0) * (y2 - y0) - (a2 - a0) * (y1 - y0)) / det
        q = ((x1 - x0) * (a2 - a0) - (x2 - x0) * (a1 - a0)) / det
        return p, q, a0 - p * x0 - q * y0
    a, b, c = solve(u0, u1, u2)
    d, e, f = solve(v0, v1, v2)
    return (a, b, c, d, e, f)

def render(skel, images, size, origin, scale):
    """origin: vi tri pixel cua goc spine (0,0) trong canvas; scale: px / don vi spine."""
    W, H = size
    canvas = Image.new("RGBA", size, (0, 0, 0, 0))
    ox, oy = origin
    def to_px(p): return (ox + p[0] * scale, oy - p[1] * scale)
    tris = skel.triangles(images)
    i = 0
    while i < len(tris):
        img, src, dst, quad = tris[i]
        if quad is not None:
            # region: ve ca hinh binh hanh 1 lan (khong lo duong noi giua 2 tam giac)
            poly = [to_px(p) for p in quad]
            draw_piece(canvas, img, src, [to_px(p) for p in dst], poly)
            i += 2
            continue
        pts = [to_px(p) for p in dst]
        draw_piece(canvas, img, src, pts, pts, grow=0.6)
        i += 1
    return canvas

def draw_piece(canvas, img, src, dst, poly, grow=0.0):
    xs = [p[0] for p in poly]; ys = [p[1] for p in poly]
    x0, y0 = max(0, int(min(xs)) - 2), max(0, int(min(ys)) - 2)
    x1, y1 = min(canvas.width, int(max(xs)) + 3), min(canvas.height, int(max(ys)) + 3)
    if x1 <= x0 or y1 <= y0: return
    local = [(x - x0, y - y0) for x, y in dst]
    coef = affine_inv(src, local)
    if coef is None: return
    piece = img.transform((x1 - x0, y1 - y0), Image.AFFINE, coef, resample=Image.BILINEAR)
    mask = Image.new("L", piece.size, 0)
    lp = [(x - x0, y - y0) for x, y in poly]
    if grow:
        cx = sum(p[0] for p in lp) / len(lp); cy = sum(p[1] for p in lp) / len(lp)
        lp = [(cx + (x - cx) * (1 + grow / max(1, math.hypot(x - cx, y - cy))),
               cy + (y - cy) * (1 + grow / max(1, math.hypot(x - cx, y - cy)))) for x, y in lp]
    ImageDraw.Draw(mask).polygon(lp, fill=255)
    a = piece.getchannel("A")
    from PIL import ImageChops
    piece.putalpha(ImageChops.multiply(a, mask))
    canvas.alpha_composite(piece, (x0, y0))

# ---------------------------------------------------------------- main
def load():
    data = json.load(open(os.path.join(SRC, RIGS[RIG][1]), encoding="utf-8"))
    extra_path = os.path.join(SRC, RIGS[RIG][2])
    if os.path.exists(extra_path):
        extra = json.load(open(extra_path, encoding="utf-8"))
        data["animations"].update(extra.get("animations", {}))
        for k, m in extra.get("_meta", {}).items():
            if k in data["animations"]: META[k] = m
        # bone/slot/attachment bo sung (vd may khoan)
        data["bones"].extend(extra.get("bones", []))
        for sl in extra.get("slots", []):
            at = sl.pop("_insertBefore", None)
            names = [x["name"] for x in data["slots"]]
            data["slots"].insert(names.index(at) if at in names else len(data["slots"]), sl)
        skin = data["skins"][0]["attachments"]
        for k, v in extra.get("attachments", {}).items(): skin.setdefault(k, {}).update(v)
    images = {}
    for f in os.listdir(os.path.join(SRC, "parts")):
        if f.lower().endswith(".png"):
            images[f[:-4]] = Image.open(os.path.join(SRC, "parts", f)).convert("RGBA")
    return data, images

def duration(anim):
    t = 0
    def scan(o):
        nonlocal t
        if isinstance(o, dict):
            if "time" in o: t = max(t, o["time"])
            for v in o.values(): scan(v)
        elif isinstance(o, list):
            for v in o: scan(v)
    scan(anim)
    return t or 1.0

def bake(anim_name, frames, size, data, images, skel):
    anim = data["animations"][anim_name]
    meta = META.get(anim_name, {})
    dur = meta.get("duration", duration(anim))
    loop = meta.get("loop", True)
    fw, fh = size
    big = (fw * SS, fh * SS)
    scale = PX_PER_SPINE * SS
    origin = (big[0] / 2 + meta.get("offsetX", 0) * scale, big[1] - 4 * SS)
    strip = Image.new("RGBA", (fw * frames, fh), (0, 0, 0, 0))
    for i in range(frames):
        t = dur * i / frames if loop else dur * i / max(1, frames - 1)
        skel.pose(anim, t)
        im = render(skel, images, big, origin, scale).resize(size, Image.LANCZOS)
        strip.alpha_composite(im, (i * fw, 0))
    return strip

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--preview")
    ap.add_argument("--only", nargs="*")
    ap.add_argument("--rig", default="34", choices=list(RIGS))
    ap.add_argument("--all-anims", action="store_true", help="preview moi anim trong rig (ten spine)")
    args = ap.parse_args()
    global RIG, SRC, BAKE
    RIG = args.rig
    SRC = os.path.join(ROOT, "ArtSource", RIGS[RIG][0])
    if RIG == "side": BAKE = BAKE_SIDE
    data, images = load()
    skel = Skeleton(data)
    if args.all_anims:
        BAKE = {n.replace(" ", "_"): (n, 8, (256, 384)) for n in data["animations"]}
    ids = args.only or list(BAKE)
    for gid in ids:
        name, frames, size = BAKE[gid]
        if name not in data["animations"]:
            print("bo qua (chua co anim):", gid, name); continue
        strip = bake(name, frames, size, data, images, skel)
        if args.preview:
            os.makedirs(args.preview, exist_ok=True)
            bg = Image.new("RGBA", strip.size, (70, 75, 90, 255)); bg.alpha_composite(strip)
            bg.save(os.path.join(args.preview, gid + ".png"))
        else:
            strip.save(os.path.join(OUT, gid + ".png"))
        print("ok", gid, frames, "frame")
    full = os.path.join(SRC, RIGS[RIG][1].replace(".json", "_full.json"))
    json.dump(data, open(full, "w", encoding="utf-8"), ensure_ascii=False, indent=1)

if __name__ == "__main__":
    main()
