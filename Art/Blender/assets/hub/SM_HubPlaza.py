"""
休息區中央的石板廣場：鋪石、水井、燈柱與掛在繩上的燈籠、指路牌、長椅。

座標照 Unity 站點本地想（hub.U），軸心在地面中心（SM_PaperLantern 的軸心在掛點，往下掛）。
鋪石只高出地面約 3 cm，玩家直接走過；繩子由 HubSceneryBuilder 照 HubLayoutData.plazaPosts 產生，不在這裡。
指路牌的四塊牌子照它在 HubLayoutData.props 的位置指向各站點（牌子的方位在 SIGNS），搬動指路牌時要一起改。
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
SEED = 2212
POST_TOP = 5.0            # 燈柱掛繩子的高度（HubLayoutData.plazaRopeHeight 要一樣）
# 指路牌：(Unity 方位角, 離地高度, 圖示)
SIGNS = [(356, 2.25, "house"), (30, 1.98, "anvil"), (299, 1.71, "flame"), (193, 1.44, "portal")]


def paving(bm, rng):
    """中央一塊八角石加三圈扇形石板；越外圈缺得越多、越歪，縫裡露出泥土。"""
    def flag(pts, top, cell):
        cx = sum(p[0] for p in pts) / len(pts)
        cy = sum(p[1] for p in pts) / len(pts)
        low = [bm.verts.new((x, y, -0.04)) for x, y in pts]
        up = [bm.verts.new((cx + (x - cx) * 0.95, cy + (y - cy) * 0.95, top + rng.uniform(-0.004, 0.004))) for x, y in pts]
        n = len(pts)
        faces = [bm.faces.new(up), bm.faces.new(low[::-1])] + [bm.faces.new((low[i], low[(i + 1) % n], up[(i + 1) % n], up[i])) for i in range(n)]
        hub.paint(bm, faces, cell)

    def polar(r, a):
        return (r * math.cos(a), r * math.sin(a))

    flag([polar(0.78, math.radians(22.5 + 45 * i)) for i in range(8)], 0.036, "stone.l")
    for r0, r1, count, missing in ((0.9, 1.85, 9, 0.0), (1.95, 2.95, 14, 0.04), (3.05, 4.05, 18, 0.18), (4.15, 4.9, 20, 0.62)):
        offset = rng.uniform(0, 1)
        cuts = [offset + (i + rng.uniform(-0.16, 0.16)) * 2 * math.pi / count for i in range(count)]
        for i in range(count):
            if rng.random() < missing:
                continue
            a0, a1 = cuts[i], cuts[(i + 1) % count] + (2 * math.pi if i == count - 1 else 0)
            gap = 0.045
            ro = r1 - rng.uniform(0, 0.12)
            pts = [polar(r0, a0 + gap / r0), polar(ro, a0 + gap / ro), polar(ro + 0.05, (a0 + a1) / 2), polar(ro, a1 - gap / ro), polar(r0, a1 - gap / r0)]
            turn = rng.uniform(-0.03, 0.03) * (r0 > 3)
            pts = [(x * math.cos(turn) - y * math.sin(turn), x * math.sin(turn) + y * math.cos(turn)) for x, y in pts]
            flag(pts, rng.uniform(0.022, 0.036), rng.choice(("stone.m", "stone.m", "stone.d", "stone.l", "brick.m")))


def well(bm, rng):
    """石塊砌的井欄（三層錯縫）、井口的壓頂石、兩根木柱撐一個小屋頂、轆轤與掛著的水桶。"""
    for level in range(3):
        count = 9
        for i in range(count):
            a = 360 / count * (i + 0.5 * (level % 2))
            r = 0.78
            hub.box(bm, (0.52, 0.25, 0.3), (r * math.sin(math.radians(a)), level * 0.24, r * math.cos(math.radians(a))),
                    rotation=(0, 0, -a), cell=hub.tone(rng, "stone"), base=True, rng=rng, jitter=0.05)
    for i in range(9):
        a = 40 * i
        hub.box(bm, (0.6, 0.1, 0.4), (0.8 * math.sin(math.radians(a)), 0.72, 0.8 * math.cos(math.radians(a))),
                rotation=(0, 0, -a), cell=rng.choice(("stone.l", "stone.l", "stone.m")), base=True, rng=rng, jitter=0.03)
    kit.add_prism(bm, 9, 0.66, 0.05, location=U(0, 0.42, 0), cell="water.d")
    for x in (-0.82, 0.82):
        hub.box(bm, (0.13, 2.0, 0.13), (x, 0.5, 0), cell="plank_dark.m", base=True, rng=rng, jitter=0.02)
        kit.add_tube(bm, [Vector(U(x, 1.95, 0)), Vector(U(x * 0.98, 2.3, 0.42))], [0.04, 0.04], sides=4, cell="plank_dark.d")
        kit.add_tube(bm, [Vector(U(x, 1.95, 0)), Vector(U(x * 0.98, 2.3, -0.42))], [0.04, 0.04], sides=4, cell="plank_dark.d")
    # 轆轤：橫軸、纏在上面的繩、右邊的搖把
    kit.add_tube(bm, [Vector(U(-0.95, 1.75, 0)), Vector(U(1.05, 1.75, 0))], [0.045, 0.045], sides=6, cell="plank.m")
    kit.add_tube(bm, [Vector(U(-0.22, 1.75, 0)), Vector(U(0.22, 1.75, 0))], [0.09, 0.09], sides=8, cell="rope.m")
    kit.add_tube(bm, [Vector(U(1.05, 1.75, 0)), Vector(U(1.05, 1.5, 0.12)), Vector(U(1.22, 1.5, 0.12))], [0.03, 0.03, 0.03], sides=5, cell="iron.m")
    kit.add_tube(bm, [Vector(U(0.1, 1.7, 0.08)), Vector(U(0.1, 1.36, 0.08))], [0.015, 0.015], sides=4, cell="rope.l")
    # 水桶（提把 + 桶身 + 兩道鐵箍）
    kit.add_tube(bm, [Vector(U(-0.05, 1.18, 0.08)), Vector(U(0.1, 1.38, 0.08)), Vector(U(0.25, 1.18, 0.08))], [0.014] * 3, sides=4, cell="iron.d")
    kit.add_prism(bm, 8, 0.13, 0.26, location=U(0.1, 0.94, 0.08), radius_top=0.17, cell="plank.m")
    kit.add_prism(bm, 8, 0.145, 0.03, location=U(0.1, 0.99, 0.08), radius_top=0.15, cell="iron.d")
    kit.add_prism(bm, 8, 0.165, 0.03, location=U(0.1, 1.13, 0.08), radius_top=0.17, cell="iron.d")
    # 屋頂：兩坡各三條往下疊的木瓦、屋脊、山牆的三角板
    slope = math.radians(38)
    for side in (1, -1):
        for band in range(3):
            d = 0.16 + band * 0.27
            y = 2.86 - d * math.sin(slope) + band * -0.012
            z = side * d * math.cos(slope)
            pieces = 4
            for k in range(pieces):
                w = 2.3 / pieces
                hub.box(bm, (w - 0.015, 0.05, 0.34), (-1.15 + w * (k + 0.5), y + rng.uniform(-0.008, 0.008), z),
                        rotation=(side * math.degrees(slope) + rng.uniform(-2, 2), 0, 0), cell=hub.tone(rng, "roof"), rng=rng, jitter=0.01)
    hub.box(bm, (2.42, 0.1, 0.16), (0, 2.86, 0), cell="plank_dark.m", rng=rng, jitter=0.01)
    for x in (-0.98, 0.98):
        hub.plate(bm, [(-0.62, 2.36), (0.62, 2.36), (0, 2.84)], x - 0.03, x + 0.03, lambda u, v, w: U(w, v, u), "plank.d")


def light_post(bm, rng):
    kit.add_prism(bm, 6, 0.26, 0.2, location=U(0, 0, 0), radius_top=0.2, cell="stone.m", rng=rng, jitter=0.06)
    _, faces = kit.add_prism(bm, 6, 0.085, POST_TOP + 0.12, location=U(0, 0.1, 0), radius_top=0.06, cell="plank_dark.m", rng=rng, jitter=0.03)
    kit.shade_faces(bm, faces, "plank_dark", up=0.5, down=-0.3)
    kit.add_prism(bm, 6, 0.1, 0.05, location=U(0, POST_TOP - 0.12, 0), cell="iron.d")
    kit.add_prism(bm, 6, 0.1, 0.05, location=U(0, POST_TOP + 0.02, 0), cell="iron.d")
    kit.add_prism(bm, 6, 0.12, 0.16, location=U(0, POST_TOP + 0.2, 0), radius_top=0.0, cell="roof.m")
    # 柱腳的兩圈繩與一束乾草花
    kit.add_prism(bm, 6, 0.1, 0.12, location=U(0, 1.5, 0), cell="cloth_red.m")


def paper_lantern(bm, rng, cells):
    """軸心在掛點，往下掛：短繩、鐵蓋、鼓起來的發光燈身、下面一條流蘇。"""
    hub.box(bm, (0.02, 0.1, 0.02), (0, -0.05, 0), cell="rope.d")
    kit.add_prism(bm, 6, 0.1, 0.05, location=U(0, -0.15, 0), radius_top=0.05, cell="iron.d")
    ys = (-0.15, -0.21, -0.31, -0.41, -0.47)
    rs = (0.085, 0.15, 0.17, 0.15, 0.085)
    kit.add_tube(bm, [Vector(U(0, y, 0)) for y in ys], list(rs), sides=8, cell=cells[0])
    kit.add_prism(bm, 6, 0.07, 0.04, location=U(0, -0.51, 0), radius_top=0.095, cell="iron.d")
    hub.box(bm, (0.035, 0.14, 0.035), (0, -0.58, 0), cell="cloth_red.m")


def lantern_a(bm, rng):
    paper_lantern(bm, rng, ("gold_glow.m",))


def lantern_b(bm, rng):
    paper_lantern(bm, rng, ("crack.m",))


def signpost(bm, rng):
    kit.add_prism(bm, 7, 0.24, 0.16, location=U(0, 0, 0), radius_top=0.16, cell="stone.d", rng=rng, jitter=0.08)
    _, faces = kit.add_prism(bm, 6, 0.075, 2.55, location=U(0, 0.05, 0), radius_top=0.06, cell="bark.m", rng=rng, jitter=0.04)
    kit.shade_faces(bm, faces, "bark", up=0.5, down=-0.3)
    kit.add_prism(bm, 6, 0.1, 0.14, location=U(0, 2.58, 0), radius_top=0.0, cell="roof.m")
    for yaw, height, icon in SIGNS:
        a = math.radians(yaw)
        ahead = Vector((math.sin(a), 0, math.cos(a)))   # Unity：牌子指的方向
        side = Vector((math.cos(a), 0, -math.sin(a)))   # 牌面的法線
        tilt = rng.uniform(-0.04, 0.04)

        def at(u, v, w):
            p = ahead * u + side * w + Vector((0, height + v + u * tilt, 0))
            return U(*p)
        board = [(-0.32, -0.11), (0.62, -0.11), (0.86, 0.0), (0.62, 0.11), (-0.32, 0.11)]
        hub.plate(bm, board, 0.07, 0.115, at, hub.tone(rng, "plank"))
        hub.plate(bm, [(-0.05, -0.02), (0.05, -0.02), (0.05, 0.02), (-0.05, 0.02)], 0.11, 0.13, at, "iron.d")
        # 圖示兩面都有（從牌子的另一側走過來也看得懂）
        for lo, hi in ((0.105, 0.128), (0.057, 0.08)):
            def icon_at(u, v, w):
                return at(0.36 + u, v, w)
            if icon == "house":
                hub.plate(bm, [(-0.065, -0.075), (0.065, -0.075), (0.065, 0.01), (-0.065, 0.01)], lo, hi, icon_at, "paper.m")
                hub.plate(bm, [(-0.1, 0.01), (0.1, 0.01), (0.0, 0.085)], lo, hi, icon_at, "cloth_red.m")
            elif icon == "anvil":
                hub.plate(bm, [(-0.12, 0.05), (-0.05, 0.005), (0.09, 0.005), (0.09, 0.055)], lo, hi, icon_at, "steel.m")
                hub.plate(bm, [(-0.03, -0.045), (0.05, -0.045), (0.05, 0.005), (-0.03, 0.005)], lo, hi, icon_at, "steel.d")
                hub.plate(bm, [(-0.07, -0.075), (0.09, -0.075), (0.09, -0.045), (-0.07, -0.045)], lo, hi, icon_at, "steel.m")
            elif icon == "flame":
                hub.plate(bm, [(0, -0.08), (0.06, -0.03), (0.035, 0.03), (0.0, 0.085), (-0.045, 0.02), (-0.06, -0.03)], lo, hi, icon_at, "leaf_autumn.m")
                hub.plate(bm, [(0, -0.075), (0.03, -0.035), (0.0, 0.025), (-0.03, -0.035)], lo - 0.004, hi + 0.004, icon_at, "flower_yellow.m")
            else:
                for i in range(8):
                    a0, a1 = math.radians(45 * i), math.radians(45 * i + 45)
                    hub.plate(bm, [(r * math.cos(t), r * math.sin(t)) for r, t in ((0.05, a0), (0.08, a0), (0.08, a1), (0.05, a1))], lo, hi, icon_at, "cloth_blue.l")


def bench(bm, rng):
    """剖半的圓木當座面，兩個樹墩當腳，後面一根靠背的橫木。"""
    r = 0.24
    pts = [(-r, 0.0), (r, 0.0), (r * 0.8, -0.13), (0, -0.2), (-r * 0.8, -0.13)]
    faces = hub.plate(bm, pts, -0.85, 0.85, lambda u, v, w: U(w, 0.46 + v, u), "bark.m")
    layer = bm.faces.layers.int.get(kit.CELL_ATTR)
    for f in faces:
        f.normal_update()
        if abs(f.normal.z) > 0.9 and f.calc_center_median().z > 0.44:
            f[layer] = kit.cell_index("wood_cut.m")
        elif abs(f.normal.x) > 0.9:
            f[layer] = kit.cell_index("wood_cut.l")
    for x in (-0.55, 0.55):
        kit.add_prism(bm, 7, 0.17, 0.3, location=U(x, 0, 0), radius_top=0.14, cell="bark.d", rng=rng, jitter=0.05)
        kit.add_tube(bm, [Vector(U(x, 0.35, -0.2)), Vector(U(x, 0.92, -0.32))], [0.04, 0.035], sides=5, cell="bark.d")
    kit.add_tube(bm, [Vector(U(-0.8, 0.84, -0.27)), Vector(U(0.8, 0.88, -0.27))], [0.06, 0.055], sides=6, cell="bark.l", rng=rng, jitter=0.03)


MODELS = {
    "SM_PlazaPaving": (paving, (200, 1200)),
    "SM_Well": (well, (400, 1500)),
    "SM_LightPost": (light_post, (40, 200)),
    "SM_PaperLantern_A": (lantern_a, (40, 200)),
    "SM_PaperLantern_B": (lantern_b, (40, 200)),
    "SM_Signpost": (signpost, (100, 600)),
    "SM_Bench": (bench, (40, 250)),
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
