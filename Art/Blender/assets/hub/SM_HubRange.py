"""
休息區的靶場（Dec 4，使用者決定：在傳送門和鐵匠鋪中間的空地，給投擲物練習）：
稻草人 SM_Scarecrow（木樁、十字橫木、藍布衫加紅補丁、麻布袋頭、草帽、四處露出的稻草）、
箭靶 SM_Target（三腳木架上的圓形稻草靶，正面紅白同心圓、金色靶心，往後仰 10°）、
稻草捆 SM_HayBale_A（方捆，兩道麻繩）、SM_HayBale_B（圓捆，橫躺）、
燈籠柱 SM_Lantern（石座、木柱、橫臂掛一盞發光的燈籠；Unity 端在燈籠位置加點光源）。
柵欄沿用 SM_HubProps 的 SM_Fence。HubSceneryBuilder 擺放並加碰撞（稻草人與箭靶另外掛 RangeTarget 與受擊範圍）。
座標照 Unity 本地想（hub.U／hub.box），軸心在地面中心，正面 Unity +Z（箭靶與稻草人的臉朝 +Z）。
"""
import importlib
import math
import os
import sys

from mathutils import Matrix, Vector

_HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (os.path.join(_HERE, "..", "..", "lib"), _HERE):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import lowpoly_kit as kit  # noqa: E402
import hub_common as hub  # noqa: E402

importlib.reload(kit)
importlib.reload(hub)

U = hub.U
SEED = 1204

# 箭靶的燈籠高度等 Unity 端要對上的值寫在這裡（HubSceneryBuilder 的燈籠點光源放在燈籠中心）
LANTERN_CENTER = (0.45, 1.8, 0.0)


def straw_tuft(bm, rng, base, direction, length=0.22, count=4, spread=0.35):
    """一撮往 direction（Unity 向量）伸出的稻草：幾根細尖錐。"""
    d = Vector(U(*direction)).normalized()
    for _ in range(count):
        jitter = Vector((rng.uniform(-spread, spread), rng.uniform(-spread, spread), rng.uniform(-spread, spread)))
        tip_dir = (d + jitter).normalized()
        a = Vector(U(*base))
        b = a + tip_dir * length * rng.uniform(0.7, 1.2)
        kit.add_tube(bm, [a, b], [0.025, 0.0], sides=3, cell=hub.tone(rng, "dry_grass", (0.4, 0.4, 0.2)))


def scarecrow(bm, rng):
    # 木樁與十字橫木
    _, faces = kit.add_prism(bm, 6, 0.065, 2.05, location=U(0, 0, 0), radius_top=0.055, cell="bark.m", rng=rng, jitter=0.05)
    kit.shade_faces(bm, faces, "bark", up=0.5, down=-0.3)
    kit.add_tube(bm, [Vector(U(-0.78, 1.47, 0)), Vector(U(0.78, 1.47, 0))], [0.045, 0.045], sides=5, cell="bark.m", jitter=0.06, rng=rng)
    # 布衫：身體與兩條袖子
    hub.box(bm, (0.52, 0.6, 0.3), (0, 1.12, 0), cell="cloth_blue.m", base=True, rng=rng, jitter=0.03)
    for side in (-1, 1):
        a = Vector(U(side * 0.22, 1.47, 0))
        b = Vector(U(side * 0.66, 1.45 + rng.uniform(-0.03, 0.03), 0))
        kit.add_tube(bm, [a, b], [0.11, 0.09], sides=6, cell="cloth_blue.d", jitter=0.08, rng=rng)
        straw_tuft(bm, rng, (side * 0.68, 1.45, 0), (side, -0.25, 0), count=5)
    # 衣襬參差的下緣與稻草
    for i in range(5):
        x = -0.2 + i * 0.1
        hub.box(bm, (0.1, 0.1, 0.31), (x, 1.07 - rng.uniform(0, 0.06), 0), rotation=(0, rng.uniform(-10, 10), 0), cell="cloth_blue.d")
    for x in (-0.15, 0.0, 0.15):
        straw_tuft(bm, rng, (x, 1.05, 0), (0, -1, 0.1), length=0.25, count=3)
    # 紅補丁與兩顆鈕扣
    hub.box(bm, (0.16, 0.14, 0.02), (0.1, 1.4, 0.155), rotation=(0, 8, 0), cell="cloth_red.m")
    for y in (1.52, 1.3):
        hub.box(bm, (0.04, 0.04, 0.02), (-0.06, y, 0.155), cell="dark.m")
    # 頭：麻布袋、脖子綁繩、縫的眼睛與嘴
    kit.add_icosphere(bm, 0.21, 1, location=U(0, 1.9, 0), scale=(1.0, 0.95, 1.08), cell="rope.l", jitter=0.06, rng=rng)
    kit.add_prism(bm, 7, 0.09, 0.06, location=U(0, 1.7, 0), cell="rope.d")
    straw_tuft(bm, rng, (0, 1.7, 0.05), (0, -0.2, 1), length=0.14, count=4, spread=0.8)
    for x in (-0.08, 0.08):
        hub.box(bm, (0.06, 0.06, 0.03), (x, 1.95, 0.19), rotation=(0, 45, 0), cell="dark.m")
    for i in range(4):
        hub.box(bm, (0.035, 0.012, 0.02), (-0.06 + i * 0.04, 1.83 + (0.01 if i % 2 else -0.01), 0.195), rotation=(0, 30 if i % 2 else -30, 0), cell="dark.m")
    # 草帽：寬帽沿、帽頂、紅帽帶，歪一點
    tilt = (rng.uniform(-8, -4), rng.uniform(4, 8), 0)
    kit.add_prism(bm, 10, 0.36, 0.03, location=U(0, 2.06, 0), rotation=tilt, cell="thatch.m", rng=rng, jitter=0.06)
    kit.add_prism(bm, 8, 0.17, 0.2, location=U(0, 2.07, 0), rotation=tilt, radius_top=0.12, cell="thatch.l")
    kit.add_prism(bm, 8, 0.172, 0.045, location=U(0, 2.09, 0), rotation=tilt, cell="cloth_red.m")


def target(bm, rng):
    # 三腳木架：前面兩根往後靠，後面一根撐住
    for side in (-1, 1):
        a = Vector(U(side * 0.46, 0, 0.18))
        b = Vector(U(side * 0.3, 1.72, -0.06))
        _, faces = kit.add_tube(bm, [a, b], [0.05, 0.04], sides=5, cell="plank_dark.m", jitter=0.04, rng=rng)
    kit.add_tube(bm, [Vector(U(0, 0, -0.62)), Vector(U(0, 1.55, -0.12))], [0.05, 0.04], sides=5, cell="plank_dark.m", jitter=0.04, rng=rng)
    hub.box(bm, (0.9, 0.08, 0.06), (0, 0.6, 0.11), cell="plank_dark.d")
    # 靶：往後仰 10°，正面朝 +Z（Blender −Y）
    tilt = 80.0
    m = kit.placement(rotation=(tilt, 0, 0))
    axis = (m.to_3x3() @ Vector((0, 0, 1))).normalized()
    center = Vector(U(0, 1.15, -0.06))
    _, faces = kit.add_prism(bm, 14, 0.52, 0.16, location=center, rotation=(tilt, 0, 0), cell="thatch.m", rng=rng, jitter=0.03)
    kit.shade_faces(bm, faces, "thatch", up=0.5, down=-0.3)
    front = center + axis * 0.16
    rings = (("paper.l", 0.49), ("cloth_red.m", 0.39), ("paper.l", 0.29), ("cloth_red.m", 0.19), ("gold.m", 0.09))
    for i, (cell, radius) in enumerate(rings):
        kit.add_prism(bm, 14, radius, 0.012, location=front + axis * (0.004 + i * 0.008), rotation=(tilt, 0, 0), cell=cell)
    # 靶邊露出的稻草
    for k in range(6):
        ang = rng.uniform(0, 2 * math.pi)
        local = Vector((math.cos(ang) * 0.5, math.sin(ang) * 0.5, 0.08))
        p = center + m.to_3x3() @ local
        out = (m.to_3x3() @ Vector((math.cos(ang), math.sin(ang), 0))).normalized()
        ux, uy, uz = -p.x, p.z, -p.y  # Blender → Unity
        dx, dy, dz = -out.x, out.z, -out.y
        straw_tuft(bm, rng, (ux, uy, uz), (dx, dy, dz), length=0.12, count=2, spread=0.4)


def hay_bale_a(bm, rng):
    """方捆：1.1 × 0.5 × 0.62，兩道麻繩，邊上幾撮稻草。"""
    hub.box(bm, (1.1, 0.5, 0.62), (0, 0, 0), cell="dry_grass.m", base=True, rng=rng, jitter=0.03)
    layer = bm.faces.layers.int.get(kit.CELL_ATTR)
    for f in bm.faces:
        f.normal_update()
        if f.normal.z > 0.9:
            f[layer] = kit.cell_index("dry_grass.l")
        elif f.normal.z < -0.5:
            f[layer] = kit.cell_index("dry_grass.d")
    for x in (-0.3, 0.3):
        hub.box(bm, (0.05, 0.52, 0.64), (x + rng.uniform(-0.03, 0.03), -0.01, 0), cell="rope.d", base=True)
    for _ in range(5):
        x = rng.uniform(-0.5, 0.5)
        side = rng.choice((-1, 1))
        straw_tuft(bm, rng, (x, rng.uniform(0.1, 0.45), side * 0.31), (rng.uniform(-0.3, 0.3), 0.2, side), length=0.12, count=2)


def hay_bale_b(bm, rng):
    """圓捆：半徑 0.55、長 1.0，橫躺（軸沿 Unity X），兩道麻繩。"""
    _, faces = kit.add_prism(bm, 12, 0.55, 1.0, location=U(0.5, 0.55, 0), rotation=(0, 90, 0), cell="thatch.m", rng=rng, jitter=0.02)
    layer = bm.faces.layers.int.get(kit.CELL_ATTR)
    for f in faces:
        f.normal_update()
        if abs(f.normal.x) > 0.9:
            f[layer] = kit.cell_index("dry_grass.l")
        else:
            f[layer] = kit.cell_index("thatch.l" if f.normal.z > 0.5 else "thatch.m" if f.normal.z > -0.3 else "thatch.d")
    for x in (-0.25, 0.25):
        kit.add_prism(bm, 12, 0.565, 0.05, location=U(x + 0.025, 0.55, 0), rotation=(0, 90, 0), cell="rope.d")
    # 端面的漩渦：兩圈淺色
    for side in (-1, 1):
        for r, cell in ((0.36, "dry_grass.m"), (0.16, "dry_grass.d")):
            # 圓柱沿 Unity −X 長：放在端面外側 2 mm
            x = side * 0.5 + (0.012 if side > 0 else -0.002)
            kit.add_prism(bm, 10, r, 0.01, location=U(x, 0.55, 0), rotation=(0, 90, 0), cell=cell)


def lantern(bm, rng):
    kit.add_prism(bm, 6, 0.2, 0.16, location=U(0, 0, 0), radius_top=0.16, cell="stone.m", rng=rng, jitter=0.08)
    _, faces = kit.add_prism(bm, 6, 0.07, 2.25, location=U(0, 0.14, 0), radius_top=0.06, cell="plank_dark.m", rng=rng, jitter=0.04)
    kit.shade_faces(bm, faces, "plank_dark", up=0.5, down=-0.3)
    kit.add_prism(bm, 6, 0.08, 0.1, location=U(0, 2.39, 0), radius_top=0.0, cell="plank_dark.d")
    # 橫臂與斜撐
    hub.box(bm, (0.62, 0.07, 0.07), (0.27, 2.18, 0), cell="plank_dark.m")
    kit.add_tube(bm, [Vector(U(0.02, 1.9, 0)), Vector(U(0.32, 2.16, 0))], [0.03, 0.03], sides=4, cell="plank_dark.d")
    lx, ly, lz = LANTERN_CENTER
    hub.box(bm, (0.02, 0.18, 0.02), (lx, ly + 0.27, lz), cell="iron.d")
    # 燈籠：發光的燈身、鐵蓋與鐵底、四根角柱
    hub.box(bm, (0.2, 0.26, 0.2), (lx, ly, lz), cell="lantern.m")
    kit.add_prism(bm, 4, 0.19, 0.1, location=U(lx, ly + 0.13, lz), rotation=(0, 0, 45), radius_top=0.04, cell="iron.d")
    kit.add_prism(bm, 4, 0.17, 0.04, location=U(lx, ly - 0.17, lz), rotation=(0, 0, 45), cell="iron.d")
    for sx in (-1, 1):
        for sz in (-1, 1):
            hub.box(bm, (0.03, 0.28, 0.03), (lx + sx * 0.1, ly, lz + sz * 0.1), cell="iron.m")


MODELS = {
    "SM_Scarecrow": (scarecrow, (150, 700)),
    "SM_Target": (target, (100, 600)),
    "SM_HayBale_A": (hay_bale_a, (20, 300)),
    "SM_HayBale_B": (hay_bale_b, (40, 300)),
    "SM_Lantern": (lantern, (40, 300)),
}


def build(name, fn, budget, seed):
    rng = hub.rng_for(seed)
    col = kit.begin(name)
    bm = kit.new_bmesh()
    fn(bm, rng)
    obj = hub.make(name, bm, col)
    report = kit.check([obj], budget=budget, pivots={name: (0, 0, 0)})
    report["sheet"] = kit.contact_sheet([obj], name, scale_ref=False)
    report["fbx"] = kit.export_fbx([obj], f"Hub/{name}.fbx")
    report["blend"] = kit.save_blend(name)
    return report


result = {name: build(name, fn, budget, SEED + i) for i, (name, (fn, budget)) in enumerate(MODELS.items())}

if __name__ == "__main__":
    import json
    print("RESULT_JSON " + json.dumps(result, default=str, ensure_ascii=False))
