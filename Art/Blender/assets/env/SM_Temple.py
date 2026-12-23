"""
熔岩山頂的破碎神殿 SM_Temple*（ART_STYLE「熔岩山頂」）：供奉巨貓的神殿，被火山撐裂後只剩殘骸。

SM_TempleFloor：貼地的碎石板（高 1–3 cm，沒有碰撞），中央是刻著彎月的圓盤，越往外缺得越多；入口岩台有一條石板路（+Y = Unity 的南邊）。
SM_TempleColonnade_A..C：外圍的斷柱殘段，柱子站在三階石台上，石台下是伸進雲海的岩座；-Y 朝場地中央。A 三根帶橫梁、B 兩根一斷、C 矮樁與倒柱。
SM_TempleStatue：北邊的巨貓坐像，左耳與半邊頭崩掉，剩一隻發光的眼睛。
碑文（拉米精靈體，字形外框在 lami_elf/glyphs.json）：石像的台座刻著「月墜之時　躲進石影」；每種斷柱帶好幾句，部件叫 <名稱>_Text<n>，Unity 端一組只留一句。
SM_TempleRuin_A..B：懸崖邊的低矮碎塊（倒下的柱身、斷階），頂端不高，不會擋鏡頭。
z = 0 是山頂地面；發光的部件叫 <名稱>_Glow，Unity 端換成熔岩材質。
"""
import importlib
import json
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.geometry import delaunay_2d_cdt

_HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (os.path.join(_HERE, "..", "..", "lib"), _HERE):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import lowpoly_kit as kit  # noqa: E402
import SM_LavaRock as lava  # noqa: E402  岩座與裂縫的做法共用

importlib.reload(kit)

FLOOR_RADIUS = 16.2
# 每圈石板：(內半徑, 外半徑, 塊數, 缺的機率, 裂成兩半的機率)
FLOOR_RINGS = [(3.5, 5.7, 14, 0.04, 0.3), (5.8, 8.2, 20, 0.1, 0.35), (8.3, 10.9, 26, 0.16, 0.4), (11.0, 13.6, 32, 0.28, 0.4), (13.7, FLOOR_RADIUS, 38, 0.45, 0.35)]
GAP = 0.05
LETTER_LIFT = 0.05  # 字離石面 (m)：再近，從場地另一邊看會跟石面搶深度而閃爍
# 每句四個字與各字的狀態：. 刻痕、g 透出熔岩光、h 崩掉一半、H 崩掉一半又發光、x 整塊不見
VERSES = {
    "A": [("巨貓守月", ".g.g"), ("勿醒睡貓", ".ghg"), ("石影是盾", "ggxg"), ("月落人亡", "g.Hx")],
    "B": [("一刀斬月", "x.gg"), ("群貓跪拜", "hg.x"), ("火山吞廟", "gg.h"), ("獻上罐頭", ".hgg")],
    "C": [("血月升起", "Hg.."), ("狂貓持刀", "hg.g")],
}
STATUE_VERSE = [("月墜之時", "gg.H"), ("躲進石影", "g.gg")]
with open(os.path.join(_HERE, "lami_elf", "glyphs.json"), encoding="utf-8") as _f:
    GLYPHS = json.load(_f)


def tone(bm, faces, light="stone.d", mid="stone_dark.l", dark="stone_dark.m", rng=None, chip="stone.m"):
    """神殿的石頭：朝上亮、側面中、朝下暗；少數面換成崩掉的淺色缺口。"""
    layer = kit._layer(bm)
    for f in faces:
        f.normal_update()
        z = f.normal.z
        c = light if z > 0.45 else dark if z < -0.15 else mid
        if rng and rng.random() < 0.05:
            c = chip
        f[layer] = kit.cell_index(c)


def loft(bm, rings, cap_top=True, cap_bottom=True):
    faces = []
    for lo, hi in zip(rings, rings[1:]):
        n = len(lo)
        for k in range(n):
            j = (k + 1) % n
            faces.append(bm.faces.new((lo[k], lo[j], hi[j], hi[k])))
    if cap_top:
        faces.append(bm.faces.new(rings[-1]))
    if cap_bottom:
        faces.append(bm.faces.new(list(reversed(rings[0]))))
    return faces


def ring(bm, sides, rx, ry, z, x=0.0, y=0.0, turn=0.0, flute=1.0, rng=None, noise=0.0):
    out = []
    for k in range(sides):
        a = turn + math.tau * k / sides
        s = (flute if k % 2 else 1.0) * (1 + (rng.uniform(-noise, noise) if rng else 0))
        out.append(bm.verts.new((x + math.cos(a) * rx * s, y + math.sin(a) * ry * s, z)))
    return out


def box(bm, rng, size, loc, rot=(0, 0, 0), chip=0.03):
    """石塊：八個角各自磨掉一點，不會是完美的方塊。"""
    m = Matrix.Translation(loc) @ Matrix.Rotation(rot[2], 4, "Z") @ Matrix.Rotation(rot[1], 4, "Y") @ Matrix.Rotation(rot[0], 4, "X")
    v = [bm.verts.new(m @ Vector((sx * size[0] / 2, sy * size[1] / 2, sz * size[2] / 2)) + Vector([rng.uniform(-chip, chip) * min(size) for _ in range(3)]))
         for sz in (-1, 1) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    faces = loft(bm, [v[:4], v[4:]])
    tone(bm, faces, rng=rng)
    return faces


# ---------- 石板地 ----------

def clip(poly, p, n):
    """凸多邊形切掉 (x - p)·n > 0 的那一半。"""
    out = []
    for a, b in zip(poly, poly[1:] + poly[:1]):
        da, db = (a - p).dot(n), (b - p).dot(n)
        if da <= 0:
            out.append(a)
        if (da < 0 < db) or (db < 0 < da):
            out.append(a.lerp(b, da / (da - db)))
    return out


def slab(bm, rng, poly, height, cells):
    """一塊石板：頂面往內縮一點當倒角，微微傾斜。"""
    if len(poly) < 3:
        return
    c = sum(poly, Vector((0, 0))) / len(poly)
    tilt = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1))) * 0.004
    lo = [bm.verts.new((p.x, p.y, 0.0)) for p in poly]
    hi = []
    for p in poly:
        q = p + (c - p).normalized() * min(0.05, (c - p).length * 0.2)
        hi.append(bm.verts.new((q.x, q.y, max(0.006, height + (q - c).dot(tilt)))))
    faces = loft(bm, [lo, hi], cap_bottom=False)
    layer = kit._layer(bm)
    for f in faces[:-1]:
        f[layer] = kit.cell_index("stone_dark.l")
    faces[-1][layer] = kit.cell_index(rng.choice(cells))


def sector(r0, r1, a0, a1, steps):
    pts = [Vector((math.cos(a), math.sin(a))) * r1 for a in (a0 + (a1 - a0) * i / steps for i in range(steps + 1))]
    return pts + [Vector((math.cos(a), math.sin(a))) * r0 for a in (a1 + (a0 - a1) * i / steps for i in range(steps + 1))]


def break_slab(bm, rng, poly, height, cells, broken, lost=0.35):
    if not broken:
        slab(bm, rng, poly, height, cells)
        return
    c = sum(poly, Vector((0, 0))) / len(poly) + Vector((rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3)))
    a = rng.uniform(0, math.pi)
    n = Vector((math.cos(a), math.sin(a)))
    slab(bm, rng, clip(poly, c - n * 0.03, n), height, cells)
    if rng.random() > lost:
        slab(bm, rng, clip(poly, c + n * 0.03, -n), height * rng.uniform(0.5, 0.9), cells)


def build_floor():
    rng = random.Random(331)
    bm = kit.new_bmesh()
    stone = ["stone_dark.d", "stone_dark.d", "stone_dark.m", "stone_dark.d", "dark.l"]
    # 中央圓盤：外框一圈窄石、裡面六塊扇形、浮雕彎月
    for i in range(18):
        a0, a1 = math.tau * i / 18 + 0.012, math.tau * (i + 1) / 18 - 0.012
        slab(bm, rng, sector(2.95, 3.42, a0, a1, 2), 0.03, ["stone_dark.l", "stone_dark.m"])
    for i in range(6):
        a0, a1 = math.tau * i / 6 + 0.012, math.tau * (i + 1) / 6 - 0.012
        break_slab(bm, rng, sector(0.02, 2.9, a0, a1, 5), 0.018, ["stone_dark.d", "dark.l"], i in (1, 4), lost=0.0)
    # 彎月：外弧半徑 2.1、內弧圓心往 +X 偏，一段段的四邊形
    steps, outer, inner = 14, [], []
    for i in range(steps + 1):
        a = math.radians(52) + math.radians(256) * i / steps
        outer.append(Vector((math.cos(a), math.sin(a))) * 2.1)
        t = math.sin(math.pi * i / steps)
        inner.append(outer[-1] * (1 - 0.42 * t ** 0.8))
    layer = kit._layer(bm)
    for i in range(steps):
        if i == 9:
            continue  # 裂掉的一段
        quad = [bm.verts.new((p.x, p.y, 0.034)) for p in (outer[i], outer[i + 1], inner[i + 1], inner[i])]
        quad = quad if 0 < i < steps - 1 else quad
        f = bm.faces.new(quad)
        f.normal_update()
        if f.normal.z < 0:
            f.normal_flip()
        f[layer] = kit.cell_index("bronze.l" if i % 3 else "gold.d")
    for r0, r1, count, missing, broken in FLOOR_RINGS:
        phase = rng.uniform(0, 1)
        for i in range(count):
            if rng.random() < missing:
                continue
            a0 = math.tau * (i + phase) / count
            a1 = a0 + math.tau / count
            pad = GAP / 2 / ((r0 + r1) / 2)
            break_slab(bm, rng, sector(r0, r1 - GAP, a0 + pad, a1 - pad, 2), rng.uniform(0.012, 0.03), stone, rng.random() < broken)
    # 入口岩台的石板路
    y = FLOOR_RADIUS + 0.2
    while y < 20.2:
        depth = rng.uniform(0.85, 1.25)
        x = -2.1
        while x < 2.0:
            w = rng.uniform(0.9, 1.6)
            if rng.random() > 0.18:
                x1 = min(x + w, 2.15) - GAP
                break_slab(bm, rng, [Vector((x, y)), Vector((x1, y)), Vector((x1, y + depth - GAP)), Vector((x, y + depth - GAP))], rng.uniform(0.012, 0.03), stone, rng.random() < 0.3)
            x += w
        y += depth
    return bm, None


# ---------- 柱子 ----------

def column(bm, rng, x, y, z, r, height, full, glow=None):
    """一根石柱：方座、鼓石一節節疊上去（各自錯開一點），full 有柱頭，否則頂端參差地斷掉。回傳頂端高度。"""
    box(bm, rng, (r * 2.7, r * 2.7, r * 0.5), (x, y, z + r * 0.25))
    faces = loft(bm, [ring(bm, 12, r * s, r * s, z + r * h, x, y) for s, h in ((1.28, 0.5), (1.28, 0.72), (1.06, 0.9))])
    tone(bm, faces, rng=rng)
    at, top = z + r * 0.9, z + height - (r * 1.1 if full else 0)
    drums = max(1, round((top - at) / (r * 1.9)))
    step = (top - at) / drums
    for d in range(drums):
        taper = 1 - 0.16 * d / max(1, height / (r * 1.9))
        ox, oy, turn = x + rng.uniform(-0.04, 0.04) * r, y + rng.uniform(-0.04, 0.04) * r, rng.choice((0, 1)) * math.tau / 24
        lo = ring(bm, 16, r * taper, r * taper, at + step * d + 0.03, ox, oy, turn, flute=0.88)
        hi = ring(bm, 16, r * taper * 0.985, r * taper * 0.985, at + step * (d + 1) - 0.02, ox, oy, turn, flute=0.88)
        if not full and d == drums - 1:
            side = rng.uniform(0, math.tau)
            for k, v in enumerate(hi):  # 斜著斷，邊緣參差
                v.co.z -= step * (0.45 + 0.4 * math.cos(math.tau * k / 16 - side)) * rng.uniform(0.75, 1.1)
        tone(bm, loft(bm, [lo, hi]), rng=rng)
    if glow is not None:
        a = math.radians(-90 + rng.uniform(-50, 50))
        n = Vector((math.cos(a), math.sin(a), 0))
        s = Vector((-n.y, n.x, 0))
        z0, z1 = z + r, z + min(height * 0.62, 7.5)
        cnt = 9
        pts = [Vector((x, y, 0)) + n * r * 1.0 + s * rng.uniform(-0.22, 0.22) * r + Vector((0, 0, z0 + (z1 - z0) * i / cnt)) for i in range(cnt + 1)]
        lava.ribbon(glow, pts, [n] * len(pts), 0.07 * r + 0.02)
    if full:
        c = z + height - r * 1.1
        tone(bm, loft(bm, [ring(bm, 12, r * s, r * s, c + r * h, x, y) for s, h in ((0.86, 0.0), (0.95, 0.12), (1.34, 0.6))]), rng=rng)
        box(bm, rng, (r * 2.9, r * 2.9, r * 0.5), (x, y, c + r * 0.85))
    return z + height


def fallen_column(bm, rng, center, direction, r, length):
    """倒在地上斷成幾節的柱身。"""
    at, d = 0.0, Vector((math.cos(direction), math.sin(direction), 0))
    while at < length:
        n = r * rng.uniform(1.5, 2.3)
        made = kit.new_bmesh()
        faces = loft(made, [ring(made, 16, r, r, 0, flute=0.88), ring(made, 16, r * 0.98, r * 0.98, n - 0.08, flute=0.88)])
        tone(made, faces, rng=rng)
        yaw = direction + rng.uniform(-0.16, 0.16)
        m = Matrix.Translation(Vector(center) + d * at + Vector((0, 0, r * 0.93))) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Rotation(math.pi / 2, 4, "Y") @ Matrix.Rotation(rng.uniform(0, 1), 4, "Z")
        made.transform(m)
        merge(bm, made)
        at += n + rng.uniform(0.05, 0.4)


# ---------- 碑文 ----------
# 都在一個直立的面上畫：x 往右、y 往上（公尺），place 把它擺到位置，正面朝 -Y

def upright(x, y, z, roll=0.0):
    return Matrix.Translation((x, y, z)) @ Matrix.Rotation(roll, 4, "Y") @ Matrix.Rotation(math.pi / 2, 4, "X")


def cut_all(poly, cuts):
    for p, n in cuts:
        poly = clip(poly, p, n) if len(poly) > 2 else []
    return poly


def inside(loops, p):
    """奇偶規則：字裡的空心方塊是另一圈外框。"""
    hit = False
    for loop in loops:
        for a, b in zip(loop, loop[1:] + loop[:1]):
            if (a.y > p.y) != (b.y > p.y) and p.x < a.x + (b.x - a.x) * (p.y - a.y) / (b.y - a.y):
                hit = not hit
    return hit


def carve(bm, ch, center, size, place, cuts=()):
    """一個字：字形外框切成三角形貼在石面上，被 cuts 切掉的部分跟著石頭一起不見。"""
    loops = [[Vector(((x - 422.5) / 730, (y - 471.5) / 730)) * size + Vector(center) for x, y in loop] for loop in GLYPHS[ch]]
    points, edges = [], []
    for loop in loops:
        edges += [(len(points) + k, len(points) + (k + 1) % len(loop)) for k in range(len(loop))]
        points += loop
    points, _, tris, *_ = delaunay_2d_cdt(points, edges, [], 0, 1e-5)
    layer = kit._layer(bm)
    for tri in tris:
        poly = [points[i] for i in tri]
        if not inside(loops, sum(poly, Vector((0, 0))) / 3):
            continue
        if (poly[1] - poly[0]).cross(poly[2] - poly[0]) < 0:
            poly.reverse()
        poly = cut_all(poly, cuts)
        if len(poly) > 2:
            f = bm.faces.new([bm.verts.new(place @ Vector((p.x, p.y, LETTER_LIFT))) for p in poly])
            f[layer] = kit.cell_index("dark.d")


def tablet(bm, poly, depth, place, front="stone.m"):
    """石板：poly 是正面的外框，往後 depth。"""
    back, face = [[bm.verts.new(place @ Vector((p.x, p.y, z))) for p in poly] for z in (-depth, 0)]
    faces = loft(bm, [back, face], cap_bottom=False)
    tone(bm, faces)
    faces[-1][kit._layer(bm)] = kit.cell_index(front)


def rect(w, h):
    return [Vector((-w / 2, -h / 2)), Vector((w / 2, -h / 2)), Vector((w / 2, h / 2)), Vector((-w / 2, h / 2))]


def damage(rng, state, size):
    """石板缺的地方：每塊都磕掉一兩個角，h／H 再斜斜崩掉一半。"""
    cuts = []
    for sx, sy in rng.sample([(-1, -1), (1, -1), (1, 1), (-1, 1)], rng.randint(1, 2)):
        n = Vector((sx * rng.uniform(0.6, 1), sy * rng.uniform(0.6, 1))).normalized()
        cuts.append((n * size * rng.uniform(0.62, 0.7), n))
    if state in "hH":
        a = rng.uniform(0.5, 1.1) + (math.pi if rng.random() < 0.3 else 0)
        n = Vector((math.cos(a), math.sin(a)))
        cuts.append((n * size * 0.06, n))
    return cuts


def verse_on_column(rng, verse, x, r, middle, size=1.45):
    """直排碑文：一個字一塊石板嵌在柱子正面，從上往下讀。回傳 (石板與刻痕, 發光的字)。"""
    bm, glow, pitch = kit.new_bmesh(), kit.new_bmesh(), size * 1.2
    text, states = verse
    for i, (ch, state) in enumerate(zip(text, states)):
        if state == "x":
            continue
        cuts = damage(rng, state, size)
        place = upright(x + rng.uniform(-0.03, 0.03), -(r + rng.uniform(0.1, 0.16)), middle + pitch * ((len(text) - 1) / 2 - i), rng.uniform(-0.025, 0.025))
        tablet(bm, cut_all(rect(size * 1.17, pitch - 0.05), cuts), 0.7, place)
        carve(glow if state in "gH" else bm, ch, (0, 0), size, place, cuts)
    return bm, glow


def merge(bm, other):
    # 旋轉後重新上色：轉倒的柱身亮面要在上面
    tone(other, other.faces)
    mesh = bpy.data.meshes.new("tmp")
    other.to_mesh(mesh)
    other.free()
    bm.from_mesh(mesh)
    bpy.data.meshes.remove(mesh)


def platform(bm, rng, width, depth, top):
    """三階石台：每階分成幾段，有幾段缺角。"""
    for i in range(3):
        w, d, z = width + i * 0.9, depth + i * 0.9, top - 0.45 * i
        parts = max(2, round(w / 2.6))
        for k in range(parts):
            if i > 0 and rng.random() < 0.14:
                continue
            pw = w / parts
            box(bm, rng, (pw - 0.06, d - rng.uniform(0, 0.25), 0.45), (-w / 2 + pw * (k + 0.5), 0, z - 0.225 + rng.uniform(-0.04, 0.02)), (0, 0, rng.uniform(-0.012, 0.012)))


def rubble(bm, rng, count, width, depth, z):
    for _ in range(count):
        s = rng.uniform(0.35, 1.0)
        box(bm, rng, (s * rng.uniform(1, 1.7), s, s * rng.uniform(0.5, 0.9)), (rng.uniform(-width, width) / 2, rng.uniform(-depth, depth) / 2, z + s * 0.3),
            (rng.uniform(-0.4, 0.4), rng.uniform(-0.4, 0.4), rng.uniform(0, 3)), chip=0.09)


def architrave(bm, rng, x0, x1, z, r, broken):
    """橫梁：兩層石塊；broken 的那端往下崩。"""
    n = max(2, round((x1 - x0) / 2.4))
    for k in range(n):
        w = (x1 - x0) / n
        end = broken and k == n - 1
        x = x0 + w * (k + 0.5)
        box(bm, rng, (w - 0.05, r * 2.2, r * 0.95), (x, 0, z + r * 0.475), (0, 0.05 if end else 0, 0))
        if not end:
            box(bm, rng, (w - 0.05, r * 2.7, r * 0.5), (x, 0, z + r * 1.2))


def build_colonnade(variant):
    rng = random.Random({"A": 341, "B": 342, "C": 343}[variant])
    bm, glow = kit.new_bmesh(), kit.new_bmesh()
    r, top, texts = 1.0, 0.6, []
    if variant == "A":
        platform(bm, rng, 11.6, 3.6, top)
        for x, h, full in ((-4.4, 12.5, True), (0, 12.5, True), (4.4, 6.4, False)):
            column(bm, rng, x, 0, top, r, h, full, glow if x == 0 else None)
        architrave(bm, rng, -5.7, 2.3, top + 12.5, r, True)
        rubble(bm, rng, 5, 10, 3.4, top)
        texts = [verse_on_column(rng, v, -4.4, r, top + 6.0) for v in VERSES["A"]]
        pr, py = 6.4, 0.66
    elif variant == "B":
        platform(bm, rng, 8.4, 3.6, top)
        column(bm, rng, -2.6, 0, top, r, 11.4, True)
        column(bm, rng, 2.4, 0, top, r, 8.2, False, glow)
        box(bm, rng, (2.6, 2.2, 0.95), (-2.9, 0, top + 11.4 + 0.47), (0, 0, 0.06))
        rubble(bm, rng, 5, 8, 3.4, top)
        texts = [verse_on_column(rng, v, -2.6, r, top + 5.6) for v in VERSES["B"]]
        pr, py = 5.0, 0.8
    else:
        platform(bm, rng, 8.8, 3.8, top)
        column(bm, rng, -3.4, 0.3, top, r, 3.6, False)
        column(bm, rng, 3.4, 0.4, top, r, 2.2, False)
        fallen_column(bm, rng, (-2.2, -0.9, top), 0.12, 0.92, 5.2)
        rubble(bm, rng, 6, 8, 3.4, top)
        # 倒柱後面立著一塊斷碑，兩排各兩個字
        place, size = upright(0.3, 0.75, top + 3.1, 0.05), 1.6
        n = Vector((0.45, 1)).normalized()
        slab_cuts = [(Vector((1.0, 2.3)), n), (Vector((-1.95, 2.35)), Vector((-1, 0.8)).normalized())]
        tablet(bm, cut_all(rect(4.1, 6.2), slab_cuts), 0.75, place)
        for text, states in VERSES["C"]:
            dark, lit = kit.new_bmesh(), kit.new_bmesh()
            for i, (ch, state) in enumerate(zip(text, states)):
                c = Vector((-0.92 + 1.84 * (i % 2), 1.35 - 1.84 * (i // 2)))
                cuts = [(p + c, m) for p, m in damage(rng, state, size)]
                carve(lit if state in "gH" else dark, ch, c, size, place, slab_cuts + cuts)
            texts.append((dark, lit))
        pr, py = 5.2, 0.8
    base = kit.new_bmesh()
    lava.pedestal(base, rng, pr, top - 1.5, 10)
    for v in base.verts:
        v.co.y *= py if v.co.z > -8 else (py + 1) / 2
    mesh = bpy.data.meshes.new("tmp")
    base.to_mesh(mesh)
    base.free()
    bm.from_mesh(mesh)
    bpy.data.meshes.remove(mesh)
    return bm, glow if glow.verts else None, texts


# ---------- 巨貓石像 ----------

def build_statue():
    rng = random.Random(351)
    bm, glow = kit.new_bmesh(), kit.new_bmesh()
    base = 1.2
    platform(bm, rng, 9.4, 10.4, base)
    box(bm, rng, (7.6, 8.8, 2.9), (0, 0.2, base + 1.45))
    z0 = base + 2.9
    dark, lit = kit.new_bmesh(), kit.new_bmesh()
    for row, (text, states) in enumerate(STATUE_VERSE):
        for i, (ch, state) in enumerate(zip(text, states)):
            cuts = damage(rng, state, 1.2) if state in "hH" else []
            carve(lit if state in "gH" else dark, ch, (0, 0), 1.2, upright(-2.4 + 1.6 * i, -4.24, base + 2.15 - 1.36 * row), cuts)

    def body(levels, sides, n=0.035):
        rings = [ring(bm, sides, rx, ry, z0 + z, 0, y, turn=math.pi / sides, rng=rng, noise=n) for z, y, rx, ry in levels]
        tone(bm, loft(bm, rings), rng=rng)

    # 坐姿：臀部寬、往上收成挺直的胸口與脖子
    body([(0, 1.3, 2.9, 2.9), (1.4, 1.35, 3.15, 3.0), (3.2, 1.0, 2.8, 2.65), (5.2, 0.35, 2.35, 2.15), (7.2, -0.25, 2.15, 1.8), (8.6, -0.5, 1.95, 1.6), (9.7, -0.65, 1.4, 1.25), (10.6, -0.8, 1.35, 1.25)], 12)
    for s in (-1, 1):
        # 大腿、後腳掌
        vs, fs = kit.add_icosphere(bm, 1.75, 1, location=(s * 2.35, 0.9, z0 + 1.75), scale=(0.72, 1.35, 1.05), jitter=0.04, rng=rng)
        tone(bm, fs, rng=rng)
        box(bm, rng, (1.25, 2.3, 0.75), (s * 2.5, -1.35, z0 + 0.38), chip=0.06)
        # 前腿：直直地往下，腳掌往前
        legs = [ring(bm, 8, rr, rr, z0 + z, s * x, y, turn=math.pi / 8) for z, x, y, rr in ((0.2, 0.95, -2.35, 0.72), (2.6, 0.95, -2.2, 0.66), (5.2, 1.0, -1.75, 0.78), (7.0, 1.05, -1.2, 0.85))]
        tone(bm, loft(bm, legs), rng=rng)
        box(bm, rng, (1.35, 1.7, 0.7), (s * 0.95, -2.95, z0 + 0.35), chip=0.06)
        for t in (-0.36, 0.36):  # 腳趾的刻痕
            box(bm, rng, (0.07, 0.5, 0.5), (s * 0.95 + t * 0.7, -3.8, z0 + 0.38), chip=0.0)
    # 尾巴繞到右前方
    pts = [(1.6, 3.9, 0.45), (3.4, 3.1, 0.5), (4.0, 1.2, 0.5), (3.9, -1.0, 0.48), (3.3, -2.9, 0.42), (2.2, -3.8, 0.36)]
    vs, fs = kit.add_tube(bm, [Vector((x, y, z0 + z)) for x, y, z in pts], [0.55, 0.55, 0.52, 0.48, 0.42, 0.25], sides=7)
    tone(bm, fs, rng=rng)
    # 項圈與胸前的彎月
    tone(bm, loft(bm, [ring(bm, 12, 1.62, 1.45, z0 + 9.15, 0, -0.6, math.pi / 12), ring(bm, 12, 1.62, 1.45, z0 + 9.6, 0, -0.66, math.pi / 12)]), "bronze.m", "bronze.m", "bronze.d")

    # 頭：分開做，斜斜切掉左上角（崩掉的耳朵與半邊頭），切口是淺色的新斷面
    hm = kit.new_bmesh()
    hz = z0 + 12.1
    head = [ring(hm, 12, rx, ry, hz + z, 0, y, turn=math.pi / 12, rng=rng, noise=0.02) for z, y, rx, ry in ((-1.55, -0.95, 1.15, 1.1), (-0.95, -1.1, 1.85, 1.65), (0.1, -1.1, 2.15, 1.8), (1.0, -1.0, 1.85, 1.55), (1.55, -0.9, 1.1, 0.95))]
    tone(hm, loft(hm, head), rng=rng)
    muzzle = [[hm.verts.new((x * sx, y, hz + z)) for x, z in ((-1, -0.62), (1, -0.62), (0.92, 0.12), (-0.92, 0.12))] for y, sx in ((-2.3, 0.86), (-3.05, 0.56))]
    muzzle = [list(reversed(r)) for r in muzzle]
    mf = loft(hm, muzzle)
    bmesh.ops.recalc_face_normals(hm, faces=mf)
    tone(hm, mf, rng=rng)
    nose = [hm.verts.new(c) for c in ((-0.26, -3.1, hz + 0.12), (0.26, -3.1, hz + 0.12), (0, -3.12, hz - 0.14))]
    f = hm.faces.new(nose)
    f[kit._layer(hm)] = kit.cell_index("dark.m")
    for s in (-1, 1):
        b = [Vector((s * x, y, hz + z)) for x, y, z in ((0.55, -1.7, 1.2), (1.95, -1.35, 0.75), (1.75, -0.35, 0.8), (0.7, -0.35, 1.35))]
        tip = hm.verts.new((s * 1.62, -0.95, hz + 3.1))
        bv = [hm.verts.new(p) for p in b]
        ef = [hm.faces.new((bv[i], bv[(i + 1) % 4], tip)) for i in range(4)] + [hm.faces.new(bv)]
        bmesh.ops.recalc_face_normals(hm, faces=ef)
        tone(hm, ef, rng=rng)
    # 熄掉的左眼：跟發光的右眼對稱的暗色凹面
    f = hm.faces.new([hm.verts.new(c) for c in ((0.42, -2.92, hz + 0.3), (1.3, -2.5, hz + 0.72), (1.22, -2.5, hz + 0.38), (0.72, -2.8, hz + 0.16))])
    f.normal_update()
    if f.normal.y > 0:
        f.normal_flip()
    f[kit._layer(hm)] = kit.cell_index("dark.d")
    cut_n = Vector((0.55, -0.12, 0.8)).normalized()
    cut_p = Vector((1.3, -1.1, hz + 0.95))
    geom = hm.verts[:] + hm.edges[:] + hm.faces[:]
    res = bmesh.ops.bisect_plane(hm, geom=geom, plane_co=cut_p, plane_no=cut_n, clear_outer=True)
    edges = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
    filled = bmesh.ops.holes_fill(hm, edges=edges, sides=0)["faces"] or bmesh.ops.contextual_create(hm, geom=edges)["faces"]
    layer = kit._layer(hm)
    for f in filled:
        f.normal_update()
        if f.normal.dot(cut_n) < 0:
            f.normal_flip()
        f[layer] = kit.cell_index("stone.m")
    mesh = bpy.data.meshes.new("tmp")
    hm.to_mesh(mesh)
    hm.free()
    bm.from_mesh(mesh)
    bpy.data.meshes.remove(mesh)

    # 發光：右眼（畫面左邊）斜斜的一隻、臉上與胸口的裂縫
    eye = [Vector(c) for c in ((-0.42, -2.92, hz + 0.3), (-1.3, -2.5, hz + 0.72), (-1.22, -2.5, hz + 0.38), (-0.72, -2.8, hz + 0.16))]
    f = glow.faces.new([glow.verts.new(p) for p in eye])
    f.normal_update()
    if f.normal.y > 0:
        f.normal_flip()
    front = Vector((0, -1, 0))
    lava.ribbon(glow, [Vector(p) for p in ((0.35, -2.05, z0 + 6.2), (0.05, -2.12, z0 + 7.0), (0.4, -2.15, z0 + 7.7), (0.1, -2.2, z0 + 8.4), (0.45, -2.2, z0 + 9.0))], [front] * 5, 0.13)
    rubble(bm, rng, 9, 9.0, 10.0, base)
    lava.pedestal(bm, rng, 7.2, base - 1.4, 11)
    return bm, glow, [(dark, lit)]


def build_ruin(variant):
    rng = random.Random({"A": 361, "B": 362}[variant])
    bm = kit.new_bmesh()
    if variant == "A":
        lava.pedestal(bm, rng, 2.9, -1.5, 9)
        fallen_column(bm, rng, (-2.4, -0.4, -1.5), 0.25, 0.85, 4.4)
        rubble(bm, rng, 4, 4.2, 3.6, -1.5)
    else:
        lava.pedestal(bm, rng, 2.6, -1.4, 8)
        for i in range(4):
            box(bm, rng, (3.4 - 0.3 * i, 0.85, 0.42), (rng.uniform(-0.1, 0.1), -1.2 + 0.8 * i, -1.2 + 0.4 * i), (0, 0, rng.uniform(-0.05, 0.05)))
        rubble(bm, rng, 3, 4.0, 3.4, -1.4)
    return bm, None


def export(name, rock, glow, texts=(), budget=None):
    col = kit.begin(name)
    objs = [kit.make_object(name + "_Rock", rock, col)]
    kit.finalize(objs[0])
    if glow is not None:
        objs.append(kit.make_object(name + "_Glow", glow, col))
        kit.paint(objs[1], "ember.l")
        kit.finalize(objs[1])
    shown = len(objs) + 2  # 預覽圖只擺第一句
    for i, (dark, lit) in enumerate(texts):
        objs += [kit.make_object(f"{name}_Text{i}", dark, col, recalc=False), kit.make_object(f"{name}_Text{i}_Glow", lit, col, recalc=False)]
        kit.paint(objs[-1], "ember.l")
        for o in objs[-2:]:
            kit.finalize(o, recalc=False)
    report = kit.check(objs, budget=budget, pivots={name + "_Rock": (0, 0, 0)})
    report["sheet"] = kit.contact_sheet(objs[:shown], name)
    report["fbx"] = kit.export_fbx(objs, f"Env/{name}.fbx")
    report["blend"] = kit.save_blend(name)
    print("RESULT", name, {a: b for a, b in report.items() if a in ("ok", "tris", "issues")})


if __name__ in ("__main__", "<run_path>"):
    export("SM_TempleFloor", *build_floor(), budget=(500, 6000))
    for v in "ABC":
        export(f"SM_TempleColonnade_{v}", *build_colonnade(v), budget=(400, 4000))
    export("SM_TempleStatue", *build_statue(), budget=(400, 3000))
    for v in "AB":
        export(f"SM_TempleRuin_{v}", *build_ruin(v), budget=(60, 1500))
