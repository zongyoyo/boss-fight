using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 重刃刀柄尾的鈴鐺（T40，`docs/boss-berserker-cat.md`「外型」「音效提示規範」）：刀快速移動時會響；擲刃飛行時標示刀的位置。
    /// 已確認事項：鈴鐺用 3D 音效（AudioManager.PlaySfx3D，專案其他音效維持 2D）。數值（音檔、音量、3D 距離、速度門檻、間隔）在 BerserkerCatData「鈴鐺」。
    /// 手上的刀：每幀量刀尖速度（BerserkerCatPoser.SwordTip），超過 bellSpeedThreshold 而且離上次鈴響超過 bellMinInterval 就在柄尾響一次，所以斜砍、上斬這些揮刀都會自動響。
    /// 試玩回饋 1：鈴聲效果不好，預設不響；開發者模式設定頁的「狂戰貓鈴聲音效（測試）」勾了才響（GameOptions.BerserkerBellSoundOn），只關聲音，其他不變。
    /// 招式另外呼叫：Rattle（擲刃後仰的急響）、Ring（瞬刃劍氣消失時一響、場上的刀飛行時，由 BerserkerCatFieldSword 呼叫）。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatBell : MonoBehaviour
    {
        [Tooltip("狂戰貓的整體數值（鈴鐺）")]
        [SerializeField] BerserkerCatData data;
        [Tooltip("狂戰貓的姿勢（刀尖速度、鈴鐺位置）")]
        [SerializeField] BerserkerCatPoser poser;
        [Tooltip("播 3D 音效（Builder 接場景裡的 AudioManager）")]
        [SerializeField] AudioManager audioManager;
        [Tooltip("玩家設定（試玩回饋 1：開發者模式的「狂戰貓鈴聲音效（測試）」勾了才響；留空時不響）")]
        [SerializeField] GameOptions options;

        Vector3 lastTip;
        bool hasLastTip;
        float cooldown, rattleTimer, rattleNext;

        /// <summary>這一幀刀尖的速度 (m/s)（Debug 用）。</summary>
        public float TipSpeed { get; private set; }

        /// <summary>在 position 響一次鈴。</summary>
        public void Ring(Vector3 position)
        {
            if (data == null || audioManager == null || data.bellClip == null) return;
            if (options == null || !options.BerserkerBellSoundOn) return; // 試玩回饋 1：鈴聲預設關
            float pitch = 1f + Random.Range(-data.bellPitchJitter, data.bellPitchJitter);
            audioManager.PlaySfx3D(data.bellClip, position, data.bellVolume, data.bellMinDistance, data.bellMaxDistance, pitch);
        }

        /// <summary>接下來 duration 秒在柄尾每隔 bellRattleInterval 響一次（急響）。</summary>
        public void Rattle(float duration)
        {
            rattleTimer = Mathf.Max(rattleTimer, duration);
            rattleNext = 0f;
        }

        public void StopRattle() => rattleTimer = 0f;

        void OnEnable() => hasLastTip = false;

        // 姿勢在 LateUpdate 擺好：這裡讀的是上一幀擺好的刀尖，差一幀不影響聽感
        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || data == null || poser == null) return;
            cooldown -= dt;

            Vector3 tip = poser.SwordTip;
            bool held = poser.SwordInHand;
            TipSpeed = hasLastTip && held ? (tip - lastTip).magnitude / dt : 0f;
            lastTip = tip;
            hasLastTip = held;

            if (rattleTimer > 0f)
            {
                rattleTimer -= dt;
                rattleNext -= dt;
                if (rattleNext <= 0f && held)
                {
                    rattleNext = data.bellRattleInterval;
                    cooldown = data.bellMinInterval;
                    Ring(poser.BellPosition);
                }
                return;
            }
            if (held && TipSpeed >= data.bellSpeedThreshold && cooldown <= 0f)
            {
                cooldown = data.bellMinInterval;
                Ring(poser.BellPosition);
            }
        }
    }
}
