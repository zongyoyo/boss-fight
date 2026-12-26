using System;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// OIIA 貓的四隻腳：踩在世界座標的地上不動，離該站的位置太遠才抬腳跨一步；對角的兩隻一組輪流走（左前右後、右前左後），
    /// 所以走位、原地轉身、踏步都看得到腳在換，不會滑。跳起來、旋轉時不踩地，直接跟著姿勢。只管外觀，全是視覺參數。
    /// 順序：左前、右前、左後、右後。
    /// </summary>
    [Serializable]
    public class OiiaCatFeet
    {
        public const int Count = 4;

        [Tooltip("站著時腳離該站的位置多遠才跨一步（m），以及每 1 m/s 多容許多少、最多多少")]
        [Min(0.01f)] public float slack = 0.17f;
        [Min(0f)] public float slackPerSpeed = 0.09f;
        [Min(0.01f)] public float slackMax = 0.62f;
        [Tooltip("身體轉了幾度才換腳")]
        [Min(1f)] public float turnSlack = 26f;
        [Tooltip("跨一步的時間（秒）：站著時、最快時")]
        [Min(0.01f)] public float stepTime = 0.2f;
        [Min(0.01f)] public float stepTimeMin = 0.085f;
        [Tooltip("抬腳的高度：基本、每跨 1 m 多抬多少、最高（m）")]
        [Min(0f)] public float lift = 0.09f;
        [Min(0f)] public float liftPerMeter = 0.22f;
        [Min(0f)] public float liftMax = 0.35f;
        [Tooltip("腳最多落後該站的位置多遠（m），再遠就被拖著走")]
        [Min(0.1f)] public float reach = 1f;

        public struct Foot
        {
            /// <summary>地面上的位置（世界座標）與朝向（度）。</summary>
            public Vector3 position;
            public float yaw;
            /// <summary>跨步中抬起的高度（m）。</summary>
            public float raised;
            internal bool stepping;
            internal float progress, time, height, fromYaw;
            internal Vector3 from;
        }

        readonly Foot[] feet = new Foot[Count];
        bool placed;

        public Foot this[int i] => feet[i];

        /// <summary>忘掉目前踩的位置（瞬移後直接站好）。</summary>
        public void Reset() => placed = false;

        /// <param name="planted">踩地；false = 直接跟著姿勢（空中、旋轉）。</param>
        /// <param name="lifted">這隻腳的姿勢本來就抬著（舉爪）：不踩地。</param>
        /// <param name="hurry">一步最多花多少時間（往前踏的招式要在踏完前踩到）。</param>
        public void Tick(float dt, Vector3[] home, float yaw, Vector3 velocity, bool planted, bool[] lifted, float hurry)
        {
            velocity.y = 0f;
            if (!placed || !planted)
            {
                for (int i = 0; i < Count; i++) feet[i] = new Foot { position = home[i], yaw = yaw };
                placed = true;
                return;
            }
            // 落後比較多的那一組先跨
            bool second = Mathf.Max(Off(1, home), Off(2, home)) > Mathf.Max(Off(0, home), Off(3, home));
            Pair(second ? 1 : 0, second ? 2 : 3, home, yaw, velocity, lifted, hurry, dt);
            Pair(second ? 0 : 1, second ? 3 : 2, home, yaw, velocity, lifted, hurry, dt);
        }

        float Off(int i, Vector3[] home) => new Vector2(home[i].x - feet[i].position.x, home[i].z - feet[i].position.z).magnitude;

        bool Busy(int i) => feet[i].stepping && feet[i].progress < 0.6f;

        void Pair(int a, int b, Vector3[] home, float yaw, Vector3 velocity, bool[] lifted, float hurry, float dt)
        {
            float speed = velocity.magnitude, allowed = Mathf.Min(slackMax, slack + slackPerSpeed * speed);
            float far = Mathf.Max(lifted[a] ? 0f : Off(a, home), lifted[b] ? 0f : Off(b, home));
            bool turned = Mathf.Abs(Mathf.DeltaAngle(feet[a].yaw, yaw)) > turnSlack || Mathf.Abs(Mathf.DeltaAngle(feet[b].yaw, yaw)) > turnSlack;
            // a 是 0 或 1，另一組就是 (1, 2) 或 (0, 3)
            bool free = !Busy(a == 0 ? 1 : 0) && !Busy(a == 0 ? 2 : 3);
            bool go = (far > allowed || turned) && (free || far > allowed * 2.6f);
            Step(a, home[a], yaw, velocity, allowed, lifted[a], go, hurry, dt);
            Step(b, home[b], yaw, velocity, allowed, lifted[b], go, hurry, dt);
        }

        void Step(int i, Vector3 home, float yaw, Vector3 velocity, float allowed, bool lifted, bool go, float hurry, float dt)
        {
            ref Foot f = ref feet[i];
            if (lifted)
            {
                float k = 1f - Mathf.Exp(-22f * dt);
                f.stepping = false;
                f.raised = 0f;
                f.position = Vector3.Lerp(f.position, home, k);
                f.yaw = Mathf.LerpAngle(f.yaw, yaw, k);
                return;
            }
            float speed = velocity.magnitude, off = new Vector2(home.x - f.position.x, home.z - f.position.z).magnitude;
            if (go && !f.stepping && (off > allowed * 0.3f || Mathf.Abs(Mathf.DeltaAngle(f.yaw, yaw)) > turnSlack * 0.5f))
            {
                f.stepping = true;
                f.progress = 0f;
                f.from = f.position;
                f.fromYaw = f.yaw;
                f.time = Mathf.Clamp(stepTime / (1f + speed * 0.28f), stepTimeMin, Mathf.Max(stepTimeMin, hurry));
                f.height = Mathf.Min(liftMax, lift + liftPerMeter * off);
            }
            if (f.stepping)
            {
                f.progress += dt / f.time;
                float u = Mathf.Clamp01(f.progress);
                // 落點往移動方向多跨一點，踩下去之後身體才會從腳上面經過
                Vector3 land = home + velocity * (f.time * (1f - u)) + (speed > 0.1f ? velocity / speed * (allowed * 0.8f) : Vector3.zero);
                f.position = Vector3.Lerp(f.from, land, u * u * (3f - 2f * u));
                f.yaw = Mathf.LerpAngle(f.fromYaw, yaw, u);
                f.raised = Mathf.Sin(u * Mathf.PI) * f.height;
                if (u >= 1f) f.stepping = false;
                return;
            }
            f.raised = 0f;
            if (off > reach) f.position = Vector3.MoveTowards(f.position, new Vector3(home.x, f.position.y, home.z), off - reach);
        }
    }
}
