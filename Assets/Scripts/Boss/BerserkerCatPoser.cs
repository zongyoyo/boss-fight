using System;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓佔位模型（膠囊拼的，還沒有骨架與動畫）的程序化姿勢（T36，`docs/boss-berserker-cat.md`「外型」「架式系統」）：
    /// 7 種架式（BerserkerCatStance）各有一組姿勢（BerserkerCatPose：刀的握點與刀身方向、身體下蹲與前傾、空手的位置、雙腳），
    /// 切換時在 LateUpdate 平滑過去；動作（BerserkerCatAction：踱步、理毛、暈眩跪地；T45 登場的睡覺）與肢體提示（尾巴低垂慢擺／豎直炸毛、飛機耳、紅眼閃、搖臀）疊在上面。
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
        [Tooltip("尾巴每節的毛（炸毛時變粗）；用一條蒙皮網格（tailSkin）時留空")]
        public Transform[] tailFur = new Transform[0];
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
        [Tooltip("嘴巴裡面（張嘴時才看得到，跟著張開的比例放大）")]
        public Transform mouthInside;

        [Header("架式（依 BerserkerCatStance 的順序：無、左上、右後、上、丟出、落地、回整）")]
        public BerserkerCatPose[] stancePoses =
        {
            // 無：刀垂右側，刀尖拖在右前方地上
            BerserkerCatPose.Sword(new Vector3(0.8f, 1f, 0.4f), new Vector3(0.15f, -0.37f, 0.92f), Vector3.down, 0f, 4f),
            // 左上：右手把刀扛到左肩上方，刀身沿肩膀往後上
            BerserkerCatPose.Sword(new Vector3(-0.3f, 2.25f, 0.45f), new Vector3(-0.5f, 0.6f, -0.62f), Vector3.up, 0.05f, 0f, -18f,
                                   leftHand: new Vector3(-0.6f, 1.35f, 0.3f)),
            // 右後：刀拉到右後方，刀尖朝後下、往右外側伸出（正面也看得到刀身）；上身往右扭
            BerserkerCatPose.Sword(new Vector3(1f, 1.2f, -0.3f), new Vector3(0.62f, -0.22f, -0.75f), Vector3.down, 0.15f, 8f, 20f,
                                   leftHand: new Vector3(-0.45f, 1.55f, 0.65f), footL: 0.3f, footR: -0.25f),
            // 上：雙手把刀舉在面前，刀尖朝上
            BerserkerCatPose.Sword(new Vector3(0f, 1.85f, 0.75f), new Vector3(0f, 1f, 0.15f), Vector3.forward, 0.05f, 0f, twoHanded: true),
            // 丟出：空手，前傾半四足（手上沒有刀）
            BerserkerCatPose.Empty(new Vector3(-0.45f, 0.22f, 1.15f), new Vector3(0.45f, 0.22f, 1.15f), 0.45f, 40f, -30f),
            // 落地：蹲低，雙手握刀砍進面前的地面
            BerserkerCatPose.Sword(new Vector3(0f, 1f, 1.1f), new Vector3(0f, -0.6f, 0.8f), Vector3.down, 0.55f, 28f, twoHanded: true,
                                   headPitch: -12f, footL: 0.35f, footR: -0.35f),
            // 回整：半蹲、拄著斜插在右邊地上的刀起身，甩頭
            BerserkerCatPose.Sword(new Vector3(0.85f, 1.6f, 0.35f), new Vector3(0.35f, -0.75f, 0.55f), Vector3.right, 0.35f, 10f,
                                   headShake: true),
        };

        [Header("動作的姿勢")]
        [Tooltip("理毛：坐下，左爪舉到嘴邊，右手扶著插在右邊的刀")]
        public BerserkerCatPose groomPose = BerserkerCatPose.Sword(new Vector3(0.65f, 2f, 0.6f), new Vector3(0.04f, -1f, 0.08f), Vector3.forward,
                                                                    0.75f, -8f, headPitch: 28f, leftHand: new Vector3(-0.05f, 1.72f, 0.72f),
                                                                    footL: 0.5f, footR: 0.5f);
        [Tooltip("暈眩：右膝跪地，刀插在右前方撐著，頭垂下")]
        public BerserkerCatPose stunPose = BerserkerCatPose.Sword(new Vector3(0.6f, 1.85f, 0.8f), new Vector3(0.04f, -1f, 0.12f), Vector3.forward,
                                                                   0.65f, 18f, headPitch: 30f, leftHand: new Vector3(-0.4f, 0.8f, 0.5f),
                                                                   footL: 0.45f, kneelRight: true);

        [Header("招式姿勢（T39；T40 取刀技、T41 空手招，依 BerserkerCatMovePose 的順序）")]
        public BerserkerCatPose[] movePoses =
        {
            // 斜砍抬手：刀舉到左上方，刀尖朝左上後、刃口朝右下前；上身往左扭
            BerserkerCatPose.Sword(new Vector3(-0.35f, 2.4f, 0.5f), new Vector3(-0.35f, 0.9f, -0.25f), new Vector3(0.6f, -0.6f, 0.5f), 0.05f, -4f, -25f),
            // 斜砍揮完：刀從左上砍到右前下方，左腳往前踏
            BerserkerCatPose.Sword(new Vector3(0.85f, 1.05f, 0.45f), new Vector3(0.6f, -0.5f, 0.6f), new Vector3(0.3f, -0.8f, -0.4f), 0.2f, 14f, 22f,
                                   leftHand: new Vector3(-0.5f, 1.4f, 0.55f), footL: 0.35f, footR: -0.2f),
            // 反手斬翻腕：刀在右前下方、刃口翻成朝左上
            BerserkerCatPose.Sword(new Vector3(0.95f, 1.05f, 0.1f), new Vector3(0.6f, -0.55f, 0.4f), new Vector3(-0.5f, 0.7f, 0.3f), 0.15f, 8f, 25f,
                                   leftHand: new Vector3(-0.45f, 1.5f, 0.6f), footL: 0.25f, footR: -0.25f),
            // 反手斬撩完：刀撩到左上方，接著回到左上架式
            BerserkerCatPose.Sword(new Vector3(-0.35f, 2.1f, 0.55f), new Vector3(-0.6f, 0.7f, 0.2f), new Vector3(-0.2f, 0.4f, 0.9f), 0.05f, 0f, -20f,
                                   leftHand: new Vector3(-0.6f, 1.35f, 0.35f), footL: 0.2f, footR: 0.1f),
            // 上斬蓄力：重踏，刀尖拖在右後方地上，上身往右扭、壓低
            BerserkerCatPose.Sword(new Vector3(0.9f, 0.95f, -0.45f), new Vector3(0.35f, -0.55f, -0.75f), Vector3.down, 0.32f, 16f, 30f,
                                   leftHand: new Vector3(-0.45f, 1.3f, 0.6f), footL: 0.45f, footR: -0.3f),
            // 上斬經過：刀從身後貼地掃到正前方下方（雙手）
            BerserkerCatPose.Sword(new Vector3(0.2f, 1.1f, 0.85f), new Vector3(0.1f, -0.5f, 0.85f), Vector3.forward, 0.25f, 18f, 5f, twoHanded: true,
                                   footL: 0.45f, footR: -0.3f),
            // 上斬揮完：刀高舉在面前上方，身體挺直
            BerserkerCatPose.Sword(new Vector3(0.05f, 2.25f, 0.8f), new Vector3(0f, 0.95f, 0.3f), new Vector3(0f, 0.3f, -1f), 0f, -6f, 0f, twoHanded: true,
                                   headPitch: -10f, footL: 0.3f, footR: -0.2f),
            // 水平斬後伸：刀往右後方更後面伸、刀尖拖地，上身大幅往右扭
            BerserkerCatPose.Sword(new Vector3(0.8f, 1.1f, -0.7f), new Vector3(0.3f, -0.25f, -0.92f), Vector3.left, 0.28f, 10f, 45f,
                                   leftHand: new Vector3(-0.4f, 1.4f, 0.55f), footL: 0.4f, footR: -0.35f),
            // 水平斬出手：刀水平伸在右邊，跟著身體轉一整圈
            BerserkerCatPose.Sword(new Vector3(0.95f, 1.25f, 0.2f), new Vector3(0.97f, -0.12f, 0.12f), Vector3.forward, 0.25f, 6f, -10f,
                                   leftHand: new Vector3(-0.6f, 1.35f, 0.2f), footL: 0.2f, footR: -0.2f),
            // 踉蹌：轉完收不住，刀尖拖地、甩頭
            BerserkerCatPose.Sword(new Vector3(0.75f, 1f, 0.45f), new Vector3(0.25f, -0.4f, 0.88f), Vector3.down, 0.22f, 18f, -12f,
                                   footL: -0.2f, footR: 0.3f, headShake: true),
            // 擲刃後仰（T40）：刀舉到右肩後上方、刀尖朝後上，上身後仰往右扭，左手往前指
            BerserkerCatPose.Sword(new Vector3(0.7f, 2.35f, -0.35f), new Vector3(0.25f, 0.45f, -0.86f), Vector3.up, 0.12f, -12f, 30f,
                                   leftHand: new Vector3(-0.45f, 1.75f, 0.85f), footL: 0.35f, footR: -0.3f),
            // 擲刃出手：右手往前甩出（空手），身體前傾
            BerserkerCatPose.Empty(new Vector3(-0.55f, 1.25f, 0.35f), new Vector3(0.45f, 1.75f, 1.2f), 0.12f, 18f, -6f),
            // 跳斬空中：雙手把刀舉到頭後方、刀尖朝後上，雙腿收起
            BerserkerCatPose.Sword(new Vector3(0f, 2.6f, 0.1f), new Vector3(0f, 0.55f, -0.83f), Vector3.up, 0.25f, -8f, 0f, twoHanded: true,
                                   headPitch: 12f, footL: 0.3f, footR: 0.3f),
            // 跳斬劈下：跟落地架式一樣，蹲低、雙手握刀砍進面前的地面
            BerserkerCatPose.Sword(new Vector3(0f, 1f, 1.1f), new Vector3(0f, -0.6f, 0.8f), Vector3.down, 0.55f, 28f, twoHanded: true,
                                   headPitch: -12f, footL: 0.35f, footR: -0.35f),
            // 拔刃斬握柄：蹲低，雙手握住插在面前地上的刀（握點高度 = 場上的刀插地時的握點高度）
            BerserkerCatPose.Sword(new Vector3(0f, 1.2f, 1f), new Vector3(0f, -1f, 0.08f), Vector3.forward, 0.45f, 28f, twoHanded: true,
                                   headPitch: -8f, footL: 0.3f, footR: -0.3f),
            // 瞬刃劍氣握柄：右手握住插在右前方地上的刀，上身往右扭、瞄準
            BerserkerCatPose.Sword(new Vector3(0.55f, 1.2f, 0.85f), new Vector3(0f, -1f, 0.08f), Vector3.forward, 0.4f, 22f, 20f,
                                   headPitch: -6f, leftHand: new Vector3(-0.5f, 1.3f, 0.6f), footL: 0.3f, footR: -0.3f),
            // 瞬刃劍氣揮完：刀從右往左橫揮到左前方，刀身水平
            BerserkerCatPose.Sword(new Vector3(-0.7f, 1.45f, 0.6f), new Vector3(-0.92f, 0.05f, 0.38f), Vector3.forward, 0.2f, 10f, -30f,
                                   leftHand: new Vector3(-0.3f, 1.3f, 0.2f), footL: 0.35f, footR: -0.2f),
            // 貓爪連擊左爪蓄力（T41，空手）：左爪舉到左上後方，上身往左扭、前傾
            BerserkerCatPose.Empty(new Vector3(-0.75f, 2f, 0.25f), new Vector3(0.45f, 0.9f, 0.75f), 0.3f, 25f, -20f, yaw: -20f, footL: -0.1f, footR: 0.1f),
            // 左爪揮完：左爪抓到右前下方，左腳往前踏
            BerserkerCatPose.Empty(new Vector3(0.35f, 0.55f, 1.5f), new Vector3(0.55f, 1.1f, 0.35f), 0.35f, 35f, -25f, yaw: 22f, footL: 0.3f, footR: -0.2f),
            // 右爪蓄力：右爪舉到右上後方，上身往右扭
            BerserkerCatPose.Empty(new Vector3(-0.4f, 0.85f, 0.85f), new Vector3(0.75f, 2f, 0.25f), 0.3f, 25f, -20f, yaw: 20f, footL: 0.2f, footR: -0.1f),
            // 右爪揮完：右爪抓到左前下方，右腳往前踏
            BerserkerCatPose.Empty(new Vector3(-0.55f, 1.1f, 0.4f), new Vector3(-0.35f, 0.55f, 1.5f), 0.35f, 35f, -25f, yaw: -22f, footL: -0.2f, footR: 0.3f),
            // 撲抓前壓低：雙爪貼地、身體壓低前傾
            BerserkerCatPose.Empty(new Vector3(-0.4f, 0.3f, 0.95f), new Vector3(0.4f, 0.3f, 0.95f), 0.65f, 45f, -35f, footL: -0.2f, footR: -0.2f),
            // 撲抓：雙爪往前撲出去、身體拉長
            BerserkerCatPose.Empty(new Vector3(-0.35f, 0.85f, 1.9f), new Vector3(0.35f, 0.85f, 1.9f), 0.25f, 55f, -40f, footL: -0.45f, footR: -0.35f),
            // 飛撲壓制伏低：整個身體壓到地上、雙爪撐在前面（搖臀疊在上面）
            BerserkerCatPose.Empty(new Vector3(-0.45f, 0.15f, 1.25f), new Vector3(0.45f, 0.15f, 1.25f), 0.8f, 45f, -35f, footL: -0.25f, footR: -0.25f),
            // 飛撲：身體拉長、雙爪往前伸、腿往後蹬
            BerserkerCatPose.Empty(new Vector3(-0.3f, 1f, 2f), new Vector3(0.3f, 1f, 2f), 0.2f, 70f, -60f, footL: -0.6f, footR: -0.6f),
            // 壓制連抓（左）：壓低，左爪抓到前方地上、右爪舉起
            BerserkerCatPose.Empty(new Vector3(-0.15f, 0.15f, 1.35f), new Vector3(0.45f, 1.25f, 0.9f), 0.7f, 55f, -40f, yaw: 12f, footL: -0.3f, footR: -0.3f),
            // 壓制連抓（右）：右爪抓到前方地上、左爪舉起
            BerserkerCatPose.Empty(new Vector3(-0.45f, 1.25f, 0.9f), new Vector3(0.15f, 0.15f, 1.35f), 0.7f, 55f, -40f, yaw: -12f, footL: -0.3f, footR: -0.3f),
            // 踢開：上身往後仰、雙爪收在胸前，右腳往前踢
            BerserkerCatPose.Empty(new Vector3(-0.5f, 1.35f, 0.25f), new Vector3(0.5f, 1.35f, 0.25f), 0.3f, -12f, 10f, footL: -0.25f, footR: 0.85f),
            // 撲空落地滑行：四足撐地、前腳往前抵住
            BerserkerCatPose.Empty(new Vector3(-0.5f, 0.15f, 1.05f), new Vector3(0.5f, 0.15f, 1.05f), 0.65f, 40f, -25f, footL: -0.4f, footR: 0.1f),
            // 怒吼起身（T42）：拄著斜插在右邊的刀、半蹲站起來、甩頭
            BerserkerCatPose.Sword(new Vector3(0.85f, 1.35f, 0.35f), new Vector3(0.3f, -0.85f, 0.45f), Vector3.right, 0.2f, 6f,
                                   leftHand: new Vector3(-0.5f, 1.2f, 0.45f), headShake: true),
            // 怒吼前的停頓：站直吸氣，肩膀往內收、頭低下，刀垂在右邊
            BerserkerCatPose.Sword(new Vector3(0.75f, 1.05f, 0.25f), new Vector3(0.25f, -0.5f, 0.83f), Vector3.down, 0.1f, 10f,
                                   headPitch: 18f, leftHand: new Vector3(-0.4f, 1.25f, 0.4f), footL: 0.15f, footR: -0.15f),
            // 咆哮：仰天、挺胸往後仰，雙臂往外張開，刀尖朝右外下方
            BerserkerCatPose.Sword(new Vector3(1.15f, 1.65f, 0.2f), new Vector3(0.75f, -0.45f, 0.48f), Vector3.down, 0f, -14f,
                                   headPitch: -40f, leftHand: new Vector3(-1.15f, 1.75f, 0.25f), footL: 0.3f, footR: -0.3f, mouth: 1f),
            // 登場伸懶腰（T45）：前腳往前伸、胸口壓低、屁股翹高，右手按著放在地上、刀尖朝前的刀（側面看得到整把刀的長度），頭抬起來
            BerserkerCatPose.Sword(new Vector3(0.5f, 0.22f, 1.4f), new Vector3(0.12f, 0f, 1f), Vector3.right, 0.2f, 52f,
                                   headPitch: -32f, leftHand: new Vector3(-0.4f, 0.2f, 1.65f), footL: -0.35f, footR: -0.35f),
            // 登場打哈欠：坐起來、頭往後仰、張大嘴，右手搭著地上的刀
            BerserkerCatPose.Sword(new Vector3(0.75f, 0.25f, 0.8f), new Vector3(0.05f, 0f, 1f), Vector3.right, 0.7f, -8f,
                                   headPitch: -42f, leftHand: new Vector3(-0.55f, 1.05f, 0.5f), footL: 0.5f, footR: 0.5f, mouth: 1f),
            // 登場拔刀：單手把刀從地上拔起、高舉在右上方，刀尖朝上
            BerserkerCatPose.Sword(new Vector3(0.75f, 2.5f, 0.35f), new Vector3(0.25f, 0.95f, -0.15f), Vector3.forward, 0f, -5f,
                                   headPitch: -10f, footL: 0.15f, footR: -0.15f),
        };

        [Header("登場（T45）")]
        [Tooltip("睡覺：趴在橫放地上的刀上，右手按著刀柄、左手搭在刀身上，頭枕著")]
        public BerserkerCatPose sleepPose = BerserkerCatPose.Sword(new Vector3(0.55f, 0.22f, 1.05f), new Vector3(-0.98f, 0f, 0.15f), Vector3.forward,
                                                                    0.88f, 68f, headPitch: 22f, leftHand: new Vector3(-0.4f, 0.24f, 1.15f),
                                                                    footL: -0.55f, footR: -0.55f);
        [Tooltip("睡覺時呼吸起伏的高度與每秒次數")]
        public float sleepBreath = 0.04f;
        [Min(0f)] public float sleepBreathRate = 0.3f;
        [Tooltip("耳朵轉動一次：轉的角度與時間（秒）")]
        public float earTwitchAngle = 35f;
        [Min(0.01f)] public float earTwitchTime = 0.5f;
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
        [Tooltip("縮成細線、泛金光的瞳孔（預設關著）")]
        public GameObject[] slitPupils = new GameObject[0];
        [Tooltip("刀身的裂紋（預設關著，亮起時打開並發暗紅光）")]
        public Renderer[] bladeCracks = new Renderer[0];
        [Tooltip("全身炸毛時剪影放大多少（企劃書：約 10%）；只放大外觀，碰撞與判定範圍不變")]
        [Min(1f)] public float bristleScale = 1.1f;
        [Tooltip("炸毛、裂紋亮起的速度（每秒）")]
        [Min(0.01f)] public float enrageSpeed = 4f;
        [Tooltip("刀身裂紋的暗紅光")]
        [ColorUsage(true, true)] public Color crackColor = new Color(2.2f, 0.18f, 0.08f, 1f);
        [Tooltip("裂紋的光脈動的幅度（0 = 不動）與速度")]
        [Range(0f, 1f)] public float crackPulse = 0.3f;
        [Min(0f)] public float crackPulseRate = 1.6f;
        [Tooltip("第二階段瞳孔泛的金光")]
        [ColorUsage(true, true)] public Color pupilColor = new Color(3f, 2.1f, 0.4f, 1f);

        [Header("姿勢切換")]
        [Tooltip("架式之間平滑過去的速度（越大越快）")]
        [Min(0f)] public float poseSpeed = 9f;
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

        [Header("踱步")]
        [Tooltip("每秒幾步（一左一右算一下）")]
        [Min(0f)] public float paceRate = 0.9f;
        [Tooltip("前後步幅")]
        public float paceStride = 0.35f;
        [Tooltip("抬腳高度")]
        public float paceLift = 0.18f;
        [Tooltip("身體起伏與左右晃")]
        public float paceBob = 0.06f;
        public float paceRoll = 4f;

        [Header("理毛")]
        [Tooltip("左爪上下舔的幅度與每秒次數")]
        public float groomLick = 0.08f;
        [Min(0f)] public float groomLickRate = 2.2f;

        [Header("尾巴")]
        [Tooltip("低垂：根部往下的角度、每節往上捲的角度、左右慢擺的角度與每秒次數")]
        public float tailLowPitch = -55f;
        public float tailLowCurl = 9f;
        public float tailSwayAngle = 14f;
        [Min(0f)] public float tailSwayRate = 0.35f;
        [Tooltip("豎直炸毛：根部往上的角度、每節的角度、抖動的角度與每秒次數、毛變粗的比例")]
        public float tailBristlePitch = 78f;
        public float tailBristleCurl = 2f;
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

        [Header("搖臀（飛撲壓制的前搖）")]
        public float wiggleYaw = 10f;
        public float wiggleRoll = 6f;
        [Min(0f)] public float wiggleRate = 3f;

        [Header("甩頭（回整）")]
        public float headShakeAngle = 22f;
        [Min(0f)] public float headShakeRate = 3.5f;

        [Header("受擊（Flinch）")]
        public float flinchAngle = 6f;
        [Range(0f, 0.5f)] public float flinchSquash = 0.05f;
        [Min(0.01f)] public float flinchTime = 0.22f;

        [Header("倒地（血量歸零）")]
        [Range(0f, 90f)] public float fallAngle = 80f;
        [Min(0.01f)] public float fallTime = 0.8f;

        BerserkerCatStance stance;
        BerserkerCatAction action;
        BerserkerCatTail tailState;
        bool earsFlat, hipWiggle, swordVisible = true, initialized;
        BerserkerCatPose current;
        float twoHandWeight, kneelWeight, shakeWeight, paceWeight, groomWeight, wiggleWeight, bristleWeight, tailDownWeight, earWeight;
        // 登場（T45）：睡覺的呼吸、耳朵轉動、張嘴
        float sleepWeight, earTwitchTimer, mouthWeight;
        bool earTwitchLeft;
        Quaternion jawRest;
        Vector3 mouthInsideRest;
        float time, eyeFlashTimer;
        Vector3 hipsRest;
        Quaternion chestRest, headRest, earLRest, earRRest;
        Vector3[] furRest = new Vector3[0];
        Vector3 flinchAxis = Vector3.right, fallAxis = Vector3.right;
        float flinchStrength, flinchTimer, fallWeight;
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
        // 第二階段外觀（T43）：全身炸毛、細瞳、刀身裂紋
        bool furBristled, pupilsSlit, cracksLit;
        float furWeight, crackWeight;
        Vector3[] bristleFurRest = new Vector3[0];
        MaterialPropertyBlock crackBlock, pupilBlock;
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

        /// <summary>第二階段的外觀全開（全身炸毛、細瞳、刀身裂紋）。</summary>
        public bool Enraged => furBristled && pupilsSlit && cracksLit;
        public bool FurBristled => furBristled;
        public bool PupilsSlit => pupilsSlit;
        public bool CracksLit => cracksLit;

        /// <summary>全身炸毛：剪影放大 bristleScale、毛刺豎起、尾巴蓬起（尾巴的角度照舊是招式的提示）。immediate 時不漸變。</summary>
        public void SetFurBristle(bool on, bool immediate = false)
        {
            EnsureInitialized();
            furBristled = on;
            if (immediate) furWeight = on ? 1f : 0f;
        }

        /// <summary>瞳孔縮成細線、泛金光。</summary>
        public void SetPupilsSlit(bool on)
        {
            pupilsSlit = on;
            foreach (var g in slitPupils)
            {
                if (g != null) g.SetActive(on);
            }
        }

        /// <summary>刀身裂紋透出暗紅光。immediate 時不漸變。</summary>
        public void SetBladeCracks(bool on, bool immediate = false)
        {
            cracksLit = on;
            if (immediate) crackWeight = on ? 1f : 0f;
        }

        /// <summary>第二階段的外觀一次到位（開或關）。</summary>
        public void SetEnraged(bool on, bool immediate = false)
        {
            SetFurBristle(on, immediate);
            SetPupilsSlit(on);
            SetBladeCracks(on, immediate);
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
        public void SetStance(BerserkerCatStance value) => stance = value;

        /// <summary>立刻擺成那個架式（不經過轉換）。</summary>
        public void SetStanceImmediate(BerserkerCatStance value)
        {
            stance = value;
            EnsureInitialized();
            current = TargetPose();
            SnapWeights();
        }

        /// <summary>蓋在架式上的動作；理毛與暈眩有自己的姿勢，踱步只加上步伐。</summary>
        public void SetAction(BerserkerCatAction value) => action = value;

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

        public void Flinch(Vector3 away, float strength)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            flinchAxis = transform.InverseTransformDirection(Vector3.Cross(Vector3.up, away.normalized));
            flinchStrength = strength;
            flinchTimer = flinchTime;
        }

        public void Fall(Vector3 away)
        {
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            fallAxis = transform.InverseTransformDirection(Vector3.Cross(Vector3.up, away.normalized));
            fallen = true;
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

        /// <summary>招式姿勢（T39）：蓋過架式的姿勢，平滑過去（蓄力、翻腕）。</summary>
        public void SetMovePose(BerserkerCatMovePose pose)
        {
            swinging = false;
            movePose = (int)pose;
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

        /// <summary>揮刀：duration 秒內從目前的姿勢照時間掃到 to（先快後慢）；有 via 時先在 viaShare 的時間掃到 via 再到 to，控制刀走的弧線。之後停在 to。</summary>
        public void Swing(BerserkerCatMovePose to, float duration, BerserkerCatMovePose? via = null, float viaShare = 0.5f)
        {
            EnsureInitialized();
            swingFrom = current;
            movePose = (int)to;
            swingVia = via.HasValue ? (int)via.Value : -1;
            swingViaShare = Mathf.Clamp(viaShare, 0.05f, 0.95f);
            swingTime = 0f;
            swingDuration = Mathf.Max(0.01f, duration);
            swinging = true;
        }

        /// <summary>收掉招式姿勢、整圈旋轉與刀身微光，平滑回到目前的架式。</summary>
        public void ClearMovePose()
        {
            movePose = -1;
            swinging = false;
            spinDuration = 0f;
            spinAngle = 0f;
            bladeGlow = false;
        }

        /// <summary>整隻貓沿身體軸轉 turns 圈（水平斬；從右往前往左轉），duration 秒，先快後慢。</summary>
        public void Spin(float duration, float turns)
        {
            spinTotal = -360f * turns;
            spinTime = 0f;
            spinDuration = Mathf.Max(0.01f, duration);
            spinAngle = 0f;
        }

        /// <summary>刀身微光（架刀維持期間）。</summary>
        public void SetBladeGlow(bool on) => bladeGlow = on;

        /// <summary>刀刃反光一閃（架刀放刀前、快速斜砍）。</summary>
        public void GlintBlade() => bladeGlintTimer = bladeGlintTime;

        /// <summary>頭暈：單膝跪地插刀；結束時回到原本的架式（T42 起由流程換成回整）。</summary>
        public void SetStunned(bool on)
        {
            if (on) action = BerserkerCatAction.Stunned;
            else if (action == BerserkerCatAction.Stunned) action = BerserkerCatAction.None;
        }

        void Awake() => EnsureInitialized();

        void EnsureInitialized()
        {
            if (initialized) return;
            initialized = true;
            if (hips != null) hipsRest = hips.localPosition;
            chestRest = chest != null ? chest.localRotation : Quaternion.identity;
            headRest = head != null ? head.localRotation : Quaternion.identity;
            earLRest = earL != null ? earL.localRotation : Quaternion.identity;
            earRRest = earR != null ? earR.localRotation : Quaternion.identity;
            jawRest = jaw != null ? jaw.localRotation : Quaternion.identity;
            mouthInsideRest = mouthInside != null ? mouthInside.localScale : Vector3.one;
            furRest = new Vector3[tailFur.Length];
            for (int i = 0; i < tailFur.Length; i++) furRest[i] = tailFur[i] != null ? tailFur[i].localScale : Vector3.one;
            bristleFurRest = new Vector3[bristleFur.Length];
            for (int i = 0; i < bristleFur.Length; i++) bristleFurRest[i] = bristleFur[i] != null ? bristleFur[i].transform.localScale : Vector3.one;
            eyeBlock = new MaterialPropertyBlock();
            current = TargetPose();
            SnapWeights();
        }

        BerserkerCatPose TargetPose()
        {
            if (action == BerserkerCatAction.Stunned) return stunPose;
            if (action == BerserkerCatAction.Sleep) return sleepPose;
            if (movePose >= 0 && movePoses != null && movePose < movePoses.Length) return movePoses[movePose];
            if (action == BerserkerCatAction.Groom) return groomPose;
            int i = (int)stance;
            return stancePoses != null && i >= 0 && i < stancePoses.Length ? stancePoses[i] : default;
        }

        void SnapWeights()
        {
            twoHandWeight = current.twoHanded ? 1f : 0f;
            kneelWeight = current.kneelRight ? 1f : 0f;
            shakeWeight = current.headShake ? 1f : 0f;
        }

        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || model == null) return;
            EnsureInitialized();
            time += dt;
            float k = 1f - Mathf.Exp(-poseSpeed * dt);
            float ke = 1f - Mathf.Exp(-earSpeed * dt);

            var target = TargetPose();
            if (swinging && action != BerserkerCatAction.Stunned) TickSwing(dt, target);
            else Blend(ref current, target, k);
            swordVisible = swordHeldOverride ?? target.swordInHand;
            twoHandWeight = Mathf.Lerp(twoHandWeight, target.twoHanded ? 1f : 0f, k);
            kneelWeight = Mathf.Lerp(kneelWeight, target.kneelRight ? 1f : 0f, k);
            shakeWeight = Mathf.Lerp(shakeWeight, target.headShake ? 1f : 0f, k);
            paceWeight = Mathf.Lerp(paceWeight, action == BerserkerCatAction.Pace ? 1f : 0f, k);
            groomWeight = Mathf.Lerp(groomWeight, action == BerserkerCatAction.Groom ? 1f : 0f, k);
            sleepWeight = Mathf.Lerp(sleepWeight, action == BerserkerCatAction.Sleep ? 1f : 0f, k);
            wiggleWeight = Mathf.Lerp(wiggleWeight, hipWiggle ? 1f : 0f, k);
            bool down = action == BerserkerCatAction.Stunned;
            bristleWeight = Mathf.Lerp(bristleWeight, tailState == BerserkerCatTail.Bristle && !down ? 1f : 0f, k);
            tailDownWeight = Mathf.Lerp(tailDownWeight, down ? 1f : 0f, k);
            earWeight = Mathf.Lerp(earWeight, earsFlat ? 1f : 0f, ke);
            furWeight = Mathf.MoveTowards(furWeight, furBristled ? 1f : 0f, enrageSpeed * dt);
            crackWeight = Mathf.MoveTowards(crackWeight, cracksLit ? 1f : 0f, enrageSpeed * dt);

            ApplyModel(dt);
            float phase = time * paceRate * Mathf.PI * 2f;
            ApplyBody(phase);
            ApplyTail();
            ApplySword();
            ApplyArms();
            ApplyLegs(phase);
            ApplyEyes(dt);
            ApplyBlade(dt);
            ApplyEnrage();
        }

        // 第二階段外觀：毛刺跟著炸毛的權重長出來、裂紋的暗紅光、細瞳的金光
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
            if (bladeCracks.Length > 0)
            {
                if (crackBlock == null) crackBlock = new MaterialPropertyBlock();
                bool show = crackWeight > 0.01f;
                float pulse = 1f - crackPulse * 0.5f * (1f + Mathf.Sin(time * crackPulseRate * Mathf.PI * 2f));
                foreach (var r in bladeCracks)
                {
                    if (r == null) continue;
                    if (r.gameObject.activeSelf != show) r.gameObject.SetActive(show);
                    if (!show) continue;
                    r.GetPropertyBlock(crackBlock);
                    crackBlock.SetColor(EmissionId, crackColor * (crackWeight * pulse));
                    r.SetPropertyBlock(crackBlock);
                }
            }
            if (pupilsSlit && slitPupils.Length > 0)
            {
                if (pupilBlock == null) pupilBlock = new MaterialPropertyBlock();
                foreach (var g in slitPupils)
                {
                    if (g == null || !g.TryGetComponent<Renderer>(out var r)) continue;
                    r.GetPropertyBlock(pupilBlock);
                    pupilBlock.SetColor(EmissionId, pupilColor);
                    r.SetPropertyBlock(pupilBlock);
                }
            }
        }

        // 揮刀：照時間掃過去（先快後慢），不經過平滑；有 via 時分兩段
        void TickSwing(float dt, in BerserkerCatPose target)
        {
            swingTime += dt;
            float u = Mathf.Clamp01(swingTime / swingDuration);
            float e = 1f - (1f - u) * (1f - u);
            var c = swingFrom;
            if (swingVia >= 0 && swingVia < movePoses.Length)
            {
                if (e < swingViaShare) Blend(ref c, movePoses[swingVia], e / swingViaShare);
                else
                {
                    c = movePoses[swingVia];
                    Blend(ref c, target, (e - swingViaShare) / (1f - swingViaShare));
                }
            }
            else Blend(ref c, target, e);
            current = c;
            if (u >= 1f) swinging = false;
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
            c.grip = Vector3.Lerp(c.grip, t.grip, k);
            c.bladeDirection = Vector3.Slerp(Safe(c.bladeDirection, Vector3.down), Safe(t.bladeDirection, Vector3.down), k);
            c.edgeDirection = Vector3.Slerp(Safe(c.edgeDirection, Vector3.forward), Safe(t.edgeDirection, Vector3.forward), k);
            c.crouch = Mathf.Lerp(c.crouch, t.crouch, k);
            c.bodyPitch = Mathf.Lerp(c.bodyPitch, t.bodyPitch, k);
            c.bodyYaw = Mathf.Lerp(c.bodyYaw, t.bodyYaw, k);
            c.headPitch = Mathf.Lerp(c.headPitch, t.headPitch, k);
            c.leftHand = Vector3.Lerp(c.leftHand, t.leftHand, k);
            c.rightHand = Vector3.Lerp(c.rightHand, t.rightHand, k);
            c.footOffsetL = Mathf.Lerp(c.footOffsetL, t.footOffsetL, k);
            c.footOffsetR = Mathf.Lerp(c.footOffsetR, t.footOffsetR, k);
            c.mouthOpen = Mathf.Lerp(c.mouthOpen, t.mouthOpen, k);
        }

        static Vector3 Safe(Vector3 v, Vector3 fallback) => v.sqrMagnitude > 1e-6f ? v.normalized : fallback;

        void ApplyModel(float dt)
        {
            flinchTimer = Mathf.Max(0f, flinchTimer - dt);
            float u = 1f - flinchTimer / flinchTime;
            float f = flinchTimer > 0f ? Mathf.Cos(u * Mathf.PI * 1.5f) * (1f - u) * flinchStrength : 0f;
            fallWeight = Mathf.MoveTowards(fallWeight, fallen ? 1f : 0f, dt / fallTime);
            if (spinDuration > 0f)
            {
                spinTime += dt;
                float s = Mathf.Clamp01(spinTime / spinDuration);
                spinAngle = spinTotal * (1f - (1f - s) * (1f - s));
                if (s >= 1f)
                {
                    spinDuration = 0f;
                    spinAngle = 0f; // 轉滿整圈，回到原本的朝向
                }
            }
            model.localRotation = Quaternion.AngleAxis(fallAngle * fallWeight * fallWeight, fallAxis) * Quaternion.AngleAxis(flinchAngle * f, flinchAxis)
                                  * Quaternion.Euler(0f, spinAngle, 0f);
            float squash = flinchSquash * Mathf.Max(0f, f);
            float grow = Mathf.Lerp(1f, bristleScale, furWeight); // 第二階段全身炸毛，剪影放大（T43）
            model.localScale = new Vector3(1f + squash * 0.5f, 1f - squash, 1f + squash * 0.5f) * grow;
        }

        void ApplyBody(float phase)
        {
            if (hips == null) return;
            float wiggle = Mathf.Sin(time * wiggleRate * Mathf.PI * 2f) * wiggleWeight;
            float bob = Mathf.Abs(Mathf.Sin(phase)) * paceBob * paceWeight
                        + Mathf.Sin(time * sleepBreathRate * Mathf.PI * 2f) * sleepBreath * sleepWeight; // 睡覺的呼吸（T45）
            float roll = Mathf.Sin(phase) * paceRoll * paceWeight + wiggle * wiggleRoll;
            hips.localPosition = hipsRest + Vector3.down * current.crouch + Vector3.up * bob;
            hips.localRotation = Quaternion.Euler(current.bodyPitch, current.bodyYaw * hipYawShare + wiggle * wiggleYaw, roll);
            if (chest != null) chest.localRotation = Quaternion.Euler(0f, current.bodyYaw * (1f - hipYawShare), -roll * 0.5f) * chestRest;
            if (head != null)
            {
                float shake = Mathf.Sin(time * headShakeRate * Mathf.PI * 2f) * headShakeAngle * shakeWeight;
                float groomTilt = groomWeight * 12f;
                head.localRotation = Quaternion.Euler(current.headPitch - current.bodyPitch * headCompensation, shake - current.bodyYaw * 0.5f, groomTilt) * headRest;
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
            mouthWeight = Mathf.Clamp01(current.mouthOpen);
            if (jaw != null) jaw.localRotation = jawRest * Quaternion.Euler(jawOpenAngle * mouthWeight, 0f, 0f);
            if (mouthInside != null)
            {
                bool open = mouthWeight > 0.02f;
                if (mouthInside.gameObject.activeSelf != open) mouthInside.gameObject.SetActive(open);
                mouthInside.localScale = new Vector3(mouthInsideRest.x, mouthInsideRest.y * mouthWeight, mouthInsideRest.z);
            }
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
                tail[i].localRotation = Quaternion.Euler(pitch, root ? sway : sway * 0.3f, 0f);
            }
            float puffWeight = Mathf.Max(bristleWeight, furWeight); // 第二階段全身炸毛時尾巴一直蓬著，角度照舊看招式
            if (tailSkin != null && tailSkin.sharedMesh != null && tailSkin.sharedMesh.blendShapeCount > 0)
                tailSkin.SetBlendShapeWeight(0, puffWeight * 100f);
            for (int i = 0; i < tailFur.Length && i < furRest.Length; i++)
            {
                if (tailFur[i] == null) continue;
                float puff = 1f + tailBristlePuff * puffWeight;
                tailFur[i].localScale = new Vector3(furRest[i].x * puff, furRest[i].y * puff, furRest[i].z);
            }
        }

        void ApplySword()
        {
            if (sword == null) return;
            if (swordModel != null && swordModel.activeSelf != swordVisible) swordModel.SetActive(swordVisible);
            Vector3 dir = Safe(current.bladeDirection, Vector3.down);
            Vector3 edge = Vector3.ProjectOnPlane(Safe(current.edgeDirection, Vector3.forward), dir);
            if (edge.sqrMagnitude < 1e-6f) edge = Vector3.ProjectOnPlane(Vector3.forward, dir);
            if (edge.sqrMagnitude < 1e-6f) edge = Vector3.right;
            sword.localPosition = current.grip;
            sword.localRotation = Quaternion.LookRotation(edge.normalized, dir);
        }

        void ApplyArms()
        {
            Vector3 freeLeft = model.TransformPoint(current.leftHand + Vector3.up * (Mathf.Sin(time * groomLickRate * Mathf.PI * 2f) * groomLick * groomWeight));
            Vector3 right, left;
            if (swordVisible && sword != null)
            {
                right = sword.position;
                left = Vector3.Lerp(freeLeft, sword.TransformPoint(0f, -secondHandOffset, 0f), twoHandWeight);
            }
            else
            {
                right = model.TransformPoint(current.rightHand);
                left = freeLeft;
            }
            // 手肘往外、往後、往下彎
            SolveLimb(armR, right, model.TransformDirection(new Vector3(1f, -0.6f, -1f)));
            SolveLimb(armL, left, model.TransformDirection(new Vector3(-1f, -0.6f, -1f)));
        }

        void ApplyLegs(float phase)
        {
            float stride = Mathf.Sin(phase) * paceStride * paceWeight;
            float liftL = Mathf.Max(0f, Mathf.Cos(phase)) * paceLift * paceWeight;
            float liftR = Mathf.Max(0f, -Mathf.Cos(phase)) * paceLift * paceWeight;
            var footL = new Vector3(-footSpread, footHeight + liftL, current.footOffsetL + stride);
            var footR = new Vector3(footSpread, footHeight + liftR, current.footOffsetR - stride);
            footR = Vector3.Lerp(footR, new Vector3(footSpread, kneelFoot.y, kneelFoot.x), kneelWeight);
            // 膝蓋往前、稍微往外彎
            SolveLimb(legL, model.TransformPoint(footL), model.TransformDirection(new Vector3(-0.25f, 0f, 1f)));
            SolveLimb(legR, model.TransformPoint(footR), model.TransformDirection(new Vector3(0.25f, -kneelWeight * 0.6f, 1f)));
        }

        void ApplyEyes(float dt)
        {
            if (eyes == null || eyes.Length == 0) return;
            bool flashing = eyeFlashTimer > 0f;
            eyeFlashTimer = Mathf.Max(0f, eyeFlashTimer - dt);
            if (!flashing) return;
            float t = eyeFlashTimer / eyeFlashTime; // 一開始最亮，慢慢退回去
            Color c = Color.Lerp(eyeColor, eyeFlashColor, t);
            foreach (var r in eyes)
            {
                if (r == null) continue;
                r.GetPropertyBlock(eyeBlock);
                eyeBlock.SetColor(EmissionId, c);
                eyeBlock.SetColor(BaseColorId, t > 0f ? new Color(1f, 0.15f, 0.1f, 1f) : (Color)eyeColor);
                r.SetPropertyBlock(eyeBlock);
                if (eyeFlashTimer <= 0f) r.SetPropertyBlock(null);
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

    /// <summary>狂戰貓的一組姿勢（模型座標：+Z 前方、+X 右手、y 從腳底算起，單位 m；角度是度）。純視覺參數。</summary>
    [Serializable]
    public struct BerserkerCatPose
    {
        [Tooltip("刀拿在手上（丟出架式是空手）")]
        public bool swordInHand;
        [Tooltip("右手握刀的位置")]
        public Vector3 grip;
        [Tooltip("刀尖的方向")]
        public Vector3 bladeDirection;
        [Tooltip("刃口大致朝哪邊（會投影到跟刀身垂直）")]
        public Vector3 edgeDirection;
        [Tooltip("左手也握在刀柄上")]
        public bool twoHanded;
        [Tooltip("骨盆下降的高度")]
        public float crouch;
        [Tooltip("身體前傾（正 = 往前）")]
        public float bodyPitch;
        [Tooltip("上身扭轉（正 = 往右轉、右肩往後）")]
        public float bodyYaw;
        [Tooltip("頭往下看（正）／往上看（負），扣掉身體前傾之後")]
        public float headPitch;
        [Tooltip("左手沒握刀時的位置")]
        public Vector3 leftHand;
        [Tooltip("右手沒拿刀時的位置（丟出）")]
        public Vector3 rightHand;
        [Tooltip("左腳、右腳前後的位置")]
        public float footOffsetL;
        public float footOffsetR;
        [Tooltip("右膝跪地（暈眩）")]
        public bool kneelRight;
        [Tooltip("甩頭（回整）")]
        public bool headShake;
        [Tooltip("嘴巴張開的比例（T45：打哈欠、咆哮）")]
        [Range(0f, 1f)] public float mouthOpen;

        static readonly Vector3 LeftRest = new Vector3(-0.65f, 1.2f, 0.35f);
        static readonly Vector3 RightRest = new Vector3(0.65f, 1.2f, 0.35f);

        public static BerserkerCatPose Sword(Vector3 grip, Vector3 blade, Vector3 edge, float crouch, float pitch, float yaw = 0f,
                                             bool twoHanded = false, float headPitch = 0f, Vector3? leftHand = null,
                                             float footL = 0f, float footR = 0f, bool kneelRight = false, bool headShake = false, float mouth = 0f) =>
            new BerserkerCatPose
            {
                swordInHand = true, grip = grip, bladeDirection = blade, edgeDirection = edge, twoHanded = twoHanded,
                crouch = crouch, bodyPitch = pitch, bodyYaw = yaw, headPitch = headPitch,
                leftHand = leftHand ?? LeftRest, rightHand = RightRest, footOffsetL = footL, footOffsetR = footR,
                kneelRight = kneelRight, headShake = headShake, mouthOpen = mouth,
            };

        public static BerserkerCatPose Empty(Vector3 leftHand, Vector3 rightHand, float crouch, float pitch, float headPitch,
                                             float yaw = 0f, float footL = -0.1f, float footR = -0.1f) =>
            new BerserkerCatPose
            {
                swordInHand = false, grip = new Vector3(0.6f, 1f, 0.6f), bladeDirection = Vector3.down, edgeDirection = Vector3.forward,
                crouch = crouch, bodyPitch = pitch, bodyYaw = yaw, headPitch = headPitch, leftHand = leftHand, rightHand = rightHand,
                footOffsetL = footL, footOffsetR = footR,
            };
    }
}
