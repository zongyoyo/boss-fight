"""OIIA 貓競技場（暴風雨裡的黑暗森林）的召喚祭壇與雷雲。

- SM_RitualFloor：半埋在泥裡的祭壇石板地，由中央往外一圈圈，越外面缺得越多；只高出地面約 3 cm。
- SM_RitualStone_A..F：立在撞牆圈後面的召喚石柱，頂端是一對貓耳；正面直排刻四個字（拉米精靈體，字形外框在 lami_elf/glyphs.json）。
  部件 _Rock 是石頭，_Glow 是會發光的字（遊戲裡跟著魔法陣的顏色亮）。
- SM_SmokePuff：開場煙霧的一團。
- SM_StormCloud_A..C：從下面看的雷雲，底部壓平、凹凸不平；顏色由遊戲的雲 shader 決定，色格不影響。

正面朝 -Y（Unity 的 +Z）。跑法：blender -b --factory-startup -P SM_ArenaStorm.py
"""
import importlib
import math
import os
import random
import sys

from mathutils import Matrix, Vector

_HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (os.path.join(_HERE, "..", "..", "lib"), _HERE):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import lowpoly_kit as kit  # noqa: E402
import SM_Temple as temple  # noqa: E402  石板、刻字的做法共用

importlib.reload(kit)

FLOOR_HEIGHT = 0.026
# 每圈石板：(內半徑, 外半徑, 塊數, 缺的機率, 裂成兩半的機率, 長苔的機率)
FLOOR_RINGS = [(1.5, 3.2, 9, 0.0, 0.2, 0.0), (3.28, 5.05, 15, 0.05, 0.3, 0.04), (5.15, 6.9, 20, 0.12, 0.4, 0.12),
               (7.0, 8.9, 26, 0.42, 0.4, 0.25), (9.0, 11.0, 31, 0.72, 0.5, 0.35)]
FLOOR_CELLS = ["stone_dark.m", "stone_dark.l", "stone_dark.l", "stone.d"]
# 每根石柱的字；北邊兩根合起來是大迴旋的攻略：魔法陣的符文熄掉的地方就是安全區
VERSES = {"A": "符滅之處", "B": "可避狂旋", "C": "貓自天降", "D": "雷鳴起舞", "E": "喔咿咿啊", "F": "咿喔咿啊"}
LETTER, PITCH, TEXT_MIDDLE = 0.98, 1.1, 4.75


def build_floor():
    rng, bm = random.Random(31), kit.new_bmesh()
    disc = [Vector((math.cos(a), math.sin(a))) * 1.42 for a in (math.tau * k / 14 for k in range(14))]
    for a in (0.4, 0.4 + math.pi):
        n = Vector((math.cos(a), math.sin(a)))
        temple.slab(bm, rng, temple.clip(disc, -n * 0.025, n), FLOOR_HEIGHT, ["stone_dark.l"])
    for r0, r1, count, lost, broken, moss in FLOOR_RINGS:
        turn = rng.uniform(0, 1)
        for k in range(count):
            if rng.random() < lost:
                continue
            gap = 0.06 / r1
            a0, a1 = math.tau * (k + turn) / count + gap, math.tau * (k + 1 + turn) / count - gap
            cells = ["moss.d"] if rng.random() < moss else FLOOR_CELLS
            shift = Vector((rng.uniform(-1, 1), rng.uniform(-1, 1))) * 0.02 * r0 / 3
            poly = [p + shift for p in temple.sector(r0 + rng.uniform(0, 0.08), r1 - rng.uniform(0, 0.12), a0, a1, 3)]
            temple.break_slab(bm, rng, poly, FLOOR_HEIGHT * rng.uniform(0.6, 1.0), cells, rng.random() < broken)
    return bm


def mossy(bm, faces, rng, chance):
    """朝上的面有些長了苔。"""
    layer = kit._layer(bm)
    for f in faces:
        if f.is_valid and f.normal.z > 0.35 and rng.random() < chance:
            f[layer] = kit.cell_index(rng.choice(["moss.d", "moss.d", "moss.m"]))


def shaft_ring(bm, w, d, z, x, y, rng, noise):
    """石柱的一圈：正面是平的（刻字），兩側和背面不規則。"""
    shape = [(-0.42, -0.5), (0.42, -0.5), (0.5, -0.28), (0.47, 0.22), (0.22, 0.5), (-0.26, 0.46), (-0.5, 0.18), (-0.5, -0.3)]
    out = []
    for k, (sx, sy) in enumerate(shape):
        j = 0.25 if k < 2 else 1.0
        out.append(bm.verts.new((x + w * sx + rng.uniform(-noise, noise) * j, y + d * sy + rng.uniform(-noise, noise) * j * (0 if k < 2 else 1), z)))
    return out


def build_stone(name, seed):
    rng, bm, glow = random.Random(seed), kit.new_bmesh(), kit.new_bmesh()
    lean, depth = rng.uniform(-0.03, 0.03), 1.15
    levels = [(-0.6, 2.5), (0.5, 2.25), (1.9, 2.05), (3.6, 1.95), (5.3, 1.85), (6.75, 1.78)]
    rings = [shaft_ring(bm, w, depth * (1 + (1 - i / 5) * 0.3), z, 0, (depth * (1 - i / 5) * 0.15), rng, 0.09) for i, (z, w) in enumerate(levels)]
    faces = temple.loft(bm, rings)
    # 頂端的貓耳：兩個往外斜的三角錐
    for side in (-1, 1):
        tall = 1.15 if rng.random() < 0.75 else 0.62  # 有的斷了一截
        base = [bm.verts.new((side * x, y, 6.7)) for x, y in ((0.1, -0.5), (0.86, -0.46), (0.84, 0.36), (0.14, 0.42))]
        tip_x, tip = side * rng.uniform(0.62, 0.72), tall
        if tall < 1:
            top = [bm.verts.new((side * x, y, 6.7 + tip * h)) for x, y, h in ((0.36, -0.3, 0.8), (0.8, -0.28, 1.0), (0.78, 0.2, 1.1), (0.4, 0.2, 0.7))]
        else:
            top = [bm.verts.new((tip_x + dx, dy, 6.7 + tip)) for dx, dy in ((-0.06, -0.08), (0.06, -0.08), (0.05, 0.05), (-0.05, 0.05))]
        if side < 0:
            base.reverse()
            top.reverse()
        faces += temple.loft(bm, [base, top], cap_bottom=False)
    temple.tone(bm, faces, light="stone.d", mid="stone_dark.l", dark="stone_dark.m", rng=rng)
    mossy(bm, faces, rng, 0.6)
    # 刻字的面板：一整塊長石板，磕掉兩個角、中間一道裂縫
    front = -(depth * 0.5 + 0.05)
    place = temple.upright(0, front, TEXT_MIDDLE)
    h = PITCH * 4 + 0.1
    cuts = []
    for sx, sy in rng.sample([(-1, -1), (1, -1), (1, 1), (-1, 1)], 2):
        n = Vector((sx * 0.8, sy * rng.uniform(0.4, 0.8))).normalized()
        cuts.append((Vector((sx * 0.7, sy * h / 2)) - n * rng.uniform(0.12, 0.3), n))
    temple.tablet(bm, temple.cut_all(temple.rect(1.4, h), cuts), 0.5, place, front="stone_dark.l")
    for i, ch in enumerate(VERSES[name]):
        temple.carve(glow, ch, (rng.uniform(-0.02, 0.02), PITCH * (1.5 - i)), LETTER, place)
    # 纏在柱腳的樹根與碎石
    for _ in range(3):
        a, side = rng.uniform(-0.6, 0.6), rng.choice((-1, 1))
        pts = [Vector((side * 1.9, a - 0.9, -0.1)), Vector((side * 1.35, a * 0.6 - 0.5, 0.35)), Vector((side * 1.15, a * 0.4, 1.0 + rng.uniform(0, 0.5))),
               Vector((side * 0.98, a * 0.4 + 0.3, 1.9 + rng.uniform(0, 0.9)))]
        kit.add_tube(bm, pts, [0.2, 0.17, 0.12, 0.03], sides=5, cell=rng.choice(["bark_dark.m", "bark_dark.d"]), jitter=0.03, rng=rng)
    for _ in range(4):
        a = rng.uniform(0, math.tau)
        kit.add_rock(bm, rng.uniform(0.2, 0.42), rng, location=(math.cos(a) * 1.7, math.sin(a) * 1.1, 0.08), cell=rng.choice(["stone_dark.l", "stone_dark.m", "moss.d"]), subdivisions=1)
    turn = Matrix.Rotation(lean, 4, "Y") @ Matrix.Rotation(rng.uniform(-0.03, 0.02), 4, "X")
    for b in (bm, glow):
        b.transform(turn)
    return bm, glow


def build_cloud(seed, core, puffs, length, width):
    """一片雲：中間幾顆又扁又大的球連成雲層，邊緣圍一圈小團；底部壓平，從下面看是一片起伏的雲底。"""
    rng, bm = random.Random(seed), kit.new_bmesh()

    def puff(x, y, r, tall):
        kit.add_icosphere(bm, 1.0, subdivisions=1, location=(x, y, tall * 0.25), rotation=(rng.uniform(-0.1, 0.1), 0, rng.uniform(0, 6)),
                          scale=(r, r * rng.uniform(0.8, 1.0), tall), cell="stone_dark.m", jitter=0.05, rng=rng)

    for i in range(core):
        t = (i + 0.5) / core * 2 - 1
        puff(t * length * 0.33, rng.uniform(-0.1, 0.1) * width, width * rng.uniform(0.36, 0.46), rng.uniform(1.9, 2.6))
    for i in range(puffs):
        a = math.tau * (i + rng.uniform(-0.3, 0.3)) / puffs
        r = rng.uniform(1.9, 3.3)
        puff(math.cos(a) * (length * 0.5 - r * 0.7), math.sin(a) * (width * 0.5 - r * 0.6), r, r * rng.uniform(0.45, 0.62))
    for v in bm.verts:
        if v.co.z < -0.25:
            v.co.z = -0.25 + (v.co.z + 0.25) * 0.3  # 雲底
    return bm


def build_puff():
    """開場閃電劈下後的一團煙：一顆不規則的低面數球，遊戲裡用半透明材質。"""
    bm = kit.new_bmesh()
    kit.add_icosphere(bm, 0.5, subdivisions=1, cell="stone.m", jitter=0.05, rng=random.Random(4))
    return bm


def export(name, parts, budget):
    col = kit.begin(name)
    objs = []
    for suffix, bm in parts:
        glow = suffix == "_Glow"
        objs.append(kit.make_object(name + suffix, bm, col, recalc=not glow))
        if glow:
            kit.paint(objs[-1], "ghost.l")
        kit.finalize(objs[-1], recalc=not glow)
    report = kit.check(objs, budget=budget, pivots={objs[0].name: (0, 0, 0)})
    report["sheet"] = kit.contact_sheet(objs, name)
    report["fbx"] = kit.export_fbx(objs, f"Env/{name}.fbx")
    report["blend"] = kit.save_blend(name)
    print("RESULT", name, {a: b for a, b in report.items() if a in ("ok", "tris", "issues")})


if __name__ in ("__main__", "<run_path>"):
    only = sys.argv[sys.argv.index("--only") + 1] if "--only" in sys.argv else ""  # 例如 -- --only Cloud
    if only in "Floor":
        export("SM_RitualFloor", [("", build_floor())], (400, 3500))
    for i, letter in enumerate(VERSES if only in "Stone" else ""):
        rock, glow = build_stone(letter, 50 + i * 7)
        export(f"SM_RitualStone_{letter}", [("_Rock", rock), ("_Glow", glow)], (300, 1600))
    if only in "Puff":
        export("SM_SmokePuff", [("", build_puff())], (60, 100))
    for letter, args in {"A": (3, 3, 9, 22, 13), "B": (8, 2, 7, 16, 12), "C": (21, 4, 11, 30, 12)}.items() if only in "Cloud" else ():
        export(f"SM_StormCloud_{letter}", [("", build_cloud(*args))], (500, 1400))
