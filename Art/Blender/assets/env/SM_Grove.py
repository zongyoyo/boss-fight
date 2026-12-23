"""
序章的聖地（ART_STYLE「序章」）：大樹守衛的森林深處，花師用來教人的訓練場。

- SM_GroveStone_A..F：空地外圍的古老石碑，長苔、纏藤蔓，刻「拉米精靈體」四個字。_Glow 是字，守衛醒來時跟守衛身上的符文一起亮。
  北邊兩塊由右往左讀「萬根齊發　綠圈可避」，是守衛大招的攻略。
- SM_AncientTree_A..B：比樹林高一截的老樹，粗根絞成樹幹。
- SM_FlowerBed：花師的花圃，扁石頭圍一圈，貼地、玩家走得過去。
- SM_TrainingPost_A..B、SM_SwordRack：訓練場留下的舊木樁與木劍架。
- SM_RootThorn：守衛的根刺，底部半徑 1、高 1，遊戲裡依招式縮放（AttackAreaFx）。
- SM_Butterfly：蝴蝶，翅膀是平的，拍動在 shader 裡。
執行時可加 -- --only Stone|Tree|Bed|Post|Thorn|Butterfly。
"""
import importlib
import math
import os
import random
import sys

from mathutils import Matrix, Vector

_HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (os.path.join(_HERE, "..", "..", "lib"), _HERE):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import lowpoly_kit as kit  # noqa: E402
import forest_kit as forest  # noqa: E402
import SM_Temple as temple  # noqa: E402  石板、刻字的做法共用

importlib.reload(kit)
importlib.reload(forest)
forest.BARK_CELLS = ("bark.l", "bark.m", "bark.d")
forest.LEAF_CELLS = ("leaf.l", "leaf.m", "leaf.d")
UP = forest.UP
VERSES = {"A": "萬根齊發", "B": "綠圈可避", "C": "林深有主", "D": "勿擾其眠", "E": "花師授藝", "F": "大樹守林"}
LETTER, PITCH, TEXT_MIDDLE = 0.86, 0.94, 2.75


def leaf_sprig(bm, rng, center, size, count=5, cell=None):
    """一小撮葉子：幾片尖葉往外張。"""
    for i in range(count):
        d = forest.dir2(360 * (i + rng.uniform(-0.3, 0.3)) / count) * rng.uniform(0.5, 0.9) + UP * rng.uniform(0.35, 0.9)
        kit.add_tube(bm, [Vector(center), Vector(center) + d.normalized() * size * 0.55, Vector(center) + d.normalized() * size + d * size * 0.1 - UP * size * 0.2],
                     [size * 0.05, size * 0.17, 0.0], sides=3, cell=cell or rng.choice(["leaf.m", "leaf.d", "moss.m"]), rng=rng)


def build_stone(name, seed):
    rng, bm, glow = random.Random(seed), kit.new_bmesh(), kit.new_bmesh()
    depth, top = 1.0, rng.uniform(4.9, 5.6)
    levels = [(-0.5, 2.5, 1.35), (0.5, 2.3, 1.2), (1.9, 2.1, 1.05), (3.5, 1.95, 0.95), (top - 0.75, 1.75, 0.85), (top, 1.05, 0.5)]
    lean_x = rng.uniform(-0.25, 0.25)
    rings = []
    for z, w, d in levels:
        ring = []
        for k, (sx, sy) in enumerate([(-0.4, -0.5), (0.4, -0.5), (0.5, -0.22), (0.46, 0.25), (0.2, 0.5), (-0.24, 0.47), (-0.5, 0.2), (-0.5, -0.24)]):
            j = 0.03 if k < 2 else 0.12
            slant = (sx * rng.uniform(0.5, 0.9) if z == top else 0.0)
            ring.append(bm.verts.new((w * sx + rng.uniform(-j, j) + (lean_x if z == top else 0), depth * 0.5 * (-1 if k < 2 else 0) + (d * sy if k > 1 else 0) + rng.uniform(-j, j) * (k > 1), z + slant)))
        rings.append(ring)
    faces = temple.loft(bm, rings)
    temple.tone(bm, faces, light="stone.l", mid="stone.m", dark="stone.d", rng=rng, chip="stone.d")
    forest.moss_tops(bm, faces, rng, 0.85, up=0.25)
    # 兩側與背面一塊塊的苔
    layer = kit._layer(bm)
    for f in faces:
        if f.is_valid and abs(f.normal.y + 1) > 0.2 and rng.random() < 0.28:
            f[layer] = kit.cell_index(rng.choice(["moss.d", "moss.m"]))
    place = temple.upright(0, -(depth * 0.5 + 0.05), TEXT_MIDDLE)
    h = PITCH * 4 + 0.1
    cuts = []
    for sx, sy in rng.sample([(-1, -1), (1, -1), (1, 1), (-1, 1)], 2):
        n = Vector((sx * 0.8, sy * rng.uniform(0.4, 0.8))).normalized()
        cuts.append((Vector((sx * 0.62, sy * h / 2)) - n * rng.uniform(0.1, 0.22), n))
    temple.tablet(bm, temple.cut_all(temple.rect(1.24, h), cuts), 0.4, place, front="stone.l")
    for i, ch in enumerate(VERSES[name]):
        temple.carve(glow, ch, (rng.uniform(-0.02, 0.02), PITCH * (1.5 - i)), LETTER, place)
    # 爬上石碑的藤蔓：從地上繞到背面，葉子貼著藤長
    for side in (-1, 1):
        if side > 0 and rng.random() < 0.3:
            continue
        z1 = rng.uniform(2.8, 4.6)
        pts = forest.curve([(side * 1.7, -0.75, -0.1), (side * 1.2, -0.45, 0.7), (side * 1.12, -0.1, 1.8), (side * 0.99, 0.12, z1 * 0.8), (side * 0.8, -0.35, z1), (side * 0.55, -0.5, z1 + 0.35)], 9)
        forest.bark(bm, rng, pts, forest.lerp_list([0.13, 0.11, 0.08, 0.05, 0.0], 9), sides=5, moss=0.5)
        for p in pts[1:-1]:
            if rng.random() < 0.85:
                leaf_sprig(bm, rng, p + Vector((side * 0.06, -0.08, 0)), rng.uniform(0.3, 0.48), 4)
    for _ in range(6):
        a = rng.uniform(0, 360)
        p = forest.dir2(a) * Vector((1.75, 1.3, 1)).x
        if rng.random() < 0.5:
            _, rock = kit.add_rock(bm, rng.uniform(0.2, 0.45), rng, location=(p.x, p.y * 0.75, 0.05), cell="stone.m", subdivisions=0)
            forest.moss_tops(bm, rock, rng, 0.6)
        else:
            leaf_sprig(bm, rng, (p.x, p.y * 0.75, 0.0), rng.uniform(0.45, 0.75), 6)
    turn = Matrix.Rotation(rng.uniform(-0.06, 0.06), 4, "Y") @ Matrix.Rotation(rng.uniform(-0.05, 0.03), 4, "X")
    for b in (bm, glow):
        b.transform(turn)
    return bm, glow


def build_tree(seed, trunk, radius, crowns, limbs):
    """老樹。crowns：(位置, 大小)；limbs：(主幹上的位置 0..1, 往哪個葉團)。"""
    rng, bm = random.Random(seed), kit.new_bmesh()
    n = 11
    spine, radii = forest.curve(trunk, n), forest.lerp_list(radius, n)
    forest.bark(bm, rng, spine, radii[:-1] + [0.0], sides=10, moss=0.3)
    count = 10
    for i in range(count):
        a = 360 * (i + rng.uniform(-0.25, 0.25)) / count
        forest.strand(bm, rng, spine, radii, a, radius[0] * rng.uniform(2.3, 3.3), rng.uniform(40, 110), rng.uniform(0.5, 0.85), radius[0] * rng.uniform(0.3, 0.44), moss=0.5)
    for at, to in limbs:
        k = min(int(at * (n - 1)), n - 2)
        end = Vector(crowns[to][0])
        a, b = spine[k], end - UP * crowns[to][1] * 0.25
        path = forest.curve([a, a.lerp(b, 0.45) - UP * 0.35, b], 6)
        forest.bark(bm, rng, path, forest.lerp_list([radii[k] * 0.62, radii[k] * 0.42, radii[k] * 0.2], 6), sides=6, moss=0.45)
        for q in (path[2], path[3], path[4]):
            if rng.random() < 0.7:
                p = [q, q - UP * rng.uniform(0.5, 1.0) + forest.dir2(rng.uniform(0, 360)) * 0.08]
                kit.add_tube(bm, [p[0], p[1], p[1] - UP * rng.uniform(0.6, 1.4)], [0.07, 0.05, 0.0], sides=3, cell=rng.choice(["moss.m", "moss.d"]), rng=rng)
    for c, size in crowns:
        forest.crown(bm, rng, c, size, lumps=4, tatters=9, gust=0)
    # 板根上的層菇
    for _ in range(5):
        a, z = rng.uniform(0, 360), rng.uniform(0.7, 2.4)
        p = spine[1] + forest.dir2(a) * radius[0] * 1.02
        kit.add_prism(bm, 7, rng.uniform(0.25, 0.42), 0.12, location=(p.x, p.y, z), radius_top=0.1, cell=rng.choice(["sand.l", "sand.m", "leaf_autumn.m"]), rng=rng, jitter=0.1)
    return bm


def build_bed():
    """花師的花圃：扁石頭圍一圈（最高 14 cm），裡面是翻鬆的土，外圍長小草與小花。"""
    rng, bm = random.Random(91), kit.new_bmesh()
    temple.slab(bm, rng, [Vector((math.cos(a), math.sin(a))) * 1.32 for a in (math.tau * k / 16 for k in range(16))], 0.03, ["earth.d"])
    for _ in range(9):
        a, r = rng.uniform(0, 360), rng.uniform(0.55, 1.1)
        p = forest.dir2(a) * r
        kit.add_rock(bm, rng.uniform(0.1, 0.2), rng, location=(p.x, p.y, 0.03), squash=0.35, cuts=1, cell=rng.choice(["earth.m", "earth.d"]), subdivisions=0)
    n = 13
    for i in range(n):
        a = math.tau * (i + rng.uniform(-0.12, 0.12)) / n
        w, d, h = rng.uniform(0.52, 0.66), rng.uniform(0.3, 0.42), rng.uniform(0.11, 0.17)
        verts, faces = kit.add_box(bm, size=(1, 1, 1), location=(0, 0, 0), cell="stone.m")
        m = Matrix.Translation((math.cos(a) * 1.47, math.sin(a) * 1.47, h * 0.42)) @ Matrix.Rotation(a + math.pi / 2 + rng.uniform(-0.1, 0.1), 4, "Z") @ Matrix.Rotation(rng.uniform(-0.08, 0.08), 4, "X")
        for v in verts:
            t = 0.82 if v.co.z > 0 else 1.0
            v.co = m @ Vector((v.co.x * w * t + rng.uniform(-0.03, 0.03), v.co.y * d * t + rng.uniform(-0.03, 0.03), v.co.z * h))
        layer = kit._layer(bm)
        for f in faces:
            f.normal_update()
            f[layer] = kit.cell_index(rng.choice(["stone.l", "stone.m", "stone.m"]) if f.normal.z > 0.5 else "stone.d")
        forest.moss_tops(bm, faces, rng, 0.25)
        if rng.random() < 0.75:
            q = Vector((math.cos(a + 0.2), math.sin(a + 0.2), 0)) * rng.uniform(1.72, 1.95)
            leaf_sprig(bm, rng, q, rng.uniform(0.16, 0.28), 5)
            if rng.random() < 0.6:
                c = q + UP * rng.uniform(0.18, 0.26)
                kit.add_prism(bm, 5, 0.07, 0.03, location=c, cell=rng.choice(["flower_white.m", "flower_yellow.m"]), rng=rng)
    return bm


def rope(bm, rng, x, y, z, radius, turns):
    """纏在木頭上的麻繩：一圈圈疊起來的扁環。"""
    for i in range(turns):
        kit.add_prism(bm, 9, radius * rng.uniform(1.12, 1.2), 0.07, location=(x, y, z + i * 0.075), cell=rng.choice(["rope.m", "rope.l", "rope.d"]), rng=rng, jitter=0.02)


def build_post(broken):
    """練劍的木樁：直立圓木、兩層橫木、纏麻繩，滿是刀痕；broken 的那根攔腰斷了。"""
    rng, bm = random.Random(92 + broken), kit.new_bmesh()
    r, h = 0.24, 1.35 if broken else 2.15
    pts = [Vector((0, 0, -0.2)), Vector((0.02, 0, h * 0.5)), Vector((0.0, 0.02, h))]
    forest.bark(bm, rng, pts, [r * 1.1, r, r * 0.95], sides=9, moss=0.4, jitter=0.05)
    if broken:
        forest.splinters(bm, rng, pts[-1], UP, r, 8, 0.45, cell="wood_cut.m")
        forest.bark(bm, rng, [Vector((0.75, -0.35, 0.2)), Vector((0.2, 0.75, 0.24))], [r * 0.95, r * 0.9], sides=9, moss=0.4, jitter=0.05)
        forest.splinters(bm, rng, (0.75, -0.35, 0.2), Vector((0.55, -1.1, 0)), r * 0.9, 7, 0.35, cell="wood_cut.m")
    else:
        kit.add_prism(bm, 9, r * 0.8, 0.02, location=(0, 0.02, h), cell="wood_cut.m", rng=rng)
    for z, yaw, length in ((h * 0.62, 20, 1.5),) if broken else ((h * 0.55, 25, 1.45), (h * 0.8, -35, 1.6)):
        d = forest.dir2(yaw)
        forest.bark(bm, rng, [Vector((0, 0, z)) - d * length * 0.5, Vector((0, 0, z + rng.uniform(-0.03, 0.03))), Vector((0, 0, z)) + d * length * 0.5], [0.085, 0.1, 0.085], sides=7, moss=0.2, jitter=0.05)
        for s in (-0.5, 0.5):
            forest.paint(bm, kit.add_prism(bm, 7, 0.09, 0.015, location=Vector((0, 0, z - 0.007)) + d * length * s)[1], "wood_cut.m")
    rope(bm, rng, 0, 0, h * 0.3, r, 4)
    # 刀痕：斜斜的淺色缺口
    for _ in range(7):
        a, z = rng.uniform(200, 340), rng.uniform(h * 0.35, h * 0.95)
        d = forest.dir2(a)
        t = d.cross(UP)
        c = d * r * 0.93 + UP * z
        kit.add_tube(bm, [c - t * 0.13 - UP * 0.06, c + d * 0.02, c + t * 0.13 + UP * 0.06], [0.0, 0.035, 0.0], sides=4, cell="wood_cut.l", rng=rng)
    for i in range(6):
        leaf_sprig(bm, rng, forest.dir2(i * 60 + rng.uniform(-15, 15)) * rng.uniform(0.35, 0.55), rng.uniform(0.2, 0.36), 5)
    return bm


def build_rack():
    """木劍架：兩個 A 字腳架兩根橫桿，靠著三把木劍，地上斜放一面舊圓盾。"""
    rng, bm = random.Random(95), kit.new_bmesh()
    for x in (-1.1, 1.1):
        for y in (-0.38, 0.38):
            forest.bark(bm, rng, [Vector((x, y, -0.05)), Vector((x, y * 0.1, 1.45))], [0.075, 0.065], sides=6, moss=0.25, jitter=0.05)
        rope(bm, rng, x, 0, 1.18, 0.12, 2)
    for z, y in ((1.24, -0.06), (0.55, -0.24)):
        forest.bark(bm, rng, [Vector((-1.35, y, z)), Vector((0, y, z - 0.03)), Vector((1.35, y, z))], [0.055, 0.06, 0.055], sides=6, moss=0.2, jitter=0.05)
    for x, tilt in ((-0.65, 0.06), (0.0, -0.05), (0.6, 0.12)):
        m = Matrix.Translation((x, -0.42, 0.02)) @ Matrix.Rotation(tilt, 4, "Y") @ Matrix.Rotation(-0.25, 4, "X")
        for size, loc, cell in (((0.13, 0.05, 1.05), (0, 0, 0.55), "plank.l"), ((0.42, 0.08, 0.08), (0, 0, 1.1), "bark.d"), ((0.07, 0.07, 0.3), (0, 0, 1.28), "rope.d")):
            verts, faces = kit.add_box(bm, size=size, location=loc, cell=cell, jitter=0.03, rng=rng)
            for v in verts:
                if cell == "plank.l" and v.co.z < 0.3:
                    v.co.x *= 0.3
                v.co = m @ v.co
    shield = Matrix.Translation((1.45, -0.5, 0.42)) @ Matrix.Rotation(1.25, 4, "X") @ Matrix.Rotation(0.2, 4, "Y")
    for r, h, z, cell in ((0.5, 0.06, 0.0, "plank_dark.m"), (0.44, 0.03, 0.055, "plank.m"), (0.13, 0.08, 0.06, "iron.m")):
        verts, _ = kit.add_prism(bm, 12, r, h, location=(0, 0, z), cell=cell)
        for v in verts:
            v.co = shield @ v.co
    for _ in range(7):
        leaf_sprig(bm, rng, (rng.uniform(-1.5, 1.6), rng.uniform(-0.2, 0.5), 0), rng.uniform(0.2, 0.36), 5)
    return bm


def build_thorn():
    """根刺：一根往上彎的尖根，腳邊兩根小的；底部不超出半徑 1。"""
    rng, bm = random.Random(97), kit.new_bmesh()
    main = forest.curve([(0.05, 0, -0.04), (-0.22, 0.05, 0.33), (0.0, -0.04, 0.68), (0.34, 0.02, 1.0)], 6)
    _, faces = kit.add_tube(bm, main, [0.82, 0.62, 0.45, 0.3, 0.15, 0.0], sides=6, cell="bark_dark.m", jitter=0.09, rng=rng)
    kit.shade_faces(bm, faces, "bark", up=0.35, down=-0.2)
    for a, h in ((130, 0.42), (250, 0.3)):
        d = forest.dir2(a)
        _, faces = kit.add_tube(bm, [d * 0.45 - UP * 0.04, d * 0.72 + UP * h * 0.5, d * 0.62 + UP * h], [0.26, 0.17, 0.0], sides=5, cell="bark_dark.m", jitter=0.08, rng=rng)
        kit.shade_faces(bm, faces, "bark", up=0.35, down=-0.2)
    return bm


def build_butterfly():
    """蝴蝶：身體在 y 軸，兩片翅膀平攤在 xy 平面。"""
    bm = kit.new_bmesh()
    layer = kit._layer(bm)
    for s in (-1, 1):
        for pts, cell in (([(0, 0.35), (0.85, 0.95), (1.0, 0.45), (0.55, 0.05), (0, 0.0)], "flower_white.m"), ([(0, 0.02), (0.6, 0.0), (0.65, -0.45), (0.3, -0.6), (0, -0.2)], "flower_yellow.m")):
            f = bm.faces.new([bm.verts.new((s * x, y, 0)) for x, y in (pts if s < 0 else pts[::-1])])
            f[layer] = kit.cell_index(cell)
    kit.add_tube(bm, [(0, -0.45, 0), (0, 0.0, 0.02), (0, 0.5, 0)], [0.0, 0.07, 0.03], sides=4, cell="dark.m")
    return bm


def export(name, parts, budget):
    col = kit.begin(name)
    objs = []
    for suffix, bm in parts:
        flat = suffix == "_Glow" or name == "SM_Butterfly"
        objs.append(kit.make_object(name + suffix, bm, col, recalc=not flat))
        if suffix == "_Glow":
            kit.paint(objs[-1], "rune.m")
        kit.finalize(objs[-1], recalc=not flat)
    report = kit.check(objs, budget=budget, pivots={objs[0].name: (0, 0, 0)})
    report["sheet"] = kit.contact_sheet(objs, name)
    report["fbx"] = kit.export_fbx(objs, f"Env/{name}.fbx")
    report["blend"] = kit.save_blend(name)
    print("RESULT", name, {a: b for a, b in report.items() if a in ("ok", "tris", "issues")})


if __name__ in ("__main__", "<run_path>"):
    only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else ""
    for i, letter in enumerate(VERSES if only in "Stone" else ""):
        rock, glow = build_stone(letter, 71 + i * 5)
        export(f"SM_GroveStone_{letter}", [("_Rock", rock), ("_Glow", glow)], (400, 2600))
    if only in "Tree":
        export("SM_AncientTree_A", [("", build_tree(81, [(0, 0, -0.4), (0.3, 0.1, 3), (-0.2, 0, 6.5), (0.4, 0.2, 10), (0.2, 0, 13)], [1.55, 1.2, 0.95, 0.65, 0.35],
               [((0.2, 0, 14.2), 3.6), ((3.9, 0.8, 11.6), 2.7), ((-3.6, -0.6, 11.0), 2.8), ((0.6, 3.6, 11.4), 2.5), ((-0.4, -3.5, 10.6), 2.4)], [(0.6, 1), (0.52, 2), (0.68, 3), (0.56, 4)]))], (1800, 5200))
        export("SM_AncientTree_B", [("", build_tree(87, [(0, 0, -0.4), (-0.5, 0, 2.6), (0.2, 0.3, 5.6), (1.0, 0.2, 8.4), (1.3, 0, 10.6)], [1.8, 1.4, 1.05, 0.7, 0.35],
               [((1.4, 0, 11.6), 3.3), ((-3.4, 0.5, 9.6), 2.9), ((4.6, -0.4, 9.2), 2.6), ((0.6, -3.6, 9.4), 2.4), ((0.4, 3.4, 9.8), 2.4)], [(0.45, 1), (0.66, 2), (0.55, 3), (0.62, 4)]))], (1800, 5200))
    if only in "Bed":
        export("SM_FlowerBed", [("", build_bed())], (300, 2200))
    if only in "Post":
        export("SM_TrainingPost_A", [("", build_post(False))], (300, 1500))
        export("SM_TrainingPost_B", [("", build_post(True))], (300, 1500))
        export("SM_SwordRack", [("", build_rack())], (300, 1600))
    if only in "Thorn":
        export("SM_RootThorn", [("", build_thorn())], (50, 130))
    if only in "Butterfly":
        export("SM_Butterfly", [("", build_butterfly())], (10, 40))
