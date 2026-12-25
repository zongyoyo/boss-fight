using System;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 有阻尼的彈簧走一步（解析解，跟幀率無關）：從目前的位置與速度往目標靠，帶著原本的速度衝過頭再收回來。
    /// 狂戰貓的姿勢、刀、尾巴都用它，動作才有起步、慣性與收勢，不會瞬間到位後定格。
    /// </summary>
    public readonly struct BerserkerCatSpring
    {
        readonly float pp, pv, vp, vv;

        /// <param name="rate">快慢（每秒弧度）；約 3.4 / rate 秒到位。</param>
        /// <param name="damping">阻尼比：1 = 不會衝過頭，越小晃越多。</param>
        public BerserkerCatSpring(float rate, float damping, float dt)
        {
            rate = Mathf.Max(0.01f, rate);
            damping = Mathf.Clamp(damping, 0.05f, 0.98f); // 解析解只寫了欠阻尼
            float decay = rate * damping, swing = rate * Mathf.Sqrt(1f - damping * damping);
            float e = Mathf.Exp(-decay * dt), c = e * Mathf.Cos(swing * dt), s = e * Mathf.Sin(swing * dt) / swing;
            pp = c + decay * s;
            pv = s;
            vp = -s * (swing * swing + decay * decay);
            vv = c - decay * s;
        }

        public void Step(ref float x, ref float v, float target)
        {
            float d = x - target;
            x = target + d * pp + v * pv;
            v = d * vp + v * vv;
        }

        public void Step(ref Vector2 x, ref Vector2 v, Vector2 target)
        {
            Vector2 d = x - target;
            x = target + d * pp + v * pv;
            v = d * vp + v * vv;
        }

        public void Step(ref Vector3 x, ref Vector3 v, Vector3 target)
        {
            Vector3 d = x - target;
            x = target + d * pp + v * pv;
            v = d * vp + v * vv;
        }

        /// <summary>轉向的彈簧；spin 是角速度（每秒弧度，沿轉軸）。</summary>
        public void Step(ref Quaternion x, ref Vector3 spin, Quaternion target)
        {
            Vector3 d = Turn(target, x);
            x = Rotation(d * pp + spin * pv) * target;
            spin = d * vp + spin * vv;
        }

        /// <summary>從 from 轉到 to 的最短旋轉（轉軸 × 弧度）。</summary>
        public static Vector3 Turn(Quaternion from, Quaternion to)
        {
            Quaternion q = to * Quaternion.Inverse(from);
            if (q.w < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
            var axis = new Vector3(q.x, q.y, q.z);
            float sin = axis.magnitude;
            return sin < 1e-6f ? Vector3.zero : axis * (2f * Mathf.Atan2(sin, q.w) / sin);
        }

        static Quaternion Rotation(Vector3 turn)
        {
            float angle = turn.magnitude;
            return angle < 1e-6f ? Quaternion.identity : Quaternion.AngleAxis(angle * Mathf.Rad2Deg, turn / angle);
        }
    }

    /// <summary>
    /// 狂戰貓的雙腳：踩在世界座標的地上不動，離該站的位置太遠才抬腳跨一步（移動越快步子越大、越急），所以走位、踏步、轉身、換姿勢都看得到腳在動，不會滑。
    /// 跳起來、整圈旋轉這類時候不踩地，直接跟著姿勢。只管外觀，全是視覺參數。
    /// </summary>
    [Serializable]
    public class BerserkerCatFeet
    {
        [Tooltip("站著時腳離該站的位置多遠才跨一步（m），以及每 1 m/s 多容許多少、最多多少")]
        [Min(0.01f)] public float slack = 0.15f;
        [Min(0f)] public float slackPerSpeed = 0.1f;
        [Min(0.01f)] public float slackMax = 0.55f;
        [Tooltip("身體轉了幾度才換腳")]
        [Min(1f)] public float turnSlack = 24f;
        [Tooltip("跨一步的時間（秒）：站著時、最快時")]
        [Min(0.01f)] public float stepTime = 0.24f;
        [Min(0.01f)] public float stepTimeMin = 0.09f;
        [Tooltip("抬腳的高度：基本、每跨 1 m 多抬多少、最高（m）")]
        [Min(0f)] public float lift = 0.07f;
        [Min(0f)] public float liftPerMeter = 0.2f;
        [Min(0f)] public float liftMax = 0.3f;
        [Tooltip("腳最多落後該站的位置多遠（m），再遠就被拖著走")]
        [Min(0.1f)] public float reach = 0.85f;

        public struct Foot
        {
            /// <summary>地面上的位置（世界座標，y 不用）與朝向（度）。</summary>
            public Vector3 position;
            public float yaw;
            /// <summary>跨步中抬起的高度（m）。</summary>
            public float raised;
            public bool stepping;
            internal float progress, time, height, fromYaw;
            internal Vector3 from;
        }

        Foot left, right;
        bool placed;

        public Foot Left => left;
        public Foot Right => right;
        /// <summary>這一幀踩下去的那一步抬了多高（0 = 沒有腳落地）。</summary>
        public float Landed { get; private set; }

        /// <summary>忘掉目前踩的位置（瞬移後直接站好）。</summary>
        public void Reset() => placed = false;

        /// <param name="planted">雙腳踩地；false = 直接跟著姿勢（空中、旋轉）。</param>
        /// <param name="liftedL">左腳的姿勢本來就抬著（踢腿）：不踩地。</param>
        /// <param name="hurry">一步最多花多少時間（揮刀時要在出手前踩到）。</param>
        public void Tick(float dt, Vector3 homeL, Vector3 homeR, float yaw, Vector3 velocity, bool planted, bool liftedL, bool liftedR, float hurry)
        {
            Landed = 0f;
            velocity.y = 0f;
            if (!placed || !planted)
            {
                Free(ref left, homeL, yaw);
                Free(ref right, homeR, yaw);
                placed = true;
                return;
            }
            // 離得比較遠的那隻腳先跨
            if (Off(left, homeL) >= Off(right, homeR))
            {
                Step(ref left, right, homeL, yaw, velocity, liftedL, hurry, dt);
                Step(ref right, left, homeR, yaw, velocity, liftedR, hurry, dt);
            }
            else
            {
                Step(ref right, left, homeR, yaw, velocity, liftedR, hurry, dt);
                Step(ref left, right, homeL, yaw, velocity, liftedL, hurry, dt);
            }
        }

        static float Off(in Foot f, Vector3 home) => new Vector2(home.x - f.position.x, home.z - f.position.z).magnitude;

        static void Free(ref Foot f, Vector3 home, float yaw)
        {
            f = new Foot { position = home, yaw = yaw };
        }

        void Step(ref Foot f, in Foot other, Vector3 home, float yaw, Vector3 velocity, bool lifted, float hurry, float dt)
        {
            if (lifted)
            {
                f.stepping = false;
                f.raised = 0f;
                float k = 1f - Mathf.Exp(-22f * dt);
                f.position = Vector3.Lerp(f.position, home, k);
                f.yaw = Mathf.LerpAngle(f.yaw, yaw, k);
                return;
            }
            float speed = velocity.magnitude, allowed = Mathf.Min(slackMax, slack + slackPerSpeed * speed), off = Off(f, home);
            if (!f.stepping && (off > allowed || Mathf.Abs(Mathf.DeltaAngle(f.yaw, yaw)) > turnSlack) &&
                (!other.stepping || other.progress > 0.55f || off > allowed * 3f))
            {
                f.stepping = true;
                f.progress = 0f;
                f.from = f.position;
                f.fromYaw = f.yaw;
                f.time = Mathf.Clamp(stepTime / (1f + speed * 0.3f), stepTimeMin, Mathf.Max(stepTimeMin, hurry));
                f.height = Mathf.Min(liftMax, lift + liftPerMeter * off);
            }
            if (f.stepping)
            {
                f.progress += dt / f.time;
                float u = Mathf.Clamp01(f.progress);
                // 落點往移動方向多跨一點，踩下去之後身體才會從腳上面經過
                Vector3 land = home + velocity * (f.time * (1f - u)) + (speed > 0.1f ? velocity / speed * (allowed * 0.7f) : Vector3.zero);
                f.position = Vector3.Lerp(f.from, land, u * u * (3f - 2f * u));
                f.yaw = Mathf.LerpAngle(f.fromYaw, yaw, u);
                f.raised = Mathf.Sin(u * Mathf.PI) * f.height;
                if (u < 1f) return;
                f.stepping = false;
                f.raised = 0f;
                Landed = Mathf.Max(Landed, f.height);
                return;
            }
            f.raised = 0f;
            if (off > reach) f.position = Vector3.MoveTowards(f.position, new Vector3(home.x, f.position.y, home.z), off - reach);
        }
    }
}
