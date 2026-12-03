using System;
using BossFight.Cameras;
using BossFight.Core;
using BossFight.Player;
using BossFight.Progression;
using UnityEngine;

namespace BossFight.Battle
{
    /// <summary>
    /// 掉進虛空（狂戰貓場景：熔岩山頂四周是懸崖、沒有空氣牆；使用者決定的規格）：
    /// 玩家腳底比山頂地面（center 的高度）低 fallDepth 就算掉下去 → 鎖住輸入，鏡頭移到懸崖邊緣上方停住、只轉頭目送（CameraController.BeginWatch）watchTime 秒
    /// → 扣最大血量的 damageFraction（PlayerHealth.TakeEnvironmentDamage，不經格擋與無敵；F2 照樣擋）。
    /// 扣到 0：鏡頭停住（HoldWatch），照一般戰敗走（BattleManager 收到 OnDied 出戰敗畫面）。
    /// 沒死：黑幕（SceneFlow.FadeTo）→ 傳送到掉下去前最後站著的地方往場地中心退 respawnInset、面向中心 → 鏡頭還原到背後 → 受擊後無敵 respawnInvulnerableTime → 淡入。
    /// Boss 照常行動（使用者決定）。暫停時跟著停（遊戲時間）。
    /// </summary>
    [DefaultExecutionOrder(100)] // 在 BattleManager 的暫停解鎖之後再鎖一次
    [DisallowMultipleComponent]
    public class VoidFallHandler : MonoBehaviour, IPlayerBinding
    {
        public enum Stage { Idle, Watching, FadingOut, Black, FadingIn, Fatal }

        [SerializeField] VoidFallData data;
        [Tooltip("場地中心（地面高度 = 山頂地面）")]
        [SerializeField] Transform center;
        [SerializeField] CameraController cameraController;
        [SerializeField] SceneFlow sceneFlow;
        [SerializeField] GamePause pause;
        [Tooltip("找傳送點的地面：往下打射線的圖層")]
        [SerializeField] LayerMask groundMask = 1;

        /// <summary>掉下去（開始目送）時送出：掉下去的位置。</summary>
        public event Action<Vector3> OnFell;
        /// <summary>傳送回來時送出：傳送點與扣掉的血量。</summary>
        public event Action<Vector3, float> OnRespawned;

        public Stage Current { get; private set; }
        /// <summary>掉下去前最後站著的位置。</summary>
        public Vector3 LastGround { get; private set; }
        public int Falls { get; private set; }
        public Vector3 LastRespawn { get; private set; }

        PlayerRig rig;
        float timer;
        bool hasGround;

        public void BindPlayer(PlayerRig value)
        {
            rig = value;
            hasGround = false;
            if (Current != Stage.Idle && cameraController != null) cameraController.EndWatch();
            Current = Stage.Idle;
        }

        Vector3 Center => center != null ? center.position : Vector3.zero;

        void Update()
        {
            if (data == null || rig == null) return;
            var controller = rig.Controller;
            var health = rig.Health;
            if (controller == null || health == null) return;
            float dt = Time.deltaTime;
            switch (Current)
            {
                case Stage.Idle:
                    Vector3 p = controller.transform.position;
                    if (health.IsDead)
                    {
                        // 被打死後身體飛出懸崖：鏡頭一樣停在懸崖上方目送，不跟著往下掉
                        if (p.y < Center.y - data.fallDepth)
                        {
                            BeginFall(p);
                            Next(Stage.Fatal);
                        }
                        return;
                    }
                    if (controller.IsGrounded && p.y > Center.y - 0.5f)
                    {
                        LastGround = p;
                        hasGround = true;
                    }
                    if (p.y < Center.y - data.fallDepth) BeginFall(p);
                    break;
                case Stage.Watching:
                    timer += dt;
                    if (timer < data.watchTime) return;
                    float lost = health.TakeEnvironmentDamage(health.Max * data.damageFraction);
                    if (health.IsDead)
                    {
                        // 摔死：鏡頭停在懸崖上方，戰敗畫面照 BattleManager 的流程出現
                        Current = Stage.Fatal;
                        timer = data.watchTime;
                        if (cameraController != null) cameraController.HoldWatch();
                        return;
                    }
                    pendingLost = lost;
                    if (sceneFlow != null) sceneFlow.FadeTo(1f, data.fadeOutTime);
                    Next(Stage.FadingOut);
                    break;
                case Stage.FadingOut:
                    timer += dt;
                    if (timer < data.fadeOutTime) return;
                    Respawn(controller, health);
                    Next(Stage.Black);
                    break;
                case Stage.Black:
                    timer += dt;
                    if (timer < data.blackHoldTime) return;
                    if (sceneFlow != null) sceneFlow.FadeTo(0f, data.fadeInTime);
                    Next(Stage.FadingIn);
                    break;
                case Stage.Fatal:
                    // 目送 watchTime 秒後整個停住（不再轉頭跟著往下掉）
                    if (timer >= data.watchTime) return;
                    timer += dt;
                    if (timer >= data.watchTime && cameraController != null) cameraController.HoldWatch();
                    return;
                case Stage.FadingIn:
                    timer += dt;
                    if (timer < data.fadeInTime) return;
                    Next(Stage.Idle);
                    break;
            }
        }

        float pendingLost;

        void Next(Stage stage)
        {
            Current = stage;
            timer = 0f;
        }

        // 掉下去：鎖輸入、鏡頭停在原地目送
        void BeginFall(Vector3 at)
        {
            Falls++;
            Next(Stage.Watching);
            rig.Controller.SetInputLocked(true);
            if (cameraController != null)
            {
                cameraController.SetInputLocked(true);
                Vector3 c = Center;
                Vector3 from = hasGround ? LastGround : at;
                Vector3 outward = new Vector3(from.x - c.x, 0f, from.z - c.z);
                outward = outward.sqrMagnitude > 1e-4f ? outward.normalized : Vector3.forward;
                Vector3 watch = from + outward * data.watchOutward + Vector3.up * data.watchHeight;
                cameraController.BeginWatch(rig.CameraTarget, watch, data.watchMoveTime);
            }
            OnFell?.Invoke(at);
        }

        // 全黑時傳送：最後站著的地方往中心退 respawnInset，面向中心；鏡頭接回玩家背後
        void Respawn(PlayerController controller, PlayerHealth health)
        {
            Vector3 c = Center;
            Vector3 from = hasGround ? LastGround : c;
            Vector3 flat = new Vector3(from.x - c.x, 0f, from.z - c.z);
            float r = flat.magnitude;
            Vector3 dir = r > 1e-3f ? flat / r : Vector3.back;
            Vector3 target = c + dir * Mathf.Max(0f, r - data.respawnInset);
            if (Physics.Raycast(target + Vector3.up * 5f, Vector3.down, out var hit, 20f, groundMask, QueryTriggerInteraction.Ignore))
                target.y = hit.point.y;
            else
                target.y = c.y;
            Vector3 face = c - target;
            face.y = 0f;
            var rotation = face.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(face.normalized) : controller.transform.rotation;
            controller.Teleport(target, rotation);
            LastGround = target;
            LastRespawn = target;
            health.GrantInvulnerability(data.respawnInvulnerableTime);
            bool paused = pause != null && pause.IsPaused;
            if (!paused) controller.SetInputLocked(false);
            if (cameraController != null)
            {
                cameraController.EndWatch();
                if (!paused) cameraController.SetInputLocked(false);
                if (controller.LockTarget == null) cameraController.ResetBehind(target + rotation * Vector3.forward * 5f);
            }
            OnRespawned?.Invoke(target, pendingLost);
        }

        // 目送中：暫停解除時 BattleManager 會解鎖玩家，這裡再鎖回去
        void LateUpdate()
        {
            if (rig == null || Current != Stage.Watching && Current != Stage.FadingOut && Current != Stage.Fatal) return;
            if (pause != null && pause.IsPaused) return;
            if (!rig.Controller.InputLocked) rig.Controller.SetInputLocked(true);
            if (cameraController != null && !cameraController.InputLocked) cameraController.SetInputLocked(true);
        }
    }
}
