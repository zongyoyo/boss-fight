using BossFight.Player;
using UnityEngine;

namespace BossFight.Hub
{
    /// <summary>
    /// 功能引導（Dec 11）地上的光點路徑：訂閱 HubGuide.OnTargetChanged，從玩家腳下到目標站點的站位點畫一排光點（直線，高度從玩家腳下漸變到站位點），
    /// 光點以 HubGuideData.flowSpeed 往目標流動、大小一閃一閃，兩端淡入淡出。站點介面開著、玩家已經在目標的互動範圍裡、沒有目標時整條淡掉。
    /// 光點是同一個 ParticleSystem 的粒子（不發射、每幀 SetParticles，一次 draw call；HorizontalBillboard 平躺在地上），材質是加算的柔邊圓點。
    /// 數值在 HubGuideData 的「光點路徑」。由 HubGuideBuilder 建立與接線；玩家由 PlayerSpawner 交給 BindPlayer。
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(ParticleSystem))]
    public class GuideTrail : MonoBehaviour, IPlayerBinding
    {
        [SerializeField] HubGuideData data;
        [SerializeField] HubGuide guide;
        [SerializeField] HubManager hub;

        ParticleSystem particles;
        ParticleSystem.Particle[] buffer;
        Transform player;
        Interactable target;
        float visibility, flow;
        bool stationOpen;

        /// <summary>只記引用（換角色時直接換）。</summary>
        public void BindPlayer(PlayerRig rig) => player = rig != null ? rig.transform : null;

        /// <summary>這一幀畫了幾個光點（背景驗收讀）。</summary>
        public int DotCount { get; private set; }

        void Awake()
        {
            particles = GetComponent<ParticleSystem>();
            int max = data != null ? Mathf.CeilToInt(data.maxLength / data.dotSpacing) + 2 : 0;
            buffer = new ParticleSystem.Particle[max];
            var main = particles.main;
            main.maxParticles = Mathf.Max(main.maxParticles, max);
        }

        void OnEnable()
        {
            if (guide != null) guide.OnTargetChanged += HandleTargetChanged;
            if (hub != null)
            {
                hub.OnStationOpened += HandleStationOpened;
                hub.OnStationClosed += HandleStationClosed;
            }
        }

        void OnDisable()
        {
            if (guide != null) guide.OnTargetChanged -= HandleTargetChanged;
            if (hub != null)
            {
                hub.OnStationOpened -= HandleStationOpened;
                hub.OnStationClosed -= HandleStationClosed;
            }
        }

        void HandleTargetChanged(Interactable value) => target = value;

        void HandleStationOpened(Interactable value) => stationOpen = true;

        void HandleStationClosed(Interactable value) => stationOpen = false;

        void LateUpdate()
        {
            if (data == null || particles == null) return;
            bool show = target != null && player != null && !stationOpen && !target.InRange(player.position, out _);
            visibility = Mathf.MoveTowards(visibility, show ? 1f : 0f, Time.deltaTime / data.showTime);
            flow += Time.deltaTime * data.flowSpeed;
            if (visibility <= 0f || target == null || player == null)
            {
                Clear();
                return;
            }

            Vector3 from = player.position;
            Vector3 to = target.StandPoint.position;
            Vector3 flat = to - from;
            flat.y = 0f;
            float length = flat.magnitude;
            Vector3 dir = length > 1e-4f ? flat / length : Vector3.forward;
            float end = Mathf.Min(length - data.endGap, data.maxLength);
            float phase = Mathf.Repeat(flow, data.dotSpacing);
            float pulseTime = Time.time * data.dotPulseRate * Mathf.PI * 2f;
            int count = 0;
            for (float d = phase; d <= end && count < buffer.Length; d += data.dotSpacing)
            {
                if (d < data.startGap) continue;
                float t = length > 1e-4f ? d / length : 0f;
                Vector3 position = from + dir * d;
                position.y = Mathf.Lerp(from.y, to.y, t) + data.heightOffset;
                float fade = Mathf.Clamp01((d - data.startGap) / data.fadeLength) * Mathf.Clamp01((end - d) / data.fadeLength) * visibility;
                if (fade <= 0f) continue;
                var color = data.dotColor;
                color.a *= fade;
                float size = data.dotSize * (1f + Mathf.Sin(pulseTime - d) * data.dotPulse);
                var p = new ParticleSystem.Particle
                {
                    position = position,
                    startSize = size,
                    startColor = color,
                    startLifetime = 1f,
                    remainingLifetime = 1f,
                };
                buffer[count++] = p;
            }
            DotCount = count;
            if (!particles.isPlaying) particles.Play();
            particles.SetParticles(buffer, count);
        }

        void Clear()
        {
            if (DotCount == 0) return;
            DotCount = 0;
            particles.SetParticles(buffer, 0);
        }
    }
}
