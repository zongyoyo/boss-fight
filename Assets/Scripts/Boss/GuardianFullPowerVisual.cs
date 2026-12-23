using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 大樹守衛二階段（全力）的外觀：頭頂的葉子掉光、長出枯枝角，身上的葉子轉紅、裂縫紅光轉熾白（底色與 Emission 一起換），以及每次自損時剝落的樹皮碎片與樹皮聲（CombatFeedbackData.barkPeel）。
    /// 什麼時候進入全力由上層決定（轉階段演出的 Power cue、GuardianPhaseTwo.CompleteTransition 都會呼叫 SetFullPower，重複呼叫沒關係）。
    /// 只訂閱 BossHealth.OnSelfCost，不參與傷害。
    /// </summary>
    [RequireComponent(typeof(FeedbackEmitter))]
    public class GuardianFullPowerVisual : MonoBehaviour
    {
        [SerializeField] BossHealth health;
        [SerializeField] Renderer[] crown;
        [SerializeField] Renderer[] cracks;
        [SerializeField] ParticleSystem barkPrefab;
        [SerializeField] GuardianPoser poser;
        [Header("頭頂落葉與枯枝角")]
        [SerializeField] ParticleSystem leafFallPrefab;
        [Tooltip("一階段的樹枝與葉子：進入全力時消失")]
        [SerializeField] Transform liveAntlers;
        [SerializeField] Transform crownLeaves;
        [Tooltip("二階段的枯枝角：從樹枝的大小長到原尺寸")]
        [SerializeField] Transform deadAntlers;
        [Tooltip("葉子掉光的時間 (s)")]
        [Min(0.01f)] [SerializeField] float shedTime = 0.35f;
        [Tooltip("枯枝角長出來的時間 (s)")]
        [Min(0.01f)] [SerializeField] float growTime = 0.9f;
        [Tooltip("枯枝角剛出現時的大小（跟原本的樹枝差不多）")]
        [Range(0.1f, 1f)] [SerializeField] float growFrom = 0.5f;
        [Tooltip("全力時的樹冠顏色")]
        [SerializeField] Color crownColor = new Color(0.65f, 0.015f, 0.01f);
        [Tooltip("全力時的裂縫底色")]
        [SerializeField] Color crackColor = new Color(1f, 0.9f, 0.8f);
        [Tooltip("全力時的裂縫發光（HDR）")]
        [ColorUsage(false, true)]
        [SerializeField] Color crackEmission = new Color(2.4f, 2.1f, 1.8f);
        [Tooltip("樹皮碎片出現的高度範圍 (m)")]
        [SerializeField] Vector2 chipHeight = new Vector2(2f, 5f);
        [Tooltip("樹皮碎片離樹幹中心的距離 (m)")]
        [Min(0f)] [SerializeField] float chipRadius = 1.2f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        MaterialPropertyBlock block;
        FeedbackEmitter emitter;
        bool fullPower;
        float powerAge;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            emitter = GetComponent<FeedbackEmitter>();
        }

        void OnEnable() => health.OnSelfCost += HandleSelfCost;
        void OnDisable() => health.OnSelfCost -= HandleSelfCost;

        public void SetFullPower()
        {
            if (fullPower) return;
            fullPower = true;
            powerAge = 0f;
            liveAntlers.gameObject.SetActive(false);
            deadAntlers.gameObject.SetActive(true);
            if (leafFallPrefab != null) Instantiate(leafFallPrefab, crownLeaves.position + Vector3.up * 1.2f, Quaternion.identity);
            poser.SetFury();
        }

        void LateUpdate()
        {
            if (!fullPower) return;
            if (powerAge <= shedTime + growTime)
            {
                powerAge += Time.deltaTime;
                crownLeaves.localScale = Vector3.one * Mathf.Clamp01(1f - powerAge / shedTime);
                if (powerAge >= shedTime) crownLeaves.gameObject.SetActive(false);
                // 衝過頭一點再回來，像從木頭裡撐出來
                float t = Mathf.Clamp01(powerAge / growTime);
                deadAntlers.localScale = Vector3.one * Mathf.LerpUnclamped(growFrom, 1f, 1f - Mathf.Pow(1f - t, 3f) + 0.22f * Mathf.Sin(t * Mathf.PI) * t);
            }
            Tint(crown, crownColor, null);
            Tint(cracks, crackColor, crackEmission);
        }

        void Tint(Renderer[] renderers, Color color, Color? emission)
        {
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor(BaseColorId, color);
                if (emission.HasValue) block.SetColor(EmissionColorId, emission.Value);
                r.SetPropertyBlock(block);
            }
        }

        void HandleSelfCost(float before, float after, float max)
        {
            Vector3 direction = Quaternion.Euler(0f, Random.value * 360f, 0f) * Vector3.forward;
            if (barkPrefab != null)
            {
                Vector3 at = transform.position + direction * chipRadius + Vector3.up * Random.Range(chipHeight.x, chipHeight.y);
                Instantiate(barkPrefab, at, Quaternion.LookRotation(direction));
            }
            if (emitter.Data != null) emitter.Play(emitter.Data.barkPeel, transform.position);
        }
    }
}
