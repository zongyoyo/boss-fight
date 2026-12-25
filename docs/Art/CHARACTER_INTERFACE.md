# 角色接口規格

Oct 30, 2026 · Phase 0 產出（量測自 `claude/prologue-fixes` alpha-3.0.0 的 prefab 與程式）

換角色模型時「不能動的東西」都在這裡：碰撞與判定尺寸、程式會轉動或縮放的節點（pivot）、錨點，以及程式對材質的要求。造型、色格、面數照 `ART_STYLE.md`；草稿在 `Art/草圖/<角色>/`。第 9 節是草稿與企劃書不一致、要你決定的事項。

座標一律是 **prefab 根物件空間**（+Z 前方、+Y 上、1 = 1 m），角度是 Unity 的 Euler（度）。

## 1. 共通規則

### 1.1 程式怎麼找到部件

- 執行期**不用名字找部件**：Poser／Animator／Visual 的欄位都是 Builder 用 `SerializedObject` 接好的引用。名字的作用是讓 Builder 重建時找得到要接的節點，所以 pivot 名稱照本文件，Builder 改成從 `ArtLibrary` 掛模型時照名字接線。
- 例外只有「整批收集」的程式，它們會抓到模型底下**所有**的 Renderer／MeshFilter，模型裡不能藏不該被它們處理的東西：

| 程式 | 收集什麼 | 對模型的要求 |
| --- | --- | --- |
| `DaoDunDogAnimator` | 角色底下所有 Renderer（受擊無敵閃爍） | 無 |
| `BossPhaseVisual`（OIIA 二階段殘影） | `Model` 底下所有 MeshFilter，用 ghost 材質畫 | 只畫第一個 submesh：一個部件一個材質，多材質的部件拆成兩個物件 |
| `BossTelegraphFlash`、`TrainingSaplingVisual` | Builder 列進 `renderers` 的清單 | 新部件要列進清單（Builder 依 Model 底下的 Renderer 列） |

### 1.2 Pivot 保留、網格換掉（建議的換法）

現在的程序動畫數值（揮刀關鍵姿勢、坐姿角度、爪子座標）都是對著現有 pivot 的位置與靜止角度調的。最省事又不會歪的換法：

1. Builder 照舊建立 pivot 空物件（位置、靜止旋轉、縮放都跟下表一樣）。
2. 每個模型部件在 Blender 以 **Model 空間、不旋轉** 建模，物件原點放在它所屬 pivot 的位置（下表的「pivot 位置」）。
3. Builder 把部件放到 Model 空間的那個位置後，再掛到 pivot 底下並**保持世界座標**（`SetParent(pivot, true)`）。這樣 pivot 的靜止旋轉（例如刀盾狗 `Arm_R` 的 (310, 0, 12)）與縮放（刀的 1.3、菊花與小樹精 `Model` 的 2）都不用改，程式的數值照舊有效。

部件的原點與 pivot 位置誤差要在 1 cm 內（自動檢查第 3 項），否則轉動時會偏心。

### 1.3 材質

- 閃白、預兆閃光、小樹精的發光都用 `MaterialPropertyBlock` 寫 `_EmissionColor`。所以 **`M_Palette` 必須開 Emission、不接 Emission Map、`_EmissionColor` 預設黑**：接了 emission 貼圖的話，黑色區域乘出來還是黑，閃光就看不見。發光色格（色票第 12–13 列）只給 `M_Palette_Emissive` 用。
- 大樹守衛的樹冠與裂縫、OIIA 幻影用 `_BaseColor` 換色：這些部件用獨立的純色材質（不接色票貼圖），否則換色會被色票的顏色乘掉。
- 獨立材質槽的部件做成**獨立物件**（不要做成同一個網格的第二個 submesh），理由見 1.1 的殘影。

### 1.4 尺寸

- 碰撞體與判定（Hurtbox、CharacterController、實心 Collider）不改：新模型照下表的尺寸做，視覺比例要和它們對得上（誤差 5% 內）。
- 新模型的視覺包圍盒以「現有視覺包圍盒」為目標；要明顯放大或縮小（例如村長，見第 9 節）時先問。

## 2. 尺寸總表

| 角色 | 現有視覺包圍盒（寬 × 高 × 深） | 碰撞 | Hurtbox（trigger） |
| --- | --- | --- | --- |
| 刀盾狗 | 約 1.0 × 1.33 × 1.0（頭頂 1.32；盾往左外伸到 x −0.91） | CharacterController r 0.5、h 1.4、中心 (0, 0.7, 0) | Capsule r 0.45、h 1.4 |
| OIIA 貓 | 1.6 × 2.68 × 1.6（身體 0–2.5、耳尖 2.68） | Capsule r 0.8、h 2.5（Default 層） | Capsule r 0.9、h 2.7 |
| 大樹守衛 | 高 11；肩寬約 5、樹冠寬 6.5；樹根外伸到半徑約 3 | Capsule r 1.1、h 2（只有底部 2 m） | Capsule r 1.1、h 2 |
| 菊花老師 | 0.83 × 1.33 × 0.16（莖 0–0.8、花 0.51–1.33） | 無 | Box 0.45 × 0.6 × 0.25，中心 (0, 0.3, 0) |
| 小樹精 | 0.8 × 1.77 × 0.6（身體 0.26–1.46、葉到 1.77） | Capsule r 0.35、h 1.3（Default 層，kinematic Rigidbody） | Box 0.45 × 0.9 × 0.45 |
| 狂戰貓 | 肩寬約 1.7、高約 3.1（耳尖 3.5），刀長 3.4 | 根物件的 Capsule（`BerserkerCat.asset` 的 bodyRadius、bodyHeight） | Capsule |
| 村長（場景物件，ChiefBuilder） | 1.6 × 1.8（兜帽尖），手杖到 2.35 | 根物件的 Capsule 半徑 0.5 × 1.8 | 無 |

參考：刀盾狗身高 1.33 m，OIIA 貓是它的 2 倍高。

## 3. OIIA 貓（`Prefabs/OiiaCat.prefab`，BossBuilder）

| 節點 | pivot 位置 | 誰動它、怎麼動 | 模型要求 |
| --- | --- | --- | --- |
| `Model` | (0, 0, 0)，腳底中心 | OiiaCatPoser：旋轉 = 倒地 × 受擊 × (伏低前傾 14°／抬頭後仰 −20°、繞 Y 自轉、扭屁股與撞暈左右擺 ±14°)；縮放 Y 伏低到 0.7、受擊壓扁 8% | 整隻貓（身體、耳、眼、鼻、尾）都在它底下；伏低是**整個 Model 壓扁**，造型壓到 0.7 倍高仍要像貓 |
| `PawL`／`PawR` | 靜止 (∓0.45, 0.8, 0.72) | OiiaCatPoser **只改位置、不轉**：靜止 (±0.45, 0.8, 0.72)、舉起 (±0.6, 2.75, 0.35)、拍下 (±0.25, 0.45, 1.7) | 現在是浮空的肉球手（沒有手臂）。要做有前腳的貓得改 Poser，見第 9 節 |
| `Collar` | (0, 1.45, 0)，平時關閉 | PhantomPounceMove 開關整個 GameObject（幻影分身時亮） | 獨立物件、`OiiaCat_Collar` 材質，套在脖子上 |
| `StunStars` | (0, 2.95, 0)，平時關閉 | BossStunVisual 開關並旋轉；底下 5 顆星 | 換成 5 個 `SM_DizzyStar` |
| `AimPoint` | (0, 1.25, 0) | 鎖定鏡頭與處決標記 | 胸口高度，不動 |

- 身體、耳、眼、鼻現在是 `Model` 直接底下的獨立物件（`Body`、`EarL/R`、`EarInnerL/R`、`EyeL/R`、`Nose`），程式不轉它們，可以併成一個身體網格；尾巴（新增）也掛 `Model` 底下、不動。
- 要過的姿勢檢查：靜止、雙爪舉起（爪在 2.75 m，頭頂 2.68 m 的上方）、單爪拍下（爪往前伸到 1.7 m）、伏低 0.7 倍 + 前傾 14°、自轉 720°/秒（剪影）、往側邊倒 80°（耳、爪不能穿進地面）。
- 二階段殘影複製 `Model` 底下所有 MeshFilter。

**幻影**（`Prefabs/OiiaCatPhantom.prefab`）：`Model` 底下只有 `Body`、`EarL`、`EarR`、`PawL`、`PawR`，材質全是 `OiiaCat_Ghost`，BossPhantom 用 `_BaseColor` 淡出；Hurtbox 同本體。重用本體的網格，換材質就好。

## 4. 刀盾狗（`Prefabs/Characters/DaoDunDog.prefab`，DaoDunDogBuilder）

| 節點 | pivot 位置 | 靜止旋轉 | 誰動它、怎麼動 | 新模型掛什麼 |
| --- | --- | --- | --- | --- |
| `Model` | (0, 0, 0) | 0 | 翻滾整個轉；坐下抬高 0.27；倒地下沉 | — |
| `Model/Body` | (0, 0.25, 0) | 0 | 呼吸與步伐上下、扭身（揮刀的 twist） | 身體（含肚子的白色區，用色格） |
| `Body/Head` | (0, 1.03, 0) | 0 | 點頭、歪頭、啃骨頭 | 頭（口鼻、眼、眉、鼻、嘴、耳全部併進來；Animator 不會眨眼，眼皮不用獨立） |
| `Head/Bone` | (0, 0.97, 0.62) | 0 | 啃骨頭時開啟、縮放、擺動 | `SM_Bone`，橫放（現在長約 1.28 m，是刻意的誇張大骨頭） |
| `Body/Arm_R` | (0.4, 0.67, 0.1) | (310, 0, 12) | 揮刀、蓄力、處決、坐姿 | 右臂＋手 |
| `Arm_R/Knife` | (0.555, 0.555, 0.268) | (34, 16, 355)，縮放 1.3 | 手腕（`sword`） | 刀；原點在握柄中間（現在的握點） |
| `Body/Arm_L` | (−0.4, 0.67, 0.1) | (345, 0, 345) | 舉盾、盾反、破防 | 左臂＋手 |
| `Arm_L/ShieldGrip` | (−0.566, 0.488, 0.169) | (0, 323, 0) | 盾的朝向（在身體空間控制） | — |
| `ShieldGrip/Shield` | (−0.674, 0.548, 0.313) | 同上 | — | 盾；盾面朝 Shield 的 +Z |
| `Model/Leg_R`／`Leg_L` | (±0.22, 0.25, 0.1) | 0 | 走路前後擺 ±35°、空中收腿、坐下 −80° | 腿＋腳（腳趾併進腳） |
| `Body/Tail`（新增） | 屁股後方，尾根 | 0 | Animator 有 `tail` 欄位（可留空），搖尾繞 Y | 尾巴；Builder 要建這個 pivot 並接上 `tail` |

- `PlayerRig`：`cameraTarget` 是根物件、`faceAnchor` 是 `Head`。名字與位置照舊，演出特寫就對得上。
- `SwordHitbox`、`Hurtbox` 在根物件底下，不屬於模型，不動。
- 盾的實際形狀是**上平下尖的騎士盾**（約 0.47 × 0.8 m，鉚釘 8 顆、8 道太陽芒），不是圓盾；草稿也是騎士盾。
- 要過的姿勢檢查：靜止、走路兩極（腿 ±35°）、揮刀三段的「舉刀／砍到／揮完」、舉盾、翻滾 90° 與 180°、坐下（`SetSitting`：腿 −80°、臂坐姿，檢查腿與尾巴不穿模，也不穿進營火圓木）、啃骨頭。
- 測試狗：同一套網格，材質換第二張色票。

## 5. 大樹守衛（`Prefabs/TreeGuardian.prefab`，GuardianBuilder）

模型 `CH_TreeGuardian`（一個 FBX），`GuardianBuilder.BuildModel` 依部件名稱掛到下面的節點；部件的軸心就是節點位置。改了藤蔓的位置或靜止姿勢，要同時改 `GuardianBuilder.Limbs` 與腳本的 `REST`（腳本那份只用來出預覽圖）。

| 節點 | pivot 位置 | 誰動它、怎麼動 | 部件 |
| --- | --- | --- | --- |
| `Model` | (0, 0, 0) | PrologueCinematicStage 上下移動（登場破土） | `Base`、`Leaves_Base`、`Crack_1`、`Crack_4`、`Crack_5`、`Crack_7` 直接放在底下，不動 |
| `Torso` | (0, 4.95, −0.05) | GuardianPoser：繞腰扭轉、前傾後仰；以下節點除了 `Stars`、`AimPoint`、`LockAim` 都在它底下 | `Torso`、`Leaves_Torso`、`Crack_0`、`Crack_6` |
| `Torso/Shoulder_L`、`_R` | (∓1.75, 6.75, 0) | GuardianPoser：照比例跟著同一邊的手臂轉 | `Shoulder_*`、`Leaves_Shoulder_*`、`Crack_2`（左）、`Crack_3`（右） |
| `Torso/Head` | (0, 7.2, −0.05) | GuardianPoser：各招的低頭、抬頭 | `Head`、`Eye_L`、`Eye_R` |
| `Torso/Crown` | (0, 8.32, 0.23) | GuardianPoser 擺動；PrologueCinematicStage 在勝利時壓垮；種子炸彈從這裡發射 | `Antlers`、`Leaves_Crown`；子節點 `DeadAntlers`（平時關閉，二階段長出）放 `Antlers_Dead`、`Crack_Antlers` |
| `Torso/Vine_*` ×4 | 手臂 (∓1.75, 6.75, 0)、背藤 (∓0.75, 5.7, −0.75) | GuardianPoser：轉動、拉長 `Bone_0..7`；砸地與掃擊的角度、長度由軸心高度算，尖端落在招式距離的地面 | `Arm_L/R`、`BackVine_L/R` 與各自的 `Leaves_*`，Build Guardian 蒙皮到骨頭上；沿 +Z 伸出、全長 5.5 m |
| `Stars` | (0, 4.9, 0)，平時關閉 | GuardianPoser 開關並旋轉；繞在腰間（頭在 8 m，貼近鎖定時看不到） | `SM_DizzyStar` ×5 |
| `AimPoint` | (0, 1.4, 0.8) | 處決標記 | 正面的樹洞 |
| `LockAim` | (0, 4, 0) | 鎖定鏡頭看的點 | — |

- 發光部件（`GuardianBuilder.GlowParts`：符文，最後是眼睛）登場時依序點亮、二階段變熾白，不參與預兆閃光；預兆閃光只閃木頭，亮度 0.42。`Crack_Antlers` 只在二階段亮。
- `Lights/KeyLight`、`Lights/RimLight` 只照守衛（渲染層 6），所有部件的 Renderer 都要在這一層，由 `GuardianBuilder.BuildModel` 設定。
- 碰撞照舊是半徑 1.1、高 2 的膠囊，樹根外伸到半徑約 3 的部分沒有碰撞。

## 6. 菊花老師（`Prefabs/Prologue/DaisyMentor.prefab`，PrologueActorsBuilder）

`Model` 的縮放是 **2**（程式用 `model.localScale.y` 換算鑽地深度），保留；部件以實際尺寸建模，照 1.2 掛上去即可。

| 節點 | pivot 位置 | 誰動它、怎麼動 | 模型要求 |
| --- | --- | --- | --- |
| `Model` | (0, 0, 0) | DaisyMentorVisual：整個開關（Hidden／Peek 時關掉）、鑽出與鑽回時上下移動 | — |
| `Model/Stem` | 底部 (0, 0, 0)，高 0.8 | 不動 | 莖 |
| `Model/Flower` | (0, 0.92, 0) | 藤蔓抽打（Whip）時繞 Z 擺 ±25° | 10 片花瓣＋花心＋臉；臉朝 +Z |
| `Flower/Smile` | 花心前方 | 咧嘴（`SetGrin`）時整個放大 `DaisyMentorData.grinScale` 倍 | 現在是貼圖面片，改成幾何的嘴；**要能單獨縮放**，所以獨立物件 |
| `Flower/PetalHand` | (0.36, 0.76, 0) | 只改位置：巴掌伸向目標、揮手上下 | 花瓣手；原點在手的中心 |
| `Mound` | (0, −0.16, 0)，平時關閉 | Peek 時開啟、鼓起（往上移、XZ 放大 15%） | 土包；Peek 時小花模型是關的，土包單獨要好看 |
| `TossBone` | 平時關閉 | 丟骨頭時飛行、旋轉 | `SM_Bone`，長約 0.27 m |
| `Vine` | LineRenderer | 藤蔓抽打 | 不是網格，Phase 8 再看 |
| `Dirt` | (0, 0.05, 0) | 噴土特效的位置 | — |

- 要過的姿勢檢查：Peek（只有土包）、鑽出一半、抽打（花擺 ±25°）、咧嘴（嘴放大）、巴掌（花瓣手伸出）、丟骨頭。

## 7. 小樹精與村長

### 小樹精（`Prefabs/Prologue/TrainingSapling.prefab`，PrologueActorsBuilder）

`Model` 縮放 2，保留（同菊花）。

| 節點 | pivot 位置 | 誰動它、怎麼動 | 模型要求 |
| --- | --- | --- | --- |
| `Model` | (0, 0, 0) | 整個開關、從地下升起 | 身體、雙腳、雙眼、頭頂葉子都在底下，不動 |
| `Model/Branch` | (0.24, 0.92, 0)，右側 | TrainingSaplingVisual：甩枝繞 Y −100°～+70°、抬起繞 Z，頭暈時垂下 −35° | 右手樹枝，沿 +X 伸出約 1 m；`BranchHitbox` 的判定跟著它 |
| `Model/Stars` | (0, 2.1, 0)，平時關閉 | 開關 | `SM_DizzyStar` ×5 |
| `AimPoint`／`HudAnchor`／`LockAim` | (0, 0.9, 0)／(0, 2.5, 0)／(0, 0.45, 0) | 處決標記／頭上量條／鎖定 | 不動 |

- 現在只有右手一根會動的樹枝；左手（草稿有）做成 `Model` 底下不動的裝飾。
- 實心碰撞 Capsule r 0.35、h 1.3，身體寬度要包得住它。
- 所有 Renderer 列進 `renderers`（被打發光）。

### 村長（Hub 場景，`ChiefBuilder.Dress`；模型 `CH_Chief`）

不是 prefab。VillageChief 移動與轉動根物件，姿勢全部由 `Hub/VillageChiefPoser` 做。Pivot 是 Unity 座標（m，面向 +Z；村長的右手在 +X）。

| 部件 | Pivot | 用途 |
| --- | --- | --- |
| `Body` | 腰 (0, 0.42, −0.02) | 搖擺、前傾、呼吸 |
| `Cape` | 腰（蒙皮，7 根彈簧骨頭） | 斗篷下襬跟著走路甩 |
| `Leg_L`／`Leg_R` | 髖 (∓0.17, 0.40, −0.02) | 小碎步 |
| `Head`（含鼻、眼、耳、長鬍、兜帽） | 頸 (0, 1.10, −0.04) | 看玩家、點頭、打盹 |
| `Lid_*`、`Brow_*` | 眼睛 | 眼皮（縮放 y，1 = 閉上）、眉毛 |
| `Jaw`（含鬍子、舌頭） | 下巴 (0, 1.225, 0.17)（蒙皮，2 根彈簧骨頭） | 講話張嘴 |
| `Arm_R` | 右肩 | 永遠指向手杖上的手 |
| `Arm_L`、`Fore_L` | 左肩、左肘 | 手勢、揮手 |
| `Staff`（含右掌） | 右掌 (0.50, 0.93, 0.36) | 走路擺動、敲地 |
| `Lantern` | 手杖上的掛勾 (0.80, 1.90, 0.36) | 彈簧擺動，底下有一盞點光源 |
| `MarkerAnchor` | (0, 2.22, 0) | 頭上「!」「?」的位置 |
| `WakeFace` | 1.4 m 高 | 醒來演出的鏡頭看的點（PrologueCutsceneBuilder 建） |

## 8. 狂戰貓（`Prefabs/BerserkerCat.prefab`，BerserkerCatModelBuilder；模型 `CH_BerserkerCat`）

骨架由 Builder 建（`Hips` → `Chest` → `Head`、`Shoulder/Elbow/Hand`、`Hip/Knee/Foot`、`Tail0..6`、`Sword/SwordModel`），姿勢全部由 `Boss/BerserkerCatPoser` 做。Pivot 是 Unity 座標（m，面向 +Z；右手在 +X）。

| 部件 | Pivot／掛在哪 | 用途 |
| --- | --- | --- |
| `Torso`（蒙皮：骨盆、胸） | 腰 (0, 1.25, 0) | 前傾、扭轉、呼吸；含斜背帶 |
| `Belt`、`Cloth_F`、`Cloth_B` | 骨盆；布的軸心在上緣 | 腰布往地面垂、被大腿頂開；魚骨在前片上 |
| `Arm_L`／`Arm_R`（蒙皮：上臂、前臂） | 肩 (∓0.62, 2.10, 0.10)，肘往下 0.72、腕再 0.68 | 兩段式 IK |
| `Leg_L`／`Leg_R`（蒙皮：大腿、小腿） | 髖 (∓0.33, 1.13, 0)，膝往下 0.62、踝再 0.58 | 兩段式 IK |
| `Paw_*`、`Fist_*` | 手腕（零位） | 空手的爪子／握刀的拳頭，擇一顯示；刀柄沿 Y、指節朝 +Z |
| `Foot_*` | 腳踝（零位） | 腳掌貼地、踮腳 |
| `Tail`（蒙皮 7 節，blend shape「Puff」） | (0, 1.30, −0.44) 往 −Z，每節 0.32 | 垂擺、豎直炸毛 |
| `Head`、`Ear_*`、`Jaw` | 頸 (0, 2.40, 0.15)、耳根、下巴 | 壓耳、張嘴；`FaceAim` 是演出特寫看的點 |
| `Eye_*`、`Pupil_*`、`Slit_*`、`Lid_*` | 眼睛 | 紅眼閃（材質 `BerserkerCat_Eye`）、平常與第二階段的瞳孔、眼皮 |
| `Pauldron` | 左肩 | 照比例跟著左上臂 |
| `Bristle_*` | 胸、頭、肩、髖 | 第二階段的鬃毛與毛束，從 0 縮放到 1 |
| `Sword`、`Bell` | 握點（零位；鈴鐺在握點下 0.64） | 刀尖 +Y、刃口 +Z；柄與護手，兩個階段都在 |
| `Spine`、`Blade`、`Crack` | 握點 | 第一階段的鐵刀：刀背與銘文、刀身（反光）、炸開前亮起的裂紋 |
| `Moon`、`MoonGlow`、`MoonHeat`、`Shard_1..6` | 握點；碎鐵片各在自己的中心 | 第二階段的血月刃：暗色刀身（反光）、最亮的刃口與銘文、暗紅熱區、浮著的碎鐵片；由 `BerserkerCatBlade` 切換 |

## 9. 草稿對照與待決事項

草稿整體方向（低面數、平面著色、可愛圓胖）和計畫一致。下面是草稿和企劃書或現有程式對不上的地方，照 CLAUDE.md「先問、不自行改規格」列出，開工那個角色前要先定。

### 全部角色共通

| # | 事項 | 草稿 | 企劃書／程式 | 建議 |
| --- | --- | --- | --- | --- |
| A1 | 面的細碎程度 | 草稿是很密的三角面（估計 1 萬面以上），每個面還有漸層 | 主角 1,500–3,000 面、平面著色、純色格 | 草稿當**造型、比例、配色**的依據，面的密度照預算；Phase 3 先做 OIIA 貓給你看實際效果 |
| A2 | 鬍鬚、細毛 | 貓、狗、村長都有細鬍鬚與毛邊 | 最小細節 3 cm | 鬍鬚改成口鼻上的深色色格，不做幾何 |

### OIIA 貓

| # | 事項 | 草稿 | 企劃書／程式 | 選項 |
| --- | --- | --- | --- | --- |
| C1 | 體型 | 寫實虎斑貓，主要是四腳站立，也有坐姿 | 企劃書：圓胖豆形身體、頭身相連、肉球手；程式：直立 2.5 m 的膠囊，爪子浮空、舉到 2.75 m | (a) 以草稿的**坐姿**為基準（坐著的貓剪影接近現有直立膠囊），前腳做成短胖、肉球朝前，Poser 不改；(b) 四腳站立：Poser 要改成轉前腳，伏低、舉爪、碰撞體都要重調，工作量大 |
| C2 | 尾巴 | 有，長尾 | 企劃書建議加、Poser 不控制 | 加，坐姿時繞到身側 |
| C3 | 項圈 | 草稿沒畫 | 程式要（幻影分身時亮） | 照程式保留 |
| C4 | 幻影 | 紫色鬼火包身體、眼睛發光、有碎片 | 企劃書：重用本體網格，只換 `OiiaCat_Ghost` 材質；幻影 prefab 沒有眼睛 | 鬼火與碎片放 Phase 8 特效；發光眼睛要的話幻影補上眼睛部件（獨立發光材質） |

### 刀盾狗

| # | 事項 | 草稿 | 企劃書／程式 | 選項 |
| --- | --- | --- | --- | --- |
| D1 | 刀 | 雙刃短劍（菱形截面、金色護手、圓柄頭） | 企劃書：單刃寬刀；程式：短刀 `Knife` | 照草稿做雙刃短劍，企劃書跟著改 |
| D2 | 盾背面 | 有木板與握把 | 企劃書沒寫 | 玩家鏡頭在背後，舉盾時看到的大多是背面，建議照草稿做 |
| D3 | 盾的鉚釘 | 約 16 顆 | 現在 8 顆 | 照草稿，每顆 6 邊小凸起，算進盾的面數預算 |

### 大樹守衛

| # | 事項 | 草稿 | 企劃書／程式 | 選項 |
| --- | --- | --- | --- | --- |
| G1 | 臉的位置 | 草稿的尖臉面具 | — | 已定（Dec 23）：臉在最上面，處決標記留在 1.4 m 的樹洞 |
| G2 | 手臂 | 藤蔓扭成的手臂 | — | 已定：靜止下垂，出招抬起；另有兩條較短的背藤 |
| G3 | 樹冠 | 鹿角狀樹枝加葉叢 | — | 已定：照草稿，葉子獨立材質 |
| G4 | 符文 | 胸、腰的橘色符文 | — | 已定：8 條裂縫改成 8 組符文，一階段橘、二階段熾白 |
| G5 | 手與藤蔓的數量 | — | — | 已定：4 條藤蔓（2 手臂、2 背藤） |

### 菊花老師（草稿資料夾是「神祕小花」）

| # | 事項 | 草稿 | 企劃書／程式 | 選項 |
| --- | --- | --- | --- | --- |
| F1 | 表情 | 方塊臉、斜眼、鋸齒的壞笑 | 企劃書：兩個扁球眼＋笑線，驗收要「可愛不詭異」 | 照草稿（神祕、有點壞），驗收標準改成「對話鏡頭下表情清楚」；或柔化成企劃書的笑臉 |
| F2 | 花瓣數 | 約 8 片 | 10 片 | 照草稿 |
| F3 | 沒畫到的部件 | 沒有土包、花瓣手 | 程式需要 `Mound`、`PetalHand`、能縮放的 `Smile` | 照第 6 節補上，造型延續草稿 |

### 小樹精

草稿和企劃書一致。只要注意：只有右手樹枝會動（第 7 節）；藤蔓與葉片的數量要壓在 400–900 面內。

### 村長

Dec 23 使用者決定照草稿做，四項都已定案：柴犬長老、紅色兜帽斗篷、身高約 1.8 m、掛提燈的手杖（提燈用 `M_Palette_Emissive` 加一盞小點光源）。
