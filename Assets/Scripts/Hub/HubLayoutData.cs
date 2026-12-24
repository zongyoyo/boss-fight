using System;
using UnityEngine;

namespace BossFight.Hub
{
    /// <summary>
    /// 休息區的版面（T20）：邊界折線、樹與隱形牆、四個站點、小路、出生點。HubBuilder（Tools > Hub > Build Hub）照這份重建場景；
    /// 執行時 Interactable 讀互動半徑，HubManager 讀走到站位點的速度。
    /// 座標以休息區中心為原點，(x, z) = (東, 北)，公尺；朝向是度，0 = 北（+Z）、順時針。
    /// 輪廓照企劃書的暫定尺寸（南北約 50 m、東西約 36 m，北邊主區、往南收窄成寬 6 m 的小路通往傳送門）；照草圖調整時改 boundary 的點。
    /// 資產在 Assets/ScriptableObjects/Hub/HubLayout.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "HubLayout", menuName = "BossFight/Hub/Hub Layout Data")]
    public class HubLayoutData : ScriptableObject
    {
        [Serializable]
        public class Station
        {
            public HubStationKind kind;
            [Tooltip("互動點（村長、鐵砧、營火、傳送門）的位置 (x, z)")]
            public Vector2 position;
            [Tooltip("站點正面的朝向（度）：玩家站在正面、面向站點")]
            public float facing;
            [Tooltip("玩家離互動點多近（水平距離）時可以互動 (m)")]
            [Min(0f)] public float interactRadius = 3f;
            [Tooltip("打開介面時玩家走到的站位點：沿正面離互動點多遠 (m)")]
            [Min(0f)] public float standDistance = 2f;
            [Tooltip("站點鏡頭的位置：以站位點為原點，(右, 上, 前)，「前」= 從站位點看向互動點")]
            public Vector3 cameraOffset;
            [Tooltip("站點鏡頭看向的點：以站位點為原點，(右, 上, 前)；站點面板在畫面右邊，所以主體擺在畫面左半")]
            public Vector3 cameraLookOffset;
            [Tooltip("站點鏡頭的垂直視角（度）")]
            [Range(10f, 90f)] public float cameraFov = 40f;
        }

        [Header("邊界")]
        [Tooltip("休息區可走範圍的輪廓 (x, z)，依序連成封閉折線；第一排樹種在線上，往外再種幾排，隱形牆在第一排後面")]
        public Vector2[] boundary =
        {
            new Vector2(-18f, 24f), new Vector2(18f, 24f), new Vector2(18f, -2f), new Vector2(12f, -10f),
            new Vector2(1f, -14f), new Vector2(1f, -27f), new Vector2(-5f, -27f), new Vector2(-5f, -14f),
            new Vector2(-16f, -10f), new Vector2(-18f, -2f),
        };
        [Tooltip("地面比邊界往外多鋪多少 (m)")]
        [Min(0f)] public float groundMargin = 14f;

        [Header("樹")]
        [Tooltip("沿邊界種幾排")]
        [Range(1, 3)] public int treeRows = 3;
        [Tooltip("同一排樹的間距 (m)")]
        [Min(0.5f)] public float treeSpacing = 2.6f;
        [Tooltip("排與排的間距（往外）(m)")]
        [Min(0.5f)] public float rowSpacing = 2.4f;
        [Tooltip("每棵樹位置的隨機偏移上限 (m)")]
        [Min(0f)] public float treeJitter = 0.5f;
        [Tooltip("樹高的範圍 (m)")]
        public Vector2 treeHeight = new Vector2(4.5f, 7.5f);
        [Tooltip("樹幹碰撞的半徑 (m)")]
        [Min(0.05f)] public float trunkRadius = 0.3f;
        [Tooltip("隨機種子：一樣的種子重建出一樣的樹")]
        public int treeSeed = 20;

        [Header("隱形牆")]
        [Tooltip("牆在邊界外多遠（第一排樹的後面）(m)")]
        [Min(0f)] public float wallOffset = 1.2f;
        [Min(0.1f)] public float wallHeight = 5f;
        [Min(0.1f)] public float wallThickness = 1f;

        [Header("站點")]
        [Tooltip("中心小屋的位置 (x, z)；村長站在小屋前（stations 的 Chief）")]
        public Vector2 hutPosition = new Vector2(0f, 14f);
        [Tooltip("小屋門口的朝向（度）")]
        public float hutFacing = 180f;
        public Station[] stations =
        {
            new Station
            {
                kind = HubStationKind.Chief, position = new Vector2(0f, 10f), facing = 180f, interactRadius = 3f, standDistance = 2.2f,
                cameraOffset = new Vector3(3.1f, 1.55f, -1.9f), cameraLookOffset = new Vector3(0f, 1.05f, 1.1f), cameraFov = 40f, // 斜前方：村長的臉在兜帽裡，從側面看不到
            },
            new Station
            {
                kind = HubStationKind.Blacksmith, position = new Vector2(12f, 6f), facing = 270f, interactRadius = 2.8f, standDistance = 1.6f,
                cameraOffset = new Vector3(1f, 2f, -3.4f), cameraLookOffset = new Vector3(0.9f, 0.8f, 2f), cameraFov = 45f,
            },
            new Station
            {
                kind = HubStationKind.Campfire, position = new Vector2(-10f, -4f), facing = 90f, interactRadius = 3f, standDistance = 1.9f,
                cameraOffset = new Vector3(-2f, 1.7f, 5.2f), cameraLookOffset = new Vector3(-1f, 0.7f, 0.8f), cameraFov = 40f,
            },
            new Station
            {
                kind = HubStationKind.Portal, position = new Vector2(-2f, -24f), facing = 0f, interactRadius = 3.5f, standDistance = 3f,
                cameraOffset = new Vector3(1f, 2.2f, -4.2f), cameraLookOffset = new Vector3(1f, 2f, 3f), cameraFov = 45f,
            },
        };
        [Tooltip("打開介面時玩家走到站位點的速度 (m/s)")]
        [Min(0.1f)] public float approachSpeed = 3f;

        [Header("小路")]
        [Tooltip("小路從這裡（休息區中心的空地）連到各站點的站位點 (x, z)")]
        public Vector2 plazaCenter = Vector2.zero;
        [Tooltip("中心空地的半徑 (m)")]
        [Min(0f)] public float plazaRadius = 4.6f;
        [Tooltip("廣場周圍的燈柱 (x, z)，照順序兩兩拉繩子掛燈籠（最後一根接回第一根）；中間要留給小路與站點之間的直線")]
        public Vector2[] plazaPosts =
        {
            new Vector2(-7.4f, 4.4f), new Vector2(5.8f, 8.8f), new Vector2(5.8f, -7.6f), new Vector2(-3.6f, -9f),
        };
        [Tooltip("繩子綁在燈柱上的高度 (m)，跟 SM_HubPlaza.py 的 POST_TOP 一樣")]
        [Min(0f)] public float plazaRopeHeight = 5f;
        [Tooltip("繩子中間垂下多少 (m)")]
        [Min(0f)] public float plazaRopeSag = 0.7f;
        [Tooltip("一條繩子掛幾個燈籠")]
        [Range(0, 12)] public int plazaLanterns = 5;
        [Tooltip("每條繩子中間一盞點光源（不投影子）的強度與範圍；顏色同燈籠柱")]
        [Min(0f)] public float plazaLightIntensity = 3f;
        [Min(0f)] public float plazaLightRange = 8f;
        [Tooltip("小路寬 (m)")]
        [Min(0.1f)] public float pathWidth = 2f;

        [Serializable]
        public struct PropPlacement
        {
            [Tooltip("模型 id（ArtLibrary，例如 SM_Barrel）")]
            public string id;
            [Tooltip("位置 (x, z)")]
            public Vector2 position;
            [Tooltip("朝向（度）：模型正面朝這個方向")]
            public float yaw;
            [Min(0.1f)] public float scale;

            public PropPlacement(string id, Vector2 position, float yaw, float scale = 1f)
            {
                this.id = id;
                this.position = position;
                this.yaw = yaw;
                this.scale = scale;
            }
        }

        [Header("佈景（美術 Phase 6，HubSceneryBuilder；純視覺）")]
        [Tooltip("佈景散佈的亂數種子")]
        public int visualSeed = 6;
        [Tooltip("地面網格的外半徑 (m)，以休息區中心量")]
        [Min(20f)] public float groundRadius = 70f;
        [Tooltip("地面三角格的邊長 (m)；平地以外越往外越大")]
        [Min(0.5f)] public float groundCellSize = 1.2f;
        [Tooltip("牆外地面起伏的幅度 (m)")]
        [Min(0f)] public float groundRelief = 1.2f;
        [Tooltip("地面在最外緣升高多少 (m)")]
        [Min(0f)] public float groundRise = 5f;
        [Tooltip("前幾排（有碰撞的）樹後面，再種幾排沒有碰撞的裝飾樹")]
        [Range(0, 8)] public int outerTreeRows = 5;
        [Tooltip("第一排裝飾樹離邊界多遠 (m)")]
        [Min(0f)] public float outerRowStart = 7.2f;
        [Tooltip("裝飾樹排與排的間距 (m)")]
        [Min(0.5f)] public float outerRowSpacing = 3.2f;
        [Tooltip("裝飾樹同一排的間距 (m)")]
        [Min(0.5f)] public float outerTreeSpacing = 3.4f;
        [Tooltip("樹模型的縮放範圍")]
        public Vector2 treeScale = new Vector2(0.9f, 1.25f);
        [Tooltip("可走範圍裡的草密度（叢 / m²）；一塊一塊長（有疏有密），小路、廣場、站點周圍不放")]
        [Min(0f)] public float grassDensity = 2.4f;
        [Tooltip("牆外林帶的草叢密度（叢 / m²）")]
        [Min(0f)] public float forestGrassDensity = 0.3f;
        [Tooltip("牆外道具（灌木、石頭、枯枝、樹樁、倒木）的密度倍率")]
        [Min(0f)] public float propDensity = 1f;
        [Tooltip("出生點、站位點、擺好的小道具周圍多遠不放草 (m)")]
        [Min(0f)] public float sceneryClearance = 1.5f;
        [Tooltip("擺在村子裡的小道具（告示板、木桶、井、菜畦……），HubSceneryBuilder 會加碰撞；不要擋到小路、站位點與站點之間的直線")]
        public PropPlacement[] props =
        {
            new PropPlacement("SM_NoticeBoard", new Vector2(-5f, 11.2f), 156f),
            new PropPlacement("SM_Barrel", new Vector2(3.8f, 12.1f), 20f),
            new PropPlacement("SM_Barrel", new Vector2(4.5f, 12.8f), 75f, 0.9f),
            new PropPlacement("SM_Crate_A", new Vector2(3.9f, 13.8f), 10f),
            new PropPlacement("SM_Woodpile", new Vector2(-3.9f, 14.6f), 0f),
            new PropPlacement("SM_Barrel", new Vector2(10.9f, 9.1f), 140f),
            new PropPlacement("SM_Crate_A", new Vector2(11.9f, 9.4f), 35f),
            new PropPlacement("SM_Crate_B", new Vector2(12.7f, 9.1f), 60f),
            new PropPlacement("SM_Woodpile", new Vector2(-12.6f, -7.2f), 45f),
            new PropPlacement("SM_Fence", new Vector2(-7.6f, -12f), 20f),
            new PropPlacement("SM_Fence", new Vector2(2.6f, -12f), -20f),
            // 廣場外圍（Dec 23；石板上不放東西）：小屋旁的井、路口的指路牌（牌子的方位照這個位置做，搬動要改 SM_HubPlaza.py 的 SIGNS）、長椅
            new PropPlacement("SM_Well", new Vector2(7.2f, 12f), 215f),
            new PropPlacement("SM_Signpost", new Vector2(1.5f, -9.4f), 0f),
            new PropPlacement("SM_Bench", new Vector2(4f, 5.3f), 215f),
            new PropPlacement("SM_Bench", new Vector2(-6.3f, 1.4f), 100f),
            // 往傳送門的小路兩側
            new PropPlacement("SM_Lantern", new Vector2(-4.5f, -14.9f), 90f),
            new PropPlacement("SM_Lantern", new Vector2(0.2f, -18.3f), 180f),
            // 西側：村長的菜園（菜畦之間留 1.4 m 走道，東邊的柵欄留一個口）
            new PropPlacement("SM_GardenBed_A", new Vector2(-11.3f, 8.3f), 0f),
            new PropPlacement("SM_GardenBed_B", new Vector2(-14.9f, 8.3f), 180f),
            new PropPlacement("SM_GardenBed_C", new Vector2(-11.3f, 10.9f), 180f),
            new PropPlacement("SM_GardenBed_D", new Vector2(-14.9f, 10.9f), 0f),
            new PropPlacement("SM_GardenBed_B", new Vector2(-11.3f, 13.5f), 0f),
            new PropPlacement("SM_GardenBed_C", new Vector2(-14.9f, 13.5f), 0f),
            new PropPlacement("SM_Fence", new Vector2(-8.4f, 7.9f), 90f),
            new PropPlacement("SM_Fence", new Vector2(-8.4f, 14.7f), 90f),
            new PropPlacement("SM_Fence", new Vector2(-9.7f, 6.6f), 0f),
            new PropPlacement("SM_Fence", new Vector2(-12.2f, 6.6f), 2f),
            new PropPlacement("SM_Fence", new Vector2(-14.7f, 6.7f), -2f),
            new PropPlacement("SM_Lantern", new Vector2(-8.2f, 9.6f), 180f),
            new PropPlacement("SM_Cart", new Vector2(-7.3f, 16.4f), 205f),
            // 小屋與鐵匠鋪之間：曬衣繩、劈柴的地方
            new PropPlacement("SM_Clothesline", new Vector2(5.4f, 16f), 190f),
            new PropPlacement("SM_Stump_A", new Vector2(11.3f, 15.6f), 0f),
            new PropPlacement("SM_Woodpile", new Vector2(12f, 13.8f), 70f),
            // 菜園後面的小果園與蜂箱
            new PropPlacement("SM_AppleTree_B", new Vector2(-15.2f, 18.4f), 40f),
            new PropPlacement("SM_AppleTree_A", new Vector2(-11.6f, 20.4f), 150f),
            new PropPlacement("SM_AppleTree_B", new Vector2(-8.2f, 18.2f), 200f, 1.1f),
            new PropPlacement("SM_AppleTree_A", new Vector2(-5.6f, 21.6f), 250f, 0.92f),
            new PropPlacement("SM_AppleBasket", new Vector2(-10.2f, 18.7f), 30f),
            new PropPlacement("SM_AppleBasket", new Vector2(-9.6f, 19.1f), 100f, 0.85f),
            new PropPlacement("SM_Beehive_A", new Vector2(-14.4f, 22.3f), 165f),
            new PropPlacement("SM_Beehive_B", new Vector2(-13.2f, 22.6f), 180f),
            // 小屋後面的雞舍（雞的活動範圍在 chickenHome）
            new PropPlacement("SM_Coop", new Vector2(3.4f, 22.5f), 258f),
            new PropPlacement("SM_Lantern", new Vector2(-3.9f, 18.2f), 160f),
            new PropPlacement("SM_Trough", new Vector2(1.6f, 18.1f), 15f),
            new PropPlacement("SM_HayBale_A", new Vector2(4.9f, 18.6f), 20f),
            new PropPlacement("SM_Woodpile", new Vector2(-1.6f, 17.4f), 90f),
            // 東北角
            new PropPlacement("SM_AppleTree_B", new Vector2(11.2f, 20.6f), 310f),
            new PropPlacement("SM_HayBale_B", new Vector2(14.9f, 18.8f), 70f),
            new PropPlacement("SM_HayBale_A", new Vector2(15.8f, 17.2f), 115f),
        };
        [Tooltip("雞的活動範圍：圓心 (x, z)、半徑 (m)；裡面不要擺東西（雞不會避障）")]
        public Vector2 chickenHome = new Vector2(-1.2f, 20.6f);
        [Min(0.5f)] public float chickenRoam = 2.3f;
        [Range(0, 12)] public int chickenCount = 5;

        [Header("靶場（Dec 4，傳送門與鐵匠鋪中間的空地）")]
        [Tooltip("可以被攻擊的稻草人與箭靶（SM_Scarecrow、SM_Target）：HubSceneryBuilder 加實心碰撞、受擊範圍與 RangeTarget。正面朝 yaw")]
        public PropPlacement[] rangeTargets =
        {
            new PropPlacement("SM_Scarecrow", new Vector2(12.6f, -2.6f), 270f),
            new PropPlacement("SM_Target", new Vector2(12.2f, -5.2f), 272f),
            new PropPlacement("SM_Scarecrow", new Vector2(11.2f, -7.6f), 290f),
            new PropPlacement("SM_Target", new Vector2(14.2f, -0.6f), 255f),
        };
        [Tooltip("靶場的裝飾（稻草捆、柵欄、燈籠柱），跟 props 一樣加包住模型的碰撞")]
        public PropPlacement[] rangeProps =
        {
            new PropPlacement("SM_HayBale_A", new Vector2(14.3f, -3.4f), 80f),
            new PropPlacement("SM_HayBale_B", new Vector2(13.3f, -6.4f), 100f),
            new PropPlacement("SM_HayBale_A", new Vector2(9.2f, -8.9f), 20f, 0.9f),
            new PropPlacement("SM_Fence", new Vector2(7.4f, 0.9f), 0f),
            new PropPlacement("SM_Fence", new Vector2(9.9f, 1.0f), 4f),
            new PropPlacement("SM_Lantern", new Vector2(5.9f, 0.8f), 45f),
            new PropPlacement("SM_Lantern", new Vector2(10.6f, -9.3f), 225f),
            new PropPlacement("SM_Lantern", new Vector2(14.8f, 1.2f), 135f),
        };
        [Tooltip("靶可以被鎖定（Dec 4）：鎖定鏡頭的俯視角度（度），純視覺；鏡頭看的點與標記在模型包圍盒的中心")]
        [Range(-10f, 60f)] public float rangeLockPitch = 18f;
        [Tooltip("鎖定靶時鏡頭框住目標用的半徑 (m)，純視覺")]
        [Min(0f)] public float rangeLockFramingRadius = 0.8f;
        [Tooltip("燈籠柱的燈籠中心（模型本地座標，跟 SM_HubRange.py 的 LANTERN_CENTER 一樣）")]
        public Vector3 lanternCenter = new Vector3(0.45f, 1.8f, 0f);
        [Tooltip("燈籠的點光源顏色（不投影子）")]
        public Color lanternLightColor = new Color(1f, 0.76f, 0.42f);
        [Min(0f)] public float lanternLightIntensity = 2f;
        [Min(0f)] public float lanternLightRange = 5f;
        [Tooltip("村長手杖上提燈的亮度與範圍（顏色同燈籠；離他很近，比燈籠柱暗）")]
        [Min(0f)] public float chiefLanternIntensity = 0.95f;
        [Min(0f)] public float chiefLanternRange = 4.5f;

        [Header("出生點")]
        [Tooltip("啟動遊戲時的出生點（營火旁）(x, z)")]
        public Vector2 startSpawn = new Vector2(-7f, -6.5f);
        [Tooltip("啟動時的朝向（度）")]
        public float startFacing = 45f;
        [Tooltip("序章擊倒後的醒來出生點 (x, z)，T25 先不做起身動作")]
        public Vector2 wakeSpawn = new Vector2(-7f, -6.5f);
        [Tooltip("醒來時的朝向（度）")]
        public float wakeFacing = 45f;
        [Tooltip("從 Boss 戰回來的出生點：傳送門往正面多遠 (m)，面向正面（背對傳送門）")]
        [Min(0f)] public float portalSpawnDistance = 5f;

        /// <summary>這個種類的站點；沒有時 null。</summary>
        public Station Get(HubStationKind kind)
        {
            if (stations == null) return null;
            foreach (var s in stations)
            {
                if (s != null && s.kind == kind) return s;
            }
            return null;
        }

        /// <summary>(x, z) 轉成地面上的位置。</summary>
        public static Vector3 Ground(Vector2 p) => new Vector3(p.x, 0f, p.y);

        /// <summary>朝向（度）的水平方向。</summary>
        public static Vector3 Direction(float facing)
        {
            float rad = facing * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
        }
    }
}
