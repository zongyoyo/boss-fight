"""
墜月的血月 SM_BloodMoon（狂戰貓終結技）。直徑 1 m、中心在原點、正面朝 -Y；Unity 放大到 3–16 m。

部件：
- Moon_Shell_00..：月殼，沿裂縫線切成的板塊，各自封閉（有內側面），軸心在自己的中心，最後炸開時各飛各的。
- Moon_Crack_1..3：貼在月面上的發光裂縫，一組比一組遠、比一組寬，後一組蓋住前一組；第 3 組另有兩隻貓眼的豎瞳。
- Moon_Core：裡面的亮球。
- Moon_Ring_1..3：月亮後面的符文環（面朝 -Y 的單面薄片），拉米精靈體，字形外框在 env/lami_elf/glyphs.json。
正面的暗海是一張貓臉：海的外形是貓頭，兩個隕石坑是眼睛，裂縫從鼻子開始。

月面做法：板塊邊界、海岸線、隕石坑的圈都當成固定的折線，從背面極點投影到平面切三角形，再推回球面加高度，所以顏色的交界都是乾淨的折線。
加 -- --no-export 只出預覽圖。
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
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.geometry import delaunay_2d_cdt

_HERE = os.path.dirname(os.path.abspath(__file__))
_LIB = os.path.join(_HERE, "..", "..", "lib")
if _LIB not in sys.path:
    sys.path.insert(0, _LIB)
import lowpoly_kit as kit  # noqa: E402

importlib.reload(kit)

NAME = "SM_BloodMoon"
RADIUS = 0.5
THICK = 0.062      # 月殼厚度
GAP = 0.0028       # 板塊邊緣往內縮的距離（兩塊之間的縫是兩倍）
GROOVE = 0.005     # 板塊邊緣壓低，形成一道溝
SEA_DEPTH = 0.011
FACE_TILT = 7      # 貓臉歪一點，才像剛好長成這樣的月海
IMPACT = (0, -22)  # 裂縫的起點（貓的鼻子），以下位置都是（方位角, 仰角）度，方位角往右為正

# 隕石坑：(方位角, 仰角, 半徑)；前兩個是眼睛
CRATERS = [(-20, -9, 9.0), (19, -8, 7.8), (-60, -44, 14.0), (52, -50, 9.5), (-9, -66, 6.0), (62, 34, 15.0), (-66, 40, 9.5),
           (62, -14, 4.6), (27, -66, 3.8), (-58, -12, 4.0), (6, 27, 4.4), (128, -8, 15.0), (-128, 12, 17.0), (150, 48, 10.0)]
EYES = 2
SEAS = [
    [(2, -40), (-6, -48), (-15, -41), (-28, -40), (-30, -29), (-41, -23), (-37, -10), (-42, 4), (-34, 31), (-20, 12), (-11, 14), (-2, 6),
      (12, 12), (19, 9), (32, 28), (40, 8), (35, -4), (46, -15), (38, -24), (33, -40), (20, -38), (13, -47)],
    [(8, 38), (26, 44), (30, 62), (0, 70), (-24, 58), (-16, 42)],
    [(-78, -8), (-72, 14), (-88, 34), (-108, 38), (-112, 26), (-98, 4), (-96, -14)],
    [(98, 22), (120, 30), (138, 26), (134, 44), (108, 52), (94, 40)],
    [(100, -34), (134, -38), (150, -24), (166, -40), (140, -62), (104, -56)],
]
SEEDS = [(-21, -5), (21, -6), (0, 6), (-2, -62), (-68, -28), (66, -32), (-55, 28), (50, 24), (2, 52), (108, -14), (-112, -22), (105, 38), (-110, 42),
         (150, -48), (178, 2), (150, 62), (-90, -72), (60, -82)]

# (最遠, 起點寬, 末端寬)：最遠是離鼻子的距離（單位球上的弧長），寬度是公尺
CRACKS = [(0.52, 0.019, 0.012), (1.35, 0.022, 0.009), (9.0, 0.026, 0.0075)]

VERSES = ["血月升起", "石影可避", "月墜刀落"]
RING_Y, RING_IN, RING_OUT, LETTER = 0.1, 0.60, 0.75, 0.112
with open(os.path.join(_HERE, "..", "env", "lami_elf", "glyphs.json"), encoding="utf-8") as _f:
    GLYPHS = json.load(_f)


# ---------------------------------------------------------------- 球面

def at(az, el):
    az, el = math.radians(az), math.radians(el)
    return Vector((math.sin(az) * math.cos(el), -math.cos(az) * math.cos(el), math.sin(el)))


def flat(d):
    """從背面極點 +Y 投影到平面，正面在中間。"""
    return Vector((d.x, d.z)) / max(1 - d.y, 1e-6)


def round_(p):
    s = p.length_squared
    return Vector((2 * p.x, s - 1, 2 * p.y)) / (s + 1)


def frame(d):
    """球面上一點的（右, 上）切線。"""
    right = Vector((0, 0, 1)).cross(d)
    right = -right.normalized() if right.length > 1e-4 else Vector((1, 0, 0))
    if right.dot(Vector((-d.y, d.x, 0))) < 0:
        right = -right
    return right, d.cross(right).normalized() if d.cross(right).z >= 0 else -d.cross(right).normalized()


def walk(d, heading, length):
    return (d * math.cos(length) + heading * math.sin(length)).normalized()


def tilt_face(d):
    return Matrix.Rotation(math.radians(FACE_TILT), 3, at(0, -15)) @ d


def bands(a, b, rng, step, wobble):
    """a 到 b 的不規則折線。"""
    n = max(1, round(a.angle(b) / step))
    side = a.cross(b).normalized()
    return [a] + [(a.slerp(b, k / n) + side * rng.uniform(-1, 1) * wobble).normalized() for k in range(1, n)] + [b]


class Crater:
    def __init__(self, spec, rng, eye):
        self.d, self.a, self.eye = at(*spec[:2]), math.radians(spec[2]), eye
        if eye:
            self.d = tilt_face(self.d)
        self.right, self.up = frame(self.d)
        self.slant = math.radians(FACE_TILT * -1 + (30 if spec[0] > 0 else -30))  # 眼睛往鼻子斜下去
        self.p1, self.p2, self.turn = rng.uniform(0, 6), rng.uniform(0, 6), rng.uniform(0, 1)
        self.sides = 9 if eye else max(5, min(10, round(4 + math.degrees(self.a) * 0.42)))

    def reach(self, th):
        if self.eye:  # 橫的橢圓
            c, s = math.cos(th - self.slant), math.sin(th - self.slant)
            return self.a * 1.3 * 0.72 / math.hypot(0.72 * c, 1.3 * s)
        return self.a * (1 + 0.08 * math.sin(2 * th + self.p1) + 0.06 * math.sin(3 * th + self.p2))

    def ring(self, t, shift):
        out = []
        for k in range(self.sides):
            th = math.tau * (k + shift + self.turn) / self.sides
            out.append(walk(self.d, self.right * math.cos(th) + self.up * math.sin(th), self.reach(th) * t))
        return out

    def t(self, d):
        """0 = 中心、1 = 坑緣、1.4 = 外坡的腳。"""
        ang = self.d.angle(d)
        if ang > self.a * 2:
            return 9.0
        return ang / self.reach(math.atan2(d.dot(self.up), d.dot(self.right)))

    def height(self, t):
        rim, floor = 0.082 * self.a, -0.095 * self.a
        if t < 0.66:
            return floor
        return floor + (rim - floor) * (t - 0.66) / 0.34 if t < 1 else rim * max(0.0, 1.4 - t) / 0.4


def inside(poly, p):
    hit = False
    for a, b in zip(poly, poly[1:] + poly[:1]):
        if (a.y > p.y) != (b.y > p.y) and p.x < a.x + (b.x - a.x) * (p.y - a.y) / (b.y - a.y):
            hit = not hit
    return hit


def collapse_short(bm, dist):
    """把太短的邊收成一點，折線交叉處才不會有碎三角形。只收不會讓面重疊或翻面的邊。"""
    skip = set()
    while True:
        short = [e for e in bm.edges if e.calc_length() < dist and e not in skip]
        if not short:
            return
        e = min(short, key=lambda x: x.calc_length())
        a, b = e.verts
        near = [{x.other_vert(v) for x in v.link_edges} for v in (a, b)]
        co = (a.co + b.co).normalized()
        ok = len(near[0] & near[1]) == 2
        for f in {f for v in (a, b) for f in v.link_faces if not (a in f.verts and b in f.verts)}:
            p = [co if v in (a, b) else v.co for v in f.verts]
            ok = ok and (p[1] - p[0]).cross(p[2] - p[0]).normalized().dot(f.normal) > 0.5
        if ok:
            bmesh.ops.pointmerge(bm, verts=[a, b], merge_co=co)
            bm.normal_update()
            skip = {x for x in skip if x.is_valid}
        else:
            skip.add(e)


def build_surface(rng):
    """回傳單位球方向的 bmesh（面屬性：板塊編號）、隕石坑、海的平面外框。"""
    craters = [Crater(c, rng, i < EYES) for i, c in enumerate(CRATERS)]
    points, edges, walls = [], [], set()

    def chain(ds, closed, wall=False):
        start = len(points)
        points.extend(flat(d) for d in ds)
        n = len(ds)
        for k in range(n if closed else n - 1):
            if wall:
                walls.add(len(edges))
            edges.append((start + k, start + (k + 1) % n))

    # 板塊邊界：種子的球面 Voronoi
    hull = bmesh.new()
    for s in SEEDS:
        hull.verts.new(at(*s))
    bmesh.ops.convex_hull(hull, input=hull.verts[:])
    bmesh.ops.triangulate(hull, faces=hull.faces[:])
    hull.normal_update()
    corner = {f: (f.normal if f.normal.dot(f.calc_center_median()) > 0 else -f.normal).normalized() for f in hull.faces}
    for e in hull.edges:
        if len(e.link_faces) == 2:
            a, b = (corner[f] for f in e.link_faces)
            if a.angle(b) > 0.02:
                chain(bands(a, b, rng, 0.17, 0.045), False, True)
    hull.free()

    seas = []
    for i, sea in enumerate(SEAS):
        ds = [tilt_face(at(*p)) if i == 0 else at(*p) for p in sea]
        line = []
        for a, b in zip(ds, ds[1:] + ds[:1]):
            line += bands(a, b, rng, 0.2, 0.012 if i == 0 else 0.03)[:-1]
        seas.append([flat(d) for d in line])
        chain(line, True)
    for c in craters:
        for t, shift in ((1.4, 0), (1.0, 0.5), (0.66, 0)):
            chain(c.ring(t, shift), True)

    fixed = [round_(p) for p in points]
    extra = []
    for k in range(9):  # 背面極點外圍一圈，讓平面的外框是圓的
        a = math.tau * k / 9
        extra.append(Vector((math.sin(a) * 0.24, 1, math.cos(a) * 0.24)).normalized())
    for _ in range(9000):
        z, a = rng.uniform(-1, 1), rng.uniform(0, math.tau)
        d = Vector((math.cos(a) * math.sqrt(1 - z * z), math.sin(a) * math.sqrt(1 - z * z), z))
        near = 0.19 + 0.11 * max(0.0, d.y)
        if d.y > 0.965 or any(c.t(d) < 1.42 for c in craters):
            continue
        if min(d.angle(q) for q in fixed) > near * 0.72 and all(d.angle(q) > near for q in extra):
            extra.append(d)
    points += [flat(d) for d in extra]

    verts, es, tris, _, orig, _ = delaunay_2d_cdt(points, edges, [], 0, 1e-5)
    wall_keys = {tuple(sorted(e)) for e, src in zip(es, orig) if any(s in walls for s in src)}
    count = {}
    for t in tris:
        for k in range(3):
            key = tuple(sorted((t[k], t[(k + 1) % 3])))
            count[key] = count.get(key, 0) + 1
    pole = len(verts)
    tris = [tuple(t) for t in tris] + [(a, b, pole) for (a, b), n in count.items() if n == 1]
    bm = bmesh.new()
    plate = bm.faces.layers.int.new("plate")
    bv = [bm.verts.new(round_(p)) for p in verts] + [bm.verts.new((0, 1, 0))]
    by_edge, faces = {}, []
    for i, t in enumerate(tris):
        faces.append(bm.faces.new([bv[k] for k in t]))
        for k in range(3):
            by_edge.setdefault(tuple(sorted((t[k], t[(k + 1) % 3]))), []).append(i)
    ids, plates = [-1] * len(tris), 0
    for i in range(len(tris)):
        if ids[i] >= 0:
            continue
        stack, ids[i] = [i], plates
        while stack:
            t = tris[stack.pop()]
            for k in range(3):
                key = tuple(sorted((t[k], t[(k + 1) % 3])))
                for j in by_edge[key] if key not in wall_keys else ():
                    if ids[j] < 0:
                        ids[j] = ids[i]
                        stack.append(j)
        plates += 1
    for f, p in zip(faces, ids):
        f[plate] = p
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    if sum(f.normal.dot(f.calc_center_median()) for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces[:])
    bm.normal_update()
    collapse_short(bm, 0.055)
    return bm, plate, craters, seas


def in_sea(d, seas, grow=1.0):
    p = flat(d)
    for sea in seas:
        mid = sum(sea, Vector((0, 0))) / len(sea)
        if inside(sea, mid + (p - mid) * grow):
            return True
    return False


def surface_radius(d, craters, seas):
    r = RADIUS + 0.004 * math.sin(d.x * 5 + 1) * math.sin(d.z * 4 + d.y * 3) + 0.003 * math.sin(d.x * 9 - d.z * 7 + 2)
    if in_sea(d, seas, 1.05):
        r -= SEA_DEPTH
    return r + sum(c.height(c.t(d)) for c in craters)


def surface_cell(d, craters, seas):
    sea = in_sea(d, seas)
    for c in craters:
        t = c.t(d)
        if t < 0.68:
            return "storm_dark.m" if c.eye else "storm_fur.d"
        if t < 1.0:
            return "stone.m"
        if t < 1.36:
            return "storm_fur.l" if c.eye else "beard.m"
    if sea:
        return "storm_fur.m"
    # 高地分兩大片：一片稍暗，月面才不會只有一個顏色
    return "stone.m" if math.sin(d.x * 2.3 + d.z * 1.9 + 0.6) + 0.5 * math.sin(d.z * 5 - d.x * 3) < -0.45 else "stone.l"


# ---------------------------------------------------------------- 月殼

def build_shell(surf, plate, craters, seas, rng):
    """每塊：外面、斷面、往內凹的內側（從中心放射的三角形）。"""
    radius = {v: surface_radius(v.co.normalized(), craters, seas) for v in surf.verts}
    groups = {}
    for f in surf.faces:
        groups.setdefault(f[plate], []).append(f)
    out = []
    for faces in groups.values():
        bm, mine = kit.new_bmesh(), set(faces)
        rim = [(e.verts[0], e.verts[1]) for f in faces for e in f.edges if any(g not in mine for g in e.link_faces)]
        edge_verts = {v for e in rim for v in e}
        outer, inner = {}, {}
        for v in {v for f in faces for v in f.verts}:
            p, r = v.co.normalized(), radius[v]
            if v in edge_verts:
                local = [f.calc_center_median() for f in v.link_faces if f in mine]
                pull = sum(local, Vector()) / len(local) - p
                p, r = (p + pull.normalized() * GAP / RADIUS).normalized(), r - GROOVE
                inner[v] = bm.verts.new(p * (RADIUS - THICK - rng.uniform(0, 0.012)))
            outer[v] = bm.verts.new(p * r)
        for f in faces:
            kit._paint_faces(bm, [bm.faces.new([outer[v] for v in f.verts])], surface_cell(f.calc_center_median().normalized(), craters, seas))
        mid = sum((v.co for v in inner.values()), Vector()) / len(inner)
        hub = bm.verts.new(mid.normalized() * (RADIUS - THICK - 0.008))
        for a, b in rim:
            kit._paint_faces(bm, [bm.faces.new((outer[a], outer[b], inner[b], inner[a]))], "storm_fur.m")
            kit._paint_faces(bm, [bm.faces.new((inner[a], inner[b], hub))], "storm_dark.l")
        out.append((bm, sum((v.co for v in bm.verts), Vector()) / len(bm.verts)))
    out.sort(key=lambda item: item[1].y)  # 正面的編號在前
    return out


# ---------------------------------------------------------------- 裂縫

class Cracks:
    def __init__(self, surf, plate, craters, seas):
        self.craters = craters
        verts = list(surf.verts)
        order = {v: i for i, v in enumerate(verts)}
        self.tree = BVHTree.FromPolygons([v.co.normalized() * surface_radius(v.co.normalized(), craters, seas) for v in verts],
                                         [[order[v] for v in f.verts] for f in surf.faces])
        self.links = {}
        for e in surf.edges:
            if len({f[plate] for f in e.link_faces}) > 1:
                a, b = e.verts
                self.links.setdefault(a, []).append(b)
                self.links.setdefault(b, []).append(a)
        nose = tilt_face(at(*IMPACT))
        self.root = min((v for v in self.links if len(self.links[v]) > 2), key=lambda v: (v.co - nose).length)
        self.far, todo = {self.root: 0.0}, [self.root]
        while todo:
            v = min(todo, key=self.far.get)
            todo.remove(v)
            for w in self.links[v]:
                far = self.far[v] + (w.co - v.co).length
                if far < self.far.get(w, 99) - 1e-6:
                    self.far[w] = far
                    todo.append(w)

    def ground(self, d, lift):
        hit = self.tree.ray_cast(d * 2, -d)[0]
        return d * ((hit.length if hit else RADIUS) + lift)

    def ribbon(self, bm, line, widths, lift, rng, rough=True):
        """line 是方向的清單、widths 是每點的寬度（公尺，0 = 收成尖）；左右的寬度不一樣，像劈開的而不是畫的。"""
        ds, ws = [], []
        for k, (d, w) in enumerate(zip(line, widths)):
            if k and ds[-1].angle(d) > 0.09:
                ds.append((ds[-1] + d).normalized())
                ws.append((ws[-1] + w) / 2 * (rng.uniform(0.75, 1.0) if rough else 1.0))
            ds.append(d.normalized())
            ws.append(w)
        sides = []
        for k, d in enumerate(ds):
            along = ds[min(k + 1, len(ds) - 1)] - ds[max(k - 1, 0)]
            across = d.cross(along).normalized()
            if ws[k] < 1e-4:
                sides.append([bm.verts.new(self.ground(d, lift))] * 2)
                continue
            left = rng.uniform(0.38, 0.62) if rough else 0.5
            sides.append([bm.verts.new(self.ground((d + across * s * ws[k] / RADIUS).normalized(), lift)) for s in (left, left - 1)])
        for (a, b), (c, e) in zip(sides, sides[1:]):
            loop = list(dict.fromkeys((a, b, e, c)))
            if len(loop) > 2:
                f = bm.faces.new(loop)
                f.normal_update()
                if f.normal.dot(f.calc_center_median()) < 0:
                    f.normal_flip()

    def branch(self, bm, start, heading, width, steps, lift, rng):
        line, widths = [start], [width]
        for k in range(steps):
            heading = (heading - start * heading.dot(start)).normalized()
            turn = rng.choice((-1, 1)) * rng.uniform(0.25, 0.6)
            step = heading * math.cos(turn) + start.cross(heading) * math.sin(turn)
            start = walk(start, step, rng.uniform(0.075, 0.12) * (1 - 0.15 * k))
            if any(c.eye and c.t(start) < 1.1 for c in self.craters):
                break
            line.append(start)
            widths.append(width * (1 - (k + 1) / steps))
        if len(line) > 1:
            widths[-1] = 0
            self.ribbon(bm, line, widths, lift, rng)

    def build(self, index):
        reach, wide, thin = CRACKS[index]
        rng, bm, lift = random.Random(40), kit.new_bmesh(), 0.0045 + index * 0.0012
        end = min(reach, max(self.far.values()))

        def width(v):
            s = self.far[v] / end
            return (wide + (thin - wide) * min(1.0, s * 1.3)) * (min(1.0, (1 - s) * 2.5) if index < 2 else 1.0)

        # 板塊邊界：交叉點之間的一段段折線
        done = set()
        for v in self.links:
            if len(self.links[v]) == 2:
                continue
            for w in self.links[v]:
                if (v, w) in done:
                    continue
                line = [v, w]
                while len(self.links[line[-1]]) == 2:
                    line.append(next(n for n in self.links[line[-1]] if n is not line[-2]))
                done |= {(line[0], line[1]), (line[-1], line[-2])}
                if self.far[line[0]] > self.far[line[-1]]:
                    line.reverse()
                keep = []
                for a in line:
                    keep.append(a)
                    if self.far[a] >= reach:
                        break
                if self.far[keep[0]] < reach:
                    slim = 1.0 if self.root in (line[0], line[-1]) else rng.uniform(0.45, 1.0)  # 有粗有細，才不像足球的縫線
                    ws = [max(0.0, width(a)) * slim for a in keep]
                    if self.far[keep[-1]] >= reach:
                        ws[-1] = 0.0
                    self.ribbon(bm, [a.co.normalized() for a in keep], ws, lift, rng)
        # 岔進板塊的小裂縫；只長在前一組到不了的地方，鼻子附近才不會長成一團刺
        inner = CRACKS[index - 1][0] * 0.8 if index else 0.2
        for v in sorted(self.links, key=self.far.get):
            if v is self.root or len(self.links[v]) != 2 or not inner < self.far[v] < reach * 0.85 or v.co.y > 0.2 or rng.random() < 0.55:
                continue
            a, b = self.links[v]
            along = (a.co - b.co).normalized() * (1 if self.far[a] > self.far[b] else -1)
            out = v.co.cross(along) * rng.choice((-1, 1))
            self.branch(bm, v.co.normalized(), along * 0.6 + out, width(v) * 0.75, 3 if index else 2, lift, rng)
        # 撞擊點：放射的短裂縫與中間一塊
        root = self.root.co.normalized()
        right, up = frame(root)
        taken = [math.atan2((w.co - root).dot(up), (w.co - root).dot(right)) % math.tau for w in self.links[self.root]]
        taken.sort()
        for a, b in zip(taken, taken[1:] + [taken[0] + math.tau]) if index == 0 else ():
            th = (a + b) / 2 + rng.uniform(-0.15, 0.15)
            self.branch(bm, root, right * math.cos(th) + up * math.sin(th), wide * 0.75, 2, lift, rng)
        star = [walk(root, right * math.cos(t) + up * math.sin(t), wide * rng.uniform(0.75, 1.3) / RADIUS) for t in (math.tau * k / 7 for k in range(7))]
        bm.faces.new([bm.verts.new(self.ground(d, lift)) for d in star])
        if index == 2:
            for c in self.craters[:EYES]:
                up = (tilt_face(at(0, 60)) - c.d).cross(c.d).cross(c.d) * -1
                up.normalize()
                stops = [(-0.9, 0), (-0.45, 0.21), (0.0, 0.36), (0.45, 0.21), (0.9, 0)]
                self.ribbon(bm, [walk(c.d, up, s * c.a) for s, _ in stops], [w * c.a * RADIUS for _, w in stops], lift + 0.003, rng, False)
        for f in bm.faces:
            f.normal_update()
            if f.normal.dot(f.calc_center_median()) < 0:
                f.normal_flip()
        kit._paint_faces(bm, bm.faces[:], "magic_red.m")
        return bm


# ---------------------------------------------------------------- 符文環

def spot(deg, r):
    """正面看從正上方順時針 deg 度。"""
    a = math.radians(deg)
    return Vector((math.sin(a) * r, RING_Y, math.cos(a) * r))


def facing(bm, pts):
    f = bm.faces.new([bm.verts.new(p) for p in pts])
    f.normal_update()
    if f.normal.y > 0:
        f.normal_flip()


def build_ring(index):
    bm, start = kit.new_bmesh(), index * 120
    for r0, r1, a0, a1 in ((RING_OUT - 0.0095, RING_OUT, 5.5, 114.5), (RING_IN, RING_IN + 0.007, 6.5, 113.5)):
        n = 18
        for k in range(n):  # 兩頭收尖
            ends = [start + a0 + (a1 - a0) * j / n for j in (k, k + 1)]
            w = [0.15 if j in (0, n) else 1.0 for j in (k, k + 1)]
            c, h = (r0 + r1) / 2, (r1 - r0) / 2
            facing(bm, [spot(ends[0], c - h * w[0]), spot(ends[0], c + h * w[0]), spot(ends[1], c + h * w[1]), spot(ends[1], c - h * w[1])])
    mid = (RING_IN + RING_OUT) / 2
    for i, ch in enumerate(VERSES[index]):
        a = start + 60 + (i - 1.5) * 24
        up = spot(a, 1) - Vector((0, RING_Y, 0))
        up.y = 0
        if index == 1:
            up = -up  # 下面那一段的字頭朝圓心，正面看才是正的（由右往左讀）
        up.normalize()
        right, center = Vector((up.z, 0, -up.x)), spot(a, mid)
        loops = [[Vector(((x - 422.5) / 730, (y - 471.5) / 730)) * LETTER for x, y in loop] for loop in GLYPHS[ch]]
        points, edges = [], []
        for loop in loops:
            edges += [(len(points) + k, len(points) + (k + 1) % len(loop)) for k in range(len(loop))]
            points += loop
        points, _, tris, *_ = delaunay_2d_cdt(points, edges, [], 0, 1e-6)
        for t in tris:
            tri = [points[k] for k in t]
            c = sum(tri, Vector((0, 0))) / 3
            if sum(inside(loop, c) for loop in loops) % 2:
                facing(bm, [center + right * p.x + up * p.y for p in tri])
        if i:  # 字之間的菱形
            a -= 12
            facing(bm, [spot(a, mid + 0.012), spot(a + 1, mid), spot(a, mid - 0.012), spot(a - 1, mid)])
    # 兩段之間的彎月，開口朝順時針
    c, size, n = spot(start, mid), 0.046, 8
    tangent, out = spot(start + 90, 1) - Vector((0, RING_Y, 0)), spot(start, 1) - Vector((0, RING_Y, 0))
    rims = []
    for k in range(n + 1):
        a = math.radians(50 + 260 * k / n)
        p = tangent * math.cos(a) + out * math.sin(a)
        t = abs(k / n * 2 - 1)
        rims.append((c + p * size, c + p * size * (0.52 + 0.48 * t ** 2.2) + tangent * size * 0.0))
    for (a, b), (d, e) in zip(rims, rims[1:]):
        facing(bm, [q for q in dict.fromkeys(tuple(v) for v in (a, b, e, d))])
    kit._paint_faces(bm, bm.faces[:], "magic_red.m")
    return bm


# ---------------------------------------------------------------- 預覽

def shots(objs, col):
    """黑底、從前下方看：灰白完整、第二聲、第三聲、炸開。"""
    scene = kit.scene_of(col)
    old_engine = scene.render.engine
    extra = []
    cam_data = bpy.data.cameras.new("_Cam")
    cam_data.angle = math.radians(34)
    cam = bpy.data.objects.new("_Cam", cam_data)
    sun_data = bpy.data.lights.new("_Sun", "SUN")
    sun = bpy.data.objects.new("_Sun", sun_data)
    sun_data.energy = 2.6
    sun.rotation_euler = Vector((0.55, 0.62, -0.35)).to_track_quat("-Z", "Y").to_euler()
    for o in (cam, sun):
        scene.collection.objects.link(o)
        extra.append(o)
    world = scene.world or bpy.data.worlds.new("_World")
    scene.world = world
    world.use_nodes = True
    back = next((n for n in world.node_tree.nodes if n.type == "BACKGROUND"), None)
    if back:
        back.inputs[0].default_value, back.inputs[1].default_value = (0, 0, 0, 1), 0.0
    scene.camera = cam
    scene.render.engine = "BLENDER_EEVEE"
    size = 640
    scene.render.resolution_x = scene.render.resolution_y = size
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    base, glow = kit.palette_materials()

    def tone(color, hot):
        kit.palette_materials()
        nt = base.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        tex = next(n for n in nt.nodes if n.type == "TEX_IMAGE")
        mix = nt.nodes.new("ShaderNodeVectorMath")
        mix.operation = "MULTIPLY"
        mix.inputs[1].default_value = color
        nt.links.new(tex.outputs["Color"], mix.inputs[0])
        nt.links.new(mix.outputs[0], bsdf.inputs["Base Color"])
        nt.links.new(mix.outputs[0], bsdf.inputs["Emission Color"])
        bsdf.inputs["Emission Strength"].default_value = 0.13
        nt = glow.node_tree
        bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
        for link in list(bsdf.inputs["Emission Color"].links):
            nt.links.remove(link)
        bsdf.inputs["Emission Color"].default_value = (*hot, 1)

    def shoot(show, color, hot, below, explode=0.0, fov=34):
        tone(color, hot)
        cam_data.angle = math.radians(fov)
        a = math.radians(below)
        cam.location = Vector((0, -math.cos(a), -math.sin(a))) * 2.55
        cam.rotation_euler = (-cam.location).to_track_quat("-Z", "Y").to_euler()
        home = {o: o.location.copy() for o in objs}
        for o in objs:
            o.hide_render = not any(o.name.startswith(s) for s in show)
            if o.name.startswith("Moon_Shell"):
                o.location = home[o] + home[o].normalized() * explode
        path = os.path.join(kit.PREVIEW_DIR, f"_{NAME}_tmp.png")
        scene.render.filepath = path
        with bpy.context.temp_override(scene=scene):
            bpy.ops.render.render(write_still=True, scene=scene.name)
        for o in objs:
            o.hide_render, o.location = False, home[o]
        img = bpy.data.images.load(path)
        px = np.array(img.pixels[:], dtype=np.float32).reshape(size, size, 4)
        bpy.data.images.remove(img)
        os.remove(path)
        return px

    pale, red, hot = (1, 1, 1), (1.0, 0.10, 0.07), (3.0, 0.10, 0.05)
    shell = ["Moon_Shell", "Moon_Core"]
    tiles = [shoot(shell, pale, hot, 20, fov=33),
             shoot(shell + ["Moon_Ring_1", "Moon_Ring_2", "Moon_Crack_1", "Moon_Crack_2"], (1, 0.4, 0.33), hot, 20),
             shoot(shell + ["Moon_Ring", "Moon_Crack"], red, hot, 25),
             shoot(shell + ["Moon_Ring"], red, hot, 20, explode=0.25, fov=42)]
    sheet = np.vstack([np.hstack(tiles[2:]), np.hstack(tiles[:2])])
    out = os.path.join(kit.PREVIEW_DIR, f"{NAME}_sky.png")
    img = bpy.data.images.new("_sky", size * 2, size * 2, alpha=False)
    img.pixels.foreach_set(sheet.ravel())
    img.filepath_raw, img.file_format = out, "PNG"
    img.save()
    bpy.data.images.remove(img)
    for o in extra:
        bpy.data.objects.remove(o, do_unlink=True)
    scene.render.engine = old_engine
    kit.palette_materials()
    return out


def main():
    rng = random.Random(11)
    col = kit.begin(NAME)
    surf, plate, craters, seas = build_surface(rng)
    objs = []
    for i, (bm, origin) in enumerate(build_shell(surf, plate, craters, seas, rng)):
        objs.append(kit.finalize(kit.make_object(f"Moon_Shell_{i:02d}", bm, col, origin=origin)))
    cracks = Cracks(surf, plate, craters, seas)
    for i in range(3):
        objs.append(kit.finalize(kit.make_object(f"Moon_Crack_{i + 1}", cracks.build(i), col, recalc=False), recalc=False))
    surf.free()
    core = kit.new_bmesh()
    kit.add_icosphere(core, 0.405, subdivisions=2, cell="lightning.l", jitter=0.02, rng=rng)
    objs.append(kit.finalize(kit.make_object("Moon_Core", core, col)))
    for i in range(3):
        objs.append(kit.finalize(kit.make_object(f"Moon_Ring_{i + 1}", build_ring(i), col, recalc=False), recalc=False))
    report = kit.check(objs, budget=(3000, 5000))
    tris = {k: v["tris"] for k, v in report["objects"].items()}
    open_ = [k for k, v in report["objects"].items() if k.startswith(("Moon_Shell", "Moon_Core")) and not v["closed"]]
    print("RESULT", report["ok"], report["issues"], "tris", report["tris"], tris, "open", open_, "bbox", report["bbox_size"])
    if not report["ok"] or open_:
        print("NOT EXPORTED")
    kit.contact_sheet(objs, NAME, scale_ref=False)
    shots(objs, col)
    if "--no-export" not in sys.argv and report["ok"] and not open_:
        kit.export_fbx(objs, f"FX/{NAME}.fbx")
        kit.save_blend(NAME)


if __name__ in ("__main__", "<run_path>"):
    main()
