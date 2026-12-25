using System;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓（CH_BerserkerCat，沒有動畫片段）的程序化姿勢（T36，`docs/boss-berserker-cat.md`「外型」「架式系統」）：
    /// 7 種架式（BerserkerCatStance）各有一組姿勢（BerserkerCatPose：刀的握點與刀身方向、身體下蹲與前傾、空手的位置、雙腳），
    /// 切換時用彈簧過去（BerserkerCatSpring：起步、衝過頭、收回來），揮刀照時間掃過去（身體先走、手跟上、刀最後）再把速度交給彈簧；停在蓄力姿勢時慢慢繼續繃緊，不會定格。
    /// 雙腳踩在地上，離開太遠才跨步（BerserkerCatFeet）。動作（BerserkerCatAction：踱步、四足衝刺、墊步、理毛、暈眩跪地、被打斷；T45 登場的睡覺）
    /// 與肢體提示（尾巴低垂慢擺／豎直炸毛、飛機耳、紅眼閃、搖臀）疊在上面；尾巴、腰布、鈴鐺照身體的移動與轉動甩。
    /// 刀是 Model 的子物件，握點與方向直接照姿勢擺；手臂與雙腿用兩段式 IK 接到刀柄與地面，所以遠處看刀的位置就是架式。
    /// 被打後仰、倒地、頭暈（IBossReactionPoser）給 BossDamageFeedback／BossStunVisual 呼叫。
    /// 關節由 Editor/BerserkerCatBuilder 指派；這裡的數字全是視覺參數（模型座標：+Z 前方、+X 右手、y 從腳底算起，單位 m）。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatPoser : MonoBehaviour, IBossReactionPoser
    {
        /// <summary>一段兩節的肢體：upper 的區域 −Y 指向 lower，lower 的 −Y 指向 end。</summary>
        [Serializable]
        public class Limb
        {
            public Transform upper;
            public Transform lower;
            public Transform end;
        }

        [Header("關節（由 BerserkerCatBuilder 指派）")]
        [Tooltip("整個模型的根；倒地、受擊都轉它（支點在腳底）")]
        public Transform model;
        [Tooltip("骨盆：下蹲、前傾、搖臀")]
        public Transform hips;
        public Transform chest;
        public Transform head;
        public Transform earL;
        public Transform earR;
        public Limb armL = new Limb();
        public Limb armR = new Limb();
        public Limb legL = new Limb();
        public Limb legR = new Limb();
        [Tooltip("尾巴一節一節的支點（從根部開始），每節的區域 −Z 指向下一節")]
        public Transform[] tail = new Transform[0];
        [Tooltip("尾巴的蒙皮網格（跟著 tail 的關節彎）；炸毛時調它的 blend shape「Puff」")]
        public SkinnedMeshRenderer tailSkin;
        [Tooltip("刀的支點 = 右手握的位置；區域 +Y 是刀尖方向，+Z 是刃口")]
        public Transform sword;
        [Tooltip("刀的外觀（丟出架式時藏起來）")]
        public GameObject swordModel;
        [Tooltip("眼睛（紅眼閃）")]
        public Renderer[] eyes = new Renderer[0];
        [Tooltip("刀身（架刀的微光、刀刃反光）")]
        public Renderer[] blade = new Renderer[0];
        [Tooltip("刀尖離握點多遠（沿刀的區域 +Y，m）；火花、刮地的位置用")]
        [Min(0f)] public float bladeTip = 2.7f;
        [Tooltip("柄尾的鈴鐺（BerserkerCatBell 在這裡響，T40）")]
        public Transform bell;
        [Tooltip("下巴的支點（T45：打哈欠、咆哮張嘴時往下轉）")]
        public Transform jaw;
        [Tooltip("左手、右手張開的爪子（空手時）；掛在手腕底下，手指朝 −Y、手背朝 +Z")]
        public Transform pawL, pawR;
        [Tooltip("左手、右手握著刀柄的拳頭；掛在手腕底下，刀柄沿 Y、指節朝 +Z")]
        public Transform fistL, fistR;
        [Tooltip("左肩肩甲：照比例跟著左上臂抬起來")]
        public Transform pauldron;
        [Tooltip("前後的腰布（軸心在上緣）：往地面垂，被大腿頂開")]
        public Transform clothFront, clothBack;

        [Header("架式（依 BerserkerCatStance 的順序：無、左上、右後、上、丟出、落地、回整）")]
        public BerserkerCatPose[] stancePoses =
        {
            // 無：刀垂在右前方、刀尖點地，重心在左腳
            BerserkerCatPose.Sword(new Vector3(0.92f, 1.0f, 0.22f), new Vector3(0.45f, -0.37f, 0.8f), Vector3.down, 0.08f, 10, 14, headPitch: 6, leftHand: new Vector3(-0.62f, 1.15f, 0.2f)).Hips(-0.12f, -0.03f).Lean(7, 10).Look(-4, -6).FootL(0.02f, 0, -0.12f).FootR(0.16f, 0, 0.28f),
            // 左上：刀橫扛在左肩甲上，上身往左扭
            BerserkerCatPose.Sword(new Vector3(-0.36f, 2.0f, 0.58f), new Vector3(-0.68f, 0.5f, -0.52f), Vector3.up, 0.12f, 2, -24, headPitch: 4, leftHand: new Vector3(-0.95f, 1.2f, 0.4f)).Hips(-0.14f, 0).Lean(-7, 4).Look(4, 8).FootL(0.1f, 0, 0.22f).FootR(0.14f, 0, -0.3f),
            // 右後：前後大開的站姿，刀拉到右後方
            BerserkerCatPose.Sword(new Vector3(1.05f, 1.12f, -0.28f), new Vector3(0.68f, -0.22f, -0.7f), Vector3.down, 0.32f, 18, 34, headPitch: 2, leftHand: new Vector3(-0.4f, 1.35f, 0.95f)).Hips(0.14f, -0.12f).Lean(8, 8).Look(-6, -5).FootL(0.1f, 0, 0.55f).FootR(0.18f, 0, -0.45f),
            // 上：雙手把刀舉在胸前，刀身斜過臉的右邊
            BerserkerCatPose.Sword(new Vector3(0.36f, 1.75f, 0.6f), new Vector3(0.34f, 1, -0.02f), Vector3.forward, 0.18f, -4, 16, twoHanded: true, headPitch: 6).Hips(0.08f, -0.14f).Lean(-6, -4).Look(-4, 6).FootL(0.08f, 0, 0.4f).FootR(0.14f, 0, -0.35f),
            // 丟出：空手，左爪在前潛行
            BerserkerCatPose.Empty(new Vector3(-0.42f, 0.16f, 1.35f), new Vector3(0.72f, 0.42f, 0.85f), 0.5f, 48, -16, 12, footL: -0.45f, footR: 0.05f).Hips(0.06f, -0.15f).Lean(6, 8).Look(-6, -6),
            // 落地：整個人壓在砍進地面的刀上
            BerserkerCatPose.Sword(new Vector3(0.05f, 0.85f, 1.05f), new Vector3(0.08f, -0.42f, 0.9f), Vector3.down, 0.62f, 34, 10, twoHanded: true, headPitch: -8).Hips(0, 0.12f).Lean(5, 12).FootL(0.2f, 0, 0.5f).FootR(0.25f, 0, -0.45f),
            // 回整：半蹲、掛在拄地的刀上，甩頭
            BerserkerCatPose.Sword(new Vector3(0.92f, 1.5f, 0.5f), new Vector3(0.25f, -0.86f, 0.42f), Vector3.right, 0.45f, 22, 10, headShake: true, headPitch: 16, leftHand: new Vector3(-0.45f, 0.85f, 0.55f)).Hips(0.12f, 0.05f).Lean(14, 10).FootL(0.15f, 0, 0.4f).FootR(0.1f, 0, -0.35f),
        };

        [Header("動作的姿勢")]
        [Tooltip("理毛：坐下，左爪舉到嘴邊，右手扶著插在右邊的刀")]
        public BerserkerCatPose groomPose = BerserkerCatPose.Sword(new Vector3(0.92f, 1.6f, 0.45f), new Vector3(0.1f, -1, 0.1f), Vector3.forward, 0.82f, -6, -10, headPitch: 14, leftHand: new Vector3(-0.2f, 1.64f, 0.68f)).Hips(0, -0.25f).Lean(6, 14).Look(-12, -8).FootL(0.22f, 0, 0.55f).FootR(0.28f, 0, 0.25f);
        [Tooltip("暈眩：右膝跪地，刀插在右前方撐著，頭垂下")]
        public BerserkerCatPose stunPose = BerserkerCatPose.Sword(new Vector3(0.98f, 1.58f, 0.68f), new Vector3(0.02f, -1, 0.1f), Vector3.forward, 0.72f, 30, 12, headPitch: 24, leftHand: new Vector3(-0.62f, 0.17f, 0.75f), kneelRight: true, mouth: 0.35f).Hips(0.12f, -0.05f).Lean(16, 14).Look(-8, 12).FootL(0.15f, 0, 0.45f);

        [Tooltip("走路時拿刀的四種樣子，輪流換（腳步由 feet 自己踩）：拖在身後、扛右肩、壓低提在前面、指著玩家")]
        public BerserkerCatPose[] walkPoses =
        {
            // 拖在身後
            BerserkerCatPose.Sword(new Vector3(0.82f, 0.91f, -0.34f), new Vector3(0.20f, -0.33f, -0.92f), new Vector3(0.00f, -1.00f, 0.00f), 0.02f, 4.00f, 28.00f, headPitch: -2.00f, leftHand: new Vector3(-0.62f, 1.02f, 0.62f)).Hips(0.18f, 0.00f).Lean(15.00f, 8.00f).Look(-8.00f, -13.00f).FootL(0.03f, 0.00f, 0.16f).FootR(0.08f, 0.00f, -0.12f),
            // 扛右肩
            BerserkerCatPose.Sword(new Vector3(0.78f, 1.72f, 0.60f), new Vector3(0.15f, 0.70f, -0.68f), new Vector3(0.10f, 0.75f, 0.65f), 0.02f, -8.00f, -12.00f, headPitch: -2.00f, leftHand: new Vector3(-0.95f, 1.02f, 0.10f)).Hips(-0.12f, 0.08f).Lean(-8.00f, -8.00f).Look(4.00f, 10.00f).FootL(0.05f, 0.00f, 0.12f).FootR(0.08f, 0.00f, -0.10f),
            // 壓低提在前面
            BerserkerCatPose.Sword(new Vector3(0.72f, 0.78f, 0.78f), new Vector3(-0.88f, -0.10f, 0.42f), new Vector3(0.30f, -0.35f, 0.90f), 0.50f, 38.00f, 14.00f, headPitch: -10.00f, leftHand: new Vector3(-1.02f, 1.42f, 0.95f)).Hips(0.04f, -0.12f).Lean(8.00f, 14.00f).Look(-6.00f, -6.00f).FootL(0.16f, 0.00f, 0.18f).FootR(0.18f, 0.00f, -0.14f).Mouth(0.25f),
            // 指著玩家
            BerserkerCatPose.Sword(new Vector3(0.26f, 1.94f, 1.90f), new Vector3(-0.09f, -0.11f, 1.00f), new Vector3(0.50f, -0.85f, 0.00f), 0.04f, 2.00f, -38.00f, headPitch: -10.00f, leftHand: new Vector3(-0.95f, 1.05f, -0.25f)).Hips(0.06f, 0.14f).Lean(6.00f, -10.00f).Look(16.00f, 8.00f).FootL(0.06f, 0.00f, -0.16f).FootR(0.06f, 0.00f, 0.24f).Mouth(0.20f),
        };
        [Tooltip("一種樣子走幾秒（最短、最長）、指著玩家時幾秒、換的時候刀甩一下的時間")]
        public Vector2 walkBeat = new Vector2(0.9f, 1.8f);
        [Min(0f)] public float walkPointTime = 0.6f;
        [Min(0.05f)] public float walkChangeTime = 0.42f;
        [Tooltip("壓低身體拖著刀逼近")]
        public BerserkerCatPose stalkPose = BerserkerCatPose.Sword(new Vector3(0.98f, 0.82f, -0.18f), new Vector3(0.40f, -0.27f, -0.87f), new Vector3(0.00f, -1.00f, 0.00f), 0.50f, 64.00f, 14.00f, headPitch: -8.00f, leftHand: new Vector3(-0.52f, 0.50f, 1.40f)).Hips(0.00f, -0.18f).Lean(6.00f, 24.00f).Look(-6.00f, 0.00f).FootL(0.12f, 0.00f, 0.16f).FootR(0.14f, 0.00f, -0.22f).Mouth(0.20f);
        [Tooltip("在架式裡繞著玩家走時的另一個重心（刀留在同一個位置），跟架式來回換：左上、右後、上")]
        public BerserkerCatPose holdLeftShoulder = BerserkerCatPose.Sword(new Vector3(-0.42f, 1.98f, 0.62f), new Vector3(-0.69f, 0.52f, -0.52f), new Vector3(0.00f, 1.00f, 0.00f), 0.17f, 6.00f, -17.00f, headPitch: 2.00f, leftHand: new Vector3(-0.90f, 1.04f, 0.48f)).Hips(0.12f, 0.03f).Lean(2.00f, 8.00f).Look(-3.00f, -5.00f).FootL(0.10f, 0.00f, 0.22f).FootR(0.14f, 0.00f, -0.30f);
        public BerserkerCatPose holdRightBack = BerserkerCatPose.Sword(new Vector3(1.09f, 1.05f, -0.22f), new Vector3(0.70f, -0.27f, -0.66f), new Vector3(0.00f, -1.00f, 0.00f), 0.38f, 24.00f, 27.00f, headPitch: -2.00f, leftHand: new Vector3(-0.52f, 1.20f, 0.92f)).Hips(-0.10f, 0.02f).Lean(-3.00f, 13.00f).Look(-1.00f, 6.00f).FootL(0.10f, 0.00f, 0.55f).FootR(0.18f, 0.00f, -0.45f);
        public BerserkerCatPose holdOverhead = BerserkerCatPose.Sword(new Vector3(0.31f, 1.83f, 0.61f), new Vector3(0.24f, 1.00f, 0.05f), new Vector3(0.00f, 0.00f, 1.00f), 0.11f, 1.00f, 6.00f, twoHanded: true, headPitch: 2.00f).Hips(-0.10f, 0.02f).Lean(4.00f, 3.00f).Look(3.00f, -6.00f).FootL(0.08f, 0.00f, 0.40f).FootR(0.14f, 0.00f, -0.35f);
        [Tooltip("兩個重心來回一次的秒數")]
        [Min(0.1f)] public float holdSwayTime = 1.6f;
        [Tooltip("走路時跟著步伐晃：一個來回走幾公尺、刀左右擺的角度、上身扭的角度、空手前後擺的距離 (m)")]
        [Min(0.1f)] public float gaitStride = 1.5f;
        public float gaitBlade = 8f;
        public float gaitTwist = 6f;
        [Min(0f)] public float gaitArm = 0.12f;
        [Tooltip("四足衝刺的兩個極端：收身、伸展")]
        public BerserkerCatPose dashGatherPose = BerserkerCatPose.Sword(new Vector3(0.85f, 0.75f, -0.2f), new Vector3(0.38f, -0.22f, -0.9f), Vector3.down, 0.5f, 40, 10, headPitch: -4, leftHand: new Vector3(-0.4f, 0.5f, 0.6f)).Hips(0, -0.2f).Lean(4, 34).FootL(0, 0, 0.6f).FootR(0.05f, 0.08f, 0.4f);
        public BerserkerCatPose dashReachPose = BerserkerCatPose.Sword(new Vector3(0.85f, 0.95f, 0.1f), new Vector3(0.38f, -0.3f, -0.87f), Vector3.down, 0.42f, 66, 16, headPitch: -22, leftHand: new Vector3(-0.35f, 0.3f, 1.85f), mouth: 0.4f).Hips(0, 0.25f).Lean(6, -6).FootL(0.02f, 0, -0.65f).FootR(0.05f, 0.1f, -0.85f);
        [Tooltip("墊步：往自己的左邊、右邊")]
        public BerserkerCatPose sidestepLeftPose = BerserkerCatPose.Sword(new Vector3(0.95f, 1.1f, 0.2f), new Vector3(0.85f, -0.22f, 0.4f), Vector3.down, 0.34f, 14, 10, leftHand: new Vector3(-1.1f, 1.25f, 0.4f)).Hips(-0.25f, 0).Lean(-25, 8).Look(4, 8).FootL(0.35f, 0.12f, 0.1f).FootR(0.1f, 0, -0.05f);
        public BerserkerCatPose sidestepRightPose = BerserkerCatPose.Sword(new Vector3(0.98f, 1.0f, 0.35f), new Vector3(0.2f, -0.32f, 0.92f), Vector3.down, 0.34f, 14, -10, leftHand: new Vector3(-0.9f, 1.6f, 0.35f)).Hips(0.25f, 0).Lean(25, 8).Look(-4, -8).FootL(0.1f, 0, -0.05f).FootR(0.35f, 0.12f, 0.1f);
        [Tooltip("招式被打斷：踉蹌後仰")]
        public BerserkerCatPose hurtPose = BerserkerCatPose.Sword(new Vector3(1.05f, 1.15f, 0.05f), new Vector3(0.7f, -0.36f, 0.55f), Vector3.down, 0.3f, -20, 24, headPitch: -6, leftHand: new Vector3(-0.95f, 1.75f, 0.55f), mouth: 0.8f).Hips(0.05f, -0.3f).Lean(12, -10).Look(18, 14).FootL(0.1f, 0.1f, 0.3f).FootR(0.2f, 0, -0.6f);
        [Tooltip("血量歸零：四肢一軟垮下去（之後整個模型倒下）")]
        public BerserkerCatPose fallPose = BerserkerCatPose.Sword(new Vector3(0.75f, 0.95f, 0.35f), new Vector3(0.3f, -0.4f, 0.86f), Vector3.down, 0.35f, 10f, headPitch: 30f,
                                                                   leftHand: new Vector3(-0.7f, 0.9f, 0.3f), footL: 0.35f, footR: -0.2f).Lean(6f, 14f).Mouth(0.4f);

        [Header("招式姿勢（T39；T40 取刀技、T41 空手招，依 BerserkerCatMovePose 的順序）")]
        public BerserkerCatPose[] movePoses =
        {
            // SlashRaise
            BerserkerCatPose.Sword(new Vector3(-0.58f, 1.85f, 0.55f), new Vector3(-0.44f, 0.85f, -0.3f), new Vector3(0.6f, -0.1f, 0.75f), 0.4f, -10f, -30f, twoHanded: true, headPitch: -5f).Hips(-0.15f, -0.28f).Lean(-14f, -6f).Look(2f, 12f).FootL(0.2f, 0f, -0.55f).FootR(0.12f, 0f, 0.4f),
            // SlashFollow
            BerserkerCatPose.Sword(new Vector3(1.0f, 0.95f, 0.55f), new Vector3(0.8f, -0.27f, 0.4f), new Vector3(0.4f, -0.9f, -0.4f), 0.52f, 28f, 38f, leftHand: new Vector3(-1.3f, 1.7f, 0.5f)).Hips(-0.05f, 0.42f).Lean(16f, 12f).Look(-6f).FootL(0.12f, 0f, 0.95f).FootR(0.15f, 0f, -0.7f).Mouth(0.4f),
            // BackhandWindup
            BerserkerCatPose.Sword(new Vector3(0.95f, 0.85f, -0.15f), new Vector3(0.75f, -0.18f, -0.55f), new Vector3(0.5f, 0.5f, 0.6f), 0.45f, 24f, 42f, leftHand: new Vector3(-0.2f, 1.5f, 0.95f)).Hips(0.15f, -0.15f).Lean(18f, 10f).Look(-8f).FootL(0.1f, 0f, 0.45f).FootR(0.15f, 0f, -0.35f),
            // BackhandFollow
            BerserkerCatPose.Sword(new Vector3(-0.5f, 1.88f, 0.98f), new Vector3(-0.8f, 0.58f, 0.1f), new Vector3(-0.4f, 0.5f, -0.7f), 0.36f, 6f, -38f, leftHand: new Vector3(-1.0f, 0.95f, -0.5f), headPitch: -5f).Hips(0.05f, 0.4f).Lean(18f, -10f).Look(8f, -4f).FootL(0.2f, 0f, -0.7f).FootR(0.12f, 0f, 0.85f).Mouth(0.5f),
            // UpswingWindup
            BerserkerCatPose.Sword(new Vector3(0.95f, 0.8f, -0.45f), new Vector3(0.62f, -0.28f, -0.73f), new Vector3(0f, -1f, 0f), 0.75f, 40f, 42f, headPitch: -8f, leftHand: new Vector3(-0.45f, 0.16f, 1.15f)).Hips(0.12f, -0.2f).Lean(14f, 14f).Look(-10f).FootL(0.2f, 0f, 0.35f).FootR(0.25f, 0f, -0.5f),
            // UpswingThrough
            BerserkerCatPose.Sword(new Vector3(0.25f, 1.15f, 1.0f), new Vector3(0.05f, -0.05f, 1f), new Vector3(0f, 1f, 0.05f), 0.45f, 20f, 8f, twoHanded: true).Hips(0f, 0.2f).Lean(4f, 6f).FootL(0.15f, 0f, 0.5f).FootR(0.12f, 0f, 0.0f).Mouth(0.5f),
            // UpswingFollow
            BerserkerCatPose.Sword(new Vector3(0.3f, 3.02f, 0.12f), new Vector3(-0.12f, 0.95f, -0.28f), new Vector3(0f, -0.28f, -0.95f), 0.18f, -10f, -8f, twoHanded: true, headPitch: 18f).Hips(0.05f, 0.4f).Lean(-9f, -14f).Look(-4f).FootL(0.2f, 0f, -0.5f).FootR(0.15f, 0f, 0.75f).Mouth(1f),
            // SpinWindup
            BerserkerCatPose.Sword(new Vector3(0.9f, 1.4f, -0.55f), new Vector3(0.72f, 0.04f, -0.69f), new Vector3(0f, -1f, 0f), 0.48f, 14f, 64f, leftHand: new Vector3(0.25f, 1.5f, 0.9f)).Hips(0.22f, -0.12f).Lean(16f, 8f).Look(-16f).FootL(0.25f, 0f, 0.5f).FootR(0.35f, 0f, -0.4f),
            // SpinStrike
            BerserkerCatPose.Sword(new Vector3(1.2f, 1.6f, 0.3f), new Vector3(0.99f, -0.08f, 0.05f), new Vector3(0f, 0f, 1f), 0.38f, 6f, -18f, leftHand: new Vector3(-1.35f, 1.3f, 0.35f)).Hips(-0.12f, 0f).Lean(-24f, 2f).Look(12f).FootL(0.6f, 0.45f, -0.25f).FootR(-0.32f, 0f, 0f).Mouth(0.6f),
            // Stumble
            BerserkerCatPose.Sword(new Vector3(0.95f, 0.95f, 0.35f), new Vector3(0.72f, -0.34f, 0.6f), Vector3.down, 0.34f, 22, 18, headShake: true, headPitch: 12, leftHand: new Vector3(-1.05f, 1.75f, 0.1f)).Hips(0.2f, 0.08f).Lean(20, 10).FootL(-0.05f, 0.18f, -0.4f).FootR(0.3f, 0, 0.35f),
            // ThrowWindup
            BerserkerCatPose.Sword(new Vector3(0.95f, 2.35f, -0.5f), new Vector3(0.62f, 0.48f, -0.62f), new Vector3(-0.6f, 0.8f, 0f), 0.32f, -18f, 50f, leftHand: new Vector3(-0.3f, 1.95f, 1.15f), headPitch: 6f).Hips(0.14f, -0.38f).Lean(18f, -10f).Look(-8f).FootL(0.0f, 0.35f, 0.65f).FootR(0.18f, 0f, -0.45f),
            // ThrowRelease
            BerserkerCatPose.Empty(new Vector3(-1.05f, 1.3f, -0.35f), new Vector3(0.65f, 1.55f, 1.9f), 0.5f, 38f, -14f, yaw: -30f).Hips(-0.05f, 0.45f).Lean(-10f, 10f).Look(12f).FootL(0.1f, 0f, 1.0f).FootR(0.0f, 0.2f, -0.6f).Mouth(0.7f),
            // JumpAir
            BerserkerCatPose.Sword(new Vector3(0.08f, 2.95f, -0.1f), new Vector3(0.05f, 0.05f, -1f), new Vector3(0f, 1f, 0.05f), 0.05f, -10f, 0f, twoHanded: true, headPitch: 32f).Hips(0f, 0.15f).Lean(0f, -18f).FootL(0.1f, 0.75f, 0.45f).FootR(0.15f, 0.45f, -0.45f).Mouth(0.6f),
            // JumpChop
            BerserkerCatPose.Sword(new Vector3(0f, 0.95f, 1.2f), new Vector3(0f, -0.5f, 0.87f), new Vector3(0f, -0.87f, -0.5f), 0.68f, 38f, 0f, twoHanded: true, headPitch: -6f).Hips(0f, 0.1f).Lean(0f, 16f).FootL(0.3f, 0f, 0.5f).FootR(0.35f, 0f, -0.45f).Mouth(0.8f),
            // DrawGrip
            BerserkerCatPose.Sword(new Vector3(0.72f, 1.20f, 0.85f), new Vector3(0f, -1f, 0.08f), Vector3.forward, 0.42f, 28f, 34f, twoHanded: true, headPitch: -12f).Hips(0.05f, -0.22f).Lean(2f, 8f).Look(-18f, -4f).FootL(0.20f, 0f, 0.60f).FootR(0.20f, 0f, -0.60f).Mouth(0.30f),
            // WaveGrip
            BerserkerCatPose.Sword(new Vector3(0.90f, 1.20f, 0.50f), new Vector3(0f, -1f, 0.08f), Vector3.forward, 0.50f, 24f, 42f, headPitch: -10f, leftHand: new Vector3(-0.60f, 1.45f, 1.30f)).Hips(0.12f, -0.20f).Lean(10f, 6f).Look(-14f, 6f).FootL(0.15f, 0f, 0.55f).FootR(0.20f, 0f, -0.60f),
            // WaveFollow
            BerserkerCatPose.Sword(new Vector3(-0.75f, 1.40f, 0.75f), new Vector3(-0.97f, 0.08f, 0.10f), new Vector3(-0.15f, 0f, -1f), 0.42f, 20f, -48f, headPitch: -8f, leftHand: new Vector3(-1.00f, 1.10f, -0.75f)).Hips(-0.12f, 0.30f).Lean(-10f, 4f).Look(16f, -6f).FootL(0.20f, 0f, 0.60f).FootR(0.10f, 0f, -0.65f).Mouth(0.50f),
            // ClawLeftWindup
            BerserkerCatPose.Empty(new Vector3(-1.45f, 2.75f, -0.15f), new Vector3(0.55f, 0.95f, 1.15f), 0.42f, 14f, -8f, yaw: -46f).Hips(-0.12f, -0.22f).Lean(-10f, -4f).Look(14f, -8f).FootL(0.20f, 0f, -0.55f).FootR(0.12f, 0f, 0.40f).Mouth(0.35f),
            // ClawLeftStrike
            BerserkerCatPose.Empty(new Vector3(0.80f, 0.55f, 1.15f), new Vector3(1.25f, 1.55f, -0.65f), 0.52f, 36f, -18f, yaw: 50f).Hips(0.05f, 0.32f).Lean(12f, 10f).Look(-14f, 8f).FootL(0.15f, 0f, 0.80f).FootR(0.10f, 0f, -0.60f).Mouth(0.50f),
            // ClawRightWindup
            BerserkerCatPose.Empty(new Vector3(-0.85f, 0.95f, 1.05f), new Vector3(1.60f, 1.75f, -0.45f), 0.60f, 26f, -14f, yaw: 50f).Hips(0.14f, -0.15f).Lean(12f, 4f).Look(-16f, 10f).FootL(0.15f, 0f, 0.50f).FootR(0.22f, 0f, -0.60f).Mouth(0.25f),
            // ClawRightStrike
            BerserkerCatPose.Empty(new Vector3(-1.25f, 1.45f, -0.75f), new Vector3(-0.95f, 0.85f, 1.10f), 0.50f, 32f, -16f, yaw: -52f).Hips(-0.02f, 0.35f).Lean(-14f, 8f).Look(16f, -8f).FootL(0.10f, 0f, -0.60f).FootR(0.15f, 0f, 0.80f).Mouth(0.60f),
            // ClawCrouch
            BerserkerCatPose.Empty(new Vector3(-0.60f, 0.15f, 1.05f), new Vector3(0.60f, 0.15f, 0.95f), 0.82f, 50f, -22f).Hips(0f, -0.35f).Lean(0f, -12f).FootL(0.15f, 0f, -0.10f).FootR(0.20f, 0f, -0.40f),
            // ClawPounce
            BerserkerCatPose.Empty(new Vector3(-0.70f, 1.20f, 2.25f), new Vector3(0.70f, 1.00f, 2.30f), 0.42f, 64f, -26f).Hips(0f, 0.40f).Lean(-4f, -8f).FootL(0.10f, 0f, -0.50f).FootR(0.15f, 0f, -0.65f).Mouth(0.90f),
            // PounceCrouch
            BerserkerCatPose.Empty(new Vector3(-0.60f, 0.15f, 1.40f), new Vector3(0.60f, 0.15f, 1.40f), 0.42f, 82f, -20f).Hips(0f, -0.25f).Lean(0f, -10f).FootL(0.20f, 0f, -0.15f).FootR(0.20f, 0f, -0.40f),
            // PounceLeap
            BerserkerCatPose.Empty(new Vector3(-0.70f, 1.25f, 2.35f), new Vector3(0.70f, 1.05f, 2.40f), 0.15f, 80f, -22f).Hips(0f, 0.30f).Lean(0f, -10f).FootL(0.10f, 0.55f, -0.80f).FootR(0.10f, 0.40f, -0.85f).Mouth(1f),
            // PinRakeLeft
            BerserkerCatPose.Empty(new Vector3(0.10f, 0.20f, 1.25f), new Vector3(1.25f, 2.00f, 0.40f), 0.75f, 52f, -20f, yaw: 38f).Hips(-0.10f, 0.10f).Lean(-14f, 4f).Look(-10f, 6f).FootL(0.25f, 0f, 0.30f).FootR(0.25f, 0f, -0.45f).Mouth(0.70f),
            // PinRakeRight
            BerserkerCatPose.Empty(new Vector3(-1.25f, 2.00f, 0.40f), new Vector3(-0.10f, 0.20f, 1.25f), 0.75f, 52f, -20f, yaw: -38f).Hips(0.10f, 0.10f).Lean(14f, 4f).Look(10f, -6f).FootL(0.25f, 0f, 0.30f).FootR(0.25f, 0f, -0.45f).Mouth(0.70f),
            // PinKick
            BerserkerCatPose.Empty(new Vector3(-1.40f, 1.65f, 0.00f), new Vector3(1.40f, 1.45f, -0.35f), 0.22f, -26f, 6f, yaw: -16f).Hips(-0.20f, -0.05f).Lean(-10f, 8f).Look(6f).FootL(0.02f, 0f, -0.15f).FootR(-0.10f, 0.70f, 1.05f).Mouth(0.60f),
            // PounceSlide
            BerserkerCatPose.Empty(new Vector3(-0.62f, 0.15f, 1.05f), new Vector3(0.40f, 0.15f, 1.40f), 0.68f, 50f, -20f, yaw: -22f).Hips(0.30f, -0.40f).Lean(10f, -10f).Look(10f, -6f).FootL(0.10f, 0f, 0.15f).FootR(0.55f, 0f, -0.30f).Mouth(0.30f),
            // RoarRise
            BerserkerCatPose.Sword(new Vector3(0.92f, 1.4f, 0.42f), new Vector3(0.28f, -0.86f, 0.42f), Vector3.right, 0.28f, 14, 16, headShake: true, headPitch: 10, leftHand: new Vector3(-0.75f, 1.2f, 0.35f)).Hips(-0.08f, 0).Lean(-6, 6).FootL(0.18f, 0, 0.35f).FootR(0.16f, 0, -0.3f),
            // RoarInhale
            BerserkerCatPose.Sword(new Vector3(0.8f, 0.95f, 0.35f), new Vector3(0.5f, -0.3f, 0.8f), Vector3.down, 0.48f, 26, 0, headPitch: 26, leftHand: new Vector3(-0.2f, 1.05f, 0.7f)).Hips(0, -0.18f).Lean(0, 20).FootL(0.2f, 0, 0.3f).FootR(0.22f, 0, -0.25f),
            // Roar
            BerserkerCatPose.Sword(new Vector3(1.3f, 1.7f, 0), new Vector3(0.85f, -0.36f, 0.25f), Vector3.down, 0.16f, -10, 0, headPitch: -12, leftHand: new Vector3(-1.35f, 1.8f, 0.05f), mouth: 1).Hips(0, 0.22f).Lean(0, -16).FootL(0.3f, 0, 0.35f).FootR(0.32f, 0, -0.35f),
            // IntroStretch
            BerserkerCatPose.Sword(new Vector3(0.5f, 0.2f, 1.3f), new Vector3(0.12f, 0, 1), Vector3.right, 0.1f, 86, headPitch: -28, leftHand: new Vector3(-0.42f, 0.2f, 1.42f), mouth: 0.25f).Hips(0, -0.2f).Lean(0, 6).FootL(0.06f, 0, -0.45f).FootR(0.06f, 0, -0.35f),
            // IntroYawn
            BerserkerCatPose.Sword(new Vector3(0.72f, 0.25f, 0.55f), new Vector3(0.05f, 0, 1), Vector3.right, 0.8f, -8, -10, headPitch: -26, leftHand: new Vector3(-0.72f, 0.95f, 0.62f), mouth: 1).Hips(0.05f, -0.2f).Lean(8, -14).Look(8, 12).FootL(0.26f, 0, 0.5f).FootR(0.2f, 0, 0.3f),
            // IntroDraw
            BerserkerCatPose.Sword(new Vector3(0.95f, 2.6f, 0.25f), new Vector3(0.42f, 0.9f, -0.1f), Vector3.forward, 0.12f, -6, 20, headPitch: -4, leftHand: new Vector3(-0.95f, 1.1f, 0.1f)).Hips(0.14f, 0.05f).Lean(-12, -10).Look(-6, -4).FootL(0.2f, 0, -0.3f).FootR(0.12f, 0, 0.35f),
            // SlashThrough
            BerserkerCatPose.Sword(new Vector3(0.15f, 1.55f, 1.15f), new Vector3(0.1f, -0.12f, 1f), new Vector3(0.7f, -0.7f, 0f), 0.4f, 18f, 0f, leftHand: new Vector3(-0.75f, 1.6f, 0.45f)).Hips(0f, 0.25f).Lean(0f, 8f).FootL(0.1f, 0f, 0.8f).FootR(0.15f, 0f, -0.55f).Mouth(0.5f),
            // BackhandThrough
            BerserkerCatPose.Sword(new Vector3(0.45f, 1.5f, 1.05f), new Vector3(0.45f, 0.1f, 0.9f), new Vector3(-0.7f, 0.7f, 0f), 0.35f, 14f, 0f, leftHand: new Vector3(-0.7f, 1.3f, 0.4f)).Hips(0.05f, 0.2f).Lean(4f, 4f).FootL(0.1f, 0f, 0.1f).FootR(0.1f, 0f, 0.35f),
            // JumpRise
            BerserkerCatPose.Sword(new Vector3(0.45f, 1.1f, -0.1f), new Vector3(0.3f, -0.3f, -0.9f), new Vector3(0f, -0.9f, 0.3f), 0.1f, 6f, 14f, leftHand: new Vector3(-0.6f, 2.9f, 0.55f)).Hips(0f, 0.1f).Lean(0f, -10f).FootL(0.0f, 0.45f, 0.35f).FootR(0.05f, 0.15f, -0.55f).Mouth(0.4f),
            // ChopThrough
            BerserkerCatPose.Sword(new Vector3(0f, 2.35f, 1.1f), new Vector3(0f, 0.45f, 0.89f), new Vector3(0f, -0.89f, 0.45f), 0.15f, 24f, 0f, twoHanded: true, headPitch: 10f).Hips(0f, -0.05f).Lean(0f, 14f).FootL(0.1f, 0.4f, 0.45f).FootR(0.1f, 0.3f, -0.3f).Mouth(1f),
            // ThrowThrough
            BerserkerCatPose.Empty(new Vector3(-0.85f, 1.5f, 0.35f), new Vector3(0.8f, 2.6f, 0.95f), 0.3f, 16f, -4f, yaw: -4f).Hips(0f, 0.25f).Lean(-8f, 4f).FootL(0.1f, 0f, 0.9f).FootR(0.1f, 0.05f, -0.6f).Mouth(0.8f),
            // ThrowSettle
            BerserkerCatPose.Empty(new Vector3(-0.85f, 0.95f, 0.2f), new Vector3(-0.35f, 0.75f, 1.35f), 0.6f, 46f, -20f, yaw: -40f).Hips(-0.05f, 0.4f).Lean(-12f, 14f).Look(10f).FootL(0.1f, 0f, 0.95f).FootR(0.05f, 0f, -0.6f),
            // ClawLeftThrough
            BerserkerCatPose.Empty(new Vector3(-0.35f, 1.35f, 1.95f), new Vector3(1.00f, 1.20f, 0.30f), 0.45f, 30f, -14f, yaw: 12f).Hips(-0.05f, 0.20f).Lean(4f, 8f).Look(-6f, 2f).FootL(0.15f, 0.12f, 0.45f).FootR(0.12f, 0f, -0.35f).Mouth(0.70f),
            // ClawRightThrough
            BerserkerCatPose.Empty(new Vector3(-1.15f, 1.25f, 0.35f), new Vector3(0.45f, 1.25f, 1.95f), 0.52f, 28f, -14f, yaw: -8f).Hips(0.08f, 0.20f).Lean(0f, 6f).FootL(0.15f, 0f, -0.10f).FootR(0.15f, 0.12f, 0.45f).Mouth(0.80f),
            // ClawSettle
            BerserkerCatPose.Empty(new Vector3(-0.70f, 0.15f, 1.75f), new Vector3(0.60f, 0.15f, 1.55f), 0.50f, 72f, -20f).Hips(0.05f, 0.25f).Lean(6f, -6f).Look(0f, -8f).FootL(0.15f, 0f, -0.55f).FootR(0.20f, 0f, -0.20f).Mouth(0.30f),
            // PounceGather
            BerserkerCatPose.Empty(new Vector3(-0.60f, 0.15f, 0.95f), new Vector3(0.60f, 0.15f, 0.95f), 0.85f, 58f, -24f).Hips(0f, -0.55f).Lean(0f, -12f).FootL(0.25f, 0f, -0.30f).FootR(0.25f, 0f, -0.50f),
            // KickChamber
            BerserkerCatPose.Empty(new Vector3(-1.05f, 1.35f, 0.55f), new Vector3(1.10f, 1.45f, 0.35f), 0.35f, 4f, 4f, yaw: 12f).Hips(-0.22f, -0.10f).Lean(-8f, 14f).FootL(0.05f, 0f, -0.05f).FootR(0f, 0.80f, 0.30f),
            // KickSettle
            BerserkerCatPose.Empty(new Vector3(-0.95f, 0.75f, 0.75f), new Vector3(1.00f, 0.95f, 0.15f), 0.50f, 34f, -20f, yaw: 18f).Hips(0.10f, 0.35f).Lean(8f, 8f).Look(-8f, 6f).FootL(0.15f, 0f, -0.45f).FootR(0.05f, 0f, 0.80f).Mouth(0.20f),
            // WaveThrough
            BerserkerCatPose.Sword(new Vector3(0.50f, 1.20f, 1.20f), new Vector3(0.50f, -0.05f, 0.86f), new Vector3(-0.90f, 0f, 0.40f), 0.50f, 24f, 0f, headPitch: -8f, leftHand: new Vector3(-1.20f, 1.35f, 0.30f)).Hips(0f, 0.15f).Lean(0f, 6f).FootL(0.15f, 0f, 0.60f).FootR(0.15f, 0f, -0.60f).Mouth(0.60f),
            // WaveSettle
            BerserkerCatPose.Sword(new Vector3(0.60f, 1.05f, 0.90f), new Vector3(0.45f, -0.36f, 0.82f), new Vector3(0.90f, 0f, -0.45f), 0.36f, 26f, 4f, headPitch: -8f, leftHand: new Vector3(-0.90f, 1.20f, 0.55f)).Hips(0.05f, 0.10f).Lean(6f, 10f).FootL(0.10f, 0f, 0.45f).FootR(0.10f, 0f, -0.45f),
            // ShoulderVia
            BerserkerCatPose.Sword(new Vector3(-0.2f, 1.7f, 0.95f), new Vector3(-0.5f, 0.95f, 0.25f), Vector3.up, 0.16f, 4, -8, headPitch: 4, leftHand: new Vector3(-0.95f, 1.2f, 0.35f)).Hips(-0.02f, 0).Lean(-4, 2).Look(2, 4).FootL(0.14f, 0, 0.1f).FootR(0.14f, 0, -0.1f),
            // MoonThrow
            BerserkerCatPose.Empty(new Vector3(-0.75f, 3.20f, 0.30f), new Vector3(0.62f, 3.35f, 0.45f), 0.00f, -18f, -38f, yaw: -6f).Hips(0f, 0.35f).Lean(-3f, -22f).FootL(0.10f, 0f, -0.25f).FootR(0.14f, 0f, -0.45f).Mouth(1.00f),
            // Catch
            BerserkerCatPose.Empty(new Vector3(-0.75f, 1.05f, 0.6f), new Vector3(1.35f, 2.15f, 0.65f), 0.34f, 10f, -2f, yaw: 14f).Grip(new Vector3(1.35f, 2.15f, 0.65f), new Vector3(0.75f, 0.15f, 0.65f), Vector3.down).Hips(0.05f, 0.05f).Lean(6f, 4f).FootL(0.12f, 0f, 0.4f).FootR(0.16f, 0f, -0.4f),
            // KneelGlare
            BerserkerCatPose.Sword(new Vector3(0.98f, 1.58f, 0.68f), new Vector3(0.02f, -1f, 0.1f), Vector3.forward, 0.68f, 24f, 8f, headPitch: -8f, leftHand: new Vector3(-0.62f, 0.17f, 0.75f), kneelRight: true, mouth: 0.4f).Hips(0.1f, -0.05f).Lean(10f, 8f).Look(-4f, 6f).FootL(0.15f, 0f, 0.45f),
            // MoonGather
            BerserkerCatPose.Sword(new Vector3(0.62f, 0.72f, 0.05f), new Vector3(0.45f, -0.12f, -0.88f), new Vector3(0f, -1f, 0.1f), 0.80f, 46f, 50f, twoHanded: true, headPitch: 4f).Hips(0.22f, -0.22f).Lean(16f, 16f).Look(-12f, -4f).FootL(0.35f, 0f, 0.60f).FootR(0.40f, 0f, -0.55f).Mouth(0.15f),
            // MoonHeave
            BerserkerCatPose.Sword(new Vector3(0.20f, 1.85f, 1.15f), new Vector3(0.05f, 0.45f, 0.89f), new Vector3(0f, 0.89f, -0.45f), 0.25f, 4f, 6f, twoHanded: true, headPitch: -8f).Hips(0f, 0.32f).Lean(0f, -8f).FootL(0.20f, 0f, 0.20f).FootR(0.20f, 0f, -0.45f).Mouth(0.70f),
            // MoonGaze
            BerserkerCatPose.Empty(new Vector3(-1.45f, 1.70f, 0.50f), new Vector3(1.40f, 1.95f, 0.45f), 0.10f, -12f, -48f, yaw: 8f).Hips(-0.05f, 0.20f).Lean(-4f, -20f).Look(-6f, 10f).FootL(0.20f, 0f, 0.30f).FootR(0.22f, 0f, -0.35f).Mouth(0.45f),
            // LeapReturn
            BerserkerCatPose.Sword(new Vector3(0.98f, 1.10f, 0.70f), new Vector3(0.62f, -0.12f, 0.78f), Vector3.down, 0.25f, 30f, -8f, headPitch: -8f, leftHand: new Vector3(-0.85f, 1.05f, 1.15f)).Hips(0f, -0.30f).Lean(-6f, 12f).Look(4f, 4f).FootL(0.10f, 0.35f, 0.65f).FootR(0.12f, 0.60f, 0.30f).Mouth(0.25f),
            // MoonHang
            BerserkerCatPose.Sword(new Vector3(0.98f, 2.90f, 0.70f), new Vector3(0.66f, 0.72f, 0.12f), new Vector3(-0.70f, 0.70f, 0f), 0.05f, 28f, 28f, headPitch: 14f, leftHand: new Vector3(-1.68f, 1.42f, 0.95f)).Hips(-0.10f, 0.10f).Lean(-24f, -14f).Look(-8f, 12f).FootL(0.25f, 0.85f, 0.25f).FootR(0.78f, 0.50f, -0.50f).Mouth(1.00f),
            // MoonCleaveThrough
            BerserkerCatPose.Sword(new Vector3(0.15f, 2.15f, 1.45f), new Vector3(0.25f, 0.30f, 0.92f), new Vector3(-0.60f, -0.75f, 0.30f), 0.15f, 36f, 4f, twoHanded: true, headPitch: 0f).Hips(0f, 0.20f).Lean(0f, 10f).FootL(0.10f, 0.60f, 0.10f).FootR(0.30f, 0.50f, -0.60f).Mouth(1.00f),
            // MoonCleave
            BerserkerCatPose.Sword(new Vector3(-0.50f, 1.00f, 1.10f), new Vector3(-0.80f, -0.58f, -0.05f), new Vector3(-0.50f, -0.50f, -0.70f), 0.10f, 58f, -40f, twoHanded: true, headPitch: 6f).Hips(0.10f, 0.15f).Lean(-16f, 26f).Look(10f, -6f).FootL(0.15f, 0.75f, -0.45f).FootR(0.35f, 0.95f, -0.15f).Mouth(0.80f),
            // MoonFall
            BerserkerCatPose.Sword(new Vector3(1.05f, 2.45f, 0.55f), new Vector3(0.40f, 0.86f, -0.10f), new Vector3(0.80f, -0.40f, 0f), 0.10f, -46f, 14f, headPitch: -52f, leftHand: new Vector3(-1.22f, 2.02f, 0.68f)).Hips(0f, 0f).Lean(14f, 12f).Look(14f, 22f).FootL(0.25f, 1.10f, 0.75f).FootR(0.05f, 0.75f, 0.90f).Mouth(0.35f),
            // MoonSlam
            BerserkerCatPose.Sword(new Vector3(1.02f, 1.32f, 0.88f), new Vector3(0.14f, -0.98f, 0.12f), Vector3.forward, 0.80f, 46f, 16f, headPitch: 26f, leftHand: new Vector3(-0.75f, 0.15f, 1.05f), kneelRight: true).Hips(0.08f, 0.05f).Lean(16f, 18f).Look(-6f, 12f).FootL(0.25f, 0f, 0.55f).Mouth(0.60f),
            // DragGather
            BerserkerCatPose.Sword(new Vector3(1.0f, 0.56f, -0.3f), new Vector3(0.58f, -0.17f, -0.8f), new Vector3(0f, -1f, 0f), 0.4f, 80f, 24f, headPitch:-16f, leftHand:new Vector3(-0.52f, 0.15f, 1.45f)).Hips(0.2f, -0.42f).Lean(10f, -8f).Look(-8f).FootL(0.2f, 0f, 0.15f).FootR(0.25f, 0f, -0.65f),
            // DragBrake
            BerserkerCatPose.Sword(new Vector3(0.98f, 0.82f, -0.7f), new Vector3(0.5f, -0.27f, -0.82f), new Vector3(0.3f, -0.9f, 0.2f), 0.55f, -16f, 54f, headPitch:6f, leftHand:new Vector3(-0.75f, 1.7f, 0.75f)).Hips(0.08f, -0.48f).Lean(16f, 8f).Look(-10f).FootL(0.18f, 0.05f, 0.85f).FootR(0.25f, 0f, 0.05f).Mouth(0.3f),
            // DragThrough
            BerserkerCatPose.Sword(new Vector3(0.6f, 1.05f, 1.15f), new Vector3(0.6f, -0.12f, 0.79f), new Vector3(-0.6f, 0.7f, 0.35f), 0.32f, 32f, 4f, headPitch:-4f, leftHand:new Vector3(-1.0f, 1.55f, 0.35f)).Hips(0f, 0.32f).Lean(2f, 4f).FootL(0.15f, 0f, -0.2f).FootR(0.12f, 0.25f, 0.5f).Mouth(0.7f),
            // DragFollow
            BerserkerCatPose.Sword(new Vector3(-0.42f, 2.85f, 0.75f), new Vector3(-0.58f, 0.8f, 0.12f), new Vector3(-0.5f, 0.2f, -0.8f), 0f, -8f, -40f, headPitch:10f, leftHand:new Vector3(-0.92f, 1.15f, -0.55f)).Hips(0f, 0.45f).Lean(16f, -18f).Look(10f).FootL(0.15f, 0.12f, -0.6f).FootR(0.1f, 0.6f, 0.6f).Mouth(1f),
            // DragSettle
            BerserkerCatPose.Sword(new Vector3(0.05f, 2.15f, 0.82f), new Vector3(-0.22f, 0.96f, 0.16f), new Vector3(0.35f, 0.1f, 0.93f), 0.24f, 6f, -14f, twoHanded: true, headPitch: 2f).Hips(0.04f, 0.2f).Lean(8f, 4f).Look(4f, -4f).FootL(0.12f, 0f, -0.3f).FootR(0.14f, 0f, 0.5f).Mouth(0.5f),
            // ThrustWindup
            BerserkerCatPose.Sword(new Vector3(0.8f, 1.32f, -0.75f), new Vector3(-0.16f, -0.03f, 1f), new Vector3(0f, -1f, 0f), 0.62f, 4f, 64f, headPitch:2f, leftHand:new Vector3(0.12f, 1.55f, 1.4f)).Hips(0.18f, -0.45f).Lean(10f, 10f).Look(-26f).FootL(0.1f, 0f, 0.65f).FootR(0.3f, 0f, -0.55f),
            // ThrustStrike
            BerserkerCatPose.Sword(new Vector3(0.22f, 1.4f, 1.9f), new Vector3(-0.04f, -0.07f, 1f), new Vector3(0f, -1f, 0f), 0.68f, 42f, -54f, headPitch:-12f, leftHand:new Vector3(-1.0f, 1.5f, -0.6f)).Hips(0f, 0.52f).Lean(4f, -6f).Look(16f).FootL(0.15f, 0f, -0.78f).FootR(0.05f, 0f, 0.95f).Mouth(0.8f),
            // ThrustSettle
            BerserkerCatPose.Sword(new Vector3(1.1f, 1.15f, 0.4f), new Vector3(0.95f, -0.2f, 0.2f), new Vector3(0.3f, -0.9f, -0.3f), 0.42f, 20f, 14f, headPitch:-2f, leftHand:new Vector3(-0.9f, 1.35f, 0.45f)).Hips(0f, -0.05f).Lean(8f, 8f).Look(-2f).FootL(0.12f, 0f, -0.3f).FootR(0.15f, 0f, 0.38f).Mouth(0.2f),
            // BashWindup
            BerserkerCatPose.Sword(new Vector3(0.78f, 0.95f, -0.7f), new Vector3(0.24f, -0.25f, -0.94f), new Vector3(0f, -1f, 0f), 0.6f, 22f, 74f, headPitch:10f, leftHand:new Vector3(0.55f, 1.35f, 0.3f)).Hips(0.12f, -0.38f).Lean(12f, 18f).Look(-28f, -8f).FootL(0.02f, 0f, 0.35f).FootR(0.25f, 0f, -0.5f),
            // BashStrike
            BerserkerCatPose.Sword(new Vector3(0.85f, 1.15f, -0.05f), new Vector3(0.42f, -0.3f, -0.86f), new Vector3(0f, -1f, 0f), 0.36f, 30f, 80f, headPitch:2f, leftHand:new Vector3(0.35f, 1.35f, 1.15f)).Hips(0f, 0.52f).Lean(-18f, 6f).Look(-28f).FootL(0.05f, 0.2f, 0.7f).FootR(0.1f, 0f, -0.65f).Mouth(0.7f),
            // BashSettle
            BerserkerCatPose.Sword(new Vector3(1.05f, 1.1f, -0.28f), new Vector3(0.66f, -0.23f, -0.72f), new Vector3(0f, -1f, 0f), 0.36f, 18f, 44f, headPitch:0f, leftHand:new Vector3(-0.75f, 1.5f, 0.85f)).Hips(0.08f, 0.08f).Lean(4f, 6f).Look(-8f, -3f).FootL(0.1f, 0f, 0.6f).FootR(0.16f, 0f, -0.5f).Mouth(0.3f),
            // HopLift
            BerserkerCatPose.Sword(new Vector3(0.05f, 3.12f, 0.02f), new Vector3(-0.6f, 0.62f, -0.5f), new Vector3(0f, 0.63f, 0.78f), 0.08f, -12f, -14f, twoHanded: true, headPitch: 12f).Hips(0.12f, -0.1f).Lean(-6f, -10f).Look(2f, 8f).FootL(0.02f, 0.42f, 0.38f).FootR(0.1f, 0f, -0.3f).Mouth(0.2f),
            // HopHang
            BerserkerCatPose.Sword(new Vector3(0.16f, 3.08f, -0.42f), new Vector3(0.36f, 0.12f, -0.93f), new Vector3(0f, 0.98f, 0.13f), -0.04f, -20f, 8f, twoHanded: true, headPitch: 12f).Hips(0.12f, 0.12f).Lean(5f, -24f).Look(-2f, -8f).FootL(0.02f, 0.72f, 0.5f).FootR(0.06f, 0.06f, -0.38f).Mouth(0.35f),
            // HopThrough
            BerserkerCatPose.Sword(new Vector3(0.04f, 2.3f, 1.12f), new Vector3(0.03f, 0.42f, 0.91f), new Vector3(0f, -0.91f, 0.42f), 0.22f, 26f, 2f, twoHanded: true, headPitch: 6f).Hips(0.02f, 0.18f).Lean(0f, 14f).FootL(0.12f, 0.22f, 0.7f).FootR(0.15f, 0f, -0.45f).Mouth(1f),
            // HopLand
            BerserkerCatPose.Sword(new Vector3(0.04f, 0.88f, 1.15f), new Vector3(0.06f, -0.44f, 0.9f), new Vector3(0f, -0.9f, -0.44f), 0.7f, 40f, 6f, twoHanded: true, headPitch: -10f).Hips(0f, 0.2f).Lean(4f, 16f).FootL(0.22f, 0f, 0.62f).FootR(0.25f, 0f, -0.5f).Mouth(0.7f),
            // CrossWindup
            BerserkerCatPose.Sword(new Vector3(1.05f, 2.2f, -0.35f), new Vector3(0.52f, 0.79f, -0.32f), new Vector3(-0.1f, 0.4f, 0.91f), 0.42f, 10f, 50f, leftHand: new Vector3(-0.35f, 1.7f, 1.2f), headPitch: 0f).Hips(0.18f, -0.22f).Lean(14f, -4f).Look(-12f, -6f).FootL(0.15f, 0f, 0.5f).FootR(0.22f, 0f, -0.45f).Mouth(0.2f),
            // CrossThroughA
            BerserkerCatPose.Sword(new Vector3(0.4f, 1.8f, 1.15f), new Vector3(0.28f, 0.24f, 0.93f), new Vector3(-0.76f, -0.64f, 0.1f), 0.36f, 20f, 4f, leftHand: new Vector3(-0.9f, 1.55f, 0.55f)).Hips(0.08f, 0.15f).Lean(2f, 8f).FootL(0.12f, 0f, 0.2f).FootR(0.12f, 0.12f, 0.1f).Mouth(0.7f),
            // CrossFollowA
            BerserkerCatPose.Sword(new Vector3(-0.55f, 0.95f, 0.85f), new Vector3(-0.78f, -0.35f, 0.52f), new Vector3(-0.55f, -0.7f, -0.45f), 0.5f, 32f, -44f, leftHand: new Vector3(-1.0f, 1.5f, -0.6f), headPitch: -4f).Hips(0.1f, 0.28f).Lean(-14f, 12f).Look(14f, 4f).FootL(0.15f, 0f, -0.35f).FootR(0.12f, 0f, 0.6f).Mouth(0.5f),
            // CrossTurn
            BerserkerCatPose.Sword(new Vector3(-0.72f, 2.42f, 0.2f), new Vector3(-0.52f, 0.79f, -0.32f), new Vector3(0.1f, 0.4f, 0.91f), 0.22f, -8f, -42f, twoHanded: true, headPitch: 2f).Hips(0.12f, 0.05f).Lean(-16f, -10f).Look(8f, 10f).FootL(0.12f, 0.25f, -0.2f).FootR(0.12f, 0f, 0.35f).Mouth(0.3f),
            // CrossThroughB
            BerserkerCatPose.Sword(new Vector3(0.0f, 1.8f, 1.2f), new Vector3(-0.2f, 0.24f, 0.95f), new Vector3(0.76f, -0.64f, 0.1f), 0.38f, 22f, -4f, twoHanded: true).Hips(0f, 0.25f).Lean(0f, 10f).FootL(0.12f, 0.12f, 0.6f).FootR(0.15f, 0f, -0.3f).Mouth(0.8f),
            // CrossFollowB
            BerserkerCatPose.Sword(new Vector3(1.08f, 0.95f, 0.25f), new Vector3(0.92f, -0.32f, 0.05f), new Vector3(0.3f, -0.7f, -0.6f), 0.52f, 32f, 44f, leftHand: new Vector3(-0.85f, 1.75f, 0.95f), headPitch: -4f).Hips(0.02f, 0.4f).Lean(18f, 12f).Look(-10f, -4f).FootL(0.15f, 0f, 1.0f).FootR(0.18f, 0f, -0.65f).Mouth(0.5f),
            // BlinkWindup
            BerserkerCatPose.Sword(new Vector3(1.12f, 1.02f, -0.78f), new Vector3(0.72f, 0.03f, -0.69f), new Vector3(0.75f, 0f, 0.66f), 0.64f, 34f, 56f, leftHand: new Vector3(-0.35f, 1.35f, 1.45f), headPitch: -4f).Hips(0.18f, -0.2f).Lean(10f, 10f).Look(-28f, 22f).FootL(0.3f, 0f, 0.6f).FootR(0.42f, 0f, -0.5f).Mouth(0.25f),
            // BlinkThrough
            BerserkerCatPose.Sword(new Vector3(0.48f, 1.05f, 1.2f), new Vector3(0.42f, -0.02f, 0.91f), new Vector3(-0.91f, 0f, 0.42f), 0.55f, 34f, 2f, leftHand: new Vector3(-1.1f, 1.2f, 0.5f), headPitch: -6f).Hips(0.08f, 0.15f).Lean(2f, 8f).Look(0f, 8f).FootL(0.25f, 0f, 0.2f).FootR(0.2f, 0.1f, 0.15f).Mouth(0.8f),
            // BlinkFollow
            BerserkerCatPose.Sword(new Vector3(-0.72f, 1.12f, 0.85f), new Vector3(-0.94f, 0.06f, -0.32f), new Vector3(0.32f, 0f, -0.94f), 0.55f, 28f, -58f, leftHand: new Vector3(-0.7f, 0.75f, -0.95f), headPitch: -6f).Hips(0.08f, 0.35f).Lean(-14f, 6f).Look(32f, -6f).FootL(0.2f, 0f, -0.55f).FootR(0.1f, 0f, 0.75f).Mouth(0.6f),
            // BlinkSettle
            BerserkerCatPose.Sword(new Vector3(-0.58f, 1.6f, 0.9f), new Vector3(-0.86f, 0.42f, -0.28f), new Vector3(0.2f, 0.7f, -0.68f), 0.32f, 14f, -40f, leftHand: new Vector3(-0.9f, 0.95f, 0.1f), headPitch: 2f).Hips(0f, 0.12f).Lean(-10f, 4f).Look(12f, 8f).FootL(0.15f, 0f, -0.2f).FootR(0.12f, 0f, 0.35f).Mouth(0.2f),
            // SlashGather
            BerserkerCatPose.Sword(new Vector3(-0.38f, 0.98f, 0.78f), new Vector3(-0.86f, -0.12f, 0.30f), new Vector3(0.30f, 0.10f, 0.95f), 0.52f, 30.00f, -44.00f, twoHanded: true, headPitch: -6.00f).Hips(0.12f, 0.10f).Lean(-8.00f, 12.00f).Look(14.00f, -6.00f).FootL(0.14f, 0.00f, -0.16f).FootR(0.16f, 0.00f, 0.34f),
            // PullStrainA
            BerserkerCatPose.Sword(new Vector3(0.05f, 0.86f, 1.02f), new Vector3(0.08f, -0.42f, 0.90f), new Vector3(0.00f, -1.00f, 0.00f), 0.82f, -12.00f, 2.00f, twoHanded: true, headPitch: -14.00f).Hips(0.02f, -0.08f).Lean(4.00f, 2.00f).Look(0.00f, 6.00f).FootL(0.34f, 0.00f, 0.68f).FootR(0.40f, 0.00f, 0.22f).Mouth(0.60f),
            // PullStrainB
            BerserkerCatPose.Sword(new Vector3(0.05f, 0.83f, 1.03f), new Vector3(0.08f, -0.42f, 0.90f), new Vector3(0.00f, -1.00f, 0.00f), 0.78f, 26.00f, -14.00f, twoHanded: true, headPitch: 34.00f).Hips(0.06f, -0.20f).Lean(-14.00f, 18.00f).Look(-4.00f, -14.00f).FootL(-0.12f, 0.00f, 0.80f).FootR(0.35f, 0.00f, -0.35f).Mouth(0.80f),
            // PullFree
            BerserkerCatPose.Sword(new Vector3(1.18f, 2.58f, 0.00f), new Vector3(0.52f, 0.84f, 0.02f), new Vector3(0.30f, -0.10f, -0.95f), 0.22f, -20.00f, 24.00f, headPitch: -4.00f, leftHand: new Vector3(-0.95f, 2.30f, 0.62f)).Hips(0.08f, -0.34f).Lean(12.00f, -14.00f).Look(-8.00f, 8.00f).FootL(0.12f, 0.28f, 0.40f).FootR(0.20f, 0.00f, -0.62f).Mouth(0.80f),
            // FlourishUp
            BerserkerCatPose.Sword(new Vector3(1.18f, 2.05f, 0.42f), new Vector3(0.82f, 0.50f, 0.28f), new Vector3(-0.50f, 0.80f, 0.00f), 0.10f, -4.00f, 24.00f, headPitch: 2.00f, leftHand: new Vector3(-0.95f, 1.10f, 0.30f)).Hips(-0.10f, 0.02f).Lean(-10.00f, -4.00f).Look(-6.00f, 4.00f).FootL(0.06f, 0.00f, 0.10f).FootR(0.10f, 0.00f, -0.08f),
            // FlourishDown
            BerserkerCatPose.Sword(new Vector3(1.16f, 1.38f, 0.72f), new Vector3(0.74f, 0.06f, 0.67f), new Vector3(0.10f, -0.95f, -0.05f), 0.26f, 24.00f, 8.00f, leftHand: new Vector3(-0.95f, 1.45f, 0.15f)).Hips(0.10f, 0.04f).Lean(12.00f, 12.00f).Look(-4.00f, -4.00f).FootL(0.08f, 0.00f, 0.08f).FootR(0.12f, 0.00f, 0.06f),
        };

        [Header("登場（T45）")]
        [Tooltip("睡覺：趴在橫放地上的刀上，右手按著刀柄、左手搭在刀身上，頭枕著")]
        public BerserkerCatPose sleepPose = BerserkerCatPose.Sword(new Vector3(0.6f, 0.22f, 1.05f), new Vector3(-0.98f, 0, 0.18f), Vector3.forward, 0.9f, 72, 8, headPitch: 12, leftHand: new Vector3(-0.42f, 0.24f, 1.2f)).Hips(0, 0.05f).Lean(6, 14).Look(-6, 16).FootL(0.1f, 0, -0.45f).FootR(0.12f, 0, -0.35f);
        [Tooltip("睡覺時呼吸起伏的高度與每秒次數")]
        public float sleepBreath = 0.04f;
        [Min(0f)] public float sleepBreathRate = 0.3f;
        [Tooltip("耳朵轉動一次：轉的角度與時間（秒）")]
        public float earTwitchAngle = 35f;
        [Min(0.01f)] public float earTwitchTime = 0.5f;
        [Tooltip("隔幾秒眨一次眼（隨機範圍）、眨一下多久；睡覺、理毛、打哈欠時一直閉著，第二階段不眨")]
        public Vector2 blinkInterval = new Vector2(2.2f, 5.5f);
        [Min(0f)] public float blinkTime = 0.12f;
        [Tooltip("壓平耳朵（不可格擋招）時露出牙齒的張嘴比例：哈氣")]
        [Range(0f, 1f)] public float hissMouth = 0.45f;
        [Tooltip("張嘴時下巴往下轉的角度")]
        public float jawOpenAngle = 32f;

        [Header("刀身（架刀微光、刀刃反光）")]
        [ColorUsage(true, true)] public Color bladeGlowColor = new Color(0.6f, 0.65f, 0.75f, 1f);
        [ColorUsage(true, true)] public Color bladeGlintColor = new Color(6f, 6f, 5.5f, 1f);
        [Tooltip("一次反光的時間（秒）")]
        [Min(0.01f)] public float bladeGlintTime = 0.25f;

        [Header("第二階段外觀（T43）")]
        [Tooltip("全身炸毛時多出來的毛刺（預設關著，炸毛時打開）")]
        public GameObject[] bristleFur = new GameObject[0];
        [Tooltip("平常的瞳孔（縮成細線時關掉）")]
        public GameObject[] roundPupils = new GameObject[0];
        [Tooltip("閉上的眼皮（預設關著）")]
        public GameObject[] eyelids = new GameObject[0];
        [Tooltip("縮成細線的瞳孔（預設關著；黑色，襯在發紅光的眼睛上）")]
        public GameObject[] slitPupils = new GameObject[0];
        [Tooltip("刀的外觀（鐵刀 → 炸開後的血月刃）")]
        public BerserkerCatBlade swordBlade;
        [Tooltip("眼睛拖出的紅色光軌（預設不畫，細瞳時打開）")]
        public TrailRenderer[] eyeTrails = new TrailRenderer[0];
        [Tooltip("眼睛的紅光照在臉上的燈（平常關著）")]
        public Light eyeLight;
        [Tooltip("全身炸毛時剪影放大多少（企劃書：約 10%）；只放大外觀，碰撞與判定範圍不變")]
        [Min(1f)] public float bristleScale = 1.1f;
        [Tooltip("炸毛、眼睛變紅的速度（每秒）")]
        [Min(0.01f)] public float enrageSpeed = 4f;
        [Tooltip("第二階段眼睛的紅光；比不可格擋的紅眼閃暗，閃的時候才看得出來")]
        [ColorUsage(true, true)] public Color rageEyeColor = new Color(3.2f, 0.07f, 0.05f, 1f);
        [Tooltip("紅眼照在臉上的光的強度；不可格擋的紅眼閃時再加亮幾倍")]
        [Min(0f)] public float rageEyeLight = 0.35f;
        [Min(1f)] public float rageEyeLightFlash = 11f;

        [Header("姿勢切換（彈簧）")]
        [Tooltip("換姿勢的快慢（約 3.4 / 這個值 秒到位）；招式有指定到位時間時照招式的")]
        [Min(1f)] public float poseRate = 11f;
        [Tooltip("阻尼：身體、手、刀、頭；1 = 不會衝過頭，越小收勢時晃越多")]
        [Range(0.05f, 1f)] public float bodyDamping = 0.72f;
        [Range(0.05f, 1f)] public float handDamping = 0.7f;
        [Range(0.05f, 1f)] public float bladeDamping = 0.62f;
        [Range(0.05f, 1f)] public float headDamping = 0.8f;
        [Tooltip("揮刀結束時留多少速度給彈簧（衝過頭的幅度）")]
        [Range(0f, 1f)] public float swingCarry = 0.45f;
        [Tooltip("停在招式姿勢時繼續繃緊：沿原本的方向再過去多少比例、多久繃到底（秒）")]
        [Range(0f, 0.3f)] public float strain = 0.08f;
        [Min(0.01f)] public float strainTime = 0.45f;
        [Tooltip("繃緊時手與身體的顫抖（m、度）與每秒次數")]
        [Min(0f)] public float tremble = 0.01f;
        [Min(0f)] public float trembleRate = 13f;
        [Tooltip("咆哮時的顫抖是繃緊時的幾倍")]
        [Min(0f)] public float roarTremor = 3f;
        [Tooltip("手換位置時離身體中軸至少多遠（m），才不會從胸口穿過去")]
        [Min(0f)] public float bodyClearance = 0.58f;
        [Tooltip("頭跟著身體前傾時抵銷的比例（1 = 頭一直看正前方）")]
        [Range(0f, 1f)] public float headCompensation = 0.7f;
        [Tooltip("雙手握刀時，左手握在刀柄的哪裡（從握點往柄尾的距離）")]
        [Min(0f)] public float secondHandOffset = 0.32f;
        [Tooltip("扭腰時骨盆分到的比例（其餘在胸口）")]
        [Range(0f, 1f)] public float hipYawShare = 0.4f;

        [Header("雙腳")]
        [Tooltip("雙腳左右的間距（各離中線）")]
        public float footSpread = 0.38f;
        [Tooltip("腳踝的高度")]
        public float footHeight = 0.12f;
        [Tooltip("右膝跪地時右腳往後的距離與高度")]
        public Vector2 kneelFoot = new Vector2(-0.75f, 0.08f);
        [Tooltip("腳往後伸時踮起來：每往後 1 m 踮幾度、最多幾度；腳踝到腳趾根的長度用來算踮起的高度")]
        public float toePitchPerMeter = 70f;
        public float toePitchMax = 48f;
        public float toeLength = 0.24f;
        [Tooltip("腳掌外八的角度")]
        public float toeOut = 9f;

        [Header("手掌、肩甲、腰布、鈴鐺（跟著姿勢算，沒有動畫）")]
        [Tooltip("手越過身體時手肘改往前彎：手離胸口中線（往自己那一側為正，m）低於 x 開始、到 y 完全往前")]
        public Vector2 elbowCross = new Vector2(0.25f, -0.15f);
        [Tooltip("手腕離地低於這個高度時爪子平貼地面（從 y 開始貼、低於 x 完全貼平，m）")]
        public Vector2 pawGround = new Vector2(0.28f, 0.6f);
        [Tooltip("肩甲跟著左上臂轉的比例")]
        [Range(0f, 1f)] public float pauldronFollow = 0.4f;
        [Tooltip("腰布跟上姿勢的速度（越小越飄）")]
        [Min(0f)] public float clothSpeed = 9f;
        [Tooltip("腰布被移動帶起來：每 1 m/s 往後飄多少")]
        [Min(0f)] public float clothDrag = 0.09f;
        [Tooltip("倒下時刀掉在離胸口多遠、離地多高（m）")]
        public Vector2 swordDrop = new Vector2(1.15f, 0.12f);
        [Tooltip("鈴鐺往下垂的速度，以及最多離開柄尾方向幾度（不會垂進刀柄裡）")]
        [Min(0f)] public float bellSpeed = 8f;
        public float bellLimit = 105f;

        [Header("步伐")]
        public BerserkerCatFeet feet = new BerserkerCatFeet();
        [Tooltip("抬一隻腳時骨盆往另一隻腳移多少（m）、肩膀跟著斜幾度")]
        public float stepSway = 0.08f;
        public float stepRoll = 4f;
        [Tooltip("踩下去時身體往下沉的力道")]
        [Min(0f)] public float stepDip = 2.2f;
        [Tooltip("移動時身體往移動方向傾：每 1 m/s 幾度、最多幾度")]
        [Min(0f)] public float leanPerSpeed = 2.2f;
        [Min(0f)] public float leanMax = 11f;

        [Header("四足衝刺")]
        [Tooltip("一次收身加伸展前進幾公尺；彈起的高度（m）")]
        [Min(0.1f)] public float dashStride = 3.4f;
        [Min(0f)] public float dashHop = 0.22f;

        [Header("墊步")]
        [Tooltip("跳起的高度（m）")]
        [Min(0f)] public float hopHeight = 0.2f;

        [Header("呼吸與重心")]
        [Tooltip("每秒呼吸次數（平常、第二階段、暈眩）")]
        [Min(0f)] public float breathRate = 0.32f, breathRateEnraged = 0.55f, breathRateStunned = 0.85f;
        [Tooltip("呼吸時胸口挺起的角度、身體與手起伏的高度（m）；暈眩時加倍")]
        [Min(0f)] public float breathSpine = 1.8f, breathRise = 0.014f;
        [Tooltip("站著時重心左右換腳的幅度（m）與每秒次數")]
        [Min(0f)] public float swayShift = 0.05f, swayRate = 0.11f;

        [Header("理毛")]
        [Tooltip("左爪上下舔的幅度與每秒次數")]
        public float groomLick = 0.08f;
        [Min(0f)] public float groomLickRate = 2.2f;

        [Header("尾巴")]
        [Tooltip("尾巴被身體甩：每秒轉 1 度甩幾度、橫移 1 m/s 甩幾度、最多幾度；一節一節傳下去的速度")]
        [Min(0f)] public float tailDragTurn = 0.09f, tailDragSide = 9f, tailDragMax = 55f, tailDragSpeed = 16f;
        [Tooltip("往前跑 1 m/s 尾巴往後拉平幾度")]
        [Min(0f)] public float tailStream = 5f;
        [Tooltip("低垂：根部往下的角度、每節往上捲的角度、左右慢擺的角度與每秒次數")]
        public float tailLowPitch = -55f;
        public float tailLowCurl = 9f;
        public float tailSwayAngle = 14f;
        [Min(0f)] public float tailSwayRate = 0.35f;
        [Tooltip("豎直炸毛：根部往上的角度、每節的角度、抖動的角度與每秒次數、毛變粗的比例")]
        public float tailBristlePitch = 78f;
        public float tailBristleCurl = 2f;
        [Tooltip("豎直時往左邊倒的角度與每節彎回來的角度：從正面看才看得出是尾巴，不會像頭上戴了東西")]
        public float tailBristleLean = 26f;
        public float tailBristleLeanCurl = -5f;
        public float tailTremble = 3f;
        [Min(0f)] public float tailTrembleRate = 9f;
        [Tooltip("蒙皮尾巴的炸毛幅度做在網格的 blend shape 裡，改了要重跑 Build Boss")]
        [Min(0f)] public float tailBristlePuff = 0.6f;
        [Tooltip("垂地（暈眩）：根部往下的角度、每節的角度")]
        public float tailDownPitch = -60f;
        public float tailDownCurl = 9f;

        [Header("耳朵（飛機耳）")]
        [Tooltip("壓平時往後倒的角度與往外的角度")]
        public float earFlatPitch = 70f;
        public float earFlatRoll = 35f;
        [Min(0f)] public float earSpeed = 18f;

        [Header("眼睛（紅眼閃）")]
        [ColorUsage(true, true)] public Color eyeColor = new Color(1.2f, 0.95f, 0.3f, 1f);
        [ColorUsage(true, true)] public Color eyeFlashColor = new Color(6f, 0.3f, 0.2f, 1f);
        [Tooltip("一次紅眼閃的時間（秒）")]
        [Min(0.01f)] public float eyeFlashTime = 0.45f;
        [Tooltip("第二階段眼睛本來就是紅的：紅眼閃改成更亮的火紅色，而且放大這麼多倍")]
        [ColorUsage(true, true)] public Color rageEyeFlashColor = new Color(4.6f, 0.06f, 0.04f, 1f);
        [Min(1f)] public float rageEyeFlashScale = 1.6f;

        [Header("搖臀（飛撲壓制的前搖）")]
        public float wiggleYaw = 10f;
        public float wiggleRoll = 6f;
        [Min(0f)] public float wiggleRate = 3f;

        [Header("甩頭（回整）")]
        public float headShakeAngle = 22f;
        [Min(0f)] public float headShakeRate = 3.5f;

        [Header("受擊（Flinch）")]
        [Tooltip("上身被打得往後仰的角度、骨盆被推開多遠（m）；腳留在原地")]
        public float flinchAngle = 11f;
        [Min(0f)] public float flinchPush = 0.12f;
        [Range(0f, 0.5f)] public float flinchSquash = 0.05f;
        [Tooltip("晃回來的快慢與阻尼")]
        [Min(1f)] public float flinchRate = 17f;
        [Range(0.05f, 1f)] public float flinchDamping = 0.42f;

        [Header("落地、起跳的壓縮")]
        [Tooltip("離地多高算在空中（m）")]
        [Min(0f)] public float airHeight = 0.12f;
        [Tooltip("落地時壓扁的比例（每 1 m/s）與最多")]
        [Min(0f)] public float landSquash = 0.012f, landSquashMax = 0.16f;
        [Tooltip("整圈轉完收不住，多轉過去的力道（每秒度）與收回來的快慢")]
        [Min(0f)] public float spinCarry = 260f;
        [Min(1f)] public float spinSettle = 7f;

        [Header("倒地（血量歸零）")]
        [Range(0f, 90f)] public float fallAngle = 80f;
        [Tooltip("膝蓋一軟垮下去的時間，之後倒下的時間（秒）")]
        [Min(0f)] public float fallBuckleTime = 0.3f;
        [Min(0.01f)] public float fallTime = 0.55f;

        BerserkerCatStance stance;
        BerserkerCatAction action;
        BerserkerCatTail tailState;
        bool earsFlat, hipWiggle, swordVisible = true, initialized;
        BerserkerCatPose current;
        // 姿勢彈簧：每個欄位的速度（刀的方向另外用角速度）、換姿勢的快慢、停在招式姿勢多久與從哪裡過來
        BerserkerCatPose speed;
        Vector3 bladeSpin;
        float rate, holdTime, strainScale;
        BerserkerCatPose holdFrom;
        int settlePose = -1;
        // 根物件的移動（模型座標的速度、轉速）、離地、墊步與衝刺
        Vector3 lastPosition, rootVelocity;
        float lastYaw, yawRate, floor, airTime, fallSpeed;
        bool airborne, tracked;
        float hopTime, hopDuration, dashPhase, sidestepSide;
        // 走路：現在用哪種拿刀的樣子、還走多久、步伐；架式裡走動的時間
        int walkIndex;
        float walkTimer, gaitPhase, prowlTime;
        // 跟著身體晃的量：骨盆下沉、重心、傾斜、受擊、壓縮、尾巴
        float dip, dipSpeed, sway, swaySpeed, legDrop, squash, squashSpeed, spinSpeed, breathPhase;
        Vector2 lean, leanSpeed, jolt, joltSpeed;
        Vector3 modelRest;
        readonly float[] tailLag = new float[8];
        float tremor;
        float twoHandWeight, kneelWeight, shakeWeight, groomWeight, wiggleWeight, bristleWeight, tailDownWeight, earWeight;
        // 登場（T45）：睡覺的呼吸、耳朵轉動、張嘴
        float sleepWeight, earTwitchTimer, mouthWeight;
        bool earTwitchLeft;
        Quaternion jawRest;
        float clothFrontAngle, clothBackAngle;
        Vector3 bellHang;
        float blinkTimer = 2f;
        float time, eyeFlashTimer;
        Vector3 hipsRest;
        Quaternion chestRest, headRest, earLRest, earRRest;
        Vector3 fallAxis = Vector3.right;
        float fallWeight, fallTimer;
        bool fallen;
        // 招式姿勢（T39）：有就蓋過架式；Swing 期間照時間掃過去（經過 via），不經過平滑
        int movePose = -1, swingVia = -1;
        bool swinging;
        BerserkerCatPose swingFrom;
        float swingTime, swingDuration, swingViaShare;
        // 水平斬的整圈：模型額外的轉角（度）
        float spinAngle, spinTotal, spinTime, spinDuration;
        bool bladeGlow, bladeLit;
        // T40：蓋過架式的「手上有沒有刀」（取刀技握柄時、擲刃出手時）；藏起整隻貓（瞬刃劍氣化為殘影）
        bool? swordHeldOverride;
        bool hidden;
        Renderer[] modelRenderers;
        float bladeGlintTimer;
        // 第二階段外觀（T43）：全身炸毛、紅眼細瞳（刀在 BerserkerCatBlade）
        bool furBristled, pupilsSlit, eyesTinted;
        float furWeight, rageEyeWeight;
        Vector3[] bristleFurRest = new Vector3[0];
        MaterialPropertyBlock bladeBlock;
        MaterialPropertyBlock eyeBlock;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        public BerserkerCatStance Stance => stance;
        public BerserkerCatAction Action => action;
        public BerserkerCatTail Tail => tailState;
        public bool EarsFlat => earsFlat;
        public bool HipWiggle => hipWiggle;
        /// <summary>手上的刀現在看得見（不在丟出、沒被藏起來）。</summary>
        public bool SwordInHand => swordVisible && !hidden;
        /// <summary>鈴鐺的世界座標（沒接時用刀尖）。</summary>
        public Vector3 BellPosition => bell != null ? bell.position : SwordTip;
        /// <summary>整隻貓藏起來了（瞬刃劍氣化為殘影）。</summary>
        public bool Hidden => hidden;

        /// <summary>蓋過架式決定手上有沒有刀（T40）：true = 有（握住場上的刀）、false = 沒有（擲出）、null = 照架式與招式姿勢。</summary>
        public void SetSwordHeld(bool? held) => swordHeldOverride = held;

        // ---------- 第二階段外觀（T43） ----------

        /// <summary>第二階段的外觀全開（全身炸毛、紅眼細瞳、血月刃）。</summary>
        public bool Enraged => furBristled && pupilsSlit && BladeAwakened;
        public bool FurBristled => furBristled;
        public bool PupilsSlit => pupilsSlit;
        public bool BladeAwakened => swordBlade != null && swordBlade.Awakened;
        /// <summary>手上這把刀的刀光（血月刃有自己的造型）。</summary>
        public TimedFx BladeFx(TimedFx prefab) => swordBlade != null ? swordBlade.Fx(prefab) : prefab;

        /// <summary>全身炸毛：剪影放大 bristleScale、毛刺豎起、尾巴蓬起（尾巴的角度照舊是招式的提示）。immediate 時不漸變。</summary>
        public void SetFurBristle(bool on, bool immediate = false)
        {
            EnsureInitialized();
            furBristled = on;
            if (immediate) furWeight = on ? 1f : 0f;
        }

        /// <summary>瞳孔縮成細線、眼睛發紅光並拖出光軌。immediate 時不漸變。</summary>
        public void SetPupilsSlit(bool on, bool immediate = false)
        {
            pupilsSlit = on;
            if (immediate) rageEyeWeight = on ? 1f : 0f;
            foreach (var trail in eyeTrails)
            {
                if (trail == null) continue;
                trail.Clear();
                trail.emitting = on;
            }
            foreach (var g in slitPupils)
            {
                if (g != null) g.SetActive(on);
            }
            foreach (var g in roundPupils)
            {
                if (g != null) g.SetActive(!on);
            }
        }

        /// <summary>刀的鐵殼炸開，換成血月刃。immediate 時沒有炸開的過程。</summary>
        public void SetBladeAwakened(bool on, bool immediate = false)
        {
            if (swordBlade != null) swordBlade.SetAwakened(on, immediate);
        }

        /// <summary>第二階段的外觀一次到位（開或關）。</summary>
        public void SetEnraged(bool on, bool immediate = false)
        {
            SetFurBristle(on, immediate);
            SetPupilsSlit(on, immediate);
            SetBladeAwakened(on, immediate);
        }

        /// <summary>藏起整隻貓的外觀（瞬刃劍氣消失到現身；碰撞、無敵由招式處理）。</summary>
        public void SetHidden(bool on)
        {
            if (hidden == on) return;
            hidden = on;
            if (modelRenderers == null && model != null) modelRenderers = model.GetComponentsInChildren<Renderer>(true);
            if (modelRenderers == null) return;
            foreach (var r in modelRenderers)
            {
                if (r != null) r.enabled = !on;
            }
            foreach (var trail in eyeTrails)
            {
                if (trail != null) trail.Clear(); // 瞬移前後不要連成一條長線
            }
        }

        /// <summary>招式姿勢的右手握點（模型座標）；取刀技用來決定站在刀旁的哪裡。</summary>
        public Vector3 MovePoseGrip(BerserkerCatMovePose pose)
        {
            int i = (int)pose;
            Vector3 grip = movePoses != null && i >= 0 && i < movePoses.Length ? movePoses[i].grip : Vector3.zero;
            return grip * Mathf.Lerp(1f, bristleScale, furWeight); // 第二階段剪影放大，握點跟著（T43）
        }

        /// <summary>刀尖目前的世界座標（刀刮地的火花、塵土用）。</summary>
        public Vector3 SwordTip => sword != null ? sword.TransformPoint(0f, bladeTip, 0f) : transform.position;

        /// <summary>換架式：刀、身體平滑轉到那個架式的姿勢。</summary>
        public void SetStance(BerserkerCatStance value)
        {
            if (stance == value) return;
            stance = value;
            if (movePose < 0 && !swinging) Head(0f, 0f);
        }

        /// <summary>換架式，途中先經過 via 再到（刀直接轉過去會穿過身體的組合用）。</summary>
        public void SetStanceVia(BerserkerCatStance value, BerserkerCatMovePose via, float duration, float viaShare = 0.5f)
        {
            stance = value;
            Swing(null, duration, via, viaShare);
        }

        /// <summary>立刻擺成那個架式（不經過轉換）。</summary>
        public void SetStanceImmediate(BerserkerCatStance value)
        {
            stance = value;
            EnsureInitialized();
            current = TargetPose();
            SnapWeights();
        }

        /// <summary>蓋在架式上的動作；理毛與暈眩有自己的姿勢，踱步只加上步伐。</summary>
        public void SetAction(BerserkerCatAction value)
        {
            if (action == value) return;
            action = value;
            bool struck = value == BerserkerCatAction.Stunned || value == BerserkerCatAction.Hurt;
            if (struck) swinging = false;
            if (struck || movePose < 0 && !swinging) Head(value == BerserkerCatAction.Hurt ? 0.09f : value == BerserkerCatAction.Stunned ? 0.26f : 0f, 0f);
        }

        public void SetTail(BerserkerCatTail value) => tailState = value;

        /// <summary>飛機耳：耳朵往後壓平（即將出不可格擋招）。</summary>
        public void SetEarsFlat(bool on) => earsFlat = on;

        /// <summary>伏低左右搖臀（飛撲壓制的前搖）。</summary>
        public void SetHipWiggle(bool on) => hipWiggle = on;

        /// <summary>耳朵轉動一次（T45 登場：睡夢中聽到玩家走近）。</summary>
        public void TwitchEar(bool left = true)
        {
            earTwitchLeft = left;
            earTwitchTimer = earTwitchTime;
        }

        /// <summary>嘴巴張開的比例 0..1（T45：打哈欠、咆哮；Debug 與驗收讀）。</summary>
        public float MouthOpen => mouthWeight;

        /// <summary>紅眼閃一次（不可格擋招的確認提示；哈氣聲是另外的音效）。</summary>
        public void FlashEyes() => eyeFlashTimer = eyeFlashTime;

        /// <summary>被打：上身往後仰、骨盆被推開，腳留在原地，晃一下收回來。</summary>
        public void Flinch(Vector3 away, float strength)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            Vector3 local = transform.InverseTransformDirection(away.normalized);
            joltSpeed += new Vector2(local.x, local.z) * (strength * flinchRate);
            squashSpeed += flinchSquash * strength * flinchRate;
        }

        public void Fall(Vector3 away)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            fallAxis = transform.InverseTransformDirection(Vector3.Cross(Vector3.up, away.normalized));
            fallen = true;
        }

        /// <summary>墊步：duration 秒內小跳一步，身體往 side 倒（負 = 往自己的左邊、正 = 右邊、0 = 往後）。</summary>
        public void Sidestep(float side, float duration)
        {
            action = BerserkerCatAction.Sidestep;
            sidestepSide = side;
            hopTime = 0f;
            hopDuration = Mathf.Max(0.05f, duration);
        }

        /// <summary>收掉動作與肢體提示（架式不變）。</summary>
        public void ResetPose()
        {
            action = BerserkerCatAction.None;
            tailState = BerserkerCatTail.Low;
            earsFlat = hipWiggle = false;
        }

        /// <summary>目前蓋在架式上的招式姿勢；沒有時是 null。</summary>
        public BerserkerCatMovePose? MovePose => movePose >= 0 ? (BerserkerCatMovePose?)movePose : null;

        /// <summary>
        /// 招式姿勢（T39）：蓋過架式的姿勢（蓄力、翻腕），arrive 秒到位（0 = 照 poseRate）。
        /// 到位後沿原本的方向慢慢繃緊，strained 是繃緊的程度（0 = 不動，握住插在地上的刀時用）。
        /// </summary>
        public void SetMovePose(BerserkerCatMovePose pose, float arrive = 0f, float strained = 1f)
        {
            EnsureInitialized();
            if (movePose == (int)pose && !swinging) return; // 已經在這個姿勢：不要重頭繃緊
            swinging = false;
            settlePose = -1;
            movePose = (int)pose;
            Head(arrive, strained);
        }

        // 往新姿勢出發：記下從哪裡來（繃緊的方向）與快慢
        void Head(float arrive, float strained)
        {
            holdFrom = current;
            holdTime = 0f;
            strainScale = strained;
            rate = arrive > 0f ? Mathf.Clamp(3.4f / arrive, 4f, 40f) : poseRate;
        }

        /// <summary>立刻擺成招式姿勢（不平滑；瞬刃劍氣現身的那一刻）。</summary>
        public void SetMovePoseImmediate(BerserkerCatMovePose pose)
        {
            SetMovePose(pose);
            EnsureInitialized();
            current = TargetPose();
            SnapWeights();
        }

        /// <summary>右手握刀的世界座標（擲刃出手的位置）。</summary>
        public Vector3 GripPosition => sword != null ? sword.position : transform.position;

        /// <summary>
        /// 揮刀：duration 秒內從目前的姿勢照時間掃到 to（身體先走、手跟上、刀最後），有 via 時先在 viaShare 的時間掃到 via 再到 to，控制刀走的弧線。
        /// 掃完把速度交給彈簧，衝過頭再收回來停在 to；有 settle 時收在 settle。
        /// </summary>
        public void Swing(BerserkerCatMovePose? to, float duration, BerserkerCatMovePose? via = null, float viaShare = 0.5f, BerserkerCatMovePose? settle = null)
        {
            EnsureInitialized();
            swingFrom = current;
            movePose = to.HasValue ? (int)to.Value : -1; // 沒有 to = 揮回架式的姿勢
            swingVia = via.HasValue ? (int)via.Value : -1;
            swingViaShare = Mathf.Clamp(viaShare, 0.05f, 0.95f);
            settlePose = settle.HasValue ? (int)settle.Value : -1;
            swingTime = 0f;
            swingDuration = Mathf.Max(0.01f, duration);
            swinging = true;
            Head(0f, 0f);
        }

        /// <summary>收掉招式姿勢、整圈旋轉與刀身微光，平滑回到目前的架式。</summary>
        public void ClearMovePose()
        {
            movePose = settlePose = -1;
            swinging = false;
            spinDuration = 0f;
            spinAngle = Mathf.DeltaAngle(0f, spinAngle); // 還沒轉完的角度由彈簧收回來
            bladeGlow = false;
            Head(0f, 0f);
        }

        /// <summary>整隻貓沿身體軸轉 turns 圈（水平斬；從右往前往左轉），duration 秒，先快後慢。</summary>
        public void Spin(float duration, float turns)
        {
            spinTotal = -360f * turns;
            spinTime = 0f;
            spinDuration = Mathf.Max(0.01f, duration);
            spinAngle = spinSpeed = 0f;
        }

        /// <summary>刀身微光（架刀維持期間）。</summary>
        public void SetBladeGlow(bool on) => bladeGlow = on;

        /// <summary>刀刃反光一閃（架刀放刀前、快速斜砍）。</summary>
        public void GlintBlade() => bladeGlintTimer = bladeGlintTime;

        /// <summary>頭暈：單膝跪地插刀；結束時回到原本的架式（T42 起由流程換成回整）。</summary>
        public void SetStunned(bool on)
        {
            if (on) SetAction(BerserkerCatAction.Stunned);
            else if (action == BerserkerCatAction.Stunned) SetAction(BerserkerCatAction.None);
        }

        void Awake() => EnsureInitialized();

        void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            if (hips != null) hipsRest = hips.localPosition;
            if (model != null) modelRest = model.localPosition;
            floor = transform.position.y;
            rate = poseRate;
            chestRest = chest != null ? chest.localRotation : Quaternion.identity;
            headRest = head != null ? head.localRotation : Quaternion.identity;
            earLRest = earL != null ? earL.localRotation : Quaternion.identity;
            earRRest = earR != null ? earR.localRotation : Quaternion.identity;
            jawRest = jaw != null ? jaw.localRotation : Quaternion.identity;
            bristleFurRest = new Vector3[bristleFur.Length];
            for (int i = 0; i < bristleFur.Length; i++) bristleFurRest[i] = bristleFur[i] != null ? bristleFur[i].transform.localScale : Vector3.one;
            eyeBlock = new MaterialPropertyBlock();
            current = TargetPose();
            SnapWeights();
        }

        BerserkerCatPose TargetPose()
        {
            switch (action)
            {
                case BerserkerCatAction.Stunned: return stunPose;
                case BerserkerCatAction.Sleep: return sleepPose;
                case BerserkerCatAction.Hurt: return hurtPose;
            }
            if (fallen) return fallPose;
            if (movePose >= 0 && movePoses != null && movePose < movePoses.Length) return movePoses[movePose];
            int i = (int)stance;
            var pose = stancePoses != null && i >= 0 && i < stancePoses.Length ? stancePoses[i] : default;
            switch (action)
            {
                case BerserkerCatAction.Groom: return groomPose;
                case BerserkerCatAction.Pace when stance == BerserkerCatStance.None: return walkPoses[Mathf.Clamp(walkIndex, 0, walkPoses.Length - 1)];
                case BerserkerCatAction.Stalk when stance == BerserkerCatStance.None: return stalkPose;
                case BerserkerCatAction.Prowl when stance == BerserkerCatStance.LeftShoulder: return Shifted(pose, holdLeftShoulder);
                case BerserkerCatAction.Prowl when stance == BerserkerCatStance.RightBack: return Shifted(pose, holdRightBack);
                case BerserkerCatAction.Prowl when stance == BerserkerCatStance.Overhead: return Shifted(pose, holdOverhead);
                case BerserkerCatAction.Dash: return DashPose(pose.swordInHand);
                case BerserkerCatAction.Sidestep:
                    var step = sidestepSide > 0f ? sidestepRightPose : sidestepLeftPose;
                    if (sidestepSide == 0f) Blend(ref step, sidestepRightPose, 0.5f);
                    if (!pose.swordInHand || stance != BerserkerCatStance.None) KeepArms(ref step, pose); // 刀留在架式的位置，架式照樣看得出來
                    return step;
            }
            return pose;
        }

        // 在架式裡走動：架式與另一個重心之間慢慢來回
        BerserkerCatPose Shifted(BerserkerCatPose pose, in BerserkerCatPose other)
        {
            if (other.bladeDirection != Vector3.zero) Blend(ref pose, other, 0.5f - 0.5f * Mathf.Cos(prowlTime / holdSwayTime * Mathf.PI * 2f));
            return pose;
        }

        // 踱步：換拿刀的樣子（換的時候順手甩一下）；剛開始走時先拖著刀
        void TickWalk(float dt)
        {
            prowlTime = action == BerserkerCatAction.Prowl ? prowlTime + dt : 0f;
            if (action != BerserkerCatAction.Pace || stance != BerserkerCatStance.None)
            {
                walkIndex = 0;
                walkTimer = 0f;
                return;
            }
            if (movePose >= 0 || swinging) return;
            if (walkTimer == 0f)
            {
                walkTimer = UnityEngine.Random.Range(0.25f, 0.7f);
                return;
            }
            walkTimer -= dt;
            if (walkTimer > 0f || walkPoses.Length < 2) return;
            int last = walkIndex;
            walkIndex = (last + UnityEngine.Random.Range(1, walkPoses.Length)) % walkPoses.Length;
            walkTimer = walkIndex == WalkPoint ? walkPointTime : UnityEngine.Random.Range(walkBeat.x, walkBeat.y);
            BerserkerCatMovePose? via = null;
            if (walkIndex == WalkShoulder || last == WalkDrag && walkIndex == WalkLow) via = BerserkerCatMovePose.FlourishUp;
            else if (last == WalkShoulder || last == WalkDrag || walkIndex == WalkDrag) via = BerserkerCatMovePose.FlourishDown;
            Swing(null, walkChangeTime, via, 0.55f);
        }

        const int WalkDrag = 0, WalkShoulder = 1, WalkLow = 2, WalkPoint = 3;

        // 刀、上身、空手跟著步伐擺；站著不動時不擺
        void Gait(ref BerserkerCatPose t, float dt)
        {
            if (movePose >= 0 || action != BerserkerCatAction.Pace && action != BerserkerCatAction.Stalk && action != BerserkerCatAction.Prowl) return;
            float pace = new Vector2(rootVelocity.x, rootVelocity.z).magnitude, w = Mathf.Clamp01(pace);
            gaitPhase += pace / gaitStride * Mathf.PI * 2f * dt;
            float s = Mathf.Sin(gaitPhase) * w, late = Mathf.Sin(gaitPhase - 0.8f) * w;
            if (action == BerserkerCatAction.Prowl) late *= 0.4f; // 架式要看得出刀在哪
            t.bladeDirection = Quaternion.AngleAxis(late * gaitBlade, Vector3.up) * t.bladeDirection;
            t.grip += new Vector3(late * 0.05f, Mathf.Abs(s) * 0.03f, -late * 0.06f);
            t.bodyYaw += s * gaitTwist;
            t.bodyRoll += s * 2.5f;
            t.headYaw -= s * gaitTwist * 0.6f;
            t.leftHand.z -= s * gaitArm;
        }

        // 四足衝刺：收身與伸展兩個姿勢交替，前後腳錯開一點
        BerserkerCatPose DashPose(bool armed)
        {
            var pose = dashGatherPose;
            Blend(ref pose, dashReachPose, 0.5f - 0.5f * Mathf.Cos(dashPhase));
            float late = Mathf.Sin(dashPhase);
            pose.footOffsetL += new Vector3(0f, Mathf.Max(0f, late) * 0.16f, 0.12f * late);
            pose.footOffsetR += new Vector3(0f, Mathf.Max(0f, Mathf.Sin(dashPhase - 0.6f)) * 0.16f, -0.12f * late);
            pose.swordInHand = armed;
            if (!armed) pose.rightHand = new Vector3(-pose.leftHand.x, pose.leftHand.y, pose.leftHand.z - 0.25f * late); // 沒拿刀：兩隻前腳一前一後
            return pose;
        }

        static void KeepArms(ref BerserkerCatPose pose, in BerserkerCatPose from)
        {
            pose.swordInHand = from.swordInHand;
            pose.twoHanded = from.twoHanded;
            pose.grip = from.grip;
            pose.bladeDirection = from.bladeDirection;
            pose.edgeDirection = from.edgeDirection;
            pose.leftHand = from.leftHand;
            pose.rightHand = from.rightHand;
        }

        void SnapWeights()
        {
            twoHandWeight = current.twoHanded ? 1f : 0f;
            kneelWeight = current.kneelRight ? 1f : 0f;
            shakeWeight = current.headShake ? 1f : 0f;
            sleepWeight = action == BerserkerCatAction.Sleep ? 1f : 0f;
            tailDownWeight = fallen || action == BerserkerCatAction.Sleep || action == BerserkerCatAction.Stunned ? 1f : 0f;
            speed = default;
            bladeSpin = Vector3.zero;
            feet.Reset();
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || model == null) return;
            EnsureInitialized();
            time += dt;
            float ke = 1f - Mathf.Exp(-earSpeed * dt);
            TrackRoot(dt);
            TickWalk(dt);

            var target = TargetPose();
            Gait(ref target, dt);
            bool acting = action == BerserkerCatAction.Stunned || action == BerserkerCatAction.Hurt;
            swordVisible = swordHeldOverride ?? target.swordInHand;
            if (swinging && !acting) TickSwing(dt, target);
            else
            {
                Tense(ref target, dt);
                Follow(target, action == BerserkerCatAction.Dash || action == BerserkerCatAction.Sidestep ? Mathf.Max(rate, 24f) : rate, dt);
            }
            float k = 1f - Mathf.Exp(-rate * dt);
            twoHandWeight = Mathf.Lerp(twoHandWeight, target.twoHanded ? 1f : 0f, k);
            kneelWeight = Mathf.Lerp(kneelWeight, target.kneelRight ? 1f : 0f, k);
            shakeWeight = Mathf.Lerp(shakeWeight, target.headShake ? 1f : 0f, k);
            groomWeight = Mathf.Lerp(groomWeight, action == BerserkerCatAction.Groom && movePose < 0 ? 1f : 0f, k);
            sleepWeight = Mathf.Lerp(sleepWeight, action == BerserkerCatAction.Sleep ? 1f : 0f, k);
            wiggleWeight = Mathf.Lerp(wiggleWeight, hipWiggle ? 1f : 0f, k);
            bool down = action == BerserkerCatAction.Stunned;
            bristleWeight = Mathf.Lerp(bristleWeight, tailState == BerserkerCatTail.Bristle && !down ? 1f : 0f, k);
            tailDownWeight = Mathf.Lerp(tailDownWeight, down || fallen || action == BerserkerCatAction.Sleep ? 1f : 0f, k);
            earWeight = Mathf.Lerp(earWeight, earsFlat || action == BerserkerCatAction.Dash || action == BerserkerCatAction.Hurt ? 1f : 0f, ke);
            furWeight = Mathf.MoveTowards(furWeight, furBristled ? 1f : 0f, enrageSpeed * dt);
            rageEyeWeight = Mathf.MoveTowards(rageEyeWeight, pupilsSlit ? 1f : 0f, enrageSpeed * dt);

            Sway(dt);
            ApplyModel(dt);
            ApplyBody(dt);
            ApplyTail();
            ApplySword();
            ApplyArms();
            ApplyLegs(dt);
            ApplyExtras(dt);
            ApplyEyes(dt);
            ApplyBlade(dt);
            ApplyEnrage();
        }

        // ---------- 姿勢的彈簧 ----------

        // 根物件這一幀怎麼動（招式與走位直接搬 transform）：速度、轉速、離地與落地
        void TrackRoot(float dt)
        {
            Vector3 position = transform.position;
            float yaw = transform.eulerAngles.y;
            Vector3 moved = position - lastPosition;
            if (!tracked || moved.sqrMagnitude > 2.5f * 2.5f) // 第一幀或瞬移
            {
                tracked = true;
                rootVelocity = Vector3.zero;
                yawRate = 0f;
                feet.Reset();
            }
            else
            {
                float k = 1f - Mathf.Exp(-18f * dt);
                rootVelocity = Vector3.Lerp(rootVelocity, transform.InverseTransformDirection(moved / dt), k);
                yawRate = Mathf.Lerp(yawRate, Mathf.DeltaAngle(lastYaw, yaw) / dt, k);
            }
            lastPosition = position;
            lastYaw = yaw;

            bool above = position.y - floor > airHeight;
            if (above) fallSpeed = Mathf.Max(0f, -rootVelocity.y);
            else if (airborne) squashSpeed += Mathf.Min(landSquashMax, Mathf.Max(3f, fallSpeed) * landSquash) * 24f; // 落地：壓扁再彈回來
            airborne = above;
            if (hopTime < hopDuration)
            {
                hopTime += dt;
                if (hopTime >= hopDuration)
                {
                    squashSpeed += 0.05f * 24f;
                    if (action == BerserkerCatAction.Sidestep) action = BerserkerCatAction.None;
                }
            }
            if (action == BerserkerCatAction.Dash) dashPhase += new Vector2(rootVelocity.x, rootVelocity.z).magnitude / dashStride * Mathf.PI * 2f * dt;
            else dashPhase = 0f;
        }

        bool Hopping => hopTime < hopDuration;

        // 繃緊、咆哮時的快速顫抖（疊在彈簧之後，不然會被抹平）
        Vector3 Tremble => new Vector3(Mathf.Sin(time * trembleRate * 6.283f), Mathf.Sin(time * trembleRate * 8.6f + 1f), Mathf.Sin(time * trembleRate * 5.1f + 2f)) * (tremble * tremor);

        // 停在招式姿勢：沿原本的方向慢慢再繃緊一點、開始顫抖；其他時候是呼吸與重心左右換
        void Tense(ref BerserkerCatPose t, float dt)
        {
            holdTime += dt;
            tremor = 0f;
            if (movePose >= 0 && strainScale > 0f)
            {
                float held = 1f - Mathf.Exp(-holdTime / strainTime), more = 1f + strain * strainScale * held;
                t.grip = Vector3.LerpUnclamped(holdFrom.grip, t.grip, more);
                t.leftHand = Vector3.LerpUnclamped(holdFrom.leftHand, t.leftHand, more);
                t.rightHand = Vector3.LerpUnclamped(holdFrom.rightHand, t.rightHand, more);
                t.crouch = Mathf.LerpUnclamped(holdFrom.crouch, t.crouch, more);
                t.bodyPitch = Mathf.LerpUnclamped(holdFrom.bodyPitch, t.bodyPitch, more);
                t.bodyYaw = Mathf.LerpUnclamped(holdFrom.bodyYaw, t.bodyYaw, more);
                t.spine = Mathf.LerpUnclamped(holdFrom.spine, t.spine, more);
                t.hipsShift = Vector2.LerpUnclamped(holdFrom.hipsShift, t.hipsShift, more);
                tremor = movePose == (int)BerserkerCatMovePose.Roar ? roarTremor * held : held * held * strainScale;
            }
            bool stunned = action == BerserkerCatAction.Stunned;
            breathPhase += (stunned ? breathRateStunned : Mathf.Lerp(breathRate, breathRateEnraged, furWeight)) * Mathf.PI * 2f * dt;
            float depth = stunned ? 2f : action == BerserkerCatAction.Sleep ? 0f : 1f, breath = Mathf.Sin(breathPhase) * depth, after = Mathf.Sin(breathPhase - 0.7f) * depth * breathRise;
            t.spine -= breath * breathSpine;
            t.crouch -= breath * breathRise;
            t.leftHand.y += after;
            t.rightHand.y += after;
            if (movePose >= 0 || action != BerserkerCatAction.None) return;
            float side = Mathf.Sin(time * swayRate * Mathf.PI * 2f);
            t.hipsShift.x += side * swayShift;
            t.bodyRoll += side * 1.5f;
            t.headYaw += (Mathf.PerlinNoise(time * 0.35f, 3f) - 0.5f) * 14f;
        }

        // 往目標姿勢靠：身體、手、刀、頭各一組彈簧
        void Follow(in BerserkerCatPose t, float r, float dt)
        {
            var body = new BerserkerCatSpring(r, bodyDamping, dt);
            var hand = new BerserkerCatSpring(r * 1.05f, handDamping, dt);
            var steel = new BerserkerCatSpring(r * 0.95f, bladeDamping, dt);
            var skull = new BerserkerCatSpring(r * 1.2f, headDamping, dt);
            ref var c = ref current;
            ref var v = ref speed;
            hand.Step(ref c.grip, ref v.grip, t.grip);
            hand.Step(ref c.leftHand, ref v.leftHand, t.leftHand);
            hand.Step(ref c.rightHand, ref v.rightHand, t.rightHand);
            c.grip = Clear(c.grip, t.grip);
            c.leftHand = Clear(c.leftHand, t.leftHand);
            c.rightHand = Clear(c.rightHand, t.rightHand);
            Quaternion blade = BladeRotation(c);
            steel.Step(ref blade, ref bladeSpin, BladeRotation(t));
            c.bladeDirection = blade * Vector3.up;
            c.edgeDirection = blade * Vector3.forward;
            body.Step(ref c.crouch, ref v.crouch, t.crouch);
            body.Step(ref c.bodyPitch, ref v.bodyPitch, t.bodyPitch);
            body.Step(ref c.bodyYaw, ref v.bodyYaw, t.bodyYaw);
            body.Step(ref c.bodyRoll, ref v.bodyRoll, t.bodyRoll);
            body.Step(ref c.spine, ref v.spine, t.spine);
            body.Step(ref c.hipsShift, ref v.hipsShift, t.hipsShift);
            body.Step(ref c.footOffsetL, ref v.footOffsetL, t.footOffsetL);
            body.Step(ref c.footOffsetR, ref v.footOffsetR, t.footOffsetR);
            skull.Step(ref c.headPitch, ref v.headPitch, t.headPitch);
            skull.Step(ref c.headYaw, ref v.headYaw, t.headYaw);
            skull.Step(ref c.headRoll, ref v.headRoll, t.headRoll);
            skull.Step(ref c.mouthOpen, ref v.mouthOpen, t.mouthOpen);
        }

        // 手不從胸口穿過去：離身體中軸太近就往外推（目標本來就近時照目標的距離）
        Vector3 Clear(Vector3 hand, Vector3 target)
        {
            const float Back = -0.2f; // 中軸往後放一點，經過時一定從前面繞
            float height = 2.4f - current.crouch;
            if (hand.y > height || current.bodyPitch > 35f) return hand; // 舉過肩膀、趴低時不管
            var flat = new Vector2(hand.x, hand.z - Back);
            float need = Mathf.Min(bodyClearance, new Vector2(target.x, target.z - Back).magnitude), far = flat.magnitude;
            if (far >= need || far < 1e-3f) return hand;
            flat *= need / far;
            return new Vector3(flat.x, hand.y, flat.y + Back);
        }

        static Quaternion BladeRotation(in BerserkerCatPose p)
        {
            Vector3 dir = Safe(p.bladeDirection, Vector3.down), edge = Vector3.ProjectOnPlane(Safe(p.edgeDirection, Vector3.forward), dir);
            if (edge.sqrMagnitude < 1e-6f) edge = Vector3.ProjectOnPlane(Vector3.forward, dir);
            if (edge.sqrMagnitude < 1e-6f) edge = Vector3.right;
            return Quaternion.LookRotation(edge.normalized, dir);
        }

        // 身體跟著移動與腳步晃：往移動方向傾、抬腳時重心換到另一隻腳、踩下去往下沉、尾巴被甩
        void Sway(float dt)
        {
            bool dash = action == BerserkerCatAction.Dash;
            Vector2 tilt = dash ? Vector2.zero : new Vector2(Mathf.Clamp(rootVelocity.x * leanPerSpeed, -leanMax, leanMax), Mathf.Clamp(rootVelocity.z * leanPerSpeed, -leanMax, leanMax));
            new BerserkerCatSpring(10f, 0.7f, dt).Step(ref lean, ref leanSpeed, tilt);
            new BerserkerCatSpring(flinchRate, flinchDamping, dt).Step(ref jolt, ref joltSpeed, Vector2.zero);
            float support = feet.Left.stepping == feet.Right.stepping ? 0f : feet.Left.stepping ? 1f : -1f;
            new BerserkerCatSpring(13f, 0.8f, dt).Step(ref sway, ref swaySpeed, support);
            if (feet.Landed > 0.08f) dipSpeed += stepDip * Mathf.Min(1f, feet.Landed / feet.liftMax);
            new BerserkerCatSpring(18f, 0.55f, dt).Step(ref dip, ref dipSpeed, 0f);
            new BerserkerCatSpring(24f, 0.45f, dt).Step(ref squash, ref squashSpeed, 0f);

            float turn = yawRate + (spinDuration > 0f ? spinTotal / spinDuration : spinSpeed) + speed.bodyYaw * 0.5f;
            float drag = Mathf.Clamp(turn * tailDragTurn + rootVelocity.x * tailDragSide, -tailDragMax, tailDragMax);
            float follow = 1f - Mathf.Exp(-tailDragSpeed * dt);
            for (int i = 0; i < tailLag.Length; i++) tailLag[i] = Mathf.Lerp(tailLag[i], i == 0 ? drag : tailLag[i - 1], follow);
        }

        // 第二階段外觀：毛刺跟著炸毛的權重長出來（刀的外觀在 BerserkerCatBlade、眼睛在 ApplyEyes）
        void ApplyEnrage()
        {
            for (int i = 0; i < bristleFur.Length && i < bristleFurRest.Length; i++)
            {
                var g = bristleFur[i];
                if (g == null) continue;
                bool show = furWeight > 0.01f;
                if (g.activeSelf != show) g.SetActive(show);
                if (show) g.transform.localScale = bristleFurRest[i] * furWeight;
            }
        }

        // 揮刀：照時間掃過去，不經過彈簧；身體先走、手跟上、刀最後，掃完把速度留給彈簧
        void TickSwing(float dt, in BerserkerCatPose target)
        {
            swingTime += dt;
            tremor = 0f;
            float u = Mathf.Clamp01(swingTime / swingDuration);
            var before = current;
            var body = SwingAt(Mathf.Clamp01(u * 1.35f), target);
            var hands = SwingAt(u, target);
            var steel = SwingAt(Mathf.Clamp01((u - 0.08f) / 0.92f), target);
            KeepArms(ref body, hands);
            body.bladeDirection = steel.bladeDirection;
            body.edgeDirection = steel.edgeDirection;
            current = body;

            float carry = swingCarry / dt;
            speed = default;
            speed.grip = (current.grip - before.grip) * carry;
            speed.leftHand = (current.leftHand - before.leftHand) * carry;
            speed.rightHand = (current.rightHand - before.rightHand) * carry;
            speed.crouch = (current.crouch - before.crouch) * carry;
            speed.bodyPitch = (current.bodyPitch - before.bodyPitch) * carry;
            speed.bodyYaw = (current.bodyYaw - before.bodyYaw) * carry;
            speed.bodyRoll = (current.bodyRoll - before.bodyRoll) * carry;
            speed.spine = (current.spine - before.spine) * carry;
            speed.hipsShift = (current.hipsShift - before.hipsShift) * carry;
            bladeSpin = BerserkerCatSpring.Turn(BladeRotation(before), BladeRotation(current)) * carry;
            if (u < 1f) return;
            swinging = false;
            if (settlePose >= 0) movePose = settlePose;
            settlePose = -1;
        }

        // 揮到 u（0..1）時的姿勢；起手就快，收尾留一半速度
        BerserkerCatPose SwingAt(float u, in BerserkerCatPose target)
        {
            float e = Mathf.Lerp(u, 1f - (1f - u) * (1f - u), 0.6f);
            var c = swingFrom;
            if (swingVia < 0 || swingVia >= movePoses.Length) Blend(ref c, target, e);
            else if (e < swingViaShare) Blend(ref c, movePoses[swingVia], e / swingViaShare);
            else
            {
                c = movePoses[swingVia];
                Blend(ref c, target, (e - swingViaShare) / (1f - swingViaShare));
            }
            return c;
        }

        void ApplyBlade(float dt)
        {
            if (blade == null || blade.Length == 0) return;
            bool glinting = bladeGlintTimer > 0f;
            bladeGlintTimer = Mathf.Max(0f, bladeGlintTimer - dt);
            bool lit = glinting || bladeGlow;
            if (!lit && !bladeLit) return;
            bladeLit = lit;
            if (bladeBlock == null) bladeBlock = new MaterialPropertyBlock();
            float t = glinting ? Mathf.Sin(Mathf.Clamp01(bladeGlintTimer / bladeGlintTime) * Mathf.PI) : 0f; // 亮起再暗下
            Color c = Color.Lerp(bladeGlow ? bladeGlowColor : Color.black, bladeGlintColor, t);
            foreach (var r in blade)
            {
                if (r == null) continue;
                if (!lit)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                r.GetPropertyBlock(bladeBlock);
                bladeBlock.SetColor(EmissionId, c);
                r.SetPropertyBlock(bladeBlock);
            }
        }

        static void Blend(ref BerserkerCatPose c, in BerserkerCatPose t, float k)
        {
            c.grip = BerserkerCatPose.Around(c.grip, t.grip, k);
            c.bladeDirection = Vector3.Slerp(Safe(c.bladeDirection, Vector3.down), Safe(t.bladeDirection, Vector3.down), k);
            c.edgeDirection = Vector3.Slerp(Safe(c.edgeDirection, Vector3.forward), Safe(t.edgeDirection, Vector3.forward), k);
            c.crouch = Mathf.Lerp(c.crouch, t.crouch, k);
            c.bodyPitch = Mathf.Lerp(c.bodyPitch, t.bodyPitch, k);
            c.bodyYaw = Mathf.Lerp(c.bodyYaw, t.bodyYaw, k);
            c.headPitch = Mathf.Lerp(c.headPitch, t.headPitch, k);
            c.leftHand = BerserkerCatPose.Around(c.leftHand, t.leftHand, k);
            c.rightHand = BerserkerCatPose.Around(c.rightHand, t.rightHand, k);
            c.footOffsetL = Vector3.Lerp(c.footOffsetL, t.footOffsetL, k);
            c.footOffsetR = Vector3.Lerp(c.footOffsetR, t.footOffsetR, k);
            c.hipsShift = Vector2.Lerp(c.hipsShift, t.hipsShift, k);
            c.bodyRoll = Mathf.Lerp(c.bodyRoll, t.bodyRoll, k);
            c.spine = Mathf.Lerp(c.spine, t.spine, k);
            c.headYaw = Mathf.Lerp(c.headYaw, t.headYaw, k);
            c.headRoll = Mathf.Lerp(c.headRoll, t.headRoll, k);
            c.mouthOpen = Mathf.Lerp(c.mouthOpen, t.mouthOpen, k);
        }

        static Vector3 Safe(Vector3 v, Vector3 fallback) => v.sqrMagnitude > 1e-6f ? v.normalized : fallback;

        void ApplyModel(float dt)
        {
            if (fallen && dt > 0f)
            {
                // 先膝蓋一軟往下垮，再整個倒下去，著地彈一下
                fallTimer += dt;
                float u = Mathf.Clamp01((fallTimer - fallBuckleTime) / fallTime), after = fallTimer - fallBuckleTime - fallTime;
                fallWeight = u < 1f ? u * u * u : 1f - Mathf.Exp(-9f * after) * Mathf.Abs(Mathf.Sin(after * 14f)) * 0.07f;
            }
            if (spinDuration > 0f)
            {
                spinTime += dt;
                float s = Mathf.Clamp01(spinTime / spinDuration);
                spinAngle = spinTotal * Mathf.Lerp(s, 1f - (1f - s) * (1f - s), 0.5f);
                if (s >= 1f)
                {
                    spinDuration = 0f;
                    spinAngle = 0f; // 轉滿整圈，回到原本的朝向；收不住的部分交給彈簧
                    spinSpeed = Mathf.Sign(spinTotal) * spinCarry;
                }
            }
            else if (dt > 0f) new BerserkerCatSpring(spinSettle, 0.6f, dt).Step(ref spinAngle, ref spinSpeed, 0f);
            float hop = Hopping ? Mathf.Sin(Mathf.Clamp01(hopTime / hopDuration) * Mathf.PI) * hopHeight : 0f;
            if (action == BerserkerCatAction.Dash) hop = Mathf.Max(0f, Mathf.Sin(dashPhase)) * dashHop;
            model.localPosition = modelRest + Vector3.up * hop;
            model.localRotation = Quaternion.AngleAxis(fallAngle * fallWeight, fallAxis) * Quaternion.Euler(0f, spinAngle, 0f);
            // 落地、被打時壓扁；往上衝時拉長一點
            float flat = Mathf.Clamp(squash - (airborne ? Mathf.Clamp(rootVelocity.y * 0.004f, 0f, 0.06f) : 0f), -0.1f, 0.2f);
            float grow = Mathf.Lerp(1f, bristleScale, furWeight); // 第二階段全身炸毛，剪影放大（T43）
            model.localScale = new Vector3(1f + flat * 0.5f, 1f - flat, 1f + flat * 0.5f) * grow;
        }

        void ApplyBody(float dt)
        {
            if (hips == null) return;
            float wiggle = Mathf.Sin(time * wiggleRate * Mathf.PI * 2f) * wiggleWeight;
            float bob = Mathf.Sin(time * sleepBreathRate * Mathf.PI * 2f) * sleepBreath * sleepWeight - dip * 0.05f - legDrop; // 睡覺的呼吸（T45）、腳步的起伏
            float roll = wiggle * wiggleRoll + sway * stepRoll + Tremble.x * 45f;
            hips.localPosition = hipsRest + new Vector3(current.hipsShift.x + sway * stepSway + jolt.x * flinchPush, bob - current.crouch, current.hipsShift.y + jolt.y * flinchPush);
            hips.localRotation = Quaternion.Euler(current.bodyPitch + lean.y + jolt.y * flinchAngle * 0.4f, current.bodyYaw * hipYawShare + wiggle * wiggleYaw,
                                                  roll - current.bodyRoll - lean.x - jolt.x * flinchAngle * 0.4f);
            if (chest != null) chest.localRotation = Quaternion.Euler(current.spine + jolt.y * flinchAngle * 0.6f, current.bodyYaw * (1f - hipYawShare), -roll * 0.5f - jolt.x * flinchAngle * 0.6f) * chestRest;
            if (head != null)
            {
                float shake = Mathf.Sin(time * headShakeRate * Mathf.PI * 2f) * headShakeAngle * shakeWeight;
                float groomTilt = groomWeight * 12f;
                float lead = Mathf.Clamp(yawRate * 0.06f, -20f, 20f); // 轉身時頭先轉過去
                head.localRotation = Quaternion.Euler(current.headPitch - (current.bodyPitch + current.spine + lean.y) * headCompensation - jolt.y * flinchAngle * 0.5f,
                                                      shake - current.bodyYaw * 0.5f + current.headYaw + lead,
                                                      groomTilt + (current.bodyRoll + lean.x) * headCompensation - current.headRoll) * headRest;
            }
            // 耳朵轉動（T45）：一隻耳朵往外轉再回來，抖兩下
            float twitch = 0f;
            if (earTwitchTimer > 0f)
            {
                earTwitchTimer = Mathf.Max(0f, earTwitchTimer - Time.deltaTime);
                float u = 1f - earTwitchTimer / earTwitchTime;
                twitch = Mathf.Sin(u * Mathf.PI * 4f) * (1f - u) * earTwitchAngle;
            }
            float twitchL = earTwitchLeft ? twitch : 0f, twitchR = earTwitchLeft ? 0f : twitch;
            if (earL != null) earL.localRotation = earLRest * Quaternion.Euler(-earWeight * earFlatPitch, -twitchL, earWeight * earFlatRoll);
            if (earR != null) earR.localRotation = earRRest * Quaternion.Euler(-earWeight * earFlatPitch, twitchR, -earWeight * earFlatRoll);
            // 張嘴（T45）
            mouthWeight = Mathf.Clamp01(Mathf.Max(current.mouthOpen, earWeight * hissMouth));
            if (jaw != null) jaw.localRotation = jawRest * Quaternion.Euler(jawOpenAngle * mouthWeight, 0f, 0f);
        }

        void ApplyTail()
        {
            float low = 1f - bristleWeight;
            for (int i = 0; i < tail.Length; i++)
            {
                if (tail[i] == null) continue;
                bool root = i == 0;
                float lowPitch = root ? tailLowPitch : tailLowCurl;
                float bristlePitch = root ? tailBristlePitch : tailBristleCurl;
                float downPitch = root ? tailDownPitch : tailDownCurl;
                float pitch = Mathf.Lerp(lowPitch * low + bristlePitch * bristleWeight, downPitch, tailDownWeight);
                float sway = Mathf.Sin(time * tailSwayRate * Mathf.PI * 2f - i * 0.45f) * tailSwayAngle * low * (1f - tailDownWeight)
                             + Mathf.Sin(time * tailTrembleRate * Mathf.PI * 2f + i) * tailTremble * bristleWeight;
                // 每節往 −Z 延伸：繞 X 轉正角度 = 往上翹
                float side = (root ? tailBristleLean : tailBristleLeanCurl) * bristleWeight * (1f - tailDownWeight);
                float drag = tailLag[Mathf.Min(i, tailLag.Length - 1)] * (root ? 0.5f : 0.28f);
                if (root) pitch -= (current.bodyPitch - 20f) * tailDownWeight; // 垂地的角度以跪地的前傾為準
                if (root) pitch += (Mathf.Clamp(rootVelocity.z * tailStream, -10f, 45f) - Mathf.Clamp(rootVelocity.y * 3f, -40f, 40f) - (current.bodyPitch + lean.y) * (action == BerserkerCatAction.Dash ? 0.95f : 0.35f)) * low * (1f - tailDownWeight);
                Quaternion bend = Quaternion.Euler(pitch, (root ? sway : sway * 0.3f) + drag, 0f);
                tail[i].localRotation = root ? Quaternion.AngleAxis(side, Vector3.forward) * bend : bend * Quaternion.AngleAxis(side, Vector3.up);
            }
            float puffWeight = Mathf.Max(bristleWeight, furWeight); // 第二階段全身炸毛時尾巴一直蓬著，角度照舊看招式
            if (tailSkin != null && tailSkin.sharedMesh != null && tailSkin.sharedMesh.blendShapeCount > 0)
                tailSkin.SetBlendShapeWeight(0, puffWeight * 100f);
        }

        void ApplySword()
        {
            if (sword == null) return;
            if (swordModel != null && swordModel.activeSelf != swordVisible) swordModel.SetActive(swordVisible);
            sword.localPosition = current.grip + Tremble;
            sword.localRotation = BladeRotation(current);
            if (fallWeight <= 0f) return;
            // 倒下：刀跟著手掉到身旁，平躺在地上，不會直直指著天
            Vector3 aside = Vector3.ProjectOnPlane(sword.position - chest.position, Vector3.up);
            aside = aside.sqrMagnitude > 1e-4f ? aside.normalized : transform.right;
            Vector3 rest = chest.position + aside * swordDrop.x;
            rest.y = transform.position.y + swordDrop.y;
            float t = Mathf.SmoothStep(0f, 1f, fallWeight);
            sword.SetPositionAndRotation(Vector3.Lerp(sword.position, rest, t),
                                         Quaternion.Slerp(sword.rotation, Quaternion.LookRotation(Vector3.Cross(Vector3.up, aside), aside), t));
        }

        void ApplyArms()
        {
            Vector3 freeLeft = model.TransformPoint(current.leftHand + Tremble + Vector3.up * (Mathf.Sin(time * groomLickRate * Mathf.PI * 2f) * groomLick * groomWeight));
            Vector3 right, left;
            if (swordVisible && sword != null)
            {
                right = sword.position;
                left = Vector3.Lerp(freeLeft, sword.TransformPoint(0f, -secondHandOffset, 0f), twoHandWeight);
            }
            else
            {
                right = model.TransformPoint(current.rightHand + Tremble);
                left = freeLeft;
            }
            SolveLimb(armR, right, ElbowPole(right, 1f));
            SolveLimb(armL, left, ElbowPole(left, -1f));
            PoseHand(armR, pawR, fistR, swordVisible && sword != null, 1f);
            PoseHand(armL, pawL, fistL, swordVisible && sword != null && twoHandWeight > 0.5f, -1f);
        }

        // 手肘平常往外、往後、往下彎；手伸到身體另一側時改往外、往前，前臂才不會從胸口穿過去
        Vector3 ElbowPole(Vector3 hand, float side)
        {
            Vector3 local = chest.InverseTransformPoint(hand);
            float cross = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(elbowCross.x, elbowCross.y, local.x * side));
            cross *= 1f - Mathf.InverseLerp(0.4f, 0.8f, local.y); // 雙手舉過頭時手肘照樣往兩旁張開，不擋臉
            return model.TransformDirection(Vector3.Lerp(new Vector3(side, -0.6f, -1f), new Vector3(side * 0.8f, -0.9f, 1.2f), cross));
        }

        // 手腕的方向：握刀時拳頭套在刀柄上、手背順著前臂；空手時爪子順著前臂、手背朝上，靠近地面就平貼地上
        void PoseHand(Limb limb, Transform paw, Transform fist, bool gripping, float side)
        {
            if (limb == null || limb.end == null || limb.lower == null) return;
            if (paw != null && paw.gameObject.activeSelf == gripping) paw.gameObject.SetActive(!gripping);
            if (fist != null && fist.gameObject.activeSelf != gripping) fist.gameObject.SetActive(gripping);
            Vector3 along = (limb.end.position - limb.lower.position).normalized;
            if (gripping)
            {
                Vector3 knuckles = Vector3.ProjectOnPlane(along, sword.up) + sword.forward * 0.25f; // 前臂跟刀柄平行時改朝刃口，不會亂翻
                limb.end.rotation = Quaternion.LookRotation(knuckles.normalized, sword.up);
                return;
            }
            float ground = Mathf.InverseLerp(pawGround.y, pawGround.x, model.InverseTransformPoint(limb.end.position).y);
            Vector3 fingers = Vector3.Slerp(along, model.TransformDirection(new Vector3(0.1f * side, -0.1f, 1f)).normalized, Mathf.SmoothStep(0f, 1f, ground));
            Vector3 back = Vector3.ProjectOnPlane(model.TransformDirection(new Vector3(0.25f * side * (1f - ground), 0.9f, 0.35f)), fingers);
            if (back.sqrMagnitude < 1e-6f) back = model.forward;
            limb.end.rotation = Quaternion.LookRotation(back.normalized, -fingers);
        }

        // 肩甲、腰布、鈴鐺：跟著這一幀的姿勢算；dt 是 0 時直接到位（編輯模式擺姿勢用）
        void ApplyExtras(float dt)
        {
            if (pauldron != null && chest != null && armL.lower != null)
            {
                Vector3 arm = chest.InverseTransformDirection(armL.lower.position - armL.upper.position);
                pauldron.localRotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.down, arm), pauldronFollow);
            }
            if (hips != null)
            {
                float k = dt > 0f ? 1f - Mathf.Exp(-clothSpeed * dt) : 1f;
                float hang = Forward(Vector3.down - transform.TransformDirection(rootVelocity) * clothDrag);
                float thighL = Forward(legL.lower.position - legL.upper.position), thighR = Forward(legR.lower.position - legR.upper.position);
                clothFrontAngle = Mathf.Lerp(clothFrontAngle, Mathf.Clamp(Mathf.Max(hang, thighL, thighR), 0f, 120f), k);
                clothBackAngle = Mathf.Lerp(clothBackAngle, Mathf.Clamp(Mathf.Min(hang, thighL, thighR), -120f, 0f), k);
                if (clothFront != null) clothFront.localRotation = Quaternion.Euler(-clothFrontAngle, 0f, 0f);
                if (clothBack != null) clothBack.localRotation = Quaternion.Euler(-clothBackAngle, 0f, 0f);
            }
            if (bell != null && sword != null)
            {
                Vector3 tail = -sword.up;
                Vector3 want = Vector3.RotateTowards(tail, Vector3.down, bellLimit * Mathf.Deg2Rad, 0f);
                bellHang = dt > 0f && bellHang.sqrMagnitude > 0.5f ? Vector3.Slerp(bellHang, want, 1f - Mathf.Exp(-bellSpeed * dt)).normalized : want;
                bell.rotation = Quaternion.FromToRotation(tail, bellHang) * sword.rotation;
            }
        }

        // 世界方向在骨盆座標裡往前抬幾度（0 = 順著身體往下）
        float Forward(Vector3 direction)
        {
            Vector3 d = hips.InverseTransformDirection(direction);
            return Mathf.Atan2(d.z, -d.y) * Mathf.Rad2Deg;
        }

        void ApplyLegs(float dt)
        {
            var footL = new Vector3(-footSpread - current.footOffsetL.x, footHeight + current.footOffsetL.y, current.footOffsetL.z);
            var footR = new Vector3(footSpread + current.footOffsetR.x, footHeight + current.footOffsetR.y, current.footOffsetR.z);
            footR = Vector3.Lerp(footR, new Vector3(footSpread, kneelFoot.y, kneelFoot.x), kneelWeight);
            float yawL = -toeOut, yawR = toeOut;
            if (dt > 0f)
            {
                bool planted = !airborne && !Hopping && action != BerserkerCatAction.Dash && spinDuration <= 0f && !fallen && !hidden;
                float yaw = transform.eulerAngles.y, grow = model.localScale.x, spin = spinAngle;
                Vector3 worldL = transform.TransformPoint(footL * grow), worldR = transform.TransformPoint(footR * grow);
                feet.Tick(dt, worldL, worldR, yaw, transform.TransformDirection(rootVelocity), planted, current.footOffsetL.y > 0.06f, current.footOffsetR.y > 0.06f,
                          swinging ? swingDuration * 0.7f : 1f);
                if (planted)
                {
                    footL = Ground(feet.Left, footL.y);
                    footR = Ground(feet.Right, footR.y);
                    yawL += Mathf.DeltaAngle(yaw + spin, feet.Left.yaw);
                    yawR += Mathf.DeltaAngle(yaw + spin, feet.Right.yaw);
                }
                legDrop = Mathf.Lerp(legDrop, planted ? Mathf.Clamp(Mathf.Max(Short(legL, footL), Short(legR, footR)), 0f, 0.35f) : 0f, 1f - Mathf.Exp(-20f * dt));
            }
            // 膝蓋往前、稍微往外彎
            PoseLeg(legL, footL, new Vector3(-0.25f, 0f, 1f), yawL);
            PoseLeg(legR, footR, new Vector3(0.25f, -kneelWeight * 0.6f, 1f), yawR);
        }

        // 踩在地上的腳換回模型座標；高度照姿勢加上抬腳
        Vector3 Ground(in BerserkerCatFeet.Foot foot, float height)
        {
            Vector3 p = model.InverseTransformPoint(new Vector3(foot.position.x, transform.position.y, foot.position.z));
            p.y = height + foot.raised;
            return p;
        }

        // 腳踩得太遠、腿伸直也搆不到時，骨盆要再低多少（m）
        float Short(Limb leg, Vector3 foot)
        {
            Vector3 joint = model.InverseTransformPoint(leg.upper.position);
            float length = (Vector3.Distance(leg.upper.position, leg.lower.position) + Vector3.Distance(leg.lower.position, leg.end.position)) / model.lossyScale.y * 0.985f;
            float flat = new Vector2(foot.x - joint.x, foot.z - joint.z).magnitude;
            return joint.y + legDrop - foot.y - Mathf.Sqrt(Mathf.Max(0.04f, length * length - flat * flat));
        }

        // 腳掌貼地；腳在身後時腳跟抬起來、腳趾留在地上
        void PoseLeg(Limb leg, Vector3 foot, Vector3 knee, float yaw)
        {
            float pitch = Mathf.Clamp(-foot.z * toePitchPerMeter, 0f, toePitchMax);
            foot.y += Mathf.Sin(pitch * Mathf.Deg2Rad) * toeLength;
            SolveLimb(leg, model.TransformPoint(foot), model.TransformDirection(knee));
            if (leg != null && leg.end != null) leg.end.rotation = model.rotation * Quaternion.Euler(pitch, yaw, 0f);
        }

        void ApplyEyes(float dt)
        {
            if (eyes == null || eyes.Length == 0) return;
            blinkTimer -= dt;
            if (blinkTimer < -blinkTime) blinkTimer = UnityEngine.Random.Range(blinkInterval.x, blinkInterval.y);
            bool closed = fallWeight > 0.6f || sleepWeight > 0.5f || groomWeight > 0.5f || movePose == (int)BerserkerCatMovePose.IntroYawn || (blinkTimer < 0f && !pupilsSlit);
            foreach (var lid in eyelids)
            {
                if (lid != null && lid.activeSelf != (closed && eyeFlashTimer <= 0f)) lid.SetActive(closed && eyeFlashTimer <= 0f);
            }
            eyeFlashTimer = Mathf.Max(0f, eyeFlashTimer - dt);
            float t = eyeFlashTimer / eyeFlashTime; // 一開始最亮，慢慢退回去
            float rage = closed ? 0f : rageEyeWeight;
            bool tint = t > 0f || rage > 0f;
            if (eyeLight != null)
            {
                eyeLight.enabled = rage > 0.01f && !hidden;
                eyeLight.intensity = rageEyeLight * rage * Mathf.Lerp(1f, rageEyeLightFlash, t);
            }
            if (!tint && !eyesTinted) return;
            eyesTinted = tint;
            Color rest = Color.Lerp(eyeColor, rageEyeColor, rage);
            Color flash = Color.Lerp(eyeFlashColor, rageEyeFlashColor, rage);
            Color c = Color.Lerp(rest, flash, t);
            float scale = Mathf.Lerp(1f, rageEyeFlashScale, t * rage);
            foreach (var r in eyes)
            {
                if (r == null) continue;
                r.transform.localScale = Vector3.one * scale;
                if (!tint)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }
                r.GetPropertyBlock(eyeBlock);
                eyeBlock.SetColor(EmissionId, c);
                eyeBlock.SetColor(BaseColorId, Color.Lerp(eyeColor, new Color(1f, 0.15f, 0.1f, 1f), Mathf.Max(rage, t > 0f ? 1f : 0f)));
                r.SetPropertyBlock(eyeBlock);
            }
        }

        // 兩段式 IK：upper 在原處，把 lower 與 end 帶到 target；pole 是關節往哪邊彎
        static void SolveLimb(Limb limb, Vector3 target, Vector3 pole)
        {
            if (limb == null || limb.upper == null || limb.lower == null || limb.end == null) return;
            Vector3 a = limb.upper.position;
            float la = Vector3.Distance(a, limb.lower.position);
            float lb = Vector3.Distance(limb.lower.position, limb.end.position);
            if (la < 1e-4f || lb < 1e-4f) return;
            Vector3 toTarget = target - a;
            Vector3 dir = toTarget.sqrMagnitude > 1e-8f ? toTarget.normalized : -limb.upper.up;
            float d = Mathf.Clamp(toTarget.magnitude, Mathf.Abs(la - lb) + 1e-3f, la + lb - 1e-3f);
            Vector3 bend = Vector3.ProjectOnPlane(pole, dir);
            if (bend.sqrMagnitude < 1e-6f) bend = Vector3.ProjectOnPlane(limb.upper.forward, dir);
            bend.Normalize();
            float cosA = Mathf.Clamp((la * la + d * d - lb * lb) / (2f * la * d), -1f, 1f);
            float sinA = Mathf.Sqrt(1f - cosA * cosA);
            Vector3 joint = a + dir * (cosA * la) + bend * (sinA * la);
            limb.upper.rotation = LimbRotation(joint - a, bend);
            limb.lower.rotation = LimbRotation(a + dir * d - joint, bend);
        }

        static Quaternion LimbRotation(Vector3 along, Vector3 bend)
        {
            Vector3 down = along.normalized;
            Vector3 forward = Vector3.ProjectOnPlane(bend, down);
            if (forward.sqrMagnitude < 1e-6f) forward = Vector3.Cross(down, Vector3.right);
            return Quaternion.LookRotation(forward.normalized, -down);
        }
    }
}
