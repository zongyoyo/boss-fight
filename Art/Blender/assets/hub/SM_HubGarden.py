"""
休息區西側的村長菜園：四種菜畦、裝南瓜的手推車、曬衣繩。

座標照 Unity 站點本地想（hub.U），軸心在地面中心。菜畦 3.0 × 1.15 m，長邊沿 X；碰撞由 HubSceneryBuilder 照模型的外框加。
"""
import importlib
import math
import os
import sys

from mathutils import Vector

_HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (os.path.join(_HERE, "..", "..", "lib"), _HERE):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import lowpoly_kit as kit  # noqa: E402
import hub_common as hub  # noqa: E402

importlib.reload(kit)
importlib.reload(hub)

U = hub.U
SEED = 2312
BED = (3.0, 1.15)
SOIL = 0.17


def bed(bm, rng):
    """木板圍的菜畦：四邊木板、四角短樁、三條隆起的土壟。"""
    w, d = BED
    for z in (-d / 2, d / 2):
        hub.box(bm, (w, 0.2, 0.06), (0, 0, z), cell=hub.tone(rng, "plank"), base=True, rng=rng, jitter=0.015)
    for x in (-w / 2, w / 2):
        hub.box(bm, (0.06, 0.2, d), (x, 0, 0), cell=hub.tone(rng, "plank"), base=True, rng=rng, jitter=0.015)
        for z in (-d / 2, d / 2):
            hub.box(bm, (0.1, 0.28, 0.1), (x, 0, z), cell="plank_dark.m", base=True, rng=rng, jitter=0.02)
    hub.box(bm, (w - 0.06, 0.12, d - 0.06), (0, 0, 0), cell="mud.m", base=True)
    for i in range(2):
        z = (i - 0.5) * 0.52
        hub.plate(bm, [(-0.2, 0.1), (0.2, 0.1), (0.1, SOIL), (-0.1, SOIL)], -w / 2 + 0.08, w / 2 - 0.08,
                  lambda u, v, s, z=z: U(s, v, z + u), "earth.d")


def leaf(bm, base, yaw, length, width, lift, cell, droop=0.0):
    """一片折起來的葉子：根部 → 中段（最寬）→ 葉尖；兩面都有面（薄片拉一點厚度）。"""
    a = math.radians(yaw)
    out = Vector((math.sin(a), 0, math.cos(a)))
    side = Vector((math.cos(a), 0, -math.sin(a)))
    b = Vector(base)
    mid = b + out * length * 0.55 + Vector((0, lift, 0))
    tip = b + out * length + Vector((0, lift * (1.15 - droop), 0))
    pts = [b, mid + side * width / 2, tip, mid - side * width / 2]
    up = Vector((0, 0.012, 0))
    top = [bm.verts.new(U(*(p + up))) for p in pts]
    low = [bm.verts.new(U(*(p - up))) for p in pts]
    faces = [bm.faces.new((top[0], top[1], top[2])), bm.faces.new((top[0], top[2], top[3])),
             bm.faces.new((low[0], low[2], low[1])), bm.faces.new((low[0], low[3], low[2]))]
    faces += [bm.faces.new((top[i], low[i], low[(i + 1) % 4], top[(i + 1) % 4])) for i in range(4)]
    hub.paint(bm, faces, cell)


def rows(rng, step, margin=0.25):
    x = -BED[0] / 2 + margin
    while x <= BED[0] / 2 - margin + 0.01:
        for z in (-0.26, 0.26):
            yield x + rng.uniform(-0.04, 0.04), z + rng.uniform(-0.03, 0.03)
        x += step


def bed_cabbage(bm, rng):
    bed(bm, rng)
    for x, z in rows(rng, 0.42):
        s = rng.uniform(0.85, 1.15)
        kit.add_icosphere(bm, 0.115 * s, 1, location=U(x, SOIL + 0.09 * s, z), scale=(1, 1, 0.85), cell="sapling_leaf.l", rng=rng, jitter=0.06)
        turn = rng.uniform(0, 60)
        for k in range(6):
            leaf(bm, (x, SOIL, z), turn + 60 * k, 0.24 * s, 0.2 * s, 0.09 * s, rng.choice(("grass.l", "grass.m", "sapling_leaf.m")), droop=0.3)


def bed_carrot(bm, rng):
    bed(bm, rng)
    for x, z in rows(rng, 0.28):
        kit.add_prism(bm, 6, 0.045, 0.05, location=U(x, SOIL - 0.01, z), radius_top=0.03, cell="leaf_autumn.m")
        turn = rng.uniform(0, 72)
        for k in range(5):
            leaf(bm, (x, SOIL + 0.02, z), turn + 72 * k, rng.uniform(0.09, 0.15), 0.06, rng.uniform(0.18, 0.28), rng.choice(("stem.m", "stem.l", "leaf.l")))


def pumpkin(bm, rng, pos, r):
    x, y, z = pos
    turn = rng.uniform(0, 60)
    for k in range(6):
        a = math.radians(turn + 60 * k)
        kit.add_icosphere(bm, r * 0.62, 1, location=U(x + math.sin(a) * r * 0.46, y + r * 0.62, z + math.cos(a) * r * 0.46), scale=(1, 1, 1.05),
                          cell="leaf_autumn.l" if k % 2 else "leaf_autumn.m")
    kit.add_prism(bm, 5, r * 0.14, r * 0.42, location=U(x, y + r * 1.12, z), rotation=(rng.uniform(-14, 14), rng.uniform(-14, 14), 0), radius_top=r * 0.1, cell="stem.d")


def bed_pumpkin(bm, rng):
    bed(bm, rng)
    for x, z, r in ((-1.1, 0.12, 0.2), (-0.35, -0.2, 0.25), (0.45, 0.18, 0.21), (1.1, -0.14, 0.23)):
        pumpkin(bm, rng, (x, SOIL - 0.03, z), r)
        for k in range(4):
            leaf(bm, (x + rng.uniform(-0.2, 0.2), SOIL, z + rng.uniform(-0.15, 0.15)), rng.uniform(0, 360), 0.32, 0.28, 0.13, rng.choice(("leaf.l", "leaf.m", "grass.m")), droop=0.4)
    vine = [Vector(U(-1.35 + 0.3 * i, SOIL + 0.03 + 0.03 * (i % 2), 0.12 * math.sin(i * 1.4))) for i in range(10)]
    kit.add_tube(bm, vine, [0.018] * len(vine), sides=4, cell="stem.d")


def bed_flower(bm, rng):
    bed(bm, rng)
    for x, z in rows(rng, 0.23, 0.2):
        h = rng.uniform(0.2, 0.36)
        kit.add_prism(bm, 4, 0.014, h, location=U(x, SOIL - 0.02, z), cell="stem.m")
        head = rng.choice(("flower_yellow.m", "flower_white.m", "tongue.m", "cloth_red.l", "flower_yellow.l"))
        petals = 5
        turn = rng.uniform(0, 72)
        for k in range(petals):
            leaf(bm, (x, SOIL + h - 0.02, z), turn + 72 * k, 0.09, 0.075, 0.025, head)
        kit.add_prism(bm, 5, 0.026, 0.025, location=U(x, SOIL + h - 0.015, z), cell="daisy_center.m" if head != "flower_yellow.m" else "bark.m")
        for k in range(2):
            leaf(bm, (x, SOIL, z), rng.uniform(0, 360), 0.13, 0.06, 0.08, "stem.l", droop=0.2)


def cart(bm, rng):
    """手推車：斜底的木車斗、兩個有輻條的木輪、兩根握把、一根撐腳，車斗裡堆南瓜與高麗菜。"""
    for i in range(4):
        hub.box(bm, (0.2, 0.05, 1.3), (-0.31 + 0.207 * i, 0.5, 0), cell=hub.tone(rng, "plank"), base=True, rng=rng, jitter=0.01)
    for x in (-0.44, 0.44):
        for k in range(2):
            hub.box(bm, (0.05, 0.15, 1.34), (x, 0.55 + 0.165 * k, 0), cell=hub.tone(rng, "plank"), base=True, rng=rng, jitter=0.01)
        for z in (-0.6, 0.6):
            hub.box(bm, (0.07, 0.38, 0.07), (x * 1.08, 0.5, z), cell="plank_dark.m", base=True)
        kit.add_tube(bm, [Vector(U(x * 0.8, 0.5, -0.6)), Vector(U(x * 0.85, 0.62, -1.35))], [0.035, 0.028], sides=5, cell="plank_dark.m")
        # 輪子：八段輪圈、四根輻條、輪轂
        cx, cy, cz, r = x * 1.32, 0.36, 0.12, 0.36
        for k in range(8):
            a0, a1 = math.radians(45 * k), math.radians(45 * k + 45)
            pts = [(q * math.cos(t), q * math.sin(t)) for q, t in ((r - 0.075, a0), (r, a0), (r, a1), (r - 0.075, a1))]
            hub.plate(bm, pts, -0.035, 0.035, lambda u, v, w: U(cx + w, cy + v, cz + u), "plank_dark.m" if k % 2 else "plank_dark.l")
        for k in range(4):
            a = math.radians(45 * k + 22)
            kit.add_tube(bm, [Vector(U(cx, cy - math.sin(a) * (r - 0.05), cz - math.cos(a) * (r - 0.05))),
                              Vector(U(cx, cy + math.sin(a) * (r - 0.05), cz + math.cos(a) * (r - 0.05)))], [0.022, 0.022], sides=4, cell="plank.m")
    kit.add_tube(bm, [Vector(U(-0.68, 0.36, 0.12)), Vector(U(0.68, 0.36, 0.12))], [0.045, 0.045], sides=6, cell="iron.m")
    hub.box(bm, (0.8, 0.3, 0.05), (0, 0.55, 0.66), cell="plank.m", base=True, rng=rng, jitter=0.01)
    hub.box(bm, (0.07, 0.5, 0.07), (0, 0, -0.58), cell="plank_dark.d", base=True)
    for x, y, z, r in ((-0.2, 0.55, 0.35, 0.22), (0.2, 0.55, 0.38, 0.19), (0.02, 0.55, -0.05, 0.24), (-0.22, 0.55, -0.4, 0.18), (0.05, 0.86, 0.28, 0.17)):
        pumpkin(bm, rng, (x, y, z), r)
    for x, z in ((0.27, -0.3), (0.2, -0.52)):
        kit.add_icosphere(bm, 0.13, 1, location=U(x, 0.68, z), cell="sapling_leaf.m", rng=rng, jitter=0.08)


def clothesline(bm, rng):
    """兩根木樁拉一條繩，掛著床單、上衣、圍巾與毛巾；布的下緣往同一邊被風吹起。"""
    half, top = 1.7, 1.95
    for x in (-half, half):
        kit.add_prism(bm, 6, 0.06, top + 0.12, location=U(x, 0, 0), radius_top=0.05, cell="bark.m", rng=rng, jitter=0.04)
        hub.box(bm, (0.06, 0.06, 0.5), (x, top - 0.02, 0), cell="bark.d")
    def sag(x):
        return top - 0.16 * (1 - (x / half) ** 2)
    line = [Vector(U(-half + 2 * half * i / 10, sag(-half + 2 * half * i / 10), 0)) for i in range(11)]
    kit.add_tube(bm, line, [0.012] * 11, sides=4, cell="rope.l")
    for x0, x1, drop, cell in ((-1.45, -0.62, 1.1, "paper.m"), (-0.48, 0.1, 0.72, "cloth_blue.l"), (0.24, 0.46, 0.95, "cloth_red.m"), (0.62, 1.4, 0.8, "dog_cream.m")):
        n = 3
        for i in range(n):
            a, b = x0 + (x1 - x0) * i / n, x0 + (x1 - x0) * (i + 1) / n
            fold = 0.05 if i % 2 else -0.05
            levels = 3
            for j in range(levels):
                v0, v1 = j / levels, (j + 1) / levels
                def q(x, v, edge):
                    return Vector((x, sag(x) - drop * v, 0.22 * v * v + (fold if edge else -fold) * v))
                quad = [q(a, v0, 0), q(b, v0, 1), q(b, v1, 1), q(a, v1, 0)]
                front = [bm.verts.new(U(*(p + Vector((0, 0, 0.01))))) for p in quad]
                rear = [bm.verts.new(U(*(p - Vector((0, 0, 0.01))))) for p in quad]
                faces = [bm.faces.new((front[0], front[1], front[2])), bm.faces.new((front[0], front[2], front[3])),
                         bm.faces.new((rear[0], rear[2], rear[1])), bm.faces.new((rear[0], rear[3], rear[2]))]
                faces += [bm.faces.new((front[k], rear[k], rear[(k + 1) % 4], front[(k + 1) % 4])) for k in range(4)]
                hub.paint(bm, faces, cell if i % 2 else cell[:-1] + ("l" if cell[-1] == "m" else "m"))
        for x in (x0 + 0.05, x1 - 0.05):
            hub.box(bm, (0.03, 0.09, 0.04), (x, sag(x), 0), cell="wood_cut.m")


MODELS = {
    "SM_GardenBed_A": (bed_cabbage, (300, 2200)),
    "SM_GardenBed_B": (bed_carrot, (300, 1800)),
    "SM_GardenBed_C": (bed_pumpkin, (300, 2600)),
    "SM_GardenBed_D": (bed_flower, (300, 3000)),
    "SM_Cart": (cart, (300, 3200)),
    "SM_Clothesline": (clothesline, (100, 700)),
}


def build(name, fn, budget, seed):
    rng = hub.rng_for(seed)
    col = kit.begin(name)
    bm = kit.new_bmesh()
    fn(bm, rng)
    return hub.export(name, [hub.make(name, bm, col)], budget)


result = {name: build(name, fn, budget, SEED + i) for i, (name, (fn, budget)) in enumerate(MODELS.items())}

if __name__ == "__main__":
    import json
    print("RESULT_JSON " + json.dumps(result, default=str, ensure_ascii=False))
