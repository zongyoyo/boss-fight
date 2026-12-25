using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 飛出去的劍氣的外觀（瞬刃劍氣、後撤劍氣、十字月牙共用，Dec 25）：鐵刀放的是素的月牙，血月刃放的是一彎血月加兩道落在後面的殘影。
    /// 招式生成一份，出手時 Show、每幀 Place、飛完 Hide；純視覺，判定在招式。數字都是視覺參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatWaveFx : MonoBehaviour
    {
        [Tooltip("鐵刀的月牙")]
        [SerializeField] Renderer iron;
        [Tooltip("血月刃的月牙（月身、刃口的光）")]
        [SerializeField] Renderer[] moon = new Renderer[0];
        [Tooltip("血月後面的殘影（由近到遠）")]
        [SerializeField] Renderer[] echoes = new Renderer[0];
        [Tooltip("殘影彼此落後多遠（月牙寬度的倍數）、出手後幾秒拉開、每一道剩幾成亮度")]
        [Min(0f)] [SerializeField] float echoGap = 0.3f;
        [Min(0.01f)] [SerializeField] float echoTime = 0.16f;
        [Range(0f, 1f)] [SerializeField] float echoFade = 0.45f;
        [Tooltip("血月立起來幾度：刃口在前面貼低、兩個尖角往後上方翹，正對著飛來時才看得出是月亮")]
        [Range(0f, 90f)] [SerializeField] float moonPitch = 40f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        MaterialPropertyBlock block;
        bool bloodMoon;
        float timer;

        void Awake() => Hide();

        /// <summary>出手：awakened = 血月刃放的。</summary>
        public void Show(bool awakened)
        {
            bloodMoon = awakened;
            timer = 0f;
            if (iron != null) iron.enabled = !awakened;
            Enable(moon, awakened);
            Enable(echoes, awakened);
        }

        public void Hide()
        {
            if (iron != null) iron.enabled = false;
            Enable(moon, false);
            Enable(echoes, false);
        }

        static void Enable(Renderer[] list, bool on)
        {
            foreach (var r in list)
                if (r != null) r.enabled = on;
        }

        void Update() => timer += Time.deltaTime;

        /// <summary>劍氣現在的位置（前緣）、朝向、寬度 (m) 與顏色（HDR；乘在網格自己的顏色上）。</summary>
        public void Place(Vector3 position, Quaternion rotation, float width, Color color)
        {
            transform.SetPositionAndRotation(position, bloodMoon ? rotation * Quaternion.Euler(moonPitch, 0f, 0f) : rotation);
            transform.localScale = Vector3.one * width;
            if (!bloodMoon)
            {
                Tint(iron, color, 1f);
                return;
            }
            foreach (var r in moon) Tint(r, color, 1f);
            float spread = Mathf.SmoothStep(0f, echoGap, timer / echoTime), k = 1f;
            for (int i = 0; i < echoes.Length; i++)
            {
                if (echoes[i] == null) continue;
                k *= echoFade;
                echoes[i].transform.localPosition = Vector3.back * (spread * (i + 1));
                Tint(echoes[i], color, k);
            }
        }

        void Tint(Renderer r, Color color, float k)
        {
            if (r == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            Color c = color * k;
            c.a = color.a * k;
            r.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            r.SetPropertyBlock(block);
        }
    }
}
