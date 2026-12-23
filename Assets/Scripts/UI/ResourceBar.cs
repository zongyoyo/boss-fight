using UnityEngine;
using UnityEngine.UI;

namespace BossFight.UI
{
    /// <summary>
    /// 一條橫向的量條（血量、耐力、失衡值）：主條追到目前的比例；扣的時候後面留一段淺色的「延遲扣血」，停 trailDelay 秒再縮過去，看得出這一下扣了多少。
    /// 長度用 RectTransform 的 anchorMax.x 控制（不需要 Filled 的 sprite）。不訂閱事件，由擁有它的 UI 元件呼叫 Set。時間用真實時間（慢動作、畫面停頓時照跑）。
    /// 待扣的一截（SetPending，玩家的內傷）：蓋在主條右端、從目前的比例往左，跟著主條一起動；比主條長時只蓋到最左邊。
    /// 置中模式（SetCentered，Boss 頭暈倒數）：主條改成從中間往左右兩邊長，比例直接套用、不追趕，延遲扣血藏起來。
    /// </summary>
    [DisallowMultipleComponent]
    public class ResourceBar : MonoBehaviour
    {
        [SerializeField] BattleUIData data;
        [Tooltip("主條（父物件內從左邊長出來）")]
        [SerializeField] RectTransform fill;
        [Tooltip("延遲扣血；留空時沒有")]
        [SerializeField] RectTransform trail;
        [Tooltip("扣的時候留延遲扣血；耐力這種一直變動的條關掉")]
        [SerializeField] bool useTrail = true;
        [Tooltip("自損那一截（FlashLoss）；留空時沒有（只有大樹守衛的血條有）")]
        [SerializeField] RectTransform loss;
        [Tooltip("待扣的一截（SetPending，內傷）；留空時沒有（只有玩家的血條有）")]
        [SerializeField] RectTransform pending;

        float target = 1f, shown = 1f, trailValue = 1f, trailHoldUntil;
        bool initialized, centered;
        float lossUntil, pendingRatio;

        /// <summary>自損：主條照血量更新，扣掉的那一截換成 selfCostColor 停 duration 秒（真實時間）才消失，不再疊一層延遲扣血。</summary>
        public void FlashLoss(float before, float after, float duration)
        {
            Set(after, true);
            if (loss == null) return;
            loss.anchorMin = new Vector2(Mathf.Clamp01(after), fill.anchorMin.y);
            loss.anchorMax = new Vector2(Mathf.Clamp01(before), fill.anchorMax.y);
            loss.offsetMin = loss.offsetMax = Vector2.zero;
            loss.gameObject.SetActive(true);
            lossUntil = Time.unscaledTime + duration;
        }

        /// <summary>待扣的那一截有多長（比例 0..1，0 = 沒有）。</summary>
        public void SetPending(float ratio)
        {
            pendingRatio = Mathf.Clamp01(ratio);
            Apply();
        }

        float fillMinX;

        /// <summary>主條的 Image（擁有者用來換顏色、閃爍）；沒有時為 null。</summary>
        public Image FillImage { get; private set; }

        void Awake()
        {
            FillImage = fill != null ? fill.GetComponent<Image>() : null;
            if (fill != null) fillMinX = fill.anchorMin.x;
            if (loss != null)
            {
                var lossImage = loss.GetComponent<Image>();
                if (lossImage != null) lossImage.color = data.selfCostColor;
                loss.gameObject.SetActive(false);
            }
            if (pending != null)
            {
                var pendingImage = pending.GetComponent<Image>();
                if (pendingImage != null) pendingImage.color = data.internalInjuryColor;
                pending.gameObject.SetActive(false);
            }
            if (trail == null) return;
            trail.gameObject.SetActive(useTrail);
            var trailImage = trail.GetComponent<Image>();
            if (trailImage != null) trailImage.color = data.trailColor;
        }

        /// <summary>設定比例 0..1。第一次（或 instant）直接跳過去。</summary>
        public void Set(float ratio, bool instant = false)
        {
            ratio = Mathf.Clamp01(ratio);
            if (!initialized || instant)
            {
                initialized = true;
                target = shown = trailValue = ratio;
                Apply();
                return;
            }
            if (ratio < target && useTrail)
            {
                trailValue = Mathf.Max(trailValue, shown);
                trailHoldUntil = Time.unscaledTime + data.trailDelay;
            }
            target = ratio;
        }

        /// <summary>
        /// 切換置中模式：開著時 Set 的比例是從中間往兩邊的長度（1 = 整條、0 = 收到中間），直接套用不追趕；延遲扣血藏起來。
        /// 關掉時回到從左邊長出來，直接跳到 ratio。
        /// </summary>
        public void SetCentered(bool on, float ratio)
        {
            centered = on;
            if (trail != null) trail.gameObject.SetActive(useTrail && !on);
            Set(ratio, true);
        }

        void Update()
        {
            if (loss != null && loss.gameObject.activeSelf && Time.unscaledTime >= lossUntil) loss.gameObject.SetActive(false);
            if (centered) return;
            float dt = Time.unscaledDeltaTime;
            shown = Mathf.MoveTowards(shown, target, data.fillSpeed * dt);
            if (trailValue < shown || !useTrail) trailValue = shown; // 回血：延遲條直接跟上
            else if (Time.unscaledTime >= trailHoldUntil) trailValue = Mathf.MoveTowards(trailValue, shown, data.trailSpeed * dt);
            Apply();
        }

        void Apply()
        {
            if (fill != null && centered)
            {
                fill.anchorMin = new Vector2(0.5f - shown * 0.5f, fill.anchorMin.y);
                fill.anchorMax = new Vector2(0.5f + shown * 0.5f, fill.anchorMax.y);
                return;
            }
            if (fill != null)
            {
                fill.anchorMin = new Vector2(fillMinX, fill.anchorMin.y);
                fill.anchorMax = new Vector2(shown, fill.anchorMax.y);
            }
            if (trail != null) trail.anchorMax = new Vector2(trailValue, trail.anchorMax.y);
            if (pending == null) return;
            float from = Mathf.Max(fillMinX, shown - pendingRatio);
            bool visible = pendingRatio > 0f && shown > from;
            if (pending.gameObject.activeSelf != visible) pending.gameObject.SetActive(visible);
            pending.anchorMin = new Vector2(from, pending.anchorMin.y);
            pending.anchorMax = new Vector2(Mathf.Max(from, shown), pending.anchorMax.y);
        }
    }
}
