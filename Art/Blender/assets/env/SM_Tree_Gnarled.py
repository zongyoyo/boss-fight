"""
暴風暗林的巨樹 SM_Tree_Gnarled_A..C 與被雷劈過的樹 SM_Tree_Struck_A..B（ART_STYLE「競技場：風雨交加的黑暗森林」）。

巨樹：從地裡爬出來的粗根絞成樹幹、爪子般往上翹的枯枝、被風扯破往 +X 倒的樹冠。A 標準款、B 矮胖雙主幹、C 高瘦幾乎沒葉子。
雷劈的樹：樹幹從中間裂成兩半往兩邊倒、焦黑沒有葉子，裂縫裡還有沒熄的餘燼（ember 色格會發光）。
軸心在樹幹底部中心，根的末端插進地裡；風的方向（+X）見 lib/forest_kit.py。
"""
import importlib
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
# trunk：主幹的控制點；radius：基部到頂的半徑；strands：根筋數；branches：(主幹上的位置 0..1, 方向角, 長度, 葉團大小，0 = 枯枝)
TREES = {
    "A": dict(seed=311, trunk=[(0, 0, -0.3), (-0.35, 0.1, 1.6), (0.15, -0.15, 3.4), (0.95, 0.1, 5.2), (1.9, 0.1, 6.6)], radius=[0.95, 0.72, 0.55, 0.42, 0.24],
              strands=6, reach=2.7, crown=1.75,
              branches=[(0.52, 200, 2.9, 0), (0.66, 75, 2.9, 1.2), (0.76, 290, 3.0, 1.3), (0.88, 175, 2.2, 1.0)]),
    "B": dict(seed=322, trunk=[(0, 0, -0.3), (0.3, 0, 1.2), (0.05, 0.1, 2.6), (0.6, 0.2, 4.0), (1.5, 0.35, 5.0)], radius=[1.25, 0.95, 0.72, 0.5, 0.26],
              strands=8, reach=3.2, crown=1.6, second=[(0, 0, 1.4), (-0.7, -0.35, 2.6), (-1.25, -0.6, 3.9), (-0.9, -0.8, 5.2)],
              branches=[(0.7, 70, 2.8, 1.3), (0.8, 330, 2.6, 1.15), (0.6, 130, 2.3, 0)]),
    "C": dict(seed=333, trunk=[(0, 0, -0.3), (0.25, 0.2, 2.2), (-0.3, 0, 4.4), (0.35, -0.2, 6.6), (1.6, -0.1, 8.6)], radius=[0.8, 0.6, 0.46, 0.34, 0.16],
              strands=5, reach=2.2, crown=1.15,
              branches=[(0.42, 160, 2.4, 0), (0.55, 20, 2.8, 0), (0.64, 260, 2.6, 0.95), (0.76, 100, 2.5, 0), (0.86, 320, 2.2, 0.9)]),
}
STRUCK = {
    "A": dict(seed=341, height=5.6, radius=0.95, open=1.15, strands=6),
    "B": dict(seed=352, height=3.9, radius=1.1, open=1.5, strands=7),
}


def build_tree(p):
    rng, bm = random.Random(p["seed"]), kit.new_bmesh()
    n = 10
    spine, radii = forest.curve(p["trunk"], n), forest.lerp_list(p["radius"], n)
    forest.bark(bm, rng, spine + [spine[-1] + Vector((0.55, 0.05, 0.7))], radii + [0.0], sides=8)
    turn = rng.choice((-1, 1))
    for i in range(p["strands"]):
        a = 360 * (i + rng.uniform(-0.25, 0.25)) / p["strands"]
        forest.strand(bm, rng, spine, radii, a, p["reach"] * rng.uniform(0.75, 1.15), turn * rng.uniform(70, 150), rng.uniform(0.5, 0.85),
                      p["radius"][0] * rng.uniform(0.34, 0.5))
    trunks = [(spine, radii)]
    if "second" in p:
        s2, r2 = forest.curve(p["second"], 7), forest.lerp_list([0.7, 0.5, 0.34, 0.16], 7)
        forest.bark(bm, rng, s2 + [s2[-1] + Vector((0.5, -0.1, 0.5))], r2 + [0.0], sides=7)
        forest.crown(bm, rng, s2[-1] + Vector((0.4, 0, 0.35)), p["crown"] * 0.8, lumps=2, tatters=7)
        trunks.append((s2, r2))
    for at, angle, length, leaf in p["branches"]:
        k = min(int(at * (n - 1)), n - 1)
        path = forest.claw(bm, rng, spine[k], forest.dir2(angle) + UP * 0.25, length, max(radii[k] * 0.62, 0.15), forks=3 if not leaf else 2)
        if leaf:
            forest.crown(bm, rng, path[-1] + Vector((0.1, 0, 0)), leaf, lumps=2, tatters=6)
        for q in (path[2], path[3]):
            if rng.random() < 0.75:
                forest.drape(bm, rng, q)
    forest.crown(bm, rng, spine[-1] + Vector((0.4, 0, 0.45)), p["crown"], lumps=4, tatters=10)
    return bm


def build_struck(p):
    rng, bm = random.Random(p["seed"]), kit.new_bmesh()
    r, h = p["radius"], p["height"]
    split = h * 0.36  # 從這個高度往上裂開
    stump = forest.curve([(0, 0, -0.3), (0.05, 0, split * 0.5), (0, 0, split * 1.08)], 5)
    size = forest.lerp_list([r, r * 0.84, r * 0.8], 5)
    forest.bark(bm, rng, stump, size, sides=9)
    for i in range(p["strands"]):
        forest.strand(bm, rng, stump, size, 360 * (i + rng.uniform(-0.25, 0.25)) / p["strands"], r * rng.uniform(2.3, 3.1), rng.uniform(20, 60), 0.95, r * rng.uniform(0.34, 0.48))
    for side in (-1, 1):
        tall = h * (1.0 if side > 0 else rng.uniform(0.7, 0.82))
        spread = p["open"] * side
        half = forest.curve([(side * r * 0.32, 0, split * 0.75), (side * r * 0.5 + spread * 0.25, 0.05, split + (tall - split) * 0.4),
                             (side * r * 0.5 + spread, 0.12 * side, tall)], 6)
        radii = forest.lerp_list([r * 0.62, r * 0.5, r * 0.3], 6)
        verts, faces = forest.bark(bm, rng, half, radii, sides=7, moss=0.15)
        # 靠裂縫的那一面燒焦了
        charred = [f for f in faces if f.normal.x * side < -0.35]
        forest.paint(bm, charred, "dark.m")
        tip = (half[-1] - half[-2]).normalized()
        forest.splinters(bm, rng, half[-1], tip, radii[-1], 6, r * 1.5, cell="wood_cut.d")
        forest.claw(bm, rng, half[3], Vector((side, rng.uniform(-0.6, 0.6), 0.3)), h * 0.34, r * 0.24, forks=2, moss=0)
        # 裂縫裡的餘燼：貼著焦面往上爬的細條，越高越細
        for k in range(4):
            y = (k - 1.5) * 0.3 * r + rng.uniform(-0.05, 0.05)
            lo, hi = rng.randint(0, 1), rng.randint(3, 4)
            path = [half[j] + Vector((-side * radii[j] * 0.97, y * (radii[j] / r) + rng.uniform(-0.05, 0.05), 0)) for j in range(lo, hi + 1)]
            kit.add_tube(bm, path, forest.lerp_list([0.08, 0.15, 0.0], len(path)), sides=4, cell=rng.choice(["ember.m", "ember.l", "ember.d"]), rng=rng)
    # 裂縫底燒得最旺；劈下來的木片散在樹腳
    kit.add_icosphere(bm, r * 0.5, 0, location=(0, 0, split * 1.02), scale=(0.9, 1.75, 0.6), cell="ember.m", jitter=0.15, rng=rng)
    for _ in range(5):
        a = rng.uniform(0, 360)
        c = forest.dir2(a) * r * rng.uniform(1.7, 2.8)
        d = forest.dir2(rng.uniform(0, 360)) * rng.uniform(0.4, 0.8)
        kit.add_tube(bm, [c - d + UP * 0.05, c + UP * 0.16, c + d + UP * rng.uniform(0.05, 0.4)], [0.0, 0.13, 0.0], sides=4, cell=rng.choice(["wood_cut.d", "bark_dark.d", "dark.m"]), rng=rng)
    return bm


if __name__ in ("__main__", "<run_path>"):
    for letter, spec in TREES.items():
        forest.export(f"SM_Tree_Gnarled_{letter}", build_tree(spec), (900, 2600))
    for letter, spec in STRUCK.items():
        forest.export(f"SM_Tree_Struck_{letter}", build_struck(spec), (400, 1500))
