using UnityEngine;

namespace BossFight.UI
{
    /// <summary>
    /// 功能引導（Dec 11）按鈕右上角的黃色「!」：只負責一閃一閃的放大（真實時間，暫停時也動）；開關由 CampfireUI、BlacksmithUI 依 HubGuide.OnBadgesChanged 決定。
    /// 幅度與速度在 HubUIData 的「功能引導的黃色「!」」。由 HubUIBuilder 建在樣板上。
    /// </summary>
    [DisallowMultipleComponent]
    public class GuideBadgeUI : MonoBehaviour
    {
        [SerializeField] HubUIData data;

        void OnDisable() => transform.localScale = Vector3.one;

        void Update()
        {
            if (data == null) return;
            float s = 1f + Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * data.guideBadgePulseRate * Mathf.PI * 2f)) * data.guideBadgePulse;
            transform.localScale = new Vector3(s, s, 1f);
        }
    }
}
