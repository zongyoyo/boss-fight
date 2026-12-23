using UnityEngine;

namespace BossFight.Hazards
{
    /// <summary>
    /// 競技場外圍的召喚石柱：柱上的字與照在柱腳的光跟著魔法陣走——法陣外圈一段段點亮時石柱一根根亮起，
    /// 顏色、脈動與閃爍都跟法陣一樣（第二階段一起變紅）。純視覺，沒有判定。
    /// </summary>
    public class RitualStones : MonoBehaviour
    {
        [SerializeField] MagicCircle circle;
        [Tooltip("柱上的字，照點亮的順序")]
        [SerializeField] Renderer[] glows = new Renderer[0];
        [Tooltip("柱腳的光，跟 glows 同一個順序")]
        [SerializeField] Light[] lights = new Light[0];
        [Tooltip("字的亮度（乘在法陣顏色上）")]
        [Min(0f)] [SerializeField] float glowStrength = 3f;
        [Tooltip("還沒點亮時留下的亮度比例")]
        [Range(0f, 1f)] [SerializeField] float idleGlow = 0.05f;
        [Tooltip("柱腳光的亮度")]
        [Min(0f)] [SerializeField] float lightIntensity = 4f;

        static readonly int ColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;

        void Awake() => block = new MaterialPropertyBlock();

        void LateUpdate()
        {
            if (circle == null) return;
            Color color = circle.CurrentColor;
            float brightness = circle.Brightness;
            for (int i = 0; i < glows.Length; i++)
            {
                float on = Mathf.Clamp01(circle.SegmentProgress * glows.Length - i);
                float level = Mathf.Lerp(idleGlow, 1f, on);
                if (glows[i] != null)
                {
                    var c = color * (glowStrength * level * (on > 0f ? brightness : 1f));
                    c.a = 1f;
                    block.SetColor(ColorId, c);
                    glows[i].SetPropertyBlock(block);
                }
                if (i >= lights.Length || lights[i] == null) continue;
                lights[i].color = color;
                lights[i].intensity = lightIntensity * on * brightness;
                lights[i].enabled = on > 0f;
            }
        }
    }
}
