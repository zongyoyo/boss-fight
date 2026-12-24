using System;
using BossFight.Core;
using UnityEngine;

namespace BossFight.Hub
{
    /// <summary>
    /// 村長的程序化動作（Dec 23，純視覺）：走路（小碎步、拄杖）、看向玩家、眨眼、沒人在附近時打盹、
    /// 講話時嘴巴動並照台詞的標點換手勢、有任務或走回原位時對玩家揮手；斗篷、鬍子、提燈是跟著慣性晃的骨頭。
    /// 只讀 VillageChief 的狀態與 DialogueSession 的事件，不影響對話、移動與互動。引用由 ChiefBuilder 接上。
    /// </summary>
    public class VillageChiefPoser : MonoBehaviour
    {
        /// <summary>會晃的骨頭：末端用彈簧追著靜止的位置，骨頭轉向末端。</summary>
        [Serializable]
        public class Dangle
        {
            public Transform bone;
            [Tooltip("末端的位置（骨頭本地）")] public Vector3 tip;
            [Tooltip("靜止方向有多少是垂直往下（0 = 完全跟著身體）")] [Range(0f, 1f)] public float gravity;
            [Min(0f)] public float stiffness = 90f;
            [Min(0f)] public float damping = 9f;
            [Tooltip("微風造成的末端晃動 (m)")] [Min(0f)] public float wind;
            [Tooltip("不能穿進去的方向（父節點本地）；零 = 不限制")] public Vector3 inward;
            [Tooltip("往 inward 最多移動多少 (m)")] [Min(0f)] public float inwardLimit;

            [NonSerialized] public Vector3 position, velocity;
            [NonSerialized] public Quaternion rest;
        }

        enum Gesture { None, Explain, StrokeBeard, Point, Thump, Nod, Wave }

        [SerializeField] VillageChief chief;
        [SerializeField] DialogueSession session;

        [Header("骨架")]
        [SerializeField] Transform model;
        [SerializeField] Transform torso;
        [SerializeField] Transform head;
        [SerializeField] Transform jaw;
        [Tooltip("左腿、右腿")] [SerializeField] Transform[] legs;
        [Tooltip("左眼皮、右眼皮（縮放 y：1 = 閉上）")] [SerializeField] Transform[] lids;
        [Tooltip("左眉、右眉")] [SerializeField] Transform[] brows;
        [SerializeField] Transform armLeft;
        [SerializeField] Transform foreLeft;
        [Tooltip("左掌的位置（前臂本地）")] [SerializeField] Vector3 pawLeft;
        [Tooltip("右臂：永遠指向手杖上的手")] [SerializeField] Transform armRight;
        [SerializeField] Transform staff;
        [SerializeField] Dangle[] dangles;
        [SerializeField] Light lantern;

        [Header("走路")]
        [Tooltip("左右各一步走多遠 (m)")] [Min(0.1f)] [SerializeField] float strideLength = 1.15f;
        [Tooltip("腿前後擺動（度）")] [SerializeField] float legSwing = 36f;
        [Tooltip("每一步的上下跳動 (m)")] [Min(0f)] [SerializeField] float hop = 0.045f;
        [Tooltip("身體左右搖擺、前傾（度）")] [SerializeField] Vector2 waddle = new Vector2(5.5f, 8f);
        [Tooltip("手杖前後擺的距離、提起的高度 (m)")] [SerializeField] Vector2 staffSwing = new Vector2(0.17f, 0.12f);
        [Min(0.01f)] [SerializeField] float walkBlend = 0.18f;

        [Header("看人")]
        [Tooltip("多近會看向玩家 (m)")] [Min(0f)] [SerializeField] float lookRadius = 8f;
        [Tooltip("頭最多左右轉、上下點幾度")] [SerializeField] Vector2 lookLimit = new Vector2(58f, 20f);
        [Min(0.1f)] [SerializeField] float lookSharpness = 6f;

        [Header("表情")]
        [Tooltip("兩次眨眼相隔 (s)")] [SerializeField] Vector2 blinkInterval = new Vector2(2.4f, 5.5f);
        [Min(0.02f)] [SerializeField] float blinkTime = 0.16f;
        [Tooltip("講話時嘴巴張開（度）")] [SerializeField] float talkJaw = 13f;

        [Header("打盹")]
        [Tooltip("玩家離這麼遠就打盹 (m)")] [Min(0f)] [SerializeField] float dozeDistance = 11f;
        [Min(0f)] [SerializeField] float dozeDelay = 3f;
        [Tooltip("打盹時低頭（度）")] [SerializeField] float dozeNod = 17f;

        [Header("揮手")]
        [Tooltip("玩家走進多近會揮手 (m)；要有任務，或是村長剛走回原位")] [Min(0f)] [SerializeField] float waveRadius = 7.5f;
        [Tooltip("兩次揮手至少相隔 (s)")] [Min(0f)] [SerializeField] float waveCooldown = 25f;

        const float TeleportDistance = 1.5f; // 一幀移動超過這麼多就當作被擺到新位置，會晃的東西直接歸位

        // 左手的方向（上半身本地）：上臂、前臂
        static readonly (Vector3 upper, Vector3 fore) ExplainArm = (new Vector3(-0.62f, -0.5f, 0.6f), new Vector3(-0.25f, 0.62f, 0.75f));
        static readonly (Vector3 upper, Vector3 fore) BeardArm = (new Vector3(-0.5f, -0.02f, 0.86f), new Vector3(0.72f, 0.55f, 0.42f));
        static readonly (Vector3 upper, Vector3 fore) PointArm = (new Vector3(-0.5f, -0.05f, 0.86f), new Vector3(-0.12f, 0.3f, 0.95f));
        static readonly (Vector3 upper, Vector3 fore) WaveArm = (new Vector3(-0.86f, 0.28f, 0.42f), new Vector3(-0.22f, 0.95f, 0.22f));

        Vector3 lastRoot, torsoRest, staffRest, armRightSpan, armUpperRest, armForeRest;
        Vector3[] browRest;
        float phase, walk, jawAngle, doze, awake, nextBlink, blinkAt = -10f, farSince, gestureStart, gestureTime, lastWave = -100f, browPop, seed, lanternBase;
        Vector2 look;
        Gesture gesture;
        bool typing, wasWalking, greeted;
        int lineId = -1, lineIndex = -1;

        void Awake()
        {
            torsoRest = torso.localPosition;
            staffRest = staff.localPosition;
            armRightSpan = torso.InverseTransformPoint(staff.position) - armRight.localPosition;
            armUpperRest = foreLeft.localPosition.normalized;
            armForeRest = pawLeft.normalized;
            browRest = new Vector3[brows.Length];
            for (int i = 0; i < brows.Length; i++) browRest[i] = brows[i].localPosition;
            foreach (var d in dangles) d.rest = d.bone.localRotation;
            seed = Mathf.Repeat(transform.position.x * 3.1f + transform.position.z * 1.7f, 10f);
            lanternBase = lantern != null ? lantern.intensity : 0f;
        }

        void OnEnable()
        {
            lastRoot = transform.position;
            farSince = Time.time;
            nextBlink = Time.time + blinkInterval.x;
            foreach (var d in dangles) Settle(d);
            if (session == null) return;
            session.OnTypingChanged += HandleTyping;
            session.OnViewChanged += HandleLine;
        }

        void OnDisable()
        {
            if (session == null) return;
            session.OnTypingChanged -= HandleTyping;
            session.OnViewChanged -= HandleLine;
        }

        void HandleTyping(bool value) => typing = value;

        // 每一句換一個手勢：驚嘆句敲手杖、問句摸鬍子歪頭，其他輪流
        void HandleLine(DialogueView view)
        {
            if (!view.visible || !chief.Talking || (view.id == lineId && view.index == lineIndex)) return;
            lineId = view.id;
            lineIndex = view.index;
            char end = view.line.Length > 0 ? view.line.TrimEnd('」', '』', ' ')[^1] : ' ';
            if (end == '！' || end == '!') Play(Gesture.Thump, 0.9f);
            else if (end == '？' || end == '?') Play(Gesture.StrokeBeard, 2.6f);
            else Play((view.index % 4) switch { 0 => Gesture.Explain, 1 => Gesture.StrokeBeard, 2 => Gesture.Point, _ => Gesture.Nod }, 2.2f);
        }

        void Play(Gesture next, float time)
        {
            gesture = next;
            gestureStart = Time.time;
            gestureTime = time;
            if (next == Gesture.Thump || next == Gesture.Wave) browPop = 1f;
        }

        // 在 VillageChief 移動之後
        void LateUpdate()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return; // 暫停
            var moved = transform.position - lastRoot;
            moved.y = 0f;
            lastRoot = transform.position;
            bool jumped = moved.magnitude > TeleportDistance;
            if (jumped) moved = Vector3.zero;

            walk = Mathf.MoveTowards(walk, chief.Walking ? 1f : 0f, dt / walkBlend);
            phase = Mathf.Repeat(phase + moved.magnitude / strideLength, 1f);
            float distance = PlayerDistance();
            UpdateMood(distance, dt);
            float hold = GestureWeight(out float at);
            PoseBody(hold, at, dt);
            PoseHead(distance, hold, at, dt);
            PoseLeftArm(hold, at);
            PoseRightArm();
            foreach (var d in dangles)
            {
                if (jumped) Settle(d);
                else Swing(d, Mathf.Min(dt, 1f / 30f));
            }
            if (lantern != null) lantern.intensity = lanternBase * (0.9f + 0.2f * Mathf.PerlinNoise(Time.time * 3.1f, seed));
        }

        // ---------- 狀態 ----------

        float PlayerDistance()
        {
            if (chief.Player == null) return float.PositiveInfinity;
            var to = chief.Player.transform.position - transform.position;
            to.y = 0f;
            return to.magnitude;
        }

        Vector3 PlayerFace() => (chief.Player.FaceAnchor != null ? chief.Player.FaceAnchor : chief.Player.CameraTarget).position;

        void UpdateMood(float distance, float dt)
        {
            // 打盹：玩家走遠一陣子才睡，走近就醒（眉毛挑一下）
            bool idle = !chief.Walking && !chief.Talking && gesture == Gesture.None;
            if (!idle || distance < dozeDistance) farSince = Time.time;
            bool sleep = Time.time - farSince > dozeDelay;
            if (!sleep && doze > 0.6f) browPop = 1f;
            doze = Mathf.MoveTowards(doze, sleep ? 1f : 0f, dt / (sleep ? 2.2f : 0.35f));
            browPop = Mathf.MoveTowards(browPop, 0f, dt / 0.9f);

            // 揮手：剛走回原位，或帶著任務時玩家走近
            bool near = distance < waveRadius;
            bool returned = wasWalking && !chief.Walking && !chief.Talking;
            wasWalking = chief.Walking;
            bool invite = near && !greeted && chief.Marker != VillageChief.QuestMarker.None;
            if (!near) greeted = false;
            if (idle && near && (returned || invite) && Time.time - lastWave > waveCooldown)
            {
                Play(Gesture.Wave, 2.4f);
                lastWave = Time.time;
                greeted = true;
            }

            if (Time.time < nextBlink) return;
            blinkAt = Time.time;
            nextBlink = Time.time + UnityEngine.Random.Range(blinkInterval.x, blinkInterval.y);
        }

        /// <summary>手勢的強度（0..1，頭尾緩進緩出）；at 是開始後幾秒。</summary>
        float GestureWeight(out float at)
        {
            at = Time.time - gestureStart;
            if (gesture == Gesture.None) return 0f;
            bool cut = chief.Walking || (gesture != Gesture.Wave && !chief.Talking);
            if (at >= gestureTime || cut)
            {
                gesture = Gesture.None;
                return 0f;
            }
            return Mathf.SmoothStep(0f, 1f, at / 0.28f) * Mathf.SmoothStep(0f, 1f, (gestureTime - at) / 0.38f);
        }

        // ---------- 姿勢 ----------

        void PoseBody(float hold, float at, float dt)
        {
            float cycle = phase * Mathf.PI * 2f, swing = Mathf.Sin(cycle) * walk;
            legs[0].localRotation = Quaternion.Euler(-swing * legSwing, 0f, 0f);
            legs[1].localRotation = Quaternion.Euler(swing * legSwing, 0f, 0f);
            model.localPosition = Vector3.up * (Mathf.Abs(Mathf.Cos(cycle)) * hop * walk);

            float breath = Mathf.Sin(Time.time * (doze > 0.5f ? 1.3f : 1.9f) + seed);
            float thump = gesture == Gesture.Thump ? Thump(at) : 0f;
            torso.localPosition = torsoRest + Vector3.up * (breath * 0.006f - Mathf.Max(0f, -thump) * 0.02f);
            torso.localRotation = Quaternion.Euler(
                walk * waddle.y + breath * 0.7f + doze * 4f - thump * 3f,
                swing * 5f,
                -swing * waddle.x + Mathf.Sin(Time.time * 0.6f + seed) * 0.8f * (1f - walk));

            // 手杖：走路時提起、往前拄；驚嘆時提起來敲地
            float stroke = Mathf.Cos(cycle) * walk, lift = Mathf.Max(0f, Mathf.Sin(cycle)) * walk;
            staff.localPosition = staffRest + new Vector3(0f, lift * staffSwing.y + Mathf.Max(0f, thump) * 0.16f, stroke * staffSwing.x);
            staff.localRotation = Quaternion.Euler(stroke * 9f, 0f, Mathf.Sin(Time.time * 0.6f + seed) * 0.5f);
        }

        /// <summary>敲手杖的曲線：提起（正值）→ 0.42 秒落地 → 一小下反彈（負值是蹲一下）。</summary>
        static float Thump(float at)
        {
            if (at < 0.3f) return Mathf.SmoothStep(0f, 1f, at / 0.3f);
            if (at < 0.42f) return 1f - Mathf.Pow((at - 0.3f) / 0.12f, 2f);
            return -Mathf.Exp(-(at - 0.42f) * 9f) * Mathf.Cos((at - 0.42f) * 18f);
        }

        void PoseHead(float distance, float hold, float at, float dt)
        {
            // 看玩家；看不到（背後、太遠）時慢慢左右張望
            var want = new Vector2((Mathf.PerlinNoise(Time.time * 0.13f, seed) - 0.5f) * 44f, (Mathf.PerlinNoise(seed, Time.time * 0.17f) - 0.5f) * 8f) * (1f - walk);
            if (distance < lookRadius && walk < 0.5f && doze < 0.3f)
            {
                var to = Quaternion.Inverse(transform.rotation) * (PlayerFace() - head.position);
                float yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                if (Mathf.Abs(yaw) < 110f)
                    want = new Vector2(Mathf.Clamp(yaw, -lookLimit.x, lookLimit.x),
                        Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -lookLimit.y, lookLimit.y));
            }
            want *= 1f - doze;
            look = Vector2.Lerp(look, want, 1f - Mathf.Exp(-lookSharpness * dt));

            float nod = 0f, tilt = 0f;
            if (gesture == Gesture.Nod) nod = Mathf.Sin(at * 7f) * 7f * hold;
            if (gesture == Gesture.StrokeBeard) tilt = 8f * hold;
            if (gesture == Gesture.Wave) tilt = -6f * hold;
            if (typing) nod += Mathf.Sin(Time.time * 5.3f) * 1.6f;
            // 打盹：頭慢慢往下掉、猛然抬一下又睡著
            float drowse = Mathf.Repeat(Time.time * 0.14f + seed, 1f);
            float droop = doze * dozeNod * (0.55f + 0.45f * Mathf.SmoothStep(0f, 1f, drowse / 0.86f) * (1f - Mathf.SmoothStep(0f, 1f, (drowse - 0.86f) / 0.05f)));
            head.localRotation = Quaternion.Euler(look.y + nod + droop - walk * waddle.y * 0.7f, look.x, tilt + Mathf.Sin(phase * Mathf.PI * 2f) * 3f * walk);

            float open = typing ? (Mathf.Abs(Mathf.Sin(Time.time * 11f)) * 0.6f + Mathf.PerlinNoise(Time.time * 9f, seed) * 0.6f) * talkJaw
                : gesture == Gesture.Wave ? hold * talkJaw * 0.5f : 0f;
            jawAngle = Mathf.Lerp(jawAngle, open, 1f - Mathf.Exp(-22f * dt));
            jaw.localRotation = Quaternion.Euler(jawAngle, 0f, 0f);

            float blink = 1f - Mathf.Abs((Time.time - blinkAt) / blinkTime * 2f - 1f);
            float lid = Mathf.Max(Mathf.Clamp01(blink), doze);
            foreach (var l in lids) l.localScale = lid < 0.08f ? Vector3.zero : new Vector3(1f, lid, 1f); // 張開時整片收掉，不留一條線
            for (int i = 0; i < brows.Length; i++)
            {
                float side = i == 0 ? -1f : 1f;
                brows[i].localPosition = browRest[i] + Vector3.up * (browPop * 0.028f - doze * 0.008f + (typing ? Mathf.PerlinNoise(Time.time * 1.8f, seed + 3f) * 0.014f : 0f));
                brows[i].localRotation = Quaternion.Euler(0f, 0f, side * (browPop * 9f - doze * 7f));
            }
        }

        void PoseLeftArm(float hold, float at)
        {
            Vector3 upper = armUpperRest, fore = armForeRest;
            switch (gesture)
            {
                case Gesture.Explain:
                    (upper, fore) = ExplainArm;
                    fore += new Vector3(Mathf.Sin(at * 4.2f) * 0.22f, Mathf.Sin(at * 5.6f) * 0.12f, 0f);
                    break;
                case Gesture.StrokeBeard: // 摸著鬍子往下順
                    (upper, fore) = BeardArm;
                    fore += Vector3.down * (Mathf.Repeat(at, 1.1f) / 1.1f * 0.85f);
                    break;
                case Gesture.Point:
                    (upper, fore) = PointArm;
                    fore += Vector3.up * (Mathf.Sin(at * 6f) * 0.1f);
                    break;
                case Gesture.Wave:
                    (upper, fore) = WaveArm;
                    fore += Vector3.right * (Mathf.Sin(at * 13f) * 0.55f);
                    break;
            }
            float swing = Mathf.Sin(phase * Mathf.PI * 2f) * walk * 16f;
            var shoulder = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(armUpperRest, upper.normalized), hold) * Quaternion.Euler(swing, 0f, 0f);
            var forearm = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(armForeRest, fore.normalized), hold);
            armLeft.localRotation = shoulder;
            foreLeft.localRotation = Quaternion.Inverse(shoulder) * forearm * Quaternion.Euler(swing, 0f, 0f);
        }

        // 右臂從肩膀指向手杖上的手，距離變了就稍微伸縮
        void PoseRightArm()
        {
            var span = torso.InverseTransformPoint(staff.position) - armRight.localPosition;
            armRight.localRotation = Quaternion.FromToRotation(armRightSpan, span);
            armRight.localScale = Vector3.one * Mathf.Clamp(span.magnitude / armRightSpan.magnitude, 0.85f, 1.2f);
        }

        // ---------- 會晃的東西 ----------

        Vector3 RestTip(Dangle d, out Quaternion rotation)
        {
            rotation = d.bone.parent.rotation * d.rest;
            float length = d.tip.magnitude;
            var direction = Vector3.Slerp(rotation * d.tip / length, Vector3.down, d.gravity);
            float t = Time.time * 1.3f;
            var breeze = new Vector3(Mathf.PerlinNoise(t, d.tip.x * 5f + seed) - 0.5f, 0f, Mathf.PerlinNoise(d.tip.z * 5f + seed, t) - 0.5f) * (2f * d.wind);
            return d.bone.position + direction * length + breeze;
        }

        void Settle(Dangle d)
        {
            if (d.bone == null) return;
            d.position = RestTip(d, out _);
            d.velocity = Vector3.zero;
        }

        void Swing(Dangle d, float dt)
        {
            var target = RestTip(d, out var rotation);
            d.velocity += ((target - d.position) * d.stiffness - d.velocity * d.damping) * dt;
            d.position += d.velocity * dt;
            if (d.inward != Vector3.zero)
            {
                var inward = d.bone.parent.TransformDirection(d.inward);
                float into = Vector3.Dot(d.position - target, inward) - d.inwardLimit;
                if (into > 0f) d.position -= inward * into;
            }
            var pivot = d.bone.position;
            var offset = d.position - pivot;
            d.position = pivot + offset.normalized * d.tip.magnitude;
            d.bone.rotation = Quaternion.FromToRotation(rotation * d.tip, offset) * rotation;
        }
    }
}
