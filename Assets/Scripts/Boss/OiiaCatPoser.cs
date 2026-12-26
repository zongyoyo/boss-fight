using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace BossFight.Boss
{
    /// <summary>爪子的姿勢。</summary>
    public enum PawPose
    {
        /// <summary>踩在地上。</summary>
        Rest,
        /// <summary>舉到臉旁邊（預兆）。</summary>
        Raised,
        /// <summary>往前拍下（出招）。</summary>
        Strike,
    }

    /// <summary>眼睛：每一種是一塊各自貼圖的臉（CH_OiiaCat 的 Eyes_*），順序跟模型一致。</summary>
    public enum OiiaCatEyes
    {
        /// <summary>平常：半瞇著，一臉不爽。</summary>
        Half,
        /// <summary>嚇到、被打。</summary>
        Wide,
        Closed,
        /// <summary>轉暈的漩渦眼。</summary>
        Dizzy,
        /// <summary>第二階段：發紅光的細瞳。</summary>
        Rage,
    }

    /// <summary>招式與待機的動作：每一種是 OiiaCatPoser.acts 的一張姿勢，有些再加上來回的擺動。往後加，不要插在中間。</summary>
    public enum OiiaCatAct
    {
        None,
        /// <summary>待機：壓低身體繞著玩家走。</summary>
        Prowl,
        /// <summary>舔爪子（貓掌連拍的破綻）。</summary>
        Lick,
        /// <summary>甩頭（衝擊波、頭槌之後）。</summary>
        Shake,
        /// <summary>趴在地上（飛撲的破綻）。</summary>
        Sprawl,
        /// <summary>回頭看自己的尾巴（甩尾之後）。</summary>
        LookBack,
        /// <summary>煞不住：四隻腳撐著滑（轉完停下、衝過頭）。</summary>
        Skid,
        /// <summary>弓背炸毛哈氣（後跳前）。</summary>
        Bristle,
        /// <summary>炸著毛往後跳（在空中）。</summary>
        HopBack,
        /// <summary>乾嘔：一下一下往前拱（毛球的預兆）。</summary>
        Gag,
        /// <summary>吐出去。</summary>
        Spit,
        /// <summary>低頭往後縮（頭槌的預兆）。</summary>
        RamReady,
        /// <summary>頭朝前撞過去。</summary>
        Ram,
        /// <summary>翹屁股、尾巴炸毛，回頭瞄準（甩尾的預兆）。</summary>
        TailReady,
        /// <summary>整隻甩過去，尾巴打直。</summary>
        TailWhip,
        /// <summary>縮著身體、右爪收在胸前（殘影爪的預兆）。</summary>
        DashReady,
        /// <summary>伸著爪子從旁邊衝過去。</summary>
        Dash,
        /// <summary>旋轉時兩隻前爪往外張開（陀螺連爪）；疊在旋轉上。</summary>
        SpinClaw,
        /// <summary>突然停住，呆呆看著玩家，過一下歪頭（大迴旋開頭）。</summary>
        Stare,
    }

    /// <summary>
    /// 一個姿勢：各部位離靜止站姿多遠。位置是設計圖上的公尺（乘 OiiaCatPoser.unit 才是遊戲的公尺），+X 右、+Y 上、+Z 前；
    /// 角度是度：x 低頭、y 往右轉、z 往左倒。
    /// </summary>
    [Serializable]
    public struct OiiaCatPose
    {
        public Vector3 hips, hipsTurn, chest, chestTurn;
        [Tooltip("腰拱起來多高（m）")]
        public float arch;
        [Tooltip("頭的朝向（度，不跟著胸口轉）")]
        public Vector3 head;
        [Range(0f, 1f)] public float jaw, ears;
        [Tooltip("四隻腳掌離靜止位置多遠")]
        public Vector3 frontL, frontR, hindL, hindR;
        [Tooltip("腳掌往下勾幾度（左前、右前、左後、右後）")]
        public Vector4 toes;
        [Tooltip("尾巴：x 根部往下垂幾度（0 = 水平往後、90 = 垂直往下、負 = 往上翹）、y 尾尖幾度、z 每一節往右捲幾度")]
        public Vector3 tail;

        public static OiiaCatPose Lerp(in OiiaCatPose a, in OiiaCatPose b, float t) => new OiiaCatPose
        {
            hips = Vector3.LerpUnclamped(a.hips, b.hips, t), hipsTurn = Vector3.LerpUnclamped(a.hipsTurn, b.hipsTurn, t),
            chest = Vector3.LerpUnclamped(a.chest, b.chest, t), chestTurn = Vector3.LerpUnclamped(a.chestTurn, b.chestTurn, t),
            arch = Mathf.LerpUnclamped(a.arch, b.arch, t), head = Vector3.LerpUnclamped(a.head, b.head, t),
            jaw = Mathf.LerpUnclamped(a.jaw, b.jaw, t), ears = Mathf.LerpUnclamped(a.ears, b.ears, t),
            frontL = Vector3.LerpUnclamped(a.frontL, b.frontL, t), frontR = Vector3.LerpUnclamped(a.frontR, b.frontR, t),
            hindL = Vector3.LerpUnclamped(a.hindL, b.hindL, t), hindR = Vector3.LerpUnclamped(a.hindR, b.hindR, t),
            toes = Vector4.LerpUnclamped(a.toes, b.toes, t), tail = Vector3.LerpUnclamped(a.tail, b.tail, t),
        };

        /// <summary>左右對稱的兩隻腳一起設定（out.x 是往外張開多少）。</summary>
        public OiiaCatPose Feet(Vector3 front, Vector3 hind, float frontToes = 0f, float hindToes = 0f)
        {
            var p = this;
            p.frontR = front;
            p.frontL = new Vector3(-front.x, front.y, front.z);
            p.hindR = hind;
            p.hindL = new Vector3(-hind.x, hind.y, hind.z);
            p.toes = new Vector4(frontToes, frontToes, hindToes, hindToes);
            return p;
        }

        internal const int Channels = 37;

        internal void Write(float[] a)
        {
            int i = 0;
            void V(Vector3 v) { a[i++] = v.x; a[i++] = v.y; a[i++] = v.z; }
            V(hips); V(hipsTurn); V(chest); V(chestTurn); V(head); V(tail); V(frontL); V(frontR); V(hindL); V(hindR);
            a[i++] = arch; a[i++] = jaw; a[i++] = ears;
            for (int k = 0; k < 4; k++) a[i++] = toes[k];
        }

        internal static OiiaCatPose Read(float[] a)
        {
            int i = 0;
            Vector3 V() => new Vector3(a[i++], a[i++], a[i++]);
            var p = new OiiaCatPose { hips = V(), hipsTurn = V(), chest = V(), chestTurn = V(), head = V(), tail = V(), frontL = V(), frontR = V(), hindL = V(), hindR = V() };
            p.arch = a[i++]; p.jaw = a[i++]; p.ears = a[i++];
            p.toes = new Vector4(a[i++], a[i++], a[i++], a[i++]);
            return p;
        }
    }

    /// <summary>
    /// OIIA 貓的程序化姿勢（四腳站立的虎斑貓）：招式呼叫 SetXxx 指定要做什麼，這裡混出目標姿勢、用彈簧靠過去，再算脊椎、四條腿（兩段式 IK）、尾巴、耳朵與眼睛。
    /// 沒有人指定時自己會呼吸、眨眼、甩尾巴、抖耳朵、看著玩家、走路換腳；離地時自動換成跳躍的姿勢。
    /// 旋轉只轉 Model，不影響 Boss 根物件的面向。只改外觀，招式判定、時間都不看這裡。
    /// 骨頭由 Editor/OiiaCatModelBuilder 指派；這裡的數字全是視覺參數，重建 prefab 會蓋回程式裡的預設值。
    /// </summary>
    [DefaultExecutionOrder(-50)] // 先擺好骨頭，BossBodyBlocker 才照新的位置擋人
    [DisallowMultipleComponent]
    public class OiiaCatPoser : MonoBehaviour, IBossReactionPoser
    {
        /// <summary>一條腿：上段、下段、腳掌三根骨頭（都直接掛在 Model 底下），socket 是關節接在胸口或臀部的位置。</summary>
        [Serializable]
        public class Leg
        {
            public Transform upper, lower, foot;
            [Tooltip("靜止時的關節（設計圖的公尺，Model 空間）：肩／髖、肘／膝、腕／踝、腳掌踩的點")]
            public Vector3 socket, joint, ankle, ground;
        }

        /// <summary>一種動作的姿勢與混合方式。</summary>
        [Serializable]
        public struct Act
        {
            public OiiaCatAct act;
            public OiiaCatPose pose;
            [Tooltip("幾秒混進來")]
            [Min(0.02f)] public float enter;
            [Tooltip("頭照姿勢擺的比例；0 = 一直看著玩家")]
            [Range(0f, 1f)] public float ownHead;
            [Tooltip("腳不踩在地上（衝、跳、滑、甩），整隻跟著身體走")]
            public bool loose;
        }

        [Header("骨頭（由 OiiaCatModelBuilder 指派）")]
        [Tooltip("整個模型的根（支點在腳底）；旋轉、倒地都轉它")]
        public Transform model;
        public Transform hips, waist, chest, head, jaw, earL, earR;
        public Transform[] tail = Array.Empty<Transform>();
        [Tooltip("左前、右前、左後、右後")]
        public Leg[] legs = Array.Empty<Leg>();
        [Tooltip("靜止時的位置（設計圖的公尺）")]
        public Vector3 hipsRest, waistRest, chestRest, headRest, tailRest;
        [Tooltip("設計圖的 1 m 是遊戲裡的幾公尺")]
        [Min(0.01f)] public float unit = 1.2f;
        [Tooltip("一節尾巴的長度（遊戲的公尺）")]
        [Min(0.01f)] public float tailSegment = 0.2f;

        [Header("臉與發光（由 OiiaCatModelBuilder 指派）")]
        [Tooltip("順序照 OiiaCatEyes")]
        public GameObject[] eyes = Array.Empty<GameObject>();
        [Tooltip("第 2 個材質是條紋發光的 Renderer")]
        public Renderer[] glowRenderers = Array.Empty<Renderer>();
        [Tooltip("轉得快時拖出來的光弧")]
        public TrailRenderer[] spinTrails = Array.Empty<TrailRenderer>();
        [Tooltip("擋住玩家的身體；玩家被牆卡住推不開時，整隻往後讓（可留空）")]
        public BossBodyBlocker blocker;
        [Tooltip("看著這隻 Boss 的目標；幻影留空（看正前方）")]
        public BossController boss;
        [Tooltip("第二階段身上的電光：強度跟條紋的紅光一起亮起來（可留空）")]
        public Hazards.ElectricArcs aura;

        [Header("姿勢")]
        public OiiaCatPose stand = new OiiaCatPose { tail = new Vector3(60f, 38f, 0f) };
        public OiiaCatPose sit = new OiiaCatPose
        {
            hips = new Vector3(0f, -0.86f, 0.24f), hipsTurn = new Vector3(-52f, 0f, 0f), chest = new Vector3(0f, -0.10f, -0.26f), chestTurn = new Vector3(-42f, 0f, 0f), arch = -0.02f,
            tail = new Vector3(52f, 4f, 17f),
        }.Feet(new Vector3(-0.09f, 0f, -0.34f), new Vector3(0.10f, 0f, 0.58f));
        [Tooltip("伏低：胸口貼地、屁股翹著")]
        public OiiaCatPose crouched = new OiiaCatPose
        {
            hips = new Vector3(0f, -0.24f, 0.10f), hipsTurn = new Vector3(12f, 0f, 0f), chest = new Vector3(0f, -0.60f, 0.02f), chestTurn = new Vector3(5f, 0f, 0f), arch = -0.04f,
            head = new Vector3(-4f, 0f, 0f), ears = 0.3f, tail = new Vector3(4f, -40f, 0f),
        }.Feet(new Vector3(0.09f, 0f, 0.14f), new Vector3(0.07f, 0f, 0.04f));
        [Tooltip("抬頭長叫")]
        public OiiaCatPose yowl = new OiiaCatPose
        {
            hips = new Vector3(0f, -0.08f, 0f), hipsTurn = new Vector3(-5f, 0f, 0f), chest = new Vector3(0f, 0.05f, -0.03f), chestTurn = new Vector3(-13f, 0f, 0f),
            head = new Vector3(-46f, 0f, 0f), jaw = 1f, ears = 0.4f, tail = new Vector3(-25f, -70f, 0f),
        }.Feet(new Vector3(0.05f, 0f, 0f), new Vector3(0.06f, 0f, 0.05f));
        [Tooltip("起跳往上：整隻拉長")]
        public OiiaCatPose leap = new OiiaCatPose
        {
            hips = new Vector3(0f, -0.08f, -0.12f), hipsTurn = new Vector3(-22f, 0f, 0f), chest = new Vector3(0f, 0.20f, 0.20f), chestTurn = new Vector3(-30f, 0f, 0f), arch = -0.07f,
            head = new Vector3(6f, 0f, 0f), jaw = 0.25f, ears = 0.45f, tail = new Vector3(12f, 4f, 0f),
        }.Feet(new Vector3(-0.04f, 1.05f, 0.72f), new Vector3(0f, 0.42f, -0.86f), -8f, 88f);
        [Tooltip("往下撲：前腳先伸出去")]
        public OiiaCatPose dive = new OiiaCatPose
        {
            hips = new Vector3(0f, 0.24f, 0.10f), hipsTurn = new Vector3(26f, 0f, 0f), chest = new Vector3(0f, -0.10f, 0.02f), chestTurn = new Vector3(24f, 0f, 0f), arch = 0.18f,
            head = new Vector3(-6f, 0f, 0f), jaw = 0.55f, ears = 0.5f, tail = new Vector3(-40f, -72f, 0f),
        }.Feet(new Vector3(0.07f, 0.34f, 0.62f), new Vector3(0.05f, 0.62f, 0.50f), -42f, 12f);
        [Tooltip("旋轉：四隻腳收到肚子底下、弓背、尾巴豎直，像一顆陀螺")]
        public OiiaCatPose spun = new OiiaCatPose
        {
            hips = new Vector3(0f, 0.02f, 0.36f), hipsTurn = new Vector3(24f, 0f, 0f), chest = new Vector3(0f, 0.02f, -0.28f), chestTurn = new Vector3(-20f, 0f, 0f), arch = 0.26f,
            head = new Vector3(-2f, 0f, 0f), ears = 0.12f, tail = new Vector3(-74f, -96f, 0f),
        }.Feet(new Vector3(-0.19f, 0f, -0.52f), new Vector3(-0.19f, 0f, 0.62f));
        [Tooltip("轉暈：四隻腳撐開、頭繞圈")]
        public OiiaCatPose stunned = new OiiaCatPose
        {
            hips = new Vector3(0f, -0.13f, 0f), chest = new Vector3(0f, -0.15f, 0f), chestTurn = new Vector3(4f, 0f, 0f), head = new Vector3(14f, 0f, 0f), jaw = 0.32f, ears = 0.75f,
            tail = new Vector3(70f, 60f, 0f),
        }.Feet(new Vector3(0.13f, 0f, 0.05f), new Vector3(0.12f, 0f, -0.05f));
        [Tooltip("倒在地上：四隻腳伸直")]
        public OiiaCatPose dead = new OiiaCatPose
        {
            chestTurn = new Vector3(-4f, 0f, 0f), head = new Vector3(-8f, 0f, 0f), jaw = 0.28f, ears = 0.5f, tail = new Vector3(8f, -10f, 0f),
        }.Feet(new Vector3(-0.06f, 0f, 0.22f), new Vector3(-0.06f, 0f, -0.18f), 45f, 45f);

        [Header("拍擊（右爪；左爪左右對稱，疊在上面的姿勢上）")]
        [Tooltip("一隻前腳舉起來時的身體")]
        public OiiaCatPose rearOne = new OiiaCatPose
        {
            hips = new Vector3(0f, -0.16f, 0.04f), hipsTurn = new Vector3(-9f, 0f, 0f), chest = new Vector3(-0.07f, 0.10f, -0.10f), chestTurn = new Vector3(-13f, 9f, 7f), tail = new Vector3(20f, -10f, 0f),
        };
        [Tooltip("兩隻前腳都離地時的身體：用後腳撐起來")]
        public OiiaCatPose rearBoth = new OiiaCatPose
        {
            hips = new Vector3(0f, -0.30f, 0.05f), hipsTurn = new Vector3(-27f, 0f, 0f), chest = new Vector3(0f, 0.36f, -0.16f), chestTurn = new Vector3(-36f, 0f, 0f), ears = 0.35f, jaw = 0.3f,
            hindL = new Vector3(-0.05f, 0f, 0.12f), hindR = new Vector3(0.05f, 0f, 0.12f), tail = new Vector3(30f, 0f, 0f),
        };
        [Tooltip("拍下去時身體跟著往前送")]
        public OiiaCatPose strikePush = new OiiaCatPose
        {
            chest = new Vector3(-0.05f, -0.12f, 0.26f), chestTurn = new Vector3(16f, -16f, -7f), head = new Vector3(4f, -6f, 0f), hips = new Vector3(0f, 0.04f, 0.12f),
        };
        public Vector3 pawRaised = new Vector3(0.27f, 1.66f, 0.22f);
        public Vector3 pawStrike = new Vector3(-0.24f, 0.42f, 0.92f);
        [Tooltip("舉起、拍下時腳掌往下勾幾度（負 = 肉球朝前）")]
        public float raisedToes = -78f, strikeToes = -22f;
        [Tooltip("拍下的那隻腳掌放大幾倍（看得清楚是哪一隻）")]
        [Min(1f)] public float strikePawSize = 1.35f;
        [Tooltip("拍下去後多久收回來踩地（秒）；另一隻這時已經舉起來，看得出下一下是哪一隻")]
        [Min(0f)] public float strikeHold = 0.2f;

        [Header("動作（照 OiiaCatAct；姿勢疊在站姿上）")]
        public Act[] acts =
        {
            new Act { act = OiiaCatAct.Prowl, enter = 0.22f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.17f, 0.02f), chest = new Vector3(0f, -0.33f, 0.08f), chestTurn = new Vector3(4f, 0f, 0f),
                head = new Vector3(8f, 0f, 0f), ears = 0.12f, tail = new Vector3(34f, 2f, 0f),
            } },
            new Act { act = OiiaCatAct.Lick, enter = 0.22f, ownHead = 0.8f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.20f, 0.03f), hipsTurn = new Vector3(-10f, 0f, 0f), chest = new Vector3(-0.05f, 0.03f, -0.08f), chestTurn = new Vector3(-8f, 5f, 4f),
                head = new Vector3(16f, 10f, -9f), jaw = 0.12f, frontR = new Vector3(-0.17f, 1.16f, 0.36f), toes = new Vector4(0f, -62f, 0f, 0f), tail = new Vector3(30f, -14f, 5f),
            } },
            new Act { act = OiiaCatAct.Shake, enter = 0.12f, ownHead = 0.85f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.06f, -0.04f), chest = new Vector3(0f, -0.12f, -0.04f), chestTurn = new Vector3(5f, 0f, 0f), head = new Vector3(14f, 0f, 0f), ears = 0.45f, tail = new Vector3(48f, 24f, 0f),
            }.Feet(new Vector3(0.10f, 0f, 0.04f), new Vector3(0.08f, 0f, -0.02f)) },
            new Act { act = OiiaCatAct.Sprawl, enter = 0.1f, ownHead = 0.4f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.44f, -0.04f), hipsTurn = new Vector3(4f, 0f, 0f), chest = new Vector3(0f, -0.62f, 0.06f), chestTurn = new Vector3(3f, 0f, 0f), arch = -0.03f,
                head = new Vector3(-6f, 0f, 0f), jaw = 0.2f, ears = 0.6f, tail = new Vector3(30f, 8f, 0f),
            }.Feet(new Vector3(0.27f, 0f, 0.38f), new Vector3(0.26f, 0f, -0.36f)) },
            new Act { act = OiiaCatAct.LookBack, enter = 0.2f, ownHead = 1f, pose = new OiiaCatPose
            {
                hips = new Vector3(0.05f, -0.06f, 0f), hipsTurn = new Vector3(0f, -16f, 0f), chest = new Vector3(0.05f, -0.03f, -0.04f), chestTurn = new Vector3(0f, 24f, 4f),
                head = new Vector3(6f, 96f, 8f), ears = 0.1f, tail = new Vector3(2f, -26f, 15f),
            } },
            new Act { act = OiiaCatAct.Skid, enter = 0.07f, loose = true, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.34f, 0.02f), hipsTurn = new Vector3(-14f, 0f, 0f), chest = new Vector3(0f, -0.20f, -0.14f), chestTurn = new Vector3(-10f, 0f, 0f), arch = 0.05f,
                head = new Vector3(-6f, 0f, 0f), jaw = 0.4f, ears = 0.8f, tail = new Vector3(-30f, -50f, 0f),
            }.Feet(new Vector3(0.17f, 0f, 0.36f), new Vector3(0.17f, 0f, 0.34f), -16f, -10f) },
            new Act { act = OiiaCatAct.Bristle, enter = 0.07f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, 0.10f, 0.26f), hipsTurn = new Vector3(24f, 0f, 0f), chest = new Vector3(0f, 0.06f, -0.20f), chestTurn = new Vector3(-15f, 0f, 0f), arch = 0.36f,
                head = new Vector3(8f, 0f, 0f), jaw = 0.85f, ears = 1f, tail = new Vector3(-78f, -98f, 0f),
            }.Feet(new Vector3(-0.06f, 0f, -0.22f), new Vector3(-0.06f, 0f, 0.30f)) },
            new Act { act = OiiaCatAct.HopBack, enter = 0.06f, loose = true, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, 0.12f, 0.25f), hipsTurn = new Vector3(26f, 0f, 0f), chest = new Vector3(0f, 0.12f, -0.19f), chestTurn = new Vector3(-19f, 0f, 0f), arch = 0.37f,
                head = new Vector3(4f, 0f, 0f), jaw = 0.9f, ears = 1f, tail = new Vector3(-66f, -84f, 0f),
            }.Feet(new Vector3(0.10f, 0.10f, 0.14f), new Vector3(0.10f, 0.08f, -0.04f), 24f, 30f) },
            new Act { act = OiiaCatAct.Gag, enter = 0.12f, ownHead = 0.9f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, 0.02f, 0.05f), hipsTurn = new Vector3(6f, 0f, 0f), chest = new Vector3(0f, -0.27f, 0.04f), chestTurn = new Vector3(16f, 0f, 0f), arch = 0.10f,
                head = new Vector3(24f, 0f, 0f), jaw = 0.45f, ears = 0.55f, tail = new Vector3(60f, 40f, 0f),
            }.Feet(new Vector3(0.10f, 0f, 0.06f), new Vector3(0.05f, 0f, 0f)) },
            new Act { act = OiiaCatAct.Spit, enter = 0.04f, ownHead = 0.7f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.02f, 0.16f), chest = new Vector3(0f, -0.02f, 0.30f), chestTurn = new Vector3(4f, 0f, 0f), head = new Vector3(-12f, 0f, 0f), jaw = 1f, ears = 0.8f, tail = new Vector3(0f, -20f, 0f),
            }.Feet(new Vector3(0.10f, 0f, 0.10f), new Vector3(0.05f, 0f, 0f)) },
            new Act { act = OiiaCatAct.RamReady, enter = 0.16f, ownHead = 0.75f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.10f, -0.24f), hipsTurn = new Vector3(8f, 0f, 0f), chest = new Vector3(0f, -0.36f, -0.22f), chestTurn = new Vector3(18f, 0f, 0f), arch = 0.14f,
                head = new Vector3(38f, 0f, 0f), ears = 1f, tail = new Vector3(-12f, -40f, 0f),
            }.Feet(new Vector3(0.10f, 0f, 0.02f), new Vector3(0.07f, 0f, -0.12f)) },
            new Act { act = OiiaCatAct.Ram, enter = 0.04f, ownHead = 1f, loose = true, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.02f, 0.20f), hipsTurn = new Vector3(-6f, 0f, 0f), chest = new Vector3(0f, -0.20f, 0.36f), chestTurn = new Vector3(10f, 0f, 0f), arch = -0.04f,
                head = new Vector3(44f, 0f, 0f), ears = 1f, tail = new Vector3(4f, 0f, 0f),
            }.Feet(new Vector3(0f, 0.30f, -0.20f), new Vector3(0f, 0.16f, -0.72f), 60f, 70f) },
            new Act { act = OiiaCatAct.TailReady, enter = 0.14f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, 0.10f, -0.06f), hipsTurn = new Vector3(18f, 0f, 0f), chest = new Vector3(0f, -0.34f, -0.02f), chestTurn = new Vector3(8f, 0f, 0f),
                ears = 0.7f, jaw = 0.1f, tail = new Vector3(-34f, -52f, 0f),
            }.Feet(new Vector3(0.12f, 0f, 0.08f), new Vector3(0.08f, 0f, 0.02f)) },
            new Act { act = OiiaCatAct.TailWhip, enter = 0.03f, ownHead = 0.6f, loose = true, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.02f, 0.08f), hipsTurn = new Vector3(4f, 0f, 0f), chest = new Vector3(0f, -0.24f, -0.06f), chestTurn = new Vector3(4f, 0f, 0f), arch = 0.08f,
                jaw = 0.5f, ears = 0.9f, tail = new Vector3(20f, 4f, 0f),
            }.Feet(new Vector3(0.10f, 0f, 0f), new Vector3(0.04f, 0f, 0.20f)) },
            new Act { act = OiiaCatAct.DashReady, enter = 0.14f, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.10f, -0.16f), hipsTurn = new Vector3(4f, 0f, 0f), chest = new Vector3(-0.04f, -0.30f, -0.18f), chestTurn = new Vector3(8f, 14f, 6f),
                head = new Vector3(2f, -8f, 0f), ears = 0.85f, frontR = new Vector3(0.10f, 0.74f, 0.02f), toes = new Vector4(0f, -50f, 0f, 0f), tail = new Vector3(-18f, -44f, 0f),
            } },
            new Act { act = OiiaCatAct.Dash, enter = 0.04f, loose = true, pose = new OiiaCatPose
            {
                hips = new Vector3(0f, -0.04f, 0.16f), hipsTurn = new Vector3(-4f, 0f, 0f), chest = new Vector3(0f, -0.10f, 0.28f), chestTurn = new Vector3(4f, -14f, -14f),
                head = new Vector3(2f, 10f, 0f), jaw = 0.5f, ears = 0.9f, frontR = new Vector3(0.42f, 0.82f, 0.62f), frontL = new Vector3(0f, 0.26f, -0.44f),
                hindL = new Vector3(0f, 0.22f, -0.74f), hindR = new Vector3(0f, 0.30f, -0.58f), toes = new Vector4(60f, -24f, 80f, 70f), tail = new Vector3(2f, -6f, 0f),
            } },
            new Act { act = OiiaCatAct.Stare, enter = 0.05f, pose = new OiiaCatPose
            {
                chest = new Vector3(0f, 0.03f, 0f), chestTurn = new Vector3(-4f, 0f, 0f), head = new Vector3(2f, 0f, 0f), tail = new Vector3(74f, 70f, 0f),
            } },
        };
        [Tooltip("呆看時歪頭：幾秒後歪、歪幾度")]
        public Vector2 stareTilt = new Vector2(0.42f, 19f);
        [Tooltip("旋轉時張開爪子：疊在陀螺的姿勢上")]
        public OiiaCatPose clawSpun = new OiiaCatPose
        {
            hips = new Vector3(0f, -0.08f, 0.30f), hipsTurn = new Vector3(4f, 0f, 0f), chest = new Vector3(0f, 0.16f, -0.24f), chestTurn = new Vector3(-26f, 0f, 0f), arch = 0.14f,
            head = new Vector3(2f, 0f, 0f), jaw = 0.6f, ears = 0.6f, tail = new Vector3(-20f, -50f, 0f),
        }.Feet(new Vector3(0.66f, 0.92f, -0.10f), new Vector3(-0.10f, 0f, 0.46f), -40f, 0f);
        [Tooltip("舔的幅度（度）與每秒幾下")]
        public float lickNod = 9f;
        [Min(0f)] public float lickRate = 2.6f;
        [Tooltip("甩頭的幅度（度）與每秒幾下")]
        public float shakeAngle = 30f;
        [Min(0f)] public float shakeRate = 5.5f;
        [Tooltip("乾嘔：每秒拱幾下、拱多高（m）")]
        [Min(0f)] public float gagRate = 3.4f;
        [Min(0f)] public float gagHeave = 0.2f;
        [Tooltip("甩尾時每一節尾巴往後拖幾度")]
        public float whipCurl = 11f;
        [Tooltip("甩尾時尾巴粗幾倍")]
        [Min(1f)] public float whipPuff = 1.9f;
        [Tooltip("待機走動時左右肩輪流沉下去多少（m）")]
        [Min(0f)] public float prowlRoll = 0.05f;

        [Header("大迴旋：鑽頭、轉暈")]
        [Tooltip("頭下腳上往下鑽：前腳併攏伸直當鑽尖（姿勢是平放的，由 drillPitch 轉成朝下）")]
        public OiiaCatPose drilled = new OiiaCatPose
        {
            hips = new Vector3(0f, 0.10f, -0.10f), hipsTurn = new Vector3(2f, 0f, 0f), chest = new Vector3(0f, 0.10f, 0.14f), chestTurn = new Vector3(4f, 0f, 0f), arch = -0.02f,
            head = new Vector3(22f, 0f, 0f), jaw = 0.1f, ears = 1f, tail = new Vector3(-4f, -4f, 0f),
        }.Feet(new Vector3(-0.17f, 0.86f, 1.02f), new Vector3(-0.14f, 0.66f, -0.92f), 64f, 88f);
        [Tooltip("往下鑽時整隻轉幾度（90 = 頭正對地面）")]
        public float drillPitch = 90f;
        [Tooltip("翻過去的時間（秒）")]
        [Min(0.01f)] public float drillTime = 0.12f;
        [Tooltip("一屁股坐倒：後腳往前攤開、前腳撐著、頭繞圈")]
        public OiiaCatPose plopped = new OiiaCatPose
        {
            hips = new Vector3(0f, -0.90f, 0.20f), hipsTurn = new Vector3(-58f, 0f, 0f), chest = new Vector3(0f, -0.20f, -0.30f), chestTurn = new Vector3(-36f, 0f, 0f), arch = 0.10f,
            head = new Vector3(12f, 0f, 0f), jaw = 0.4f, ears = 0.7f, tail = new Vector3(24f, 6f, 9f),
        }.Feet(new Vector3(0.12f, 0f, -0.22f), new Vector3(0.24f, 0f, 0.66f), 0f, -34f);
        [Tooltip("像快停的陀螺：晃多久才坐倒（秒）")]
        [Min(0.1f)] public float toppleTime = 1.35f;
        [Tooltip("剛開始晃時的轉速（度/秒）")]
        [Min(0f)] public float toppleSpin = 1500f;
        [Tooltip("歪幾度：開始、坐倒前")]
        public Vector2 toppleLean = new Vector2(7f, 23f);
        [Tooltip("歪的方向每秒繞幾圈：開始、坐倒前")]
        public Vector2 toppleRate = new Vector2(3f, 1.15f);

        [Header("被打、第二階段（疊加）")]
        public OiiaCatPose flinched = new OiiaCatPose { chest = new Vector3(0f, 0.02f, -0.12f), head = new Vector3(-18f, 0f, 0f), hips = new Vector3(0f, -0.06f, -0.06f), arch = 0.08f, ears = 0.85f, jaw = 0.35f };
        public OiiaCatPose enraged = new OiiaCatPose { chest = new Vector3(0f, -0.08f, 0.02f), hips = new Vector3(0f, 0.03f, 0f), arch = 0.07f, ears = 0.35f, tail = new Vector3(-72f, -96f, 0f) };

        [Header("彈簧（每秒弧度；約 3.4 / rate 秒到位）與阻尼")]
        [Min(0.1f)] public float poseRate = 15f;
        [Min(0.1f)] public float raiseRate = 24f;
        [Min(0.1f)] public float strikeRate = 58f;
        [Range(0.1f, 1f)] public float poseDamping = 0.62f;

        [Header("扭屁股、暈眩搖晃")]
        [Tooltip("扭屁股左右擺（m、度）與每秒幾下")]
        [Min(0f)] public float wiggleShift = 0.13f;
        public float wiggleAngle = 15f;
        [Min(0f)] public float wiggleRate = 4.5f;
        public float wobbleAngle = 7f;
        [Tooltip("暈眩時頭繞圈的角度")]
        public float dizzyHead = 16f;
        [Min(0f)] public float wobbleRate = 1.1f;

        [Header("旋轉")]
        [Tooltip("停止旋轉後轉回正面的速度（度/秒）")]
        [Min(1f)] public float spinSettleSpeed = 900f;
        [Tooltip("轉速變化（度/秒²）")]
        [Min(1f)] public float spinAcceleration = 2400f;
        [Tooltip("轉速到這裡就完全收成陀螺的姿勢（度/秒）")]
        [Min(1f)] public float spinGatherSpeed = 420f;
        [Tooltip("轉速超過這個值才拖出光弧（度/秒）")]
        [Min(1f)] public float spinTrailSpeed = 480f;

        [Header("受擊（Flinch）")]
        [Tooltip("被打時往後仰的角度（度），strength = 1 時")]
        public float flinchAngle = 5f;
        [Tooltip("彈回原狀的時間（秒）")]
        [Min(0.01f)] public float flinchTime = 0.24f;

        [Header("倒地（血量歸零）")]
        [Range(0f, 90f)] public float fallAngle = 86f;
        [Tooltip("倒下花的時間（秒），越倒越快")]
        [Min(0.01f)] public float fallTime = 0.6f;
        [Tooltip("倒平時身體中心離地多高（設計圖的公尺，約半個身寬）")]
        [Min(0f)] public float fallHeight = 0.56f;

        [Header("身體的朝向（模型轉多少，根物件不動）")]
        [Tooltip("SetHeading 轉過去的速度（每秒弧度的彈簧）")]
        [Min(0.1f)] public float headingRate = 13f;

        [Header("站位")]
        [Tooltip("平常整隻往後挪多少（設計圖的公尺）：根物件的位置在胸口，前面的攻擊距離才對得上；旋轉時回到中心")]
        public float backset = 0.42f;
        [Tooltip("玩家背後是牆、推不開時，整隻最多往後讓多少（設計圖的公尺），臉才不會埋住玩家")]
        [Min(0f)] public float makeRoom = 0.92f;
        [Tooltip("屁股後面離場地邊緣不到多少就往前挪（m）")]
        [Min(0f)] public float wallGap = 0.2f;
        public OiiaCatFeet feet = new OiiaCatFeet();

        [Header("小動作")]
        [Tooltip("看著玩家：左右、上下最多幾度")]
        public Vector2 lookLimit = new Vector2(58f, 32f);
        [Min(0.1f)] public float lookRate = 9f;
        [Tooltip("呼吸的幅度（m）與每秒幾次")]
        [Min(0f)] public float breath = 0.014f;
        [Min(0f)] public float breathRate = 0.42f;
        [Tooltip("甩尾巴（度、每秒幾次）")]
        public float tailSway = 12f;
        [Min(0f)] public float tailSwayRate = 0.38f;
        [Tooltip("眨眼：間隔（秒，隨機範圍）與閉多久")]
        public Vector2 blinkInterval = new Vector2(2.2f, 5.5f);
        [Min(0f)] public float blinkTime = 0.11f;
        [Tooltip("耳朵往後貼的角度")]
        public Vector3 earsFlat = new Vector3(-34f, 18f, -46f);
        [Min(0f)] public float jawOpen = 36f;

        [Header("第二階段")]
        [Tooltip("一開始就是第二階段的外觀（幻影）")]
        public bool startEnraged;
        [ColorUsage(true, true)] public Color glowColor = new Color(2.5f, 0.2f, 0.09f, 1f);
        [Tooltip("紅光明暗起伏：最暗的比例、每秒幾次")]
        [Range(0f, 1f)] public float glowLow = 0.55f;
        [Min(0f)] public float glowRate = 1.1f;
        [Tooltip("尾巴炸毛時粗幾倍")]
        [Min(1f)] public float tailPuff = 1.45f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        const float SpinStill = 20f; // 度/秒；演出的轉速曲線收尾時會留下一點點，當成停了，不然臉會一直歪著

        // 招式指定的目標
        readonly PawPose[] paws = new PawPose[2]; // 左、右
        readonly float[] strikeAge = new float[2];
        float crouchTarget, lookUpTarget, spinTarget;
        bool wiggle, wobble, sitting, fallen, rage, drilling, toppling;
        OiiaCatAct act;
        float headingTarget, whipFrom, whipTime, whipTimer;

        // 目前的權重
        float crouch, lookUp, wiggleWeight, wobbleWeight, sitWeight, air, rise, spinWeight, fallWeight, rageWeight, glow;
        float spinSpeed, spinAngle, time, ground, side = 1f;
        float heading, headingSpeed, yaw, actTime;
        float drill, plop, toppleTimer, toppleFrom, toppleTurn, leanPhase, lean;
        readonly float[] actWeight = new float[Enum.GetValues(typeof(OiiaCatAct)).Length];
        bool loose;
        Vector3 lastPosition, velocity;
        Vector3 flinchAxis;
        float flinchStrength, flinchTimer, startleTimer, earsTimer;

        // 彈簧
        readonly float[] target = new float[OiiaCatPose.Channels], value = new float[OiiaCatPose.Channels], speed = new float[OiiaCatPose.Channels];
        Vector2 look, lookSpeed;
        Vector3[] tailDir, tailSpin;
        float[] planted;
        readonly Vector3[] homes = new Vector3[OiiaCatFeet.Count];
        readonly bool[] lifted = new bool[OiiaCatFeet.Count];
        readonly float[] strikeSize = { 1f, 1f };

        float blinkTimer, blinkClosed, flickTimer, flick, flickSide;
        OiiaCatEyes shownEyes;
        bool eyesShown, started;
        float backOff, cornered;
        MaterialPropertyBlock glowBlock;

        /// <summary>目前轉速（度/秒）。</summary>
        public float SpinSpeed => spinSpeed;
        /// <summary>招式要的轉速（度/秒）。</summary>
        public float SpinTarget => spinTarget;
        /// <summary>坐著（開場、轉階段對視）。</summary>
        public bool IsSitting => sitting;
        public OiiaCatEyes Eyes => shownEyes;

        // ---------- 招式與演出呼叫 ----------

        public void SetPaw(bool right, PawPose pose)
        {
            paws[right ? 1 : 0] = pose;
            strikeAge[right ? 1 : 0] = 0f;
            if (pose != PawPose.Rest) Ready();
        }

        /// <summary>伏低程度 0..1。</summary>
        public void SetCrouch(float t)
        {
            crouchTarget = Mathf.Clamp01(t);
            if (t > 0f) Ready();
        }

        // 要出不轉的招：站起來、停下還在轉的身體（開場結束時貓一直在轉）
        void Ready()
        {
            sitting = false;
            spinTarget = 0f;
        }

        /// <summary>抬頭長叫的程度 0..1。</summary>
        public void SetLookUp(float t)
        {
            lookUpTarget = Mathf.Clamp01(t);
            if (t > 0f) sitting = false;
        }

        public void SetWiggle(bool on) => wiggle = on;

        /// <summary>換一種動作（預兆、出手、破綻的樣子、待機走動）；ResetPose 會清掉。</summary>
        public void SetAct(OiiaCatAct value)
        {
            if (act == value) return;
            act = value;
            actTime = 0f;
            loose = false;
            foreach (var a in acts) if (a.act == value) loose = a.loose;
            if (value == OiiaCatAct.SpinClaw) sitting = false; // 邊轉邊抓：不停下來
            else if (value != OiiaCatAct.None) Ready();
        }

        /// <summary>模型轉到離根物件正前方幾度（正 = 往右）：繞著走時身體朝走的方向、甩尾前先扭身。</summary>
        public void SetHeading(float degrees) => headingTarget = degrees;

        /// <summary>模型現在轉了幾度。</summary>
        public float Heading => yaw;

        /// <summary>從 from 度甩回正面（seconds 秒，先快後慢）；from 可以超過 180，照它的正負決定轉哪一邊。</summary>
        public void Whip(float from, float seconds)
        {
            whipFrom = from;
            whipTime = whipTimer = Mathf.Max(0.01f, seconds);
            headingTarget = heading = headingSpeed = 0f;
        }

        public void SetWobble(bool on) => wobble = on;

        /// <summary>頭暈（IBossReactionPoser）：漩渦眼、腳軟搖晃。</summary>
        public void SetStunned(bool on)
        {
            SetWobble(on);
            if (!on) toppling = false;
        }

        /// <summary>坐下；開始轉、出招或走動就自己站起來。</summary>
        public void SetSitting(bool on, bool immediate = false)
        {
            sitting = on;
            if (!immediate) return;
            sitWeight = on ? 1f : 0f;
            started = false; // 下一幀直接擺好
        }

        /// <summary>第二階段的外觀：條紋發紅光、紅眼、尾巴炸毛。</summary>
        public void SetEnraged(bool on) => rage = on;

        /// <summary>目標轉速（度/秒），以 spinAcceleration 加減速；0 = 停下並轉回正面。</summary>
        public void SetSpin(float degreesPerSecond) => spinTarget = degreesPerSecond;

        /// <summary>立刻設定轉速（不經過加速）。</summary>
        public void SetSpinImmediate(float degreesPerSecond) => spinTarget = spinSpeed = degreesPerSecond;

        /// <summary>頭下腳上，像鑽頭一樣轉（度/秒；0 = 翻過去之後定住不動）；ResetPose 會翻回來。</summary>
        public void Drill(float degreesPerSecond)
        {
            drilling = true;
            sitting = false;
            lookUpTarget = 0f;
            SetSpinImmediate(degreesPerSecond);
        }

        /// <summary>像快停的陀螺歪歪扭扭晃 toppleTime 秒，然後一屁股坐倒，坐到頭暈結束（SetStunned(false)）或 ResetPose。</summary>
        public void Topple()
        {
            toppling = true;
            toppleTimer = 0f;
            leanPhase = Random.Range(0f, 360f);
            // 剛好轉完整圈才停，坐下時臉朝前面，不用再轉回來
            toppleFrom = spinAngle;
            float turn = toppleSpin * toppleTime / SlowDown;
            toppleTurn = Mathf.Ceil((toppleFrom + turn) / 360f) * 360f - toppleFrom;
        }

        const float SlowDown = 2.5f; // 轉速照 (1 − u)^1.5 慢下來：轉過的角度是「開始的轉速 × 時間 / 2.5」

        /// <summary>被打一下：往 away（世界座標的水平方向，遠離攻擊者）仰一下、縮一下、睜大眼，flinchTime 秒內彈回。疊在其他姿勢上。</summary>
        public void Flinch(Vector3 away, float strength = 1f)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            // 繞「上 × 遠離方向」轉；換成 Boss 根物件的區域座標（Model 是它的子物件）
            flinchAxis = transform.InverseTransformDirection(Vector3.Cross(Vector3.up, away.normalized));
            flinchStrength = strength;
            flinchTimer = flinchTime;
            startleTimer = 0.2f;
        }

        /// <summary>倒地：往 away 那一側倒下，fallTime 秒倒平；ResetPose 不會扶起來。</summary>
        public void Fall(Vector3 away)
        {
            side = Vector3.Dot(away, transform.right) >= 0f ? 1f : -1f;
            fallen = true;
            sitting = false;
        }

        /// <summary>回到站姿：爪子放下、不伏低、不抬頭、停止旋轉與搖晃，動作與朝向清掉。</summary>
        public void ResetPose()
        {
            paws[0] = paws[1] = PawPose.Rest;
            crouchTarget = lookUpTarget = 0f;
            wiggle = wobble = drilling = toppling = false;
            spinTarget = 0f;
            headingTarget = 0f;
            SetAct(OiiaCatAct.None);
        }

        // ---------- 每幀 ----------

        void Awake()
        {
            glowBlock = new MaterialPropertyBlock();
            tailDir = new Vector3[tail.Length];
            tailSpin = new Vector3[tail.Length];
            planted = new float[legs.Length];
            blinkTimer = Random.Range(blinkInterval.x, blinkInterval.y);
            flickTimer = Random.Range(2f, 6f);
            sitting = boss != null; // 場上的本體先坐著等開打；幻影一出來就是站著
            sitWeight = sitting ? 1f : 0f;
            rage = startEnraged;
            foreach (var t in spinTrails) t.emitting = false;
        }

        void OnEnable()
        {
            started = false;
            if (boss == null) return;
            boss.OnStateChanged += HandleState;
            boss.OnMoveTelegraph += HandleTelegraph;
            boss.OnPhaseChanged += HandlePhase;
        }

        void OnDisable()
        {
            if (boss == null) return;
            boss.OnStateChanged -= HandleState;
            boss.OnMoveTelegraph -= HandleTelegraph;
            boss.OnPhaseChanged -= HandlePhase;
        }

        void HandleState(BossState state)
        {
            sitting = state == BossState.Transition; // 開打就站起來；轉階段坐回法陣中央，再對視一次
        }

        void HandlePhase(BossPhaseData phase) => SetEnraged(phase.electrified);

        // 不可格擋的招：耳朵往後貼
        void HandleTelegraph(MoveTelegraph telegraph)
        {
            if (!telegraph.canBlock) earsTimer = telegraph.duration + 0.2f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || model == null || legs.Length != OiiaCatFeet.Count) return;
            Tick(dt);
        }

        /// <summary>往前走 dt 秒並擺好骨頭（編輯器拍姿勢時直接呼叫）。</summary>
        public void Tick(float dt)
        {
            if (glowBlock == null) Awake();
            time += dt;
            Track(dt);
            TickSpin(dt);
            Weigh(dt);
            Compose().Write(target);
            Settle(dt);
            var pose = OiiaCatPose.Read(value);
            PlaceModel(dt);
            PlaceBody(pose, dt);
            PlaceLegs(pose, dt);
            PlaceTail(pose, dt);
            Face(dt);
            Effects(dt);
            started = true;
        }

        /// <summary>直接定格成一個離地的姿勢（ThrowableBuilder 做投擲物時用）。</summary>
        public void Freeze(in OiiaCatPose pose, OiiaCatEyes face)
        {
            Awake();
            started = false;
            air = 1f;
            backOff = 0f;
            PlaceBody(pose, 0.02f);
            PlaceLegs(pose, 0.02f);
            PlaceTail(pose, 0.02f);
            for (int i = 0; i < eyes.Length; i++) eyes[i].SetActive(i == (int)face);
        }

        // 根物件的速度、離地高度
        void Track(float dt)
        {
            Vector3 p = transform.position;
            if (!started)
            {
                lastPosition = p;
                ground = Mathf.Min(p.y, boss != null ? boss.ArenaCenter.y : p.y);
                feet.Reset();
            }
            Vector3 v = (p - lastPosition) / dt;
            if (v.sqrMagnitude > 45f * 45f) // 瞬移：不當成移動
            {
                v = Vector3.zero;
                feet.Reset();
            }
            velocity = Vector3.Lerp(velocity, v, 1f - Mathf.Exp(-18f * dt));
            lastPosition = p;
        }

        void TickSpin(float dt)
        {
            if (toppling && toppleTimer < toppleTime)
            {
                toppleTimer += dt;
                float u = Mathf.Clamp01(toppleTimer / toppleTime), rest = 1f - u;
                spinAngle = Mathf.Repeat(toppleFrom + toppleTurn * (1f - Mathf.Pow(rest, SlowDown)), 360f);
                spinSpeed = toppleTurn * SlowDown / toppleTime * Mathf.Pow(rest, SlowDown - 1f);
                spinTarget = 0f;
                if (u >= 1f) spinAngle = spinSpeed = 0f;
                return;
            }
            // 停下時繼續往同一個方向轉到下一個整圈，才不會倒轉回去
            spinSpeed = Mathf.MoveTowards(spinSpeed, spinTarget, spinAcceleration * dt);
            if (drilling && spinTarget == 0f) spinSpeed = 0f; // 定在空中：不轉回正面
            else if (Mathf.Abs(spinTarget) < SpinStill && Mathf.Abs(spinSpeed) < spinSettleSpeed)
            {
                float rest = Mathf.Repeat(spinAngle, 360f);
                if (rest > 1e-2f)
                {
                    float step = Mathf.Max(Mathf.Abs(spinSpeed), spinSettleSpeed) * dt;
                    spinAngle = rest + step >= 360f ? 0f : rest + step;
                }
                spinSpeed = 0f;
            }
            else spinAngle = Mathf.Repeat(spinAngle + spinSpeed * dt, 360f);

            if (started) new PoseSpring(headingRate, 0.85f, dt).Step(ref heading, ref headingSpeed, headingTarget);
            else
            {
                heading = headingTarget;
                headingSpeed = 0f;
            }
            whipTimer = Mathf.Max(0f, whipTimer - dt);
            float left = whipTimer / Mathf.Max(0.01f, whipTime);
            yaw = whipTimer > 0f ? whipFrom * left * left : heading;
        }

        void Weigh(float dt)
        {
            float height = transform.position.y - ground;
            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            if (sitting && (Mathf.Abs(spinSpeed) > 30f || flat.sqrMagnitude > 1f && started && height < 0.1f)) sitting = false;

            void To(ref float w, float goal, float seconds) => w = started ? Mathf.MoveTowards(w, goal, dt / seconds) : goal;
            To(ref crouch, crouchTarget, 0.14f);
            To(ref lookUp, lookUpTarget, 0.16f);
            To(ref wiggleWeight, wiggle ? 1f : 0f, 0.12f);
            To(ref wobbleWeight, wobble && !fallen ? 1f : 0f, 0.25f);
            To(ref sitWeight, sitting ? 1f : 0f, 0.35f);
            actTime += dt;
            foreach (var a in acts) To(ref actWeight[(int)a.act], act == a.act && !fallen ? 1f : 0f, act == a.act ? a.enter : 0.14f);
            To(ref actWeight[(int)OiiaCatAct.SpinClaw], act == OiiaCatAct.SpinClaw ? 1f : 0f, 0.12f);
            To(ref air, height > 0.1f ? 1f : 0f, 0.07f);
            To(ref rise, Mathf.Clamp(velocity.y / 4f, -1f, 1f), 0.12f);
            To(ref spinWeight, Mathf.Clamp01(Mathf.Abs(spinSpeed) / spinGatherSpeed), 0.2f);
            To(ref drill, drilling && !fallen ? 1f : 0f, drillTime);
            bool down = toppling && toppleTimer >= toppleTime && !fallen;
            To(ref plop, down ? 1f : 0f, down ? 0.17f : 0.3f);
            if (toppling && !fallen)
            {
                toppleTimer += down ? dt : 0f;
                float u = Mathf.Clamp01(toppleTimer / toppleTime);
                leanPhase = Mathf.Repeat(leanPhase + Mathf.Lerp(toppleRate.x, toppleRate.y, u) * 360f * dt, 360f);
                lean = Mathf.MoveTowards(lean, down ? 0f : Mathf.Lerp(toppleLean.x, toppleLean.y, u * u), dt * (down ? 150f : 90f));
            }
            else lean = Mathf.MoveTowards(lean, 0f, dt * 150f);
            To(ref fallWeight, fallen ? 1f : 0f, fallTime);
            To(ref rageWeight, rage && !fallen ? 1f : 0f, 0.5f);
            for (int i = 0; i < 2; i++)
            {
                strikeAge[i] += dt;
                if (paws[i] == PawPose.Strike && strikeAge[i] > strikeHold) paws[i] = PawPose.Rest;
            }
            flinchTimer = Mathf.Max(0f, flinchTimer - dt);
            startleTimer = Mathf.Max(0f, startleTimer - dt);
            earsTimer = Mathf.Max(0f, earsTimer - dt);
        }

        // 混出這一幀的目標姿勢：底下是站或坐，越後面的越優先
        OiiaCatPose Compose()
        {
            var p = OiiaCatPose.Lerp(stand, sit, Mathf.SmoothStep(0f, 1f, sitWeight));
            Add(ref p, enraged, rageWeight * (1f - sitWeight));

            float walk = Mathf.Clamp01(new Vector2(velocity.x, velocity.z).magnitude / 3f) * (1f - air) * (1f - spinWeight);
            p.chest.y -= 0.05f * walk;
            p.hips.y -= 0.03f * walk;
            p.tail = Vector3.Lerp(p.tail, new Vector3(28f, -20f, 0f), walk * 0.7f * (1f - rageWeight));

            Acts(ref p, false);
            p = OiiaCatPose.Lerp(p, crouched, crouch);
            float swing = Mathf.Sin(time * wiggleRate * Mathf.PI * 2f) * wiggleWeight;
            p.hips.x += swing * wiggleShift;
            p.hipsTurn.y += swing * wiggleAngle;
            p.tail.z += swing * 5f;
            p = OiiaCatPose.Lerp(p, yowl, lookUp * (1f - spinWeight));
            Paws(ref p);

            p = OiiaCatPose.Lerp(p, OiiaCatPose.Lerp(dive, leap, rise * 0.5f + 0.5f), air * (1f - spinWeight));
            Acts(ref p, true);
            var top = OiiaCatPose.Lerp(spun, clawSpun, actWeight[(int)OiiaCatAct.SpinClaw]);
            if (air > 0f)   // 浮在半空中轉（大迴旋）：腳垂下來
            {
                top.toes = Vector4.one * (48f * air);
                top.jaw = lookUp * 0.9f * air;
                top.head.x -= 24f * lookUp * air;
            }
            top = OiiaCatPose.Lerp(top, drilled, Mathf.SmoothStep(0f, 1f, drill));
            p = OiiaCatPose.Lerp(p, top, Mathf.SmoothStep(0f, 1f, Mathf.Max(spinWeight, drill)));

            if (wobbleWeight > 0f)
            {
                p = OiiaCatPose.Lerp(p, stunned, wobbleWeight * (1f - spinWeight));
                float a = time * wobbleRate * Mathf.PI * 2f, w = wobbleWeight * (1f - spinWeight);
                p.head += new Vector3(Mathf.Cos(a) * dizzyHead * 0.7f, 0f, Mathf.Sin(a) * dizzyHead) * w;
                p.chest.x += Mathf.Sin(a) * 0.13f * w;
                p.hips.x += Mathf.Sin(a - 0.9f) * 0.10f * w;
                p.chestTurn.z += Mathf.Sin(a) * wobbleAngle * w;
                p.hipsTurn.z += Mathf.Sin(a - 0.9f) * wobbleAngle * w;
            }
            if (plop > 0f)
            {
                p = OiiaCatPose.Lerp(p, plopped, Mathf.SmoothStep(0f, 1f, plop));
                // 坐下去彈一下，頭與上身慢慢繞圈
                float since = Mathf.Max(0f, toppleTimer - toppleTime), a = time * wobbleRate * Mathf.PI * 2f, bounce = Mathf.Exp(-since * 5f) * Mathf.Cos(since * 17f) * 0.16f;
                p.chest.y -= bounce * plop;
                p.arch -= bounce * 0.6f * plop;
                p.head += new Vector3(Mathf.Cos(a) * dizzyHead, 0f, Mathf.Sin(a) * dizzyHead * 1.3f) * plop;
                p.chest.x += Mathf.Sin(a) * 0.10f * plop;
                p.chestTurn.z += Mathf.Sin(a) * wobbleAngle * plop;
            }
            float hurt = flinchTimer / flinchTime;
            Add(ref p, flinched, hurt * hurt * flinchStrength);
            if (earsTimer > 0f) p.ears = Mathf.Max(p.ears, 1f);
            p = OiiaCatPose.Lerp(p, dead, fallWeight);

            float calm = (1f - spinWeight) * (1f - fallWeight), b = Mathf.Sin(time * breathRate * Mathf.PI * 2f) * breath * calm * (1f + rageWeight);
            p.chest.y += b;
            p.arch += b * 0.8f;
            p.jaw = Mathf.Clamp01(p.jaw);
            p.ears = Mathf.Clamp01(p.ears);
            return p;
        }

        // 動作：踩在地上的先疊（之後伏低、舉爪還蓋得過去），離地的在跳躍姿勢之後才疊
        void Acts(ref OiiaCatPose p, bool airborne)
        {
            foreach (var a in acts)
            {
                float w = actWeight[(int)a.act];
                if (w <= 0f || a.loose != airborne) continue;
                var pose = a.pose;
                Animate(a.act, ref pose, p);
                p = OiiaCatPose.Lerp(p, pose, Mathf.SmoothStep(0f, 1f, w) * (1f - spinWeight));
            }
        }

        // 會來回動的動作
        void Animate(OiiaCatAct which, ref OiiaCatPose pose, in OiiaCatPose under)
        {
            switch (which)
            {
                case OiiaCatAct.Stare:
                    pose.head.z = stareTilt.y * Mathf.SmoothStep(0f, 1f, (actTime - stareTilt.x) / 0.14f);
                    break;
                case OiiaCatAct.Prowl:
                {
                    float roll = Mathf.Sin(time * 1.5f * Mathf.PI * 2f) * Mathf.Clamp01(new Vector2(velocity.x, velocity.z).magnitude / 2f);
                    pose.chest.x += roll * prowlRoll;
                    pose.chestTurn.z -= roll * 5f;
                    pose.hipsTurn.z += roll * 4f;
                    if (rageWeight > 0.5f) pose.tail = under.tail;
                    break;
                }
                case OiiaCatAct.Lick:
                {
                    float nod = Mathf.Sin(time * lickRate * Mathf.PI * 2f);
                    pose.head.x += nod * lickNod;
                    pose.jaw += Mathf.Max(0f, -nod) * 0.22f;
                    pose.frontR.y -= nod * 0.03f;
                    pose.tail = under.tail;
                    break;
                }
                case OiiaCatAct.Shake:
                {
                    // 一陣一陣地甩：甩 0.55 秒、停一下
                    float beat = Mathf.Repeat(actTime, 0.95f), k = Mathf.Sin(Mathf.Clamp01(beat / 0.55f) * Mathf.PI), a = Mathf.Sin(actTime * shakeRate * Mathf.PI * 2f) * k;
                    pose.head.y += a * shakeAngle;
                    pose.head.z -= a * shakeAngle * 0.7f;
                    pose.chestTurn.z += a * 6f;
                    pose.hipsTurn.z -= a * 4f;
                    break;
                }
                case OiiaCatAct.Gag:
                {
                    float heave = Mathf.Max(0f, Mathf.Sin(actTime * gagRate * Mathf.PI * 2f - 0.6f));
                    heave *= heave;
                    pose.arch += gagHeave * heave;
                    pose.head.x += 16f * heave;
                    pose.jaw += 0.45f * heave;
                    pose.chest.z += 0.10f * heave;
                    pose.hips.z += 0.12f * heave;
                    break;
                }
                case OiiaCatAct.TailReady:
                    pose.hips.x += Mathf.Sin(actTime * wiggleRate * Mathf.PI * 2f) * 0.07f;
                    break;
                case OiiaCatAct.TailWhip:
                    pose.tail.z = -Mathf.Sign(whipFrom) * whipCurl * Mathf.Clamp01(whipTimer / Mathf.Max(0.01f, whipTime) * 2f); // 尾尖落在後面
                    break;
                case OiiaCatAct.LookBack:
                    pose.tail.y += Mathf.Sin(actTime * 7f) * 26f;
                    break;
            }
        }

        void Paws(ref OiiaCatPose p)
        {
            bool Off(int k) => paws[k] != PawPose.Rest;
            if (!Off(0) && !Off(1)) return;
            if (Off(0) && Off(1)) Body(ref p, rearBoth, 1f);
            else Body(ref p, rearOne, Off(1) ? 1f : -1f);
            for (int k = 0; k < 2; k++)
            {
                if (!Off(k)) continue;
                float s = k == 1 ? 1f : -1f;
                bool strike = paws[k] == PawPose.Strike;
                if (strike) Body(ref p, strikePush, s);
                Vector3 at = strike ? pawStrike : pawRaised;
                at.x *= s;
                if (k == 1) p.frontR = at;
                else p.frontL = at;
                p.toes[k] = strike ? strikeToes : raisedToes;
            }
        }

        // 疊上一個身體姿勢；s = −1 時左右對調
        static void Body(ref OiiaCatPose p, in OiiaCatPose add, float s)
        {
            Vector3 Move(Vector3 v) => new Vector3(v.x * s, v.y, v.z);
            Vector3 Turn(Vector3 v) => new Vector3(v.x, v.y * s, v.z * s);
            p.hips += Move(add.hips);
            p.chest += Move(add.chest);
            p.hipsTurn += Turn(add.hipsTurn);
            p.chestTurn += Turn(add.chestTurn);
            p.head += Turn(add.head);
            p.arch += add.arch;
            p.jaw += add.jaw;
            p.ears += add.ears;
            p.hindL += add.hindL;
            p.hindR += add.hindR;
            if (add.tail != Vector3.zero) p.tail = add.tail;
        }

        static void Add(ref OiiaCatPose p, in OiiaCatPose add, float w)
        {
            if (w <= 0f) return;
            p.hips += add.hips * w;
            p.chest += add.chest * w;
            p.hipsTurn += add.hipsTurn * w;
            p.chestTurn += add.chestTurn * w;
            p.head += add.head * w;
            p.arch += add.arch * w;
            p.jaw += add.jaw * w;
            p.ears += add.ears * w;
            if (add.tail != Vector3.zero) p.tail = Vector3.Lerp(p.tail, add.tail, w);
        }

        void Settle(float dt)
        {
            if (!started)
            {
                Array.Copy(target, value, value.Length);
                Array.Clear(speed, 0, speed.Length);
                return;
            }
            bool striking = paws[0] == PawPose.Strike || paws[1] == PawPose.Strike, raising = paws[0] == PawPose.Raised || paws[1] == PawPose.Raised;
            bool quick = loose || act == OiiaCatAct.Spit || act == OiiaCatAct.Bristle || act == OiiaCatAct.Gag || act == OiiaCatAct.Shake;
            var body = new PoseSpring(quick ? 42f : striking || air > 0f ? 32f : raising ? raiseRate : poseRate, quick ? 0.75f : poseDamping, dt);
            var pawL = Spring(0, dt);
            var pawR = Spring(1, dt);
            for (int i = 0; i < value.Length; i++)
            {
                // 18..20 左前腳、21..23 右前腳、33 / 34 它們的腳掌
                var s = i >= 18 && i < 21 || i == 33 ? pawL : i >= 21 && i < 24 || i == 34 ? pawR : body;
                s.Step(ref value[i], ref speed[i], target[i]);
            }
        }

        PoseSpring Spring(int paw, float dt) => new PoseSpring(paws[paw] == PawPose.Strike ? strikeRate : paws[paw] == PawPose.Raised || air > 0f || loose ? raiseRate * (loose ? 1.7f : 1f) : poseRate * 1.2f,
                                                               paws[paw] == PawPose.Strike ? 0.8f : poseDamping, dt);

        // ---------- 擺骨頭 ----------

        void PlaceModel(float dt)
        {
            float spin = Mathf.SmoothStep(0f, 1f, Mathf.Max(spinWeight, drill));
            float back = backset * unit;
            // 玩家推不開（背後是牆）：整隻往後讓；離開夾角一陣子後才慢慢站回來
            float stuck = blocker != null && air < 0.5f && !fallen ? blocker.Overlap : 0f;
            cornered = stuck > 0.02f ? 0.5f : cornered - dt;
            backOff = !started ? back : stuck > 0.02f ? Mathf.Min(Mathf.Max(back, makeRoom * unit), backOff + Mathf.Min(stuck, dt * 4f)) : cornered > 0f ? backOff : Mathf.MoveTowards(backOff, back, dt * 1.5f);
            float shift = -backOff * (1f - spin) * (1f - 0.6f * air * (1f - spin));
            if (boss != null && boss.Arena != null) // 屁股頂到場地邊緣就整隻往前挪
            {
                Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * transform.forward;
                Vector3 rear = transform.position - boss.ArenaCenter + forward * (shift - (1.36f - 0.4f * spin) * unit);
                rear.y = 0f;
                float over = rear.magnitude - (boss.Arena.radius - wallGap);
                if (over > 0f) shift += Mathf.Min(over, 1.3f * unit) * Mathf.Clamp01(-Vector3.Dot(rear.normalized, forward) * 1.6f);
            }
            float u = 1f - flinchTimer / flinchTime, f = flinchTimer > 0f ? Mathf.Cos(u * Mathf.PI * 1.5f) * (1f - u) * flinchStrength : 0f;
            Quaternion turn = Quaternion.AngleAxis(flinchAngle * f, flinchAxis) * Quaternion.Euler(0f, spinAngle + yaw, 0f);
            float angle = fallAngle * fallWeight * fallWeight;
            // 鑽頭：繞著身體中間翻成頭朝下；陀螺快停時整隻歪著繞圈（支點在腳底）
            Quaternion tip = Quaternion.AngleAxis(drillPitch * Mathf.SmoothStep(0f, 1f, drill), Vector3.right);
            Vector3 middle = Vector3.up * ((chestRest.y + hipsRest.y) * 0.5f * unit);
            Quaternion tilt = Quaternion.AngleAxis(lean, Quaternion.Euler(0f, leanPhase, 0f) * Vector3.forward);
            model.localRotation = Quaternion.AngleAxis(-side * angle, Vector3.forward) * tilt * turn * tip;
            model.localPosition = tilt * turn * (new Vector3(0f, 0f, shift) + middle - tip * middle) + Vector3.up * (Mathf.Sin(angle * Mathf.Deg2Rad) * fallHeight * unit);
        }

        void PlaceBody(in OiiaCatPose p, float dt)
        {
            Place(hips, hipsRest + p.hips, Quaternion.Euler(p.hipsTurn));
            Place(chest, chestRest + p.chest, Quaternion.Euler(p.chestTurn));
            // 腰：兩邊各自拉過來的中點，再拱起來
            Vector3 fromHips = hips.localPosition + hips.localRotation * ((waistRest - hipsRest) * unit), fromChest = chest.localPosition + chest.localRotation * ((waistRest - chestRest) * unit);
            waist.localPosition = (fromHips + fromChest) * 0.5f + Vector3.up * (p.arch * unit);
            waist.localRotation = Quaternion.Slerp(hips.localRotation, chest.localRotation, 0.5f);

            // 頭：位置跟著胸口，朝向自己管；沒在忙的時候看著目標
            head.localPosition = chest.localPosition + chest.localRotation * ((headRest - chestRest) * unit);
            Vector2 want = Vector2.zero;
            var who = boss != null ? boss.Target : null;
            float free = (1f - spinWeight) * (1f - lookUp) * (1f - wobbleWeight) * (1f - fallWeight) * (1f - drill) * (1f - plop);
            foreach (var a in acts) free *= 1f - a.ownHead * actWeight[(int)a.act];
            if (who != null && free > 0f)
            {
                Vector3 to = model.InverseTransformPoint(who.position + Vector3.up * 0.9f) - head.localPosition - Vector3.up * 0.2f;
                float reach = lookLimit.x * (1f + 0.8f * actWeight[(int)OiiaCatAct.TailReady]); // 甩尾前回頭看背後的人
                want.x = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -reach, reach) * free;
                want.y = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -lookLimit.y, lookLimit.y) * free;
            }
            if (started) new PoseSpring(lookRate, 0.8f, dt).Step(ref look, ref lookSpeed, want);
            else look = want;
            head.localRotation = Quaternion.Euler(p.head.x + look.y, p.head.y + look.x, p.head.z);
            if (jaw != null) jaw.localRotation = Quaternion.Euler(p.jaw * jawOpen, 0f, 0f);

            // 耳朵：往後貼；平常偶爾抖一隻
            flickTimer -= dt;
            if (flickTimer <= 0f)
            {
                flickTimer = Random.Range(2.5f, 7f);
                flick = 1f;
                flickSide = Random.value < 0.5f ? -1f : 1f;
            }
            flick = Mathf.Max(0f, flick - dt / 0.28f);
            float tremble = Mathf.Sin(flick * 22f) * flick * 16f * (1f - p.ears);
            Ear(earL, -1f, p.ears, flickSide < 0f ? tremble : 0f);
            Ear(earR, 1f, p.ears, flickSide > 0f ? tremble : 0f);
        }

        void Ear(Transform ear, float s, float flat, float tremble)
        {
            if (ear != null) ear.localRotation = Quaternion.Euler(earsFlat.x * flat, earsFlat.y * flat * s + tremble, earsFlat.z * flat * s);
        }

        void Place(Transform bone, Vector3 at, Quaternion turn)
        {
            bone.localPosition = at * unit;
            bone.localRotation = turn;
        }

        void PlaceLegs(in OiiaCatPose p, float dt)
        {
            // 踩地：身體不在空中、沒在轉、沒倒下；舉著的爪子除外
            bool stand4 = air < 0.4f && spinWeight < 0.3f && drill < 0.1f && lean < 3f && plop < 0.1f && !fallen && !loose && whipTimer <= 0f;
            float bodyYaw = transform.eulerAngles.y + yaw;
            Quaternion facing = Quaternion.Euler(0f, bodyYaw, 0f);
            Vector3 origin = model.position;
            origin.y = ground;
            for (int i = 0; i < 4; i++)
            {
                Vector3 off = Offset(p, i);
                lifted[i] = i < 2 && paws[i] != PawPose.Rest || off.y > 0.12f;
                homes[i] = origin + facing * (new Vector3(legs[i].ground.x + off.x, 0f, legs[i].ground.z + off.z) * unit);
            }
            feet.Tick(dt, homes, bodyYaw, velocity, stand4, lifted, 0.16f);

            for (int i = 0; i < 4; i++)
            {
                var leg = legs[i];
                Vector3 pose = (leg.ground + Offset(p, i)) * unit; // Model 空間
                planted[i] = Mathf.MoveTowards(planted[i], stand4 && !lifted[i] ? 1f : 0f, started ? dt / 0.09f : 1f);
                float w = Mathf.SmoothStep(0f, 1f, planted[i]);
                Vector3 foot = pose;
                float footYaw = 0f;
                if (w > 0f)
                {
                    var f = feet[i];
                    Vector3 onGround = model.InverseTransformPoint(f.position + Vector3.up * f.raised);
                    foot = Vector3.Lerp(pose, onGround, w);
                    footYaw = Mathf.DeltaAngle(bodyYaw, f.yaw) * w;
                }
                Quaternion turn = Quaternion.Euler(p.toes[i] + feet[i].raised * w * 110f, footYaw, 0f);
                Vector3 ankle = foot + turn * ((leg.ankle - leg.ground) * unit);
                bool front = i < 2;
                var root = front ? chest : hips;
                Vector3 socket = root.localPosition + root.localRotation * ((leg.socket - (front ? chestRest : hipsRest)) * unit);
                // 前腳的手肘往後彎，舉高時往下、往外；後腳的膝蓋往前彎
                float up = Mathf.Clamp01((foot.y / unit - 0.3f) / 0.9f), s = i % 2 == 0 ? -1f : 1f;
                Vector3 bend = front ? Vector3.Lerp(new Vector3(0f, 0f, -1f), new Vector3(0.75f * s, -0.8f, -0.4f), up) : root.localRotation * new Vector3(0f, 0.25f, 1f);
                Solve(leg, socket, ankle, bend, turn);
                float size = i < 2 && paws[i] == PawPose.Strike ? strikePawSize : 1f;
                if (i < 2) leg.foot.localScale = Vector3.one * (strikeSize[i] = Mathf.Lerp(strikeSize[i], size, 1f - Mathf.Exp(-26f * dt)));
            }
        }

        static Vector3 Offset(in OiiaCatPose p, int i) => i == 0 ? p.frontL : i == 1 ? p.frontR : i == 2 ? p.hindL : p.hindR;

        // 兩段式 IK：腳踝到 end，關節往 bend 的方向彎；骨頭轉的是「靜止方向 → 新方向」
        void Solve(Leg leg, Vector3 socket, Vector3 end, Vector3 bend, Quaternion footTurn)
        {
            Vector3 restUpper = leg.joint - leg.socket, restLower = leg.ankle - leg.joint, restLine = leg.ankle - leg.socket;
            float a = restUpper.magnitude * unit, b = restLower.magnitude * unit;
            Vector3 line = end - socket;
            float d = Mathf.Clamp(line.magnitude, Mathf.Abs(a - b) + 1e-3f, (a + b) * 0.999f);
            Vector3 dir = line.normalized;
            Vector3 n = Vector3.ProjectOnPlane(bend, dir).normalized;
            float cos = Mathf.Clamp((a * a + d * d - b * b) / (2f * a * d), -1f, 1f);
            Vector3 joint = socket + dir * (cos * a) + n * (Mathf.Sqrt(1f - cos * cos) * a);
            Vector3 ankle = socket + dir * d;
            Vector3 restBend = Vector3.ProjectOnPlane(restUpper, restLine.normalized).normalized;
            leg.upper.localPosition = socket;
            leg.upper.localRotation = Quaternion.LookRotation(joint - socket, n) * Quaternion.Inverse(Quaternion.LookRotation(restUpper, restBend));
            leg.lower.localPosition = joint;
            leg.lower.localRotation = Quaternion.LookRotation(ankle - joint, n) * Quaternion.Inverse(Quaternion.LookRotation(restLower, restBend));
            leg.foot.localPosition = ankle;
            leg.foot.localRotation = footTurn;
        }

        // 尾巴：每一節的方向各自用彈簧追（越尾端越慢），所以轉身、停下時會甩；旋轉時直接照姿勢，才不會被甩成一團
        void PlaceTail(in OiiaCatPose p, float dt)
        {
            int n = tail.Length;
            if (n == 0) return;
            Vector3 at = hips.localPosition + hips.localRotation * ((tailRest - hipsRest) * unit);
            float W(OiiaCatAct a) => actWeight[(int)a];
            // 旋轉、甩尾時尾巴直接照姿勢（甩尾的彈簧跟不上，尾巴會還豎著沒掃到人）
            float calm = (1f - spinWeight) * (1f - fallWeight), spin = Mathf.Max(spinWeight, fallWeight, W(OiiaCatAct.TailWhip), drill);
            float puff = Mathf.Lerp(1f, tailPuff, Mathf.Max(rageWeight, W(OiiaCatAct.Bristle), W(OiiaCatAct.HopBack), W(OiiaCatAct.TailReady)));
            puff = Mathf.Lerp(puff, whipPuff, W(OiiaCatAct.TailWhip));
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f), down = Mathf.Lerp(p.tail.x, p.tail.y, t * t * (3f - 2f * t)) * Mathf.Deg2Rad;
                float sway = Mathf.Sin((time * tailSwayRate - i * 0.085f) * Mathf.PI * 2f) * tailSway * (0.3f + t) * calm * (1f + wiggleWeight);
                float yaw = (p.tail.z * i + sway) * Mathf.Deg2Rad;
                var local = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(down), -Mathf.Sin(down), -Mathf.Cos(yaw) * Mathf.Cos(down));
                local = Quaternion.Euler(0f, p.hipsTurn.y, p.hipsTurn.z) * local;
                Vector3 want = model.TransformDirection(local);
                if (started && spin < 0.95f) new PoseSpring(Mathf.Lerp(17f, 9f, t), 0.5f, dt).Step(ref tailDir[i], ref tailSpin[i], want);
                else
                {
                    tailDir[i] = want;
                    tailSpin[i] = Vector3.zero;
                }
                Vector3 dir = model.InverseTransformDirection(Vector3.Slerp(tailDir[i].normalized, want, spin)).normalized;
                if (!fallen && air < 0.5f)
                {
                    float floor = 0.13f * unit * Mathf.Lerp(1f, 0.8f, t), drop = at.y + dir.y * tailSegment;
                    if (drop < floor)
                    {
                        dir.y = Mathf.Clamp((floor - at.y) / tailSegment, -1f, 1f);
                        Vector2 flat = new Vector2(dir.x, dir.z).normalized * Mathf.Sqrt(Mathf.Max(0f, 1f - dir.y * dir.y));
                        dir = new Vector3(flat.x, dir.y, flat.y);
                    }
                }
                var bone = tail[i];
                Vector3 upward = Vector3.Cross(-dir, Vector3.right);
                bone.localPosition = at;
                bone.localRotation = Quaternion.LookRotation(-dir, upward.sqrMagnitude > 1e-3f ? upward : Vector3.up);
                float size = Mathf.Lerp(1f, puff, Mathf.Clamp01(t * 3f + 0.2f));
                bone.localScale = new Vector3(size, size, 1f);
                at += dir * tailSegment;
            }
        }

        void Face(float dt)
        {
            blinkTimer -= dt;
            if (blinkTimer <= 0f)
            {
                blinkTimer = Random.Range(blinkInterval.x, blinkInterval.y);
                blinkClosed = blinkTime;
            }
            blinkClosed = Mathf.Max(0f, blinkClosed - dt);
            var want = fallWeight > 0.9f ? OiiaCatEyes.Closed
                : wobble || fallen ? OiiaCatEyes.Dizzy
                : startleTimer > 0f || act == OiiaCatAct.Bristle || act == OiiaCatAct.HopBack || act == OiiaCatAct.Skid || act == OiiaCatAct.Sprawl && actTime < 0.6f ? OiiaCatEyes.Wide
                : act == OiiaCatAct.Stare ? OiiaCatEyes.Half
                : blinkClosed > 0f || act == OiiaCatAct.Lick || act == OiiaCatAct.Shake || act == OiiaCatAct.Gag || lookUp > 0.5f && spinWeight < 0.5f ? OiiaCatEyes.Closed
                : rageWeight > 0.5f ? OiiaCatEyes.Rage : OiiaCatEyes.Half;
            if (eyesShown && want == shownEyes) return;
            eyesShown = true;
            shownEyes = want;
            for (int i = 0; i < eyes.Length; i++) if (eyes[i] != null) eyes[i].SetActive(i == (int)want);
        }

        void Effects(float dt)
        {
            bool streak = Mathf.Abs(spinSpeed) > spinTrailSpeed;
            foreach (var t in spinTrails) if (t != null && t.emitting != streak) t.emitting = streak;

            // 條紋的紅光：跟著電光亮起來（轉階段演出一路調上去），第二階段維持；倒下就熄
            float goal = fallen || act == OiiaCatAct.Stare ? 0f : Mathf.Max(rageWeight, aura != null ? aura.Intensity : 0f);
            float next = Mathf.MoveTowards(glow, goal, dt / (act == OiiaCatAct.Stare ? 0.12f : 0.6f));
            if (next <= 0f && glow <= 0f && started) return;
            glow = next;
            float pulse = Mathf.Lerp(glowLow, 1f, 0.5f + 0.5f * Mathf.Sin(time * glowRate * Mathf.PI * 2f));
            glowBlock.SetColor(BaseColorId, glowColor * (glow * Mathf.Lerp(pulse, 2.2f, drill)));
            foreach (var r in glowRenderers) if (r != null) r.SetPropertyBlock(glowBlock, 1);
        }
    }
}
