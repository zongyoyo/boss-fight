"""
森林的共用零件（競技場的撞牆圈 SM_Rim、扭曲巨樹 SM_Tree_Gnarled、入口 SM_Gate_Thorns，序章的聖地 SM_Grove）：平滑的彎曲路徑、長苔的樹皮管、
從根一路絞上樹幹的筋、被風扯破的樹冠、垂下的苔蘚、切割過的石塊、裂開的木刺。

風固定往 +X 吹：樹冠、細枝、垂苔都往 +X 偏，Builder 種樹時把 +X 轉到雨飄的方向，整片林子才會往同一邊倒。沒有風的地方 gust 給 0。
樹皮與葉子的色格是 BARK_CELLS、LEAF_CELLS（預設是暗林），別的森林在腳本開頭換掉。
"""
import math

from mathutils import Matrix, Vector

import lowpoly_kit as kit

WIND = Vector((1.0, 0.0, 0.0))
UP = Vector((0.0, 0.0, 1.0))
# 夜裡的場地很暗：朝上的面用亮一階的樹皮，輪廓才看得出來
BARK_CELLS = ("bark.m", "bark.d", "bark_dark.m")
LEAF_CELLS = ("pine.l", "pine.m", "pine.d")


def dir2(deg):
    a = math.radians(deg)
    return Vector((math.cos(a), math.sin(a), 0.0))


def curve(points, count):
    """通過每個控制點的平滑曲線（Catmull-Rom），平均取 count 點。"""
    pts = [Vector(p) for p in points]
    ext = [pts[0] * 2 - pts[1]] + pts + [pts[-1] * 2 - pts[-2]]
    out = []
    for i in range(count):
        u = i / (count - 1) * (len(pts) - 1)
        k = min(int(u), len(pts) - 2)
        t = u - k
        a, b, c, d = ext[k:k + 4]
        out.append(0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t ** 3))
    return out


def lerp_list(values, count):
    """把幾個關鍵值攤成 count 個（半徑用）。"""
    out = []
    for i in range(count):
        u = i / (count - 1) * (len(values) - 1)
        k = min(int(u), len(values) - 2)
        out.append(values[k] + (values[k + 1] - values[k]) * (u - k))
    return out


def paint(bm, faces, cell):
    layer = kit._layer(bm)
    for f in faces:
        f[layer] = kit.cell_index(cell)


def moss_tops(bm, faces, rng, chance, up=0.55):
    """朝上的面有些長苔。"""
    layer = kit._layer(bm)
    for f in faces:
        f.normal_update()
        if f.normal.z >= up and rng.random() < chance:
            f[layer] = kit.cell_index("moss.m" if rng.random() < 0.6 else "moss.d")


def bark(bm, rng, pts, radii, sides=7, moss=0.35, jitter=0.1):
    verts, faces = kit.add_tube(bm, pts, radii, sides=sides, cell=BARK_CELLS[1], jitter=jitter, rng=rng)
    layer = kit._layer(bm)
    for f in faces:
        f.normal_update()
        z = f.normal.z
        f[layer] = kit.cell_index(BARK_CELLS[0 if z > 0.3 else 2 if z < -0.35 else 1])
    if moss > 0:
        moss_tops(bm, faces, rng, moss)
    return verts, faces


def strand(bm, rng, spine, radii, angle, reach, twist, top, thickness, moss=0.35):
    """一條筋：從外面的地裡爬進來、貼上樹幹、繞著往上絞，最後收尖融進樹幹。spine／radii 是樹幹的路徑與半徑。"""
    d, r0 = dir2(angle), radii[1]
    base = spine[0]
    pts = [base + d * reach * 1.25 - UP * 0.35, base + d * reach * 0.8 + UP * 0.12, base + d * (r0 + (reach - r0) * 0.28) + UP * r0 * 0.55]
    size = [thickness * 0.35, thickness * 0.7, thickness * 1.05]
    last = max(2, int((len(spine) - 1) * top))
    for i in range(1, last + 1):
        t = i / last
        a = angle + twist * t
        pts.append(spine[i] + dir2(a) * radii[i] * 0.82)
        size.append(thickness * (1.0 - 0.85 * t))
    size[-1] = 0.0
    return bark(bm, rng, pts, size, sides=5, moss=moss, jitter=0.12)


def drape(bm, rng, top, length=None):
    """垂下的苔蘚，被風往 +X 帶。"""
    length = length or rng.uniform(0.6, 1.5)
    pts = [top, top + WIND * length * 0.16 - UP * length * 0.5, top + WIND * length * 0.42 - UP * length]
    kit.add_tube(bm, pts, [0.1, 0.07, 0.0], sides=3, cell="moss.d" if rng.random() < 0.75 else "moss.m", jitter=0.1, rng=rng)


def crown(bm, rng, center, size, lumps=3, tatters=8, gust=1.0):
    """被風扯破的樹冠：幾團疊在一起、往 +X 拖長的葉團，下緣掛一圈尖尖的碎葉。gust 是往 +X 拖的程度，0 = 不偏。"""
    center = Vector(center)
    layer = kit._layer(bm)
    for i in range(lumps):
        a = rng.uniform(0, 360)
        off = dir2(a) * size * (0.0 if i == 0 else rng.uniform(0.45, 0.75))
        off.x = off.x * (1 + 0.35 * gust) + size * 0.15 * i * gust
        off.z = rng.uniform(-0.18, 0.3) * size * (0 if i == 0 else 1)
        r = size * (1.0 if i == 0 else rng.uniform(0.5, 0.72))
        verts, faces = kit.add_icosphere(bm, r, 1, location=(0, 0, 0), rotation=(rng.uniform(-12, 12), rng.uniform(-12, 12), rng.uniform(0, 360)),
                                         cell=LEAF_CELLS[2], jitter=0.17, rng=rng)
        for v in verts:
            v.co.z *= 0.62 if v.co.z > 0 else 0.3
            if v.co.x > 0:
                v.co.x *= 1 + 0.45 * gust
                v.co.z -= v.co.x * 0.16 * gust
            v.co += center + off
        for f in faces:
            f.normal_update()
            z = f.normal.z
            f[layer] = kit.cell_index(LEAF_CELLS[0 if z > 0.93 and rng.random() < 0.35 else 1 if z > 0.45 and rng.random() < 0.75 else 2])
    for i in range(tatters):
        a = 360 * (i + rng.uniform(-0.35, 0.35)) / tatters
        d = dir2(a)
        p = center + Vector((d.x * size * (0.85 + 0.5 * gust if d.x > 0 else 0.85), d.y * size * 0.85, -size * 0.12 - max(0, d.x) * size * 0.2 * gust))
        tip = p + (d * (1.2 - 0.75 * gust) + WIND * 0.75 * gust - UP * rng.uniform(0.35, 0.8)).normalized() * size * rng.uniform(0.4, 0.8)
        kit.add_tube(bm, [p - d * size * 0.18, tip], [size * rng.uniform(0.16, 0.26), 0.0], sides=3, cell=LEAF_CELLS[2 if rng.random() < 0.7 else 1], rng=rng)


def claw(bm, rng, start, direction, length, radius, forks=2, moss=0.2):
    """枯枝：先往外伸、再往上翹又被風往 +X 彎，像爪子；沿路分幾根更細的。回傳路徑。"""
    d = Vector(direction).normalized()
    pts = curve([start, start + d * length * 0.4 + UP * length * 0.12, start + d * length * 0.75 + UP * length * 0.34 + WIND * length * 0.08,
                 start + d * length * 0.9 + UP * length * 0.62 + WIND * length * 0.3], 6)
    bark(bm, rng, pts, lerp_list([radius, radius * 0.62, radius * 0.36, 0.0], 6), sides=5, moss=moss)
    for k in range(forks):
        p = pts[2 + k % 3]
        side = Matrix.Rotation(math.radians(rng.choice((-1, 1)) * rng.uniform(35, 70)), 3, "Z") @ d
        n = length * rng.uniform(0.3, 0.45)
        bark(bm, rng, [p, p + side * n * 0.6 + UP * n * 0.3, p + side * n * 0.8 + UP * n * 0.8 + WIND * n * 0.35], [radius * 0.42, radius * 0.25, 0.0], sides=4, moss=0)
    return pts


def splinters(bm, rng, center, axis, radius, count, length, cell="wood_cut.d"):
    """折斷處的木刺：沿 axis 方向刺出一圈長短不一的尖片。"""
    axis = Vector(axis).normalized()
    u = axis.orthogonal().normalized()
    v = axis.cross(u)
    for i in range(count):
        a = math.tau * (i + rng.uniform(-0.3, 0.3)) / count
        p = Vector(center) + (u * math.cos(a) + v * math.sin(a)) * radius * rng.uniform(0.55, 0.95)
        tip = p + axis * length * rng.uniform(0.35, 1.0) + (u * math.cos(a) + v * math.sin(a)) * radius * rng.uniform(-0.1, 0.25)
        kit.add_tube(bm, [p - axis * radius * 0.4, tip], [radius * rng.uniform(0.24, 0.36), 0.0], sides=3, cell=cell, rng=rng)


def block(bm, rng, size, location, rotation=(0, 0, 0), chip=0.07, moss=0.5):
    """切割過又風化的大石塊：方塊的角各自歪一點，磕掉一角。"""
    verts, faces = kit.add_box(bm, size=(1, 1, 1), location=(0, 0, 0), cell="stone_dark.l")
    broken = rng.choice(verts)
    m = Matrix.Translation(Vector(location)) @ Matrix.Rotation(math.radians(rotation[2]), 4, "Z") @ Matrix.Rotation(math.radians(rotation[1]), 4, "Y") @ Matrix.Rotation(math.radians(rotation[0]), 4, "X")
    for v in verts:
        c = Vector([v.co[k] * size[k] + rng.uniform(-chip, chip) for k in range(3)])
        if v is broken:
            c *= rng.uniform(0.68, 0.85)
        v.co = m @ c
    stone(bm, faces, rng, moss)
    return verts, faces


def stone(bm, faces, rng, moss):
    """暗林石頭的明暗：朝上亮、側面交錯兩階、朝下最暗，頂面長苔。"""
    layer = kit._layer(bm)
    for f in faces:
        f.normal_update()
        z = f.normal.z
        f[layer] = kit.cell_index("stone.m" if z > 0.5 else "stone_dark.m" if z < -0.2 else rng.choice(["stone_dark.l", "stone.d", "stone.d"]))
    moss_tops(bm, faces, rng, moss)


def shard(bm, rng, base, radius, height, lean, sides=5, moss=0.5):
    """尖銳的岩片：下粗上窄的多角柱，頂端斜切。lean 是頂端偏移（x, y）。"""
    base, turn = Vector(base), rng.uniform(0, 360)
    slope = dir2(rng.uniform(0, 360)) * rng.uniform(0.35, 0.75)
    rings = []
    for t, r in ((0.0, 1.0), (0.45, rng.uniform(0.85, 0.98)), (1.0, rng.uniform(0.42, 0.62))):
        ring = []
        for k in range(sides):
            d = dir2(turn + 360 * (k + rng.uniform(-0.16, 0.16)) / sides) * radius * r
            z = height * t + (d.dot(slope) * 1.5 if t == 1.0 else 0.0)
            ring.append(bm.verts.new(base + d + Vector((lean[0] * t, lean[1] * t, z))))
        rings.append(ring)
    faces = [bm.faces.new(rings[-1])]
    for a, b in zip(rings, rings[1:]):
        faces += [bm.faces.new((a[k], a[(k + 1) % sides], b[(k + 1) % sides], b[k])) for k in range(sides)]
    stone(bm, faces, rng, moss)
    return faces


def bank(bm, rng, width, depth, height, y):
    """土坡：把模組的零件墊起來、把縫填滿的低矮長土堆。"""
    verts, faces = kit.add_icosphere(bm, 1.0, 1, cell="mud.d", jitter=0.1, rng=rng)
    for v in verts:
        v.co = Vector((v.co.x * width, y + v.co.y * depth, v.co.z * height if v.co.z > 0 else -0.3))
    kit.shade_faces(bm, faces, "mud", up=0.75, down=-0.3)
    moss_tops(bm, faces, rng, 0.35, up=0.7)


def export(name, bm, budget, inner_limit=None):
    """收尾：內面不伸進場地、檢查、合成圖、匯出。"""
    if inner_limit is not None:
        for v in bm.verts:
            v.co.y = max(v.co.y, inner_limit)
    col = kit.begin(name)
    obj = kit.make_object(name, bm, col)
    kit.finalize(obj)
    report = kit.check([obj], budget=budget, pivots={name: (0, 0, 0)})
    report["sheet"] = kit.contact_sheet([obj], name)
    report["fbx"] = kit.export_fbx([obj], f"Env/{name}.fbx")
    report["blend"] = kit.save_blend(name)
    print("RESULT", name, {a: b for a, b in report.items() if a in ("ok", "tris", "issues")})
    return report
