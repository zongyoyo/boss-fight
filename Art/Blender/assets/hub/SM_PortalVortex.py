"""
傳送門的漩渦 SM_PortalVortex（取代 HubBuilder 的旋轉圓盤與三條方塊亮紋）。

軸心在漩渦中心、平放在門的平面上（Unity XY 平面），半徑 1.55 m；門洞是直的長方形，HubSceneryBuilder 把整組沿高度拉長。
四層，中心相同、越亮的越厚（從門的正面與背面看都是同一個漩渦），每層是自己的子物件，由 Builder 掛不同的轉速：
  根物件 = 底盤（Hub_Portal，深紫，邊緣參差），_Arms = 寬的螺旋臂（色票 ghost），_Wisps = 細的亮絲（Hub_PortalRune），_Core = 中心的光（lightning）。
"""
import importlib
import math
import os
import sys

_HERE = os.path.dirname(os.path.abspath(__file__))
for _p in (os.path.join(_HERE, "..", "..", "lib"), _HERE):
    if _p not in sys.path:
        sys.path.insert(0, _p)
import lowpoly_kit as kit  # noqa: E402
import hub_common as hub  # noqa: E402

importlib.reload(kit)
importlib.reload(hub)

NAME = "SM_PortalVortex"
SEED = 1612
RADIUS = 1.55


def place(u, v, w):
    return hub.U(u, v, w)


def arm(bm, start, twist, r0, r1, width, half, cells, steps=9):
    """一條螺旋臂：從外緣 r0 轉 twist 度收進 r1，角寬從 width 度往內收尖。一段一塊閉合的薄片，外暗內亮。"""
    def edge(t):
        r = r0 + (r1 - r0) * t ** 0.8
        a = math.radians(start + twist * t)
        w = math.radians(width * (1 - t) ** 0.55 * min(1.0, 0.25 + 3 * t))
        return [(r * math.cos(a + s * w), r * math.sin(a + s * w)) for s in (-0.5, 0.5)]
    for i in range(steps):
        (a0, b0), (a1, b1) = edge(i / steps), edge((i + 1) / steps)
        pts = [a0, a1, b1, b0] if i < steps - 1 else [a0, ((a1[0] + b1[0]) / 2, (a1[1] + b1[1]) / 2), b0]
        hub.plate(bm, pts, -half, half, place, cells[min(len(cells) - 1, i * len(cells) // steps)])


def build():
    rng = hub.rng_for(SEED)
    col = kit.begin(NAME)
    back = kit.new_bmesh()
    n = 20
    rim = [(RADIUS * rng.uniform(0.93, 1.0) * math.cos(2 * math.pi * i / n), RADIUS * rng.uniform(0.93, 1.0) * math.sin(2 * math.pi * i / n)) for i in range(n)]
    hub.plate(back, rim, -0.02, 0.02, place, "ghost.d")
    root = hub.make(NAME, back, col, material="Hub_Portal")

    arms = kit.new_bmesh()
    for i in range(5):
        arm(arms, i * 72 + rng.uniform(-8, 8), 215, RADIUS * rng.uniform(0.97, 1.03), 0.14, 40, 0.05, ("ghost.d", "ghost.d", "ghost.m", "ghost.l"), steps=10)
    wisps = kit.new_bmesh()
    for i in range(7):
        arm(wisps, i * 51.4 + rng.uniform(-12, 12), rng.uniform(150, 250), RADIUS * rng.uniform(0.72, 1.0), 0.12, rng.uniform(6, 11), 0.08, ("rune.m",), steps=9)
    core = kit.new_bmesh()
    for r, half, cell, turn in ((0.36, 0.1, "eye_glow.l", 0), (0.22, 0.14, "lightning.l", 20)):
        m = 9
        pts = [(r * (1.0 if j % 2 else 0.72) * math.cos(math.radians(turn + j * 180 / m)), r * (1.0 if j % 2 else 0.72) * math.sin(math.radians(turn + j * 180 / m))) for j in range(2 * m)]
        hub.plate(core, pts, -half, half, place, cell)
    objs = [root]
    for suffix, bm, material in (("Arms", arms, None), ("Wisps", wisps, "Hub_PortalRune"), ("Core", core, None)):
        obj = hub.make(f"{NAME}_{suffix}", bm, col, material=material)
        obj.parent = root
        objs.append(obj)
    return hub.export(NAME, objs, (300, 1600), scale_ref=False)


result = build()

if __name__ == "__main__":
    import json
    print("RESULT_JSON " + json.dumps(result, default=str, ensure_ascii=False))
