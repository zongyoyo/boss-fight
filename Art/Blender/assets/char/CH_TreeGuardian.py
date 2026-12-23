"""
大樹守衛 CH_TreeGuardian（docs/Art/CHARACTER_INTERFACE.md 第 5 節；草圖 Art/草圖/大樹守衛/大樹守衛.png）。

披木甲的樹人：扭轉的樹根當下半身，角面木甲（胸甲、腰甲、肩甲、腿側甲、背甲）包住暗色樹芯，尖臉面具、鹿角狀樹枝與葉叢，藤蔓扭成的手臂。
一個 FBX 多個物件，GuardianBuilder 依名稱取網格掛到程式要的節點上（物件原點 = 節點的軸心）：
    Base（樹根、腿、腰甲，不動）、Torso（腰以上，繞 WAIST 前俯後仰與扭轉）、Shoulder_L／_R（肩甲，跟著手臂轉）、
    Head（面具，繞脖子點頭）、Antlers（樹枝，樹冠節點底下）、Antlers_Dead（二階段的枯枝角，平時關閉）、
    Arm_L／Arm_R、BackVine_L／BackVine_R（藤蔓，沿 −Y = Unity +Z 伸出，全長 REACH；GuardianBuilder 會蒙皮成一串骨頭）、
    Leaves_*（葉子：獨立純色材質 LeafGreen，二階段整組換紅；Leaves_Crown 掉光）、Crack_0..7、Crack_Antlers（符文：獨立材質 Crack）、Eye_L／Eye_R（Crack）。
_L／_R 是 Unity 裡的左右（−X／+X）；Blender 的 X 跟 Unity 相反。
正面樹根之間 1.4 m 高有樹洞（處決標記 GuardianBattleData.markerOffset 的位置）。
REST 要跟 GuardianBuilder 的節點位置、GuardianPoser 的靜止姿勢一致（這裡只用來組預覽圖）。
"""
import importlib
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

_LIB = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "lib")
if _LIB not in sys.path:
    sys.path.insert(0, _LIB)
import lowpoly_kit as kit  # noqa: E402

importlib.reload(kit)

NAME = "CH_TreeGuardian"
ARMOR = "guardian_bark"
WOOD = "bark"
DEAD = "dead_wood"
REACH = 5.5                       # 藤蔓全長（GuardianPoser.vineModelReach）
WAIST = Vector((0, 0.05, 4.95))   # 上半身的軸心
SHOULDER = Vector((1.75, 0, 6.75))  # 肩甲與手臂的軸心（x 分左右）
NECK = Vector((0, 0.05, 7.2))     # 頭的軸心
HEAD_PITCH = 14                   # 低頭看玩家（度）
CROWN = Vector((0, 0.05, 8.35))   # 樹冠的軸心（低頭前）
# 藤蔓的軸心與靜止姿勢（Unity 座標）：(位置, X 角, Y 角, Z 縮放)
REST = {
    "BackVine_L": ((-0.75, 5.7, -0.75), 62, -152, 0.62),
    "BackVine_R": ((0.75, 5.7, -0.75), 62, 152, 0.62),
    "Arm_L": ((-1.75, 6.75, 0.0), 74, -62, 1.0),
    "Arm_R": ((1.75, 6.75, 0.0), 74, 62, 1.0),
}
rng = random.Random(77)


def V(*a):
    return Vector(a)


def tier(normal, group):
    """依朝向分亮中暗，再混一點隨機，讓相鄰的切面不同色。"""
    if normal.z > 0.42:
        t = "l"
    elif normal.z < -0.3:
        t = "d"
    else:
        t = rng.choices("lmd", (0.24, 0.6, 0.16))[0]
    if group == DEAD:
        return kit.cell_index({"l": "dead_wood.m", "m": rng.choice(("bark_dark.m", "dead_wood.d")), "d": "dark.m"}[t])
    if group == WOOD:
        return kit.cell_index({"l": f"{ARMOR}.m", "m": rng.choice((f"{ARMOR}.d", "bark.m")), "d": "bark.d"}[t])
    return kit.cell_index(f"{group}.{t}")


def face(bm, verts, group=None, cell=None):
    f = bm.faces.new(verts)
    f.normal_update()
    f[kit._layer(bm)] = kit.cell_index(cell) if cell else tier(f.normal, group)
    return f


# ---------------------------------------------------------------- 木甲

def mirrored(half, tris):
    """x ≥ 0 的半邊頂點與三角形 → 左右對稱的整片（x = 0 的點共用）。"""
    verts = [V(*p) for p in half]
    index = {}
    for i, p in enumerate(half):
        if p[0] == 0:
            index[i] = i
        else:
            index[i] = len(verts)
            verts.append(V(-p[0], p[1], p[2]))
    return verts, list(tris) + [(index[c], index[b], index[a]) for a, b, c in tris]


def plate(bm, verts, tris, thickness, matrix=None, group=ARMOR, jitter=0.0, shrink=0.93):
    """正面是一組三角形（正面朝 −Y）的厚木片：背面往 +Y 推 thickness 並縮小一點，邊緣補側面。"""
    m = matrix or Matrix()
    pts = [p + V(rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1)) * jitter for p in verts]
    c = sum(pts, V(0, 0, 0)) / len(pts)
    front = [bm.verts.new(m @ p) for p in pts]
    back = [bm.verts.new(m @ (V(c.x + (p.x - c.x) * shrink, p.y + thickness, c.z + (p.z - c.z) * shrink))) for p in pts]
    edges = {}
    for a, b, d in tris:
        face(bm, (front[a], front[b], front[d]), group)
        face(bm, (back[d], back[b], back[a]), cell=f"{group}.d")
        for e in ((a, b), (b, d), (d, a)):
            edges[e] = edges.get(e, 0) + 1
    for (a, b) in edges:
        if (b, a) not in edges:
            face(bm, (front[b], front[a], back[a], back[b]), cell=f"{group}.d" if rng.random() < 0.6 else f"{group}.m")


SHIELD = ([(0, 0, 0.07), (0.4, 0.06, 0), (0.5, 0.1, -0.34), (0.31, 0.04, -0.7), (0, 0, -1), (0, -1, -0.28), (0.2, -0.62, -0.42), (0, -0.8, -0.66)],
          [(0, 5, 1), (1, 5, 6), (1, 6, 2), (2, 6, 3), (5, 7, 6), (6, 7, 3), (3, 7, 4)])


def shield(bm, w, h, bulge, location, yaw, tilt, roll=0, thickness=0.14, jitter=0.03):
    """通用的尖底木甲片：寬 w、高 h、中脊凸出 bulge；yaw 0 朝正面（−Y）、90 朝 +X；tilt 負值 = 下緣往外翹。"""
    half = [(x * w, y * bulge if y < 0 else y * w, z * h) for x, y, z in SHIELD[0]]
    verts, tris = mirrored(half, SHIELD[1])
    m = Matrix.Translation(V(*location)) @ Matrix.Rotation(math.radians(yaw), 4, "Z") @ \
        Matrix.Rotation(math.radians(tilt), 4, "X") @ Matrix.Rotation(math.radians(roll), 4, "Y")
    plate(bm, verts, tris, thickness, m, jitter=jitter)


def loft(bm, rings, sides, group, twist=0.0, jitter=0.0):
    """一圈圈橢圓（z, 半寬 x, 半深 y, 中心 y）接起來的樹芯。"""
    loops = []
    for i, (z, rx, ry, cy) in enumerate(rings):
        loop = []
        for k in range(sides):
            a = 2 * math.pi * k / sides + math.radians(twist) * i
            r = 1 + rng.uniform(-jitter, jitter)
            loop.append(bm.verts.new((math.cos(a) * rx * r, cy + math.sin(a) * ry * r, z)))
        loops.append(loop)
    for a, b in zip(loops, loops[1:]):
        for k in range(sides):
            j = (k + 1) % sides
            face(bm, (a[k], a[j], b[j]), group)
            face(bm, (a[k], b[j], b[k]), group)
    face(bm, list(reversed(loops[0])), group)
    face(bm, loops[-1], group)


def strand(bm, points, radii, sides=6, group=WOOD, jitter=0.1):
    """木質的管子，依朝向上色。"""
    before = set(bm.faces)
    kit.add_tube(bm, points, radii, sides=sides, cell="bark.m", jitter=jitter, rng=rng)
    layer = kit._layer(bm)
    for f in bm.faces:
        if f not in before:
            f.normal_update()
            f[layer] = tier(f.normal, group)


# ---------------------------------------------------------------- 葉子

def leaf(bm, base, direction, up, length, width):
    """一片尖葉（薄的實心，雙面都看得到）：中脊凸起，6 個三角形。"""
    d = direction.normalized()
    side = d.cross(up)
    if side.length < 1e-3:
        side = d.cross(V(1, 0, 0))
    side.normalize()
    n = side.cross(d).normalized()
    a = bm.verts.new(base)
    l = bm.verts.new(base + d * length * 0.36 + side * width * 0.5)
    r = bm.verts.new(base + d * length * 0.36 - side * width * 0.5)
    t = bm.verts.new(base + d * length - n * length * 0.08)
    c = bm.verts.new(base + d * length * 0.48 + n * width * 0.2)
    for tri in ((a, l, c), (l, t, c), (t, r, c), (r, a, c), (a, r, l), (l, r, t)):
        face(bm, tri, cell="guardian_leaf.m")


def cluster(bm, center, size, count, outward=V(0, 0, 1)):
    """枝頭的葉叢：葉子從中心往外放射，偏向 outward。"""
    for i in range(count):
        a = 2.399963 * i
        z = 1 - (i + 0.5) / count * 1.55
        flat = math.sqrt(max(0.0, 1 - z * z))
        d = (V(math.cos(a) * flat, math.sin(a) * flat, z) + outward * 0.35 + V(*(rng.uniform(-0.2, 0.2) for _ in range(3)))).normalized()
        length = size * rng.uniform(0.75, 1.1)
        leaf(bm, center + d * size * 0.12, d, V(0, 0, 1), length, length * 0.86)


def leaf_row(bm, z, rx, ry, cy, a0, a1, count, length, tilt):
    """繞身體一段弧、往下垂的一排葉子（像羽毛）。角度 0 = 正面（−Y），正值往 +X；tilt = 往外翹的角度。"""
    for i in range(count):
        a = math.radians(a0 + (a1 - a0) * (i + 0.5) / count + rng.uniform(-4, 4))
        out = V(math.sin(a), -math.cos(a), 0)
        base = V(math.sin(a) * rx, cy - math.cos(a) * ry, z + rng.uniform(-0.08, 0.08))
        t = math.radians(tilt + rng.uniform(-9, 9))
        d = V(0, 0, -1) * math.cos(t) + out * math.sin(t)
        n = length * rng.uniform(0.85, 1.15)
        leaf(bm, base, d, out, n, n * 0.66)


# ---------------------------------------------------------------- 身體

def build_body():
    """回傳 (下半身, 上半身, {1: +X 側肩甲, −1: −X 側肩甲})。"""
    bm, top, pads = kit.new_bmesh(), kit.new_bmesh(), {1: kit.new_bmesh(), -1: kit.new_bmesh()}
    # 樹芯：下半身到腰上面一點、上半身從腰下面一點開始，前俯後仰時接縫藏在腰甲裡
    loft(bm, [(-0.1, 1.0, 0.95, 0.05), (1.0, 0.9, 0.85, 0.05), (2.2, 0.82, 0.78, 0.05), (3.4, 1.0, 0.82, 0.05), (4.3, 1.02, 0.78, 0.05), (4.85, 0.74, 0.62, 0.05), (5.2, 0.5, 0.42, 0.05)],
         9, "bark_dark", twist=9, jitter=0.05)
    loft(top, [(4.6, 0.5, 0.42, 0.05), (4.95, 0.76, 0.64, 0.05), (5.6, 0.98, 0.72, 0.05), (6.4, 1.35, 0.82, 0.05), (6.95, 1.0, 0.66, 0.05), (7.25, 0.42, 0.42, 0.05), (7.6, 0.3, 0.32, 0.0)],
         9, "bark_dark", twist=9, jitter=0.05)
    # 肩關節：木頭球，手臂抬起來時肩甲底下不會空
    for s in (-1, 1):
        before = set(top.faces)
        kit.add_icosphere(top, 0.62, subdivisions=1, location=(SHOULDER.x * s * 0.94, 0.02, SHOULDER.z), cell="bark.m", jitter=0.05, rng=rng)
        for f in top.faces:
            if f not in before:
                f.normal_update()
                f[kit._layer(top)] = tier(f.normal, WOOD)

    # 樹根：從腰間往下扭轉、到地面攤開，末端分叉。正面 0 度留給樹洞
    # (落地的角度, 往上到腰扭轉多少)：正面兩條幾乎不扭，樹洞兩側才不會被擋住
    legs = [(41, 5), (68, 20), (96, 48), (126, 52), (156, 52), (188, 52), (222, 52), (256, 50), (288, 42), (319, -5)]
    for a, swirl in legs:
        spread = rng.uniform(2.5, 3.05)
        prof = [(3.75, 0.72, 0.17), (2.9, 0.86, 0.27), (2.0, 0.93, 0.34), (1.15, 1.08, 0.38), (0.55, 1.42, 0.36), (0.2, 1.95, 0.27), (0.02, spread - 0.25, 0.15), (-0.12, spread, 0.0)]
        pts, radii = [], []
        for k, (z, r, w) in enumerate(prof):
            t = k / (len(prof) - 1)
            ang = math.radians(a - swirl * (1 - t) ** 1.4 + rng.uniform(-3, 3))
            pts.append(V(math.sin(ang) * r, 0.05 - math.cos(ang) * r * 0.95, z + (rng.uniform(-0.22, 0.22) if 0 < k < 4 else 0)))
            radii.append(w * rng.uniform(0.92, 1.1))
        radii[-1] = 0.0
        strand(bm, pts, radii, 6)
        for s in (-1, 1):
            if rng.random() < 0.25:
                continue
            p = pts[4 if s < 0 else 5]
            ang = math.radians(a + s * rng.uniform(17, 26))
            q = rng.uniform(2.1, 2.6)
            end = V(math.sin(ang) * q, 0.05 - math.cos(ang) * q, -0.1)
            strand(bm, [p, p.lerp(end, 0.55) + V(0, 0, 0.12), end], [0.22, 0.15, 0.0], 5)
    # 樹洞正下方的短根
    strand(bm, [V(0.02, -0.72, 1.0), V(-0.05, -1.08, 0.62), V(0.06, -1.6, 0.24), V(-0.04, -2.1, 0.06), V(0.1, -2.6, -0.12)], [0.3, 0.34, 0.27, 0.17, 0.0], 6)
    # 樹根之間往上纏到腰的細藤
    for a, turn in ((70, 120), (205, -130), (310, 95)):
        pts = []
        for k in range(8):
            t = k / 7
            ang = math.radians(a + turn * t)
            r = 1.3 - 0.35 * t
            pts.append(V(math.sin(ang) * r, 0.05 - math.cos(ang) * r * 0.9, 0.5 + 3.5 * t))
        strand(bm, pts, [0.12, 0.13, 0.12, 0.12, 0.11, 0.1, 0.08, 0.0], 5)

    # 樹洞（處決標記 1.4 m）：一圈樹皮唇，裡面是暗的
    hollow = V(0, -1.16, 1.42)
    ring_out, ring_in = [], []
    for k in range(8):
        a = 2 * math.pi * k / 8
        ring_out.append(bm.verts.new(hollow + V(math.cos(a) * 0.4, 0.1, math.sin(a) * 0.62)))
        ring_in.append(bm.verts.new(hollow + V(math.cos(a) * 0.24, -0.08, math.sin(a) * 0.44)))
    deep = bm.verts.new(hollow + V(0, 0.18, 0))
    for k in range(8):
        j = (k + 1) % 8
        face(bm, (ring_out[k], ring_in[k], ring_in[j], ring_out[j]), WOOD)
        face(bm, (ring_in[k], deep, ring_in[j]), cell="dark.m")
    face(bm, ring_out, cell="bark.d")

    # 腿側甲、臀甲（先放下層，再疊上層）
    for s in (-1, 1):
        shield(bm, 1.25, 1.9, 0.3, (0.92 * s, 0.1, 4.35), 88 * s, -13)
        shield(bm, 1.15, 1.65, 0.26, (0.74 * s, -0.5, 4.5), 48 * s, -9, roll=-6 * s)
        shield(bm, 1.1, 1.75, 0.26, (0.68 * s, 0.68, 4.45), 140 * s, -11)
        # 腹部兩側的小甲片
        shield(top, 0.62, 0.75, 0.13, (0.46 * s, -0.5, 5.5), 26 * s, -4)
        shield(top, 0.6, 0.7, 0.13, (0.72 * s, -0.1, 5.55), 78 * s, -6)
    shield(bm, 1.2, 1.9, 0.28, (0, 0.85, 4.6), 180, -9)

    # 腰甲：盾形，尖角往下
    v, t = mirrored([(0, -0.92, 4.82), (0.62, -0.7, 5.22), (0.92, -0.66, 4.75), (0.84, -0.78, 3.95), (0.42, -0.98, 3.2), (0, -1.08, 2.62),
                     (0, -1.27, 4.3), (0.46, -1.1, 4.45), (0.44, -1.12, 3.8), (0, -1.22, 3.45)],
                    [(0, 7, 1), (1, 7, 2), (2, 7, 3), (7, 8, 3), (3, 8, 4), (0, 6, 7), (6, 8, 7), (6, 9, 8), (9, 4, 8), (9, 5, 4)])
    plate(bm, v, [(c, b, a) for a, b, c in t], 0.2)

    # 胸甲：心形，領口兩角往上翹、尖角往下
    v, t = mirrored([(0, -0.95, 6.62), (0.6, -0.66, 7.2), (1.28, -0.5, 6.95), (1.62, -0.36, 6.3), (1.3, -0.56, 5.72), (0.62, -0.9, 5.3), (0, -1.02, 4.92),
                     (0, -1.3, 6.1), (0.62, -1.2, 6.45), (0.74, -1.08, 5.88)],
                    [(0, 8, 1), (1, 8, 2), (2, 8, 3), (8, 9, 3), (3, 9, 4), (4, 9, 5), (0, 7, 8), (7, 9, 8), (7, 6, 9), (6, 5, 9)])
    plate(top, v, [(c, b, a) for a, b, c in t], 0.26)

    # 背甲
    shield(top, 2.3, 2.3, 0.42, (0, 0.72, 7.05), 180, -4, thickness=0.2)
    for s in (-1, 1):
        shield(top, 1.2, 1.5, 0.25, (0.95 * s, 0.6, 6.75), 142 * s, -8)
        # 肩甲三層：上層蓋住肩頭，下層往外翹（草圖裡最寬的一段）
        shield(pads[s], 1.5, 1.45, 0.34, (1.86 * s, -0.02, 6.35), 82 * s, -22, thickness=0.18)
        shield(pads[s], 2.05, 1.7, 0.5, (1.66 * s, 0.0, 7.0), 84 * s, -38, thickness=0.2)
        shield(top, 1.75, 1.4, 0.44, (1.08 * s, 0.05, 7.48), 88 * s, -60, thickness=0.18)
    # 左肩長出來的樹枝（草圖）
    strand(top, [V(1.3, 0.35, 6.9), V(1.75, 0.6, 7.6), V(2.35, 0.7, 8.0), V(2.75, 0.55, 8.5)], [0.17, 0.13, 0.09, 0.0], 5)
    strand(top, [V(1.75, 0.6, 7.6), V(1.8, 0.85, 8.2), V(1.65, 0.95, 8.6)], [0.1, 0.07, 0.0], 5)
    strand(top, [V(-1.3, 0.4, 6.9), V(-1.8, 0.7, 7.45), V(-2.3, 0.75, 7.75)], [0.15, 0.1, 0.0], 5)
    return bm, top, pads


def build_body_leaves(tree):
    """回傳 (下半身, 上半身, {±1: 肩甲}) 的葉子。"""
    low, bm, pads = kit.new_bmesh(), kit.new_bmesh(), {1: kit.new_bmesh(), -1: kit.new_bmesh()}
    for s in (-1, 1):
        # 肩甲上的葉披：由上往下打射線，葉子貼著木甲往外、往下蓋；外緣露出木甲
        for x, count in ((0.55, 5), (0.95, 6), (1.35, 6), (1.75, 5)):
            for i in range(count):
                y = -0.5 + 1.25 * (i + 0.5) / count + rng.uniform(-0.08, 0.08)
                px = (x + rng.uniform(-0.08, 0.08)) * s
                hit, normal = tree.ray_cast(V(px, y, 12), V(0, 0, -1))[:2]
                if hit is None or hit.z < 6.3:
                    continue
                out = V(s, (y - 0.1) * 0.9, 0).normalized()
                slope = (out - normal * out.dot(normal)).normalized()
                size = rng.uniform(0.75, 1.0)
                leaf(pads[s] if abs(hit.x) > 1.3 else bm, hit + normal * 0.05, (slope + normal * rng.uniform(0.1, 0.28)).normalized(), normal, size, size * 0.72)
        # 肩膀的葉披：從脖子往外蓋，前面讓出胸甲的領口
        leaf_row(bm, 7.62, 0.5, 0.42, 0.1, 40 * s, 170 * s, 7, 0.95, 66)
        leaf_row(bm, 6.55, 1.62, 0.78, 0.1, 104 * s, 150 * s, 5, 0.95, 26)
        # 腰側的葉裙：三排互相蓋住，貼著臀甲
        leaf_row(low, 5.2, 0.86, 0.7, 0.05, 44 * s, 140 * s, 7, 0.95, 36)
        leaf_row(low, 4.75, 1.12, 0.88, 0.05, 40 * s, 142 * s, 7, 1.0, 26)
        leaf_row(low, 4.1, 1.26, 1.0, 0.05, 44 * s, 140 * s, 6, 1.0, 14)
        # 腿甲下緣露出來的長葉（貼著樹根，不往外翹）
        leaf_row(low, 3.2, 0.98, 0.96, 0.05, 26 * s, 150 * s, 6, 1.05, 9)
    leaf_row(low, 5.4, 0.8, 0.78, 0.05, 140, 220, 6, 0.95, 26)
    leaf_row(bm, 7.5, 0.7, 0.9, 0.05, 140, 220, 6, 1.0, 44)
    leaf_row(bm, 6.95, 0.9, 1.1, 0.05, 140, 220, 6, 0.95, 26)
    for c, size, n in ((V(2.75, 0.55, 8.45), 0.85, 10), (V(1.66, 0.95, 8.55), 0.7, 8), (V(2.2, 0.72, 7.95), 0.55, 6), (V(-2.3, 0.75, 7.75), 0.8, 10)):
        cluster(bm, c, size, n)
    return low, bm, pads


# ---------------------------------------------------------------- 頭與樹冠

def build_head():
    """尖臉面具；低頭前的座標，最後整組繞脖子轉 HEAD_PITCH。"""
    bm = kit.new_bmesh()
    half = [(0, -0.6, 8.62), (0, -0.84, 8.1), (0, -0.94, 7.78), (0, -0.74, 7.02),              # 0 額尖 1 眉心 2 鼻梁 3 下巴
            (0.3, -0.62, 8.3), (0.56, -0.38, 8.2), (0.46, -0.52, 7.86), (0.26, -0.6, 7.3),     # 4 額側 5 眉尾 6 顴骨 7 下顎
            (0.24, -0.76, 7.86), (0.56, 0.05, 8.12), (0.4, -0.05, 7.42), (0, 0.42, 8.3),       # 8 眼窩內 9 太陽穴 10 腮 11 後腦上
            (0, 0.34, 7.45), (0.42, 0.28, 8.25), (0.36, -0.2, 8.55), (0, 0.0, 8.72)]           # 12 後腦下 13 後側 14 頭頂側 15 頭頂
    tris = [(0, 1, 4), (1, 8, 4), (4, 8, 5), (5, 8, 6), (1, 2, 8), (2, 6, 8), (2, 7, 6), (2, 3, 7), (5, 6, 9), (6, 10, 9), (6, 7, 10), (7, 3, 10),
            (0, 4, 14), (4, 5, 14), (5, 9, 14), (0, 14, 15), (14, 9, 13), (14, 13, 15), (15, 13, 11), (9, 10, 13), (13, 10, 12), (13, 12, 11), (3, 12, 10)]
    v, t = mirrored(half, tris)
    vs = [bm.verts.new(p) for p in v]
    for a, b, c in t:
        face(bm, (vs[a], vs[b], vs[c]), ARMOR)
    bm.normal_update()
    # 額頭與兩側的木刺（像王冠）
    for x, y, z, dx, dz, r in ((0, -0.5, 8.5, 0, 0.72, 0.17), (0.27, -0.42, 8.42, 0.16, 0.56, 0.14), (-0.27, -0.42, 8.42, -0.16, 0.56, 0.14),
                               (0.5, -0.26, 8.25, 0.36, 0.42, 0.13), (-0.5, -0.26, 8.25, -0.36, 0.42, 0.13),
                               (0.5, -0.1, 7.8, 0.42, 0.1, 0.12), (-0.5, -0.1, 7.8, -0.42, 0.1, 0.12)):
        strand(bm, [V(x, y, z - 0.12), V(x + dx, y + 0.16, z + dz)], [r, 0.0], 4, group=ARMOR, jitter=0.05)
    return bm


def surface(tree, x, z, side="front", lift=0.02):
    """從外面往身體打一條射線，回傳貼在表面（往外 lift）的點。side：front（−Y）、back（+Y）、left（−X）、right（+X）；左右側的 x 當成 y 用。"""
    origin, d = {"front": (V(x, -9, z), V(0, 1, 0)), "back": (V(x, 9, z), V(0, -1, 0)),
                 "right": (V(9, x, z), V(-1, 0, 0)), "left": (V(-9, x, z), V(1, 0, 0))}[side]
    hit = tree.ray_cast(origin, d)[0]
    return None if hit is None else hit - d * lift


def rune(tree, lines, side="front", width=0.03, steps=5):
    """貼著木甲的符文：每條折線取樣後投影到表面，做成細的凸線。"""
    bm = kit.new_bmesh()
    for line in lines:
        pts = []
        for (x0, z0), (x1, z1) in zip(line, line[1:]):
            for k in range(steps):
                pts.append(surface(tree, x0 + (x1 - x0) * k / steps, z0 + (z1 - z0) * k / steps, side))
        pts.append(surface(tree, *line[-1], side))
        pts = [p for p in pts if p is not None]
        if len(pts) > 1:
            kit.add_tube(bm, pts, [width] * len(pts), sides=4, cell="crack.m")
    return bm


def diamond(cx, cz, w, h, tail):
    """草圖的符文：風箏形外框，中心連到四個角，尖端往下拖一條線。"""
    top, right, low, left, mid = (cx, cz + h), (cx + w, cz + h * 0.3), (cx, cz - h), (cx - w, cz + h * 0.3), (cx, cz - h * 0.12)
    return [[top, right, low, left, top], [top, (cx, cz - h - tail)], [left, mid, right]]


def eye_parts(tree):
    """眼窩（暗色，併進頭）與發光的眼（左右各一片）。"""
    outline = [(0.1, 7.88), (0.44, 8.06), (0.46, 7.94), (0.24, 7.8)]
    glow = [(0.17, 7.885), (0.4, 7.995), (0.385, 7.94), (0.25, 7.855)]
    sockets, eyes = [], {}
    for s in (-1, 1):
        sockets.append([surface(tree, s * x, z, lift=0.018) for x, z in outline])
        eyes[s] = [surface(tree, s * x, z, lift=0.05) for x, z in glow]
    return sockets, eyes


def slab(bm, pts, depth, cell):
    """一片貼在表面的多邊形，往裡加一點厚度變成實心。"""
    front = [bm.verts.new(p) for p in pts]
    back = [bm.verts.new(p + V(0, depth, 0)) for p in pts]
    face(bm, front, cell=cell)
    face(bm, list(reversed(back)), cell=cell)
    for k in range(len(pts)):
        j = (k + 1) % len(pts)
        face(bm, (front[k], back[k], back[j], front[j]), cell=cell)


ANTLER = {  # x ≥ 0 的一側；另一側鏡射後稍微變形
    "main": ([V(0.3, 0.05, 8.2), V(0.62, 0.12, 8.85), V(1.15, 0.2, 9.2), V(1.5, 0.15, 9.75), V(1.45, 0.05, 10.2)], [0.2, 0.17, 0.13, 0.08, 0.0]),
    "out": ([V(1.15, 0.2, 9.2), V(1.75, 0.1, 9.25), V(2.2, -0.05, 9.6)], [0.11, 0.08, 0.0]),
    "up": ([V(0.62, 0.12, 8.85), V(0.72, 0.3, 9.5), V(0.5, 0.35, 10.05)], [0.12, 0.08, 0.0]),
    "back": ([V(0.9, 0.17, 9.05), V(1.25, 0.65, 9.35), V(1.35, 0.95, 9.75)], [0.09, 0.06, 0.0]),
}


def build_antlers():
    wood, leaves = kit.new_bmesh(), kit.new_bmesh()
    for s in (-1, 1):
        warp = V(rng.uniform(-0.1, 0.1), 0, rng.uniform(-0.12, 0.12))
        for key, (pts, radii) in ANTLER.items():
            path = [V(p.x * s, p.y, p.z) + warp * (i / (len(pts) - 1)) for i, p in enumerate(pts)]
            strand(wood, path, radii, 6 if key == "main" else 5)
            out = (path[-1] - path[-2]).normalized()
            cluster(leaves, path[-1] - out * 0.12, {"main": 1.02, "out": 1.0, "up": 0.92, "back": 0.84}[key], {"main": 13, "out": 12, "up": 11, "back": 9}[key], out)
        cluster(leaves, V(1.2 * s, 0.2, 9.3), 0.62, 7)
    return wood, leaves


DEAD_ANTLER = {  # x ≥ 0 的一側：主角往外撐開、尖端往前勾，其餘是往前、往外、往上的刺
    "main": ([V(0.25, 0.05, 8.15), V(0.85, 0.12, 8.7), V(1.65, 0.2, 9.1), V(2.5, 0.12, 9.75), V(3.0, -0.2, 10.65), V(2.9, -0.7, 11.5), V(2.45, -1.15, 12.1)], [0.34, 0.33, 0.29, 0.24, 0.17, 0.1, 0.0]),
    "front": ([V(1.6, 0.18, 9.05), V(1.85, -0.4, 9.55), V(1.75, -1.05, 10.25)], [0.2, 0.13, 0.0]),
    "out": ([V(2.45, 0.12, 9.7), V(3.25, 0.2, 9.8), V(4.0, 0.1, 10.35)], [0.19, 0.12, 0.0]),
    "inner": ([V(0.8, 0.12, 8.65), V(0.95, 0.4, 9.6), V(0.7, 0.42, 10.6), V(0.32, 0.2, 11.4)], [0.22, 0.17, 0.11, 0.0]),
    "back": ([V(1.2, 0.16, 8.9), V(1.7, 0.85, 9.35), V(1.95, 1.3, 10.2)], [0.18, 0.11, 0.0]),
    "brow": ([V(0.42, -0.2, 8.3), V(0.85, -0.65, 8.65), V(0.95, -1.1, 9.2)], [0.15, 0.1, 0.0]),
}


def build_dead_antlers():
    """二階段：葉子掉光、又粗又尖的枯枝角，主角上有發光的裂縫。回傳 (木頭, 裂縫)。"""
    wood, glow = kit.new_bmesh(), kit.new_bmesh()
    for s in (-1, 1):
        for key, (pts, radii) in DEAD_ANTLER.items():
            path = [V(p.x * s, p.y, p.z) + V(*(rng.uniform(-0.07, 0.07) for _ in range(3))) * (i > 0) for i, p in enumerate(pts)]
            r = list(radii)
            if key == "out" and s < 0:  # 一側的外枝斷過，左右不完全對稱
                path, r = path[:2] + [path[1].lerp(path[2], 0.3)], [0.19, 0.13, 0.05]
            strand(wood, path, r, 6 if key == "main" else 5, group=DEAD, jitter=0.12)
            # 沿枝條的短刺
            for i in range(1, len(path) - 1):
                for _ in range(3 if key == "main" else 1):
                    base = path[i].lerp(path[i + 1], rng.random() * 0.8)
                    along = (path[i + 1] - path[i]).normalized()
                    out = (V(rng.uniform(-1, 1), rng.uniform(-1, 0.6), rng.uniform(-0.1, 1)) + along * 0.6).normalized()
                    strand(wood, [base, base + out * (r[i] + rng.uniform(0.22, 0.5))], [r[i] * 0.42 + 0.02, 0.0], 4, group=DEAD, jitter=0.05)
            if key == "main":
                tree = BVHTree.FromBMesh(wood)
                line = []
                for a, b in zip(path[:5], path[1:6]):
                    for k in range(3):
                        q = a.lerp(b, k / 3) + V(0, 0, rng.uniform(-0.05, 0.05))
                        hit = tree.ray_cast(V(q.x, q.y - 1.2, q.z), V(0, 1, 0))[0]
                        if hit is not None:
                            line.append(hit + V(0, -0.015, 0))
                kit.add_tube(glow, line[1:], [0.045] * (len(line) - 2) + [0.0], sides=4, cell="crack.m")
    return wood, glow


def joined_tree(*meshes):
    """幾塊網格合成一棵 BVH（符文與葉子的射線要打到整個身體）。"""
    verts, faces = [], []
    for bm in meshes:
        bm.verts.index_update()
        n = len(verts)
        verts += [v.co.copy() for v in bm.verts]
        faces += [[n + v.index for v in f.verts] for f in bm.faces]
    return BVHTree.FromPolygons(verts, faces)


# ---------------------------------------------------------------- 藤蔓

def build_vine(side, strands, root, spiral, turns, bow, leaf_count, leaf_size):
    """沿 −Y 伸出 REACH 的扭繩藤蔓：strands 股互相纏繞、往尖端收細；中段往上拱（bow），垂下時像彎著的手臂。"""
    wood, leaves = kit.new_bmesh(), kit.new_bmesh()
    n = 13

    def center(t):
        return V(side * 0.14 * math.sin(t * math.pi * 2), -REACH * t, bow * math.sin(math.pi * min(1.0, t * 1.08)) ** 0.9 if t < 0.92 else bow * math.sin(math.pi * 0.9936) * (1 - t) / 0.08)

    paths = []
    for k in range(strands):
        phase = 2 * math.pi * k / strands
        end = 1.0 if k == 0 else rng.uniform(0.8, 0.93)
        pts, radii = [], []
        for i in range(n):
            t = end * i / (n - 1)
            a = phase + side * turns * 2 * math.pi * t
            r = spiral * (0.55 + 0.75 * math.sin(math.pi * min(1, t * 1.1 + 0.12))) * (1 - 0.55 * t)
            pts.append(center(t) + V(math.cos(a) * r, 0, math.sin(a) * r))
            radii.append(root * (1 - t / end * 0.72) * (1.0 if k == 0 else 0.82))
        radii[-1] = 0.0
        strand(wood, pts, radii, 6 if k == 0 else 5, jitter=0.08)
        paths.append(pts)
    for i in range(leaf_count):
        pts = paths[i % strands]
        j = 1 + int((n - 3) * (i + rng.random() * 0.7) / leaf_count)
        base = pts[j].lerp(pts[j + 1], rng.random())
        out = base - center((base.y / -REACH))
        out = (V(out.x, 0, out.z).normalized() + V(0, -0.7, 0)).normalized()
        size = leaf_size * rng.uniform(0.8, 1.15)
        leaf(leaves, base + out * root * 0.35, out, V(0, 1, 0.2), size, size * 0.72)
    return wood, leaves


def rest_matrix(name):
    (x, y, z), ax, ay, stretch = REST[name]
    return Matrix.Translation(V(-x, -z, y)) @ Matrix.Rotation(math.radians(-ay), 4, "Z") @ Matrix.Rotation(math.radians(ax), 4, "X") @ \
        Matrix.Diagonal((1, stretch, 1, 1))


# ---------------------------------------------------------------- 組裝

# 每組符文掛在哪一塊上：胸、背 → 上半身；左右肩 → 肩甲；其他 → 下半身
RUNE_PIVOTS = [WAIST, V(0, 0, 0), V(SHOULDER.x, 0, SHOULDER.z), V(-SHOULDER.x, 0, SHOULDER.z), V(0, 0, 0), V(0, 0, 0), WAIST, V(0, 0, 0)]


def build():
    col = kit.begin(NAME)
    objs = {}
    kit.special_material("LeafGreen", (0.42, 0.5, 0.17))
    dark_leaf = (0.28, 0.38, 0.13)
    kit.special_material("LeafGreenDark", dark_leaf)
    dark = [1 if rng.random() < 0.4 else 0 for _ in range(97)]

    def add(name, bm, origin=(0, 0, 0), material=None):
        obj = kit.make_object(name, bm, col, origin)
        kit.finalize(obj, bpy.data.materials[material] if material else None)
        if material == "LeafGreen":
            obj.data.materials.append(bpy.data.materials["LeafGreenDark"])
            # 一片葉 6 個三角形同色；約四成用暗色
            for i, poly in enumerate(obj.data.polygons):
                poly.material_index = dark[i // 6 % len(dark)]
        objs[name] = obj

    kit.special_material("Crack", (1.0, 0.42, 0.1))

    base, torso, pads = build_body()
    body_tree = joined_tree(base, torso, *pads.values())
    # 符文 8 組：胸、腰、左右肩、左右腿側、背、背下
    runes = [(diamond(0, 6.1, 0.42, 0.46, 0.35), "front"), (diamond(0, 4.25, 0.36, 0.44, 0.5), "front"),
             ([[(-0.05, 6.75), (0.05, 6.1), (-0.12, 5.75)], [(0.02, 6.4), (0.32, 6.62)], [(0.05, 6.1), (-0.3, 6.32)]], "right"),
             ([[(-0.05, 6.75), (0.05, 6.1), (-0.12, 5.75)], [(0.02, 6.4), (0.32, 6.62)], [(0.05, 6.1), (-0.3, 6.32)]], "left"),
             ([[(0.1, 4.1), (0.1, 3.0)], [(0.1, 3.75), (0.38, 4.0)], [(0.1, 3.45), (-0.18, 3.7)]], "right"),
             ([[(0.1, 4.1), (0.1, 3.0)], [(0.1, 3.75), (0.38, 4.0)], [(0.1, 3.45), (-0.18, 3.7)]], "left"),
             (diamond(0, 6.1, 0.42, 0.48, 0.5), "back"), ([[(0, 4.4), (0, 3.1)], [(0, 3.95), (0.3, 4.2)], [(0, 3.95), (-0.3, 4.2)]], "back")]
    for i, (lines, side) in enumerate(runes):
        add(f"Crack_{i}", rune(body_tree, lines, side), RUNE_PIVOTS[i], "Crack")
    low, high, pad_leaves = build_body_leaves(body_tree)
    add("Base", base)
    add("Leaves_Base", low, material="LeafGreen")
    add("Torso", torso, WAIST)
    add("Leaves_Torso", high, WAIST, "LeafGreen")
    for side, bm in pads.items():
        name = "Shoulder_L" if side > 0 else "Shoulder_R"
        origin = V(SHOULDER.x * side, SHOULDER.y, SHOULDER.z)
        add(name, bm, origin)
        add("Leaves_" + name, pad_leaves[side], origin, "LeafGreen")

    # 頭：眼睛照低頭前的臉投影，再整組低頭
    pitch = Matrix.Translation(NECK) @ Matrix.Rotation(math.radians(HEAD_PITCH), 4, "X") @ Matrix.Translation(-NECK)
    head = build_head()
    sockets, eyes = eye_parts(BVHTree.FromBMesh(head))
    for pts in sockets:
        slab(head, pts, 0.05, "dark.m")
    bmesh.ops.transform(head, matrix=pitch, verts=head.verts[:])
    add("Head", head, NECK)
    for s, pts in eyes.items():
        bm = kit.new_bmesh()
        slab(bm, pts, 0.05, "crack.m")
        bmesh.ops.transform(bm, matrix=pitch, verts=bm.verts[:])
        add("Eye_L" if s > 0 else "Eye_R", bm, NECK, "Crack")
    wood, leaves = build_antlers()
    crown = pitch @ CROWN
    for name, bm, mat in (("Antlers", wood, None), ("Leaves_Crown", leaves, "LeafGreen")):
        bmesh.ops.transform(bm, matrix=pitch, verts=bm.verts[:])
        add(name, bm, crown, mat)

    # Unity 左 = Blender +X
    vines = []
    for name, args in (("Arm_L", (1, 3, 0.27, 0.4, 1.6, 0.6, 19, 0.56)), ("Arm_R", (-1, 3, 0.27, 0.4, 1.6, 0.6, 19, 0.56)),
                       ("BackVine_L", (1, 2, 0.15, 0.2, 2.2, 0.3, 12, 0.48)), ("BackVine_R", (-1, 2, 0.15, 0.2, 2.2, 0.3, 12, 0.48))):
        wood, leaves = build_vine(*args)
        add(name, wood)
        add("Leaves_" + name, leaves, material="LeafGreen")
        vines += [name, "Leaves_" + name]

    # 枯枝角跟樹枝同一個軸心
    for name, bm, mat in zip(("Antlers_Dead", "Crack_Antlers"), build_dead_antlers(), (None, "Crack")):
        bmesh.ops.transform(bm, matrix=pitch, verts=bm.verts[:])
        add(name, bm, crown, mat)
    dead_look = "--dead" in sys.argv
    everything = list(objs.values())
    report = kit.check(everything, budget=(3000, 11000))
    report["objects"] = {k: v["tris"] for k, v in report.get("objects", {}).items()}
    # 預覽：藤蔓擺成靜止姿勢；匯出前轉回原點
    for n in vines:
        objs[n].matrix_world = rest_matrix(n.replace("Leaves_", ""))
    hidden = ("Antlers", "Leaves_Crown") if dead_look else ("Antlers_Dead", "Crack_Antlers")
    for n in hidden:
        objs[n].hide_render = True
    report["sheet"] = kit.contact_sheet([o for o in everything if not o.hide_render], NAME + ("_Phase2" if dead_look else ""), size=1500)
    report["blend"] = kit.save_blend(NAME)
    for n in vines:
        objs[n].matrix_world = Matrix()
    report["crown_pivot_unity"] = [round(v, 3) for v in (-crown.x, crown.z, -crown.y)]
    if "--no-export" not in sys.argv:
        report["fbx"] = kit.export_fbx(everything, f"Char/{NAME}.fbx")
    return report


result = build()
if bpy.app.background:
    import json
    print("RESULT " + json.dumps(result, ensure_ascii=False, default=str)[:1800])
