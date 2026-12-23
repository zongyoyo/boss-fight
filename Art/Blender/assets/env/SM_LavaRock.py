"""
熔岩山頂的岩石 SM_Basalt_<變體>、SM_LavaSpire_<變體>（ART_STYLE「熔岩山頂」：取代 Builder 拼的六角柱）。

Basalt：一叢擠在一起、高低錯落的六角玄武岩柱，站在一根往下伸進雲海的岩座上，立在懸崖外側。A 高、B 寬而矮、C 小叢。
LavaSpire：彎向 -Y（Unity 的 +Z，擺的時候朝場地中央）的巨大岩刺，旁邊帶幾根小刺，放在更外圈當剪影。
z = 0 是山頂地面的高度，軸心在 (0, 0, 0)；岩座往下到 BASE_Z。
每個 FBX 兩個物件：<名稱>_Rock（M_Palette）與 <名稱>_Glow（表面往上爬的熔岩裂縫，M_Palette_Emissive）；Unity 端把 Glow 換成熔岩材質、跟地上的裂痕一起脈動。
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

importlib.reload(kit)

BASE_Z = -26.0
GLOW_LIFT = 0.03     # 裂縫浮在岩面上的距離，太近會跟岩面打架
BASALT = {
    # rings：六角格往外幾圈；keep：最外圈留下的機率；cell：一根柱的外接圓半徑；top：最高一根的高度；fall：每離高點 1 m 矮多少
    "A": dict(seed=211, rings=2, keep=0.7, cell=0.62, top=3.6, fall=1.55, peak=(0.5, 0.3), cracks=5),
    "B": dict(seed=212, rings=3, keep=0.5, cell=0.6, top=2.0, fall=0.95, peak=(-0.9, 0.2), cracks=6),
    "C": dict(seed=213, rings=1, keep=0.85, cell=0.7, top=1.4, fall=1.5, peak=(0.2, -0.4), cracks=3),
}
SPIRE = {
    # spikes：(x, y, 根部半徑, 高, 往 -Y 彎多少 m, 往 X 歪多少 m, 邊數)
    "A": dict(seed=221, cracks=5, spikes=[(0, 0, 2.5, 12.5, 4.6, 0.5, 7), (2.6, 0.7, 1.4, 6.2, 1.9, 1.2, 6), (-2.3, 0.4, 1.2, 4.6, 1.3, -1.0, 6)]),
    "B": dict(seed=222, cracks=5, spikes=[(-1.2, 0, 2.0, 9.4, 3.2, -1.3, 7), (1.6, 0.3, 1.8, 7.6, 2.8, 1.4, 6), (0.2, 1.8, 1.3, 5.0, 0.8, 0.1, 6)]),
    "C": dict(seed=223, cracks=4, spikes=[(0, 0, 1.9, 7.2, 3.0, -0.6, 6), (1.9, 0.5, 1.1, 3.8, 1.1, 0.9, 5)]),
}


def ribbon(bm, points, normals, width):
    """沿著 points 的裂縫：頭尾收尖，浮在面上。points 由下往上。"""
    n = len(points)
    prev = None
    for i, (p, nrm) in enumerate(zip(points, normals)):
        along = (points[min(i + 1, n - 1)] - points[max(i - 1, 0)]).normalized()
        side = along.cross(nrm).normalized()
        w = width * math.sin(math.pi * (0.12 + 0.88 * i / (n - 1))) if i < n - 1 else 0.0
        c = p + nrm * GLOW_LIFT
        cur = (bm.verts.new(c - side * w), bm.verts.new(c + side * w)) if w > 1e-4 else (bm.verts.new(c),)
        if prev:
            quad = [prev[0], prev[1], *reversed(cur)] if len(cur) == 2 else [prev[0], prev[1], cur[0]]
            f = bm.faces.new(quad)
            f.normal_update()
            if f.normal.dot(nrm) < 0:
                f.normal_flip()
        prev = cur


def pedestal(bm, rng, radius, top_z, sides, center=(0.0, 0.0)):
    """往下伸進雲海的岩座：到 -10 m 前幾乎垂直（掉下懸崖的空隙不能變窄），再往下才變寬。"""
    levels = [(top_z, 0.94), (top_z - 2.2, 1.0), (top_z - 6.5, 0.86), (-14.0, 1.0), (BASE_Z, 1.5)]
    rings = []
    for li, (z, s) in enumerate(levels):
        ring = []
        for k in range(sides):
            a = 2 * math.pi * (k + rng.uniform(-0.22, 0.22)) / sides
            r = radius * s * rng.uniform(0.82, 1.04)
            dz = rng.uniform(-0.7, 0.5) if 0 < li < len(levels) - 1 else 0.0
            ring.append(bm.verts.new((center[0] + math.cos(a) * r, center[1] + math.sin(a) * r, z + dz)))
        rings.append(ring)
    faces = [bm.faces.new(rings[0])]
    for hi, lo in zip(rings, rings[1:]):
        for k in range(sides):
            j = (k + 1) % sides
            faces.append(bm.faces.new((lo[k], lo[j], hi[j])))
            faces.append(bm.faces.new((lo[k], hi[j], hi[k])))
    faces.append(bm.faces.new(list(reversed(rings[-1]))))
    kit.shade_faces(bm, faces, "dark", up=0.35, down=-0.2)
    return faces


def add_column(bm, rng, x, y, r, top, bottom):
    """一根六角柱：頂面微斜、邊緣削一圈，柱身中間可能斷開錯位一點。"""
    turn = math.radians(rng.uniform(-4, 4))
    tilt = Vector((rng.uniform(-0.16, 0.16), rng.uniform(-0.16, 0.16)))
    cut = top - rng.uniform(0.9, 2.6)
    shift = Vector((rng.uniform(-0.05, 0.05), rng.uniform(-0.05, 0.05), 0))
    spec = [(bottom, 0.96, Vector((0, 0, 0)), 0), (cut, 0.96, Vector((0, 0, 0)), 0), (cut + 0.05, 0.9, shift, 0),
            (cut + 0.12, 0.97, shift, 0), (top - 0.13, 0.95, shift, 1), (top, 0.76, shift, 1)]
    rings = []
    for z, s, off, tilted in spec:
        ring = []
        for k in range(6):
            a = turn + math.pi / 3 * k
            c = Vector((math.cos(a), math.sin(a)))
            ring.append(bm.verts.new((x + off.x + c.x * r * s, y + off.y + c.y * r * s, z + (c.dot(tilt) * r * s if tilted else 0))))
        rings.append(ring)
    sides, bevel = [], []
    for i, (lo, hi) in enumerate(zip(rings, rings[1:])):
        for k in range(6):
            j = (k + 1) % 6
            (bevel if i == len(rings) - 2 else sides).append(bm.faces.new((lo[k], lo[j], hi[j], hi[k])))
    cap = bm.faces.new(rings[-1])
    layer = kit._layer(bm)
    tone = rng.choice(["dark.l", "dark.m", "stone_dark.d", "dark.l"])
    for f in sides:
        f[layer] = kit.cell_index(tone)
    for f in bevel:
        f[layer] = kit.cell_index("stone_dark.l")
    cap[layer] = kit.cell_index(rng.choice(["stone_dark.m", "stone_dark.m", "stone_dark.d"]))


def build_basalt(p):
    rng = random.Random(p["seed"])
    rock, glow = kit.new_bmesh(), kit.new_bmesh()
    r = p["cell"]
    cells = {}
    for q in range(-p["rings"], p["rings"] + 1):
        for s in range(-p["rings"], p["rings"] + 1):
            d = max(abs(q), abs(s), abs(q + s))
            if d > p["rings"] or (d == p["rings"] and rng.random() > p["keep"]):
                continue
            # 平邊相貼的六角格（頂點在 0、60、120 度）
            x, y = 1.5 * r * q, math.sqrt(3) * r * (s + q / 2)
            h = p["top"] - p["fall"] * math.hypot(x - p["peak"][0], y - p["peak"][1]) + rng.uniform(-0.45, 0.45)
            cells[(q, s)] = (x, y, max(h, -2.6))
    for x, y, h in cells.values():
        add_column(rock, rng, x, y, r * rng.uniform(0.95, 1.0), h, min(h - 3.5, -4.2) - rng.uniform(0, 1.6))
    radius = max(math.hypot(x, y) for x, y, _ in cells.values()) + r * 0.55
    pedestal(rock, rng, radius, -3.4, 9)
    # 裂縫：挑外側沒有鄰居的柱面，由下往上爬
    open_faces = []
    for (q, s), (x, y, h) in cells.items():
        for i, (dq, ds) in enumerate([(1, 0), (0, 1), (-1, 1), (-1, 0), (0, -1), (1, -1)]):
            other = cells.get((q + dq, s + ds))
            if other is None or other[2] < h - 1.6:
                a = math.radians(30 + 60 * i)
                open_faces.append((x, y, h, a, other[2] if other else -4.0))
    rng.shuffle(open_faces)
    for x, y, h, a, low in open_faces[:p["cracks"]]:
        nrm = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-nrm.y, nrm.x, 0))
        z0, z1 = max(low, -4.0), h - rng.uniform(0.35, 0.9)
        if z1 - z0 < 0.8:
            continue
        steps = max(4, int((z1 - z0) / 0.55))
        pts = [Vector((x, y, 0)) + nrm * r * 0.866 * 0.99 + side * rng.uniform(-0.24, 0.24) * r + Vector((0, 0, z0 + (z1 - z0) * i / steps)) for i in range(steps + 1)]
        ribbon(glow, pts, [nrm] * len(pts), rng.uniform(0.05, 0.085))
    return rock, glow


def add_spike(rock, glow, rng, spec, cracks):
    x, y, radius, height, bend, lean, sides = spec
    levels = [-0.45, 0.0, 0.16, 0.33, 0.5, 0.66, 0.8, 0.91]
    rings, centers = [], []
    phase = rng.uniform(0, math.tau)
    ridge = [rng.uniform(0.78, 1.18) for _ in range(sides)]
    for f in levels:
        t = max(f, 0.0)
        z = height * f
        c = Vector((x + lean * t ** 1.6, y - bend * t ** 2.1, z))
        # 根部粗、往上收；每層有自己的鼓起，做出一節節崩裂的輪廓
        rr = radius * (1.12 if f < 0 else (1 - t) ** 0.78 * rng.uniform(0.92, 1.12) + 0.03)
        ring = []
        for k in range(sides):
            a = phase + math.tau * (k + rng.uniform(-0.12, 0.12)) / sides + t * 0.7
            ring.append(rock.verts.new(c + Vector((math.cos(a) * rr * ridge[k], math.sin(a) * rr * ridge[k], rng.uniform(-0.05, 0.05) * height * (0 < f)))))
        rings.append(ring)
        centers.append(c)
    tip = rock.verts.new((x + lean, y - bend, height))
    faces = []
    for lo, hi in zip(rings, rings[1:]):
        for k in range(sides):
            j = (k + 1) % sides
            faces.append(rock.faces.new((lo[k], lo[j], hi[j])))
            faces.append(rock.faces.new((lo[k], hi[j], hi[k])))
    for k in range(sides):
        faces.append(rock.faces.new((rings[-1][k], rings[-1][(k + 1) % sides], tip)))
    layer = kit._layer(rock)
    for f in faces:
        f.normal_update()
        up = f.normal.z
        f[layer] = kit.cell_index("stone_dark.l" if up > 0.42 else "stone_dark.m" if up > 0.16 else rng.choice(["stone_dark.d", "stone_dark.d", "dark.l"]) if up > -0.2 else "dark.m")
    # 裂縫沿著一條稜面往上爬
    for k in rng.sample(range(sides), min(cracks, sides)):
        j = (k + 1) % sides
        top = rng.randint(3, 6)
        pts, nrms = [], []
        for i in range(1, top + 1):
            for sub in ((0.0, 0.5) if i < top else (0.0,)):
                a, b = rings[i][k].co.lerp(rings[min(i + 1, len(rings) - 1)][k].co, sub), rings[i][j].co.lerp(rings[min(i + 1, len(rings) - 1)][j].co, sub)
                # 一個稜面是兩個三角形（對角線 lo[k]–hi[j]）：貼著對角線那側走，裂縫才不會陷進面裡
                p = a.lerp(b, rng.uniform(0.35, 0.65))
                out = (p - centers[i].lerp(centers[min(i + 1, len(rings) - 1)], sub))
                out.z = 0
                pts.append(p + out.normalized() * 0.05)
                nrms.append(out.normalized())
        ribbon(glow, pts, nrms, 0.045 * radius + 0.02)


def build_spire(p):
    rng = random.Random(p["seed"])
    rock, glow = kit.new_bmesh(), kit.new_bmesh()
    for i, s in enumerate(p["spikes"]):
        add_spike(rock, glow, rng, s, p["cracks"] if i == 0 else 2)
    radius = max(math.hypot(s[0], s[1]) + s[2] for s in p["spikes"])
    pedestal(rock, rng, radius, -1.6, 10)
    return rock, glow


def export(name, rock, glow, budget):
    col = kit.begin(name)
    objs = [kit.make_object(name + "_Rock", rock, col), kit.make_object(name + "_Glow", glow, col)]
    kit.finalize(objs[0])
    kit.paint(objs[1], "ember.l")
    kit.finalize(objs[1])
    report = kit.check(objs, budget=budget, pivots={name + "_Rock": (0, 0, 0)})
    # 預覽只看山頂上下，岩座太長會把主體縮得很小
    report["sheet"] = kit.contact_sheet(objs, name)
    report["fbx"] = kit.export_fbx(objs, f"Env/{name}.fbx")
    report["blend"] = kit.save_blend(name)
    return report


if __name__ in ("__main__", "<run_path>"):
    result = {}
    for v, p in BASALT.items():
        result["Basalt_" + v] = export(f"SM_Basalt_{v}", *build_basalt(p), budget=(200, 3000))
    for v, p in SPIRE.items():
        result["LavaSpire_" + v] = export(f"SM_LavaSpire_{v}", *build_spire(p), budget=(150, 1200))
    for k, r in result.items():
        print("RESULT", k, {a: b for a, b in r.items() if a in ("ok", "tris", "issues")})
