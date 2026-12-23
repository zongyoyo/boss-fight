using System;
using BossFight.Core;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BossFight.Hub
{
    /// <summary>
    /// 營火的拍照模式（Dec 4，使用者決定）：刀盾狗在營火坐好（Campfire.Seated）時可以按 PhotoMode/Enter（T、手把 View）進入。
    /// 進入時拍照鏡頭（營火底下的 CinemachineCamera，平常優先度最低）擺到預設角度 1（營火站點鏡頭）並調高優先度；
    /// 之後照 PhotoMode map 移動（沿鏡頭的水平方向）、升降、轉動、改視野，範圍收在站位點附近（PhotoModeData）。
    /// R／A 啟用或停止相機移動（進入時是停止；停止時移動、升降、轉動、放大縮小都不理，游標放開）（Dec 4 使用者加的），
    /// E／Y 切換按鍵說明（OnHintsVisibleChanged，介面訂閱），F／X 藏起村長的外觀，1／2、LB／RB 跳到預設角度（相機移動停止時也能跳）；
    /// Esc／B／Start 離開（鏡頭混回站點鏡頭、村長出現）。按鍵綁定在 InputSystem_Actions 的 PhotoMode map，不在改鍵清單裡、不能改。
    /// 營火介面開著，所以 HubManager 照樣鎖住玩家與鏡頭；相機移動啟用時 HubManager 不放開游標（滑鼠轉視角）。
    /// 介面（UI/PhotoModeUI）與營火面板只訂閱這裡的事件；離開的那一幀 ExitFrame，營火面板不把同一顆 Esc／B 當成關營火。由 PhotoModeBuilder 建立與接線。
    /// </summary>
    [DisallowMultipleComponent]
    public class PhotoMode : MonoBehaviour
    {
        [SerializeField] PhotoModeData data;
        [SerializeField] HubManager hub;
        [SerializeField] Campfire campfire;
        [Tooltip("F／X 藏起來的村長；留空時這個鍵沒有作用")]
        [SerializeField] VillageChief chief;
        [SerializeField] GamePause pause;
        [Tooltip("玩家設定：視角靈敏度與上下反轉")]
        [SerializeField] GameOptions options;
        [Tooltip("拍照鏡頭（平常優先度最低，進入拍照模式時調高）")]
        [SerializeField] CinemachineCamera photoCamera;

        /// <summary>能不能進入拍照模式（坐在營火、不在拍照模式、沒暫停）改變時送出；介面顯示右下角的按鈕。</summary>
        public event Action<bool> OnAvailableChanged;
        /// <summary>進入（true）或離開（false）拍照模式。</summary>
        public event Action<bool> OnActiveChanged;
        /// <summary>拍照模式的按鍵說明顯示（true）或藏起來（false）。</summary>
        public event Action<bool> OnHintsVisibleChanged;
        /// <summary>相機移動啟用（true）或停止（false）。</summary>
        public event Action<bool> OnCameraEnabledChanged;
        /// <summary>村長藏起來（true）或出現（false）。</summary>
        public event Action<bool> OnChiefHiddenChanged;

        public bool Available { get; private set; }
        public bool Active { get; private set; }
        public bool HintsVisible { get; private set; } = true;
        /// <summary>相機移動啟用中：移動、升降、轉動、放大縮小才有作用。</summary>
        public bool CameraEnabled { get; private set; }
        public bool ChiefHidden { get; private set; }
        /// <summary>最後一次離開拍照模式的那一幀（同一顆 Esc／B 不再關營火）。</summary>
        public int ExitFrame { get; private set; } = -1;
        /// <summary>拍照鏡頭目前的位置、朝向與視野（背景驗收讀）。</summary>
        public Vector3 CameraPosition => position;
        public float Yaw => yaw;
        public float Pitch => pitch;
        public float FieldOfView => fov;

        InputActionMap map;
        InputAction enter, exit, toggleCamera, toggleUi, toggleChief, angle1, angle2, move, height, look, lookStick, zoom, zoomHold;
        Vector3 position;
        float yaw, pitch, fov;
        int savedPriority, ignoreLookFrame = -1;

        void Awake()
        {
            var actions = InputSystem.actions;
            map = actions != null ? actions.FindActionMap("PhotoMode", false) : null;
            if (map == null)
            {
                Debug.LogError("[PhotoMode] Input Actions 裡沒有 PhotoMode map，拍照模式不能用。", this);
                return;
            }
            enter = map.FindAction("Enter", true);
            exit = map.FindAction("Exit", true);
            toggleCamera = map.FindAction("ToggleCamera", true);
            toggleUi = map.FindAction("ToggleUI", true);
            toggleChief = map.FindAction("ToggleChief", true);
            angle1 = map.FindAction("Angle1", true);
            angle2 = map.FindAction("Angle2", true);
            move = map.FindAction("Move", true);
            height = map.FindAction("Height", true);
            look = map.FindAction("Look", true);
            lookStick = map.FindAction("LookStick", true);
            zoom = map.FindAction("Zoom", true);
            zoomHold = map.FindAction("ZoomHold", true);
        }

        void OnEnable() => map?.Enable();

        void OnDisable()
        {
            if (Active) Exit();
        }

        void Update()
        {
            if (map == null || data == null || photoCamera == null || campfire == null || hub == null) return;
            bool paused = pause != null && pause.IsPaused;
            bool seated = hub.Current == campfire && campfire.Seated;
            if (Active && !seated) Exit();
            SetAvailable(seated && !Active && !paused);

            if (!Active)
            {
                if (Available && enter.WasPressedThisFrame()) Enter();
                return;
            }
            if (paused) return;
            if (exit.WasPressedThisFrame())
            {
                Exit();
                return;
            }
            if (toggleCamera.WasPressedThisFrame()) SetCameraEnabled(!CameraEnabled);
            if (toggleUi.WasPressedThisFrame()) SetHintsVisible(!HintsVisible);
            if (toggleChief.WasPressedThisFrame() && chief != null) SetChiefHidden(!ChiefHidden);
            if (angle1.WasPressedThisFrame()) SetAngle(1);
            else if (angle2.WasPressedThisFrame()) SetAngle(2);
            if (CameraEnabled)
            {
                Steer(Time.unscaledDeltaTime);
                Apply();
            }
        }

        /// <summary>進入拍照模式（介面的按鈕也呼叫）；不能進入時不做事。</summary>
        public void Enter()
        {
            if (Active || !Available) return;
            Active = true;
            savedPriority = photoCamera.Priority.Value;
            photoCamera.Priority = data.cameraPriority;
            CameraEnabled = false;
            SetAngle(1);
            SetAvailable(false);
            OnActiveChanged?.Invoke(true);
            SetHintsVisible(true);
            OnCameraEnabledChanged?.Invoke(false);
        }

        /// <summary>離開拍照模式：鏡頭混回站點鏡頭、村長出現。</summary>
        public void Exit()
        {
            if (!Active) return;
            Active = false;
            ExitFrame = Time.frameCount;
            if (photoCamera != null) photoCamera.Priority = savedPriority;
            SetChiefHidden(false);
            CameraEnabled = false;
            OnActiveChanged?.Invoke(false);
        }

        /// <summary>跳到預設角度：1 = 營火站點鏡頭，2 = 標題畫面的角度。</summary>
        public void SetAngle(int angle)
        {
            var station = campfire != null ? campfire.StationCamera : null;
            if (station == null || data == null) return;
            Transform t = station.transform;
            Vector3 pos = t.position;
            Quaternion rot = t.rotation;
            float stationFov = station.Lens.FieldOfView;
            fov = stationFov;
            if (angle == 2)
            {
                pos += rot * data.angle2LocalOffset;
                rot = Quaternion.AngleAxis(data.angle2Yaw, Vector3.up) * rot * Quaternion.AngleAxis(data.angle2Pitch, Vector3.right);
                if (data.angle2Fov > 0f) fov = data.angle2Fov;
            }
            Vector3 euler = rot.eulerAngles;
            yaw = euler.y;
            pitch = Mathf.DeltaAngle(0f, euler.x);
            position = pos;
            ignoreLookFrame = Time.frameCount + 1; // 剛鎖游標或剛跳角度時，滑鼠的位移不算
            Clamp();
            Apply();
        }

        /// <summary>啟用或停止相機移動；拍照模式沒開著時不做事。</summary>
        public void SetCameraEnabled(bool enabled)
        {
            if (!Active || CameraEnabled == enabled) return;
            CameraEnabled = enabled;
            ignoreLookFrame = Time.frameCount + 1; // 剛鎖游標時滑鼠的位移不算
            OnCameraEnabledChanged?.Invoke(enabled);
        }

        public void SetHintsVisible(bool visible)
        {
            HintsVisible = visible;
            OnHintsVisibleChanged?.Invoke(visible);
        }

        public void SetChiefHidden(bool hidden)
        {
            if (chief == null || ChiefHidden == hidden) return;
            ChiefHidden = hidden;
            chief.SetModelHidden(hidden);
            OnChiefHiddenChanged?.Invoke(hidden);
        }

        void SetAvailable(bool value)
        {
            if (Available == value) return;
            Available = value;
            OnAvailableChanged?.Invoke(value);
        }

        void Steer(float dt)
        {
            if (Time.frameCount > ignoreLookFrame)
            {
                Vector2 mouse = look.ReadValue<Vector2>() * data.mouseSensitivity;
                Vector2 stick = lookStick.ReadValue<Vector2>() * (data.stickLookSpeed * dt);
                Vector2 delta = mouse + stick;
                if (options != null) delta *= options.LookSensitivity;
                yaw += delta.x;
                pitch += options != null && options.InvertLookY ? delta.y : -delta.y;
            }
            pitch = Mathf.Clamp(pitch, data.minPitch, data.maxPitch);

            Quaternion flat = Quaternion.Euler(0f, yaw, 0f);
            Vector2 m = Vector2.ClampMagnitude(move.ReadValue<Vector2>(), 1f);
            position += flat * new Vector3(m.x, 0f, m.y) * (data.moveSpeed * dt);
            position.y += height.ReadValue<float>() * data.heightSpeed * dt;

            float scroll = zoom.ReadValue<float>();
            if (Mathf.Abs(scroll) > 0.01f) fov -= Mathf.Sign(scroll) * data.scrollFovStep;
            fov -= zoomHold.ReadValue<float>() * data.holdZoomSpeed * dt;
            Clamp();
        }

        void Clamp()
        {
            fov = Mathf.Clamp(fov, data.minFov, Mathf.Max(data.minFov, data.maxFov));
            pitch = Mathf.Clamp(pitch, data.minPitch, data.maxPitch);
            Vector3 anchor = campfire.StandPoint.position;
            Vector3 offset = position - anchor;
            Vector2 planar = Vector2.ClampMagnitude(new Vector2(offset.x, offset.z), data.maxDistance);
            float y = Mathf.Clamp(offset.y, data.minHeight, Mathf.Max(data.minHeight, data.maxHeight));
            position = anchor + new Vector3(planar.x, y, planar.y);
        }

        void Apply()
        {
            photoCamera.transform.SetPositionAndRotation(position, Quaternion.Euler(pitch, yaw, 0f));
            var lens = photoCamera.Lens;
            lens.FieldOfView = fov;
            photoCamera.Lens = lens;
        }
    }
}
