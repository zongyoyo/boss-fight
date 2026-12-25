"""
狂戰貓 CH_BerserkerCat（照 docs/boss-berserker-cat.md「外型」）：雙足站立的灰色大公貓，左肩厚肩甲、紅腰布、右眼刀疤、左耳缺角，
拿一把比自己還高的缺口大刀。頭頂約 3.2 m、刀長約 3.5 m。

    blender -b --factory-startup -P Art/Blender/assets/char/CH_BerserkerCat.py            # 建模、合成圖、.blend、FBX
    ... -- --no-export     只出預覽

姿勢全部由 Unity 的 BerserkerCatPoser 做，所以這裡是「骨架的靜止姿勢」：手臂、腿垂直往下、尾巴水平往後。關節位置（下面那一組常數）
跟 BerserkerCatBuilder 的節點一樣；軀幹、四肢、尾巴在 Unity 端加骨頭權重（BerserkerCatBuilder.Skin*），其他部件是剛體。
手臂與腿的本地 −Y 是關節彎出去的那一側（手肘、膝蓋）。
座標：正面朝 −Y、+X 是貓的左手邊（Unity 的 −X）。刀在右手（−X）。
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
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt

_HERE = os.path.dirname(os.path.abspath(__file__))
_LIB = os.path.join(_HERE, "..", "..", "lib")
if _LIB not in sys.path:
    sys.path.insert(0, _LIB)
import fur_kit  # noqa: E402
import lowpoly_kit as kit  # noqa: E402

importlib.reload(kit)
importlib.reload(fur_kit)
from fur_kit import V, face, merge, on_face, organic, patch, skin, soft, tuft  # noqa: E402

NAME = "CH_BerserkerCat"
rng = random.Random(77)
FUR, DARK, WHITE = "storm_fur", "storm_dark", "beard"

with open(os.path.join(_HERE, "..", "env", "lami_elf", "glyphs.json"), encoding="utf-8") as _f:
    GLYPHS = json.load(_f)

# 關節（資產空間；左 = +X）
HIPS = V(0, 0, 1.25)
CHEST = V(0, -0.05, 2.05)
NECK = V(0, -0.15, 2.40)
SHOULDER = V(0.62, -0.10, 2.10)
ELBOW, WRIST = 0.72, 1.40          # 從肩膀往下多遠
HIP = V(0.33, 0, 1.13)
KNEE, ANKLE = 0.62, 1.20           # 從髖往下多遠
SOLE = 0.12                        # 腳底在腳踝下面多少（BerserkerCatPoser.footHeight）
TAIL = V(0, 0.44, 1.30)
TAIL_SEGMENT, TAIL_COUNT = 0.32, 7
JAW = V(0, -0.34, 2.475)
EYE = V(0.205, 0, 2.735)
EAR = V(0.27, -0.10, 3.0)
WAIST = 1.22


# ---------------------------------------------------------------- 小工具

def ring(bm, center, rx, ry, sides, turn=0.0, tilt=(0, 0)):
    """水平的一圈點；tilt 是往 x、y 方向傾斜的比例。"""
    pts = []
    for k in range(sides):
        a = 2 * math.pi * (k + turn) / sides
        x, y = math.cos(a) * rx, math.sin(a) * ry
        pts.append(bm.verts.new(center + V(x, y, x * tilt[0] + y * tilt[1])))
    return pts


def strip(bm, a, b, cell_of, half):
    """兩圈之間的三角帶；b 比 a 轉了半格時（half）排成菱形切面。"""
    n, layer = len(a), kit._layer(bm)
    for k in range(n):
        j = (k + 1) % n
        tris = ((a[k], a[j], b[k]), (a[j], b[j], b[k])) if half >= 0 else ((a[k], a[j], b[j]), (a[k], b[j], b[k]))
        for tri in tris:
            f = bm.faces.new(tri)
            f.normal_update()
            f[layer] = kit.cell_index(cell_of(f))


def fan(bm, a, tip, cell_of):
    layer = kit._layer(bm)
    v = bm.verts.new(tip)
    for k in range(len(a)):
        f = bm.faces.new((a[k], a[(k + 1) % len(a)], v))
        f.normal_update()
        f[layer] = kit.cell_index(cell_of(f))


def limb(rings, sides, pick, top, bottom):
    """一條肢體：rings = [(中心, rx, ry)]，相鄰兩圈錯開半格；pick(第幾段, 面) 回傳色票格子。top、bottom 是兩端收尖的點。"""
    bm = kit.new_bmesh()
    loops = [ring(bm, V(*c), rx, ry, sides, 0.5 * (i % 2)) for i, (c, rx, ry) in enumerate(rings)]
    fan(bm, loops[0], V(*top), lambda f: pick(0, f))
    for i, (a, b) in enumerate(zip(loops, loops[1:])):
        strip(bm, a, b, lambda f, i=i: pick(i, f), 1 if i % 2 == 0 else -1)
    fan(bm, loops[-1], V(*bottom), lambda f: pick(len(rings) - 1, f))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    for f in bm.faces:
        f.normal_update()
    return bm


def lock(bm, base, direction, length, width, group, up=None, bend=0.12, thick=0.42):
    """一撮毛：從 base 往 direction 長出去、尾端收尖，稍微往下彎。"""
    d = V(*direction).normalized()
    up = V(*up) if up else V(0, 0, 1) if abs(d.z) < 0.85 else V(0, -1, 0)
    base = V(*base)
    pts = [base - d * length * 0.12, base + d * length * 0.36 + up * length * 0.05, base + d * length - up * length * bend]
    tuft(bm, pts, (width * 0.9, width, 0), width * thick, group, up=up, mix=(0.3, 0.6, 0.1))


def solid(bm, outline, y0, y1, cell, side=None):
    """x–z 平面的外框往 y 方向擠出（y0 是正面）。"""
    front = [bm.verts.new((x, y0, z)) for x, z in outline]
    back = [bm.verts.new((x, y1, z)) for x, z in outline]
    n = len(outline)
    made = [face(bm, front, cell=cell), face(bm, list(reversed(back)), cell=side or cell)]
    for i in range(n):
        j = (i + 1) % n
        made.append(face(bm, (front[j], front[i], back[i], back[j]), cell=side or cell))
    bmesh.ops.recalc_face_normals(bm, faces=made)


def claw(bm, base, direction, length, r, cell="beard.d"):
    d = V(*direction).normalized()
    b = V(*base)
    kit.add_tube(bm, [b, b + d * length * 0.55, b + d * length + V(0, 0, -length * 0.22)], [r, r * 0.7, 0], sides=4, cell=cell)


def place(bm, matrix):
    bmesh.ops.transform(bm, matrix=matrix, verts=bm.verts[:])
    return bm


# ---------------------------------------------------------------- 軀幹

def build_torso():
    """寬肩厚胸的大公貓：胸口一片白毛，脖子一圈鬃毛。"""
    blobs = [((0, 0.0, 1.50), (0.60, 0.52, 0.46), (0, 0, 0)), ((0, -0.05, 2.0), (0.66, 0.53, 0.42), (0, 0, 0)), ((0, 0.12, 2.16), (0.56, 0.40, 0.30), (0, 0, 0)),
             ((0, 0.03, 1.2), (0.55, 0.48, 0.32), (0, 0, 0)), ((0, -0.08, 2.36), (0.34, 0.33, 0.22), (0, 0, 0))]
    for s in (1, -1):
        blobs += [((0.5 * s, -0.06, 2.10), (0.30, 0.29, 0.28), (0, 0, 0)), ((0.24 * s, -0.33, 2.0), (0.28, 0.2, 0.22), (0, 0, 0))]
    bib = [(0, -24), (9, -19), (20, -6), (29, 9), (33, 24), (30, 40), (22, 56), (12, 70)]

    def pick(u, v, n):
        u = abs(u)
        white = -24 < v < 70 and any(min(p[1], q[1]) <= v <= max(p[1], q[1]) and u < p[0] + (q[0] - p[0]) * (v - p[1]) / (q[1] - p[1]) for p, q in zip(bib, bib[1:]))
        return soft(WHITE if white else FUR, n, 0.6, -0.5)
    bm = skin(blobs, (0, 0, 1.72), [(0, 1), (18, 6), (36, 12), (54, 16), (72, 20), (90, 20), (108, 18), (127, 15), (147, 10), (165, 5)], bib, pick, 7.0, rear=FUR + ".m")
    tree = BVHTree.FromBMesh(bm)
    # 胸口的白毛：三層往下垂的毛撮，中間長、兩邊短
    for z, y, row, length in ((1.86, -0.52, (-0.12, 0.12), 0.30), (2.0, -0.55, (-0.23, 0, 0.23), 0.36), (2.17, -0.48, (-0.3, -0.12, 0.12, 0.3), 0.36)):
        for x in row:
            hit = on_face(tree, x, z, 0.0)
            lock(bm, hit + V(0, 0.03, 0), (x * 0.35, -0.3, -1), length * (1 - abs(x) * 0.8), 0.2, WHITE, up=(0, -1, 0), bend=-0.05, thick=0.35)
    # 鬃毛：脖子後面與兩側一圈
    for i in range(11):
        a = math.radians(-20 + 220 * i / 10)
        d = V(math.cos(a), math.sin(a), 0)
        odd = i % 2
        lock(bm, V(0, -0.02, 2.34 - 0.05 * odd) + V(d.x * 0.34, d.y * 0.30, 0), d + V(0, 0, -0.55 - 0.3 * odd), 0.42 + 0.06 * odd, 0.27, FUR if odd else DARK, bend=0.1)
    # 背上的暗色斑紋：三條橫紋貼在背上
    for z, w, h in ((2.0, 0.42, 0.13), (1.76, 0.46, 0.13), (1.52, 0.38, 0.12)):
        for s in (1, -1):
            stripe(bm, tree, [(0.03 * s, z - 0.02), (w * 0.55 * s, z + 0.05), (w * s, z - 0.03)], h, 1)
    build_strap(bm, BVHTree.FromBMesh(bm))
    return bm, tree


def back_point(tree, x, z, side, lift):
    hit = tree.ray_cast(V(x, 3 * side, z), V(0, -side, 0))[0]
    return hit + V(0, lift * side, 0)


def stripe(bm, tree, line, width, side, group=DARK, lift=0.018, steps=5):
    """貼在表面上的一道斑紋（兩頭尖）：line 是 (x, z) 的折線，side 1 = 背後、−1 = 正面；多取幾個點才會貼著切面走。"""
    line = [Vector(p) for p in line]
    total = sum((b - a).length for a, b in zip(line, line[1:]))
    pts = []
    for i in range(steps + 1):
        left = total * i / steps
        for a, b in zip(line, line[1:]):
            d = (b - a).length
            if left <= d + 1e-6:
                pts.append((a.lerp(b, left / d), (b - a) / d))
                break
            left -= d
    rows = []
    for i, (p, t) in enumerate(pts):
        w = width / 2 * math.sin(math.pi * (0.12 + 0.88 * i / steps)) if 0 < i < steps else 0
        n = Vector((-t.y, t.x))
        rows.append([back_point(tree, *(p + n * w * k), side, lift) for k in ((-1, 0, 1) if w else (0,))])
    sink = V(0, -0.07 * side, 0)
    made = []
    rows = [[bm.verts.new(q) for q in row] for row in rows]
    deep = [[bm.verts.new(v.co + sink) for v in (row[0], row[-1])] if len(row) > 1 else [bm.verts.new(row[0].co + sink)] for row in rows]
    for a, b, da, db in zip(rows, rows[1:], deep, deep[1:]):
        if len(a) == 1:
            made += [(a[0], b[0], b[1]), (a[0], b[1], b[2]), (a[0], da[0], db[0], b[0]), (a[0], b[2], db[1], da[0])]
        elif len(b) == 1:
            made += [(a[0], b[0], a[1]), (a[1], b[0], a[2]), (a[0], da[0], db[0], b[0]), (a[2], b[0], db[0], da[1])]
        else:
            made += [(a[0], b[0], b[1], a[1]), (a[1], b[1], b[2], a[2]), (a[0], da[0], db[0], b[0]), (a[2], b[2], db[1], da[1])]
    made = [face(bm, f, cell=group + ".m") for f in made]
    bmesh.ops.recalc_face_normals(bm, faces=made)


def surface_out(tree, p, axis_y=0.0):
    """從軀幹中軸往 p 的方向打出去，回傳 (表面點, 往外的方向)。"""
    c = V(0, axis_y, p.z)
    d = (p - c).normalized()
    hit = tree.ray_cast(c + d * 3, -d)[0]
    return hit, d


def build_strap(bm, tree):
    """綁肩甲的皮帶：左肩繞到右腰，前後各一段，正面一個黃銅扣。"""
    for path in ([(0.52, -0.5, 2.30), (0.36, -0.6, 2.12), (0.16, -0.6, 1.92), (-0.08, -0.6, 1.72), (-0.3, -0.55, 1.52), (-0.5, -0.4, 1.33)],
                 [(0.52, 0.4, 2.32), (0.34, 0.5, 2.12), (0.12, 0.5, 1.9), (-0.12, 0.5, 1.68), (-0.34, 0.5, 1.48), (-0.52, 0.4, 1.33)]):
        rows = []
        for i, p in enumerate(path):
            hit, d = surface_out(tree, V(*p))
            q = V(*path[min(i + 1, len(path) - 1)]) - V(*path[max(i - 1, 0)])
            side = q.cross(d).normalized() * 0.075
            rows.append([bm.verts.new(hit + d * h + side * s) for h, s in ((0.025, -1), (0.05, 0), (0.025, 1), (-0.09, 1), (-0.09, -1))])
        made = []
        for a, b in zip(rows, rows[1:]):
            for k in range(5):
                j = (k + 1) % 5
                made.append(face(bm, (a[k], a[j], b[j], b[k]), cell="leather.l" if k == 0 else "leather.m" if k == 1 else "leather.d"))
        bmesh.ops.recalc_face_normals(bm, faces=made)
    a, b = [surface_out(tree, V(*p))[0] for p in ((0.16, -0.6, 1.92), (-0.08, -0.6, 1.72))]
    along = (a - b).normalized()
    out = (V(0, -1, 0) - along * V(0, -1, 0).dot(along)).normalized()
    turn = Matrix.Translation((a + b) / 2 + out * 0.065) @ Matrix((along, -out, along.cross(-out))).transposed().to_4x4()
    for x, z, w, h in ((0, 0.085, 0.22, 0.045), (0, -0.085, 0.22, 0.045), (0.09, 0, 0.045, 0.2), (-0.09, 0, 0.045, 0.2)):
        tmp = kit.new_bmesh()
        kit.add_box(tmp, (w, 0.05, h), (x, 0, z), cell="gold.m" if w > h else "gold.d", base=False)
        merge(bm, place(tmp, turn))


def plume(bm, base, out, sweep, length, width, tip=0.35, thick=0.3, fin=False):
    """一大撮豎起來的毛：根部埋進身體，先往外（out）再順著毛流（sweep）彎過去收尖；身體是毛色、只有尾段是暗色。
    fin：扁的那一面朝左右（背脊），從側面看是一片片往後倒的鬣毛。"""
    base, o, w = V(*base), V(*out).normalized(), V(*sweep).normalized()
    pts = [base - o * min(0.13, length * 0.3), base + (o * 0.7 + w * 0.3) * length * 0.4,
           base + (o * 0.42 + w * 0.58) * length * 0.74, base + (o * 0.28 + w * 0.72) * length * 1.05]
    up = V(1, 0, 0) if fin else o - w * o.dot(w)
    up = up.normalized() if up.length > 0.05 else V(0, 0, 1)
    side = (pts[3] - pts[0]).cross(up).normalized()
    rings = [[bm.verts.new(p + d * width * k) for d in (side * 0.5, up * thick, side * -0.5, up * thick * -0.5)] for p, k in zip(pts, (0.82, 1.0, 1 - tip))]
    end, made = bm.verts.new(pts[3]), []
    for a, b in zip(rings, rings[1:]):
        made += [(bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k])), FUR) for k in range(4)]
    made += [(bm.faces.new((rings[2][k], rings[2][(k + 1) % 4], end)), DARK) for k in range(4)]
    bmesh.ops.recalc_face_normals(bm, faces=[f for f, _ in made])
    layer = kit._layer(bm)
    for f, group in made:
        f.normal_update()
        f[layer] = kit.cell_index(soft(group, f.normal, 0.7, -0.6))


def build_bristles(tree):
    """第二階段炸起來的毛：照毛流排好的大毛撮（背脊鬣毛、臉後面兩圈鬃毛、右肩披毛、手肘與腳跟各一撮），胸口正面不長。
    左右對稱、大小順著一排遞減，相鄰的毛尖朝同一邊，剪影才是一條乾淨的邊。每塊跟著一個關節，Unity 端從關節縮放長出來（0 時整個縮在身體裡）。
    tree 是軀幹的表面（build_torso 回傳的那一個）。"""
    chest = kit.new_bmesh()
    for z, length, width in ((2.24, 0.52, 0.29), (2.00, 0.48, 0.28), (1.77, 0.42, 0.26), (1.56, 0.34, 0.24)):        # 背脊；皮帶從中間斜過去，毛撮長在它上面
        plume(chest, tree.ray_cast(V(0, 3, z), V(0, -1, 0))[0], (0, 1, 0.25), (0, 0.6, 1), length, width, tip=0.45, thick=0.45, fin=True)
    head = kit.new_bmesh()
    for y, z, length, width in ((-0.10, 2.99, 0.30, 0.30), (0.10, 2.94, 0.42, 0.38)):       # 頭頂，比耳朵矮
        plume(head, (0, y, z), (0, 0.45, 1), (0, 1, 0.55), length, width, thick=0.22, fin=True)
    # 鬃毛：（離正上方幾度, 長度）；前圈避開耳朵，後圈補在前圈的空隙、往後倒得多
    for y, z, rx, rz, back, width, row in ((0.04, 2.66, 0.38, 0.32, 0.5, 0.36, ((52, 0.50), (80, 0.52), (108, 0.46))),
                                           (0.22, 2.62, 0.30, 0.26, 0.85, 0.40, ((0, 0.62), (30, 0.60), (62, 0.58), (94, 0.52)))):
        for off, length in row:
            for s in (1, -1) if off else (1,):
                c, h = math.sin(math.radians(off)) * s, math.cos(math.radians(off))
                plume(head, (c * rx, y, z + h * rz), (c, back * 0.4, h), (c * 0.75, back, h * 0.6 + 0.35), length, width)
    arms, legs = {}, {}
    for s, side in ((1, "L"), (-1, "R")):
        arms[side], legs[side] = kit.new_bmesh(), kit.new_bmesh()
        rows = [(-0.62, 0, 0.15, 0.30, 0.26, 1.6)]                  # 手肘：往上順
        if s < 0:                                                   # 右肩的披毛（左肩是肩甲）
            rows += [(0.08, turn, 0.25, length, width, 0.1) for turn, length, width in ((-56, 0.28, 0.36), (0, 0.34, 0.42), (56, 0.28, 0.36))]
        for dz, turn, r, length, width, lift in rows:
            d = V(math.sin(math.radians(turn)), -math.cos(math.radians(turn)), 0)
            plume(arms[side], V(SHOULDER.x * s, SHOULDER.y, SHOULDER.z + dz) + d * r, d, d + V(0, 0, lift), length, width)
        plume(legs[side], V(HIP.x * s, HIP.y + 0.14, HIP.z - 0.72), (0, 1, 0.1), (0, 0.8, 0.8), 0.28, 0.22)
    return chest, head, arms, legs


# ---------------------------------------------------------------- 腰布

def build_belt(tree):
    """腰上的紅布：兩圈布帶、右前方打結。"""
    bm = kit.new_bmesh()
    n = 18
    for z, h, tilt, lift, cells in ((WAIST + 0.07, 0.15, 0.05, 0.035, ("cloth_red.m", "cloth_red.l")), (WAIST - 0.06, 0.16, -0.06, 0.05, ("cloth_red.d", "cloth_red.m"))):
        loops = []
        for dz, extra in ((h / 2, -0.03), (h * 0.36, lift), (-h * 0.36, lift + 0.01), (-h / 2, -0.03)):
            pts = []
            for k in range(n):
                a = 2 * math.pi * k / n
                d = V(math.cos(a), math.sin(a), 0)
                zz = z + dz + d.x * tilt
                hit = tree.ray_cast(V(0, 0, zz) + d * 3, -d)[0]
                pts.append(bm.verts.new(hit + d * extra))
            loops.append(pts)
        for i, (a, b) in enumerate(zip(loops, loops[1:])):
            strip(bm, a, b, lambda f, i=i: "cloth_red.d" if i == 2 else cells[1] if i == 0 else cells[0], 1)
    knot = surface_out(tree, V(-0.32, -0.5, WAIST))[0] + V(-0.03, -0.09, 0)
    kit.add_icosphere(bm, 0.12, 1, tuple(knot), scale=(1.05, 0.8, 0.95), cell="cloth_red.l", jitter=0.1, rng=rng)
    for dx, dz, w, cell in ((-0.09, -0.46, 0.15, "cloth_red.m"), (0.05, -0.36, 0.13, "cloth_red.d")):
        ribbon(bm, [knot, knot + V(dx * 0.6, -0.05, dz * 0.45), knot + V(dx * 1.3, -0.02, dz)], w, 0.03, cell)
    return bm


def ribbon(bm, pts, width, thick, cell):
    """垂下來的一條布，尾端剪成燕尾。"""
    pts = [V(*p) for p in pts]
    rows = [[bm.verts.new(p + V(width / 2 * sx, thick / 2 * sy, 0)) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))] for p in pts]
    made = []
    for a, b in zip(rows, rows[1:]):
        made += [face(bm, (a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]), cell=cell) for k in range(4)]
    a = rows[-1]
    tips = [[bm.verts.new(pts[-1] + V(width / 2 * sx * 0.95, thick / 2 * sy, -width * 0.55)) for sy in (-1, 1)] for sx in (-1, 1)]
    mid = [bm.verts.new(pts[-1] + V(0, thick / 2 * sy, -0.01)) for sy in (-1, 1)]
    for k, (l, r) in enumerate(((0, 1), (3, 2))):
        made += [face(bm, (a[l], mid[k], tips[0][k]), cell=cell), face(bm, (mid[k], a[r], tips[1][k]), cell=cell), face(bm, (a[l], a[r], mid[k]), cell=cell)]
    made.append(face(bm, rows[0], cell=cell))
    bmesh.ops.recalc_face_normals(bm, faces=made)


def build_panel(tree, side):
    """前後垂下來的腰布：上寬下窄、下緣破成鋸齒；後面那片分成兩條，讓尾巴從中間出來。軸心在布的上緣，Unity 端跟著大腿往前後掀。"""
    bm = kit.new_bmesh()
    y0 = (surface_out(tree, V(0, side, WAIST - 0.05))[0]).y + 0.075 * side
    if side < 0:
        cloth(bm, [-0.27, -0.14, 0.0, 0.13, 0.27], (0.0, 0.12, 0.02, 0.16, -0.05), side, y0, 5)
        merge(bm, fishbone(V(0.03, y0 - 0.135, WAIST - 0.13)))
    else:
        cloth(bm, [-0.40, -0.28, -0.15], (0.10, -0.03, 0.12), side, y0, 9)
        cloth(bm, [0.15, 0.28, 0.40], (0.04, 0.14, 0.0), side, y0, 11)
    return bm, V(0, y0, WAIST - 0.04)


def fishbone(at):
    """魚骨頭掛飾：掛在前面的腰布上，跟著布一起擺（掛在腰上會被大腿穿過去）。"""
    bone = kit.new_bmesh()
    kit.add_box(bone, (0.03, 0.03, 0.34), (0, 0, -0.2), cell="paper.m", base=False)
    for i, w in enumerate((0.15, 0.17, 0.13)):
        kit.add_box(bone, (w, 0.028, 0.032), (0, 0, -0.13 - 0.072 * i), cell="paper.l", base=False)
    solid(bone, [(-0.075, -0.40), (0, -0.325), (0.075, -0.40), (0, -0.375)], -0.016, 0.016, "paper.m")
    solid(bone, [(0, 0.05), (0.075, -0.02), (0.045, -0.085), (-0.045, -0.085), (-0.075, -0.02)], -0.028, 0.028, "paper.l", "paper.d")
    return place(bone, Matrix.Translation(at) @ Matrix.Rotation(math.radians(-9), 4, "Y"))


def cloth(bm, xs, torn, side, y0, seed):
    r = random.Random(seed)
    cols = len(xs)
    grid, back = [], []
    for i, (z, w, out) in enumerate(((0.02, 1.0, 0.0), (-0.2, 1.05, 0.07), (-0.42, 0.98, 0.08), (-0.62, 0.9, 0.05))):
        row = []
        for k, x in enumerate(xs):
            fold = (0.03 if k % 2 else -0.012) * (i / 3)
            y = y0 + side * (out + fold - max(0, abs(x) - 0.05) * (0.18 if side < 0 else 0.3))
            row.append(V(x * w + r.uniform(-0.01, 0.01), y, WAIST - 0.06 + z - (torn[k] if i == 3 else 0)))
        grid.append([bm.verts.new(p) for p in row])
        back.append([bm.verts.new(p - V(0, 0.03 * side, 0)) for p in row])
    made = []
    for i in range(3):
        for k in range(cols - 1):
            cell = "cloth_red.l" if k == 1 else "cloth_red.d" if k == 2 else "cloth_red.m"
            made.append(face(bm, (grid[i][k], grid[i][k + 1], grid[i + 1][k + 1], grid[i + 1][k]), cell=cell))
            made.append(face(bm, (back[i][k + 1], back[i][k], back[i + 1][k], back[i + 1][k + 1]), cell="cloth_red.d"))
    rim = [(i, 0) for i in range(4)] + [(3, k) for k in range(1, cols)] + [(i, cols - 1) for i in (2, 1, 0)] + [(0, k) for k in range(cols - 2, 0, -1)]
    for a, b in zip(rim, rim[1:] + rim[:1]):
        made.append(face(bm, (grid[a[0]][a[1]], back[a[0]][a[1]], back[b[0]][b[1]], grid[b[0]][b[1]]), cell="cloth_red.d"))
    bmesh.ops.recalc_face_normals(bm, faces=made)


# ---------------------------------------------------------------- 四肢

def build_arm(s):
    """上臂、前臂一整條（肩膀是包在軀幹裡的圓球），前臂纏繃帶。"""
    x, y, z = SHOULDER.x * s, SHOULDER.y, SHOULDER.z
    prof = [(0.2, 0.2, 0.2), (0.04, 0.29, 0.30), (-0.16, 0.285, 0.29), (-0.36, 0.25, 0.25), (-0.55, 0.205, 0.21), (-0.70, 0.185, 0.20), (-0.85, 0.20, 0.205),
            (-1.02, 0.22, 0.215), (-1.18, 0.195, 0.195), (-1.33, 0.16, 0.16)]
    stripes = {2: 0.0, 4: 0.0}
    bm = limb([((x, y, z + dz), rx, ry) for dz, rx, ry in prof], 9, lambda i, f: soft(DARK if i in stripes else FUR, f.normal, 0.7, -0.8), (x, y, z + 0.3), (x, y, z - 1.38))
    for dz, turn, length in ((-0.62, 14, 0.27), (-0.74, -12, 0.3), (-0.86, 8, 0.24)):       # 手肘的長毛
        a = math.radians(turn)
        lock(bm, (x + math.sin(a) * 0.15, y - math.cos(a) * 0.15, z + dz), (math.sin(a), -math.cos(a), 0.35), length, 0.17, FUR, bend=-0.02)
    for i, (dz, r0, r1, tilt) in enumerate(((-0.97, 0.236, 0.243, 0.16), (-1.075, 0.236, 0.222, -0.14), (-1.18, 0.222, 0.2, 0.15), (-1.275, 0.2, 0.185, -0.1))):
        bandage(bm, V(x, y, z + dz), r0, r1, 0.115, tilt * s, i)
    return bm


def bandage(bm, center, r0, r1, height, tilt, i):
    a = ring(bm, center + V(0, 0, height / 2), r0, r0, 9, 0.0, (tilt, 0.08))
    b = ring(bm, center - V(0, 0, height / 2), r1, r1, 9, 0.0, (tilt, 0.08))
    inner = [ring(bm, center + V(0, 0, height / 2 * k), r0 * 0.8, r0 * 0.8, 9, 0.0, (tilt, 0.08)) for k in (1, -1)]
    strip(bm, inner[0], a, lambda f: "paper.d", 1)
    strip(bm, a, b, lambda f: "paper.l" if (i + round(f.calc_center_median().x * 40)) % 3 else "paper.m", 1)
    strip(bm, b, inner[1], lambda f: "paper.d", 1)


def build_paw():
    """張開的爪子（本地：手腕在原點、手指朝 −Z、手背朝 −Y）：三根圓胖的手指、大拇指、彎爪。"""
    bm = organic([((0, 0, -0.06), (0.185, 0.155, 0.17), (0, 0, 0)), ((0, 0.01, -0.2), (0.2, 0.135, 0.12), (0, 0, 0)),
                  *(((x, 0.015, -0.3 + abs(x) * 0.25), (0.085, 0.095, 0.11), (0, 0, 0)) for x in (-0.135, 0, 0.135)),
                  ((0.0, 0.13, -0.13), (0.085, 0.085, 0.11), (0, 0, 0))], 0.022, 3, 190, True)
    layer = kit._layer(bm)
    for f in bm.faces:
        f.normal_update()
        c = f.calc_center_median()
        f[layer] = kit.cell_index(soft(WHITE if c.z < (-0.06 if f.normal.y > 0.3 else -0.2 - abs(c.x) * 0.2) else FUR, f.normal, 0.8, -0.7))
    for x in (-0.135, 0, 0.135):
        kit.add_tube(bm, [(x, -0.01, -0.37 + abs(x) * 0.25), (x, 0.01, -0.46 + abs(x) * 0.25), (x, 0.06, -0.53 + abs(x) * 0.25)], [0.036, 0.03, 0], sides=4, cell="paper.l")
    for x, z, r, y in ((0, -0.15, 0.085, 0.235), (-0.135, -0.27, 0.05, 0.125), (0, -0.31, 0.05, 0.13), (0.135, -0.27, 0.05, 0.125)):    # 肉球
        kit.add_tube(bm, [(x, 0.08, z), (x, y - 0.02, z), (x, y, z)], [r, r, r * 0.6], sides=6, cell="cat_nose.m")
    return bm


def build_fist():
    """握著刀柄的拳頭（本地：握點在原點、刀柄沿 Z、指節朝 −Y、手腕在 +Y）。"""
    bm = organic([((0, 0.07, 0), (0.165, 0.165, 0.165), (0, 0, 0)), ((0, 0.16, 0), (0.15, 0.12, 0.14), (0, 0, 0)),
                  *(((0, -0.085, dz), (0.155, 0.105, 0.066), (0, 0, 0)) for dz in (-0.115, 0.0, 0.115)),
                  ((0.05, -0.05, 0.17), (0.12, 0.12, 0.055), (0, 0, 0))], 0.02, 3, 180, False)
    layer = kit._layer(bm)
    for f in bm.faces:
        f.normal_update()
        c = f.calc_center_median()
        f[layer] = kit.cell_index(soft(WHITE if c.y < -0.015 else FUR, f.normal, 0.8, -0.7))
    for dz in (-0.115, 0.0, 0.115):
        claw(bm, (-0.12, -0.12, dz), (-0.8, 0.75, 0), 0.12, 0.028, "paper.l")
    return bm


def build_leg(s):
    x, y, z = HIP.x * s, HIP.y, HIP.z
    prof = [(0.16, 0.24, 0.27), (0.0, 0.325, 0.35), (-0.18, 0.325, 0.345), (-0.36, 0.27, 0.285), (-0.52, 0.215, 0.225), (-0.64, 0.195, 0.205), (-0.78, 0.195, 0.21),
            (-0.94, 0.165, 0.175), (-1.08, 0.15, 0.155), (-1.18, 0.165, 0.17)]
    bm = limb([((x, y, z + dz), rx, ry) for dz, rx, ry in prof], 9, lambda i, f: soft(DARK if i in (2, 4) else FUR, f.normal, 0.7, -0.8), (x, y, z + 0.26), (x, y, z - 1.24))
    for dz, turn, length in ((-0.66, 16, 0.26), (-0.8, -14, 0.28), (-0.94, 6, 0.24)):       # 小腿後面的長毛
        a = math.radians(turn)
        lock(bm, (x + math.sin(a) * 0.15, y + math.cos(a) * 0.15, z + dz), (math.sin(a), math.cos(a), -0.45), length, 0.17, FUR, bend=0.05)
    if s < 0:
        for i, (dz, r0, r1, tilt) in enumerate(((-0.99, 0.2, 0.19, 0.12), (-1.09, 0.19, 0.19, -0.12))):
            bandage(bm, V(x, y, z + dz), r0, r1, 0.11, tilt, i)
    return bm


def build_foot():
    """大腳掌（本地：腳踝在原點、腳底在 −SOLE、腳尖朝 −Y）。"""
    bm = organic([((0, 0.04, -0.01), (0.175, 0.19, 0.125), (0, 0, 0)), ((0, -0.13, -0.035), (0.185, 0.21, 0.1), (0, 0, 0)),
                  *(((x, -0.33 + abs(x) * 0.35, -0.045), (0.08, 0.115, 0.085), (0, 0, 0)) for x in (-0.13, 0, 0.13))], 0.022, 3, 170, True)
    layer = kit._layer(bm)
    for v in bm.verts:
        v.co.z = max(v.co.z, -SOLE + 0.004)
    for f in bm.faces:
        f.normal_update()
        f[layer] = kit.cell_index(soft(WHITE if f.calc_center_median().y < -0.2 else FUR, f.normal, 0.8, -0.7))
    for x in (-0.13, 0, 0.13):
        claw(bm, (x, -0.42 + abs(x) * 0.35, -0.065), (0, -1, -0.25), 0.095, 0.03, "paper.l")
    return bm


def build_tail():
    """又粗又長的尾巴（往 +Y 伸直）：暗色環紋、白尾尖。每節三圈，Unity 端的炸毛照圈的奇偶撐開。"""
    bm = kit.new_bmesh()
    length = TAIL_SEGMENT * TAIL_COUNT
    count = TAIL_COUNT * 3 + 1
    sides = 8
    loops = []
    for i in range(count):
        t = i / (count - 1)
        r = 0.13 + 0.085 * math.sin(math.pi * min(1, t * 1.15) ** 0.9) - 0.03 * max(0, t - 0.85) / 0.15
        pts = []
        for k in range(sides):
            a = 2 * math.pi * (k + 0.5 * (i % 2)) / sides
            pts.append(bm.verts.new(TAIL + V(math.cos(a) * r, length * t, math.sin(a) * r)))
        loops.append(pts)

    def cell(i):
        if i >= count - 5:
            return WHITE
        return DARK if i % 5 in (2, 3) else FUR
    fan(bm, loops[0], TAIL + V(0, -0.08, 0), lambda f: FUR + ".m")
    for i, (a, b) in enumerate(zip(loops, loops[1:])):
        strip(bm, a, b, lambda f, i=i: soft(cell(i), f.normal, 0.75, -0.8), 1 if i % 2 == 0 else -1)
    fan(bm, loops[-1], TAIL + V(0, length + 0.2, 0.02), lambda f: soft(WHITE, f.normal, 0.75, -0.8))
    return bm


# ---------------------------------------------------------------- 頭

HEAD = V(0, -0.12, 2.68)
# 白嘴套的邊界：鼻梁往外、繞過臉頰、收到下巴
MUZZLE = [(0, 7), (7, 5), (15, 0), (23, -8), (28, -19), (27, -32), (20, -46), (10, -56)]
EYE_SHAPE = [(-0.094, -0.036), (-0.03, 0.012), (0.045, 0.046), (0.104, 0.05), (0.098, 0.004), (0.045, -0.034), (-0.03, -0.046)]


def build_head():
    blobs = [((0, -0.08, 2.72), (0.47, 0.42, 0.37), (0, 0, 0)), ((0, 0.02, 2.5), (0.36, 0.34, 0.24), (0, 0, 0)), ((0, -0.42, 2.86), (0.33, 0.12, 0.10), (0, 0, 0)),
             ((0, -0.46, 2.66), (0.13, 0.15, 0.15), (0, 0, 0)), ((0, -0.52, 2.55), (0.19, 0.15, 0.115), (0, 0, 0))]
    for s in (1, -1):
        blobs += [((0.29 * s, -0.25, 2.57), (0.235, 0.21, 0.20), (0, 0, 0)), ((0.095 * s, -0.575, 2.555), (0.115, 0.105, 0.095), (0, 0, 0))]

    def pick(u, v, n):
        u = abs(u)
        if u < 28 and -56 < v < 7:
            for p, q in zip(MUZZLE, MUZZLE[1:]):
                if min(p[1], q[1]) <= v <= max(p[1], q[1]) and u < p[0] + (q[0] - p[0]) * (v - p[1]) / (q[1] - p[1]):
                    return soft(WHITE, n, 0.7, -0.6)
        return soft(FUR, n, 0.68, -0.55)
    return skin(blobs, HEAD, [(0, 1), (12, 6), (24, 12), (37, 16), (51, 18), (66, 20), (84, 20), (104, 18), (126, 14), (148, 9), (166, 5)], MUZZLE, pick, 5.5, rear=FUR + ".m")


def build_face(tree):
    """鼻子、嘴線、獠牙、鬍鬚、額頭的紋、眉毛、刀疤（全部跟著頭）。"""
    bm = kit.new_bmesh()
    tip = on_face(tree, 0, 2.625, 0.0)
    nose = [tip + V(*p) for p in ((-0.075, 0.005, 0.035), (0.075, 0.005, 0.035), (0, -0.045, 0.015), (0, 0.0, -0.05), (0, 0.06, 0.05))]
    v = [bm.verts.new(p) for p in nose]
    made = [face(bm, (v[0], v[2], v[1]), cell="cat_nose.l"), face(bm, (v[0], v[3], v[2]), cell="cat_nose.m"), face(bm, (v[2], v[3], v[1]), cell="cat_nose.d"),
            face(bm, (v[0], v[1], v[4]), cell="cat_nose.m"), face(bm, (v[0], v[4], v[3]), cell="cat_nose.d"), face(bm, (v[1], v[3], v[4]), cell="cat_nose.d")]
    bmesh.ops.recalc_face_normals(bm, faces=made)
    def line(pts, radii):
        kit.add_tube(bm, [on_face(tree, x, z, 0.004) for x, z in pts], radii, sides=4, cell="dark.m")
    line([(0, 2.585), (0, 2.525)], [0.011, 0.011])
    for s in (1, -1):
        line([(0, 2.528), (0.05 * s, 2.498), (0.115 * s, 2.49), (0.18 * s, 2.52), (0.225 * s, 2.50)], [0.012, 0.013, 0.013, 0.011, 0.006])     # 嘴角往下撇
        f = on_face(tree, 0.112 * s, 2.51, 0.0)         # 獠牙從上唇底下露出來
        kit.add_tube(bm, [f + V(0, 0.045, 0.03), f + V(0.004 * s, 0.012, -0.045), f + V(0.0, 0.035, -0.145)], [0.03, 0.027, 0], sides=5, cell="paper.l")
        # 粗眉骨：內側低、外側高，壓在眼睛上（生氣）
        pts = [on_face(tree, x * s, z, l) for x, z, l in ((0.05, 2.705, 0.025), (0.13, 2.775, 0.05), (0.245, 2.85, 0.035), (0.35, 2.915, -0.03))]
        tuft(bm, pts, (0.05, 0.105, 0.105, 0), 0.055, DARK, up=V(0, -1, 0.35), mix=(0.3, 0.6, 0.1))
        # 額頭的虎斑
        stripe(bm, tree, [(0.07 * s, 2.86), (0.095 * s, 2.94), (0.135 * s, 3.0)], 0.06, -1)
        stripe(bm, tree, [(0.19 * s, 2.93), (0.25 * s, 2.975)], 0.045, -1, steps=3)
        # 臉頰往外炸的鬢毛與兩道暗紋
        for z, y, d, length, w, g in ((2.68, -0.16, (1, 0.12, 0.12), 0.34, 0.2, FUR), (2.555, -0.2, (1, 0.05, -0.3), 0.4, 0.23, DARK), (2.44, -0.2, (0.8, -0.02, -0.75), 0.36, 0.22, FUR)):
            lock(bm, (0.38 * s, y, z), (d[0] * s, d[1], d[2]), length, w, g, up=(0, -1, 0.2), bend=0.05)
        for z0, z1 in ((2.61, 2.645), (2.555, 2.56), (2.50, 2.475)):        # 鬍鬚
            root = on_face(tree, 0.16 * s, z0, 0.0)
            kit.add_tube(bm, [root, root + V(0.2 * s, -0.05, (z1 - z0) * 1.2 + 0.015), root + V(0.44 * s, 0.05, (z1 - z0) * 3)], [0.011, 0.009, 0], sides=3, cell="beard.l")
    stripe(bm, tree, [(0, 2.87), (0, 3.02)], 0.065, -1)
    # 右眼的刀疤：眼睛上下各一段（貓的右邊是 −X）
    for quad in ([(-0.12, 2.98), (-0.15, 2.985), (-0.205, 2.83), (-0.17, 2.82)], [(-0.225, 2.675), (-0.262, 2.68), (-0.315, 2.50), (-0.285, 2.515)]):
        merge(bm, patch(tree, quad, 0.05 if quad[0][1] > 2.9 else 0.012, "blush.d", 0.06))
    # 嘴巴裡面：下巴張開才看得到的深色楔形
    kit.add_box(bm, (0.26, 0.26, 0.05), (0, -0.43, 2.488), cell="robe_red.d", base=False)
    return bm


def build_eyes(tree):
    """生氣的切面眼睛：黑框（在 Head）、琥珀色眼睛（獨立材質，紅眼閃用）、平常的深色瞳孔、第二階段的細瞳、閉眼時蓋上去的眼皮。"""
    rims, eyes, wide, slits, lids = kit.new_bmesh(), {}, {}, {}, {}
    for s, side in ((1, "L"), (-1, "R")):
        k = 1.0 if s > 0 else 0.82          # 有刀疤的右眼瞇一點
        at = lambda shape, scale=1.0, dx=0.0, dz=0.0: [((EYE.x + dx + x * scale) * s, EYE.z + dz + z * scale * k) for x, z in shape]  # noqa: E731
        merge(rims, patch(tree, at(EYE_SHAPE, 1.2, 0.0, -0.002), 0.006, "dark.d", 0.03))
        eyes[side] = patch(tree, at(EYE_SHAPE, 0.94), 0.012, "eye_glow.m", 0.02)
        wide[side] = patch(tree, at([(-0.03, 0.0), (-0.012, 0.028), (0.018, 0.034), (0.034, 0.005), (0.02, -0.032), (-0.012, -0.036)], 1.0, 0.012), 0.019, "dark.d", 0.02)
        slits[side] = patch(tree, at([(-0.009, 0.0), (0, 0.042), (0.009, 0.0), (0, -0.044)], 1.0, 0.012), 0.021, "dark.d", 0.02)
        lids[side] = patch(tree, at(EYE_SHAPE, 1.06), 0.03, FUR + ".m", 0.02)
        merge(lids[side], patch(tree, at([(-0.1, -0.04), (-0.03, -0.016), (0.05, 0.0), (0.112, 0.03), (0.052, -0.022), (-0.03, -0.04)]), 0.04, "dark.d", 0.02))
    return rims, eyes, wide, slits, lids


def build_jaw():
    """下巴（張嘴時往下轉）：白下巴、下排小牙、舌頭。"""
    bm = organic([((0, -0.465, 2.445), (0.165, 0.175, 0.07), (0, 0, 0)), ((0, -0.32, 2.43), (0.18, 0.14, 0.08), (0, 0, 0))], 0.02, 3, 110, True)
    layer = kit._layer(bm)
    for v in bm.verts:
        v.co.z = min(v.co.z, 2.492)
    for f in bm.faces:
        f.normal_update()
        f[layer] = kit.cell_index("robe_red.d" if f.normal.z > 0.9 else soft(WHITE, f.normal, 0.7, -0.6))
    kit.add_box(bm, (0.13, 0.22, 0.025), (0, -0.44, 2.498), (3, 0, 0), cell="tongue.m", base=False)
    for x, h in ((0.1, 0.07), (0.05, 0.04), (0.0, 0.035), (-0.05, 0.04), (-0.1, 0.07)):
        kit.add_tube(bm, [(x, -0.565 + abs(x) * 0.45, 2.48), (x, -0.572 + abs(x) * 0.45, 2.49 + h)], [0.022, 0], sides=4, cell="paper.l")
    for x in (-0.05, 0.05):
        lock(bm, (x, -0.52, 2.40), (x, -0.35, -1), 0.17, 0.12, WHITE, up=(0, -1, 0), bend=-0.05)
    return bm


def build_ear(s):
    """大三角耳：正面往內凹、粉紅內耳；左耳外緣缺一角。"""
    outline = [(0.10, 3.0), (0.20, 3.24), (0.34, 3.47), (0.395, 3.2), (0.44, 2.88), (0.28, 2.9)]
    if s > 0:
        outline = [(0.10, 3.0), (0.20, 3.24), (0.34, 3.47), (0.362, 3.355), (0.30, 3.27), (0.378, 3.265), (0.37, 3.15), (0.415, 3.05), (0.44, 2.88), (0.28, 2.9)]
    c = V(0.30, 0, 3.08)
    lean = lambda z: -0.13 + (z - 2.9) * 0.16  # noqa: E731
    bm = kit.new_bmesh()
    n = len(outline)
    rim = [bm.verts.new((x * s, lean(z), z)) for x, z in outline]
    inner = [bm.verts.new(((c.x + (x - c.x) * 0.66) * s, lean(z) + 0.045, c.z + (z - c.z) * 0.66)) for x, z in outline]
    core = bm.verts.new((c.x * s, lean(c.z) + 0.075, c.z))
    back = bm.verts.new((c.x * s, lean(c.z) + 0.2, c.z - 0.02))
    made = []
    for i in range(n):
        j = (i + 1) % n
        made.append(face(bm, (rim[i], rim[j], inner[j], inner[i]), cell=FUR + (".l" if i < 2 else ".m")))
        made.append(face(bm, (inner[i], inner[j], core), cell="cat_ear_inner.m" if i % 2 else "cat_ear_inner.d"))
        made.append(face(bm, (rim[j], rim[i], back), cell=DARK + (".m" if i % 2 else ".l")))
    for f in made:              # 正面朝前、背面朝後（內凹的形狀，自動算的法線會反）
        if (f.normal.y > 0) != (back in f.verts):
            f.normal_flip()
    lock(bm, (0.17 * s, -0.12, 2.97), (0.35 * s, -0.15, 1), 0.2, 0.11, WHITE, up=(0, -1, 0))
    return bm


# ---------------------------------------------------------------- 肩甲

def build_pauldron():
    """左肩三片厚鐵甲：由上往外一片疊一片，邊緣亮、釘黃銅鉚釘，上片有三道刀痕。"""
    bm = kit.new_bmesh()
    p = SHOULDER + V(0.02, 0, 0.0)

    def point(r, th, ph):
        t, f = math.radians(th), math.radians(ph)
        return p + V(math.sin(t) * math.cos(f) * r, math.sin(f) * r * 0.98, math.cos(t) * math.cos(f) * r)
    for i, (r, a0, a1, wide) in enumerate(((0.375, 64, 112, 54), (0.425, 34, 86, 60), (0.475, -34, 54, 66))):
        rows, cols = 4 if i == 2 else 3, 7
        ths = [a0 + (a1 - a0) * k / rows for k in range(rows + 1)]
        phs = [-wide + 2 * wide * k / (cols - 1) for k in range(cols)]
        top = [[bm.verts.new(point(r + (0.025 if k == rows else 0), th + (4 if k == rows and m % 2 else 0), ph * (1 - 0.1 * k / rows))) for m, ph in enumerate(phs)] for k, th in enumerate(ths)]
        low = [[bm.verts.new(point(r - 0.05, th, ph * (1 - 0.1 * k / rows))) for ph in phs] for k, th in enumerate(ths)]
        made = []
        for k in range(rows):
            for m in range(cols - 1):
                cell = "steel.d" if k == rows - 1 else ("iron.l" if (k + m) % 3 == 0 else "iron.m")
                made.append(face(bm, (top[k][m], top[k + 1][m], top[k + 1][m + 1], top[k][m + 1]), cell=cell))
                made.append(face(bm, (low[k][m], low[k][m + 1], low[k + 1][m + 1], low[k + 1][m]), cell="iron.d"))
        edge = [(0, m) for m in range(cols)] + [(k, cols - 1) for k in range(1, rows + 1)] + [(rows, m) for m in range(cols - 2, -1, -1)] + [(k, 0) for k in range(rows - 1, 0, -1)]
        for a, b in zip(edge, edge[1:] + edge[:1]):
            made.append(face(bm, (top[a[0]][a[1]], top[b[0]][b[1]], low[b[0]][b[1]], low[a[0]][a[1]]), cell="steel.m" if a[0] == rows and b[0] == rows else "iron.d"))
        bmesh.ops.recalc_face_normals(bm, faces=made)
        for ph in (-38, 0, 38):
            at = (a1 - (a1 - a0) / rows * 1.4, ph * wide / 60)
            kit.add_tube(bm, [point(r - 0.02, *at), point(r + 0.02, *at), point(r + 0.045, *at)], [0.042, 0.04, 0.018], sides=6, cell="gold.m")
    # 刀痕：上片斜斜三道
    for k in (-1, 0, 1):
        kit.add_tube(bm, [point(0.472, -6 + 8 * i + 4 * k, -30 + 4 * i + 14 * k) for i in range(5)], [0.0, 0.01, 0.013, 0.01, 0.0], sides=4, cell="steel.l")
    return bm


# ---------------------------------------------------------------- 重刃刀（本地：握點在原點、刀尖 +Z、刃口 −Y）

# 刃口：從護手到刀尖的 (z, 刃口離中線多遠)；凹進去的是缺口
EDGE = [(0.14, 0.24), (0.30, 0.32), (0.58, 0.345), (0.67, 0.21), (0.73, 0.29), (0.79, 0.35), (1.08, 0.365), (1.14, 0.27), (1.23, 0.372), (1.50, 0.385), (1.60, 0.19), (1.65, 0.28),
        (1.75, 0.395), (2.00, 0.405), (2.05, 0.30), (2.14, 0.41), (2.36, 0.395), (2.58, 0.24)]
TIP = (2.80, -0.10)
SPINE = 0.25                # 刀背離中線多遠


def build_sword():
    """第一階段的刀：柄與護手（兩個階段共用）、鐵刀身（刀背、銘文、刃）、炸開前亮起的裂紋。"""
    handle, back = kit.new_bmesh(), kit.new_bmesh()
    kit.add_tube(handle, [(0, 0, 0.1), (0, 0, -0.56)], [0.056, 0.05], sides=7, cell="leather.d")
    for i in range(6):          # 纏布：一圈圈斜的布帶
        z = 0.04 - i * 0.105
        a, b = ring(handle, V(0, 0, z + 0.036), 0.07, 0.07, 7, 0, (0.35, 0.1)), ring(handle, V(0, 0, z - 0.036), 0.07, 0.07, 7, 0, (0.35, 0.1))
        a2, b2 = ring(handle, V(0, 0, z + 0.036), 0.05, 0.05, 7, 0, (0.35, 0.1)), ring(handle, V(0, 0, z - 0.036), 0.05, 0.05, 7, 0, (0.35, 0.1))
        strip(handle, a2, a, lambda f: "paper.d", 1)
        strip(handle, a, b, lambda f, i=i: "cloth_red.m" if i in (0, 5) else "paper.m" if i % 2 else "paper.l", 1)
        strip(handle, b, b2, lambda f: "paper.d", 1)
    kit.add_prism(handle, 7, 0.085, 0.1, (0, 0, -0.65), radius_top=0.075, cell="iron.m")
    # 護手：厚鐵塊，兩端翹起
    solid_guard = [(-0.36, 0.05), (-0.30, 0.17), (-0.12, 0.12), (0.12, 0.12), (0.26, 0.18), (0.34, 0.06), (0.14, 0.02), (-0.14, 0.02)]
    g = kit.new_bmesh()
    solid(g, solid_guard, -0.1, 0.1, "iron.m", "iron.l")
    merge(handle, place(g, Matrix.Rotation(math.radians(90), 4, "Z")))
    # 刀背：又厚又直的鐵脊，尾端斜削
    prof = [(0.1, SPINE), (2.38, SPINE + 0.02), (TIP[0], -TIP[1])]
    outer = [[back.verts.new((x, y, z)) for x, y in ((-0.075, sy - 0.02), (-0.075, sy + 0.07), (0.075, sy + 0.07), (0.075, sy - 0.02))] for z, sy in prof[:2]]
    made = []
    for k in range(4):
        j = (k + 1) % 4
        made.append(face(back, (outer[0][k], outer[0][j], outer[1][j], outer[1][k]), cell=("iron.m", "iron.l", "iron.m", "iron.d")[k]))
    tip = [back.verts.new((x, prof[2][1] + 0.0, prof[2][0])) for x in (-0.03, 0.03)]
    made += [face(back, (outer[1][0], outer[1][1], tip[0]), cell="iron.m"), face(back, (outer[1][1], outer[1][2], tip[1], tip[0]), cell="iron.l"),
             face(back, (outer[1][2], outer[1][3], tip[1]), cell="iron.m"), face(back, (outer[1][3], outer[1][0], tip[0], tip[1]), cell="iron.d"), face(back, outer[0], cell="iron.d")]
    bmesh.ops.recalc_face_normals(back, faces=made)

    blade = kit.new_bmesh()
    base = lambda z: 0.15 + 0.075 * min(1, z / 2.0)  # noqa: E731  刃面與刀身的交界（離中線）
    spine = lambda z: SPINE - max(0, z - 2.38) * 0.40  # noqa: E731
    left, right = [], []
    for sx, out in ((-1, left), (1, right)):
        for z, e in EDGE:
            m = min(base(z), e - 0.035)
            out.append([blade.verts.new((0.06 * sx, spine(z), z)), blade.verts.new((0.052 * sx, -m, z)), None])
    edge = [blade.verts.new((0, -e, z)) for z, e in EDGE]
    end = blade.verts.new((0, -TIP[1], TIP[0]))
    made = []
    for out in (left, right):
        for i in range(len(EDGE) - 1):
            a, b = out[i], out[i + 1]
            made += [face(blade, (a[0], b[0], b[1]), cell="steel.d" if i % 5 == 1 else "steel.m"), face(blade, (a[0], b[1], a[1]), cell="steel.d" if i % 7 == 4 else "steel.m"),
                     face(blade, (a[1], b[1], edge[i + 1], edge[i]), cell="steel.l")]
        a = out[-1]
        made += [face(blade, (a[0], end, a[1]), cell="steel.m"), face(blade, (a[1], end, edge[-1]), cell="steel.l")]
    for i in range(len(EDGE) - 1):
        made.append(face(blade, (left[i][0], left[i + 1][0], right[i + 1][0], right[i][0]), cell="steel.d"))
    made += [face(blade, (left[-1][0], end, right[-1][0]), cell="steel.d"), face(blade, (left[0][0], left[0][1], edge[0], right[0][1], right[0][0]), cell="steel.d")]
    bmesh.ops.recalc_face_normals(blade, faces=made)

    cracks = kit.new_bmesh()
    for sx in (1, -1):
        for path in ([(0.69, -0.20), (0.80, -0.10), (0.76, 0.0), (0.90, 0.10)], [(1.12, -0.24), (1.26, -0.12), (1.20, -0.02), (1.36, 0.08), (1.33, 0.17)], [(1.26, -0.12), (1.42, -0.17)],
                     [(1.60, -0.19), (1.70, -0.10), (1.66, 0.02), (1.84, 0.09), (1.82, 0.18)], [(1.70, -0.10), (1.88, -0.13)], [(2.07, -0.27), (2.18, -0.14), (2.14, -0.02), (2.32, 0.06)]):
            pts = [V(0.058 * sx, y, z) for z, y in path]
            w = [0.022] + [0.017] * (len(path) - 2) + [0.0]
            ribbon_flat(cracks, pts, w, sx)
        for k, ch in enumerate("墜月"):       # 刀身的銘文：平常刻在鐵上，炸開前跟裂紋一起發光
            m = Matrix(((0, 0, sx, 0.0615 * sx), (sx, 0, 0, 0.045), (0, 1, 0, 0.52 - 0.22 * k), (0, 0, 0, 1)))
            glyph(back, ch, 0.24, m, "storm_dark.d")
            glyph(cracks, ch, 0.24, Matrix.Translation(V(0.002 * sx, 0, 0)) @ m, "ember.m")
    return handle, back, blade, cracks


# 第二階段的血月刃（z, 刃口 y, 內緣 y）：兩頭收尖的月牙，刀尖往刀背那側勾
MOON = [(0.10, -0.16, 0.06), (0.30, -0.33, 0.05), (0.62, -0.47, 0.01), (0.98, -0.575, -0.05), (1.36, -0.63, -0.10), (1.74, -0.625, -0.115), (2.08, -0.555, -0.08), (2.40, -0.41, 0.02), (2.66, -0.20, 0.15),
        (2.86, 0.06, 0.285), (3.00, 0.38, 0.38)]
# 刃口往刀尖方向勾的爪刺：(在第幾段、往外多遠、往刀尖多遠)
BARBS = [(2, 0.17, 0.30), (4, 0.15, 0.30), (6, 0.13, 0.26)]
# 浮在刀背旁邊的碎鐵片：(中心 y, 中心 z, 轉角, 輪廓 (y, z))
SHARDS = [((0.25, 0.95), 11, [(-0.17, -0.16), (-0.02, -0.25), (0.12, -0.20), (0.11, 0.17), (0.0, 0.27), (-0.06, 0.08)]), ((0.19, 1.40), -13, [(-0.10, -0.15), (0.12, -0.19), (0.10, 0.09), (0.02, 0.20), (-0.17, 0.10)]),
          ((0.31, 1.68), 38, [(-0.05, -0.07), (0.06, -0.05), (0.02, 0.09)]), ((0.21, 1.93), 17, [(-0.16, -0.10), (0.03, -0.21), (0.11, -0.04), (0.06, 0.20), (-0.07, 0.10)]),
          ((0.40, 2.26), -26, [(-0.08, -0.13), (0.08, -0.10), (0.05, 0.13), (-0.03, 0.06)]), ((0.47, 2.58), 30, [(-0.04, -0.08), (0.05, -0.05), (0.02, 0.10)])]


def build_moon_blade():
    """第二階段：鐵殼炸開後露出來的一彎血月。暗色的刀身、整條發光的刃口與銘文，根部還咬著一截破掉的鐵殼。"""
    body, glow, heat, shards = kit.new_bmesh(), kit.new_bmesh(), kit.new_bmesh(), []
    ridge, bevel, hot = 0.30, 0.72, 0.87          # 暗色刀身、暗紅的熱區、最亮的刃口的交界
    rows = {1: [], -1: []}
    for z, e, i in MOON:
        thick = 0.066 * min(1.0, (i - e) / 0.4 + 0.12) if i > e else 0.0
        for sx in (1, -1):
            rows[sx].append([V(0.03 * sx * min(1, thick / 0.05), i, z), V(thick * sx, i + (e - i) * ridge, z), V(thick * 0.66 * sx, i + (e - i) * bevel, z), V(thick * 0.34 * sx, i + (e - i) * hot, z), V(0, e, z)])
    barb = {k: (out, up) for k, out, up in BARBS}

    def quad(bm, sx, pts, cell):
        pts = [p for k, p in enumerate(pts) if all((p - q).length > 1e-5 for q in pts[:k])]
        if len(pts) < 3:
            return
        f = face(bm, [bm.verts.new(p) for p in pts], cell=cell)
        f.normal_update()
        if f.normal.x * sx < 0:
            f.normal_flip()
    for sx in (1, -1):
        for k, (a, b) in enumerate(zip(rows[sx], rows[sx][1:])):
            quad(body, sx, [a[0], a[1], b[1], b[0]], "robe_red.d" if k % 3 == 1 else "storm_dark.d")
            quad(body, sx, [a[1], a[2], b[1]], "storm_dark.m" if k % 2 else "storm_dark.d")
            quad(body, sx, [a[2], b[2], b[1]], "storm_dark.d" if k % 3 else "storm_dark.m")
            quad(heat, sx, [a[2], a[3], b[3], b[2]], "ember.m")
            quad(glow, sx, [a[3], a[4], b[4], b[3]], "ember.m")
            if k in barb:           # 爪刺：這一段的刃口往外、往刀尖拉出一個勾
                out, up = barb[k]
                t = (b[4] - a[4]).normalized()
                hook = a[4].lerp(b[4], 0.45) + V(0, -t.z, t.y) * out + t * up
                quad(glow, sx, [a[3], hook, a[4].lerp(b[4], 0.85) + V(0.012 * sx, 0, 0)], "ember.m")
        # 內緣一條細的亮線、從根部往上爬的裂紋
        for a, b in zip(rows[sx][1:], rows[sx][2:]):
            w = V(0, -0.022, 0)
            lift = V(0.006 * sx, 0, 0)
            quad(heat, sx, [a[0] + lift, a[0] + w + lift, b[0] + w + lift, b[0] + lift], "ember.m")
        for path in ([(0.66, -0.06), (0.78, -0.16), (0.74, -0.24), (0.88, -0.33)], [(2.02, -0.16), (2.12, -0.24), (2.09, -0.31), (2.22, -0.36)], [(2.12, -0.24), (2.26, -0.20)]):
            ribbon_flat(heat, [V(0.071 * sx, y, z) for z, y in path], [0.02] + [0.016] * (len(path) - 2) + [0.0], sx)
        for k, ch in enumerate("墜月"):
            m = Matrix(((0, 0, sx, 0.0755 * sx), (sx, 0, 0, -0.285 + 0.012 * k), (0, 1, 0, 1.60 - 0.36 * k), (0, 0, 0, 1)))
            glyph(glow, ch, 0.31, m, "ember.m")
    # 內緣的厚度
    for a, b, c, d in zip(rows[1], rows[1][1:], rows[-1], rows[-1][1:]):
        pts = [p for k, p in enumerate((a[0], b[0], d[0], c[0])) if all((p - q).length > 1e-5 for q in (a[0], b[0], d[0], c[0])[:k])]
        if len(pts) > 2:
            f = face(body, [body.verts.new(p) for p in pts], cell="storm_dark.d")
            f.normal_update()
            if f.normal.y < 0:
                f.normal_flip()
    # 根部沒炸掉的鐵殼：一圈參差的破口，月牙從裡面長出來
    side_on = Matrix.Rotation(math.radians(90), 4, "Z")         # solid 的外框是 x–z 平面，轉成刀身的 y–z 平面
    stub = kit.new_bmesh()
    solid(stub, [(-0.25, 0.13), (0.29, 0.13), (0.32, 0.62), (0.21, 0.74), (0.15, 0.52), (0.06, 0.66), (-0.03, 0.44), (-0.14, 0.57), (-0.20, 0.36), (-0.31, 0.40)], -0.082, 0.082, "steel.m", "steel.d")
    merge(body, place(stub, side_on))
    for (cy, cz), turn, outline in SHARDS:
        bm = kit.new_bmesh()
        c, s = math.cos(math.radians(turn)), math.sin(math.radians(turn))
        solid(bm, [(y * c - z * s, y * s + z * c) for y, z in outline], -0.06, 0.06, "steel.m", "iron.l")
        shards.append((V(0, cy, cz), place(bm, side_on)))
    return body, glow, heat, shards


def ribbon_flat(bm, pts, widths, sx):
    """刀身上的一道裂紋：微微浮起的扁菱形線。"""
    rows = []
    for i, (p, w) in enumerate(zip(pts, widths)):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = V(0, -t.z, t.y)
        rows.append([bm.verts.new(p + n * w), bm.verts.new(p + V(0.008 * sx, 0, 0)), bm.verts.new(p - n * w)] if w > 0 else [bm.verts.new(p)])
    for a, b in zip(rows, rows[1:]):
        quads = [(a[0], a[1], b[0]), (a[1], a[2], b[0])] if len(b) == 1 else [(a[0], a[1], b[1], b[0]), (a[1], a[2], b[2], b[1])]
        for q in quads:
            f = face(bm, q, cell="ember.m")
            if f.normal.x * sx < 0:
                f.normal_flip()


def glyph(bm, ch, size, matrix, cell):
    loops = [[Vector(((x - 422.5) / 730, (y - 471.5) / 730)) * size for x, y in loop] for loop in GLYPHS[ch]]
    points, edges = [], []
    for loop in loops:
        edges += [(len(points) + k, len(points) + (k + 1) % len(loop)) for k in range(len(loop))]
        points += loop
    points, _, tris, *_ = delaunay_2d_cdt(points, edges, [], 0, 1e-5)

    def inside(p):
        hit = False
        for loop in loops:
            for a, b in zip(loop, loop[1:] + loop[:1]):
                if (a.y > p.y) != (b.y > p.y) and p.x < a.x + (b.x - a.x) * (p.y - a.y) / (b.y - a.y):
                    hit = not hit
        return hit
    want = (matrix.to_3x3() @ V(0, 0, 1)).normalized()
    for tri in tris:
        poly = [points[i] for i in tri]
        if inside(sum(poly, Vector((0, 0))) / 3):
            f = face(bm, [bm.verts.new(matrix @ V(p.x, p.y, 0)) for p in poly], cell=cell)
            if f.normal.dot(want) < 0:
                f.normal_flip()


def build_bell():
    """柄尾的鈴鐺（本地：繩子的上端在原點、往下垂）。"""
    bm = kit.new_bmesh()
    kit.add_tube(bm, [(0, 0, 0.03), (0, 0, -0.1)], [0.016, 0.016], sides=5, cell="cloth_red.m")
    kit.add_icosphere(bm, 0.115, 1, (0, 0, -0.19), scale=(1, 1, 0.95), cell="gold.m")
    layer = kit._layer(bm)
    for f in bm.faces:
        f.normal_update()
        if f.calc_center_median().z < -0.1:
            f[layer] = kit.cell_index("gold.l" if f.normal.z > 0.35 else "gold.d" if f.normal.z < -0.45 else "gold.m")
    kit.add_prism(bm, 8, 0.124, 0.028, (0, 0, -0.205), cell="bronze.m")
    kit.add_box(bm, (0.14, 0.035, 0.03), (0, 0, -0.297), cell="dark.d", base=False)
    for s, l in ((1, 0.3), (-1, 0.36)):
        ribbon(bm, [(0.02 * s, 0.01, -0.04), (0.09 * s, 0.03, -0.16), (0.12 * s, 0.03, -l)], 0.055, 0.016, "cloth_red.m" if s > 0 else "cloth_red.d")
    return bm


# ---------------------------------------------------------------- 組裝

SPECIAL = {}        # 獨立材質槽（Unity 有同名的材質）


# 沒有姿勢的手掌、腳掌、刀在 Unity 端由 Poser 擺；預覽時先放在看得到的地方
def build():
    kit.build_palette()
    for name, rgb in (("BerserkerCat_Eye", (1.0, 0.72, 0.18)), ("BerserkerCat_Pupil", (0.1, 0.06, 0.02)), ("BerserkerCat_Crack", (0.9, 0.16, 0.08))):
        SPECIAL[name] = kit.special_material(name, rgb)
    col = kit.begin(NAME)
    objs = {}

    def add(name, bm, origin=(0, 0, 0), material=None, at=None, recalc=True):
        obj = kit.make_object(name, bm, col, origin, recalc=recalc)
        kit.finalize(obj, material=SPECIAL.get(material), recalc=recalc)
        if at is not None:
            obj.location = V(*at)
        objs[name] = obj
        return obj

    torso, tree = build_torso()
    add("Torso", torso, HIPS)
    add("Belt", build_belt(tree), HIPS)
    for name, side in (("Cloth_F", -1), ("Cloth_B", 1)):
        bm, origin = build_panel(tree, side)
        add(name, bm, origin)
    add("Pauldron", build_pauldron(), SHOULDER)
    chest, mane, arms, legs = build_bristles(tree)
    add("Bristle_Chest", chest, CHEST)
    add("Bristle_Head", mane, NECK + V(0, 0, 0.25))
    for s, side in ((1, "L"), (-1, "R")):
        shoulder, hip = V(SHOULDER.x * s, SHOULDER.y, SHOULDER.z), V(HIP.x * s, HIP.y, HIP.z)
        add("Arm_" + side, build_arm(s), shoulder)
        add("Leg_" + side, build_leg(s), hip)
        add("Bristle_Arm_" + side, arms[side], shoulder)
        add("Bristle_Leg_" + side, legs[side], hip)
        add("Paw_" + side, build_paw(), at=shoulder - V(0, 0, WRIST))
        add("Fist_" + side, build_fist(), at=V(1.5 * s, 0, 0.9))
        add("Foot_" + side, build_foot(), at=hip - V(0, 0, ANKLE))
        add("Ear_" + side, build_ear(s), V(EAR.x * s, EAR.y, EAR.z), recalc=False)
    add("Tail", build_tail(), TAIL)
    head = build_head()
    face_tree = BVHTree.FromBMesh(head)
    rims, eyes, wide, slits, lids = build_eyes(face_tree)
    add("Head", merge(head, build_face(face_tree), rims), NECK)
    for side in ("L", "R"):
        s = 1 if side == "L" else -1
        at = on_face(face_tree, EYE.x * s, EYE.z, 0.0)
        add("Eye_" + side, eyes[side], at, "BerserkerCat_Eye")
        add("Pupil_" + side, wide[side], at)
        add("Slit_" + side, slits[side], at, "BerserkerCat_Pupil")
        add("Lid_" + side, lids[side], at)
    add("Jaw", build_jaw(), JAW)
    handle, back, blade, cracks = build_sword()
    moon, moon_glow, moon_heat, shards = build_moon_blade()
    grip = V(-1.5, 0, 0.9)
    add("Sword", handle, at=grip, recalc=False)
    add("Spine", back, at=grip, recalc=False)
    add("Blade", blade, at=grip)
    add("Moon", moon, at=grip, recalc=False)
    add("MoonGlow", moon_glow, at=grip, material="BerserkerCat_Crack", recalc=False)
    add("MoonHeat", moon_heat, at=grip, material="BerserkerCat_Crack", recalc=False)
    for i, (center, bm) in enumerate(shards):
        add(f"Shard_{i + 1}", bm, at=grip + center)
    add("Crack", cracks, at=grip, material="BerserkerCat_Crack", recalc=False)
    add("Bell", build_bell(), at=grip - V(0, 0, 0.64))

    everything = list(objs.values())
    report = kit.check(everything, budget=(4000, 12000))
    report["objects"] = {k: v["tris"] for k, v in report.get("objects", {}).items()}
    hidden = [o for n, o in objs.items() if n.startswith(("Bristle", "Slit", "Lid", "Crack", "Fist_L", "Moon", "Shard"))]
    report["sheet"] = kit.contact_sheet([o for o in everything if o not in hidden], NAME, size=1800)
    report["blend"] = kit.save_blend(NAME)
    if "--no-export" not in sys.argv:
        report["fbx"] = kit.export_fbx(everything, f"Char/{NAME}.fbx")
    return report


result = build()
if bpy.app.background:
    print("RESULT " + json.dumps(result, ensure_ascii=False, default=str)[:2200])
