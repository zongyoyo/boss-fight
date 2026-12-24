"""
村長 CH_Chief（照 Art/草圖/村長/村長.png）：柴犬長老，紅兜帽斗篷、長白鬍子、掛著提燈的手杖。到兜帽尖 1.8 m（使用者決定），手杖約 2.3 m。

    blender -b --factory-startup -P Art/Blender/assets/char/CH_Chief.py            # 建模、合成圖、.blend、FBX
    ... -- --no-export     只出預覽

身體、頭、四肢（毛皮）：幾顆橢圓球先用體素融成一塊、抹平接縫、再減面（草圖那種大小不一的三角切面），最後依位置上色。
斗篷、兜帽、鬍子、手杖是手排的網格。每個部件的原點就是它的軸心（下面那一組常數）；
Unity 端 ChiefBuilder 照這些名稱掛成骨架，斗篷（Cape）與鬍子（Jaw）在 Unity 端加骨頭權重（VillageChiefPoser 讓它們飄）。
座標：正面朝 −Y、+X 是村長的左手邊（Unity 的 −X）。手杖在右手（−X）。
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
from mathutils.geometry import delaunay_2d_cdt

_LIB = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "lib")
if _LIB not in sys.path:
    sys.path.insert(0, _LIB)
import lowpoly_kit as kit  # noqa: E402

importlib.reload(kit)

NAME = "CH_Chief"
rng = random.Random(41)


def reseed(words):
    """斗篷、兜帽、手杖的樣子已經定案：各自從固定的亂數位置開始，改身體時葉子不會跟著變。"""
    rng.seed(41)
    rng.getrandbits(32 * words)


def V(*a):
    return Vector(a)


# 部件的軸心（資產空間）。左 = +X
WAIST = V(0, 0.02, 0.42)       # 上半身（身體、斗篷、手臂、頭都跟著它搖）
NECK = V(0, 0.04, 1.10)        # 頭
JAW = V(0, -0.17, 1.225)       # 下巴與鬍子
HIP = V(0.17, 0.02, 0.40)      # 腿（x 分左右）
SHOULDER = V(0.25, -0.05, 0.96)  # 手臂（x 分左右）
ELBOW_L = V(0.38, -0.23, 0.80)   # 左手肘
PAW_R = V(-0.50, -0.36, 0.93)    # 右手握杖的地方＝手杖的軸心
LANTERN = V(-0.80, -0.36, 1.90)  # 提燈的掛點
EYE = V(0.142, 0, 1.408)         # 眼睛中心的 x、z（y 貼著臉）
CAPE_TOP = 1.06                # 斗篷的肩線


# ---------------------------------------------------------------- 毛皮：融合、抹平、減面

def organic(blobs, voxel, smooth, tris, symmetric=True):
    """blobs：[(中心, 半徑 (x,y,z), 旋轉（度）)]。回傳 bmesh（已三角化）。"""
    bm = bmesh.new()
    for center, radii, rot in blobs:
        kit_verts = bmesh.ops.create_icosphere(bm, subdivisions=4, radius=1.0)["verts"]
        bmesh.ops.transform(bm, matrix=kit.placement(center, rot, radii), verts=kit_verts)
    mesh = bpy.data.meshes.new("_organic")
    bm.to_mesh(mesh)
    bm.free()
    obj = bpy.data.objects.new("_organic", mesh)
    bpy.context.scene.collection.objects.link(obj)

    def apply():
        dg = bpy.context.evaluated_depsgraph_get()
        done = bpy.data.meshes.new_from_object(obj.evaluated_get(dg))
        obj.modifiers.clear()
        obj.data = done

    remesh = obj.modifiers.new("r", "REMESH")
    remesh.mode, remesh.voxel_size = "VOXEL", voxel
    sm = obj.modifiers.new("s", "SMOOTH")
    sm.factor, sm.iterations = 0.5, smooth
    apply()
    n = sum(len(p.vertices) - 2 for p in obj.data.polygons)
    dec = obj.modifiers.new("d", "DECIMATE")
    dec.ratio = min(1.0, tris / n)
    if symmetric:
        dec.use_symmetry, dec.symmetry_axis = True, "X"
    apply()
    out = kit.new_bmesh()
    out.from_mesh(obj.data)
    kit._layer(out)
    bpy.data.objects.remove(obj, do_unlink=True)
    bmesh.ops.triangulate(out, faces=out.faces[:])
    bmesh.ops.recalc_face_normals(out, faces=out.faces[:])
    return out


def tone(normal, center, group, mix=(0.22, 0.6, 0.18), up=0.5, down=-0.35):
    """依朝向分亮中暗，側面混一點隨機，相鄰的切面才不會同色。"""
    r = random.Random(round(center.x * 977) * 31 + round(center.y * 977) * 17 + round(center.z * 977))
    if normal.z > up:
        t = "l"
    elif normal.z < down:
        t = "d"
    else:
        t = r.choices("lmd", mix)[0]
    return kit.cell_index(f"{group}.{t}")


def color(bm, pick, faces=None):
    """pick(center, normal) 回傳色票組名，或 (組名, (亮, 中, 暗的比例))。"""
    layer = kit._layer(bm)
    for f in faces or bm.faces:
        f.normal_update()
        c = f.calc_center_median()
        g = pick(c, f.normal)
        f[layer] = tone(f.normal, c, *((g,) if isinstance(g, str) else g))


# ---------------------------------------------------------------- 手排網格的小工具

def face(bm, verts, group=None, cell=None, mix=(0.22, 0.6, 0.18)):
    f = bm.faces.new(verts)
    f.normal_update()
    f[kit._layer(bm)] = kit.cell_index(cell) if cell else tone(f.normal, f.calc_center_median(), group, mix)
    return f


def tuft(bm, points, widths, thickness, group="beard", up=V(0, -1, 0), mix=(0.45, 0.42, 0.13)):
    """一撮毛：沿折線的菱形截面，尾端收尖。up 是毛撮鼓起來的那一面。"""
    pts = [V(*p) for p in points]
    rings = []
    for i, (p, w) in enumerate(zip(pts, widths)):
        t = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        side = t.cross(up).normalized()
        n = side.cross(t).normalized()
        if w <= 0:
            rings.append([bm.verts.new(p)])
            continue
        h = thickness * w / max(widths)
        rings.append([bm.verts.new(p + side * w * 0.5), bm.verts.new(p + n * h), bm.verts.new(p - side * w * 0.5), bm.verts.new(p - n * h * 0.7)])
    made = []
    for a, b in zip(rings, rings[1:]):
        for k in range(4):
            j = (k + 1) % 4
            if len(b) == 1:
                made.append(bm.faces.new((a[k], a[j], b[0])))
            elif len(a) == 1:
                made.append(bm.faces.new((a[0], b[j], b[k])))
            else:
                made += [bm.faces.new((a[k], a[j], b[j])), bm.faces.new((a[k], b[j], b[k]))]
    for r in (rings[0], rings[-1]):
        if len(r) == 4:
            made.append(bm.faces.new(r))
    bmesh.ops.recalc_face_normals(bm, faces=made)
    layer = kit._layer(bm)
    for f in made:
        f.normal_update()
        f[layer] = tone(f.normal, f.calc_center_median(), group, mix)


def leaf(bm, base, direction, up, length, width):
    """一片尖葉（薄的實心）：中脊凸起。"""
    d = direction.normalized()
    side = d.cross(up)
    side = (side if side.length > 1e-3 else d.cross(V(1, 0, 0))).normalized()
    n = side.cross(d).normalized()
    pick = rng.choices(("guardian_leaf.l", "guardian_leaf.m", "guardian_leaf.d"), (0.3, 0.5, 0.2))[0]
    dim = {"guardian_leaf.l": "guardian_leaf.m", "guardian_leaf.m": "guardian_leaf.d", "guardian_leaf.d": "guardian_leaf.d"}[pick]
    a = bm.verts.new(base)
    l = bm.verts.new(base + d * length * 0.4 + side * width * 0.5)
    r = bm.verts.new(base + d * length * 0.4 - side * width * 0.5)
    t = bm.verts.new(base + d * length - n * length * 0.12)
    c = bm.verts.new(base + d * length * 0.5 + n * width * 0.22)
    for tri, cell in (((a, l, c), pick), ((l, t, c), pick), ((t, r, c), dim), ((r, a, c), dim), ((a, r, l), dim), ((l, r, t), dim)):
        face(bm, tri, cell=cell)


def cord(bm, points, radius, cells=("rope.l", "rope.m", "rope.d"), sides=5):
    """繩子：沿路徑一節一節換色，看起來像絞繩。"""
    _, faces = kit.add_tube(bm, points, [radius] * len(points), sides=sides, cell="rope.m", jitter=0.08, rng=rng)
    layer = kit._layer(bm)
    for i, f in enumerate(faces):
        f[layer] = kit.cell_index(cells[(i // sides + i % sides) % len(cells)])


def merge(bm, *others):
    """把同一個軸心的零件併進 bm（同一個物件只畫一次）。"""
    for other in others:
        tmp = bpy.data.meshes.new("_t")
        other.to_mesh(tmp)
        other.free()
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    return bm


# ---------------------------------------------------------------- 圓滾滾的皮：照排好的點包在融合體外面

def skin(blobs, center, rings, edge, pick, reach=6.0, seed=3):
    """把 blobs 融合成光滑的形體，再從 center 往外射線取點，做成切面大小平均的低面數外皮。
    點用「離正前方幾度」的平面座標（u 往 +X、v 往上）；rings：[(離正前方幾度, 點數)]；edge：左右對稱的一條色塊邊界（u ≥ 0 的半邊），
    三角形的邊會沿著它走，兩塊顏色的交界才乾淨。pick(u, v, 法線) 回傳色票格子。"""
    solid = organic(blobs, 0.02, 8, 10 ** 6)
    tree = BVHTree.FromBMesh(solid)
    solid.free()
    r = random.Random(seed)
    line = [Vector((u, v)) for u, v in edge]
    line = [Vector((-p.x, p.y)) for p in reversed(line) if p.x > 0] + line

    def gap(p):
        best = 1e9
        for q0, q1 in zip(line, line[1:]):
            d = q1 - q0
            k = max(0.0, min(1.0, (p - q0).dot(d) / d.length_squared))
            best = min(best, (p - q0 - d * k).length)
        return best
    pts = list(line)
    for i, (deg, n) in enumerate(rings):
        for k in range(n):
            phi = math.radians(90 + (k + (0.5 if i % 2 else 0)) * 360 / n)
            p = Vector((math.cos(phi) * deg, math.sin(phi) * deg))
            if p.x > -1e-4 and gap(p) > reach:
                wob = Vector((r.uniform(-1, 1) if p.x > 1 else 0, r.uniform(-1, 1))) * deg * 0.02
                p += wob
                pts.append(p)
                if p.x > 1:
                    pts.append(Vector((-p.x, p.y)))
    out = delaunay_2d_cdt(pts, [(i, i + 1) for i in range(len(line) - 1)], [], 0, 1e-4)
    bm = kit.new_bmesh()
    c = V(*center)

    def surface(p):
        ang = math.radians(p.length)
        s = math.sin(ang) / p.length if p.length > 1e-5 else 0
        d = V(p.x * s, -math.cos(ang), p.y * s)
        hit = None
        origin = c
        for _ in range(4):          # 從裡面往外打：一直打到最外面那一層
            h = tree.ray_cast(origin, d)[0]
            if h is None:
                break
            hit, origin = h, h + d * 1e-4
        return hit
    verts = [bm.verts.new(surface(p)) for p in out[0]]
    layer = kit._layer(bm)
    for tri in out[2]:
        f = bm.faces.new([verts[i] for i in tri])
        f.normal_update()
        m = f.calc_center_median()
        if f.normal.dot(m - c) < 0:
            f.normal_flip()
        uv = sum((out[0][i] for i in tri), Vector((0, 0))) / 3
        f[layer] = kit.cell_index(pick(uv.x, uv.y, f.normal))
    # 背後收成一點（藏在斗篷或兜帽裡）
    rim = [e for e in bm.edges if len(e.link_faces) == 1]
    back = bm.verts.new(surface(Vector((0, 179.9))))
    for e in rim:
        f = bm.faces.new((e.verts[0], e.verts[1], back))
        f.normal_update()
        if f.normal.dot(f.calc_center_median() - c) < 0:
            f.normal_flip()
        f[layer] = kit.cell_index("shiba_fur.d")
    return bm


def soft(group, n, up=0.62, down=-0.5):
    """大塊、安靜的顏色：只分朝上、側面、朝下（切面的明暗交給光照）。"""
    return f"{group}.{'l' if n.z > up else 'd' if n.z < down else 'm'}"


def soft_color(bm, pick):
    layer = kit._layer(bm)
    for f in bm.faces:
        f.normal_update()
        f[layer] = kit.cell_index(soft(pick(f.calc_center_median(), f.normal), f.normal))


# ---------------------------------------------------------------- 身體與四肢

def build_body():
    """梨形的身體：大圓肚子往前鼓，正面一大片白肚皮。"""
    blobs = [((0, -0.03, 0.60), (0.445, 0.415, 0.335), (0, 0, 0)), ((0, 0.03, 0.95), (0.29, 0.25, 0.25), (0, 0, 0)),
             ((0, 0.06, 0.48), (0.36, 0.33, 0.24), (0, 0, 0))]
    # 白肚皮的邊界：胸口窄、肚子寬、底下收圓
    belly = [(0, -76), (20, -70), (36, -55), (45, -36), (47, -14), (43, 8), (34, 28), (24, 44), (17, 60), (14, 78)]

    def pick(u, v, n):
        u = abs(u)
        inside = -76 < v < 78 and any(min(p[1], q[1]) <= v <= max(p[1], q[1]) and u < p[0] + (q[0] - p[0]) * (v - p[1]) / (q[1] - p[1]) for p, q in zip(belly, belly[1:]))
        return soft("shiba_cream" if inside else "shiba_fur", n)
    return skin(blobs, (0, 0.02, 0.66), [(0, 1), (17, 6), (34, 12), (52, 16), (70, 18), (90, 18), (112, 16), (136, 12)], belly, pick, 8.0)


def build_leg(s):
    """短短粗粗的腿、又寬又圓的腳掌：腳掌朝前、略外八，三顆圓腳趾、小小的棕色指甲。"""
    x = HIP.x * s
    toes = (-0.105, 0, 0.105)
    foot = x + 0.035 * s
    bm = organic([((x, 0.03, 0.34), (0.19, 0.2, 0.19), (0, 0, 0)), ((x + 0.02 * s, 0.02, 0.19), (0.17, 0.18, 0.17), (0, 0, 0)),
                  ((foot, -0.05, 0.085), (0.185, 0.22, 0.09), (0, 0, 0)),
                  *(((foot + dx, -0.225 + abs(dx) * 0.4, 0.078), (0.068, 0.082, 0.076), (0, 0, 0)) for dx in toes)], 0.018, 3, 190, symmetric=False)
    for v in bm.verts:
        v.co.z = max(v.co.z, 0.004)
    soft_color(bm, lambda c, n: "shiba_cream" if c.y < -0.13 and c.z < 0.17 else "shiba_fur")
    for dx in toes:
        kit.add_icosphere(bm, 0.022, 1, (foot + dx, -0.3 + abs(dx) * 0.4, 0.06), scale=(1, 0.8, 0.85), cell="leather.m")
    return bm


def paw(center, forward, r=0.1):
    """圓鼓鼓的手掌：一顆大球加三顆淺淺的手指。"""
    f = V(*forward).normalized()
    side = f.cross(V(0, 0, 1)).normalized()
    c = V(*center)
    return [(tuple(c), (r, r * 0.95, r * 0.93), (0, 0, 0))] + [
        (tuple(c + f * r * 0.66 + side * r * k * 0.6), (r * 0.45, r * 0.45, r * 0.45), (0, 0, 0)) for k in (-1, 0, 1)]


def limb(a, b, r0, r1, count=5):
    a, b = V(*a), V(*b)
    return [(tuple(a.lerp(b, i / (count - 1))), (r0 + (r1 - r0) * i / (count - 1),) * 3, (0, 0, 0)) for i in range(count)]


def build_arms():
    """右手：整條做成伸向手杖（肩 → 握杖處）；左手：上臂與前臂（說話、揮手用）。靜止時左掌搭在肚子上。"""
    sr = V(-SHOULDER.x, SHOULDER.y, SHOULDER.z)
    right = organic(limb(sr, PAW_R + V(0.06, 0.06, 0), 0.13, 0.105, 6), 0.02, 4, 90, False)
    hand_r = organic([(tuple(PAW_R + V(0.02, 0.025, 0)), (0.135, 0.13, 0.118), (0, 0, 0)),
                      *((tuple(PAW_R + V(0.0, -0.085, dz)), (0.1, 0.066, 0.05), (0, 0, 0)) for dz in (-0.068, 0.0, 0.068))], 0.015, 6, 120, False)
    upper = organic(limb(SHOULDER, ELBOW_L, 0.115, 0.118, 5), 0.02, 4, 70, False)
    wrist = V(0.23, -0.40, 0.77)
    fore = organic(limb(ELBOW_L, wrist, 0.118, 0.105, 5) + paw(wrist + V(-0.04, -0.035, 0), (-1, -0.2, 0), 0.13), 0.018, 8, 150, False)
    soft_color(right, lambda c, n: "shiba_fur")
    soft_color(upper, lambda c, n: "shiba_fur")
    soft_color(hand_r, lambda c, n: "shiba_cream")
    soft_color(fore, lambda c, n: "shiba_cream" if c.x < 0.26 else "shiba_fur")
    return right, hand_r, upper, fore


# ---------------------------------------------------------------- 頭

HEAD = V(0, -0.02, 1.375)       # 頭的中心（外皮從這裡往外取點）
# 臉的花色：橘色頭頂與額頭，底下是白臉頰與白嘴；邊界從鼻梁往外、繞過眼睛底下、沿臉頰往上掃
MASK = [(0, 1), (9, -2), (20, -8), (33, -9), (45, -3), (56, 8), (68, 20), (88, 30)]


def build_head():
    """柴犬的頭：又圓又寬、把兜帽撐滿；鼓鼓的白臉頰、短短的寬嘴。"""
    blobs = [((0, 0.0, 1.42), (0.335, 0.29, 0.27), (0, 0, 0)), ((0, -0.15, 1.485), (0.23, 0.13, 0.14), (0, 0, 0)), ((0, 0.06, 1.2), (0.22, 0.2, 0.2), (0, 0, 0)),
             ((0, -0.29, 1.315), (0.125, 0.105, 0.075), (0, 0, 0))]
    for s in (1, -1):
        blobs += [((0.19 * s, -0.18, 1.275), (0.172, 0.158, 0.138), (0, 0, 0)), ((0.05 * s, -0.345, 1.298), (0.07, 0.07, 0.056), (0, 0, 0))]

    def pick(u, v, n):
        u = abs(u)
        low = next((p[1] + (q[1] - p[1]) * (u - p[0]) / (q[0] - p[0]) for p, q in zip(MASK, MASK[1:]) if p[0] <= u <= q[0]), 30)
        return soft("shiba_cream" if v < low else "shiba_fur", n, 0.7, -0.6)
    return skin(blobs, HEAD, [(0, 1), (11, 6), (22, 12), (34, 16), (47, 20), (61, 22), (78, 22), (100, 18), (128, 12)], MASK, pick, 5.0)


def build_ears():
    """兜帽兩側頂出來的耳朵尖。"""
    bm = kit.new_bmesh()
    for s in (1, -1):
        base, tip = V(0.25 * s, 0.04, 1.58), V(0.36 * s, 0.02, 1.765)
        a, b = V(0.17 * s, 0.02, 1.64), V(0.40 * s, 0.05, 1.47)
        front, back = base + V(0, -0.1, 0.03), base + V(0, 0.1, 0.03)
        quad = [bm.verts.new(p) for p in (a, front, b, back, tip)]
        for i in range(4):
            tri = (quad[i], quad[(i + 1) % 4], quad[4])
            face(bm, tri if s < 0 else tuple(reversed(tri)), "shiba_fur")
        face(bm, quad[:4] if s > 0 else list(reversed(quad[:4])), "shiba_fur")
    return bm


def on_face(tree, x, z, lift):
    hit, normal, _, _ = tree.ray_cast(V(x, -2, z), V(0, 1, 0))
    return hit + V(0, -lift, 0)


def patch(tree, outline, lift, cell, depth=0.02):
    """貼著臉的一片薄板（眼睛、眼皮、腮紅）：外框投影到臉上，往裡補厚度。"""
    bm = kit.new_bmesh()
    c = (sum(p[0] for p in outline) / len(outline), sum(p[1] for p in outline) / len(outline))
    mid = bm.verts.new(on_face(tree, *c, lift * 1.6))
    rim = [bm.verts.new(on_face(tree, x, z, lift)) for x, z in outline]
    back = [bm.verts.new(v.co + V(0, depth + lift, 0)) for v in rim]
    n = len(rim)
    for i in range(n):
        j = (i + 1) % n
        if callable(cell):
            name = cell((rim[i].co + rim[j].co) / 2)
        else:
            name = cell
        face(bm, (mid, rim[i], rim[j]), cell=name)
        face(bm, (rim[j], rim[i], back[i], back[j]), cell=name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    return bm


def oval(cx, cz, rx, rz, n=10, turn=0.0):
    return [(cx + math.cos(math.radians(turn + 360 * i / n)) * rx, cz + math.sin(math.radians(turn + 360 * i / n)) * rz) for i in range(n)]


# 眼睛的外框（x 往外側、z 往上，相對眼睛中心）
EYE_SHAPE = [(-0.053, -0.007), (-0.03, 0.024), (0.008, 0.035), (0.042, 0.021), (0.063, -0.009), (0.03, -0.03), (-0.019, -0.029)]
LID_TOP = 0.036                  # 眼皮的軸心：從眼睛上緣往下縮放


def build_eyes(tree):
    """跟草圖一樣簡單的小眼睛：深色的杏仁形，下緣透出幾片深棕切面，不做眼珠和反光；眼皮照閉起來的樣子做，Unity 端縮放它（眨眼、打盹）。"""
    parts = {}
    for s, side in ((1, "L"), (-1, "R")):
        ex, ez = EYE.x * s, EYE.z
        eye = patch(tree, [(ex + x * s, ez + z) for x, z in EYE_SHAPE], 0.008, "dark.d")
        merge(eye, patch(tree, [(ex + x * 0.64 * s, ez + z * 0.58 - 0.007) for x, z in EYE_SHAPE], 0.012, lambda p: "dark.m" if p.z > ez - 0.004 else "bark.d" if abs(p.x - ex) > 0.012 else "bark.m"))
        lid = patch(tree, [(ex + (x * 1.16) * s, ez + z * 1.2 + 0.002) for x, z in EYE_SHAPE], 0.02, "shiba_fur.m", 0.024)
        # 睫毛：眼皮下緣一條往下彎的線，閉眼時是笑笑的「‿」
        low = sorted((p for p in EYE_SHAPE if p[1] <= 0.004), key=lambda p: p[0])
        kit.add_tube(lid, [on_face(tree, ex + x * 1.05 * s, ez + z * 0.9 - 0.004, 0.025) for x, z in low], [0.0035] + [0.0065] * (len(low) - 2) + [0.0035], sides=4, cell="dark.m")
        # 白眉：蓬蓬的三撮，內側高、往外垂下來，看起來和氣
        brow = kit.new_bmesh()
        for i, (x0, z0, xm, zm, x1, z1, w) in enumerate(((0.06, 1.545, 0.115, 1.542, 0.195, 1.505, 0.056), (0.066, 1.512, 0.135, 1.52, 0.222, 1.468, 0.058),
                                                        (0.115, 1.546, 0.19, 1.525, 0.262, 1.462, 0.054))):
            a = on_face(tree, x0 * s, z0, 0.012)
            m = on_face(tree, xm * s, zm, 0.03 + 0.005 * i)
            b = on_face(tree, x1 * s, z1, 0.03)
            tuft(brow, (a, a.lerp(m, 0.35) + V(0, -0.006, 0.005), m, b), (w * 0.3, w * 0.85, w, 0), 0.028, up=V(0, -1, 0.4), mix=(0.8, 0.2, 0.0))
        parts[side] = (eye, lid, brow)
    return parts


def build_nose(tree):
    """小圓鼻頭、往上彎的嘴、腮紅與嘴巴裡面。"""
    bm = kit.new_bmesh()
    tip = on_face(tree, 0, 1.352, 0.0)
    kit.add_icosphere(bm, 0.036, 1, tuple(tip + V(0, -0.006, 0.004)), scale=(1.25, 0.8, 0.82), cell="dark.m")
    layer = kit._layer(bm)
    for f in bm.faces:
        f.normal_update()
        f[layer] = kit.cell_index("shield_face.l" if f.normal.z > 0.75 else "dark.m")
    # 嘴：鼻頭往下一小段，再往兩邊彎上去
    line = lambda pts, r0, r1: kit.add_tube(bm, [on_face(tree, x, z, 0.004) for x, z in pts], [r0 + (r1 - r0) * i / (len(pts) - 1) for i in range(len(pts))], sides=4, cell="dark.m")  # noqa: E731
    line([(0, 1.33), (0, 1.296)], 0.006, 0.006)
    for s in (1, -1):
        line([(0, 1.297), (0.026 * s, 1.283), (0.055 * s, 1.283), (0.083 * s, 1.298), (0.1 * s, 1.318)], 0.0065, 0.004)
        merge(bm, patch(tree, oval(0.225 * s, 1.328, 0.038, 0.023, 8), 0.004, "blush.m", 0.01))
    # 嘴巴裡面：貼在嘴底下的深色楔形，下巴張開才看得到
    kit.add_box(bm, (0.15, 0.17, 0.024), (0, -0.285, 1.252), cell="dark.d")
    return bm


def build_jaw():
    """下巴、舌頭與長鬍子：幾大撮疊成一整片，上寬下尖；張嘴時一起往下轉。"""
    bm = kit.new_bmesh()
    kit.add_box(bm, (0.16, 0.2, 0.05), (0, -0.27, 1.205), cell="shiba_cream.m")
    kit.add_box(bm, (0.105, 0.15, 0.016), (0, -0.29, 1.234), (4, 0, 0), cell="tongue.m")
    # (起點 x, y, z, 終點 x, y, z, 寬)：外側短、中間長
    locks = [(0.0, -0.33, 1.25, 0.0, -0.475, 0.665, 0.215)]
    for s in (1, -1):
        locks += [(0.065 * s, -0.32, 1.25, 0.07 * s, -0.465, 0.80, 0.18), (0.115 * s, -0.27, 1.25, 0.135 * s, -0.42, 0.93, 0.17),
                  (0.04 * s, -0.355, 1.245, 0.035 * s, -0.485, 0.93, 0.13)]
    for x0, y0, z0, x1, y1, z1, w in locks:
        n, pts, widths = 5, [], []
        sway = 0.012 * (1 if x0 > 0 else -1 if x0 < 0 else 0.6)
        for i in range(n):
            t = i / (n - 1)
            bulge = math.sin(math.pi * min(1, t * 1.25)) * 0.045
            pts.append((x0 + (x1 - x0) * t + sway * math.sin(t * math.pi * 1.6), y0 + (y1 - y0) * t - bulge, z0 + (z1 - z0) * t))
            widths.append(w * (0.6, 1.0, 0.95, 0.62, 0.0)[i])
        tuft(bm, pts, widths, 0.055, mix=(0.5, 0.45, 0.05))
    return bm


def build_moustache(tree):
    """兩撇胖胖的鬍子：從嘴角兩側往外、往下垂，尾端微微翹起來。"""
    bm = kit.new_bmesh()
    for s in (1, -1):
        a = on_face(tree, 0.045 * s, 1.266, 0.006)
        tuft(bm, (a, (0.105 * s, -0.40, 1.262), (0.158 * s, -0.40, 1.19), (0.17 * s, -0.41, 1.09), (0.205 * s, -0.42, 1.015)),
             (0.04, 0.078, 0.082, 0.058, 0), 0.038, mix=(0.8, 0.2, 0.0))
    return bm


ROBE_MIX = (0.2, 0.5, 0.3)
# 兜帽的一圈圈（x ≥ 0 的半邊，從帽尖往下到領口）：前緣 → 後腦
HOOD_ANGLES = 9
HOOD = [
    # (前後位置 y, [(x, z) ...])
    ((-0.345, -0.30, -0.27, -0.255, -0.25, -0.25, -0.26, -0.28, -0.30), [(0, 1.705), (0.125, 1.625), (0.245, 1.525), (0.32, 1.40), (0.325, 1.27), (0.285, 1.15), (0.2, 1.07), (0.1, 1.035), (0, 1.025)]),
    ((-0.42, -0.35, -0.30, -0.27, -0.26, -0.27, -0.29, -0.32, -0.34), [(0, 1.80), (0.145, 1.675), (0.29, 1.55), (0.385, 1.40), (0.40, 1.24), (0.37, 1.09), (0.27, 0.99), (0.13, 0.95), (0, 0.94)]),
    ((-0.22, -0.19, -0.15, -0.12, -0.10, -0.10, -0.12, -0.14, -0.15), [(0, 1.80), (0.165, 1.70), (0.33, 1.585), (0.43, 1.42), (0.45, 1.24), (0.43, 1.08), (0.33, 0.98), (0.17, 0.95), (0, 0.94)]),
    ((0.02, 0.03, 0.05, 0.06, 0.07, 0.07, 0.07, 0.07, 0.07), [(0, 1.775), (0.165, 1.695), (0.335, 1.59), (0.425, 1.42), (0.44, 1.24), (0.43, 1.09), (0.33, 0.99), (0.17, 0.97), (0, 0.97)]),
    ((0.25, 0.25, 0.24, 0.23, 0.23, 0.24, 0.24, 0.24, 0.24), [(0, 1.70), (0.135, 1.63), (0.27, 1.52), (0.345, 1.37), (0.36, 1.21), (0.35, 1.08), (0.26, 1.0), (0.13, 0.98), (0, 0.98)]),
    ((0.42, 0.415, 0.39, 0.37, 0.35, 0.34, 0.33, 0.33, 0.33), [(0, 1.61), (0.075, 1.56), (0.16, 1.46), (0.215, 1.33), (0.235, 1.2), (0.23, 1.09), (0.18, 1.02), (0.09, 1.0), (0, 1.0)]),
]


HOOD_SAG = [(0, 0.505, 1.475), (0.06, 0.50, 1.44), (0.12, 0.48, 1.37), (0.16, 0.455, 1.28), (0.175, 0.44, 1.19),
            (0.165, 0.435, 1.11), (0.125, 0.435, 1.06), (0.065, 0.44, 1.04), (0, 0.44, 1.035)]


def build_hood():
    """尖頂兜帽：前緣有厚度、裡面是暗色襯裡；後腦往後收成一點。"""
    reseed(2258)
    bm = kit.new_bmesh()
    r = random.Random(7)
    rings = []
    for k, (ys, half) in enumerate(HOOD):
        ring = {}
        for i, ((x, z), y) in enumerate(zip(half, ys)):
            j = V(0 if x == 0 else r.uniform(-1, 1) * 0.012, r.uniform(-1, 1) * 0.014, r.uniform(-1, 1) * 0.01) * (0 if k == 0 else 1)
            for s in ((1,) if x == 0 else (1, -1)):
                wob = V(r.uniform(-1, 1), r.uniform(-1, 1), r.uniform(-1, 1)) * (0.006 if k else 0)
                ring[(i, s)] = bm.verts.new(V(x * s, y, z) + V(j.x * s, j.y, j.z) + wob)
                if x == 0:
                    ring[(i, -1)] = ring[(i, 1)]
        rings.append(ring)
    n = HOOD_ANGLES

    def quad(a, b, c, d, group="robe_red", cell=None):
        vs = [a, b, c, d]
        uniq = list(dict.fromkeys(vs))
        if len(uniq) < 3:
            return
        if len(uniq) == 3 or r.random() < 0.5:
            tris = [uniq] if len(uniq) == 3 else [(a, b, c), (a, c, d)]
        else:
            tris = [(a, b, d), (b, c, d)]
        for t in tris:
            face(bm, t, group, cell, ROBE_MIX)
    for k in range(len(rings) - 1):
        for i in range(n - 1):
            for s in (1, -1):
                a, b, c, d = rings[k][(i, s)], rings[k][(i + 1, s)], rings[k + 1][(i + 1, s)], rings[k + 1][(i, s)]
                quad(*((a, b, c, d) if s > 0 else (d, c, b, a)), cell="cloth_red.d" if k == 0 else None)
    # 後腦鼓起來的布垂成一個軟尖角：下半面要接近垂直，往內收的話整片背光會像破洞
    sag = {}
    for i, (x, y, z) in enumerate(HOOD_SAG):
        for s in ((1,) if x == 0 else (1, -1)):
            sag[(i, s)] = bm.verts.new((x * s + r.uniform(-1, 1) * 0.01, y + r.uniform(-1, 1) * 0.012, z + r.uniform(-1, 1) * 0.008))
            if x == 0:
                sag[(i, -1)] = sag[(i, 1)]
    tip = bm.verts.new((0.015, 0.565, 1.235))
    last = rings[-1]
    for i in range(n - 1):
        for s in (1, -1):
            a, b, c, d = last[(i, s)], last[(i + 1, s)], sag[(i + 1, s)], sag[(i, s)]
            quad(*((a, b, c, d) if s > 0 else (d, c, b, a)))
            tri = (sag[(i, s)], sag[(i + 1, s)], tip)
            face(bm, tri if s > 0 else tuple(reversed(tri)), "robe_red", mix=(0.45, 0.5, 0.05))
    # 襯裡：前緣往裡縮到臉旁邊的暗色圈（臉與兜帽之間不會看穿）
    inner = {}
    for i, ((x, z), y) in enumerate(zip(HOOD[0][1], HOOD[0][0])):
        for s in ((1,) if x == 0 else (1, -1)):
            inner[(i, s)] = bm.verts.new((x * 0.8 * s, y + 0.2, 1.36 + (z - 1.36) * 0.84))
            if x == 0:
                inner[(i, -1)] = inner[(i, 1)]
    for i in range(n - 1):
        for s in (1, -1):
            a, b, c, d = inner[(i, s)], inner[(i + 1, s)], rings[0][(i + 1, s)], rings[0][(i, s)]
            quad(*((a, b, c, d) if s > 0 else (d, c, b, a)), cell="robe_red.d")
    # 兜帽上的葉子：左右各一串往後貼
    for s in (1, -1):
        for (x, y, z), (dx, dy, dz), size in (((0.27, -0.27, 1.63), (0.5, 0.5, -0.55), 0.15), ((0.35, -0.22, 1.52), (0.35, 0.65, -0.35), 0.16),
                                              ((0.24, -0.16, 1.71), (0.55, 0.7, -0.2), 0.14), ((0.41, -0.2, 1.4), (0.15, 0.5, -0.8), 0.13)):
            if s < 0 and size == 0.13:
                continue
            leaf(bm, V(x * s, y, z) + V(0.012 * s, 0, 0.01), V(dx * s, dy, dz), V(s, -0.3, 0.6), size * rng.uniform(0.9, 1.15), size * 0.62)
    return bm


CAPE_COLUMNS, CAPE_ROWS = 34, 7


def fold_at(a):
    """斗篷的皺摺：−1（凹）到 1（凸）；形狀與深淺都用它，陰影裡才看得出是布。"""
    return math.sin(a * 6.5 + 0.7) * 0.6 + math.sin(a * 11 + 2.1) * 0.4


def cape_point(u, v, r, rough=1.0):
    """斗篷表面：u −1 → 1 從右前緣繞過背後到左前緣，v 0 → 1 從肩線到下擺。角度 0 = 背後（+Y），正值往 +X。"""
    open_top, open_low = 158, 136        # 前緣的角度：領口幾乎合起來、下擺往兩邊敞開
    a = math.radians(u * (open_top + (open_low - open_top) * min(1, v * 1.35)))
    grow = v ** 0.72
    rx = 0.27 + 0.42 * grow
    ry = 0.25 + 0.31 * grow
    k = 1 + rough * 0.105 * v * fold_at(a)
    x, y = math.sin(a) * rx * k, 0.05 + math.cos(a) * ry * k
    z = CAPE_TOP - v * 0.83 - 0.05 * math.cos(a) * v     # 背後略長
    j = 0.012 * rough * min(1, v * 3)
    return V(x + r.uniform(-j, j), y + r.uniform(-j, j), z + r.uniform(-j, j))


def build_cape():
    """長斗篷：背後與兩側的皺摺、撕成一條條的下擺，裡面一層暗色；下背有金色的符記。"""
    bm = kit.new_bmesh()
    r = random.Random(19)
    outer = []
    for i in range(CAPE_COLUMNS + 1):
        u = i / CAPE_COLUMNS * 2 - 1
        col = []
        # 下擺：一長一短的尖角
        tail = (0.0, 0.13, 0.03, 0.17, 0.05, 0.11)[i % 6] * r.uniform(0.75, 1.15)
        for j in range(CAPE_ROWS + 1):
            v = j / CAPE_ROWS
            p = cape_point(u, v, r)
            if j == CAPE_ROWS:
                p.z = max(0.075, p.z + 0.1 - tail)
            elif j == CAPE_ROWS - 1:
                p.z += 0.045
            col.append(p)
        outer.append(col)
    top = [[bm.verts.new(p) for p in col] for col in outer]
    axis = lambda p: V(-p.x, 0.05 - p.y, 0).normalized()  # noqa: E731
    under = [[bm.verts.new(p + axis(p) * 0.022) for p in col] for col in outer]
    for i in range(CAPE_COLUMNS):
        for j in range(CAPE_ROWS):
            a, b, c, d = (i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)
            tris = ((a, b, c), (a, c, d)) if (i + j) % 2 else ((a, b, d), (b, c, d))
            for t in tris:
                f = face(bm, [top[p][q] for p, q in t], "robe_red")
                c = f.calc_center_median()
                depth = fold_at(math.atan2(c.x, c.y - 0.05)) + r.uniform(-0.28, 0.28) + (0.35 if j < 2 else 0)
                f[kit._layer(bm)] = kit.cell_index("robe_red.l" if depth > 0.5 else "robe_red.d" if depth < -0.62 else "robe_red.m")
                face(bm, [under[p][q] for p, q in reversed(t)], cell="robe_red.d" if (i + j) % 3 else "cloth_red.d")
        face(bm, (top[i][-1], under[i][-1], under[i + 1][-1]), cell="robe_red.d")
        face(bm, (top[i][-1], under[i + 1][-1], top[i + 1][-1]), cell="robe_red.d")
    for col, flip in ((0, False), (CAPE_COLUMNS, True)):
        for j in range(CAPE_ROWS):
            q = (top[col][j], under[col][j], under[col][j + 1], top[col][j + 1])
            face(bm, tuple(reversed(q)) if flip else q, cell="robe_red.l")
    # 符記：背後偏左下，菱形套菱形
    tree = BVHTree.FromBMesh(bm)

    def back(x, z):
        hit = tree.ray_cast(V(x, 3, z), V(0, -1, 0))[0]
        return hit + V(0, 0.008, 0)

    def stroke(p, q, width=0.011, steps=3):
        p, q = V(p[0], 0, p[1]), V(q[0], 0, q[1])
        side = (q - p).normalized().cross(V(0, 1, 0)) * width * 0.5
        rows = [(bm.verts.new(back(*(m + side).xz)), bm.verts.new(back(*(m - side).xz))) for m in (p.lerp(q, k / steps) for k in range(steps + 1))]
        for (a, b), (c, d) in zip(rows, rows[1:]):
            for t in ((a, b, d), (a, d, c)):
                f = face(bm, t, cell="gold.m")
                if f.normal.y < 0:
                    f.normal_flip()
    cx, cz = -0.1, 0.52
    big = [(cx, cz + 0.15), (cx + 0.07, cz + 0.02), (cx, cz - 0.12), (cx - 0.07, cz + 0.02)]
    small = [(cx, cz + 0.06), (cx + 0.032, cz), (cx, cz - 0.05), (cx - 0.032, cz)]
    for shape in (big, small):
        for a, b in zip(shape, shape[1:] + shape[:1]):
            stroke(a, b)
    return bm


def mantle_z(a):
    return 0.94 + 0.03 * math.cos(a)


def build_trim(cape):
    """斗篷外面的東西：肩上的短披肩（蓋住兜帽與斗篷的接縫）、繞肩的繩子、銅扣、垂下的繩頭、兩個皮袋、一圈葉子。"""
    bm = kit.new_bmesh()
    r = random.Random(23)
    # 短披肩：從領口往下的一圈，下緣參差
    n = 26
    rows = []
    for i in range(n + 1):
        u = 2 * i / n - 1
        col = []
        # 前面敞開：手臂從開口伸出來
        for rx, ry, z, spread in ((0.33, 0.30, 1.115, 166), (0.43, 0.385, 1.085, 160), (0.475, 0.43, 0.985, 146), (0.50, 0.455, 0.87 - (0.06 if i % 2 else 0.0), 134)):
            a = math.radians(spread * u)
            w = 1 + 0.035 * math.sin(a * 7 + 1)
            col.append(V(math.sin(a) * rx * w, 0.04 + math.cos(a) * ry * w, z) + V(*(r.uniform(-0.008, 0.008) for _ in range(3))))
        rows.append(col)
    out = [[bm.verts.new(p) for p in c] for c in rows]
    ins = [[bm.verts.new(p + V(-p.x, 0.04 - p.y, 0).normalized() * 0.02 - V(0, 0, 0.004)) for p in c] for c in rows]
    for i in range(n):
        for j in range(3):
            a, b, c, d = (i, j), (i, j + 1), (i + 1, j + 1), (i + 1, j)
            for t in (((a, b, c), (a, c, d)) if (i + j) % 2 else ((a, b, d), (b, c, d))):
                face(bm, [out[p][q] for p, q in t], "robe_red", mix=(0.32, 0.5, 0.18))
                face(bm, [ins[p][q] for p, q in reversed(t)], cell="robe_red.d")
        face(bm, (out[i][3], ins[i][3], ins[i + 1][3], out[i + 1][3]), cell="robe_red.d")

    def shoulder(deg, lift=0.0, dz=0.0):
        a = math.radians(deg)
        return V(math.sin(a) * (0.488 + lift), 0.04 + math.cos(a) * (0.443 + lift), mantle_z(a) + dz)
    # 繩子：繞著肩膀，前面收在銅扣
    cord(bm, [shoulder(d, 0.012, -0.01 + 0.012 * math.sin(d * 0.2)) for d in range(-146, 147, 12)], 0.021)
    # 銅扣（前右、背後偏左各一）：六角盤加放射的稜
    for deg, size in ((-146, 0.075), (22, 0.062)):
        c = shoulder(deg, 0.035)
        out_dir = V(c.x, c.y - 0.04, 0).normalized()
        rot = out_dir.to_track_quat("Z", "Y").to_matrix().to_4x4()
        m = Matrix.Translation(c) @ rot
        disc = kit.add_prism(bm, 6, size, 0.03, cell="bronze.d")[0]
        ring = []
        for k in range(6):
            p = V(math.cos(k * math.pi / 3) * size * 0.9, math.sin(k * math.pi / 3) * size * 0.9, 0.034)
            q = V(math.cos((k + 1) * math.pi / 3) * size * 0.9, math.sin((k + 1) * math.pi / 3) * size * 0.9, 0.034)
            ring += kit.add_tube(bm, (p, q), (size * 0.13,) * 2, sides=4, cell="bronze.l")[0]
            ring += kit.add_tube(bm, (p, V(0, 0, 0.042)), (size * 0.1,) * 2, sides=3, cell="gold.m")[0]
        bmesh.ops.transform(bm, matrix=m, verts=disc + ring)
    # 繩頭：從銅扣垂到肚子旁，尾端掛葉子
    knot = shoulder(-146, 0.04)
    for dx, dy, dz in ((0.03, -0.02, -0.34), (-0.05, -0.03, -0.26)):
        end = knot + V(dx, dy, dz)
        cord(bm, [knot, knot.lerp(end, 0.35) + V(0, -0.03, 0), knot.lerp(end, 0.7) + V(0.01, -0.03, 0), end], 0.014, sides=4)
        for k in range(3):
            leaf(bm, end + V(0, -0.01, 0.03 * k), V(rng.uniform(-0.6, 0.6), -0.25, -1), V(0, -1, 0), 0.13, 0.075)
    # 皮袋：右前、左後
    for deg, drop, size in ((-118, 0.19, 0.075), (68, 0.21, 0.082)):
        top = shoulder(deg, 0.03)
        c = top + V(math.sin(math.radians(deg)) * 0.09, math.cos(math.radians(deg)) * 0.08, -drop)
        cord(bm, [top, top.lerp(c, 0.5) + V(0, 0, 0.01), c + V(0, 0, size * 1.0)], 0.012, sides=4)
        _, faces = kit.add_icosphere(bm, size, 1, tuple(c), scale=(1, 1, 1.22), cell="leather.m", jitter=0.07, rng=rng)
        color(bm, lambda p, nrm: ("leather", (0.3, 0.5, 0.2)), faces)
        kit.add_prism(bm, 6, size * 0.42, 0.03, tuple(c + V(0, 0, size * 1.0)), cell="rope.d", radius_top=size * 0.55)
        d = V(math.sin(math.radians(deg)), math.cos(math.radians(deg)), 0)
        side = d.cross(V(0, 0, 1))
        mark = [c + d * size * 1.04 + side * x * size + V(0, 0, z * size) for x, z in ((0, 0.55), (0.32, 0), (0, -0.5), (-0.32, 0))]
        for p, q in zip(mark, mark[1:] + mark[:1]):
            kit.add_tube(bm, (p, q), (0.005, 0.005), sides=3, cell="gold.m")
    # 葉子：沿著繩子往下垂，肩頭與背後最密
    for i in range(30):
        deg = -138 + 280 * (i + 0.5) / 30 + rng.uniform(-4, 4)
        if abs(deg) > 138 and i % 2:
            continue
        a = math.radians(deg)
        d = V(math.sin(a), math.cos(a), 0)
        tilt = rng.uniform(0.25, 0.6)
        size = rng.uniform(0.12, 0.175)
        leaf(bm, shoulder(deg, 0.02, rng.uniform(-0.02, 0.015)), V(0, 0, -1) + d * tilt + d.cross(V(0, 0, 1)) * rng.uniform(-0.55, 0.55), d, size, size * 0.62)
    for deg in (22, 27, 17):  # 背後銅扣底下的長葉串
        for k in range(3):
            p = shoulder(deg, 0.05, -0.05 - 0.085 * k)
            leaf(bm, p, V((deg - 22) * 0.07, 0.25, -1), V(0, 1, 0), 0.15, 0.085)
    return bm


# ---------------------------------------------------------------- 手杖與提燈

STAFF = [(-0.47, -0.40, 0.0), (-0.505, -0.375, 0.32), (-0.485, -0.35, 0.62), (-0.50, -0.36, 0.93), (-0.535, -0.365, 1.25), (-0.565, -0.36, 1.55),
         (-0.635, -0.36, 1.82), (-0.665, -0.36, 2.02), (-0.60, -0.36, 2.2), (-0.46, -0.36, 2.265), (-0.35, -0.36, 2.18), (-0.345, -0.36, 2.04)]
STAFF_R = [0.046, 0.056, 0.05, 0.05, 0.058, 0.066, 0.083, 0.092, 0.09, 0.078, 0.055, 0.0]


def build_staff():
    """彎頭的木杖：一根主幹加一條纏上去的藤，彎頭往裡勾，外側伸出掛燈的枝。"""
    reseed(2312)
    bm = kit.new_bmesh()
    pts = [V(*p) for p in STAFF]
    _, faces = kit.add_tube(bm, pts, STAFF_R, sides=6, cell="bark.m", jitter=0.12, rng=rng)
    vine = []
    for i in range(len(pts) * 2 - 5):
        t = i / 2
        k = int(t)
        c = pts[k].lerp(pts[min(k + 1, len(pts) - 1)], t - k)
        rad = STAFF_R[k] * 0.95 + 0.006
        ang = i * 1.15
        vine.append(c + V(math.cos(ang) * rad, math.sin(ang) * rad, 0))
    _, vf = kit.add_tube(bm, vine, [0.022] * (len(vine) - 1) + [0.0], sides=4, cell="bark.m", jitter=0.1, rng=rng)
    hook = [(-0.64, -0.36, 1.86), (-0.73, -0.36, 1.965), (LANTERN.x - 0.005, -0.36, 1.965), (LANTERN.x - 0.03, -0.36, 1.925)]
    _, hf = kit.add_tube(bm, hook, (0.05, 0.036, 0.026, 0.0), sides=5, cell="bark.m", jitter=0.1, rng=rng)
    color(bm, lambda c, n: ("bark", (0.35, 0.45, 0.2)), faces + hf)
    color(bm, lambda c, n: ("bark", (0.1, 0.45, 0.45)), vf)
    for base, d in (((-0.60, -0.36, 2.2), (-1, -0.2, 0.35)), ((-0.62, -0.37, 2.19), (-0.8, 0.3, 0.9)), ((-0.345, -0.36, 2.1), (0.9, -0.2, -0.3)),
                    ((-0.36, -0.37, 2.08), (0.3, -0.2, -1)), ((-0.72, -0.36, 1.97), (-0.5, -0.4, 1)), ((-0.66, -0.37, 2.0), (-1, -0.1, 0.15)),
                    ((-0.585, -0.36, 1.62), (1, -0.4, 0.35)), ((-0.56, -0.38, 1.5), (0.8, -0.3, -0.7)), ((-0.6, -0.36, 1.72), (-1, -0.3, -0.35)),
                    ((-0.50, -0.38, 0.68), (0.8, -0.4, -0.6))):
        leaf(bm, V(*base), V(*d), V(0, -1, 0.3), rng.uniform(0.13, 0.18), 0.095)
    return bm


def build_lantern():
    """六角提燈：吊環、尖頂、六根柱、發光的玻璃、底盤。原點在吊環。"""
    bm = kit.new_bmesh()
    x, y, z = LANTERN
    kit.add_tube(bm, [(x + math.cos(a) * 0.026, y, z - 0.03 + math.sin(a) * 0.03) for a in [k * math.pi / 3 for k in range(7)]], [0.007] * 7, sides=4, cell="iron.d")
    kit.add_tube(bm, [(x, y, z - 0.055), (x, y, z - 0.1)], [0.009] * 2, sides=4, cell="iron.d")
    layer = kit._layer(bm)
    for f in kit.add_prism(bm, 6, 0.12, 0.085, (x, y, z - 0.18), radius_top=0.022, cell="iron.m")[1]:
        f.normal_update()
        f[layer] = kit.cell_index(rng.choice(("bark_dark.l", "leather.m", "leather.d")) if f.normal.z > -0.5 else "bark_dark.m")
    glass = kit.add_prism(bm, 6, 0.07, 0.15, (x, y, z - 0.33), radius_top=0.078, cell="crack.m")[1]
    for i, f in enumerate(glass):
        f[layer] = kit.cell_index(("crack.l", "lantern.m")[i % 2])
    for k in range(6):
        a = k * math.pi / 3
        p = V(x + math.cos(a) * 0.074, y + math.sin(a) * 0.074, z - 0.335)
        kit.add_tube(bm, (p, p + V(math.cos(a) * 0.01, math.sin(a) * 0.01, 0.16)), (0.011, 0.011), sides=4, cell="bark_dark.m")
    kit.add_prism(bm, 6, 0.045, 0.045, (x, y, z - 0.405), radius_top=0.1, cell="bark_dark.l")
    kit.add_prism(bm, 6, 0.1, 0.022, (x, y, z - 0.36), cell="bark_dark.m")
    kit.add_prism(bm, 5, 0.03, 0.035, (x, y, z - 0.405), (180, 0, 0), radius_top=0.0, cell="bark_dark.m")
    return bm


# ---------------------------------------------------------------- 組裝

def build():
    col = kit.begin(NAME)
    objs = {}

    def add(name, bm, origin=(0, 0, 0)):
        obj = kit.make_object(name, bm, col, origin)
        kit.finalize(obj)
        objs[name] = obj

    cape = build_cape()
    add("Body", merge(build_body(), build_trim(cape)), WAIST)
    add("Cape", cape, WAIST)
    for s, side in ((1, "L"), (-1, "R")):
        add("Leg_" + side, build_leg(s), V(HIP.x * s, HIP.y, HIP.z))
    right, hand, upper, fore = build_arms()
    add("Arm_R", right, V(-SHOULDER.x, SHOULDER.y, SHOULDER.z))
    add("Arm_L", upper, SHOULDER)
    add("Fore_L", fore, ELBOW_L)

    head = build_head()
    tree = BVHTree.FromBMesh(head)
    eyes = build_eyes(tree)
    merge(head, build_nose(tree), build_ears(), build_moustache(tree), build_hood(), *(eye for eye, _, _ in eyes.values()))
    add("Head", head, NECK)
    for side, (_, lid, brow) in eyes.items():
        s = 1 if side == "L" else -1
        add("Lid_" + side, lid, on_face(tree, EYE.x * s, EYE.z + LID_TOP, 0.0))
        add("Brow_" + side, brow, on_face(tree, 0.07 * s, 1.525, 0.0))
    add("Jaw", build_jaw(), JAW)
    add("Staff", merge(build_staff(), hand), PAW_R)
    add("Lantern", build_lantern(), LANTERN)

    everything = list(objs.values())
    report = kit.check(everything, budget=(3000, 9000))
    report["objects"] = {k: v["tris"] for k, v in report.get("objects", {}).items()}
    report["sheet"] = kit.contact_sheet(everything, NAME, size=1800)
    report["blend"] = kit.save_blend(NAME)
    if "--no-export" not in sys.argv:
        report["fbx"] = kit.export_fbx(everything, f"Char/{NAME}.fbx")
    return report


result = build()
if bpy.app.background:
    import json
    print("RESULT " + json.dumps(result, ensure_ascii=False, default=str)[:1800])
