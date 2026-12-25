"""
毛皮角色共用的建模工具（村長、狂戰貓）：融合體外面照排好的點包一層皮（skin）、毛撮（tuft）、貼在臉上的薄片（patch）、大塊安靜的配色（soft）。
座標與 lowpoly_kit 相同：正面朝 −Y。
"""

import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import lowpoly_kit as kit  # noqa: E402


def V(*a):
    return Vector(a)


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


def merge(bm, *others):
    """把同一個軸心的零件併進 bm（同一個物件只畫一次）。"""
    for other in others:
        tmp = bpy.data.meshes.new("_t")
        other.to_mesh(tmp)
        other.free()
        bm.from_mesh(tmp)
        bpy.data.meshes.remove(tmp)
    return bm


def skin(blobs, center, rings, edge, pick, reach=6.0, seed=3, rear="shiba_fur.d"):
    """把 blobs 融合成光滑的形體，再從 center 往外射線取點，做成切面大小平均的低面數外皮。
    點用「離正前方幾度」的平面座標（u 往 +X、v 往上）；rings：[(離正前方幾度, 點數)]；edge：左右對稱的一條色塊邊界（u ≥ 0 的半邊），
    三角形的邊會沿著它走，兩塊顏色的交界才乾淨。pick(u, v, 法線) 回傳色票格子；rear 是正後方收尾那一圈的顏色。"""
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
        f[layer] = kit.cell_index(rear)
    return bm


def soft(group, n, up=0.62, down=-0.5):
    """大塊、安靜的顏色：只分朝上、側面、朝下（切面的明暗交給光照）。"""
    return f"{group}.{'l' if n.z > up else 'd' if n.z < down else 'm'}"


def soft_color(bm, pick):
    layer = kit._layer(bm)
    for f in bm.faces:
        f.normal_update()
        f[layer] = kit.cell_index(soft(pick(f.calc_center_median(), f.normal), f.normal))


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
