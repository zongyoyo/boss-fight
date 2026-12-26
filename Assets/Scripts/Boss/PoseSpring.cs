using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 有阻尼的彈簧走一步（解析解，跟幀率無關）：從目前的位置與速度往目標靠，帶著原本的速度衝過頭再收回來。
    /// 兩隻貓 Boss 的姿勢、刀、尾巴都用它，動作才有起步、慣性與收勢，不會瞬間到位後定格。
    /// </summary>
    public readonly struct PoseSpring
    {
        readonly float pp, pv, vp, vv;

        /// <param name="rate">快慢（每秒弧度）；約 3.4 / rate 秒到位。</param>
        /// <param name="damping">阻尼比：1 = 不會衝過頭，越小晃越多。</param>
        public PoseSpring(float rate, float damping, float dt)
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
}
