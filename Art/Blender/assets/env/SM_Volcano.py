"""
熔岩山頂的遠景火山 SM_Volcano_<變體>（ART_STYLE「熔岩山頂」：取代 Builder 拼的圓錐山）。

往上收得越來越陡的山體，山頂是缺角的火山口；_Glow 是火山口裡的熔岩與往下流的幾條，Unity 端只在會發光的那幾座留著。
底半徑 20 m、高 24 m，軸心在底部中心，Unity 端依位置縮放。A 完整的火山口、B 崩掉一邊。
"""
import math
import os
import random
import sys

from mathutils import Vector

_HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (os.path.join(_HERE, "..", "..", "lib"), _HERE):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import lowpoly_kit as kit  # noqa: E402
import SM_LavaRock as lava  # noqa: E402
import SM_Temple as temple  # noqa: E402

RADIUS, HEIGHT, SIDES = 20.0, 24.0, 13
# (高度比例, 半徑比例)
PROFILE = [(0.0, 1.0), (0.18, 0.74), (0.4, 0.5), (0.63, 0.335), (0.84, 0.235), (1.0, 0.185)]
VARIANTS = {"A": dict(seed=371, breach=0.0, streams=4), "B": dict(seed=372, breach=0.3, streams=3)}


def build(p):
    rng = random.Random(p["seed"])
    bm, glow = kit.new_bmesh(), kit.new_bmesh()
    ridge = [rng.uniform(0.86, 1.16) for _ in range(SIDES)]
    side = rng.uniform(0, math.tau)
    rings = []
    for f, rf in PROFILE:
        row = []
        for k in range(SIDES):
            a = math.tau * (k + rng.uniform(-0.12, 0.12)) / SIDES
            low = p["breach"] * max(0.0, math.cos(a - side)) if f > 0.8 else 0.0
            r = RADIUS * rf * (1 + (ridge[k] - 1) * (1 - f * 0.6)) * rng.uniform(0.95, 1.05)
            row.append(bm.verts.new((math.cos(a) * r, math.sin(a) * r, HEIGHT * (f - low) + (rng.uniform(-0.5, 0.5) if f > 0 else 0))))
        rings.append(row)
    pool_z = HEIGHT * (0.88 - p["breach"] * 0.45)
    inner = [bm.verts.new((v.co.x * 0.62, v.co.y * 0.62, pool_z)) for v in rings[-1]]
    faces = temple.loft(bm, rings + [inner])
    layer = kit._layer(bm)
    for f in faces:
        f.normal_update()
        z = f.normal.z
        f[layer] = kit.cell_index("stone_dark.m" if z > 0.62 else "stone_dark.d" if z > 0.4 else rng.choice(("dark.l", "dark.m")))
    disc = [glow.verts.new((v.co.x * 1.02, v.co.y * 1.02, pool_z + 0.25)) for v in inner]
    glow.faces.new(disc)
    # 往下流：從火山口最低的缺口開始，沿著稜線走
    order = sorted(range(SIDES), key=lambda k: rings[-1][k].co.z)
    for n, k in enumerate(order[:p["streams"]]):
        stop = rng.randint(1, 3) if n else 1
        pts = []
        for i in range(stop, len(rings)):
            a = rings[i][k].co
            pts.append(a.copy())
            if i + 1 < len(rings):
                pts.append(a.lerp(rings[i + 1][k].co, 0.5) + Vector((rng.uniform(-0.15, 0.15), rng.uniform(-0.15, 0.15), 0)))
        nrm = [Vector((q.x, q.y, math.hypot(q.x, q.y) * 0.7)).normalized() for q in pts]
        lava.ribbon(glow, [q + m * 0.18 for q, m in zip(pts, nrm)], nrm, rng.uniform(0.45, 0.8))
    return bm, glow


if __name__ in ("__main__", "<run_path>"):
    for v, p in VARIANTS.items():
        temple.export(f"SM_Volcano_{v}", *build(p), budget=(80, 600))
