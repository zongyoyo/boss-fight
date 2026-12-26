"""
OIIA 貓 CH_OiiaCat（照 Art/草圖/OIIA/OIIA四視角圖.png）：四腳站立、一臉不爽的虎斑貓。

    blender -b --factory-startup -P Art/Blender/assets/char/CH_OiiaCat.py            # 建模、貼圖、合成圖、.blend、FBX
    ... -- --no-export     只出預覽

比例直接量四視角圖：圖上 213 px = 1 m（耳尖 2.65），最後整隻乘 SCALE。下面的座標都是圖上的公尺，正面朝 −Y、+X 是貓的左手邊（Unity 的 −X）。
- Body（軀幹、脖子、四條腿）是一整張皮：先做光滑的形體，再減面成大塊不規則的切面，Unity 端加骨頭權重（OiiaCatModelBuilder）。
- Head 逐點照圖取點（HALF_FACE）；眼睛那一塊三角形另外拿出來，每種表情一份（同樣的三角形、不同的貼圖），換表情就是換物件。
- 花紋畫在 T_OiiaCat（每個三角形自己一塊，用 3D 位置算顏色，所以接縫看不出來），條紋的遮罩是 T_OiiaCat_Glow（第二階段發光）。
- 尾巴水平往後伸直（骨架的靜止姿勢），合成圖裡才彎成圖上的樣子。
"""

import importlib
import json
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt

_HERE = os.path.dirname(os.path.abspath(__file__))
_LIB = os.path.join(_HERE, "..", "..", "lib")
if _LIB not in sys.path:
    sys.path.insert(0, _LIB)
import lowpoly_kit as kit  # noqa: E402

importlib.reload(kit)

NAME = "CH_OiiaCat"
TEX, GLOW = "T_OiiaCat", "T_OiiaCat_Glow"
SIZE = 2048
SCALE = 1.2

# 關節（圖上的公尺；OiiaCatModelBuilder 有同一份，改一邊要改另一邊）
HIPS = Vector((0, 0.80, 1.45))
CHEST = Vector((0, -0.62, 1.42))
NECK = Vector((0, -0.92, 1.66))
JAW = Vector((0, -1.14, 1.575))
EAR = Vector((0.37, -1.15, 2.30))
TAIL = Vector((0, 1.12, 1.68))
TAIL_LENGTH = 1.80
COLLAR = Vector((0, -0.97, 1.64))


def V(*a):
    return Vector(a)


# ---------------------------------------------------------------- 光滑的形體 → 大塊切面

def loft(bm, stations, sides=28, power=2.3):
    """stations：[(中心, 橫軸向量, 縱軸向量)]，超橢圓截面，兩端封起來。"""
    loops = []
    for c, a, b in stations:
        c, a, b = Vector(c), Vector(a), Vector(b)
        row = []
        for k in range(sides):
            t = 2 * math.pi * k / sides
            x, y = math.cos(t), math.sin(t)
            row.append(bm.verts.new(c + a * math.copysign(abs(x) ** (2 / power), x) + b * math.copysign(abs(y) ** (2 / power), y)))
        loops.append(row)
    for p, q in zip(loops, loops[1:]):
        for k in range(sides):
            j = (k + 1) % sides
            bm.faces.new((p[k], p[j], q[j], q[k]))
    for row in (loops[0], loops[-1]):
        bm.faces.new(row)


def blob(bm, center, radii):
    verts = bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)["verts"]
    bmesh.ops.transform(bm, matrix=kit.placement(center, (0, 0, 0), radii), verts=verts)


def facet(bm, voxel, smooth, tris, wobble, seed, flat_floor=False):
    """融合成一張封閉的皮，表面加一點起伏再減面：切面大小平均、方向不規則，像圖上的樣子。左右對稱。"""
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    mesh = bpy.data.meshes.new("_solid")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("_solid", mesh)
    bpy.context.scene.collection.objects.link(obj)

    def apply():
        done = bpy.data.meshes.new_from_object(obj.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        obj.modifiers.clear()
        obj.data = done
    r = obj.modifiers.new("r", "REMESH")
    r.mode, r.voxel_size = "VOXEL", voxel
    s = obj.modifiers.new("s", "SMOOTH")
    s.factor, s.iterations = 0.5, smooth
    apply()
    half = bmesh.new()
    half.from_mesh(obj.data)
    bmesh.ops.bisect_plane(half, geom=half.verts[:] + half.edges[:] + half.faces[:], plane_co=(0, 0, 0), plane_no=(1, 0, 0), clear_inner=True)
    rng = random.Random(seed)
    waves = [(V(rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)).normalized() * rng.uniform(9, 15), rng.uniform(0, 6.28)) for _ in range(9)]
    for v in half.verts:
        if flat_floor and v.co.z < 0.03:
            v.co.z = 0
        else:
            v.co += v.normal * wobble * sum(math.sin(v.co.dot(k) + p) for k, p in waves) / 3
        if v.co.x < 1e-3:
            v.co.x = 0
    half.to_mesh(obj.data)
    half.free()
    n = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    d = obj.modifiers.new("d", "DECIMATE")
    d.ratio = tris / 2 / n
    apply()
    out = kit.new_bmesh()
    out.from_mesh(obj.data)
    bpy.data.objects.remove(obj, do_unlink=True)
    for v in out.verts:
        if v.is_boundary or abs(v.co.x) < 0.012:
            v.co.x = 0
    geom = out.verts[:] + out.edges[:] + out.faces[:]
    copy = bmesh.ops.duplicate(out, geom=geom)["geom"]
    dup = [g for g in copy if isinstance(g, bmesh.types.BMVert)]
    for v in dup:
        v.co.x = -v.co.x
    bmesh.ops.remove_doubles(out, verts=[v for v in out.verts if abs(v.co.x) < 1e-6], dist=1e-4)
    bmesh.ops.triangulate(out, faces=out.faces[:])
    bmesh.ops.recalc_face_normals(out, faces=out.faces[:])
    return out


def build_body():
    bm = bmesh.new()
    torso = [(-1.10, 1.42, 1.00, 0.20), (-1.0, 1.78, 0.84, 0.40), (-0.8, 1.94, 0.70, 0.53), (-0.5, 1.95, 0.67, 0.58), (-0.1, 1.97, 0.71, 0.60),
             (0.35, 2.03, 0.74, 0.65), (0.75, 1.99, 0.74, 0.68), (1.05, 1.87, 0.80, 0.60), (1.21, 1.68, 0.95, 0.44), (1.30, 1.45, 1.12, 0.18)]
    loft(bm, [((0, y, (t + b) / 2), (w, 0, 0), (0, 0, (t - b) / 2)) for y, t, b, w in torso], power=2.2)
    for c, r in (((0, -0.70, 1.74), (0.46, 0.44, 0.40)), ((0, -0.94, 1.70), (0.43, 0.36, 0.42)), ((0, -1.02, 1.42), (0.38, 0.30, 0.34)),
                 ((0, -0.97, 1.22), (0.42, 0.30, 0.38)), ((0, -0.90, 0.95), (0.36, 0.23, 0.30))):
        blob(bm, c, r)
    front = [(1.45, -0.66, 0.34, 0.22, 0.34), (1.25, -0.70, 0.365, 0.25, 0.36), (1.0, -0.75, 0.37, 0.235, 0.31), (0.8, -0.75, 0.36, 0.205, 0.24), (0.6, -0.745, 0.345, 0.182, 0.20),
             (0.4, -0.755, 0.335, 0.162, 0.168), (0.22, -0.765, 0.335, 0.162, 0.158), (0.05, -0.78, 0.345, 0.165, 0.16)]
    hind = [(1.62, 0.78, 0.36, 0.22, 0.32), (1.42, 0.76, 0.41, 0.27, 0.42), (1.2, 0.75, 0.425, 0.285, 0.46), (1.0, 0.78, 0.43, 0.27, 0.42), (0.8, 0.83, 0.42, 0.235, 0.33),
            (0.62, 0.91, 0.39, 0.20, 0.25), (0.45, 1.0, 0.365, 0.168, 0.185), (0.28, 1.0, 0.35, 0.155, 0.15), (0.05, 0.97, 0.35, 0.16, 0.15)]
    for s in (1, -1):
        for leg in (front, hind):
            loft(bm, [((x * s, y, z), (rx, 0, 0), (0, ry, 0)) for z, y, x, rx, ry in leg], power=2.4)
        for y0, x in ((-1.11, 0.36), (0.65, 0.355)):          # 腳掌：扁的圓角方塊
            loft(bm, [((x * s, y0 + d, h / 2), (w, 0, 0), (0, 0, h / 2)) for d, w, h in
                      ((0.0, 0.12, 0.15), (0.035, 0.172, 0.205), (0.12, 0.197, 0.245), (0.28, 0.19, 0.27), (0.46, 0.165, 0.27))], power=2.9)
    return facet(bm, 0.022, 9, 1500, 0.010, 11, True)


# ---------------------------------------------------------------- 頭：右半邊逐點照圖取點

CENTER = V(0, -1.13, 1.93)
HALF_FACE = [
    # 正中線：嘴 → 鼻 → 額頭 → 後腦
    (0, -1.665, 1.572), (0, -1.692, 1.632), (0, -1.722, 1.66), (0, -1.75, 1.705), (0, -1.705, 1.752), (0, -1.668, 1.845), (0, -1.655, 1.95), (0, -1.62, 2.09),
    (0, -1.53, 2.24), (0, -1.37, 2.375), (0, -1.16, 2.455), (0, -0.93, 2.41), (0, -0.74, 2.24), (0, -0.64, 2.02), (0, -0.64, 1.76), (0, -0.84, 1.50),
    # 嘴裡（下巴另外做）
    (0, -1.45, 1.585), (0, -1.15, 1.56), (0.17, -1.42, 1.58), (0.28, -1.34, 1.565), (0.26, -1.12, 1.55),
    # 鼻子與口鼻
    (0.088, -1.698, 1.748), (0.048, -1.712, 1.69), (0.10, -1.69, 1.63), (0.165, -1.655, 1.675), (0.235, -1.60, 1.635), (0.215, -1.60, 1.565), (0.105, -1.668, 1.567),
    (0.115, -1.645, 1.775), (0.31, -1.475, 1.555), (0.37, -1.36, 1.505), (0.41, -1.20, 1.475),
    # 眼睛一圈：內眼角、下緣、外眼角、上緣，外面再一圈（眉骨、眼袋）
    (0.105, -1.622, 1.822), (0.20, -1.598, 1.772), (0.31, -1.545, 1.795), (0.405, -1.455, 1.905), (0.405, -1.468, 1.975), (0.27, -1.572, 1.945), (0.15, -1.632, 1.885), (0.255, -1.585, 1.86),
    (0.10, -1.655, 1.945), (0.21, -1.632, 2.0), (0.335, -1.565, 2.045), (0.46, -1.42, 2.045),
    # 臉頰與下顎：最寬在 0.62
    (0.215, -1.572, 1.715), (0.345, -1.50, 1.70), (0.45, -1.375, 1.79), (0.525, -1.27, 1.91), (0.40, -1.385, 1.615), (0.52, -1.22, 1.70), (0.622, -1.07, 1.885), (0.585, -1.05, 1.69),
    (0.50, -1.10, 1.57), (0.585, -1.12, 2.08), (0.44, -0.98, 1.49),
    # 額頭、耳根、後腦
    (0.13, -1.60, 2.10), (0.265, -1.545, 2.16), (0.41, -1.405, 2.17), (0.15, -1.485, 2.265), (0.32, -1.37, 2.285), (0.505, -1.235, 2.225), (0.21, -1.25, 2.425), (0.40, -1.16, 2.36),
    (0.545, -1.05, 2.20), (0.22, -0.97, 2.41), (0.43, -0.93, 2.26), (0.59, -0.86, 1.98), (0.56, -0.83, 1.74), (0.23, -0.74, 2.22), (0.43, -0.70, 2.02), (0.41, -0.66, 1.74), (0.27, -0.80, 1.50),
]
EYE_RING = [(0.105, 1.822), (0.20, 1.772), (0.31, 1.795), (0.405, 1.905), (0.405, 1.975), (0.27, 1.945), (0.15, 1.885)]
EYES = ("Half", "Wide", "Closed", "Dizzy", "Rage")


def inside(p, poly):
    hit = False
    for (x0, y0), (x1, y1) in zip(poly, poly[1:] + poly[:1]):
        if (y0 > p[1]) != (y1 > p[1]) and p[0] < (x1 - x0) * (p[1] - y0) / (y1 - y0) + x0:
            hit = not hit
    return hit


def build_head():
    """回傳 (頭, 眼睛那一塊)；眼睛的三角形從頭上拿掉。"""
    pts = [V(*p) for p in HALF_FACE] + [V(-p[0], p[1], p[2]) for p in HALF_FACE if p[0] > 0]

    def flat(p):
        d = (p - CENTER).normalized()
        ang = math.degrees(math.acos(max(-1, min(1, -d.y))))
        r = math.hypot(d.x, d.z)
        return Vector((d.x / r * ang, d.z / r * ang)) if r > 1e-6 else Vector((0, 0))
    uv = [flat(p) for p in pts]
    index = {tuple(round(c, 4) for c in p): i for i, p in enumerate(pts)}
    edges = []
    for s in (1, -1):
        ring = [next(i for i, p in enumerate(pts) if abs(p.x - s * x) < 1e-4 and abs(p.z - z) < 1e-4) for x, z in EYE_RING]
        edges += list(zip(ring, ring[1:] + ring[:1]))
        for a, b in (((0.088, -1.698, 1.748), (0.048, -1.712, 1.69)), ((0.048, -1.712, 1.69), (0, -1.722, 1.66)), ((0.088, -1.698, 1.748), (0, -1.705, 1.752)),
                     ((0, -1.665, 1.572), (0.105, -1.668, 1.567)), ((0.105, -1.668, 1.567), (0.215, -1.60, 1.565)), ((0.215, -1.60, 1.565), (0.31, -1.475, 1.555))):
            edges.append(tuple(index[tuple(round(c, 4) for c in (q[0] * s if q[0] else 0, q[1], q[2]))] for q in (a, b)))
    done = delaunay_2d_cdt(uv, edges, [], 0, 1e-5)
    head, eye = kit.new_bmesh(), kit.new_bmesh()
    verts = {}

    def vert(bm, i):
        key = (id(bm), i)
        if key not in verts:
            verts[key] = bm.verts.new(pts[done[3][i][0]])
        return verts[key]

    def add(bm, tri):
        f = bm.faces.new([vert(bm, i) for i in tri])
        f.normal_update()
        if f.normal.dot(f.calc_center_median() - CENTER) < 0:
            f.normal_flip()
    for tri in done[2]:
        c = sum((pts[done[3][i][0]] for i in tri), V(0, 0, 0)) / 3
        add(eye if c.y < -1.4 and inside((abs(c.x), c.z), EYE_RING) else head, tri)
    rim = [e for e in head.edges if len(e.link_faces) == 1 and all(v.co.y > -1.2 for v in e.verts)]
    if rim:                       # 後腦收尾
        back = head.verts.new(sum((v.co for e in rim for v in e.verts), V(0, 0, 0)) / (2 * len(rim)) + V(0, 0.05, 0))
        for e in rim:
            f = head.faces.new((e.verts[0], e.verts[1], back))
            f.normal_update()
            if f.normal.dot(f.calc_center_median() - CENTER) < 0:
                f.normal_flip()
    return head, eye


def shell(rows, close=True):
    """點排成格子的一塊皮，rows 是一圈圈的點（頭尾相接）。"""
    bm = kit.new_bmesh()
    rows = [[bm.verts.new(p) for p in row] for row in rows]
    for a, b in zip(rows, rows[1:]):
        for k in range(len(a) if close else len(a) - 1):
            j = (k + 1) % len(a)
            bm.faces.new((a[k], a[j], b[j]))
            bm.faces.new((a[k], b[j], b[k]))
    return bm, rows


def build_jaw():
    """下巴：上面是嘴巴裡面（深紅）與兩顆下犬齒，下面是奶油色的下巴。"""
    lip = [(0, -1.662, 1.566), (0.108, -1.660, 1.561), (0.212, -1.594, 1.558), (0.305, -1.465, 1.548), (0.34, -1.24, 1.545)]
    low = [(0, -1.655, 1.50), (0.105, -1.632, 1.492), (0.19, -1.565, 1.492), (0.27, -1.43, 1.49), (0.31, -1.20, 1.485)]
    keel = [(0, -1.585, 1.425), (0.065, -1.55, 1.422), (0.115, -1.46, 1.418), (0.15, -1.33, 1.412), (0.16, -1.16, 1.42)]

    def loop(half):
        return [V(-x, y, z) for x, y, z in reversed(half[1:])] + [V(*p) for p in half]
    bm, rows = shell([loop(lip), loop(low), loop(keel)], close=False)
    mid = [bm.verts.new((0, y, z)) for y, z in ((-1.50, 1.535), (-1.24, 1.53))]
    n = len(lip) - 1
    top = rows[0]
    for k in range(len(top) - 1):
        m = mid[0] if n - 3 <= k <= n + 2 else mid[1]
        bm.faces.new((top[k + 1], top[k], m))
    bm.faces.new((top[n - 3], mid[1], mid[0]))
    bm.faces.new((top[n + 3], mid[0], mid[1]))
    bot = rows[2]
    for k in range(n):
        if k < n - 1:
            bm.faces.new((bot[k], bot[k + 1], bot[-2 - k], bot[-1 - k]))
        else:
            bm.faces.new((bot[k], bot[k + 1], bot[k + 2]))
    bm.faces.new([top[0], rows[1][0], bot[0], bot[-1], rows[1][-1], top[-1], mid[1]])
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def cone(bm, base, tip, r, sides=5):
    base, tip = V(*base), V(*tip)
    d = (tip - base).normalized()
    a = d.orthogonal().normalized()
    b = d.cross(a)
    ring = [bm.verts.new(base + (a * math.cos(2 * math.pi * k / sides) + b * math.sin(2 * math.pi * k / sides)) * r) for k in range(sides)]
    end = bm.verts.new(tip)
    for k in range(sides):
        bm.faces.new((ring[k], ring[(k + 1) % sides], end))
    bm.faces.new(list(reversed(ring)))


def build_teeth(up):
    bm = kit.new_bmesh()
    for s in (1, -1):
        if up:
            cone(bm, (0.125 * s, -1.585, 1.59), (0.12 * s, -1.575, 1.475), 0.026)
            cone(bm, (0.04 * s, -1.62, 1.58), (0.04 * s, -1.615, 1.545), 0.014, 4)
        else:
            cone(bm, (0.095 * s, -1.57, 1.54), (0.092 * s, -1.57, 1.62), 0.02)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def build_ear(s):
    """凹的三角耳：前面一圈邊、中間凹進去，後面鼓起來。"""
    rim = [(0.175, -1.31, 2.37), (0.285, -1.345, 2.50), (0.42, -1.365, 2.585), (0.61, -1.335, 2.67), (0.615, -1.245, 2.50), (0.60, -1.14, 2.31), (0.555, -1.04, 2.08)]
    deep = [(0.28, -1.235, 2.34), (0.35, -1.255, 2.43), (0.45, -1.275, 2.505), (0.565, -1.28, 2.59), (0.55, -1.19, 2.45), (0.52, -1.09, 2.31), (0.47, -1.02, 2.16)]
    back = [(0.20, -1.13, 2.36), (0.30, -1.13, 2.50), (0.43, -1.17, 2.58), (0.607, -1.325, 2.665), (0.615, -1.09, 2.46), (0.60, -0.97, 2.27), (0.54, -0.90, 2.06)]
    bm = kit.new_bmesh()
    def row(ps):
        return [bm.verts.new((x * s, y, z)) for x, y, z in ps]
    r, d = row(rim), row(deep)
    b = [r[3] if i == 3 else bm.verts.new((x * s, y, z)) for i, (x, y, z) in enumerate(back)]
    pit = bm.verts.new((0.42 * s, -1.10, 2.30))
    ridge = bm.verts.new((0.44 * s, -0.955, 2.36))
    for k in range(6):
        bm.faces.new((r[k], r[k + 1], d[k + 1]))
        bm.faces.new((r[k], d[k + 1], d[k]))
        bm.faces.new((d[k], d[k + 1], pit))
        for tri in ((r[k], b[k], b[k + 1]), (r[k], b[k + 1], r[k + 1])):
            if len(set(tri)) == 3:
                bm.faces.new(tri)
        if len({b[k], b[k + 1], ridge}) == 3:
            bm.faces.new((b[k + 1], b[k], ridge))
    bm.faces.new((d[0], pit, d[6], r[6], b[6], ridge, b[0], r[0]))
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def build_tail():
    """水平往後伸直；粗細照圖：根部粗、尾尖圓鈍。"""
    rows, sides = [], 8
    radii = [(0.0, 0.17), (0.09, 0.172), (0.18, 0.165), (0.28, 0.158), (0.38, 0.152), (0.48, 0.148), (0.58, 0.146), (0.68, 0.148), (0.78, 0.154), (0.87, 0.156), (0.94, 0.135), (0.985, 0.08)]
    r = random.Random(5)
    for i, (t, rad) in enumerate(radii):
        turn = 0.5 * (i % 2)
        rows.append([TAIL + V(math.cos(2 * math.pi * (k + turn) / sides) * rad * r.uniform(0.95, 1.05), t * TAIL_LENGTH + r.uniform(-0.015, 0.015), math.sin(2 * math.pi * (k + turn) / sides) * rad * r.uniform(0.95, 1.05))
                     for k in range(sides)])
    bm = kit.new_bmesh()
    loops = [[bm.verts.new(p) for p in row] for row in rows]
    for i, (a, b) in enumerate(zip(loops, loops[1:])):
        for k in range(sides):
            j = (k + 1) % sides
            tris = ((a[k], a[j], b[k]), (a[j], b[j], b[k])) if i % 2 == 0 else ((a[k], a[j], b[j]), (a[k], b[j], b[k]))
            for t in tris:
                bm.faces.new(t)
    for loop_, at in ((loops[0], TAIL + V(0, -0.12, 0)), (loops[-1], TAIL + V(0, TAIL_LENGTH, 0))):
        tip = bm.verts.new(at)
        for k in range(sides):
            bm.faces.new((loop_[k], loop_[(k + 1) % sides], tip))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def build_whiskers():
    bm = kit.new_bmesh()
    for s in (1, -1):
        for root, mid, tip in (((0.20, -1.625, 1.66), (0.45, -1.56, 1.715), (0.78, -1.36, 1.665)), ((0.215, -1.615, 1.635), (0.47, -1.55, 1.66), (0.80, -1.34, 1.56)),
                               ((0.215, -1.61, 1.61), (0.45, -1.54, 1.60), (0.74, -1.36, 1.455)), ((0.20, -1.61, 1.59), (0.40, -1.55, 1.555), (0.62, -1.42, 1.38))):
            p, q, r = (V(c[0] * s, c[1], c[2]) for c in (root, mid, tip))
            curve = [p.lerp(q, t).lerp(q.lerp(r, t), t) for t in (0, 0.33, 0.66, 1)]
            kit.add_tube(bm, curve, [0.0075, 0.007, 0.005, 0], sides=3, cell="paper.l")
    return bm


def build_collar(tree):
    """幻影分身時發光的項圈：斜斜繞著脖子一圈，貼著身體的皮往外 3 cm。"""
    x, up = V(1, 0, 0), (V(0, -0.60, 1.99) - V(0, -1.31, 1.36)).normalized()
    n = x.cross(up).normalized()
    bm = kit.new_bmesh()
    sides = 20
    rows = []
    for off, lift in ((-0.05, 0.0), (-0.04, 0.045), (0.04, 0.045), (0.05, 0.0)):
        row = []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            d = x * math.cos(a) + up * math.sin(a)
            hit = tree.ray_cast(COLLAR + d * 2, -d)[0]
            row.append(bm.verts.new(hit + d * lift + n * off))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for k in range(sides):
            j = (k + 1) % sides
            bm.faces.new((a[k], a[j], b[j], b[k]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


# ---------------------------------------------------------------- 花紋

BACK, SIDE, LOW, DARK = (0.375, 0.315, 0.27), (0.545, 0.45, 0.37), (0.66, 0.555, 0.45), (0.205, 0.165, 0.15)
CREAM, SOCK, PINK, NOSE, MOUTH = (0.93, 0.85, 0.74), (0.96, 0.92, 0.86), (0.80, 0.58, 0.50), (0.60, 0.33, 0.27), (0.42, 0.12, 0.13)

# 側面的條紋：(y, z) 折線、最粗的寬度；從 ±X 兩側投到皮上。沿著折線兩頭收尖
SIDE_STRIPES = [
    ([(-0.58, 1.93), (-0.80, 1.72), (-1.02, 1.48), (-1.22, 1.25)], 0.115), ([(-0.52, 1.80), (-0.70, 1.58), (-0.84, 1.42), (-1.0, 1.26)], 0.14),
    ([(-0.42, 1.90), (-0.46, 1.6), (-0.47, 1.3), (-0.43, 0.93)], 0.13), ([(-0.17, 1.93), (-0.19, 1.6), (-0.21, 1.35), (-0.25, 1.03)], 0.085),
    ([(0.13, 1.95), (0.11, 1.65), (0.06, 1.35), (0.0, 1.0)], 0.12), ([(0.50, 1.95), (0.46, 1.72), (0.35, 1.42), (0.27, 1.0)], 0.165),
    ([(0.92, 1.80), (0.90, 1.55), (0.84, 1.28)], 0.13), ([(1.10, 1.66), (1.08, 1.45), (1.0, 1.24)], 0.13),
    ([(1.17, 1.06), (0.95, 1.03), (0.72, 0.93), (0.52, 0.80)], 0.115), ([(1.17, 0.76), (0.98, 0.74), (0.80, 0.66), (0.66, 0.57)], 0.10), ([(1.18, 0.53), (1.02, 0.50), (0.86, 0.43)], 0.075),
    ([(-0.42, 1.10), (-0.62, 1.05), (-0.85, 1.03), (-1.08, 0.96)], 0.105), ([(-0.46, 0.82), (-0.65, 0.78), (-0.85, 0.75), (-1.0, 0.70)], 0.09), ([(-0.56, 0.58), (-0.72, 0.565), (-0.90, 0.53)], 0.07),
]
# 正面的條紋：(x, z)，從 −Y 投到身體上
FRONT_STRIPES = [([(0.50, 1.50), (0.34, 1.36), (0.18, 1.22), (0.0, 1.14)], 0.115), ([(0.55, 1.18), (0.40, 1.10), (0.24, 1.0), (0.14, 0.93)], 0.09),
                 ([(0.58, 0.90), (0.42, 0.90), (0.26, 0.82), (0.17, 0.75)], 0.10), ([(0.54, 0.64), (0.40, 0.66), (0.25, 0.64)], 0.08), ([(0.50, 0.50), (0.36, 0.50), (0.24, 0.48)], 0.065)]
# 頭上的條紋：正面 (x, z) 與側面 (y, z)
FACE_STRIPES = [([(0.030, 1.98), (0.045, 2.16), (0.035, 2.42)], 0.075), ([(0.155, 2.04), (0.165, 2.18), (0.13, 2.40)], 0.095), ([(0.255, 2.05), (0.30, 2.18), (0.29, 2.34)], 0.08),
                ([(0.40, 1.965), (0.49, 1.925), (0.60, 1.90)], 0.07), ([(0.30, 1.775), (0.40, 1.80), (0.52, 1.80)], 0.05), ([(0.13, 1.76), (0.115, 1.80), (0.12, 1.84)], 0.035),
                ([(0.40, 2.10), (0.47, 2.09), (0.55, 2.06)], 0.045)]
SKULL_STRIPES = [([(-1.40, 1.945), (-1.22, 1.90), (-1.03, 1.87)], 0.085), ([(-1.20, 1.73), (-1.02, 1.70), (-0.86, 1.62)], 0.08), ([(-1.05, 2.12), (-0.88, 2.0), (-0.74, 1.84)], 0.09), ([(-1.0, 2.38), (-0.84, 2.22), (-0.70, 2.0)], 0.10)]


def project(tree, line, axis, mirror=True):
    """把一條折線投到皮上，加密成 3D 的點，回傳左右兩條。"""
    pts = []
    for (a0, b0), (a1, b1) in zip(line, line[1:]):
        for k in range(4):
            t = k / 4
            pts.append((a0 + (a1 - a0) * t, b0 + (b1 - b0) * t))
    pts.append(line[-1])
    out = []
    for a, b in pts:
        o, d = (V(3, a, b), V(-1, 0, 0)) if axis == "x" else (V(a, -4, b), V(0, 1, 0))
        hit = tree.ray_cast(o, d)[0]
        if hit is not None:
            out.append(hit)
    lines = [np.array([tuple(p) for p in out])]
    if mirror:
        lines.append(lines[0] * np.array([-1, 1, 1]))
    return lines


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def stripes(p, lines, soft=0.004):
    """p 到每條條紋的距離 → 0..1 的遮罩；邊緣是一根根的毛尖。lines：[(3D 折線, 寬)]。"""
    mask = np.zeros(len(p))
    for pts, width in lines:
        near = np.all((p > pts.min(0) - width) & (p < pts.max(0) + width), axis=1)
        if not near.any():
            continue
        q = p[near]
        seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
        total = seg.sum()
        best, along, side, start = np.full(len(q), 1e9), np.zeros(len(q)), np.zeros(len(q)), 0.0
        middle = pts.mean(0)
        out = np.array([middle[0], 0.0, middle[2] - 1.4]) if abs(middle[0]) > 0.2 else np.array([0.0, -1.0, 0.3])
        for a, b, length in zip(pts, pts[1:], seg):
            if length < 1e-6:
                continue
            t = np.clip(((q - a) @ (b - a)) / length ** 2, 0, 1)
            d = np.linalg.norm(q - a - t[:, None] * (b - a), axis=1)
            take = d < best
            best[take], along[take] = d[take], start + t[take] * length
            side[take] = np.sign((q[take] - a) @ np.cross(b - a, out))
            start += length
        u = along / total
        body = np.sin(np.pi * np.clip(0.08 + 0.89 * u, 0, 1)) ** 0.7
        phase = pts[0].sum() * 7 + side * 1.7
        teeth = 1.08 - 0.20 * ((along / 0.095 + phase) % 1.0) - 0.15 * ((along / 0.061 + phase * 1.9) % 1.0)
        mask[near] = np.maximum(mask[near], 1 - ss(-soft, soft, best - width / 2 * body * teeth))
    return mask


def mix(c, color, w):
    return c * (1 - w[:, None]) + np.asarray(color) * w[:, None]


def poly_mask(x, z, poly, soft=0.004):
    """2D 多邊形內部（帶抗鋸齒）。"""
    poly = np.asarray(poly, dtype=float)
    hit = np.zeros(len(x), bool)
    best = np.full(len(x), 1e9)
    for (x0, y0), (x1, y1) in zip(poly, np.roll(poly, -1, axis=0)):
        cross = (y0 > z) != (y1 > z)
        with np.errstate(divide="ignore", invalid="ignore"):
            hit ^= cross & (x < (x1 - x0) * (z - y0) / (y1 - y0) + x0)
        dx, dy = x1 - x0, y1 - y0
        t = np.clip(((x - x0) * dx + (z - y0) * dy) / (dx * dx + dy * dy + 1e-12), 0, 1)
        best = np.minimum(best, np.hypot(x - x0 - t * dx, z - y0 - t * dy))
    return ss(-soft, soft, np.where(hit, best, -best))


def line_mask(x, z, line, width, soft=0.003):
    best = np.full(len(x), 1e9)
    for (x0, y0), (x1, y1) in zip(line, line[1:]):
        dx, dy = x1 - x0, y1 - y0
        t = np.clip(((x - x0) * dx + (z - y0) * dy) / (dx * dx + dy * dy + 1e-12), 0, 1)
        best = np.minimum(best, np.hypot(x - x0 - t * dx, z - y0 - t * dy))
    return 1 - ss(-soft, soft, best - width / 2)


MUZZLE = [(0, 1.40), (0, 1.655), (0.05, 1.70), (0.10, 1.735), (0.17, 1.72), (0.235, 1.665), (0.31, 1.60), (0.40, 1.60), (0.44, 1.50), (0.40, 1.40)]
UNDER_EYE = [(0.10, 1.80), (0.125, 1.755), (0.20, 1.73), (0.31, 1.76), (0.36, 1.80), (0.30, 1.80), (0.20, 1.775)]
OVER_EYE = [(0.085, 1.84), (0.14, 1.89), (0.26, 1.945), (0.37, 1.985), (0.30, 1.995), (0.20, 1.965), (0.165, 2.02), (0.125, 2.17), (0.095, 2.10), (0.075, 1.96)]


class Painter:
    """每個部件一個 paint(p, n, 三角形的顏色) → (顏色, 發光)。p 是圖上的公尺。"""

    def __init__(self, body, head):
        self.body = [(l, w) for line, w in SIDE_STRIPES for l in project(body, line, "x")] + [(l, w) for line, w in FRONT_STRIPES for l in project(body, line, "y")]
        self.head = [(l, w) for line, w in FACE_STRIPES for l in project(head, line, "y")] + [(l, w) for line, w in SKULL_STRIPES for l in project(head, line, "x")]

    def coat(self, p, n):
        """底毛：背深、身側中、下面淺；整面一個顏色（依三角形的朝向與高度），不做雜點。"""
        up = ss(0.35, 0.75, n[:, 2])
        low = ss(0.95, 0.70, p[:, 2]) * 0.55 + ss(-0.25, -0.75, n[:, 2]) * 0.6
        c = np.tile(np.asarray(SIDE), (len(p), 1))
        return mix(mix(c, LOW, np.clip(low, 0, 1)), BACK, up)

    def body_paint(self, p, n, fc, fn):
        c = self.coat(fc, fn)
        glow = stripes(p, self.body)
        spine = (1 - ss(0.045, 0.055, np.abs(p[:, 0]))) * ss(1.5, 1.6, p[:, 2]) * ss(-0.7, -0.55, p[:, 1])
        glow = np.maximum(glow, spine)
        # 肚子、胸口的奶油色：胸口是上寬下窄的 V，跟脖子的圖一樣
        belly = ss(0.92, 0.88, fc[:, 2]) * ss(-0.60, -0.45, fc[:, 1]) * ss(0.50, 0.38, fc[:, 1]) * (fc[:, 2] > 0.6)
        bib = poly_mask(np.abs(p[:, 0]), p[:, 2], [(0, 0.5), (0.13, 0.62), (0.20, 0.82), (0.13, 1.0), (0.18, 1.12), (0.30, 1.42), (0.36, 1.62), (0, 1.62)]) * ss(-0.78, -0.86, p[:, 1])
        c = mix(c, CREAM, np.maximum(belly * 0.7, bib))
        neck = stripes(p, self.body[len(SIDE_STRIPES) * 2:len(SIDE_STRIPES) * 2 + 2])
        glow = np.where(bib > 0.5, neck, glow)
        c = mix(c, DARK, glow * 0.92)
        front = np.where(p[:, 1] < 0, p[:, 1] + 0.86, p[:, 1] - 0.90)      # 襪子：腳掌前半與腳趾
        sock = ss(0.235, 0.225, p[:, 2] + 0.35 * front + 0.012 * np.abs((p[:, 0] / 0.05) % 1 * 2 - 1))
        c = mix(c, SOCK, sock)
        glow = glow * (1 - sock)
        # 肉球：腳底
        for y0 in (-0.86, 0.90):
            for x, y, r in ((0.36, y0 + 0.02, 0.085), (0.25, y0 - 0.115, 0.038), (0.325, y0 - 0.155, 0.04), (0.40, y0 - 0.155, 0.04), (0.47, y0 - 0.115, 0.038)):
                c = mix(c, PINK, (1 - ss(r - 0.004, r + 0.004, np.hypot(np.abs(p[:, 0]) - x, p[:, 1] - y))) * (p[:, 2] < 0.02))
        return c, glow

    def head_fur(self, p, fc, fn):
        c = self.coat(fc + np.array([0, 0, -0.3]), fn * np.array([1, 1, 0.8]))
        ax, z = np.abs(p[:, 0]), p[:, 2]
        front = ss(-1.18, -1.30, p[:, 1])
        glow = stripes(p, self.head)
        cream = np.maximum(poly_mask(ax, z, MUZZLE), poly_mask(ax, z, UNDER_EYE) * 0.75) * front
        brow = poly_mask(ax, z, OVER_EYE) * front
        glow = glow * (1 - poly_mask(ax, z, MUZZLE) * front)
        c = mix(mix(c, (0.80, 0.69, 0.57), brow), CREAM, cream)
        c = mix(c, DARK, glow * 0.92)
        return c, glow

    def head_paint(self, p, n, fc, fn):
        c, glow = self.head_fur(p, fc, fn)
        ax, z, front = np.abs(p[:, 0]), p[:, 2], p[:, 1] < -1.4
        inner = (fn[:, 2] < -0.6) & (fc[:, 1] < -1.05) & (fc[:, 2] < 1.60) & (np.abs(fc[:, 0]) < 0.34)
        nose = poly_mask(ax, z, [(-0.01, 1.66), (0.048, 1.69), (0.088, 1.735), (0.08, 1.752), (-0.01, 1.756)]) * front
        c = mix(c, NOSE, nose)
        nostril = line_mask(ax, z, [(0.036, 1.695), (0.062, 1.712)], 0.014) * front
        line = np.maximum(line_mask(p[:, 0], z, [(0, 1.655), (0, 1.60)], 0.011), line_mask(ax, z, [(0, 1.602), (0.045, 1.578), (0.10, 1.572), (0.17, 1.582), (0.225, 1.566)], 0.014)) * front
        for x0, z0 in ((0.135, 1.665), (0.175, 1.678), (0.215, 1.668), (0.145, 1.635), (0.19, 1.645), (0.225, 1.632), (0.165, 1.61)):
            line = np.maximum(line, (1 - ss(0.006, 0.010, np.hypot(ax - x0, z - z0))) * 0.75 * front)
        c = mix(c, (0.12, 0.08, 0.07), np.maximum(line, nostril))
        c = mix(c, MOUTH, inner.astype(float))
        # 眼角往鼻子的深色線，跟眼線接在一起
        c = mix(c, (0.13, 0.09, 0.08), line_mask(ax, z, [(0.125, 1.832), (0.098, 1.805), (0.098, 1.775)], 0.020) * front)
        return c, glow * (1 - inner)

    def eye_paint(self, state):
        up_line = [(0.108, 1.818), (0.155, 1.868), (0.26, 1.922), (0.395, 1.958)]
        shapes = {"Half": up_line + [(0.372, 1.868), (0.315, 1.812), (0.235, 1.784), (0.165, 1.79)],
                  "Wide": [(0.112, 1.83), (0.15, 1.905), (0.225, 1.955), (0.32, 1.965), (0.39, 1.93), (0.39, 1.86), (0.325, 1.80), (0.235, 1.777), (0.16, 1.787)]}
        shapes["Rage"] = shapes["Half"]
        lid = [(0.115, 1.818), (0.19, 1.80), (0.275, 1.812), (0.345, 1.855), (0.392, 1.93)]

        def paint(p, n, fc, fn):
            c, glow = self.head_fur(p, fc, fn)
            ax, z = np.abs(p[:, 0]), p[:, 2]
            ink = (0.075, 0.055, 0.05)
            if state == "Closed":
                return mix(c, ink, line_mask(ax, z, lid, 0.022)), glow * 0
            if state == "Dizzy":
                x0, z0 = 0.255, 1.868
                r, a = np.hypot(ax - x0, (z - z0) * 1.08), np.arctan2(z - z0, (ax - x0))
                disc = 1 - ss(0.088, 0.094, r)
                swirl = np.abs((r / 0.034 - a / (2 * np.pi)) % 1.0 - 0.5) * 0.034
                c = mix(c, CREAM, disc)
                return mix(c, ink, np.maximum((1 - ss(0.0045, 0.0075, swirl)) * disc, line_mask(r, np.zeros_like(r), [(0.09, 0), (0.0901, 0)], 0.012))), glow * 0
            shape = shapes[state]
            m = poly_mask(ax, z, shape)
            cx, cz, rx, rz = {"Half": (0.258, 1.868, 0.062, 0.074), "Wide": (0.255, 1.873, 0.058, 0.066), "Rage": (0.262, 1.862, 0.013, 0.075)}[state]
            r = np.hypot((ax - cx) / rx, (z - cz) / rz)
            iris = np.tile(np.asarray((0.44, 0.47, 0.27) if state != "Rage" else (1.0, 0.12, 0.05)), (len(p), 1))
            iris = mix(iris, (0.21, 0.23, 0.13) if state != "Rage" else (0.75, 0.03, 0.03), ss(0.045, 0.0, np.minimum(1.0, np.abs(z - np.interp(ax, [q[0] for q in up_line], [q[1] for q in up_line])))) * 0.8 if state != "Wide" else ss(0.075, 0.09, np.hypot(ax - cx, z - cz)))
            iris = mix(iris, (0.04, 0.03, 0.03), 1 - ss(0.94, 1.06, r))
            c = c * (1 - m[:, None]) + iris * m[:, None]
            edge = line_mask(ax, z, shape + shape[:1], 0.013)
            if state != "Wide":
                edge = np.maximum(edge, line_mask(ax, z, up_line, 0.026))
            c = mix(c, ink, edge)
            hot = m * (1 - edge) * ss(0.94, 1.06, r) if state == "Rage" else glow * 0
            return c, hot
        return paint

    def ear_paint(self, p, n, fc, fn):
        c = np.tile(np.asarray(BACK) * 0.9, (len(p), 1))
        ax = np.abs(fc[:, 0])
        depth = fn[:, 1] < 0.05
        rim = [(0.175, 2.37), (0.285, 2.50), (0.42, 2.585), (0.61, 2.67), (0.615, 2.50), (0.60, 2.31), (0.555, 2.08)]
        edge = line_mask(np.abs(p[:, 0]), p[:, 2], rim, 0.044)
        inner = np.tile(np.asarray((0.93, 0.76, 0.66)), (len(p), 1))
        inner = mix(inner, (0.78, 0.56, 0.48), ss(-0.35, 0.1, fn[:, 0] * np.sign(fc[:, 0])) * 0.5)
        inner = mix(inner, np.asarray(SIDE) * 0.95, edge)
        c[depth] = inner[depth]
        return c, np.zeros(len(p))

    def jaw_paint(self, p, n, fc, fn):
        c = np.tile(np.asarray(CREAM), (len(p), 1))
        inside_ = (fn[:, 2] > 0.35) & (fc[:, 2] > 1.52)
        c[inside_] = MOUTH
        tongue = inside_ & (np.abs(p[:, 0]) < 0.10)
        c[tongue] = (0.78, 0.36, 0.36)
        back = fc[:, 1] > -1.3
        c[back & ~inside_] = LOW
        return c, np.zeros(len(p))

    def tail_paint(self, p, n, fc, fn):
        t = (p[:, 1] - TAIL.y) / TAIL_LENGTH
        c = self.coat(fc + np.array([0, 0, 0.2]), fn)
        wob = 0.018 * np.abs((np.arctan2(p[:, 2] - TAIL.z, p[:, 0]) / 0.42) % 1 * 2 - 1)
        glow = np.zeros(len(p))
        for a, w in ((0.12, 0.05), (0.28, 0.055), (0.44, 0.06), (0.60, 0.065)):
            glow = np.maximum(glow, 1 - ss(-0.003, 0.003, np.abs(t - a) - w / 2 - wob * 0.6 + 0.008))
        glow = np.maximum(glow, ss(0.748, 0.754, t + wob))
        return mix(c, DARK, glow * 0.92), glow

    def tooth_paint(self, p, n, fc, fn):
        return np.tile(np.asarray((0.97, 0.94, 0.88)), (len(p), 1)), np.zeros(len(p))


# ---------------------------------------------------------------- 貼圖：每個三角形一塊

def bake(jobs):
    """jobs：[(物件, paint, 放大倍率)]，物件的網格還是圖上的公尺。每個三角形攤平後依高度排進貼圖，照 3D 位置算顏色（邊緣多畫幾格，不會滲到別塊）。"""
    tris = []
    for obj, paint, density in jobs:
        mesh = obj.data
        mesh.calc_loop_triangles()
        off = np.array(obj.location)
        for poly in mesh.polygons:
            assert len(poly.vertices) == 3
            co = np.array([mesh.vertices[i].co for i in poly.vertices]) + off
            e = [np.linalg.norm(co[(k + 1) % 3] - co[k]) for k in range(3)]
            k = int(np.argmax(e))
            a, b, c = co[k], co[(k + 1) % 3], co[(k + 2) % 3]
            ux = (b - a) / max(e[k], 1e-9)
            t = (c - a) @ ux
            h = np.linalg.norm(c - a - t * ux)
            uy = (c - a - t * ux) / max(h, 1e-9)
            tris.append(dict(obj=obj, poly=poly.index, k=k, a=a, ux=ux, uy=uy, w=e[k], h=h, t=t, d=density, paint=paint, center=co.mean(0), normal=np.array(poly.normal)))
    pad = 3

    def pack(px):
        """回傳是否放得下；px 是每公尺幾格。"""
        x = y = row = 0
        for q in order:
            w, h = int(q["w"] * px * q["d"]) + 2 * pad + 1, int(q["h"] * px * q["d"]) + 2 * pad + 1
            if x + w > SIZE:
                x, y, row = 0, y + row, 0
            q["at"] = (x, y, w, h)
            x, row = x + w, max(row, h)
        return y + row <= SIZE
    order = sorted(tris, key=lambda q: -q["h"] * q["d"])
    lo, hi = 50.0, 1200.0
    while hi - lo > 1:
        mid = (lo + hi) / 2
        lo, hi = (mid, hi) if pack(mid) else (lo, mid)
    pack(lo)
    color, glow = np.zeros((SIZE, SIZE, 3), np.float32), np.zeros((SIZE, SIZE), np.float32)
    rng = random.Random(9)
    groups = {}
    for q in tris:
        groups.setdefault(q["paint"], []).append(q)
    for paint, items in groups.items():
        P, C, N, spans = [], [], [], []
        for q in items:
            x, y, w, h = q["at"]
            s = lo * q["d"]
            gx, gy = np.meshgrid((np.arange(w) + 0.5 - pad) / s, (np.arange(h) + 0.5 - pad) / s)
            pts = q["a"] + gx.reshape(-1, 1) * q["ux"] + gy.reshape(-1, 1) * q["uy"]
            P.append(pts)
            C.append(np.repeat(q["center"][None], len(pts), 0))
            N.append(np.repeat(q["normal"][None], len(pts), 0))
            spans.append(len(pts))
        P, C, N = np.concatenate(P), np.concatenate(C), np.concatenate(N)
        out, hot = paint(P, N, C, N)
        i = 0
        for q, n in zip(items, spans):
            x, y, w, h = q["at"]
            key = (round(abs(q["center"][0]), 3), round(q["center"][1], 3), round(q["center"][2], 3))   # 左右同一個明暗；眼睛的五張也一樣
            shade = 1 + 0.055 * (random.Random(str(key)).random() * 2 - 1)
            color[y:y + h, x:x + w] = (out[i:i + n] * shade).reshape(h, w, 3)
            glow[y:y + h, x:x + w] = hot[i:i + n].reshape(h, w)
            i += n
    for obj, _, _ in jobs:
        if not obj.data.uv_layers:
            obj.data.uv_layers.new(name="UVMap")
    for q in tris:
        x, y, w, h = q["at"]
        s = lo * q["d"]
        flat = [(0, 0), (q["w"], 0), (q["t"], q["h"])]
        loops = q["obj"].data.polygons[q["poly"]].loop_indices
        uv = q["obj"].data.uv_layers.active.data
        for j, (u, v) in enumerate(flat):
            uv[loops[(q["k"] + j) % 3]].uv = ((x + pad + u * s) / SIZE, (y + pad + v * s) / SIZE)
    return np.clip(color, 0, 1), np.clip(glow, 0, 1), lo


def save_image(name, rgb):
    path = os.path.join(kit.TEXTURES_DIR, name + ".png")
    img = bpy.data.images.get(name) or bpy.data.images.new(name, SIZE, SIZE, alpha=False)
    px = np.ones((SIZE, SIZE, 4), np.float32)
    px[..., :3] = rgb if rgb.ndim == 3 else rgb[..., None]
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw, img.file_format = path, "PNG"
    img.save()
    return img


def textured_material(name, img):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    mat.node_tree.links.new(node.outputs["Color"], mat.node_tree.nodes["Principled BSDF"].inputs["Base Color"])
    mat.node_tree.nodes.active = node
    return mat


# ---------------------------------------------------------------- 合成圖

CURVE = [V(0, 1.12, 1.68), V(0, 1.31, 1.45), V(0, 1.37, 1.12), V(0, 1.43, 0.78), V(0, 1.50, 0.47), V(0, 1.57, 0.22)]


def curled(obj):
    """圖上的尾巴：往下垂、尾尖往後勾。只給合成圖用。"""
    mesh = obj.data.copy()
    lengths = [0.0]
    for a, b in zip(CURVE, CURVE[1:]):
        lengths.append(lengths[-1] + (b - a).length)

    def at(s):
        s = max(0.0, min(0.999, s)) * lengths[-1]
        for i in range(len(CURVE) - 1):
            if s <= lengths[i + 1]:
                t = (s - lengths[i]) / (lengths[i + 1] - lengths[i])
                return CURVE[i].lerp(CURVE[i + 1], t)
        return CURVE[-1]
    for v in mesh.vertices:
        s = v.co.y / SCALE / TAIL_LENGTH
        c, d = at(s), (at(s + 0.06) - at(s - 0.06)).normalized()
        v.co = (c + V(1, 0, 0) * v.co.x / SCALE + V(1, 0, 0).cross(d) * -v.co.z / SCALE) * SCALE - obj.location
    copy = bpy.data.objects.new("_tail", mesh)
    obj.users_collection[0].objects.link(copy)
    copy.location = obj.location
    return copy


def preview(objs, name, views, size):
    scene = objs[0].users_scene[0]
    for o in scene.objects:
        o.hide_render = o not in objs
    cam_data = bpy.data.cameras.new("_Cam")
    cam_data.type = "ORTHO"
    cam = bpy.data.objects.new("_Cam", cam_data)
    scene.collection.objects.link(cam)
    scene.camera = cam
    r = scene.render
    r.engine, r.resolution_percentage, r.image_settings.file_format = "BLENDER_WORKBENCH", 100, "PNG"
    r.resolution_x, r.resolution_y = size
    scene.view_settings.view_transform = "Standard"
    sh = scene.display.shading
    sh.light, sh.color_type, sh.background_type, sh.background_color, sh.show_object_outline = "STUDIO", "TEXTURE", "VIEWPORT", (0.10, 0.10, 0.11), False
    made = []
    for i, (center, direction, width) in enumerate(views):
        d = V(*direction).normalized()
        cam.location = V(*center) * SCALE + d * 12
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        cam_data.ortho_scale = width * SCALE
        r.filepath = os.path.join(kit.PREVIEW_DIR, f"_{name}_{i}.png")
        with bpy.context.temp_override(scene=scene):
            bpy.ops.render.render(write_still=True, scene=scene.name)
        img = bpy.data.images.load(r.filepath)
        made.append(np.array(img.pixels[:], np.float32).reshape(size[1], size[0], 4))
        bpy.data.images.remove(img)
        os.remove(r.filepath)
    sheet = np.hstack(made)
    out = os.path.join(kit.PREVIEW_DIR, name + ".png")
    img = bpy.data.images.new("_sheet", sheet.shape[1], sheet.shape[0], alpha=False)
    img.pixels.foreach_set(sheet.ravel())
    img.filepath_raw, img.file_format = out, "PNG"
    img.save()
    bpy.data.images.remove(img)
    bpy.data.objects.remove(cam, do_unlink=True)
    for o in scene.objects:
        o.hide_render = False
    return out


# ---------------------------------------------------------------- 組裝

def build():
    kit.build_palette()
    col = kit.begin(NAME)
    objs, jobs = {}, []

    def add(name, bm, origin, paint=None, density=1.0, material=None):
        obj = kit.make_object(name, bm, col, origin, recalc=False)
        if paint is None:
            kit.finalize(obj, material=kit.special_material(material, (1, 0.8, 0.25)) if material else None, recalc=material is not None)
        else:
            tmp = bmesh.new()
            tmp.from_mesh(obj.data)
            bmesh.ops.triangulate(tmp, faces=tmp.faces[:])
            tmp.to_mesh(obj.data)
            tmp.free()
            for poly in obj.data.polygons:
                poly.use_smooth = False
            jobs.append((obj, paint, density))
        objs[name] = obj
        return obj
    body = build_body()
    body_tree = BVHTree.FromBMesh(body)
    head, eye = build_head()
    whole = head.copy()
    tmp = bpy.data.meshes.new("_t")
    eye.to_mesh(tmp)
    whole.from_mesh(tmp)
    bpy.data.meshes.remove(tmp)
    painter = Painter(body_tree, BVHTree.FromBMesh(whole))
    whole.free()
    collar = build_collar(body_tree)
    add("Body", body, (0, 0, 0), painter.body_paint)
    add("Head", head, NECK, painter.head_paint, 1.9)
    for state in EYES:
        add("Eyes_" + state, eye.copy(), NECK, painter.eye_paint(state), 4.2)
    eye.free()
    add("Teeth", build_teeth(True), NECK, painter.tooth_paint)
    add("Jaw", build_jaw(), JAW, painter.jaw_paint, 1.5)
    add("JawTeeth", build_teeth(False), JAW, painter.tooth_paint)
    for s, side in ((1, "L"), (-1, "R")):
        add("Ear_" + side, build_ear(s), V(EAR.x * s, EAR.y, EAR.z), painter.ear_paint, 1.3)
    add("Tail", build_tail(), TAIL, painter.tail_paint)
    add("Whiskers", build_whiskers(), NECK)
    add("Collar", collar, COLLAR, material="OiiaCat_Collar")

    color, glow, density = bake(jobs)
    mat = textured_material("OiiaCat_Body", save_image(TEX, color))
    save_image(GLOW, glow)
    for obj, _, _ in jobs:
        obj.data.materials.clear()
        obj.data.materials.append(mat)
    for obj in objs.values():               # 圖上的公尺 → 遊戲的公尺
        for v in obj.data.vertices:
            v.co *= SCALE
        obj.location *= SCALE
        obj.data.update()

    report = {"tris": {k: len(o.data.polygons) for k, o in objs.items()}, "px_per_m": round(density / SCALE)}
    everything = list(objs.values())
    report["blend"] = kit.save_blend(NAME)
    if "--no-export" not in sys.argv:
        report["fbx"] = kit.export_fbx(everything, f"Char/{NAME}.fbx")
    hidden = {"Collar"} | {"Eyes_" + s for s in EYES[1:]}
    tail = curled(objs["Tail"])
    shown = [o for n, o in objs.items() if n not in hidden and n != "Tail"] + [tail]
    mid = (0, -0.1, 1.33)
    preview(shown, NAME, [(mid, (0, -1, 0), 3.4), (mid, (1, 0, 0), 3.7), (mid, (0, 1, 0), 3.4), ((0, -0.2, 1.3), (-0.55, -1, 0.28), 3.7)], (620, 520))
    faces = []
    for state in EYES:
        shown = [o for n, o in objs.items() if n not in hidden and n != "Tail" and not n.startswith("Eyes")] + [objs["Eyes_" + state], tail]
        faces.append(np.array(1))
        preview(shown, f"{NAME}_{state}", [((0, -1.3, 1.95), (0, -1, 0), 1.75)], (520, 520))
    preview([o for n, o in objs.items() if n not in hidden and n != "Tail"] + [tail], NAME + "_face", [((0, -1.3, 1.95), (0, -1, 0), 1.75), ((0, -1.2, 1.95), (0.8, -1, 0.1), 1.9), ((0, -1.2, 1.95), (1, 0, 0), 1.9)], (560, 520))
    return report


result = build()
if bpy.app.background:
    print("RESULT " + json.dumps(result, ensure_ascii=False, default=str)[:1500])
