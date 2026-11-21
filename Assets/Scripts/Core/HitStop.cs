using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 畫面停頓：把 Time.timeScale 設為 0，經過指定的真實時間後還原成停頓前的值；重疊時以較晚的結束時間為準。
    /// 停頓之後可以接一段慢動作（T39 狂戰貓上斬命中擊飛：停 0.15 秒接 0.3 秒、0.3 倍速），慢動作結束才還原。
    /// 停頓長度由呼叫方從 ScriptableObject 讀（例如盾反的 PlayerStats.parryHitStop、攻擊帶的 DamageInfo.hitStop）。
    /// </summary>
    [DisallowMultipleComponent]
    public class HitStop : MonoBehaviour
    {
        /// <summary>停頓中（timeScale 0）；慢動作那一段不算。</summary>
        public bool IsStopped { get; private set; }
        /// <summary>停頓或慢動作還沒結束。</summary>
        public bool IsActive => IsStopped || slowing;

        float restoreScale = 1f;
        float endTime, slowEndTime, slowScale = 1f;
        bool slowing;

        public void Play(float duration) => Play(duration, 1f, 0f);

        /// <summary>停頓 duration 秒（真實時間），接著以 slowMotionScale 倍速跑 slowMotionTime 秒（真實時間）再還原。</summary>
        public void Play(float duration, float slowMotionScale, float slowMotionTime)
        {
            bool slow = slowMotionTime > 0f && slowMotionScale < 1f;
            if (duration <= 0f && !slow) return;

            float now = Time.unscaledTime;
            float end = now + Mathf.Max(0f, duration);
            if (!IsActive) restoreScale = Time.timeScale;
            endTime = Mathf.Max(IsStopped ? endTime : now, end);
            if (slow)
            {
                slowScale = slowing ? Mathf.Min(slowScale, slowMotionScale) : slowMotionScale;
                slowEndTime = Mathf.Max(slowing ? slowEndTime : 0f, endTime + slowMotionTime);
                slowing = true;
            }
            if (duration > 0f)
            {
                IsStopped = true;
                Time.timeScale = 0f;
            }
            else Time.timeScale = slowScale;
        }

        void Update()
        {
            float now = Time.unscaledTime;
            if (IsStopped && now >= endTime)
            {
                IsStopped = false;
                if (slowing && now < slowEndTime) Time.timeScale = slowScale;
                else Restore();
            }
            else if (!IsStopped && slowing && now >= slowEndTime) Restore();
        }

        void OnDisable()
        {
            if (IsActive) Restore();
        }

        void Restore()
        {
            Time.timeScale = restoreScale;
            IsStopped = false;
            slowing = false;
        }
    }
}
