using System;
using BossFight.Boss.Moves;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 大樹守衛的程序化動作；只動沒有碰撞的模型，預兆、出手與判定仍由 Boss 事件驅動。
    /// 每一招有自己的蓄力（Windup）與出手（Strike）姿勢：上半身繞腰前俯後仰與扭轉、頭、樹冠、兩條手臂、兩條背藤。
    /// 手臂與背藤是一串骨頭：甩動時末端落後（lag）、可以彎（curl），要打到地面的姿勢直接瞄準地上的點並拉長。肩甲跟著手臂轉。
    /// </summary>
    public class GuardianPoser : MonoBehaviour
    {
        /// <summary>一條藤蔓：沿 +Z 的一串骨頭，第 0 根是軸心。順序是左臂、右臂、左背藤、右背藤。</summary>
        [Serializable]
        public class Limb
        {
            public Transform[] bones;
            [Tooltip("跟著轉的肩甲（背藤留空）")] public Transform shoulder;
            [Tooltip("靜止時的角度：x 往下、y 往外（左右對稱）")] public Vector2 rest;
            [Tooltip("靜止時的長度倍率")] public float restStretch = 1f;

            [NonSerialized] public Vector3 angles;
            [NonSerialized] public Vector2 curl;
            [NonSerialized] public float stretch;
            [NonSerialized] public Quaternion follow;
            [NonSerialized] public Vector3 root; // 軸心在上半身底下的位置
        }

        [SerializeField] BossController boss;
        [SerializeField] BossStagger stagger;
        [SerializeField] Transform torso;
        [SerializeField] Transform head;
        [SerializeField] Transform crown;
        [SerializeField] Limb[] limbs;
        [SerializeField] Transform stars;

        [Header("純視覺")]
        [Tooltip("藤蔓模型的全長 (m)")]
        [Min(0.01f), SerializeField] float vineLength = 5.5f;
        [Tooltip("打到底之後停多久 (s)")]
        [Min(0f), SerializeField] float strikeHold = 0.14f;
        [Tooltip("連續放出很多顆的招，隔多久才再做一次出手動作 (s)")]
        [Min(0f), SerializeField] float streamGap = 0.32f;
        [Tooltip("收回靜止姿勢的時間 (s)")]
        [Min(0.01f), SerializeField] float settleTime = 0.55f;
        [Tooltip("藤蔓末端追上根部的速度；越小甩得越軟")]
        [Min(0.1f), SerializeField] float lagRate = 11f;
        [Tooltip("藤蔓末端最多落後幾度")]
        [Range(0f, 180f), SerializeField] float lagLimit = 75f;
        [Tooltip("肩甲跟著手臂轉的比例與上限（度）")]
        [SerializeField] Vector2 shoulderFollow = new Vector2(0.55f, 62f);
        [Tooltip("進入二階段時咆哮的長度 (s)")]
        [Min(0.01f), SerializeField] float roarTime = 1.8f;

        enum Pose { Sweep, Slam, Scatter, Storm, Thrust, Ring, Barrage, Seed, Children }

        /// <summary>一條藤的目標：角度（x 往下、y 往外）加彎曲，或瞄準模型空間的一點（這時 angles.y 是實際偏航的參考值，用來決定往哪邊繞）。</summary>
        struct Arm
        {
            public Vector2 angles, curl;
            public bool aim;
            public Vector3 point;
        }

        struct Shape
        {
            public Vector3 torso, head, crownScale;
            public float lift, crownTilt;
            public Arm left, right, backLeft, backRight;
            public Arm this[int i]
            {
                get => i == 0 ? left : i == 1 ? right : i == 2 ? backLeft : backRight;
                set { if (i == 0) left = value; else if (i == 1) right = value; else if (i == 2) backLeft = value; else backRight = value; }
            }
            public void Arms(Arm a) { left = right = a; }
            public void Backs(Arm a) { backLeft = backRight = a; }
        }

        Pose pose;
        Shape body;
        Vector3 torsoPosition, headPosition, crownOffset, crownScale;
        float time, warningAge, warningDuration, impactAge = 100f, strikeDuration, reach, roarAge = 100f;
        int strikes, strikeIndex;
        bool chosen, attacking, warning, warned, stunned, defeated, fury;

        void Awake()
        {
            torsoPosition = torso.localPosition;
            headPosition = head.localPosition;
            crownOffset = crown.localPosition - headPosition;
            crownScale = crown.localScale;
            body = Idle();
            for (int i = 0; i < limbs.Length; i++)
            {
                var l = limbs[i];
                l.angles = new Vector3(l.rest.x, Side(i) * l.rest.y, 0f);
                l.stretch = l.restStretch;
                l.root = torso.InverseTransformPoint(l.bones[0].position);
                l.follow = torso.localRotation * Quaternion.Euler(l.angles);
            }
        }

        void OnEnable()
        { boss.OnMoveChosen += Chosen; boss.OnMoveTelegraph += Warning; boss.OnMoveImpact += Impact; boss.OnStateChanged += State; }
        void OnDisable()
        { boss.OnMoveChosen -= Chosen; boss.OnMoveTelegraph -= Warning; boss.OnMoveImpact -= Impact; boss.OnStateChanged -= State; }

        /// <summary>二階段：咆哮一次，之後平時的站姿改成前傾、手臂張在身前。</summary>
        public void SetFury()
        {
            if (fury) return;
            fury = true;
            roarAge = 0f;
        }

        void Chosen(BossMoveChoice choice)
        {
            var move = choice.move;
            pose = move is VineSweepMove ? Pose.Sweep : move is VineSlamMove ? Pose.Slam : move is LeafScatterMove ? Pose.Scatter :
                move is LeafStormMove ? Pose.Storm : move is RootThrustMove ? Pose.Thrust : move is RootRingMove ? Pose.Ring :
                move is SeedBombMove ? Pose.Seed : move is CallChildrenMove ? Pose.Children : Pose.Barrage;
            var data = move.Data as GuardianMoveData;
            strikeDuration = data != null ? data.hitWindow : settleTime;
            reach = data != null ? (pose == Pose.Sweep ? data.radius : data.reach) : vineLength;
            strikes = data != null ? data.count : 1;
            strikeIndex = 0; warningAge = 0f;
            chosen = attacking = true; warned = warning = false;
        }
        void Warning(MoveTelegraph info) { warning = warned = true; warningAge = 0f; warningDuration = info.duration; }
        void Impact(BossImpact _)
        {
            warning = false;
            // 飛葉、落葉、萬根這類一次放出很多顆的招，每一顆都會送衝擊；太密的不重新出手，不然會一直停在蓄力
            bool stream = pose == Pose.Scatter || pose == Pose.Storm || pose == Pose.Barrage || pose == Pose.Seed || pose == Pose.Children;
            if (stream && strikeIndex > 0 && impactAge < streamGap) return;
            impactAge = 0f;
            strikeIndex++;
        }
        void State(BossState value)
        {
            stunned = value == BossState.Stunned;
            defeated = value == BossState.Defeated;
            if (value == BossState.Idle || value == BossState.Recovery || value == BossState.Transition || stunned || defeated)
            {
                warning = attacking = false;
                if (strikeIndex == 0 || stunned || defeated || value == BossState.Transition) chosen = false;
            }
        }

        // ---------- 姿勢 ----------

        static float Side(int i) => i % 2 == 0 ? -1f : 1f;
        static Arm At(float down, float outward, float curlUp = 0f, float curlOut = 0f) =>
            new Arm { angles = new Vector2(down, outward), curl = new Vector2(-curlUp, curlOut) };
        /// <summary>尖端落在模型空間的 point；yaw 是實際偏航的參考值。</summary>
        static Arm Reach(Vector3 point, float yaw) => new Arm { aim = true, point = point, angles = new Vector2(0f, yaw) };
        static Arm Ground(float yaw, float distance) =>
            Reach(new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad)) * distance, yaw);
        float Wave(float speed, float offset = 0f) => Mathf.Sin(time * speed + offset);

        Shape Idle()
        {
            var s = new Shape { crownScale = Vector3.one };
            if (!fury)
            {
                s.torso = new Vector3(2f + 1.6f * Wave(1.1f), 3f * Wave(0.55f), 1.6f * Wave(0.55f, 1f));
                s.head = new Vector3(1.5f * Wave(1.1f, 0.6f), 7f * Wave(0.4f), 0f);
                s.left = At(limbs[0].rest.x + 3f * Wave(1.1f), limbs[0].rest.y, 14f + 5f * Wave(1.1f, 0.8f));
                s.right = At(limbs[1].rest.x + 3f * Wave(1.1f, 1.7f), limbs[1].rest.y, 14f + 5f * Wave(1.1f, 2.5f));
                s.backLeft = At(limbs[2].rest.x + 4f * Wave(0.9f, 1f), limbs[2].rest.y, 10f);
                s.backRight = At(limbs[3].rest.x + 4f * Wave(0.9f, 2.6f), limbs[3].rest.y, 10f);
            }
            else
            {
                // 二階段：弓身、抬眼瞪著玩家，手臂像爪子張在身前，背藤豎起來擺動
                s.torso = new Vector3(14f + 2.5f * Wave(2.1f), 5f * Wave(0.9f), 3f * Wave(0.9f, 1f));
                s.lift = -0.12f + 0.08f * Wave(2.1f);
                s.head = new Vector3(-13f + 2f * Wave(2.1f, 0.6f), 8f * Wave(0.6f), 3f * Wave(1.3f));
                s.left = At(48f + 5f * Wave(1.6f), 50f, 52f + 10f * Wave(1.6f, 0.8f));
                s.right = At(48f + 5f * Wave(1.6f, 2f), 50f, 52f + 10f * Wave(1.6f, 2.8f));
                s.backLeft = At(-20f + 9f * Wave(1.9f), 145f, 45f, 18f * Wave(1.4f));
                s.backRight = At(-20f + 9f * Wave(1.9f, 1.5f), 145f, 45f, 18f * Wave(1.4f, 1f));
            }
            return s;
        }

        /// <summary>第 strike 下（從 1 起算）出手前的蓄力姿勢。</summary>
        Shape Windup(int strike)
        {
            var s = Idle();
            float turn = strike % 2 == 1 ? 1f : -1f;
            switch (pose)
            {
                case Pose.Sweep: // 右臂橫過胸前收到另一側（第二下改收到身後），整個上半身擰過去
                    s.torso = new Vector3(5f, -40f * turn, 6f * turn);
                    s.head = new Vector3(-2f, 30f * turn, 0f);
                    s.right = turn > 0f ? At(-12f, -58f, 10f, -35f) : At(-8f, 125f, 0f, 30f);
                    s.left = At(48f, 72f, 35f);
                    break;
                case Pose.Slam: // 高舉過頭、身體後仰
                    s.torso = new Vector3(-16f, 0f, 0f);
                    s.lift = 0.18f;
                    s.head = new Vector3(15f, 0f, 0f);
                    SlamArms(ref s, strike - 1);
                    break;
                case Pose.Scatter: // 抱胸蜷起來，樹冠縮緊
                    s.torso = new Vector3(20f, -24f * turn, 0f);
                    s.head = new Vector3(14f, 10f * turn, 0f);
                    s.Arms(At(22f, -42f, 10f, -55f));
                    s.crownScale = new Vector3(0.88f, 0.9f, 0.88f);
                    break;
                case Pose.Storm: // 雙臂舉成 V 字畫圈，上半身跟著轉
                    s.torso = new Vector3(-7f + 7f * Wave(8f), 11f * Wave(8f, 1.57f), 8f * Wave(8f, 1.57f));
                    s.head = new Vector3(6f, 0f, 10f * Wave(8f));
                    s.left = At(-55f + 18f * Wave(8f), 38f + 24f * Wave(8f, 1.57f), 25f, 25f * Wave(8f, 0.7f));
                    s.right = At(-55f - 18f * Wave(8f), 38f - 24f * Wave(8f, 1.57f), 25f, -25f * Wave(8f, 0.7f));
                    s.Backs(At(-25f + 14f * Wave(8f, 0.8f), 140f, 30f));
                    s.crownScale = new Vector3(1.08f, 0.94f, 1.08f);
                    break;
                case Pose.Thrust: // 一手往後高高拉起，準備刺進地裡（左右輪流）
                    s.torso = new Vector3(-9f, 28f * turn, -5f * turn);
                    s.head = new Vector3(4f, -22f * turn, 0f);
                    s[turn > 0f ? 1 : 0] = At(-32f, 104f, 45f);
                    s[turn > 0f ? 0 : 1] = At(52f, 30f, 45f);
                    break;
                case Pose.Ring: // 撐起身體，兩臂往外彎成舉重的樣子
                    s.torso = new Vector3(-13f, 0f, 0f);
                    s.lift = 0.3f;
                    s.head = new Vector3(8f, 0f, 0f);
                    s.Arms(At(-12f, 82f, 105f));
                    s.Backs(At(-35f, 130f, 60f));
                    break;
                case Pose.Barrage: // 四條藤都插進地裡，趴低、抬頭瞪著玩家，全身發抖
                    s.torso = new Vector3(31f + 1.2f * Wave(47f), 1.5f * Wave(39f), 0f);
                    s.lift = -0.35f;
                    s.head = new Vector3(-28f, 0f, 1.5f * Wave(43f));
                    s.left = Reach(new Vector3(-2.9f, -0.3f, 4.2f), -20f);
                    s.right = Reach(new Vector3(2.9f, -0.3f, 4.2f), 20f);
                    s.backLeft = Reach(new Vector3(-3.7f, -0.2f, -2.2f), -120f);
                    s.backRight = Reach(new Vector3(3.7f, -0.2f, -2.2f), 120f);
                    break;
                case Pose.Seed: // 像投石器往後拉滿，手臂甩在身後
                    s.torso = new Vector3(-27f, 0f, 0f);
                    s.head = new Vector3(-10f, 0f, 0f);
                    s.crownTilt = -8f;
                    s.Arms(At(38f, 128f, 0f, 20f));
                    break;
                case Pose.Children: // 彎腰、雙手在身前招呼，樹冠簌簌發抖
                    s.torso = new Vector3(24f, 9f * Wave(5f), 0f);
                    s.head = new Vector3(8f, 0f, 12f * Wave(10f));
                    s.left = At(44f, 6f, 75f + 18f * Wave(9f));
                    s.right = At(44f, 6f, 75f - 18f * Wave(9f));
                    s.crownScale = Vector3.one * 0.88f;
                    break;
            }
            return s;
        }

        /// <summary>第 strike 下打出去的姿勢；t = 出手進度 0..1。</summary>
        Shape Strike(int strike, float t)
        {
            var s = Windup(strike);
            float turn = strike % 2 == 1 ? 1f : -1f;
            switch (pose)
            {
                case Pose.Sweep:
                    s.torso = new Vector3(12f, Mathf.Lerp(-40f, 44f, t) * turn, -5f * turn);
                    s.head = new Vector3(-6f, Mathf.Lerp(30f, -34f, t) * turn, 0f);
                    s.right = Ground(turn > 0f ? Mathf.Lerp(-75f, 75f, t) : Mathf.Lerp(180f, -180f, t), reach);
                    s.left = At(30f, 88f, 20f);
                    break;
                case Pose.Slam:
                    int hand = (strike - 1) % limbs.Length;
                    s.torso = new Vector3(24f, -15f * Side(hand), 0f);
                    s.lift = -0.2f;
                    s.head = new Vector3(-16f, 8f * Side(hand), 0f);
                    SlamArms(ref s, strike);
                    s[hand] = Reach(new Vector3(0f, 0f, reach), 0f);
                    break;
                case Pose.Scatter: // 猛然張開
                    s.torso = new Vector3(-13f, 22f * turn, 0f);
                    s.head = new Vector3(-6f, -14f * turn, 0f);
                    s.Arms(At(-4f, 92f, 0f, 28f));
                    s.Backs(At(-10f, 130f, 20f));
                    s.crownScale = new Vector3(1.18f, 0.92f, 1.18f);
                    break;
                case Pose.Storm:
                    s.torso.x += 10f * (1f - t);
                    break;
                case Pose.Thrust:
                    int stab = turn > 0f ? 1 : 0;
                    s.torso = new Vector3(30f, -24f * turn, 5f * turn);
                    s.lift = -0.25f;
                    s.head = new Vector3(-22f, 18f * turn, 0f);
                    s[stab] = Reach(new Vector3(1.4f * turn, -0.4f, 4.4f), 0f);
                    s[1 - stab] = At(28f, 95f, 30f);
                    break;
                case Pose.Ring:
                    s.torso = new Vector3(24f, 0f, 0f);
                    s.lift = -0.42f;
                    s.head = new Vector3(-18f, 0f, 0f);
                    s.left = Reach(new Vector3(-3.5f, -0.3f, 1.7f), -45f);
                    s.right = Reach(new Vector3(3.5f, -0.3f, 1.7f), 45f);
                    s.backLeft = Reach(new Vector3(-2.7f, -0.2f, -2.9f), -150f);
                    s.backRight = Reach(new Vector3(2.7f, -0.2f, -2.9f), 150f);
                    break;
                case Pose.Barrage:
                    s.torso.x += 8f * (1f - t);
                    s.head.x -= 6f * (1f - t);
                    break;
                case Pose.Seed: // 整個人往前甩，樹冠把種子拋出去
                    s.torso = new Vector3(30f, 0f, 0f);
                    s.lift = -0.15f;
                    s.head = new Vector3(6f, 0f, 0f);
                    s.crownTilt = 12f;
                    s.Arms(At(8f, 14f, -20f));
                    break;
                case Pose.Children: // 挺身張臂呼喊
                    s.torso = new Vector3(-18f, 0f, 0f);
                    s.lift = 0.15f;
                    s.head = new Vector3(-16f, 0f, 5f * Wave(30f));
                    s.Arms(At(-34f, 74f, 30f));
                    s.Backs(At(-40f, 135f, 40f));
                    s.crownScale = new Vector3(1.1f, 1.08f, 1.1f);
                    break;
            }
            return s;
        }

        /// <summary>連砸：done 下之後，還沒輪到的藤維持高舉，打完的撐在身側。</summary>
        void SlamArms(ref Shape s, int done)
        {
            for (int i = 0; i < limbs.Length; i++)
            {
                if (i >= strikes) continue;
                s[i] = i >= done ? At(-80f, 12f, 38f) : i < 2 ? At(40f, 52f, 40f) : At(20f, 150f, 20f);
            }
        }

        Shape Slumped()
        {
            var s = Idle();
            s.torso = new Vector3(31f + 1.5f * Wave(1.6f), 4f * Wave(0.9f), 6f * Wave(1.2f));
            s.lift = -0.25f;
            s.head = new Vector3(22f, 0f, 10f * Wave(1.2f, 0.8f));
            s.left = Reach(new Vector3(-2.3f + 0.3f * Wave(1.2f), -0.1f, 2.3f), -20f);
            s.right = Reach(new Vector3(2.3f + 0.3f * Wave(1.2f), -0.1f, 2.3f), 20f);
            s.Backs(At(72f, 150f));
            return s;
        }

        Shape Roar(bool gather)
        {
            var s = Idle();
            if (gather)
            {
                s.torso = new Vector3(28f, 0f, 0f); s.lift = -0.25f; s.head = new Vector3(20f, 0f, 0f);
                s.Arms(At(38f, -14f, 60f, -40f));
                return s;
            }
            s.torso = new Vector3(-19f + 1.2f * Wave(41f), 1.2f * Wave(37f), 0f); s.lift = 0.25f; s.head = new Vector3(-20f, 0f, 3f * Wave(45f));
            s.Arms(At(-14f, 86f, 55f));
            s.Backs(At(-45f, 130f, 50f));
            return s;
        }

        // ---------- 每幀 ----------

        void Update()
        {
            float dt = Time.deltaTime;
            time += dt; impactAge += dt; roarAge += dt;
            if (warning) warningAge += dt;

            Shape from, to;
            float weight, rate;
            bool striking = false;
            if (stunned || defeated) { from = to = Slumped(); weight = 1f; rate = defeated ? 2.5f : 6f; }
            else if (chosen && (attacking || impactAge < strikeDuration + strikeHold + settleTime))
            {
                float strikeEnd = strikeDuration + strikeHold;
                if (warning || strikeIndex == 0)
                {
                    from = strikeIndex > 0 ? Strike(strikeIndex, 1f) : Idle();
                    to = Windup(strikeIndex + 1);
                    weight = warned ? Mathf.SmoothStep(0f, 1f, warningDuration > 0f ? warningAge / (warningDuration * 0.65f) : 1f) : 0f;
                    rate = 16f;
                }
                else if (impactAge < strikeEnd)
                {
                    // 前六成的判定時間就甩到底，剩下的停在那裡
                    float swing = Mathf.Clamp01(impactAge / Mathf.Max(strikeDuration * 0.6f, 0.01f));
                    from = Windup(strikeIndex);
                    to = Strike(strikeIndex, swing);
                    weight = pose == Pose.Sweep ? Mathf.Clamp01(swing * 4f) : swing;
                    rate = 38f;
                    striking = true;
                }
                else
                {
                    bool again = attacking && (strikeIndex < strikes || pose == Pose.Barrage || pose == Pose.Storm);
                    from = Strike(strikeIndex, 1f);
                    to = again ? Windup(strikeIndex + 1) : Idle();
                    weight = Mathf.SmoothStep(0f, 1f, (impactAge - strikeEnd) / (again ? settleTime * 0.4f : settleTime));
                    rate = 11f;
                }
            }
            else if (roarAge < roarTime)
            {
                from = to = Roar(roarAge < roarTime * 0.3f); weight = 1f; rate = 9f;
            }
            else { from = to = Idle(); weight = 1f; rate = 5f; }

            float k = 1f - Mathf.Exp(-rate * dt);
            ApplyBody(from, to, weight, k);
            for (int i = 0; i < limbs.Length; i++) ApplyLimb(i, from[i], to[i], weight, k, dt, striking);
            stars.gameObject.SetActive(stunned);
            stars.Rotate(Vector3.up, dt * 120f, Space.Self);
        }

        void ApplyBody(in Shape from, in Shape to, float w, float k)
        {
            body.torso = Vector3.Lerp(body.torso, Vector3.Lerp(from.torso, to.torso, w), k);
            body.head = Vector3.Lerp(body.head, Vector3.Lerp(from.head, to.head, w), k);
            body.lift = Mathf.Lerp(body.lift, Mathf.Lerp(from.lift, to.lift, w), k);
            body.crownTilt = Mathf.Lerp(body.crownTilt, Mathf.Lerp(from.crownTilt, to.crownTilt, w), k);
            body.crownScale = Vector3.Lerp(body.crownScale, Vector3.Lerp(from.crownScale, to.crownScale, w), k);

            torso.localPosition = torsoPosition + Vector3.up * body.lift;
            torso.localRotation = Quaternion.Euler(body.torso);
            Quaternion nod = Quaternion.Euler(body.head);
            head.localRotation = nod;
            crown.localPosition = headPosition + nod * crownOffset;
            crown.localRotation = nod * Quaternion.Euler(body.crownTilt, 0f, 0f);
            crown.localScale = Vector3.Scale(crownScale, body.crownScale);
        }

        void ApplyLimb(int i, in Arm from, in Arm to, float w, float k, float dt, bool striking)
        {
            var l = limbs[i];
            Resolve(i, from, out var a0, out var c0, out float s0);
            Resolve(i, to, out var a1, out var c1, out float s1);
            Vector3 angles = Vector3.Lerp(a0, a1, w);
            // 繞了一圈之後從最近的方向收回來，不要倒轉一整圈
            if (!striking) l.angles.y = angles.y + Mathf.DeltaAngle(angles.y, l.angles.y);
            l.angles = Vector3.Lerp(l.angles, angles, k);
            l.curl = Vector2.Lerp(l.curl, Vector2.Lerp(c0, c1, w), k);
            l.stretch = Mathf.Lerp(l.stretch, Mathf.Lerp(s0, s1, w), k);

            Quaternion local = Quaternion.Euler(l.angles), model = torso.localRotation * local;
            l.follow = Quaternion.RotateTowards(model, Quaternion.Slerp(l.follow, model, 1f - Mathf.Exp(-lagRate * dt * (striking ? 2f : 1f))), lagLimit);
            int joints = l.bones.Length - 2;
            Quaternion bend = Quaternion.Euler(l.curl.x / joints, l.curl.y * Side(i) / joints, 0f)
                * Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(model) * l.follow, 1f / joints);
            float segment = vineLength / (l.bones.Length - 1) * l.stretch;
            l.bones[0].localRotation = local;
            for (int b = 1; b < l.bones.Length; b++)
            {
                l.bones[b].localPosition = new Vector3(0f, 0f, segment);
                l.bones[b].localRotation = b <= joints ? bend : Quaternion.identity;
            }
            if (l.shoulder == null) return;
            Vector3 rest = Quaternion.Euler(l.rest.x, Side(i) * l.rest.y, 0f) * Vector3.forward;
            Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(rest, local * Vector3.forward), shoulderFollow.x);
            l.shoulder.localRotation = Quaternion.RotateTowards(Quaternion.identity, turn, shoulderFollow.y);
        }

        /// <summary>把目標換成上半身底下的角度（x 往下、y 實際偏航）、彎曲與長度倍率。</summary>
        void Resolve(int i, in Arm arm, out Vector3 angles, out Vector2 curl, out float stretch)
        {
            var l = limbs[i];
            curl = arm.curl;
            if (!arm.aim)
            {
                angles = new Vector3(arm.angles.x, Side(i) * arm.angles.y, 0f);
                stretch = l.restStretch;
                return;
            }
            Vector3 root = torso.localPosition + torso.localRotation * l.root;
            Vector3 dir = Quaternion.Inverse(torso.localRotation) * (arm.point - root);
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            angles = new Vector3(-Mathf.Asin(dir.normalized.y) * Mathf.Rad2Deg, arm.angles.y + Mathf.DeltaAngle(arm.angles.y, yaw), 0f);
            stretch = dir.magnitude / vineLength;
        }
    }
}
