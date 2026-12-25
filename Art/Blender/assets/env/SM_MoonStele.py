"""
墜月的三塊岩板 SM_MoonStele_A..C：從地下掀出來的神殿殘塊，是墜月時唯一的掩體。

A 圓頂石碑缺一角「躲進石影」、B 貓耳牆頭「石影守人」、C 方柱殘樁與裂開的簷口「避月」。寬 2.7、厚 0.9、高 2.5 m，z = 0 是地面。
-Y 朝場地中央（挨爆炸的那一面），+Y 是玩家躲的那一面，字刻在 +Y。
<名稱>：看得到的石頭（含腳邊掀起的地磚）；<名稱>_Glow：字與裂縫的冷光；<名稱>_Hull：封閉的簡化實心，碰撞、影子與掩護判定都用它。
兩者從同一個實心做出來：先做大形（= Hull），再刻細節變成看得到的石頭，所以看起來擋得住的地方就真的擋得住。
A 的檔案另有 Chunk_1..3：炸碎用的碎塊，軸心在中心。
加 -- --no-export 只出預覽圖。
"""
import importlib
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt

_HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (os.path.join(_HERE, "..", "..", "lib"), _HERE):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import lowpoly_kit as kit  # noqa: E402
import SM_Temple as temple  # noqa: E402  字形、石頭的色階跟神殿共用

importlib.reload(temple)
kit = temple.kit

HALF_X, HALF_Y, TOP = 1.35, 0.45, 2.5
UNDER = -0.4      # 大形先往地下多做一段，傾斜後才切平在 z = 0
RECESS = 0.045    # 刻字的凹面比石面低多少
CUT = 0.05        # 字再往凹面裡刻多深
STONE, BREAK, DEEP, PANEL = "stone_dark.l", "stone.d", "stone_dark.d", "stone_dark.m"
GLOW = "rune.m"


# ---------- 實心的工具：都在「擺正的石板」空間做，最後才傾斜 ----------

def paint(bm, cell):
    layer = kit._layer(bm)
    for f in bm.faces:
        f[layer] = kit.cell_index(cell)
    return bm


def close(bm):
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def boolean(bm, cutter, op="DIFFERENCE"):
    """bm 與 cutter 做布林，回傳新的 bmesh；面的色格跟著各自的來源走。"""
    objs = []
    for b in (bm, close(cutter)):
        mesh = bpy.data.meshes.new("_bool")
        b.to_mesh(mesh)
        b.free()
        objs.append(bpy.data.objects.new("_bool", mesh))
        bpy.context.scene.collection.objects.link(objs[-1])
    mod = objs[0].modifiers.new("b", "BOOLEAN")
    mod.operation, mod.solver, mod.object = op, "EXACT", objs[1]
    deps = bpy.context.evaluated_depsgraph_get()
    result = objs[0].evaluated_get(deps)
    mesh = result.to_mesh()
    out = bmesh.new()
    out.from_mesh(mesh)
    result.to_mesh_clear()
    for o in objs:
        data = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.meshes.remove(data)
    return out


def prism(poly, y0, y1, cell, floor=None):
    """(x, z) 多邊形沿 Y 拉成實心；floor 是 y0 那一面另外的顏色。"""
    bm = kit.new_bmesh()
    a, b = [[bm.verts.new((x, y, z)) for x, z in poly] for y in (y0, y1)]
    temple.loft(bm, [a, b])
    paint(bm, cell)
    if floor:
        bm.faces.ensure_lookup_table()
        bm.faces[-1][kit._layer(bm)] = kit.cell_index(floor)  # loft 最後加的是第一圈的底
    return close(bm)


def crack(points, face, side, width, depth, cell=DEEP):
    """石面上的一道 V 形深溝；points 是 (x, z)，頭寬尾尖。side：+1 在 +Y 面、-1 在 -Y 面。"""
    bm, rings, n = kit.new_bmesh(), [], len(points)
    pts = [Vector(p) for p in points]
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        s = Vector((-t.y, t.x)) * width * (1 - 0.85 * i / (n - 1)) / 2
        d = depth * (1 - 0.45 * i / (n - 1))
        a, b = p + s * 1.2, p - s * 1.2
        rings.append([bm.verts.new(c) for c in ((a.x, side * (face + 0.02), a.y), (b.x, side * (face + 0.02), b.y), (p.x, side * (face - d), p.y))])
    temple.loft(bm, rings)
    return close(paint(bm, cell))


def bite(center, radius, seed, scale=(1, 1, 1), cell=BREAK):
    """咬掉一塊的切面：變形的 20 面體。"""
    bm = kit.new_bmesh()
    rng = random.Random(seed)
    kit.add_icosphere(bm, radius, 0, location=center, rotation=[rng.uniform(0, 180) for _ in range(3)], scale=scale, jitter=0.1, rng=rng)
    return close(paint(bm, cell))


def wedge(center, normal, size=3.0, cell=BREAK):
    """半空間：把 normal 那一側整個削掉。"""
    bm = kit.new_bmesh()
    n = Vector(normal).normalized()
    m = Matrix.Translation(Vector(center) + n * size / 2) @ n.to_track_quat("Z", "Y").to_matrix().to_4x4() @ Matrix.Diagonal((size, size, size, 1))
    bmesh.ops.create_cube(bm, size=1.0, matrix=m)
    return close(paint(bm, cell))


def cap(bm, verts, inner):
    """外框加幾個內部點的三角面，做成微微起伏的大切面。"""
    n = len(verts)
    allv = verts + [bm.verts.new(p) for p in inner]
    pts = [Vector((v.co.x, v.co.z)) for v in allv]
    _, _, tris, *_ = delaunay_2d_cdt(pts, [(i, (i + 1) % n) for i in range(n)], [], 1, 1e-6)
    return [bm.faces.new([allv[i] for i in t]) for t in tris]


def slab(outline, seed, front, y_front=0.05, rough=0.035):
    """直立石板的大形：外框 (x, z) 沿 Y 三圈，側面是敲斷的切面；-Y 面用 front 的內部點起伏，+Y 面是磨平的。"""
    rng, bm, rings = random.Random(seed), kit.new_bmesh(), []
    for y, j in ((-HALF_Y, rough * 0.6), (-0.08, rough), (HALF_Y, 0.0)):
        ring = []
        for x, z in outline:
            dy = rng.uniform(0, y_front) if y == -HALF_Y else rng.uniform(-0.1, 0.1) if j else 0
            ring.append(bm.verts.new((x * (1 + rng.uniform(-j, j) / 1.35), y + dy, z + (rng.uniform(-j, j * 0.3) if z > 0 else 0))))
        rings.append(ring)
    temple.loft(bm, rings, cap_top=False, cap_bottom=False)
    cap(bm, rings[0], [(x, -HALF_Y + d, z) for x, z, d in front])
    cap(bm, rings[-1], [])
    return close(paint(bm, STONE))


def pillar(levels, seed):
    """方柱的大形：levels 是 (z, 半寬, 半厚)，由下往上。"""
    rng, bm, rings = random.Random(seed), kit.new_bmesh(), []
    for z, hx, hy in levels:
        rings.append([bm.verts.new((x * hx * (1 + rng.uniform(-0.012, 0.008)), y * hy, z)) for x, y in ((-1, -1), (0.1, -1), (1, -1), (1, 1), (-0.1, 1), (-1, 1))])
    temple.loft(bm, rings)
    return close(paint(bm, STONE))


# ---------- 傾斜、切平、對齊外框 ----------

class Settle:
    """擺正的石板 → 地上的樣子：上面收薄、歪一點、切平在 z = 0，再把外框對齊到規格的長寬高。"""

    def __init__(self, thin, lean_x, lean_y):
        self.thin = thin
        self.turn = Matrix.Rotation(math.radians(lean_x), 4, "X") @ Matrix.Rotation(math.radians(lean_y), 4, "Y")
        self.fit = None

    def __call__(self, bm, solid=True):
        for v in bm.verts:
            v.co.y *= 1 - self.thin * max(0.0, v.co.z) / TOP
            v.co = self.turn @ v.co
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        cut = bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, 0), plane_no=(0, 0, -1), clear_outer=True)
        if solid:
            edges = [e for e in cut["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
            made = bmesh.ops.holes_fill(bm, edges=edges, sides=0)["faces"]
            for f in made:
                f[kit._layer(bm)] = kit.cell_index(DEEP)
            close(bm)
        if self.fit is None:
            lo = [min(v.co[i] for v in bm.verts) for i in range(3)]
            hi = [max(v.co[i] for v in bm.verts) for i in range(3)]
            want = ((-HALF_X, HALF_X), (-HALF_Y, HALF_Y), (0, TOP))
            self.fit = [((b - a) / (hi[i] - lo[i]), a - lo[i] * (b - a) / (hi[i] - lo[i])) for i, (a, b) in enumerate(want)]
        for v in bm.verts:
            v.co = Vector([v.co[i] * self.fit[i][0] + self.fit[i][1] for i in range(3)])
        return bm


def shade(bm):
    """石頭照神殿的規則上色：朝上亮、側面中、朝下暗；凹面與裂縫維持自己的暗色。"""
    layer = kit._layer(bm)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=bm.edges[:])
    stone, broken = kit.cell_index(STONE), kit.cell_index(BREAK)
    for f in bm.faces:
        f.normal_update()
        z = f.normal.z
        if f[layer] == stone:
            f[layer] = kit.cell_index("stone.d" if z > 0.45 else "stone_dark.m" if z < -0.15 else "stone_dark.l")
        elif f[layer] == broken:
            f[layer] = kit.cell_index("stone.m" if z > 0.6 else "stone_dark.m" if z < -0.15 else "stone.d")


# ---------- 冷光：字與裂縫 ----------

def behind(x, z, y):
    """直立在 +Y 面上的平面：從玩家那一側看，字的右邊是 -X。"""
    return Matrix.Translation((x, y, z)) @ Matrix.Rotation(math.pi, 4, "Z") @ Matrix.Rotation(math.pi / 2, 4, "X")


def letters(glow, text, size, spots, face):
    """真的往石頭裡刻的字：回傳要挖掉的筆畫，光（glow）貼在筆畫的底。spots：每個字的 (x, z)。"""
    cutter = kit.new_bmesh()
    for ch, (x, z) in zip(text, spots):
        temple.carve(glow, ch, (0, 0), size, behind(x, z, face - RECESS - CUT + 0.012 - temple.LETTER_LIFT))
        for loop in temple.GLYPHS[ch]:
            pts = [(x - (a - 422.5) / 730 * size, z + (b - 471.5) / 730 * size) for a, b in loop]
            mesh = bpy.data.meshes.new("tmp")
            part = prism(pts, face - RECESS - CUT, face + 0.1, DEEP, "dark.d")
            part.to_mesh(mesh)
            part.free()
            cutter.from_mesh(mesh)
            bpy.data.meshes.remove(mesh)
    return cutter


def vein(glow, points, face, side, width):
    """深溝裡的一條細光：頭寬尾尖。"""
    n, prev = len(points), None
    pts = [Vector(p) for p in points]
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        s = Vector((-t.y, t.x)) * width * (1 - 0.8 * i / (n - 1)) / 2
        y = side * (face - 0.012)
        cur = [glow.verts.new((q.x, y, q.y)) for q in (p + s, p - s)]
        if prev:
            f = glow.faces.new((prev[0], prev[1], cur[1], cur[0]))
            f.normal_update()
            if f.normal.y * side < 0:
                f.normal_flip()
        prev = cur


# ---------- 腳邊掀起的地磚 ----------

def paving(bm, seed, spots):
    """石板頂出地面時掀起的地磚：靠石板的那一邊被抬高。spots：(x, y, 往外的方向角, 寬, 深, 抬起的角度)。"""
    rng = random.Random(seed)
    for x, y, out, w, d, lift in spots:
        made = kit.new_bmesh()
        a, b = rng.uniform(0.12, 0.3), rng.uniform(0.05, 0.22)
        poly = [(-w / 2, -d / 2), (w / 2 * (1 - a), -d / 2), (w / 2, -d / 2 + d * b), (w / 2 * 0.96, d / 2), (-w / 2 * (1 - b), d / 2 * 0.92)]
        lo, hi = [[made.verts.new((px * s, py * s, z)) for px, py in poly] for z, s in ((-0.13, 0.94), (0, 1))]
        faces = temple.loft(made, [lo, hi])
        layer = kit._layer(made)
        for f in faces:
            f[layer] = kit.cell_index("stone_dark.m")
        faces[-2][layer] = kit.cell_index("stone_dark.l")
        faces[-1][layer] = kit.cell_index(DEEP)
        m = Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.radians(out) - math.pi / 2, 4, "Z") @ Matrix.Rotation(math.radians(-lift), 4, "X") @ Matrix.Rotation(rng.uniform(-0.12, 0.12), 4, "Z")
        made.transform(m)
        low = min(v.co.z for v in hi)
        bmesh.ops.translate(made, vec=(0, 0, 0.03 - low), verts=made.verts)
        bmesh.ops.bisect_plane(made, geom=made.verts[:] + made.edges[:] + made.faces[:], plane_co=(0, 0, 0), plane_no=(0, 0, -1), clear_outer=True)
        for v in made.verts:
            v.co.x, v.co.y = max(-1.74, min(1.74, v.co.x)), max(-0.745, min(0.745, v.co.y))
        mesh = bpy.data.meshes.new("tmp")
        made.to_mesh(mesh)
        made.free()
        bm.from_mesh(mesh)
        bpy.data.meshes.remove(mesh)


# ---------- 三塊岩板 ----------

def arc(cx, cz, rx, rz, a0, a1, n):
    return [(cx + rx * math.cos(math.radians(a0 + (a1 - a0) * i / n)), cz + rz * math.sin(math.radians(a0 + (a1 - a0) * i / n))) for i in range(n + 1)]


def finish(solid, details, glow, settle, stones):
    """大形 → Hull；大形 + 細節 → 看得到的石頭。"""
    look = solid.copy()
    hull = settle(solid)
    for c in details:
        look = boolean(look, c)
    settle(look)
    for b, angle in ((look, 0.6), (hull, 2.5)):  # 布林留下的共面碎片併回大面
        bmesh.ops.dissolve_limit(b, angle_limit=math.radians(angle), verts=b.verts[:], edges=b.edges[:], use_dissolve_boundaries=False)
    shade(look)
    paving(look, *stones)
    settle(glow, solid=False)
    return look, glow, hull


def build_a():
    """圓頂石碑：右上角（從 -Y 看）整塊崩掉。"""
    outline = [(-1.35, UNDER), (1.35, UNDER), (1.35, 0.22), (1.26, 0.9), (1.24, 1.66), (0.98, 1.86), (0.86, 2.12), (0.5, 2.2), (0.34, 2.45),
               (-0.02, 2.5), (-0.5, 2.42), (-0.93, 2.17), (-1.2, 1.76), (-1.27, 0.9), (-1.35, 0.3)]
    solid = slab(outline, 11, [(-0.55, 1.75, 0.02), (0.5, 1.3, 0.0), (-0.3, 0.7, 0.05), (0.75, 0.5, 0.07)])
    for c in (bite((-1.38, -HALF_Y, 0.62), 0.27, 7), bite((1.3, -HALF_Y - 0.02, 1.5), 0.24, 4)):
        solid = boolean(solid, c)
    panel = [(-1.02, 0.42), (1.02, 0.42), (1.02, 1.62), (1.4, 1.62), (1.4, 2.3), (0.45, 2.7), (0.3, 2.27), (0, 2.3), (-0.42, 2.22), (-0.78, 2.0), (-1.0, 1.68)]
    moon = arc(-0.1, 1.55, 0.62, 0.62, 50, 310, 10) + list(reversed(arc(0.12, 1.55, 0.5, 0.52, 62, 298, 8)))
    c1 = [(1.5, 1.35), (1.12, 1.28), (0.9, 1.02), (0.62, 0.95), (0.42, 0.68)]
    c2 = [(-0.62, -0.3), (-0.6, 0.12), (-0.88, 0.34), (-0.84, 0.54), (-1.04, 0.8)]
    c3 = [(0.52, -0.3), (0.55, 0.1), (0.8, 0.28), (0.74, 0.5)]
    c4 = [(-0.35, 2.7), (-0.42, 2.2), (-0.7, 1.98), (-0.72, 1.62), (-1.0, 1.3)]
    details = [
        prism(panel, HALF_Y - RECESS, HALF_Y + 0.2, DEEP, PANEL),
        prism(moon, -HALF_Y - 0.2, -HALF_Y + 0.07, DEEP, DEEP),
        crack(c4, HALF_Y - 0.03, -1, 0.1, 0.16), crack(c1, HALF_Y - 0.03, -1, 0.09, 0.14),
        crack(c2, HALF_Y, 1, 0.1, 0.12), crack(c3, HALF_Y, 1, 0.09, 0.12),
        crack([(0.2, -0.3), (0.16, 0.2), (-0.1, 0.42), (-0.06, 0.62)], HALF_Y - 0.03, -1, 0.09, 0.12),
        bite((-1.34, HALF_Y + 0.05, 1.15), 0.14, 3), bite((1.38, HALF_Y + 0.05, 0.62), 0.15, 5),
        bite((0.2, HALF_Y + 0.06, 2.55), 0.17, 9),
    ]
    glow = kit.new_bmesh()
    details.append(letters(glow, "躲進石影", 0.7, [(0.4, 1.7), (-0.4, 1.7), (0.4, 0.9), (-0.4, 0.9)], HALF_Y))
    vein(glow, c2, HALF_Y, 1, 0.055)
    vein(glow, c3, HALF_Y, 1, 0.05)
    stones = (21, [(-0.78, 0.55, 97, 1.0, 0.36, 36), (0.3, 0.58, 84, 0.5, 0.3, 22), (1.5, 0.12, 14, 0.62, 0.44, 32), (-1.52, -0.12, 172, 0.8, 0.4, 22), (0.4, -0.56, -99, 1.1, 0.34, 34), (-0.75, -0.6, -80, 0.5, 0.26, 18)])
    return finish(solid, details, glow, Settle(0.2, -1.6, 2.4), stones)


def build_b():
    """牆頭是一對貓耳：左耳完整、右耳斷掉（從 -Y 看）。"""
    outline = [(-1.35, UNDER), (1.35, UNDER), (1.35, 0.3), (1.29, 1.0), (1.3, 1.72), (1.14, 1.98), (0.94, 1.93), (0.78, 2.1), (0.42, 1.8),
               (-0.36, 1.77), (-0.86, 2.5), (-1.02, 2.42), (-1.29, 1.66), (-1.28, 0.95), (-1.35, 0.35)]
    solid = slab(outline, 23, [(-0.75, 1.62, 0.0), (0.1, 1.0, 0.0), (0.8, 0.95, 0.07), (-0.5, 0.45, 0.09), (0.45, 0.3, 0.1)])
    for c in (bite((1.36, -HALF_Y, 1.25), 0.27, 10), bite((-1.38, HALF_Y, 0.5), 0.22, 8)):
        solid = boolean(solid, c)
    ear = [(-0.62, 1.82), (-0.87, 2.24), (-1.08, 1.82)]
    eyes = [[(s * x, z) for x, z in ((0.22, 1.12), (0.42, 1.38), (0.92, 1.5), (0.78, 1.2))] for s in (-1, 1)]
    c1 = [(0.02, 2.1), (0.06, 1.66), (-0.1, 1.45), (-0.04, 1.3)]
    c2 = [(0.86, -0.3), (0.8, 0.12), (0.98, 0.36), (0.84, 0.62), (0.92, 0.84)]
    c3 = [(-0.35, -0.3), (-0.32, 0.14), (-0.56, 0.32), (-0.5, 0.56)]
    details = [
        prism([(-1.5, 0.98), (1.5, 0.98), (1.5, 1.68), (-1.5, 1.68)], HALF_Y - RECESS, HALF_Y + 0.2, DEEP, PANEL),
        prism(ear, HALF_Y - RECESS, HALF_Y + 0.2, DEEP, PANEL), prism(ear, -HALF_Y - 0.2, -HALF_Y + 0.07, DEEP, DEEP),
        *[prism(e, -HALF_Y - 0.2, -HALF_Y + 0.065, DEEP, DEEP) for e in eyes],
        crack(c1, HALF_Y - 0.03, -1, 0.1, 0.15), crack(c2, HALF_Y, 1, 0.1, 0.12), crack(c3, HALF_Y, 1, 0.09, 0.12),
        crack([(-1.5, 0.75), (-1.1, 0.7), (-0.85, 0.42), (-0.55, 0.4)], HALF_Y - 0.03, -1, 0.09, 0.14),
        bite((1.38, HALF_Y + 0.05, 0.75), 0.15, 6), bite((0.1, -HALF_Y - 0.05, 1.86), 0.15, 12),
    ]
    glow = kit.new_bmesh()
    details.append(letters(glow, "石影守人", 0.55, [(0.93, 1.33), (0.31, 1.33), (-0.31, 1.33), (-0.93, 1.33)], HALF_Y))
    vein(glow, c2, HALF_Y, 1, 0.055)
    vein(glow, c3, HALF_Y, 1, 0.05)
    stones = (31, [(-0.98, 0.58, 82, 0.55, 0.3, 22), (0.2, 0.55, 95, 1.05, 0.36, 36), (1.52, -0.05, -10, 0.85, 0.4, 24), (-1.5, 0.1, 192, 0.6, 0.44, 34), (-0.35, -0.56, -80, 1.05, 0.34, 34), (0.82, -0.59, -100, 0.5, 0.28, 20)])
    return finish(solid, details, glow, Settle(0.24, 0.5, -1.8), stones)


def build_c():
    """方柱殘樁：柱礎、柱身、簷口；簷口的一角崩掉，剩下的裂成兩塊。"""
    shaft = 0.385
    levels = [(UNDER, 1.35, 0.45), (0.3, 1.35, 0.45), (0.42, 1.2, shaft), (1.7, 1.17, shaft), (1.82, 1.24, 0.42), (1.95, 1.24, 0.42), (2.06, 1.3, 0.435), (2.5, 1.3, 0.435)]
    solid = pillar(levels, 41)
    for c in (wedge((1.02, 0, 2.2), (0.75, 0.05, 0.62)), wedge((0.75, 0, 2.42), (0.3, -0.1, 1.0)), bite((-1.36, 0.47, 2.12), 0.27, 6), bite((-1.38, -0.46, 0.34), 0.27, 12)):
        solid = boolean(solid, c)
    c1 = [(-0.35, 2.7), (-0.32, 2.25), (-0.52, 2.0), (-0.46, 1.72), (-0.66, 1.5)]
    c2 = [(0.72, -0.3), (0.7, 0.2), (0.98, 0.42), (0.9, 0.62)]
    c3 = [(-0.5, -0.3), (-0.55, 0.16), (-0.3, 0.32), (-0.36, 0.52)]
    details = [
        prism([(-1.0, 0.58), (1.0, 0.58), (1.0, 1.58), (-1.0, 1.58)], shaft - RECESS, shaft + 0.2, DEEP, PANEL),
        *[prism([(x - 0.17, 0.62), (x + 0.17, 0.62), (x + 0.17, 1.55), (x - 0.17, 1.55)], -shaft - 0.2, -shaft + 0.06, DEEP, DEEP) for x in (-0.72, 0, 0.72)],
        crack(c1, 0.44, 1, 0.1, 0.2), crack([(x + 0.12, z) for x, z in c1], 0.44, -1, 0.11, 0.2),
        crack(c2, 0.45, 1, 0.1, 0.13), crack(c3, 0.45, 1, 0.09, 0.13),
        bite((1.39, 0.48, 0.3), 0.15, 10), bite((-0.9, -0.5, 2.54), 0.16, 14), bite((1.22, -0.44, 1.2), 0.14, 15),
    ]
    glow = kit.new_bmesh()
    details.append(letters(glow, "避月", 0.88, [(0.48, 1.08), (-0.48, 1.08)], shaft))
    vein(glow, c2[:3], 0.45, 1, 0.055)
    vein(glow, c3[:3], 0.45, 1, 0.05)
    stones = (43, [(0.12, 0.55, 84, 1.0, 0.36, 36), (-1.02, 0.58, 98, 0.5, 0.3, 22), (1.5, 0.05, 12, 0.62, 0.44, 34), (-1.53, 0.0, 188, 0.8, 0.4, 22), (-0.25, -0.56, -82, 1.1, 0.34, 34), (0.85, -0.6, -98, 0.5, 0.26, 20)])
    return finish(solid, details, glow, Settle(0.0, -0.5, -1.2), stones)


def build_chunk(index):
    """碎塊：敲碎的一大塊石頭，+Y 是原本刻字的那一面（字已經熄了）。"""
    ch, size, poly = [
        ("石", 0.72, [(-0.52, -0.38), (0.1, -0.5), (0.5, -0.18), (0.44, 0.3), (0.05, 0.47), (-0.45, 0.28)]),
        ("月", 0.7, [(-0.42, -0.48), (0.38, -0.4), (0.55, 0.1), (0.2, 0.5), (-0.36, 0.36)]),
        ("影", 0.74, [(-0.5, -0.2), (-0.1, -0.52), (0.46, -0.3), (0.36, 0.42), (-0.3, 0.48)]),
    ][index]
    rng, bm = random.Random(70 + index), kit.new_bmesh()
    c = [bm.verts.new((x, 0.28, z)) for x, z in poly]
    b = [bm.verts.new((x * 1.04 + rng.uniform(-0.04, 0.04), rng.uniform(-0.05, 0.08), z * 1.04 + rng.uniform(-0.04, 0.04))) for x, z in poly]
    a = [bm.verts.new((x * rng.uniform(0.45, 0.75), rng.uniform(-0.38, -0.24), z * rng.uniform(0.45, 0.75))) for x, z in poly]
    temple.loft(bm, [a, b], cap_top=False, cap_bottom=False)
    temple.loft(bm, [b, c], cap_bottom=False)
    cap(bm, a, [])
    close(paint(bm, BREAK))
    layer = kit._layer(bm)
    for f in bm.faces:
        if all(v in c for v in f.verts):
            f[layer] = kit.cell_index(STONE)
    inner = [(x * 0.86 + 0.05, z * 0.86) for x, z in poly]
    inner = [(x * 1.35, z * 1.35) if i < 2 else (x, z) for i, (x, z) in enumerate(inner)]  # 凹面從斷口伸出去
    bm = boolean(bm, prism(inner, 0.28 - RECESS, 0.5, DEEP, PANEL))
    shade(bm)
    cuts = [((Vector((-x0, z0)) + Vector((-x1, z1))) / 2, Vector((-(z1 - z0), -(x1 - x0)))) for (x0, z0), (x1, z1) in zip(poly, poly[1:] + poly[:1])]
    cuts = [(p * 0.94, (n if n.dot(p) > 0 else -n).normalized()) for p, n in cuts]
    mark = kit.new_bmesh()
    temple.carve(mark, ch, (0, 0), size, behind(0, 0, 0.28 - RECESS + 0.02 - temple.LETTER_LIFT), cuts)
    paint(mark, "stone_dark.l")
    mesh = bpy.data.meshes.new("tmp")
    mark.to_mesh(mesh)
    mark.free()
    bm.from_mesh(mesh)
    bpy.data.meshes.remove(mesh)
    return bm


# ---------- 檢查 ----------

def tree(obj):
    mesh = obj.data
    return BVHTree.FromPolygons([v.co[:] for v in mesh.vertices], [p.vertices[:] for p in mesh.polygons])


def verify(look, hull):
    """Hull 的規格：封閉、外框、腳最寬、胸口以上夠寬；再從幾個方向打平行射線，比兩者的輪廓差多少。"""
    issues, co = [], [v.co for v in hull.data.vertices]
    lo, hi = [min(c[i] for c in co) for i in range(3)], [max(c[i] for c in co) for i in range(3)]
    if max(abs(a - b) for a, b in zip(lo + hi, (-HALF_X, -HALF_Y, 0, HALF_X, HALF_Y, TOP))) > 1e-3:
        issues.append(f"外框 {lo} {hi}")
    foot = [c for c in co if c.z < 0.45]
    for i in (0, 1):
        for s in (-1, 1):
            over = max(s * c[i] for c in co) - max(s * c[i] for c in foot)
            if over > 0.005:
                issues.append(f"{'xy'[i]} {s:+d} 比腳寬 {over:.3f}")
    th, tl = tree(hull), tree(look)
    widths = []
    for z in np.arange(1.0, 1.61, 0.1):
        xs = [x for x in np.arange(-1.4, 1.4, 0.02) if th.ray_cast(Vector((x, -3, z)), Vector((0, 1, 0)))[0]]
        widths.append(xs[-1] - xs[0] + 0.02 if len(xs) else 0)
    if min(widths) < 2.1:
        issues.append(f"胸口以上只有 {min(widths):.2f} m 寬")
    # 輪廓：只比石板本體（z > 0.4，避開掀起的地磚），看得到的石頭裡離 Hull 輪廓最遠的格子
    worst, step = {}, 0.02
    for label, d in (("front", (0, 1, 0)), ("quarter", (0.6, 0.8, 0)), ("side", (1, 0, 0)), ("high", (0, 1, -0.7))):
        d = Vector(d).normalized()
        u = Vector((d.y, -d.x, 0)).normalized()
        w = u.cross(d)
        n = 110
        a, b = np.zeros((2 * n, 2 * n), bool), np.zeros((2 * n, 2 * n), bool)
        for i in range(2 * n):
            for j in range(2 * n):
                o = Vector((0, 0, 1.3)) + u * (i - n) * step + w * (j - n) * step
                if abs(d.z) < 0.01 and o.z < 0.4:
                    continue
                a[i, j] = th.ray_cast(o - d * 5, d)[0] is not None
                b[i, j] = tl.ray_cast(o - d * 5, d)[0] is not None
        if label == "high":  # 斜看時地磚也在畫面裡，只查 Hull 多出來的部分
            b |= ~a
            b, a = a & ~b, np.zeros_like(a)
        diff, k = a != b, 0
        while diff.any() and k < 20:  # 一圈圈剝掉差異的邊，剝幾次 = 差幾格
            inner = diff.copy()
            inner[1:-1, 1:-1] &= diff[:-2, 1:-1] & diff[2:, 1:-1] & diff[1:-1, :-2] & diff[1:-1, 2:]
            diff, k = inner, k + 1
        worst[label] = round(max(0, 2 * k - 1) * step, 3)
    return {"issues": issues, "min_width": round(float(min(widths)), 2), "outline_gap_m": worst}


# ---------- 預覽圖 ----------

def figure(col, x, y, z=0.0):
    """1.4 m 高的玩家比例參考。"""
    bm = kit.new_bmesh()
    kit.add_prism(bm, 8, 0.34, 0.75, location=(x, y, z), radius_top=0.27)
    kit.add_icosphere(bm, 0.32, 1, location=(x, y, z + 1.0))
    for s in (-1, 1):
        kit.add_prism(bm, 4, 0.09, 0.2, location=(x + s * 0.18, y, z + 1.2), radius_top=0)
    o = kit.make_object("_Figure", bm, col)
    o.data.materials.append(kit.special_material("_PreviewOrange", (0.75, 0.3, 0.1)))
    return o


def aim(obj, eye, target):
    obj.location = eye
    obj.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()


def stage(name, sky):
    old = bpy.data.scenes.get(name)
    if old:
        bpy.data.scenes.remove(old)
    scene = bpy.data.scenes.new(name)
    scene.render.engine = "CYCLES"
    scene.cycles.samples, scene.cycles.device, scene.cycles.use_denoising = 24, "CPU", True
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new(name)
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (*sky, 1)
    scene.world = world
    cam = bpy.data.objects.new("_Cam", bpy.data.cameras.new("_Cam"))
    scene.collection.objects.link(cam)
    scene.camera = cam
    ground = bpy.data.meshes.new("_Ground")
    ground.from_pydata([(-40, -40, 0), (40, -40, 0), (40, 40, 0), (-40, 40, 0)], [], [(0, 1, 2, 3)])
    ground.materials.append(kit.special_material("_PreviewGround", (0.05, 0.045, 0.05)))
    scene.collection.objects.link(bpy.data.objects.new("_Ground", ground))
    return scene, cam


def lamp(scene, kind, color, power, loc, target=(0, 0, 1), size=0.05):
    data = bpy.data.lights.new("_Lamp", kind)
    data.color, data.energy = color, power
    if kind == "SUN":
        data.angle = size
    o = bpy.data.objects.new("_Lamp", data)
    aim(o, loc, target)
    scene.collection.objects.link(o)


def shoot(scene, path, w, h):
    scene.render.resolution_x, scene.render.resolution_y, scene.render.filepath = w, h, path
    bpy.ops.render.render(write_still=True, scene=scene.name)
    img = bpy.data.images.load(path)
    px = np.array(img.pixels[:], dtype=np.float32).reshape(h, w, 4)
    bpy.data.images.remove(img)
    return px


def write(px, path):
    h, w = px.shape[:2]
    img = bpy.data.images.new("_sheet", w, h, alpha=False)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()
    bpy.data.images.remove(img)


def link(scene, meshes, x=0.0, turn=0.0, y=0.0):
    for src in meshes:
        o = bpy.data.objects.new(src.name + "_p", src.data)
        o.location, o.rotation_euler = (x, y, 0), (0, 0, turn)
        scene.collection.objects.link(o)


def sheet(objs, name, tmp):
    """四格：正面（-Y）、側面、背面（玩家側）、背面 3/4；旁邊站一個 1.4 m 的人。"""
    scene, cam = stage("_Sheet", (0.16, 0.17, 0.2))
    lamp(scene, "SUN", (1, 0.95, 0.9), 2.2, (-4, -5, 7))
    lamp(scene, "SUN", (0.75, 0.85, 1), 1.3, (5, 5, 6))
    link(scene, objs)
    figure(scene.collection, 1.0, 1.15)
    cam.data.lens = 60
    tiles = [shoot(scene, tmp, 640, 560) for eye in ((0, -8, 1.9), (8, 0.3, 1.9), (0, 8.5, 1.9), (-4.4, 7, 3.4)) if not aim(cam, eye, (0, 0, 1.15))]
    write(np.vstack([np.hstack(tiles[2:]), np.hstack(tiles[:2])]), os.path.join(kit.PREVIEW_DIR, name + ".png"))


def lineup(all_objs, tmp):
    """墜月時的樣子：紅光從場地中央的高處打來，背後沒有光。上排是玩家那一側，下排是挨爆炸的那一側。"""
    scene, cam = stage("_Lineup", (0.006, 0.002, 0.003))
    lamp(scene, "SUN", (1, 0.07, 0.04), 5, (0, -10, 12))
    for i, objs in enumerate(all_objs):
        link(scene, objs, (1 - i) * 4.2)
    figure(scene.collection, 0.4, 1.3)
    cam.data.lens = 32
    aim(cam, (0, 11.5, 5.2), (0, 0, 1.1))
    a = shoot(scene, tmp, 1500, 640)
    aim(cam, (2.5, -11, 2.6), (0, 0, 1.1))
    b = shoot(scene, tmp, 1500, 640)
    write(np.vstack([b, a]), os.path.join(kit.PREVIEW_DIR, "SM_MoonStele.png"))


def main():
    ship = "--no-export" not in sys.argv
    tmp = os.path.join(kit.PREVIEW_DIR, "_moonstele.png")
    shown = []
    for letter, build in (("A", build_a), ("B", build_b), ("C", build_c)):
        name = f"SM_MoonStele_{letter}"
        col = kit.begin(name)
        look, glow, hull = build()
        objs = [kit.make_object(name, look, col), kit.make_object(name + "_Glow", glow, col, recalc=False), kit.make_object(name + "_Hull", hull, col)]
        kit.paint(objs[1], GLOW)
        kit.paint(objs[2], STONE)
        kit.finalize(objs[0])
        kit.finalize(objs[1], recalc=False)
        kit.finalize(objs[2])
        if letter == "A":
            for i in range(3):
                o = kit.make_object(f"Chunk_{i + 1}", build_chunk(i), col, recalc=False)
                kit.finalize(o, recalc=False)
                o.location = (3.2 + 1.4 * i, 0, 0.6)
                objs.append(o)
        report = kit.check(objs, pivots={name: (0, 0, 0), name + "_Glow": (0, 0, 0), name + "_Hull": (0, 0, 0)})
        spec = verify(objs[0], objs[2])
        if not report["objects"][name + "_Hull"]["closed"]:
            spec["issues"].append("Hull 沒有封閉")
        size = [round(max(abs(v.co[i]) for v in objs[0].data.vertices), 3) for i in range(3)]
        print("RESULT", name, {k: v["tris"] for k, v in report["objects"].items()}, "half size", size, report["issues"], spec)
        shown.append(objs[:2])
        if ship:
            kit.export_fbx(objs, f"Env/{name}.fbx")
            kit.save_blend(name)
        sheet(objs[:2] + objs[3:], name, tmp)
    lineup(shown, tmp)
    os.remove(tmp)


if __name__ in ("__main__", "<run_path>"):
    main()
