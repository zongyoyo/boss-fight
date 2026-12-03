using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 慢慢脈動的發光（狂戰貓場景的熔岩裂痕）：用 MaterialPropertyBlock 改 renderers 的 _BaseColor = 顏色 × (1 ± amount)。
    /// 每個 renderer 有自己的顏色與相位。純視覺，跟著遊戲時間（暫停時停住）。數值是 BerserkerCatSceneryBuilder 照 LavaSummitData 寫進來的。
    /// SetFade（墜月期間由 BerserkerCatFinisherStage 呼叫）：0 = 照常，1 = 熄掉（顏色壓到黑、renderer 關掉、particles 不再噴新的）。
    /// </summary>
    [DisallowMultipleComponent]
    public class GlowPulse : MonoBehaviour
    {
        [SerializeField] Renderer[] renderers = new Renderer[0];
        [ColorUsage(false, true)] [SerializeField] Color[] colors = new Color[0];
        [Tooltip("每秒幾下")]
        [Min(0f)] [SerializeField] float rate = 0.35f;
        [Tooltip("亮度 ±比例")]
        [Range(0f, 1f)] [SerializeField] float amount = 0.3f;
        [Tooltip("熄掉時一起停的粒子（火星）")]
        [SerializeField] ParticleSystem[] particles = new ParticleSystem[0];

        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        float fade;

        public float Fade => fade;

        void Awake() => block = new MaterialPropertyBlock();

        /// <summary>0 = 照常發光，1 = 完全熄掉。</summary>
        public void SetFade(float value)
        {
            value = Mathf.Clamp01(value);
            bool wasEmitting = fade < 0.5f;
            fade = value;
            bool emitting = fade < 0.5f;
            if (wasEmitting == emitting) return;
            foreach (var p in particles)
            {
                if (p == null) continue;
                var emission = p.emission;
                emission.enabled = emitting;
            }
        }

        void Update()
        {
            float t = Time.time * rate * Mathf.PI * 2f;
            float keep = 1f - fade;
            bool visible = keep > 0.001f;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (r.enabled != visible) r.enabled = visible;
                if (!visible) continue;
                // 兩個頻率疊在一起，不會整片同步一亮一暗
                float wave = 0.65f * Mathf.Sin(t + i * 1.7f) + 0.35f * Mathf.Sin(t * 2.3f + i * 0.9f);
                var color = i < colors.Length ? colors[i] : Color.white;
                block.SetColor(ColorId, color * ((1f + amount * wave) * keep * keep));
                r.SetPropertyBlock(block);
            }
        }
    }
}
