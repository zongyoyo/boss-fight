using UnityEngine;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 序章聖地的氣氛（純視覺，沒有判定）：教學時有陽光光束、花粉、蝴蝶，石碑的字是暗的；
    /// 天色轉暗（守衛醒來）時光束、花粉、蝴蝶淡掉，換成枯葉與火星，石碑的字亮起跟守衛符文一樣的光。
    /// 進度由 PrologueCinematicStage 的 Darkness 給；物件與接線由 PrologueSceneryBuilder 建立。
    /// </summary>
    public class GroveAmbience : MonoBehaviour
    {
        [Tooltip("石碑上的字（SM_GroveStone_*_Glow）")]
        [SerializeField] Renderer[] runes = new Renderer[0];
        [Tooltip("教學時才有的粒子（花粉）")]
        [SerializeField] ParticleSystem[] dayParticles = new ParticleSystem[0];
        [Tooltip("守衛戰時才有的粒子（枯葉、火星）")]
        [SerializeField] ParticleSystem[] nightParticles = new ParticleSystem[0];
        [Tooltip("陽光光束")]
        [SerializeField] LineRenderer[] beams = new LineRenderer[0];
        [Tooltip("蝴蝶")]
        [SerializeField] Transform[] butterflies = new Transform[0];
        [Tooltip("雲的根物件（繞著場地慢慢轉）")]
        [SerializeField] Transform clouds;

        [Header("純視覺")]
        [Tooltip("石碑的字沉睡時的底色")]
        [SerializeField] Color runeAsleep = new Color(0.2f, 0.24f, 0.17f);
        [Tooltip("石碑的字醒來時的底色")]
        [SerializeField] Color runeAwake = new Color(1f, 0.36f, 0.07f);
        [Tooltip("石碑的字醒來時的發光")]
        [ColorUsage(false, true), SerializeField] Color runeGlow = new Color(3.5f, 1f, 0.15f);
        [Tooltip("石碑醒著時明暗的幅度（比例）")]
        [Range(0f, 1f), SerializeField] float runePulse = 0.25f;
        [Tooltip("石碑醒著時每秒明暗幾次")]
        [Min(0f), SerializeField] float runePulseRate = 0.35f;
        [Tooltip("光束的顏色（alpha = 最亮時的濃度）")]
        [SerializeField] Color beamColor = new Color(1f, 0.93f, 0.7f, 0.16f);
        [Tooltip("光束明暗飄動的速度")]
        [Min(0f), SerializeField] float beamDrift = 0.12f;
        [Tooltip("蝴蝶離家多遠 (m)")]
        [Min(0f), SerializeField] float butterflyRange = 2.4f;
        [Tooltip("蝴蝶飛的高度範圍 (m)")]
        [SerializeField] Vector2 butterflyHeight = new Vector2(0.5f, 1.7f);
        [Tooltip("蝴蝶飛的快慢（雜訊每秒走多遠）")]
        [Min(0f), SerializeField] float butterflySpeed = 0.16f;
        [Tooltip("雲每秒轉幾度")]
        [SerializeField] float cloudDrift = 0.12f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"), EmissionId = Shader.PropertyToID("_EmissionColor");
        MaterialPropertyBlock block;
        Vector3[] homes, scales;
        float darkness;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            homes = new Vector3[butterflies.Length];
            scales = new Vector3[butterflies.Length];
            for (int i = 0; i < butterflies.Length; i++)
            {
                homes[i] = butterflies[i].position;
                scales[i] = butterflies[i].localScale;
            }
            SetDarkness(0f);
        }

        /// <param name="value">0 = 教學的午後，1 = 守衛戰的暗紅天色。</param>
        public void SetDarkness(float value)
        {
            if (block == null) return;
            darkness = Mathf.Clamp01(value);
            bool day = darkness < 0.5f;
            foreach (var ps in dayParticles) Toggle(ps, day);
            foreach (var ps in nightParticles) Toggle(ps, !day);
            foreach (var beam in beams) beam.enabled = darkness < 1f;
            foreach (var butterfly in butterflies) butterfly.gameObject.SetActive(darkness < 1f);
        }

        static void Toggle(ParticleSystem ps, bool on)
        {
            if (on && !ps.isEmitting) ps.Play();
            else if (!on && ps.isEmitting) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        void Update()
        {
            float t = Time.time;
            float pulse = 1f - runePulse * (0.5f + 0.5f * Mathf.Sin(t * runePulseRate * Mathf.PI * 2f));
            block.SetColor(BaseColorId, Color.Lerp(runeAsleep, runeAwake, darkness));
            block.SetColor(EmissionId, runeGlow * (darkness * pulse));
            foreach (var rune in runes) rune.SetPropertyBlock(block);

            for (int i = 0; i < beams.Length; i++)
            {
                if (!beams[i].enabled) continue;
                var color = beamColor;
                color.a *= (1f - darkness) * Mathf.Lerp(0.45f, 1f, Mathf.PerlinNoise(t * beamDrift, i * 7.3f));
                beams[i].startColor = color;
                color.a *= 0.25f; // 靠近地面的那一頭淡掉
                beams[i].endColor = color;
            }
            for (int i = 0; i < butterflies.Length; i++)
            {
                if (!butterflies[i].gameObject.activeSelf) continue;
                var next = Flight(i, t * butterflySpeed);
                var ahead = Flight(i, t * butterflySpeed + 0.01f) - next;
                butterflies[i].position = next;
                if (ahead.sqrMagnitude > 0f) butterflies[i].rotation = Quaternion.LookRotation(ahead, Vector3.up);
                butterflies[i].localScale = scales[i] * (1f - darkness);
            }
            if (clouds != null) clouds.Rotate(0f, cloudDrift * Time.deltaTime, 0f, Space.World);
        }

        Vector3 Flight(int i, float s)
        {
            float seed = i * 13.7f;
            return homes[i] + new Vector3((Mathf.PerlinNoise(s, seed) - 0.5f) * 2f * butterflyRange,
                Mathf.Lerp(butterflyHeight.x, butterflyHeight.y, Mathf.PerlinNoise(s * 2f, seed + 3f)) + Mathf.Sin(s * 40f + seed) * 0.05f,
                (Mathf.PerlinNoise(s, seed + 6f) - 0.5f) * 2f * butterflyRange);
        }
    }
}
