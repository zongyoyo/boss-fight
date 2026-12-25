using System;
using UnityEngine;

namespace BossFight.Boss
{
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
        [Tooltip("左腳、右腳離站姿的位置：x 往外、y 抬高、z 往前")]
        public Vector3 footOffsetL;
        public Vector3 footOffsetR;
        [Tooltip("骨盆離站姿的位置：x 往右、y 往前（重心壓在哪隻腳上）")]
        public Vector2 hipsShift;
        [Tooltip("身體側傾（正 = 往右倒）")]
        public float bodyRoll;
        [Tooltip("胸口再往前捲（正）或往後挺（負），疊在身體前傾上")]
        public float spine;
        [Tooltip("頭往右轉（正）、頭往右歪（正）")]
        public float headYaw;
        public float headRoll;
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
                leftHand = leftHand ?? LeftRest, rightHand = RightRest, footOffsetL = new Vector3(0f, 0f, footL), footOffsetR = new Vector3(0f, 0f, footR),
                kneelRight = kneelRight, headShake = headShake, mouthOpen = mouth,
            };

        public static BerserkerCatPose Empty(Vector3 leftHand, Vector3 rightHand, float crouch, float pitch, float headPitch,
                                             float yaw = 0f, float footL = -0.1f, float footR = -0.1f) =>
            new BerserkerCatPose
            {
                swordInHand = false, grip = new Vector3(0.6f, 1f, 0.6f), bladeDirection = Vector3.down, edgeDirection = Vector3.forward,
                crouch = crouch, bodyPitch = pitch, bodyYaw = yaw, headPitch = headPitch, leftHand = leftHand, rightHand = rightHand,
                footOffsetL = new Vector3(0f, 0f, footL), footOffsetR = new Vector3(0f, 0f, footR),
            };

        // 疊在 Sword／Empty 上的細部：重心、脊椎、頭、腳、嘴
        /// <summary>骨盆往右 right、往前 forward（m）：重心壓到那隻腳上。</summary>
        public BerserkerCatPose Hips(float right, float forward) { var p = this; p.hipsShift = new Vector2(right, forward); return p; }

        /// <summary>身體往右倒 roll 度；胸口再往前捲 spine 度（負 = 挺胸後仰）。</summary>
        public BerserkerCatPose Lean(float roll, float spine) { var p = this; p.bodyRoll = roll; p.spine = spine; return p; }

        /// <summary>頭往右轉 yaw 度、往右歪 roll 度。</summary>
        public BerserkerCatPose Look(float yaw, float roll = 0f) { var p = this; p.headYaw = yaw; p.headRoll = roll; return p; }

        /// <summary>左腳離站姿：往外 outward、抬高 lift、往前 forward（m）。</summary>
        public BerserkerCatPose FootL(float outward, float lift, float forward) { var p = this; p.footOffsetL = new Vector3(outward, lift, forward); return p; }

        /// <summary>右腳離站姿：往外 outward、抬高 lift、往前 forward（m）。</summary>
        public BerserkerCatPose FootR(float outward, float lift, float forward) { var p = this; p.footOffsetR = new Vector3(outward, lift, forward); return p; }

        /// <summary>空手的姿勢也給握點：下一個拿刀的姿勢從這裡接。</summary>
        public BerserkerCatPose Grip(Vector3 position, Vector3 blade, Vector3 edge) { var p = this; p.grip = position; p.bladeDirection = blade; p.edgeDirection = edge; return p; }

        /// <summary>嘴巴張開的比例。</summary>
        public BerserkerCatPose Mouth(float open) { var p = this; p.mouthOpen = open; return p; }

        /// <summary>手從 a 到 b：繞著身體走弧線（從前面繞，不會穿過胸口）；離中線太近時改走直線。</summary>
        public static Vector3 Around(Vector3 a, Vector3 b, float t)
        {
            float ra = new Vector2(a.x, a.z).magnitude, rb = new Vector2(b.x, b.z).magnitude;
            Vector3 straight = Vector3.LerpUnclamped(a, b, t);
            float arc = Mathf.InverseLerp(0.15f, 0.45f, Mathf.Min(ra, rb));
            if (arc <= 0f) return straight;
            float angle = Mathf.LerpUnclamped(Mathf.Atan2(a.x, a.z), Mathf.Atan2(b.x, b.z), t), r = Mathf.LerpUnclamped(ra, rb, t);
            return Vector3.Lerp(straight, new Vector3(Mathf.Sin(angle) * r, straight.y, Mathf.Cos(angle) * r), arc);
        }
    }
}
