using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓的刀的外觀，掛在 SwordModel 上（手上的刀；場上的刀與刀月是它的複本，各有一份）。純視覺，判定範圍與招式都不變。
    /// 平常是鐵刀；第二階段覺醒：鐵刀的裂紋先亮起來 → 鐵殼炸開，露出裡面的一彎血月刃，碎鐵片浮在刀背旁邊、刀身冒火星。
    /// </summary>
    public class BerserkerCatBlade : MonoBehaviour
    {
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [Tooltip("現在是不是覺醒的樣子（刀月的複本在 Prefab 裡就開著）")]
        [SerializeField] bool awakened;
        [Tooltip("平常的鐵刀身（炸開後關掉）")]
        [SerializeField] GameObject[] ironParts = new GameObject[0];
        [Tooltip("炸開前在鐵刀上亮起來的裂紋")]
        [SerializeField] Renderer cracks;
        [Tooltip("覺醒後的血月刃（刀身、發光的部分、碎鐵片）")]
        [SerializeField] GameObject[] moonParts = new GameObject[0];
        [Tooltip("最亮的刃口與銘文")]
        [SerializeField] Renderer glow;
        [Tooltip("刃口內側比較暗的熱區與裂紋")]
        [SerializeField] Renderer heat;
        [Tooltip("浮在刀背旁邊的碎鐵片")]
        [SerializeField] Transform[] shards = new Transform[0];
        [Tooltip("刀身冒的火星（世界座標，揮刀時留在後面）")]
        [SerializeField] ParticleSystem embers;

        [Header("刀光")]
        [Tooltip("鐵刀的刀光")]
        [SerializeField] TimedFx[] ironFx = new TimedFx[0];
        [Tooltip("覺醒後換成的刀光（順序對應上面那一排）")]
        [SerializeField] TimedFx[] moonFx = new TimedFx[0];

        [Header("覺醒的時間")]
        [Tooltip("裂紋亮起到炸開的秒數")]
        [SerializeField] [Min(0f)] float crackTime = 0.35f;
        [Tooltip("炸開後碎鐵片飛出去再收回來、光慢慢降下來的秒數")]
        [SerializeField] [Min(0.01f)] float burstTime = 0.5f;
        [Tooltip("炸開那一刻碎鐵片多飛出去多遠 (m) 與光亮幾倍")]
        [SerializeField] [Min(0f)] float burstDistance = 0.45f;
        [SerializeField] [Min(1f)] float burstGlow = 3f;
        [Tooltip("炸開時一次噴出的火星數量")]
        [SerializeField] [Min(0)] int burstEmbers = 45;

        [Header("光")]
        [ColorUsage(true, true)] [SerializeField] Color crackColor = new Color(3.4f, 0.17f, 0.15f, 1f);
        [ColorUsage(true, true)] [SerializeField] Color glowColor = new Color(3.4f, 0.17f, 0.15f, 1f);
        [ColorUsage(true, true)] [SerializeField] Color heatColor = new Color(0.8f, 0.01f, 0.05f, 1f);
        [Tooltip("光脈動的幅度（0 = 不動）與每秒幾次")]
        [SerializeField] [Range(0f, 1f)] float pulse = 0.25f;
        [SerializeField] [Min(0f)] float pulseRate = 1.2f;

        [Header("碎鐵片飄浮")]
        [SerializeField] [Min(0f)] float floatDistance = 0.035f;
        [SerializeField] [Min(0f)] float floatAngle = 7f;
        [SerializeField] [Min(0f)] float floatRate = 0.55f;

        MaterialPropertyBlock block;
        Vector3[] homes;
        Quaternion[] turns;
        float timer; // 覺醒開始後過了幾秒
        bool burst;

        /// <summary>已經（或正在）覺醒。</summary>
        public bool Awakened => awakened;

        /// <summary>這把刀現在揮出來的刀光：覺醒後換成對應的血月刀光，沒有對應的照原本的。</summary>
        public TimedFx Fx(TimedFx prefab)
        {
            if (!awakened) return prefab;
            int i = System.Array.IndexOf(ironFx, prefab);
            return i >= 0 && i < moonFx.Length && moonFx[i] != null ? moonFx[i] : prefab;
        }

        void Awake() => Refresh(true);

        /// <summary>切換覺醒的樣子；immediate 時沒有炸開的過程。已經是那個樣子時不重來。</summary>
        public void SetAwakened(bool on, bool immediate = false)
        {
            if (awakened == on && !(immediate && on)) return;
            awakened = on;
            Refresh(immediate || !on || !isActiveAndEnabled);
        }

        void Refresh(bool immediate)
        {
            if (homes == null || homes.Length != shards.Length)
            {
                homes = new Vector3[shards.Length];
                turns = new Quaternion[shards.Length];
                for (int i = 0; i < shards.Length; i++)
                {
                    if (shards[i] == null) continue;
                    homes[i] = shards[i].localPosition;
                    turns[i] = shards[i].localRotation;
                }
            }
            timer = immediate ? crackTime + burstTime : 0f;
            burst = awakened && immediate;
            Show(burst);
            if (cracks != null) cracks.gameObject.SetActive(awakened && !burst);
            Paint();
        }

        void Show(bool moon)
        {
            foreach (var g in ironParts)
            {
                if (g != null) g.SetActive(!moon);
            }
            foreach (var g in moonParts)
            {
                if (g != null) g.SetActive(moon);
            }
            if (embers != null) embers.gameObject.SetActive(moon);
        }

        void Update()
        {
            if (!awakened) return;
            timer += Time.deltaTime;
            if (!burst && timer >= crackTime)
            {
                burst = true;
                Show(true);
                if (cracks != null) cracks.gameObject.SetActive(false);
                if (embers != null) embers.Emit(burstEmbers);
            }
            Paint();
        }

        void Paint()
        {
            if (!awakened) return;
            float beat = 1f - pulse * (0.5f + 0.5f * Mathf.Sin(Time.time * pulseRate * Mathf.PI * 2f));
            if (!burst)
            {
                Tint(cracks, crackColor * Mathf.Clamp01(timer / Mathf.Max(0.01f, crackTime)));
                return;
            }
            float left = 1f - Mathf.Clamp01((timer - crackTime) / burstTime); // 炸開那一刻是 1，慢慢退到 0
            float flash = Mathf.Lerp(beat, burstGlow, left * left);
            Tint(glow, glowColor * flash);
            Tint(heat, heatColor * flash);
            // 碎鐵片：從刀身的位置炸出去再收回來，之後各自慢慢浮動
            float fly = Mathf.Sin(left * Mathf.PI * 0.9f) * burstDistance;
            for (int i = 0; i < shards.Length && i < homes.Length; i++)
            {
                if (shards[i] == null) continue;
                float phase = Time.time * floatRate * Mathf.PI * 2f + i * 1.7f;
                Vector3 bob = new Vector3(Mathf.Sin(phase * 0.8f), Mathf.Sin(phase), Mathf.Cos(phase * 0.7f)) * floatDistance;
                Vector3 away = new Vector3(i % 2 == 0 ? 0.5f : -0.5f, 0.35f, -1f).normalized * fly; // +Z 是刃口，往刀背那側飛
                shards[i].localPosition = homes[i] + bob + away;
                shards[i].localRotation = turns[i] * Quaternion.Euler(Mathf.Sin(phase) * floatAngle + fly * 220f, Mathf.Cos(phase * 0.6f) * floatAngle, 0f);
            }
        }

        void Tint(Renderer r, Color c)
        {
            if (r == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor(EmissionId, c);
            r.SetPropertyBlock(block);
        }
    }
}
