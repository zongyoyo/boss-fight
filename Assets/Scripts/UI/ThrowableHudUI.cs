using BossFight.Core;
using BossFight.Player;
using UnityEngine;
using UnityEngine.UI;

namespace BossFight.UI
{
    /// <summary>
    /// 投擲物的 HUD（Dec 4）：玩家 HUD 上方的圖示、冷卻（圖示上的放射狀遮罩與秒數）、剩餘次數（小圓點）、按鍵（Player/Throw 目前裝置的鍵）與休息區的補滿倒數。
    /// 只訂閱 PlayerThrow.OnStatusChanged、PlayerController.OnInputLockChanged、PlayerHealth.OnDied 與 InputHintDevice.OnDeviceChanged；
    /// 冷卻與補滿的進度用事件給的時間點和目前的遊戲時間算。沒有裝投擲物、輸入鎖住（演出、站點介面、暫停）或玩家倒下時藏起來。
    /// 玩家由 PlayerSpawner 生成後交給 BindPlayer。ThrowableHudBuilder（Tools > UI > Build Throwable HUD）建立與接線。
    /// </summary>
    [DisallowMultipleComponent]
    public class ThrowableHudUI : MonoBehaviour, IPlayerBinding
    {
        [Tooltip("整組 HUD（藏起來時關掉）")]
        [SerializeField] GameObject panel;
        [SerializeField] Image icon;
        [Tooltip("冷卻遮罩（Filled、Radial360）：剩下的冷卻比例")]
        [SerializeField] Image cooldownMask;
        [Tooltip("冷卻秒數；留空時不顯示")]
        [SerializeField] Text cooldownText;
        [Tooltip("按鍵提示（Player/Throw）")]
        [SerializeField] Text keyText;
        [Tooltip("休息區的補滿倒數；留空時不顯示")]
        [SerializeField] Text refillText;
        [Tooltip("剩餘次數的一個小圓點；依次數上限複製，排在同一個父物件裡（父物件只放圓點）")]
        [SerializeField] Image chargeTemplate;
        [SerializeField] InputNameData inputNames;
        [Tooltip("目前用鍵鼠還是手把；留空時一律鍵鼠")]
        [SerializeField] InputHintDevice hintDevice;

        [Header("外觀（純表現）")]
        [SerializeField] Color chargeFullColor = new Color(1f, 0.82f, 0.35f, 1f);
        [SerializeField] Color chargeEmptyColor = new Color(1f, 1f, 1f, 0.18f);
        [Tooltip("沒有次數時圖示變暗的顏色")]
        [SerializeField] Color iconEmptyColor = new Color(0.45f, 0.45f, 0.45f, 1f);
        [Tooltip("補滿倒數的格式，{0} = 秒數")]
        [SerializeField] LocText refillFormat = new LocText("ui_hud.throwable.refill_format");
        [Tooltip("圓點與圓點的間距（Canvas 單位）")]
        [SerializeField] float chargeSpacing = 22f;

        PlayerThrow throwing;   // PlayerSpawner 交給 BindPlayer
        PlayerController controller;
        PlayerHealth health;
        bool subscribed, locked, dead;
        ThrowStatus status;
        Image[] charges = new Image[0];

        /// <summary>PlayerSpawner 生成（或換）角色時呼叫；已經訂閱就先退訂舊角色（新角色的狀態在它的 Start 送出）。</summary>
        public void BindPlayer(PlayerRig rig)
        {
            if (subscribed) UnsubscribePlayer();
            throwing = rig != null ? rig.Throw : null;
            controller = rig != null ? rig.Controller : null;
            health = rig != null ? rig.Health : null;
            status = default;
            dead = false;
            if (subscribed) SubscribePlayer();
            Refresh();
        }

        void OnEnable()
        {
            SubscribePlayer();
            if (hintDevice != null) hintDevice.OnDeviceChanged += HandleDeviceChanged;
            subscribed = true;
            Refresh();
        }

        void OnDisable()
        {
            UnsubscribePlayer();
            if (hintDevice != null) hintDevice.OnDeviceChanged -= HandleDeviceChanged;
            subscribed = false;
        }

        void SubscribePlayer()
        {
            if (throwing != null) throwing.OnStatusChanged += HandleStatusChanged;
            if (controller != null) controller.OnInputLockChanged += HandleInputLockChanged;
            if (health != null) health.OnDied += HandleDied;
        }

        void UnsubscribePlayer()
        {
            if (throwing != null) throwing.OnStatusChanged -= HandleStatusChanged;
            if (controller != null) controller.OnInputLockChanged -= HandleInputLockChanged;
            if (health != null) health.OnDied -= HandleDied;
        }

        void Start()
        {
            if (hintDevice == null) HandleDeviceChanged(false);
        }

        void HandleDeviceChanged(bool gamepad)
        {
            if (keyText != null) keyText.text = BindingText.FirstDisplay("Player/Throw", BindingText.Group(gamepad), inputNames);
        }

        void HandleStatusChanged(ThrowStatus value)
        {
            status = value;
            if (value.data != null && icon != null) icon.sprite = value.data.icon;
            BuildCharges(value.maxCharges);
            Refresh();
        }

        void HandleInputLockChanged(bool value)
        {
            locked = value;
            Refresh();
        }

        void HandleDied()
        {
            dead = true;
            Refresh();
        }

        void BuildCharges(int max)
        {
            if (chargeTemplate == null || charges.Length == max) return;
            var parent = chargeTemplate.transform.parent;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i);
                if (child != chargeTemplate.transform) Destroy(child.gameObject);
            }
            charges = new Image[max];
            var templateRect = chargeTemplate.rectTransform;
            // 樣板在沒有裝投擲物（上限 0）時被關掉：先打開再複製，否則複本也是關著的，只看得到樣板那一顆
            chargeTemplate.gameObject.SetActive(true);
            for (int i = 0; i < max; i++)
            {
                var image = i == 0 ? chargeTemplate : Instantiate(chargeTemplate, parent);
                image.rectTransform.anchoredPosition = templateRect.anchoredPosition + new Vector2(i * chargeSpacing, 0f);
                charges[i] = image;
            }
            chargeTemplate.gameObject.SetActive(max > 0);
        }

        void Refresh()
        {
            bool show = status.data != null && !locked && !dead;
            if (panel != null && panel.activeSelf != show) panel.SetActive(show);
        }

        void Update()
        {
            if (status.data == null || panel == null || !panel.activeSelf) return;
            float now = Time.time;
            float cooldownLeft = Mathf.Max(0f, status.cooldownEnd - now);
            float cooldownLength = status.cooldownEnd - status.cooldownStart;
            bool empty = status.charges <= 0;
            if (cooldownMask != null) cooldownMask.fillAmount = cooldownLength > 0f && !empty ? cooldownLeft / cooldownLength : empty ? 1f : 0f;
            if (cooldownText != null) cooldownText.text = cooldownLeft > 0f && !empty ? Mathf.CeilToInt(cooldownLeft).ToString() : "";
            if (icon != null) icon.color = empty ? iconEmptyColor : Color.white;
            for (int i = 0; i < charges.Length; i++) charges[i].color = i < status.charges ? chargeFullColor : chargeEmptyColor;
            if (refillText != null)
            {
                bool refilling = status.refillEnd >= 0f;
                refillText.text = refilling ? string.Format(refillFormat, Mathf.Max(0f, Mathf.Ceil(status.refillEnd - now))) : "";
            }
        }
    }
}
