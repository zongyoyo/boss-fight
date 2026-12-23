"""
休息區小屋的後院：蘋果樹（A 靠著梯子）、雞舍、雞、蜂箱、蘋果籃、飼料槽。

座標照 Unity 站點本地想（hub.U），軸心在地面中心，正面是 Unity +Z。
雞的頭是子物件 <名稱>_Head，軸心在脖子，ChickenFlock 轉它做啄地的動作。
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
SEED = 2512
NECK = (0.0, 0.33, 0.13)


def tube(bm, points, radii, cell, sides=6, rng=None, jitter=0.0):
    return kit.add_tube(bm, [Vector(U(*p)) for p in points], list(radii), sides=sides, cell=cell, rng=rng, jitter=jitter)


def apple(bm, rng, pos, r=0.075):
    kit.add_tube(bm, [Vector(U(pos[0], pos[1] + r * k, pos[2])) for k in (-0.85, 0.1, 0.8)], [r * 0.45, r, r * 0.5], sides=5, cell=rng.choice(("cloth_red.l", "leaf_red.l", "cloth_red.m")))


def apple_tree(bm, rng, height, blobs, apples, ladder):
    """歪一點的樹幹分三叉，樹冠是幾團壓扁的葉球，蘋果嵌在葉球外側。樹冠底要高過 2.7 m：第三人稱鏡頭約在 2.5 m 高，低了會埋進葉子裡。"""
    fork = height * 0.55
    tube(bm, [(0, -0.05, 0), (0.05, fork * 0.5, 0.03), (0.0, fork, 0.0)], (0.2, 0.14, 0.12), "bark.m", sides=7, rng=rng, jitter=0.05)
    for a in (20, 140, 260):
        s, c = math.sin(math.radians(a)), math.cos(math.radians(a))
        tube(bm, [(0, fork - 0.05, 0), (s * 0.35, fork + 0.35, c * 0.35), (s * 0.6, fork + 0.8, c * 0.6)], (0.09, 0.07, 0.04), "bark.l", sides=5)
    for x, y, z, r in blobs:
        verts, faces = kit.add_icosphere(bm, r, 2, location=U(x, height * y, z), scale=(1.05, 1.05, 0.78), cell="leaf.m", rng=rng, jitter=0.09)
        layer = bm.faces.layers.int.get(kit.CELL_ATTR)
        for f in faces:
            f.normal_update()
            up = f.normal.z + rng.uniform(-0.25, 0.25)
            f[layer] = kit.cell_index("leaf.l" if up > 0.45 else "leaf.m" if up > -0.35 else "leaf.d")
    for _ in range(apples):
        x, y, z, r = rng.choice(blobs)
        a, e = rng.uniform(0, 2 * math.pi), rng.uniform(-0.75, 0.35)
        apple(bm, rng, (x + math.sin(a) * math.cos(e) * r * 1.02, height * y + math.sin(e) * r * 0.8, z + math.cos(a) * math.cos(e) * r * 1.02))
    for _ in range(3):
        a, d = rng.uniform(0, 2 * math.pi), rng.uniform(0.7, 1.3)
        apple(bm, rng, (math.sin(a) * d, 0.06, math.cos(a) * d), 0.065)
    if ladder:
        for x in (-0.2, 0.2):
            tube(bm, [(x * 1.25, 0, 1.15), (x, 3.1, 0.3)], (0.035, 0.03), "plank.m", sides=4)
        for k in range(9):
            t = (k + 0.7) / 9.6
            hub.box(bm, (0.46 - 0.08 * t, 0.045, 0.05), (0, 3.1 * t, 1.15 - 0.85 * t), cell="plank.l")


def apple_tree_a(bm, rng):
    apple_tree(bm, rng, 4.6, [(0, 0.9, 0, 0.98), (0.75, 0.78, 0.25, 0.72), (-0.65, 0.8, 0.35, 0.74), (-0.1, 0.78, -0.8, 0.74)], 24, True)


def apple_tree_b(bm, rng):
    apple_tree(bm, rng, 4.2, [(0.1, 0.9, 0.05, 0.9), (-0.62, 0.8, 0.0, 0.66), (0.48, 0.78, -0.52, 0.66), (0.3, 0.79, 0.62, 0.62)], 18, False)


def coop(bm, rng):
    """架高的木板雞舍：四腳、橫板牆、兩坡木瓦屋頂、圓窗、門洞與有橫條的斜坡、側邊的下蛋箱。"""
    w, d, y0, wall = 1.5, 1.2, 0.45, 0.8
    for x in (-w / 2 + 0.06, w / 2 - 0.06):
        for z in (-d / 2 + 0.06, d / 2 - 0.06):
            hub.box(bm, (0.1, y0 + wall, 0.1), (x, 0, z), cell="plank_dark.m", base=True, rng=rng, jitter=0.01)
    hub.box(bm, (w, 0.08, d), (0, y0, 0), cell="plank_dark.l")
    rows = 5
    for k in range(rows):
        y = y0 + 0.04 + (k + 0.5) * wall / rows
        h = wall / rows - 0.012
        for z in (-d / 2, d / 2):
            hub.box(bm, (w - 0.02, h, 0.05), (0, y, z), cell=hub.tone(rng, "cloth_red"), rng=rng, jitter=0.008)
        for x in (-w / 2, w / 2):
            hub.box(bm, (0.05, h, d - 0.02), (x, y, 0), cell=hub.tone(rng, "cloth_red"), rng=rng, jitter=0.008)
    top, ridge = y0 + 0.04 + wall, 0.52
    for z in (-d / 2, d / 2):
        hub.plate(bm, [(-w / 2, top), (w / 2, top), (0, top + ridge)], z - 0.025, z + 0.025, lambda u, v, s: U(u, v, s), "cloth_red.m")
    slope = math.atan2(ridge, w / 2)
    for side in (1, -1):
        for band in range(4):
            q = 0.12 + band * 0.235
            hub.box(bm, (0.29, 0.045, d + 0.34), (side * q * math.cos(slope), top + ridge + 0.03 - q * math.sin(slope), 0),
                    rotation=(0, -side * math.degrees(slope), 0), cell=hub.tone(rng, "thatch"), rng=rng, jitter=0.01)
    hub.box(bm, (0.12, 0.07, d + 0.4), (0, top + ridge + 0.05, 0), cell="plank_dark.m")
    z = d / 2 + 0.03
    hub.box(bm, (0.44, 0.52, 0.03), (-0.28, y0 + 0.32, z), cell="dark.m")
    for x in (-0.53, -0.03):
        hub.box(bm, (0.06, 0.58, 0.05), (x, y0 + 0.33, z), cell="paper.m")
    hub.box(bm, (0.56, 0.06, 0.05), (-0.28, y0 + 0.62, z), cell="paper.m")
    hub.plate(bm, [(0.42 + 0.15 * math.cos(math.radians(45 * i + 22.5)), y0 + 0.5 + 0.15 * math.sin(math.radians(45 * i + 22.5))) for i in range(8)], z - 0.01, z + 0.02, lambda u, v, s: U(u, v, s), "lantern.d")
    ramp = math.degrees(math.atan2(y0, 0.85))
    hub.box(bm, (0.42, 0.045, 0.98), (-0.28, y0 / 2 + 0.02, d / 2 + 0.46), rotation=(ramp, 0, 0), cell="plank.m")
    for k in range(5):
        t = (k + 0.5) / 5
        hub.box(bm, (0.42, 0.03, 0.04), (-0.28, y0 * (1 - t) + 0.055, d / 2 + 0.05 + 0.84 * t), rotation=(ramp, 0, 0), cell="plank_dark.m")
    hub.box(bm, (0.42, 0.36, 0.8), (w / 2 + 0.2, y0 + 0.24, 0), cell="cloth_red.m", rng=rng, jitter=0.01)
    hub.box(bm, (0.52, 0.05, 0.9), (w / 2 + 0.21, y0 + 0.46, 0), rotation=(0, -14, 0), cell="thatch.d")


def hen(body, head, rng, colors):
    base, shade, tail = colors
    verts, faces = kit.add_icosphere(body, 0.17, 1, location=U(0, 0.25, -0.02), scale=(0.82, 1.2, 0.86), cell=base)
    hub.plate(body, [(-0.05, 0.26), (0.03, 0.2), (0.06, 0.44), (-0.02, 0.5), (-0.1, 0.42)], -0.045, 0.045, lambda u, v, w: U(w, v, -0.2 - u * 0.9), tail)
    for x in (-0.135, 0.135):
        hub.plate(body, [(-0.13, 0.3), (0.08, 0.31), (0.1, 0.23), (-0.02, 0.18), (-0.16, 0.23)], x - 0.014, x + 0.014, lambda u, v, w: U(w, v, u), shade)
        kit.add_prism(body, 4, 0.013, 0.13, location=U(x * 0.45, 0.01, 0.0), cell="flower_yellow.d")
        hub.box(body, (0.05, 0.015, 0.1), (x * 0.45, 0.008, 0.025), cell="flower_yellow.d")
    nx, ny, nz = NECK
    kit.add_prism(head, 6, 0.085, 0.13, location=U(nx, ny - 0.05, nz - 0.01), rotation=(12, 0, 0), radius_top=0.06, cell=base)
    kit.add_icosphere(head, 0.075, 1, location=U(nx, ny + 0.12, nz + 0.03), cell=base)
    hub.plate(head, [(-0.06, 0.0), (0.05, 0.0), (0.04, 0.055), (0.012, 0.03), (-0.01, 0.065), (-0.03, 0.03), (-0.055, 0.045)][:5], -0.012, 0.012, lambda u, v, w: U(w, ny + 0.17 + v, nz + 0.03 + u), "cloth_red.l")
    kit.add_prism(head, 4, 0.028, 0.07, location=U(nx, ny + 0.115, nz + 0.09), rotation=(90, 0, 0), radius_top=0.0, cell="flower_yellow.m")
    hub.box(head, (0.02, 0.045, 0.02), (nx, ny + 0.065, nz + 0.1), cell="cloth_red.l")
    for x in (-0.066, 0.066):
        hub.box(head, (0.012, 0.022, 0.022), (x, ny + 0.135, nz + 0.055), cell="dark.d")


def beehive(bm, rng, group):
    for x in (-0.2, 0.2):
        for z in (-0.18, 0.18):
            hub.box(bm, (0.07, 0.24, 0.07), (x, 0, z), cell="plank_dark.m", base=True)
    hub.box(bm, (0.62, 0.05, 0.66), (0, 0.24, 0.05), cell="plank.m", base=True)
    y = 0.29
    for h, tone in ((0.3, "m"), (0.24, "l"), (0.2, "m")):
        hub.box(bm, (0.52, h - 0.012, 0.48), (0, y, 0), cell=f"{group}.{tone}", base=True, rng=rng, jitter=0.008)
        hub.box(bm, (0.16, 0.035, 0.03), (0, y + h * 0.62, 0.245), cell="plank_dark.m")
        y += h
    hub.box(bm, (0.6, 0.07, 0.56), (0, y, 0), cell="iron.l", base=True, rng=rng, jitter=0.008)
    hub.box(bm, (0.22, 0.1, 0.18), (0.08, y + 0.07, 0), cell="stone.m", base=True, rng=rng, jitter=0.06)
    hub.box(bm, (0.3, 0.035, 0.02), (0, 0.32, 0.243), cell="dark.m")


def basket(bm, rng):
    kit.add_prism(bm, 9, 0.24, 0.26, location=U(0, 0, 0), radius_top=0.3, cell="rope.m", rng=rng, jitter=0.02)
    for y, r in ((0.05, 0.262), (0.14, 0.283), (0.23, 0.305)):
        kit.add_prism(bm, 9, r, 0.035, location=U(0, y, 0), radius_top=r + 0.006, cell="rope.d")
    for i in range(9):
        a, d = i * 2.4, 0.19 * math.sqrt((i + 0.3) / 9)
        apple(bm, rng, (math.sin(a) * d, 0.29 + 0.05 * (i < 3), math.cos(a) * d), 0.078)
    tube(bm, [(0.29 * math.cos(math.radians(t)), 0.24 + 0.32 * math.sin(math.radians(t)), 0) for t in range(0, 181, 30)], [0.02] * 7, "rope.d", sides=4)


def trough(bm, rng):
    hub.plate(bm, [(-0.16, 0.1), (0.16, 0.1), (0.24, 0.32), (-0.24, 0.32)], -0.6, 0.6, lambda u, v, w: U(w, v, u), "plank.m")
    hub.plate(bm, [(-0.17, 0.322), (0.17, 0.322), (0.12, 0.34), (-0.12, 0.34)], -0.55, 0.55, lambda u, v, w: U(w, v, u), "wood_cut.l")
    for x in (-0.48, 0.48):
        hub.box(bm, (0.07, 0.14, 0.42), (x, 0, 0), cell="plank_dark.m", base=True)
    for x in (-0.62, 0.62):
        hub.plate(bm, [(-0.17, 0.08), (0.17, 0.08), (0.27, 0.37), (-0.27, 0.37)], x - 0.025, x + 0.025, lambda u, v, w: U(w, v, u), "plank_dark.l")


MODELS = {
    "SM_AppleTree_A": (apple_tree_a, (500, 3600)),
    "SM_AppleTree_B": (apple_tree_b, (400, 3000)),
    "SM_Coop": (coop, (300, 1100)),
    "SM_Beehive_A": (lambda bm, rng: beehive(bm, rng, "dog_cream"), (60, 250)),
    "SM_Beehive_B": (lambda bm, rng: beehive(bm, rng, "flower_yellow"), (60, 250)),
    "SM_AppleBasket": (basket, (200, 1200)),
    "SM_Trough": (trough, (30, 150)),
}
HENS = {
    "SM_Chicken_A": ("flower_white.m", "flower_white.l", "paper.d"),
    "SM_Chicken_B": ("dog_fur.d", "leather.m", "bark.d"),
}


def build(name, fn, budget, seed):
    rng = hub.rng_for(seed)
    col = kit.begin(name)
    bm = kit.new_bmesh()
    fn(bm, rng)
    return hub.export(name, [hub.make(name, bm, col)], budget)


def build_hen(name, colors, seed):
    rng = hub.rng_for(seed)
    col = kit.begin(name)
    body, head = kit.new_bmesh(), kit.new_bmesh()
    hen(body, head, rng, colors)
    root = hub.make(name, body, col)
    neck = hub.make(f"{name}_Head", head, col, origin=U(*NECK))
    neck.parent = root
    return hub.export(name, [root, neck], (100, 500), scale_ref=False)


result = {name: build(name, fn, budget, SEED + i) for i, (name, (fn, budget)) in enumerate(MODELS.items())}
result.update({name: build_hen(name, colors, SEED + 50 + i) for i, (name, colors) in enumerate(HENS.items())})

if __name__ == "__main__":
    import json
    print("RESULT_JSON " + json.dumps(result, default=str, ensure_ascii=False))
