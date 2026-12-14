"""
Anim bo sung cho rig nhin ngang (ArtSource/spine_side/move 12.json) -> side_anims.json.
Rig cua ban da co: run, fly, fly up/down, fly drill, fly up/down drill, jump...
O day them: idle, fall (fly down tat lua), drill (khoan ngang tren dat, tat lua), land, stop, hurt, death.

    python Tools/spine_author_side.py && python Tools/spine_bake.py --rig side
"""
import copy, json, math, os, sys
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from spine_author_anims import Anim, tau, smooth

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SRC = os.path.join(ROOT, "ArtSource", "spine_side")
RIG = json.load(open(os.path.join(SRC, "move 12.json"), encoding="utf-8"))
FLAMES = {"lua ngoai 1", "lua giua 1", "lua trong 1"}

def no_flame(name):
    a = copy.deepcopy(RIG["animations"][name])
    a["slots"] = {k: v for k, v in a.get("slots", {}).items() if k not in FLAMES}
    if not a["slots"]: a.pop("slots")
    return a

def run_strong():
    """Run cua ban, khuech dai: tay vung manh hon, goi nhac cao, nhun sau, nguoi do ve truoc."""
    a = copy.deepcopy(RIG["animations"]["run"])
    gain_rot = {"canh tay truoc": 1.7, "canh tay sau": 1.7, "cang tay truoc": 1.3, "cang tay sau": 1.3,
                "hip4": 1.6, "hip3": 1.5, "balo": 2.0}
    for bone, tl in a["bones"].items():
        for k in tl.get("rotate", []):
            if "angle" in k: k["angle"] = round(k["angle"] * gain_rot.get(bone, 1), 2)
        for k in tl.get("translate", []):
            if bone == "hip": k["y"] = round(k.get("y", 0) * 1.9, 2)
            if bone.startswith("IK-"):
                k["x"] = round(k.get("x", 0) * 1.15, 2); k["y"] = round(k.get("y", 0) * 1.35, 2)
    # nguoi do ve truoc them
    a["bones"].setdefault("hip2", {})["rotate"] = [{"angle": -6}]
    return a

def idle():
    def fn(p):
        b = math.sin(tau(p)); c = math.sin(tau(p) - .8)
        return {"hip": {"y": -5 + b * 5}, "hip3": {"r": b * 1.5}, "hip4": {"r": c * 1.2},
                "head": {"r": -c * 2}, "tay truoc": {"r": c * 3}, "tay sau": {"r": c * 2.5},
                "balo": {"r": c * 1.5}}
    return Anim(1.6, keys=16).build(fn)

def land():
    def fn(p):
        k = math.sin(math.pi * min(1, 0.35 + p)) * (1 - p * .4)
        return {"hip": {"y": -60 * k, "x": 6 * k}, "hip2": {"r": -8 * k}, "hip3": {"r": -6 * k},
                "head": {"r": 6 * k}, "tay truoc": {"r": 22 * k}, "tay sau": {"r": 16 * k}}
    return Anim(0.25, keys=4, loop=False).build(fn)

def stop():
    def fn(p):
        k = math.sin(math.pi * p) * (1 - p) * 1.6
        return {"hip": {"x": 14 * k, "y": -14 * k}, "hip2": {"r": -9 * k}, "hip3": {"r": -8 * k},
                "head": {"r": 5 * k}, "tay truoc": {"r": 30 * k}, "tay sau": {"r": 24 * k}}
    return Anim(0.3, keys=5, loop=False).build(fn)

def hurt():
    def fn(p):
        k = 0.6 + 0.4 * p
        return {"hip": {"x": -12 * k, "y": -6 * k}, "hip2": {"r": 8 * k}, "hip3": {"r": 8 * k},
                "head": {"r": 14 * k}, "tay truoc": {"r": -30 * k}, "tay sau": {"r": -24 * k}}
    return Anim(0.2, keys=4, loop=False).build(fn)

def death():
    def fn(p):
        q = smooth(min(1, p * 1.15))
        return {"root": {"r": 82 * q, "x": 230 * q, "y": 150 * q + 60 * q * (1 - q) * 4},
                "hip3": {"r": 6 * q}, "head": {"r": 14 * q},
                "tay truoc": {"r": -40 * q}, "tay sau": {"r": -25 * q}}
    return Anim(0.8, keys=8, loop=False).build(fn)

def main():
    data = {
        "animations": {
            "idle": idle(),
            "run_strong": run_strong(),
            "fall": no_flame("fly down"),
            "drill": no_flame("fly drill"),
            "land": land(), "stop": stop(), "hurt": hurt(), "death": death(),
        },
        "_meta": {k: {"loop": False} for k in ("land", "stop", "hurt", "death")},
    }
    data["_meta"]["death"]["offsetX"] = -40
    json.dump(data, open(os.path.join(SRC, "side_anims.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    print("ok", list(data["animations"]))

if __name__ == "__main__":
    main()
