"""
休息區的草地植物：深綠短草、兩種小花、三葉草、蕨類（村莊裡），中草與結穗的長草（只長在牆外的森林）；InstancedScatter 鋪，一叢一個網格。

比共用的 SM_Grass_Clump 細：葉片是根部寬、尖端收成一點、中段往外彎的兩節薄片，雙面材質 M_Palette_Foliage、法線朝上（跟地面吃一樣的光）。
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

SEED = 2412
UP = Vector((0, 0, 1))


def direction(angle):
    return Vector((math.cos(angle), math.sin(angle), 0))


def face(bm, points, cell):
    hub.paint(bm, [bm.faces.new([bm.verts.new(p) for p in points])], cell)


def blade(bm, rng, base, angle, height, width, lean, cell):
    """根部 → 中段（往外彎 1/3）→ 尖端。"""
    out = direction(angle)
    side = direction(angle + math.pi / 2 + rng.uniform(-0.7, 0.7)) * width / 2
    mid = base + UP * height * 0.55 + out * lean * height * 0.3
    tip = base + UP * height + out * lean * height
    face(bm, [base - side, base + side, mid + side * 0.8, mid - side * 0.8], cell)
    face(bm, [mid - side * 0.8, mid + side * 0.8, tip], cell)


def tuft(bm, rng, count, height, spread, width, lean, cells):
    for i in range(count):
        a = 2 * math.pi * (i + rng.uniform(-0.4, 0.4)) / count
        d = math.sqrt(rng.random())
        blade(bm, rng, direction(a) * spread * d, a, rng.uniform(*height) * (1 - 0.3 * d), rng.uniform(*width),
              lean[0] + (lean[1] - lean[0]) * d, rng.choice(cells))


def stem(bm, rng, base, angle, height, lean, cell):
    out = direction(angle)
    side = direction(angle + math.pi / 2) * 0.009
    tip = base + UP * height + out * lean * height
    face(bm, [base - side, base + side, tip + side, tip - side], cell)
    return tip


def grass_a(bm, rng):
    tuft(bm, rng, 14, (0.1, 0.18), 0.2, (0.032, 0.048), (0.3, 0.9), ("leaf.m", "leaf.m", "grass.d", "leaf.d"))


def grass_b(bm, rng):
    tuft(bm, rng, 13, (0.26, 0.4), 0.15, (0.032, 0.05), (0.2, 0.7), ("grass.l", "grass.m", "grass.m", "grass.d"))


def grass_c(bm, rng):
    tuft(bm, rng, 13, (0.42, 0.68), 0.15, (0.035, 0.055), (0.15, 0.6), ("grass.m", "moss.m", "grass.d", "moss.l"))
    for _ in range(4):
        a = rng.uniform(0, 2 * math.pi)
        tip = stem(bm, rng, direction(a) * 0.06, a, rng.uniform(0.62, 0.8), 0.25, "dry_grass.m")
        side = direction(a + math.pi / 2) * 0.022
        face(bm, [tip - UP * 0.02, tip + UP * 0.06 + side, tip + UP * 0.17 + direction(a) * 0.03, tip + UP * 0.06 - side], "dry_grass.l")


def flowers(bm, rng, heads, count, height, radius):
    tuft(bm, rng, 7, (0.1, 0.17), 0.14, (0.03, 0.045), (0.3, 0.8), ("leaf.m", "grass.d"))
    for i in range(count):
        a = 2 * math.pi * (i + rng.uniform(-0.3, 0.3)) / count
        top = stem(bm, rng, direction(a) * rng.uniform(0.03, 0.13), a, rng.uniform(*height), 0.25, "stem.m")
        head = rng.choice(heads)
        spin = rng.uniform(0, math.pi)
        tilt = direction(a) * 0.25 + UP
        tilt.normalize()
        u = tilt.cross(direction(a + math.pi / 2)).normalized()
        v = tilt.cross(u)
        ring = [top + (u * math.cos(spin + k * math.pi / 5) + v * math.sin(spin + k * math.pi / 5)) * radius * (1 if k % 2 == 0 else 0.55) for k in range(10)]
        face(bm, ring, head)
        face(bm, [top + tilt * 0.008 + (u * math.cos(k * math.pi / 2) + v * math.sin(k * math.pi / 2)) * radius * 0.3 for k in range(4)], "daisy_center.m")


def flower_a(bm, rng):
    flowers(bm, rng, ("flower_white.m", "flower_white.l", "flower_yellow.m"), 5, (0.18, 0.3), 0.055)


def flower_b(bm, rng):
    flowers(bm, rng, ("tongue.m", "tongue.l", "cloth_blue.l"), 5, (0.2, 0.34), 0.05)


def clover(bm, rng):
    """貼地的一片三葉草：一枝三片小葉。"""
    for i in range(9):
        a = rng.uniform(0, 2 * math.pi)
        c = direction(a) * 0.26 * math.sqrt(rng.random()) + UP * rng.uniform(0.04, 0.09)
        turn = rng.uniform(0, 2 * math.pi)
        cell = rng.choice(("leaf.l", "leaf.m", "stem.m"))
        for k in range(3):
            b = turn + k * 2 * math.pi / 3
            out, side = direction(b), direction(b + math.pi / 2)
            face(bm, [c, c + out * 0.045 - side * 0.032 + UP * 0.006, c + out * 0.07, c + out * 0.045 + side * 0.032 + UP * 0.006], cell)


def fern(bm, rng):
    """八枝往外垂的羽葉：每枝一條折彎的葉片，邊緣做成鋸齒。"""
    n = 8
    for i in range(n):
        a = 2 * math.pi * (i + rng.uniform(-0.25, 0.25)) / n
        out, side = direction(a), direction(a + math.pi / 2)
        length = rng.uniform(0.5, 0.75)
        cell = rng.choice(("leaf.m", "leaf.l", "leaf.d", "pine.l"))
        points = [out * length * t + UP * (0.55 * length * math.sin(math.pi * 0.72 * t)) for t in (0, 0.25, 0.5, 0.75, 1.0)]
        widths = (0.02, 0.12, 0.13, 0.085, 0.0)
        for k in range(4):
            p, q = points[k], points[k + 1]
            w0, w1 = widths[k], widths[k + 1] * 0.62
            tip = q * 0.35 + p * 0.65
            for s in (1, -1):
                face(bm, [p, tip + side * s * max(w0, widths[k + 1]) + UP * -0.01, q + side * s * w1 * 0.35, q] if w1 > 0 else [p, tip + side * s * w0 * 0.8, q], cell)


MODELS = {
    "SM_HubGrass_A": grass_a, "SM_HubGrass_B": grass_b, "SM_HubGrass_C": grass_c,
    "SM_HubFlower_A": flower_a, "SM_HubFlower_B": flower_b, "SM_HubClover": clover, "SM_HubFern": fern,
}


def build(name, fn, seed):
    rng = hub.rng_for(seed)
    col = kit.begin(name)
    bm = kit.new_bmesh()
    fn(bm, rng)
    obj = kit.make_object(name, bm, col, recalc=False)
    kit.finalize(obj, base_material=kit.MAT_FOLIAGE, recalc=False)
    kit.normals_up(obj)
    return hub.export(name, [obj], (20, 140), scale_ref=False)


result = {name: build(name, fn, SEED + i) for i, (name, fn) in enumerate(MODELS.items())}

if __name__ == "__main__":
    import json
    print("RESULT_JSON " + json.dumps(result, default=str, ensure_ascii=False))
