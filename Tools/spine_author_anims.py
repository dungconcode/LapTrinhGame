"""
Soan animation cho rig nhan vat (ArtSource/spine_player) bang ham -> ghi player_anims.json (format Spine 3.8).
Them may khoan (ve bang PIL, cung tong mau) vao parts/drill_a.png, drill_b.png.

    python Tools/spine_author_anims.py && python Tools/spine_bake.py

Quy uoc rig (nhin sang PHAI):
  hip          — dich len xuong de nhun
  IK-L / IK-R  — muc tieu IK ban chan sau / truoc (toa do = the gioi, tinh tu tu the goc)
  spine 1/2, chest, head, balo — than
  canh tay L Copy 2 + cang tay R  — tay TRUOC (ve tren cung)
  canh tayR + cang tay R Copy     — tay SAU
  bone3        — goc lua jetpack (slot lua ngoai/giua/trong 1)
"""
import json, math, os
from PIL import Image, ImageDraw, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "spine_player")
RIG = json.load(open(os.path.join(SRC, "idle_34_animated.json"), encoding="utf-8"))
SETUP = {b["name"]: b for b in RIG["bones"]}

def setup_rot(name): return SETUP[name].get("rotation", 0) if name in SETUP else 0

# goc the gioi tu the goc (than khong xoay)
CHEST_W = 56.91 + 20 + 25.07         # 101.98
FRONT_UP, FRONT_FORE = "canh tay L Copy 2", "cang tay R"
BACK_UP, BACK_FORE = "canh tayR", "cang tay R Copy"

def tau(p): return 2 * math.pi * p
def lerp(a, b, t): return a + (b - a) * t
def smooth(t): return t * t * (3 - 2 * t)

# ------------------------------------------------------------------ may khoan
def draw_drill(phase):
    W, H = 250, 120
    im = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    d = ImageDraw.Draw(im)
    ol = (24, 23, 33, 255)
    # than
    d.rounded_rectangle((6, 18, 150, 88), 16, fill=(84, 82, 106, 255), outline=ol, width=5)
    d.rectangle((14, 62, 144, 82), fill=(60, 58, 78, 255))
    d.line((14, 30, 140, 30), fill=(118, 116, 142, 255), width=4)
    # den cyan
    glow = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ImageDraw.Draw(glow).rounded_rectangle((58, 38, 118, 52), 6, fill=(60, 230, 245, 200))
    im.alpha_composite(glow.filter(ImageFilter.GaussianBlur(5)))
    d.rounded_rectangle((60, 40, 116, 50), 4, fill=(120, 245, 255, 255))
    # tay cam
    d.rounded_rectangle((34, 78, 66, 116), 8, fill=(58, 56, 72, 255), outline=ol, width=5)
    # vong noi
    d.rectangle((146, 10, 168, 96), fill=(110, 107, 132, 255), outline=ol, width=5)
    # mui khoan
    cone = [(166, 16), (166, 90), (246, 53)]
    d.polygon(cone, fill=(150, 146, 160, 255), outline=ol)
    for k in range(6):
        x = 172 + ((k * 14 + phase * 7) % 80)
        # ranh xoan: duong cheo trong hinh non
        top = 16 + (x - 166) * 37 / 80
        bot = 90 - (x - 166) * 37 / 80
        if bot - top > 6:
            d.line((x, top + 2, x + 9, bot - 2), fill=(96, 92, 110, 255), width=4)
    d.line(cone + [cone[0]], fill=ol, width=5, joint="curve")
    return im

def make_drill_parts():
    for i, ph in enumerate((0, 1)):
        draw_drill(ph).save(os.path.join(SRC, "parts", f"drill_{'ab'[i]}.png"))

# tay cam o pixel (50, 100) trong anh 250x120 -> tam anh lech (75, 40) theo truc spine (y len)
DRILL_ATT = {"x": 101, "y": 54, "scaleX": 1.35, "scaleY": 1.35, "width": 250, "height": 120}

# ------------------------------------------------------------------ dung keyframe
class Anim:
    def __init__(self, dur, keys=16, loop=True):
        self.dur, self.n, self.loop = dur, keys, loop
        self.bones, self.slots = {}, {}

    def build(self, fn):
        """fn(p) -> dict: bone -> {'r': delta goc, 'x','y': dich, 'sx','sy'}, va '_slots': {slot: attachment}."""
        steps = self.n + 1 if self.loop else self.n
        for i in range(steps):
            p = i / self.n if self.loop else i / max(1, self.n - 1)
            t = round(p * self.dur, 4)
            pose = fn(p % 1.0 if self.loop else p)
            for bone, v in pose.items():
                if bone == "_slots":
                    for slot, att in v.items():
                        k = self.slots.setdefault(slot, {"attachment": []})["attachment"]
                        if not k or k[-1]["name"] != att:
                            k.append({"time": t, "name": att})
                    continue
                tl = self.bones.setdefault(bone, {})
                if "r" in v: tl.setdefault("rotate", []).append({"time": t, "angle": round(v["r"], 2)})
                if "x" in v or "y" in v:
                    tl.setdefault("translate", []).append({"time": t, "x": round(v.get("x", 0), 2), "y": round(v.get("y", 0), 2)})
                if "sx" in v or "sy" in v:
                    tl.setdefault("scale", []).append({"time": t, "x": round(v.get("sx", 1), 3), "y": round(v.get("sy", 1), 3)})
        out = {"bones": self.bones}
        if self.slots: out["slots"] = self.slots
        return out

def arms(pose, trunk, fu, ff, bu, bf, drill=None, head=None):
    """Dat tay theo goc THE GIOI (do; 0 = sang phai, 90 = len). trunk = tong delta spine1+spine2+chest."""
    chest = CHEST_W + trunk
    pose[FRONT_UP] = {"r": (fu - chest) - setup_rot(FRONT_UP)}
    pose[FRONT_FORE] = {"r": (ff - fu) - setup_rot(FRONT_FORE)}
    pose[BACK_UP] = {"r": (bu - chest) - setup_rot(BACK_UP)}
    pose[BACK_FORE] = {"r": (bf - bu) - setup_rot(BACK_FORE)}
    if drill is not None:
        pose["drill"] = {"r": drill - ff}
    if head is not None:
        pose["head"] = {"r": head}
    return pose

def trunk_pose(pose, s1, s2, ch, hip_y=0, hip_x=0, balo=0):
    pose["spine 1"] = {"r": s1}; pose["spine 2"] = {"r": s2}; pose["chest"] = {"r": ch}
    pose["hip"] = {"x": hip_x, "y": hip_y}
    pose["balo"] = {"r": balo}
    return s1 + s2 + ch

IK_L0, IK_R0 = 12.98, 0.0   # idle goc dich IK-L 12.98

def foot(p, stride, lift):
    """Chu ky 1 ban chan, p 0..1: 0..0.5 cham dat truot ra sau, 0.5..1 nhac len dua ra truoc."""
    if p < 0.5:
        q = p / 0.5
        return lerp(stride, -stride, q), 0.0, 0.0
    q = (p - 0.5) / 0.5
    x = lerp(-stride, stride, smooth(q))
    y = math.sin(math.pi * q) * lift
    return x, y, math.sin(math.pi * q) * 18   # mui chan hoi nhac len khi buoc

# ------------------------------------------------------------------ animation
def walk_like(stride, lift, bob, lean, swing, dur, heavy=False):
    def fn(p):
        pose = {}
        lx, ly, lr = foot((p + 0.5) % 1, stride, lift)
        rx, ry, rr = foot(p, stride, lift)
        pose["IK-L"] = {"x": IK_L0 + lx, "y": ly, "r": lr}
        pose["IK-R"] = {"x": IK_R0 + rx, "y": ry, "r": rr}
        # nhun 2 lan / chu ky: thap nhat khi 2 chan cach xa nhau
        hy = -bob * abs(math.cos(tau(p)))
        sway = math.sin(tau(p) * 2) * 1.2
        tr = trunk_pose(pose, lean * .35 + sway * .3, lean * .35, lean * .3 + sway * .4, hip_y=hy, balo=math.sin(tau(p) * 2 + 1) * 3)
        a = math.sin(tau(p)) * swing
        if heavy:
            # khom lung, 2 tay buong xuong keo tui quang phia sau
            arms(pose, tr, 262 + a * .3, 268 + a * .3, 255 - a * .3, 262 - a * .3, head=6)
        else:
            # chay: khuyu tay gap ~80 do, vung manh truoc-sau nguoc pha chan
            fu, bu = 268 + a, 268 - a
            arms(pose, tr, fu, fu + 80 + a * .4, bu, bu + 80 - a * .4, head=-lean * .3)
        return pose
    return Anim(dur).build(fn)

def idle_fn(p):
    # giu idle goc cua ban ban nhung lap lai = so frame bake (dung de bake luon dong bo)
    return None

def jet_pose(p):
    pose = {}
    k = int(p * 9) % 3
    # lua jetpack: particle JetpackFlame trong Unity (khong bake vao sprite)
    f = math.sin(tau(p)); g = math.sin(tau(p) - 1.2)   # chan tre pha => dung dua
    pose["bone"] = {"y": 22 + f * 16}
    pose["IK-L"] = {"x": IK_L0 - 40 + g * 12, "y": 40 + g * 10, "r": -20 + g * 8}
    pose["IK-R"] = {"x": IK_R0 - 30 - g * 10, "y": 60 - g * 8, "r": -30 - g * 8}
    tr = trunk_pose(pose, -4 + f * 2, -4, -4 + f * 3, balo=12 + f * 3)
    # 2 tay dang ra giu thang bang, nhip theo than
    arms(pose, tr, 222 + g * 10, 250 + g * 14, 230 - g * 8, 262 - g * 10, head=8 + f * 4)
    pose["bone3"] = {"r": -16 + f * 6, "sx": 1, "sy": 0.6 + 0.12 * math.sin(tau(p) * 3)}
    return pose
JET_POSE = jet_pose

def jetpack():
    return Anim(0.9, keys=12).build(jet_pose)

def fall():
    """Roi tu do tu nhien (gan tu the idle): than hoi nghieng nhin xuong, 2 chan tha long lo lung mui chan chuc xuong, 2 tay dang nhe giu thang bang."""
    def fn(p):
        a = tau(p)
        f = math.sin(a + 0.4)
        g = math.cos(a + 0.4)
        pose = {
            "IK-L": {"x": IK_L0 - 20 + f * 4, "y": 26 + g * 4, "r": -28 + f * 3.5},
            "IK-R": {"x": IK_R0 + 14 - f * 3.5, "y": 64 - g * 4.5, "r": -22 - f * 3.5},
        }
        tr = trunk_pose(pose, -2.5 + f * 0.7, -2.5 + g * 0.5, -2.0 + f * 0.7, hip_x=3 + f * 1.5, hip_y=30 + g * 4, balo=10 + f * 3)
        arms(pose, tr, 218 + f * 4.5, 238 + f * 5.5 + g * 1.5, 286 - f * 4, 318 - f * 5 - g * 1.5, head=-8 + f * 1.5)
        return pose
    return Anim(0.4, keys=12).build(fn)

def run():
    """Chay co pha bay: moi chan cham dat 38% chu ky, con lai nhac len ra sau roi vut ra truoc."""
    S = 0.38
    def leg(p, stride, lift):
        if p < S:   # cham dat: truot ve sau deu (khop toc do than)
            q = p / S
            return lerp(stride, -stride * 1.1, q), 0.0, lerp(-6, 24, q)   # cuoi pha: kiem got day len
        q = (p - S) / (1 - S)
        x = lerp(-stride * 1.1, stride, smooth(q))
        # got hat len sau truoc (cao nhat som), roi dua dui ra truoc
        y = math.sin(math.pi * q) ** 0.7 * lift + max(0, math.sin(math.pi * q * 1.6)) * lift * .35
        return x, y, lerp(30, -10, q)
    def fn(p):
        pose = {}
        lx, ly, lr = leg((p + 0.5) % 1, 86, 92)
        rx, ry, rr = leg(p, 86, 92)
        pose["IK-L"] = {"x": IK_L0 + lx, "y": ly, "r": lr}
        pose["IK-R"] = {"x": IK_R0 + rx, "y": ry, "r": rr}
        c = math.cos(4 * math.pi * (p - S / 2))       # 1 = giua pha cham dat (thap nhat)
        hy = -26 * (0.5 + 0.5 * c) + 10
        tw = math.sin(tau(p))
        tr = trunk_pose(pose, -8 + tw * 2, -6 + c * 2, -6 - tw * 3, hip_y=hy, hip_x=tw * 4, balo=5 * c)
        a = math.sin(tau(p) + 0.3) * 58
        fu, bu = 272 + a, 272 - a
        arms(pose, tr, fu, fu + 85 + a * .35, bu, bu + 85 - a * .35, head=8 - c * 4)
        return pose
    return Anim(0.4, keys=16).build(fn)

def lerp_pose(a, b, t):
    """Noi suy 2 tu the (dict bone -> {r,x,y,sx,sy}); thieu thi coi nhu 0 (scale = 1)."""
    out = {}
    for bone in set(a) | set(b):
        if bone == "_slots": continue
        va, vb = a.get(bone, {}), b.get(bone, {})
        out[bone] = {}
        for k in set(va) | set(vb):
            d = 1.0 if k in ("sx", "sy") else 0.0
            out[bone][k] = lerp(va.get(k, d), vb.get(k, d), t)
    return out

def takeoff():
    """Lay da: nhun + keo tay ra sau -> bat len, 2 tay vung thang len dau -> khop dung frame dau anim bay."""
    def stand():
        pose = {"bone": {"y": 0}, "IK-L": {"x": IK_L0, "y": 0, "r": 0}, "IK-R": {"x": IK_R0, "y": 0, "r": 0}}
        tr = trunk_pose(pose, 0, 0, 0)
        return arms(pose, tr, 254, 283, 262, 290, head=0)
    def crouch():
        pose = {"bone": {"y": 0}, "IK-L": {"x": IK_L0 - 14, "y": 0, "r": 0}, "IK-R": {"x": IK_R0 + 14, "y": 0, "r": 0}}
        tr = trunk_pose(pose, -10, -8, -6, hip_y=-72, balo=-6)
        return arms(pose, tr, 228, 250, 236, 258, head=-8)        # tay keo ra sau lay da
    def launch():
        pose = {"bone": {"y": 34}, "IK-L": {"x": IK_L0 - 26, "y": 14, "r": -14}, "IK-R": {"x": IK_R0 - 18, "y": 28, "r": -20}}
        tr = trunk_pose(pose, 3, 2, 0, hip_y=10, balo=10)
        return arms(pose, tr, 468, 458, 478, 464, head=10)          # 2 tay vung thang len (+360: vung qua phia TRUOC)
    jet0 = JET_POSE(0.0)
    jet0.pop("_slots", None)
    keys = [(0.0, stand()), (0.42, crouch()), (0.72, launch()), (1.0, jet0)]
    def fn(p):
        for (ta, pa), (tb, pb) in zip(keys, keys[1:]):
            if p <= tb:
                return lerp_pose(pa, pb, smooth((p - ta) / (tb - ta)))
        return keys[-1][1]
    return Anim(0.24, keys=8, loop=False).build(fn)

def stop():
    """Dung sau khi chay: nguoi lao ve truoc qua da roi bat ve (1 lan)."""
    def fn(p):
        k = math.sin(math.pi * p) * (1 - p) * 1.6
        pose = {"IK-L": {"x": IK_L0 - 26 * (1 - p)}, "IK-R": {"x": IK_R0 + 30 * (1 - p)}}
        tr = trunk_pose(pose, -12 * k, -10 * k, -8 * k, hip_x=14 * k, hip_y=-18 * k, balo=8 * k)
        arms(pose, tr, 254 + 34 * k, 283 + 40 * k, 262 + 24 * k, 290 + 30 * k, head=-6 * k)
        return pose
    return Anim(0.3, keys=5, loop=False).build(fn)

def land():
    def fn(p):
        # nhun: xuong sau o frame 1 roi bat len
        k = math.sin(math.pi * min(1, p * 1.3)) * (1 - p * .3)
        pose = {"IK-L": {"x": IK_L0 - 22 * k, "y": 0}, "IK-R": {"x": IK_R0 + 18 * k, "y": 0}}
        tr = trunk_pose(pose, -10 * k, -8 * k, -6 * k, hip_y=-70 * k, balo=-6 * k)
        arms(pose, tr, 254 + 30 * k, 283 + 40 * k, 262 + 26 * k, 290 + 34 * k, head=-10 * k)
        return pose
    return Anim(0.25, keys=4, loop=False).build(fn)

def drill_anim(kind):
    """kind: side | down | up. May khoan rung + doi anh drill_a/drill_b de mui xoay."""
    def fn(p):
        pose = {}
        j = math.sin(tau(p) * 4)            # rung nhanh
        pose["_slots"] = {"drill": "drill_a" if int(p * 4) % 2 == 0 else "drill_b"}
        if kind == "side":
            pose["IK-L"] = {"x": IK_L0 - 28, "y": 0, "r": 0}
            pose["IK-R"] = {"x": IK_R0 + 22, "y": 0, "r": 0}
            tr = trunk_pose(pose, -6, -5, -4 + j * .6, hip_y=-14 + j * 1.5, hip_x=6)
            arms(pose, tr, 284 + j, 8 + j, 278 + j, 14 + j, drill=-4 + j * .8, head=4)
        elif kind == "down":
            pose["IK-L"] = {"x": IK_L0 - 34, "y": 0, "r": 0}
            pose["IK-R"] = {"x": IK_R0 + 30, "y": 0, "r": 0}
            tr = trunk_pose(pose, -8, -6, -4 + j * .6, hip_y=-26 + j * 1.5)
            arms(pose, tr, 296 + j, 278 + j, 288 + j, 284 + j, drill=270 + j * .8, head=-6)
        else:  # up
            pose["IK-L"] = {"x": IK_L0 - 10, "y": 0, "r": 0}
            pose["IK-R"] = {"x": IK_R0 + 8, "y": 0, "r": 0}
            tr = trunk_pose(pose, 4, 3, 3 + j * .6, hip_y=-6 + j * 1.5)
            arms(pose, tr, 50 + j, 88 + j, 250, 280, drill=90 + j * .8, head=10)
        return pose
    return Anim(0.333, keys=8).build(fn)

def hurt():
    def fn(p):
        k = 0.6 + 0.4 * p
        pose = {"IK-L": {"x": IK_L0 - 10 * k}, "IK-R": {"x": IK_R0 - 6 * k}}
        tr = trunk_pose(pose, 8 * k, 8 * k, 6 * k, hip_x=-10 * k, hip_y=-6 * k, balo=6 * k)
        arms(pose, tr, 250 + 40 * k, 290 + 50 * k, 255 + 30 * k, 290 + 40 * k, head=12 * k)
        return pose
    return Anim(0.2, keys=4, loop=False).build(fn)

def choke():
    """Ngat tho vi het oxy (4 frame loop): 2 tay om co/co ao mu giap, ngua dau tho doc va cui nguoi ho."""
    def pose_hunch():
        pose = {"IK-L": {"x": IK_L0 - 18, "y": 0, "r": -3}, "IK-R": {"x": IK_R0 + 22, "y": 0, "r": 2}}
        tr = trunk_pose(pose, -6, -6, -5, hip_x=-2, hip_y=-24, balo=-6)
        return arms(pose, tr, 308, 46, 18, 156, head=-4)
    def pose_gasp():
        pose = {"IK-L": {"x": IK_L0 - 25, "y": 0, "r": -5}, "IK-R": {"x": IK_R0 + 26, "y": 9, "r": 14}}
        tr = trunk_pose(pose, 0, 2, 5, hip_x=-12, hip_y=-6, balo=-14)
        return arms(pose, tr, 320, 60, 26, 166, head=26)
    def pose_spasm():
        pose = {"IK-L": {"x": IK_L0 - 14, "y": 0, "r": 3}, "IK-R": {"x": IK_R0 + 26, "y": 0, "r": 0}}
        tr = trunk_pose(pose, -11, -10, -8, hip_x=6, hip_y=-44, balo=6)
        return arms(pose, tr, 296, 34, 8, 144, head=-16)
    def pose_wheeze():
        pose = {"IK-L": {"x": IK_L0 - 24, "y": 5, "r": -10}, "IK-R": {"x": IK_R0 + 16, "y": 0, "r": 4}}
        tr = trunk_pose(pose, -3, -3, -1, hip_x=-8, hip_y=-15, balo=-10)
        return arms(pose, tr, 316, 54, 22, 162, head=14)
    k0, k1, k2, k3 = pose_hunch(), pose_gasp(), pose_spasm(), pose_wheeze()
    keys = [(0.0, k0), (0.25, k1), (0.50, k2), (0.75, k3), (1.0, k0)]
    def fn(p):
        for (ta, pa), (tb, pb) in zip(keys, keys[1:]):
            if p <= tb + 1e-6:
                return lerp_pose(pa, pb, smooth(max(0.0, min(1.0, (p - ta) / (tb - ta)))))
        return k0
    return Anim(0.5, keys=16, loop=True).build(fn)

def death():
    def fn(p):
        q = smooth(min(1, p * 1.15))
        pose = {"bone2": {"r": 82 * q, "x": 230 * q, "y": 150 * q + 60 * q * (1 - q) * 4}}
        pose["IK-L"] = {"x": IK_L0 + 10 * q, "y": 0}
        pose["IK-R"] = {"x": IK_R0 + 20 * q, "y": 10 * q}
        tr = trunk_pose(pose, 4 * q, 4 * q, 4 * q)
        arms(pose, tr, 254 + 40 * q, 283 + 50 * q, 262 + 20 * q, 290 + 30 * q, head=14 * q)
        return pose
    return Anim(0.8, keys=8, loop=False).build(fn)

def main():
    make_drill_parts()
    data = {
        "bones": [{"name": "drill", "parent": FRONT_FORE, "x": 84, "y": 0}],
        "slots": [{"name": "drill", "bone": "drill", "_insertBefore": "canh tay L Copy 2"}],
        "attachments": {"drill": {"drill_a": dict(DRILL_ATT), "drill_b": dict(DRILL_ATT)}},
        "animations": {
            "walk": run(),
            "stop": stop(),
            "takeoff": takeoff(),
            "fall": fall(),
            "land": land(),
            "carry": walk_like(stride=28, lift=18, bob=10, lean=-30, swing=6, dur=0.8, heavy=True),
            "jetpack": jetpack(),
            "drill": drill_anim("side"),
            "drill_down": drill_anim("down"),
            "drill_up": drill_anim("up"),
            "hurt": hurt(),
            "choke": choke(),
            "death": death(),
        },
        "_meta": {"hurt": {"loop": False}, "land": {"loop": False}, "stop": {"loop": False}, "takeoff": {"loop": False}, "death": {"loop": False, "offsetX": -40}, "drill": {"offsetX": -40}},
    }
    json.dump(data, open(os.path.join(SRC, "player_anims.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("ok", list(data["animations"]))

if __name__ == "__main__":
    main()
