"""
競技場撞牆圈的模組 SM_Rim_<種類>_<變體>（ART_STYLE「競技場：風雨交加的黑暗森林」的撞牆圈 Arena_RimWall）。

場地外緣（半徑 12 m）的外觀，Builder 沿半徑排成一圈、彼此稍微重疊：
- Ruin：古老祭壇的圍牆，切割過的大石塊砌的，塌得只剩幾層，柱頂是跟召喚石柱一樣的貓耳，被樹根纏住。
- Root：互相絞在一起、鑽進鑽出地面的巨根，幾根斷掉的往上翹。
- Rock：一叢尖銳的斜岩片。
- Log：被風連根拔起的大樹，一頭是翻起來的根盤，一頭是折斷的木刺。
碰撞仍是 Builder 的隱形外牆（ArenaWall 層），模組本身沒有碰撞，所以：
- 模組的「內面」對著場地中央（Blender −Y，Unity +Z），內面不超過 y = 0（玩家可以走到牆邊，模型不能伸進場地）。
- 本體往後（+Y）長，深約 2–3 m；寬約 4–5 m（沿圓周）；高約 2–4 m。軸心在內面底邊的中點。
"""
import importlib
import math
import os
import random
import sys

from mathutils import Vector

_LIB = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "lib")
if _LIB not in sys.path:
    sys.path.insert(0, _LIB)
import lowpoly_kit as kit  # noqa: E402
import forest_kit as forest  # noqa: E402

importlib.reload(kit)
importlib.reload(forest)

UP = forest.UP
BUDGET = (300, 1500)


def creeper(bm, rng, pts, radius, count=8):
    """貼著東西爬的樹根，兩端收尖。"""
    path = forest.curve(pts, count)
    forest.bark(bm, rng, path, forest.lerp_list([0.0, radius, radius, radius * 0.7, 0.0], count), sides=5, moss=0.3)


def ears(bm, rng, x, y, z, w, broken):
    """柱頂的一對貓耳（跟召喚石柱同一個造型），broken 那一側斷了。"""
    for side in (-1, 1):
        h = w * (0.35 if side == broken else 1.0)
        base = [Vector((x + side * w * a, y + b, z)) for a, b in ((0.08, -w * 0.42), (0.52, -w * 0.4), (0.5, w * 0.36), (0.1, w * 0.4))]
        tip = Vector((x + side * w * 0.42, y, z + h))
        verts = [bm.verts.new(p) for p in base]
        top = [bm.verts.new(tip + (p - sum(base, Vector()) / 4) * (0.5 if side == broken else 0.08)) for p in base]
        faces = [bm.faces.new(top)] + [bm.faces.new((verts[k], verts[(k + 1) % 4], top[(k + 1) % 4], top[k])) for k in range(4)]
        forest.stone(bm, faces, rng, 0.4)


def build_ruin(seed, columns, pillar):
    """columns：每一段的 (x, 寬, 剩下幾層)；pillar：(x, 高, 斷的是哪一側的耳朵) 或 None。"""
    rng, bm = random.Random(seed), kit.new_bmesh()
    forest.bank(bm, rng, 2.7, 1.5, 0.75, 1.75)
    course = 0.78
    for x, w, levels in columns:
        for k in range(levels):
            z = course * (k + 0.5) - 0.12
            tilt = rng.uniform(-2, 2) if k < levels - 1 else rng.uniform(-9, 9)
            forest.block(bm, rng, (w * rng.uniform(0.94, 1.0), rng.uniform(1.0, 1.25), course * 0.97), (x + rng.uniform(-0.05, 0.05), 0.85 + rng.uniform(-0.06, 0.12), z),
                         (rng.uniform(-3, 3), tilt * 0.6, tilt), moss=0.8 if k == levels - 1 else 0.3)
    if pillar:
        x, h, broken = pillar
        forest.block(bm, rng, (1.5, 1.5, 0.6), (x, 1.0, 0.2), (0, 0, rng.uniform(-4, 4)))
        forest.block(bm, rng, (1.12, 1.12, h), (x, 1.0, 0.4 + h / 2), (0, rng.uniform(-3, 3), rng.uniform(-4, 4)), chip=0.05, moss=0.2)
        forest.block(bm, rng, (1.4, 1.35, 0.34), (x, 1.0, 0.5 + h), (0, rng.uniform(-3, 3), rng.uniform(-4, 4)), chip=0.04, moss=0.4)
        ears(bm, rng, x, 1.0, 0.62 + h, 1.05, broken)
    # 塌下來的石塊：堆在牆腳與牆後
    for _ in range(4):
        x = rng.uniform(-2.2, 2.2)
        s = rng.uniform(0.5, 0.85)
        forest.block(bm, rng, (s * 1.3, s, s * 0.8), (x, rng.choice((0.5, 2.0, 2.3)), s * 0.25), (rng.uniform(-25, 25), rng.uniform(-25, 25), rng.uniform(0, 180)), moss=0.5)
    # 從牆後翻過來抓住石塊的樹根
    for x in (rng.uniform(-1.7, -0.6), rng.uniform(0.6, 1.7)):
        top = course * max(l for cx, w, l in columns if abs(cx - x) <= w) if any(abs(cx - x) <= w for cx, w, l in columns) else 1.4
        s = rng.choice((-1, 1))
        creeper(bm, rng, [(x + s * 0.7, 2.6, -0.2), (x + s * 0.4, 1.9, top * 0.7), (x, 1.0, top + 0.05), (x - s * 0.25, 0.26, top * 0.55), (x - s * 0.8, 0.3, 0.0)], rng.uniform(0.17, 0.26))
        forest.drape(bm, rng, Vector((x + 0.3, 0.42, top)), rng.uniform(0.5, 0.9))
    return bm


def build_root(seed, humps, claws):
    """humps：每條巨根的 (起點 x, 終點 x, 高, 深, 粗)。"""
    rng, bm = random.Random(seed), kit.new_bmesh()
    forest.bank(bm, rng, 2.8, 1.6, 1.55, 2.0)
    for x0, x1, h, y, r in humps:
        mid = (x0 + x1) / 2 + rng.uniform(-0.4, 0.4)
        pts = forest.curve([(x0, y + 0.3, -0.5), (x0 * 0.72 + x1 * 0.28, y - 0.15, h * 0.72), (mid, y + 0.1, h), (x0 * 0.25 + x1 * 0.75, y + 0.25, h * 0.55), (x1, y - 0.1, -0.5)], 9)
        radii = forest.lerp_list([r * 0.75, r, r * 1.05, r * 0.85, r * 0.5], 9)
        forest.bark(bm, rng, pts, radii, sides=8, moss=0.45)
        # 絞在它身上的細根
        turn, phase = rng.choice((-1, 1)) * rng.uniform(260, 380), rng.uniform(0, 360)
        wrap = []
        for i, (p, q) in enumerate(zip(pts, radii)):
            a = math.radians(phase + turn * i / 8)
            wrap.append(p + Vector((0, math.cos(a), math.sin(a))) * q * 0.98)
        forest.bark(bm, rng, wrap, [q * 0.36 for q in radii], sides=5, moss=0.3)
        # 往前爬進場地邊的小根
        k = rng.randint(2, 6)
        s = rng.choice((-1, 1))
        creeper(bm, rng, [pts[k], pts[k] + Vector((s * 0.3, -0.45, -radii[k] - 0.1)), Vector((pts[k].x + s * 0.8, 0.35, 0.18)), Vector((pts[k].x + s * 1.6, 0.18, -0.12))], r * 0.4, 6)
        if rng.random() < 0.8:
            forest.drape(bm, rng, pts[4] - UP * radii[4] * 0.6 + Vector((0, -radii[4] * 0.6, 0)), rng.uniform(0.5, 0.9))
    # 斷掉往上翹的根：尖尖的剪影
    for x, y, h, lean in claws:
        pts = forest.curve([(x, y, 0.2), (x + lean * 0.3, y - 0.1, h * 0.45), (x + lean * 0.5, y, h * 0.8), (x + lean * 1.3, y - 0.05, h)], 6)
        forest.bark(bm, rng, pts, forest.lerp_list([0.4, 0.3, 0.19, 0.0], 6), sides=6, moss=0.25)
    # 樹根間的菇
    for _ in range(5):
        x, z = rng.uniform(-1.9, 1.9), rng.uniform(0.25, 0.9)
        kit.add_prism(bm, 6, rng.uniform(0.14, 0.26), 0.13, location=(x, 0.35 + z * 0.35, z), rotation=(rng.uniform(-12, 4), 0, 0), radius_top=0.05, cell=rng.choice(["ghost.d", "sand.d"]), rng=rng, jitter=0.1)
    return bm


def build_rock(seed, shards):
    """shards：(x, y, 半徑, 高, 往旁邊歪多少)。"""
    rng, bm = random.Random(seed), kit.new_bmesh()
    forest.bank(bm, rng, 2.6, 1.5, 0.8, 1.8)
    for x, y, r, h, lean in shards:
        forest.shard(bm, rng, (x, y, -0.35), r, h + 0.35, (lean, rng.uniform(0.05, 0.35)), sides=rng.choice((5, 5, 6)))
    for _ in range(5):
        s = rng.uniform(0.25, 0.45)
        _, faces = kit.add_rock(bm, s, rng, location=(rng.uniform(-2.1, 2.1), rng.uniform(0.5, 0.8), s * 0.3), cuts=2, cell="stone.m", subdivisions=0)
        forest.stone(bm, faces, rng, 0.4)
    creeper(bm, rng, [(-1.9, 2.0, -0.1), (-0.9, 1.0, 1.0), (0.1, 0.55, 0.75), (1.0, 0.45, 0.5), (1.9, 0.3, -0.1)], 0.2, 9)
    return bm


def build_log(seed):
    rng, bm = random.Random(seed), kit.new_bmesh()
    forest.bank(bm, rng, 2.6, 1.4, 0.7, 1.8)
    r = 0.82
    pts = forest.curve([(-1.75, 1.35, 1.25), (-0.6, 1.25, 1.02), (0.8, 1.15, 0.86), (2.0, 1.1, 0.72)], 6)
    radii = forest.lerp_list([r * 1.12, r, r * 0.92, r * 0.8], 6)
    forest.bark(bm, rng, pts, radii, sides=9, moss=0.55)
    # 樹皮的稜
    for k in range(5):
        a = math.tau * (k + rng.uniform(-0.2, 0.2)) / 5
        forest.bark(bm, rng, [p + Vector((0, math.cos(a + i * 0.12), math.sin(a + i * 0.12))) * q * 0.97 for i, (p, q) in enumerate(zip(pts, radii))],
                    [0.12, 0.17, 0.15, 0.13, 0.1, 0.0], sides=4, moss=0.4)
    # 折斷的那一頭
    forest.splinters(bm, rng, pts[-1], pts[-1] - pts[-2], radii[-1], 11, 1.15, cell="wood_cut.d")
    forest.splinters(bm, rng, pts[-1], pts[-1] - pts[-2], radii[-1] * 0.5, 5, 0.75, cell="wood_cut.m")
    # 翻起來的根盤：黏著土的圓盤，外圈的根往四面八方張開
    hub = pts[0] + Vector((-0.25, 0, 0.1))
    _, faces = kit.add_rock(bm, 1.15, rng, location=(0, 0, 0), squash=1.0, cuts=1, cell="mud.m", jitter=0.14)
    verts = {v for f in faces for v in f.verts}
    for v in verts:
        v.co = hub + Vector((v.co.x * 0.42, v.co.y * 1.0, v.co.z * 1.08))
    kit.shade_faces(bm, faces, "mud", up=0.6, down=-0.3)
    for k in range(11):
        a = math.tau * (k + rng.uniform(-0.3, 0.3)) / 11
        d = Vector((0, math.cos(a), math.sin(a)))
        if d.z < -0.55:
            continue
        n = rng.uniform(1.5, 2.3)
        forest.bark(bm, rng, forest.curve([hub + d * 0.4 + Vector((0.2, 0, 0)), hub + d * n * 0.6 + Vector((-0.25, 0, 0)), hub + d * n + Vector((rng.uniform(-0.8, -0.2), 0, rng.uniform(-0.3, 0.3)))], 4),
                    [0.27, 0.21, 0.13, 0.0], sides=5, moss=0.15)
    # 斷枝
    forest.claw(bm, rng, pts[2] + UP * 0.5, Vector((0.35, 0.5, 1.0)), 2.0, 0.24, forks=2)
    return bm


MODULES = {
    "Ruin_A": lambda: build_ruin(431, [(-1.75, 1.2, 2), (-0.6, 1.15, 3), (1.95, 1.0, 1)], (0.7, 2.5, 1)),
    "Ruin_B": lambda: build_ruin(442, [(-1.9, 0.95, 1), (-0.85, 1.2, 2), (0.35, 1.2, 4), (1.5, 1.15, 3)], None),
    "Root_A": lambda: build_root(401, [(-2.5, 1.5, 2.5, 1.35, 0.5), (-1.3, 2.6, 1.75, 0.8, 0.42), (-2.2, 0.4, 1.3, 0.62, 0.32)], [(1.3, 1.9, 3.6, 0.7), (-1.6, 2.0, 2.9, -0.6)]),
    "Root_B": lambda: build_root(412, [(-2.4, 2.3, 2.0, 1.5, 0.56), (-0.4, 2.5, 1.45, 0.75, 0.36), (-2.5, 0.2, 1.7, 0.85, 0.4)], [(-0.5, 2.2, 3.5, 0.5), (1.6, 1.9, 2.6, 0.7), (-1.9, 1.9, 2.4, -0.5)]),
    "Rock_A": lambda: build_rock(421, [(0.1, 1.55, 0.95, 3.7, 0.3), (-1.0, 1.35, 0.75, 2.5, -0.35), (1.15, 1.25, 0.7, 2.1, 0.5), (-1.9, 1.3, 0.6, 1.5, -0.4), (0.45, 0.85, 0.5, 1.35, 0.1), (2.0, 1.3, 0.5, 1.15, 0.35)]),
    "Rock_B": lambda: build_rock(427, [(-0.8, 1.6, 0.9, 2.9, -0.5), (0.5, 1.6, 0.85, 2.3, 0.35), (1.6, 1.4, 0.75, 3.1, 0.7), (-1.9, 1.3, 0.6, 1.7, -0.5), (-0.1, 0.8, 0.5, 1.2, 0.0)]),
    "Log_A": lambda: build_log(451),
}

if __name__ in ("__main__", "<run_path>"):
    only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else ""  # 例如 -- --only Root
    for key, make in MODULES.items():
        if key.startswith(only):
            forest.export(f"SM_Rim_{key}", make(), BUDGET, inner_limit=0.0)
