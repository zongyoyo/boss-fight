# Art/Blender

低面數模型的原始碼。規格、命名、面數預算與工作循環在 `docs/Art/ART_STYLE.md`，角色的部件與掛點在 `docs/Art/CHARACTER_INTERFACE.md`。

| 路徑 | 內容 |
| --- | --- |
| `lib/lowpoly_kit.py` | 共用函式（說明在檔案開頭） |
| `lib/fur_kit.py` | 毛皮角色的共用工具：融合體、包皮、毛束、眼皮與臉上的貼片、手腳（村長、狂戰貓） |
| `lib/forest_kit.py` | 森林的共用零件：樹皮、樹冠、樹根、石塊（競技場的撞牆圈、扭曲巨樹、入口，序章的聖地 `SM_Grove.py`） |
| `palette/palette.json` | 色格名稱 → 座標與顏色；`build_palette.py` 依它產生 `Assets/Art/Textures/T_Palette*.png` |
| `assets/<類別>/<名稱>.py` | 一個資產一支腳本，跑完回傳檢查結果，並寫出合成圖、FBX、.blend |
| `assets/env/` | 共用環境套件（針葉樹、闊葉樹、枯樹與枯枝、草叢、灌木、石頭、樹樁、倒木、遠山、地裂；競技場暗林的扭曲巨樹與雷劈的樹 `SM_Tree_Gnarled`、撞牆圈 `SM_Rim`、入口 `SM_Gate_Thorns`、地板小件 `SM_ArenaFloor`；變體寫在各腳本的 `VARIANTS`，一支腳本跑完所有變體） |
| `assets/char/` | 角色：大樹守衛 `CH_TreeGuardian`（加 `-- --dead` 出二階段預覽圖）、村長 `CH_Chief`、狂戰貓 `CH_BerserkerCat`（加 `-- --no-export` 只出預覽圖） |
| `assets/hub/` | 休息區（Phase 6）：小屋 `SM_Hut`、鐵匠鋪 `SM_Blacksmith` 與鐵砧 `SM_Anvil`、營火 `SM_Campfire` 與座椅圓木 `SM_SeatLog`、傳送門 `SM_Portal`、小道具 `SM_HubProps.py`（告示板、木桶、木箱、柴堆、柵欄）、靶場 `SM_HubRange.py`（稻草人、箭靶、稻草捆兩種、燈籠柱，Dec 4）；`hub_common.py` 的 `U`／`box` 讓尺寸照 Unity 站點的本地座標寫（Unity (x, y, z) = Blender (−x, −z, y)），模型才對得準 HubBuilder 的碰撞 |
| `preview/<名稱>.png` | 四視角合成圖：左上正面、右上側面（從 +X 看）、左下背面、右下 3/4；紅柱是 2 m 比例尺，藍框是舊佔位物的包圍盒 |
| `preview/StyleSlice_*.png` | Phase 1 風格切片的遊戲鏡頭截圖（before／after × game〔遊戲視角〕／wide〔低視角〕） |
| `preview/Arena_P7_*.png` | Phase 7 競技場暗林的截圖（before／after_game 同一個遊戲鏡頭、gate 從場地裡看入口、overview 俯瞰、intro／intro_end 開場第 1 鏡的開頭與結尾、rim 撞牆圈與巨樹在 Blender 的並排圖） |
| `preview/Hub_P6_*.png` | Phase 6 休息區的截圖（before／after 同一組 6 個鏡頭：overview、plaza、hut、smith、campfire、portal；station_* 是 4 個站點鏡頭） |
| `preview/Prologue_P2_*.png` | Phase 2 序章佈景的截圖（game、wide 同 Phase 1 的鏡頭；spawn 出生點、west 西側、overview 俯瞰、cracks 守衛破土處的伏筆裂縫） |
| `blend/<名稱>.blend` | 腳本跑完的存檔（資產自己的 scene），給人工小修；改了要回寫進腳本，下次重跑才不會被蓋掉 |
| `refs/` | Hunyuan3D 參考網格（風格參考圖在 `Art/參考圖/`，不進版控） |

## 怎麼跑

經 Blender MCP（`execute_blender_code`）跑一支腳本，只把結果摘要帶回對話：

```python
p = r"D:\Data\Zucknight\Unity Project\Boss Fight\Art\Blender\assets\test\SM_Test_AxisCube.py"
g = {"__file__": p, "__name__": "__main__"}
exec(compile(open(p, encoding="utf-8").read(), p, "exec"), g)
result = g["result"]
```

也可以用命令列（不開 Blender 視窗）：

```bash
blender -b -P "Art/Blender/assets/test/SM_Test_AxisCube.py"
```

## 順序

1. 改了 `palette/palette.json` → 跑 `palette/build_palette.py` → Unity 跑 Tools > Art > Setup Art Assets（色票匯入設定、材質）。
2. 跑資產腳本 → 看 `preview/<名稱>.png` 與回傳的 `issues` → FBX 寫進 `Assets/Art/Models/`，Unity 自動套匯入設定、換材質、登錄 ArtLibrary。
3. Unity 跑 Tools > Art > Validate Art。
