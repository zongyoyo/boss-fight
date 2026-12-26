using System.Collections.Generic;
using BossFight.Core;
using BossFight.Player;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BossFight.Cameras
{
    /// <summary>
    /// Cinemachine 3 第三人稱鏡頭與鎖定 Boss。場景裡有兩台 CinemachineCamera，由 Main Camera 上的 CinemachineBrain 混合：
    /// 自由視角：Player/Look（滑鼠、右搖桿）直接推它 OrbitalFollow 的水平與垂直軸。
    /// 鎖定視角：Priority 比自由視角高時接手；每幀把水平軸轉到「玩家背後、朝向目標」，看向玩家與目標的 TargetGroup。
    /// 鎖定哪個目標由 PlayerController 決定（Player/LockOn），這裡只訂閱它的 OnLockTargetChanged 切換鏡頭。
    /// 游標：開打時鎖住；ESC 選單、勝敗畫面、F12 面板用 SetCursorReleased 放開，關掉時立刻鎖回。游標被別的原因放開（切出視窗、Editor 的 Esc）時點擊畫面重新鎖住。
    /// 玩家由 PlayerSpawner 生成後交給 BindPlayer（T18），兩台鏡頭的 Follow 與鎖定群組在那時改成生成的角色（編輯模式下 Builder 先綁預覽模型）。
    /// 重建鏡頭：Tools > Camera > Build Camera Rig。
    /// 演出期間 CutsceneDirector 呼叫 SetInputLocked 鎖住視角，Timeline 的 Cinemachine Track 接管畫面；
    /// 演出結束前先解除玩家的鎖定，再用 ResetBehind 把自由視角擺到玩家背後、面向 Boss，Timeline 混回來時就是這個角度。
    /// 構圖偏移（T45）：SetFraming(key, 偏移, 淡入秒數)／ClearFraming(key, 淡出秒數) 依來源登記 CameraFraming（距離、俯仰、看的點高度），
    /// 各自淡入淡出（SmoothStep）後相加，疊在兩台鏡頭原本的構圖上：自由視角的距離與看的點、鎖定視角目標設定（LockOnTarget）的距離與俯仰也都加上；
    /// 自由視角的俯仰是「加上這一幀的變化量」，玩家照常能轉。沒人登記時完全不動（狂戰貓的 BerserkerCatCameraCues 用，OIIA 貓、序章沒有）。
    /// 淡入淡出用真實時間，timeScale 0（暫停、畫面停頓）時停住。
    /// 看向一點（SetFocus）：自由視角慢慢轉到「玩家背後、面向那個點」，玩家一轉視角就讓開，停手一會兒再接著轉（墜月用：Boss 隱身後鎖定消失，月亮與爆炸才不會在畫面外）。
    /// </summary>
    [DisallowMultipleComponent]
    public class CameraController : MonoBehaviour, IPlayerBinding
    {
        [Tooltip("視角靈敏度；綁了玩家之後改讀角色目前套用的數值（PlayerRig.Stats），這份只在沒有玩家時用")]
        [SerializeField] PlayerStats stats;

        [Header("Cinemachine")]
        [SerializeField] CinemachineCamera freeLookCamera;
        [SerializeField] CinemachineOrbitalFollow freeLookOrbit;
        [SerializeField] CinemachineCamera lockOnCamera;
        [SerializeField] CinemachineOrbitalFollow lockOnOrbit;
        [Tooltip("鎖定鏡頭看向的群組：裡面放玩家，鎖定時由程式加入目標")]
        [SerializeField] CinemachineTargetGroup lockOnGroup;
        [Tooltip("玩家設定：視角靈敏度、上下反轉、鏡頭震動強度")]
        [SerializeField] GameOptions options;

        [Header("手感（純視覺）")]
        [Tooltip("鎖定時鏡頭轉向目標方向的平滑時間（秒）")]
        [Min(0f)] [SerializeField] float lockOnYawSmoothTime = 0.12f;
        [Tooltip("玩家在鎖定鏡頭群組裡的框取半徑 (m)")]
        [Min(0f)] [SerializeField] float playerFramingRadius = 0.5f;
        [Tooltip("鎖定時鏡頭的俯視角度與距離轉到目標設定（LockOnTarget）的平滑時間（秒）")]
        [Min(0f)] [SerializeField] float lockOnFramingSmoothTime = 0.25f;

        [Header("游標")]
        [SerializeField] bool lockCursor = true;

        /// <summary>鏡頭目前鎖定的目標（跟著 PlayerController.OnLockTargetChanged）。</summary>
        public LockOnTarget CurrentTarget { get; private set; }
        /// <summary>演出中：不轉視角。</summary>
        public bool InputLocked { get; private set; }
        /// <summary>游標放開給 UI 用（勝敗畫面的按鈕）：點滑鼠不會再鎖回去。</summary>
        public bool CursorReleased { get; private set; }

        // 構圖偏移（T45）：來源 → 偏移與權重
        class FramingEntry
        {
            public CameraFraming value;
            public float weight, targetWeight, rate;
        }
        readonly Dictionary<string, FramingEntry> framings = new Dictionary<string, FramingEntry>();
        readonly List<string> finishedFramings = new List<string>();
        CameraFraming framing;          // 這一幀的總偏移
        float appliedFreePitch;         // 已經加到自由視角俯仰上的量
        float freeRadius = -1f;         // 自由視角原本的距離
        CinemachineRotationComposer freeComposer, lockOnComposer;
        float freeLookHeight, lockOnLookHeight; // 兩台鏡頭看的點原本的高度
        float freeOrbitHeight, lockOnOrbitHeight; // 兩台鏡頭軌道中心原本的高度（riseHeight 加在上面）
        float freeFov, lockOnFov;                 // 兩台鏡頭原本的視野

        // 看向一點（SetFocus）
        bool focusing;
        Vector3 focusPoint;
        float focusSmoothTime, focusIdleDelay, focusNear, sinceLook;
        float focusYawVelocity, focusPitchVelocity;

        /// <summary>目前疊在鏡頭上的構圖偏移（各來源淡入淡出後相加；Debug 與驗收讀）。</summary>
        public CameraFraming Framing => framing;

        InputAction lookAction;
        float lockYaw, lockYawVelocity;
        float lockPitchVelocity, lockDistanceVelocity;
        float defaultLockDistance = -1f; // 鎖定鏡頭原本的距離（目標沒指定距離時用）
        float freePitchBeforeLock;       // 鎖定前自由視角的俯仰，解除時還原
        Transform leavingMember; // 已解除鎖定、但鎖定鏡頭還在混出，暫時留在群組裡的目標
        int skipPointerFrames;
        PlayerController player; // 鏡頭跟隨的玩家（PlayerSpawner 交給 BindPlayer）；鎖定目標從它的 OnLockTargetChanged 來
        PlayerRig rig; // 視角靈敏度讀它目前套用的數值（重新套用時會換成新的複本，所以每次都重讀）
        bool subscribed;

        PlayerStats Stats => rig != null && rig.Stats != null ? rig.Stats : stats;

        /// <summary>
        /// PlayerSpawner 生成（或換）角色時呼叫：兩台鏡頭改跟新角色、鎖定群組換成新角色。
        /// 第一次（開場、換場景進來）把自由視角轉到角色背後；換角色時保留目前的視角。已經訂閱就先退訂舊角色。
        /// </summary>
        public void BindPlayer(PlayerRig rig)
        {
            bool first = player == null;
            if (subscribed) Unsubscribe();
            this.rig = rig;

            // 編輯模式綁的是預覽模型，換人時是舊角色：都從群組拿掉
            var oldFollow = freeLookCamera.Target.TrackingTarget;
            if (oldFollow != null && lockOnGroup.FindMember(oldFollow) >= 0) lockOnGroup.RemoveMember(oldFollow);

            player = rig != null ? rig.Controller : null;
            var follow = rig != null ? rig.CameraTarget : null;
            freeLookCamera.Target.TrackingTarget = follow;
            lockOnCamera.Target.TrackingTarget = follow;
            if (follow != null) lockOnGroup.AddMember(follow, 1f, playerFramingRadius);
            if (player == null) return;

            if (first)
            {
                float yaw = player.transform.eulerAngles.y;
                freeLookOrbit.HorizontalAxis.Value = freeLookOrbit.HorizontalAxis.ClampValue(yaw);
                freeLookOrbit.VerticalAxis.Value = freeLookOrbit.VerticalAxis.Center;
                lockOnOrbit.HorizontalAxis.Value = lockOnOrbit.HorizontalAxis.ClampValue(yaw);
            }
            freeLookCamera.PreviousStateIsValid = false; // 直接跳到新角色，不從預覽模型的位置追過去
            lockOnCamera.PreviousStateIsValid = false;
            SetTarget(player.LockTarget); // 新角色沒有鎖定：鏡頭跟著解除
            if (subscribed) Subscribe();
        }

        void Subscribe()
        {
            if (player != null) player.OnLockTargetChanged += SetTarget;
        }

        void Unsubscribe()
        {
            if (player != null) player.OnLockTargetChanged -= SetTarget;
        }

        CinemachineImpulseListener freeShake, lockOnShake;
        float freeShakeGain, lockOnShakeGain;

        void Awake()
        {
            var actions = InputSystem.actions;
            if (actions == null)
            {
                Debug.LogError("[Camera] 找不到 Project-wide Input Actions，請在 Project Settings > Input System Package 指定 InputSystem_Actions。", this);
                enabled = false;
                return;
            }
            lookAction = actions.FindAction("Player/Look", true);
            defaultLockDistance = lockOnOrbit.Radius;
            freeRadius = freeLookOrbit.Radius;
            freeComposer = freeLookCamera.GetComponent<CinemachineRotationComposer>();
            lockOnComposer = lockOnCamera.GetComponent<CinemachineRotationComposer>();
            if (freeComposer != null) freeLookHeight = freeComposer.TargetOffset.y;
            if (lockOnComposer != null) lockOnLookHeight = lockOnComposer.TargetOffset.y;
            freeOrbitHeight = freeLookOrbit.TargetOffset.y;
            lockOnOrbitHeight = lockOnOrbit.TargetOffset.y;
            freeFov = freeLookCamera.Lens.FieldOfView;
            lockOnFov = lockOnCamera.Lens.FieldOfView;
            freeShake = freeLookCamera.GetComponent<CinemachineImpulseListener>();
            lockOnShake = lockOnCamera.GetComponent<CinemachineImpulseListener>();
            if (freeShake != null) freeShakeGain = freeShake.Gain;
            if (lockOnShake != null) lockOnShakeGain = lockOnShake.Gain;
            SetLockOnCameraLive(false);
        }

        // 鏡頭震動強度（玩家設定）：乘在兩台鏡頭接收震動的倍率上，所有震動來源一起縮放
        void ApplyShake()
        {
            if (freeShake != null) freeShake.Gain = freeShakeGain * options.CameraShake;
            if (lockOnShake != null) lockOnShake.Gain = lockOnShakeGain * options.CameraShake;
        }

        void OnEnable()
        {
            lookAction?.actionMap.Enable();
            if (options != null) options.OnViewOptionsChanged += ApplyShake;
            Subscribe();
            subscribed = true;
        }

        void Start()
        {
            if (lockCursor) SetCursorLocked(true);
        }

        void OnDisable()
        {
            if (options != null) options.OnViewOptionsChanged -= ApplyShake;
            Unsubscribe();
            subscribed = false;
            if (lockCursor) SetCursorLocked(false);
        }

        void Update()
        {
            UpdateCursor();
            // 解除鎖定後，鎖定鏡頭混出完才把目標移出群組（見 SetTarget）
            if (leavingMember != null && !CinemachineCore.IsLive(lockOnCamera))
            {
                lockOnGroup.RemoveMember(leavingMember);
                leavingMember = null;
            }
            UpdateFraming();
            if (CurrentTarget != null)
            {
                UpdateLockOnYaw();
                UpdateLockOnFraming();
            }
            else
            {
                if (!InputLocked) ApplyLook();
                UpdateFocus();
            }
        }

        /// <summary>鎖住或解除視角的輸入（演出用；鎖定的輸入由 PlayerController.SetInputLocked 鎖）。</summary>
        public void SetInputLocked(bool locked)
        {
            InputLocked = locked;
            skipPointerFrames = locked ? 0 : 3; // 解除那幾幀累積的滑鼠位移不算
        }

        /// <summary>放開游標給 UI 點按鈕（ESC 選單、勝敗畫面），期間點滑鼠不會鎖回去；false 時立刻鎖回。</summary>
        public void SetCursorReleased(bool released)
        {
            CursorReleased = released;
            if (lockCursor) SetCursorLocked(!released);
        }

        // ---------- 目送（狂戰貓場景掉進虛空） ----------

        struct WatchSaved
        {
            public Transform tracking, lookAt;
            public bool customLookAt;
        }

        WatchSaved savedFree, savedLock;
        Vector3 watchFrom, watchTo;
        float watchMoveTime, watchElapsed;

        /// <summary>正在目送（BeginWatch 之後、EndWatch 之前）。</summary>
        public bool Watching { get; private set; }

        /// <summary>
        /// 目送：兩台鏡頭都不再跟著玩家，在 moveTime 秒內（先快後慢）移到 position 停住，只轉頭看著 target。視角輸入照 SetInputLocked 另外鎖。
        /// 用 EndWatch 還原；HoldWatch 讓鏡頭連轉頭都停住。
        /// </summary>
        public void BeginWatch(Transform target, Vector3 position, float moveTime)
        {
            if (!Watching)
            {
                savedFree = Save(freeLookCamera);
                savedLock = Save(lockOnCamera);
                Watching = true;
            }
            var brain = Camera.main;
            watchFrom = brain != null ? brain.transform.position : freeLookCamera.transform.position;
            watchTo = position;
            watchMoveTime = moveTime;
            watchElapsed = 0f;
            Watch(freeLookCamera, target);
            Watch(lockOnCamera, target);
            MoveWatch(0f);
        }

        // 目送的鏡頭位置（兩台一起擺，切換優先度也不會跳）
        void MoveWatch(float dt)
        {
            watchElapsed += dt;
            float t = watchMoveTime > 0f ? Mathf.Clamp01(watchElapsed / watchMoveTime) : 1f;
            t = 1f - (1f - t) * (1f - t);
            var p = Vector3.Lerp(watchFrom, watchTo, t);
            freeLookCamera.transform.position = p;
            lockOnCamera.transform.position = p;
        }

        void LateUpdate()
        {
            if (Watching && watchElapsed < watchMoveTime) MoveWatch(Time.deltaTime);
        }

        /// <summary>目送中把鏡頭整個停住（不再轉頭），例如摔死之後等戰敗畫面。</summary>
        public void HoldWatch()
        {
            if (!Watching) return;
            Watch(freeLookCamera, null);
            Watch(lockOnCamera, null);
        }

        /// <summary>結束目送：兩台鏡頭照原本的設定跟著玩家（瞬間接上，不從目送的位置追過去）。</summary>
        public void EndWatch()
        {
            if (!Watching) return;
            Watching = false;
            Restore(freeLookCamera, savedFree);
            Restore(lockOnCamera, savedLock);
            freeLookCamera.PreviousStateIsValid = false;
            lockOnCamera.PreviousStateIsValid = false;
        }

        static WatchSaved Save(CinemachineCamera cam) => new WatchSaved
        {
            tracking = cam.Target.TrackingTarget,
            lookAt = cam.Target.LookAtTarget,
            customLookAt = cam.Target.CustomLookAtTarget,
        };

        static void Watch(CinemachineCamera cam, Transform target)
        {
            cam.Target.TrackingTarget = null; // 沒有跟隨目標：位置不動
            cam.Target.CustomLookAtTarget = true;
            cam.Target.LookAtTarget = target;
        }

        static void Restore(CinemachineCamera cam, WatchSaved saved)
        {
            cam.Target.TrackingTarget = saved.tracking;
            cam.Target.CustomLookAtTarget = saved.customLookAt;
            cam.Target.LookAtTarget = saved.lookAt;
        }

        /// <summary>把自由視角轉到玩家背後、面向 lookAt（水平），俯仰回到預設。鎖定中要先解除（PlayerController.ClearLockTarget）。</summary>
        public void ResetBehind(Vector3 lookAt)
        {
            Vector3 to = lookAt - player.transform.position;
            if (to.x * to.x + to.z * to.z > 1e-4f)
                freeLookOrbit.HorizontalAxis.Value = freeLookOrbit.HorizontalAxis.ClampValue(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            SetFreePitch(freeLookOrbit.VerticalAxis.Center);
        }

        // 自由視角的俯仰設成 basePitch（不含構圖偏移），再加上目前的偏移
        void SetFreePitch(float basePitch)
        {
            ref var p = ref freeLookOrbit.VerticalAxis;
            p.Value = p.ClampValue(basePitch + appliedFreePitch);
            appliedFreePitch = p.Value - basePitch;
        }

        /// <summary>
        /// 登記（或更新）一個來源的構圖偏移：權重在 blendIn 秒內淡到 1（已經在 1 時直接換成新的值）。
        /// 每幀呼叫來跟著變的值（例如玩家被擊飛的高度）也可以。
        /// </summary>
        public void SetFraming(string key, CameraFraming value, float blendIn)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (!framings.TryGetValue(key, out var e))
            {
                e = new FramingEntry();
                framings[key] = e;
            }
            e.value = value;
            e.targetWeight = 1f;
            e.rate = blendIn > 0f ? 1f / blendIn : float.PositiveInfinity;
        }

        /// <summary>換掉一個已經登記的來源的偏移值，淡入的進度不變；沒有這個來源時不做事。</summary>
        public void UpdateFraming(string key, CameraFraming value)
        {
            if (!string.IsNullOrEmpty(key) && framings.TryGetValue(key, out var e)) e.value = value;
        }

        /// <summary>收掉一個來源的構圖偏移：權重在 blendOut 秒內淡到 0 後移除。沒有這個來源時不做事。</summary>
        public void ClearFraming(string key, float blendOut)
        {
            if (string.IsNullOrEmpty(key) || !framings.TryGetValue(key, out var e)) return;
            e.targetWeight = 0f;
            e.rate = blendOut > 0f ? 1f / blendOut : float.PositiveInfinity;
        }

        /// <summary>
        /// 自由視角慢慢轉到玩家背後、面向 point（俯仰也回到預設）：smoothTime 是平滑時間，玩家轉視角時讓開、停手 idleDelay 秒後再接著轉；
        /// 玩家離 point 水平不到 nearDistance 時不轉（方向會亂跳）。鎖定中不作用，解除鎖定後接手。
        /// </summary>
        public void SetFocus(Vector3 point, float smoothTime, float idleDelay, float nearDistance)
        {
            if (!focusing)
            {
                focusYawVelocity = focusPitchVelocity = 0f;
                sinceLook = idleDelay; // 剛開始時立刻轉
            }
            focusing = true;
            focusPoint = point;
            focusSmoothTime = Mathf.Max(0.01f, smoothTime);
            focusIdleDelay = idleDelay;
            focusNear = nearDistance;
        }

        /// <summary>不再看向 SetFocus 的點；視角停在目前的角度，交還給玩家。</summary>
        public void ClearFocus() => focusing = false;

        /// <summary>正在看向 SetFocus 的點（Debug 與驗收讀）。</summary>
        public bool Focusing => focusing;

        void UpdateFocus()
        {
            sinceLook += Time.deltaTime;
            if (!focusing || player == null || Time.deltaTime <= 0f) return;
            Vector3 to = focusPoint - player.transform.position;
            to.y = 0f;
            float weight = Mathf.InverseLerp(focusNear * 0.5f, focusNear, to.magnitude);
            if (sinceLook < focusIdleDelay || weight <= 0f)
            {
                focusYawVelocity = focusPitchVelocity = 0f;
                return;
            }
            float smooth = focusSmoothTime / weight;
            ref var h = ref freeLookOrbit.HorizontalAxis;
            h.Value = h.ClampValue(Mathf.SmoothDampAngle(h.Value, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, ref focusYawVelocity, smooth));
            ref var p = ref freeLookOrbit.VerticalAxis;
            p.Value = Mathf.SmoothDamp(p.Value, p.ClampValue(p.Center + appliedFreePitch), ref focusPitchVelocity, smooth);
        }

        /// <summary>這個來源目前有沒有登記（還在淡出也算）。</summary>
        public bool HasFraming(string key) => !string.IsNullOrEmpty(key) && framings.ContainsKey(key);

        // 各來源淡入淡出、相加，套到兩台鏡頭（鎖定視角的距離與俯仰在 UpdateLockOnFraming 加）
        void UpdateFraming()
        {
            if (framings.Count == 0 && framing.IsZero && Mathf.Approximately(appliedFreePitch, 0f)) return;
            float dt = Time.timeScale > 0f ? Time.unscaledDeltaTime : 0f;
            var total = new CameraFraming();
            finishedFramings.Clear();
            foreach (var pair in framings)
            {
                var e = pair.Value;
                e.weight = float.IsPositiveInfinity(e.rate) ? e.targetWeight : Mathf.MoveTowards(e.weight, e.targetWeight, e.rate * dt);
                if (e.targetWeight <= 0f && e.weight <= 0f) finishedFramings.Add(pair.Key);
                else total += e.value * Mathf.SmoothStep(0f, 1f, e.weight);
            }
            foreach (var key in finishedFramings) framings.Remove(key);
            framing = total;

            if (freeRadius > 0f) freeLookOrbit.Radius = Mathf.Max(1f, freeRadius + framing.distance);
            ref var p = ref freeLookOrbit.VerticalAxis;
            float before = p.Value;
            p.Value = p.ClampValue(p.Value + framing.pitch - appliedFreePitch);
            appliedFreePitch += p.Value - before;
            if (framings.Count == 0) appliedFreePitch = 0f; // 全部收掉：被範圍夾掉的部分不再追回
            // riseHeight：軌道與看的點一起往上（鏡頭升高、視線角度不變）
            freeLookOrbit.TargetOffset = new Vector3(freeLookOrbit.TargetOffset.x, freeOrbitHeight + framing.riseHeight, freeLookOrbit.TargetOffset.z);
            lockOnOrbit.TargetOffset = new Vector3(lockOnOrbit.TargetOffset.x, lockOnOrbitHeight + framing.riseHeight, lockOnOrbit.TargetOffset.z);
            SetFov(freeLookCamera, freeFov + framing.fov);
            SetFov(lockOnCamera, lockOnFov + framing.fov);
            if (freeComposer != null) freeComposer.TargetOffset = new Vector3(freeComposer.TargetOffset.x, freeLookHeight + framing.lookHeight + framing.riseHeight * FreeRiseAimScale(), freeComposer.TargetOffset.z);
            if (lockOnComposer != null) lockOnComposer.TargetOffset = new Vector3(lockOnComposer.TargetOffset.x, lockOnLookHeight + framing.lookHeight + framing.riseHeight, lockOnComposer.TargetOffset.z);
        }

        static void SetFov(CinemachineCamera cam, float fov)
        {
            var lens = cam.Lens;
            lens.FieldOfView = Mathf.Clamp(fov, 10f, 110f);
            cam.Lens = lens;
        }

        // 鏡頭被擋住、被拉近跟隨點時（岩板就在玩家背後），升高的看的點照比例降回來，不然近距離看著頭上 riseHeight 的點會變成往上看
        float FreeRiseAimScale()
        {
            if (framing.riseHeight <= 0.01f || freeLookOrbit.Radius <= 0.01f || freeLookCamera.Follow == null) return 1f;
            var state = freeLookCamera.State;
            Vector3 toCam = state.RawPosition + state.PositionCorrection - freeLookCamera.Follow.position;
            float pitchRad = freeLookOrbit.VerticalAxis.Value * Mathf.Deg2Rad;
            float desired = freeLookOrbit.Radius * Mathf.Cos(pitchRad);
            if (desired <= 0.01f) return 1f;
            // 水平距離的比例：被擠到玩家身後很近時，看的點幾乎回到原本的高度
            return Mathf.Clamp01(new Vector2(toCam.x, toCam.z).magnitude / desired);
        }

        void SetTarget(LockOnTarget target)
        {
            if (target == CurrentTarget) return;

            // 解除時先不移出群組：鎖定鏡頭還要混出一段時間，馬上移出的話群組只剩玩家（腳底），鏡頭會在混合中猛然往下看。
            // 等鎖定鏡頭完全不在畫面上（Update 裡）才移出
            if (CurrentTarget != null) leavingMember = CurrentTarget.AimPoint;
            if (target != null)
            {
                bool stillMember = leavingMember != null && leavingMember == target.AimPoint;
                if (leavingMember != null && !stillMember) lockOnGroup.RemoveMember(leavingMember);
                leavingMember = null;
                if (!stillMember) lockOnGroup.AddMember(target.AimPoint, 1f, target.FramingRadius);
                if (CurrentTarget == null)
                {
                    // 從自由視角目前的方向與俯仰開始轉向目標，兩台鏡頭起點一致，混合時不會跳；俯仰與距離再平滑轉到目標的設定
                    lockYaw = freeLookOrbit.HorizontalAxis.Value;
                    lockYawVelocity = lockPitchVelocity = lockDistanceVelocity = 0f;
                    lockOnOrbit.HorizontalAxis.Value = lockYaw;
                    lockOnOrbit.VerticalAxis.Value = lockOnOrbit.VerticalAxis.ClampValue(freeLookOrbit.VerticalAxis.Value);
                    freePitchBeforeLock = freeLookOrbit.VerticalAxis.Value - appliedFreePitch; // 不含構圖偏移（T45）：解除時再加上當時的偏移
                }
            }
            else
            {
                // 解除時水平方向從鎖定鏡頭目前的角度接手（不會跳回鎖定前的方向），俯仰回到鎖定前的角度，不帶走目標的鎖定仰角
                freeLookOrbit.HorizontalAxis.Value = lockOnOrbit.HorizontalAxis.Value;
                SetFreePitch(freePitchBeforeLock);
            }

            CurrentTarget = target;
            SetLockOnCameraLive(target != null);
        }

        void SetLockOnCameraLive(bool live)
        {
            lockOnCamera.Priority = freeLookCamera.Priority.Value + (live ? 1 : -1);
        }

        // 鏡頭轉到玩家背後、朝向目標
        void UpdateLockOnYaw()
        {
            Vector3 to = CurrentTarget.transform.position - player.transform.position;
            if (to.x * to.x + to.z * to.z < 1e-4f) return;
            float desired = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            lockYaw = Mathf.SmoothDampAngle(lockYaw, desired, ref lockYawVelocity, lockOnYawSmoothTime);
            lockOnOrbit.HorizontalAxis.Value = lockOnOrbit.HorizontalAxis.ClampValue(lockYaw);
        }

        // 鎖定鏡頭的俯仰與距離轉到目標的構圖設定（LockOnTarget），換目標時也平滑過去
        void UpdateLockOnFraming()
        {
            ref var pitch = ref lockOnOrbit.VerticalAxis;
            float targetPitch = pitch.ClampValue(CurrentTarget.LockOnPitch + framing.pitch);
            pitch.Value = Mathf.SmoothDamp(pitch.Value, targetPitch, ref lockPitchVelocity, lockOnFramingSmoothTime);
            float targetDistance = CurrentTarget.LockOnDistance > 0f ? CurrentTarget.LockOnDistance : defaultLockDistance;
            if (targetDistance > 0f) targetDistance = Mathf.Max(1f, targetDistance + framing.distance);
            if (targetDistance > 0f)
                lockOnOrbit.Radius = Mathf.SmoothDamp(lockOnOrbit.Radius, targetDistance, ref lockDistanceVelocity, lockOnFramingSmoothTime);
        }

        // 滑鼠以像素位移計（度/像素），搖桿以角速度計（度/秒）
        void ApplyLook()
        {
            Vector2 v = lookAction.ReadValue<Vector2>();
            bool fromPointer = lookAction.activeControl?.device is Pointer;
            if (fromPointer && lockCursor && Cursor.lockState != CursorLockMode.Locked) v = Vector2.zero;
            // 鎖定游標時會把游標瞬移到畫面中央，那一下的位移不能當成轉鏡頭
            if (skipPointerFrames > 0)
            {
                skipPointerFrames--;
                if (fromPointer) v = Vector2.zero;
            }

            Vector2 delta = fromPointer ? v * Stats.mouseSensitivity : v * (Stats.stickSensitivity * Time.deltaTime);
            if (options != null) delta *= options.LookSensitivity;
            if (delta.sqrMagnitude > 1e-4f) sinceLook = 0f;
            ref var h = ref freeLookOrbit.HorizontalAxis;
            ref var p = ref freeLookOrbit.VerticalAxis;
            h.Value = h.ClampValue(h.Value + delta.x);
            p.Value = p.ClampValue(p.Value + (options != null && options.InvertLookY ? delta.y : -delta.y));
        }

        void UpdateCursor()
        {
            if (!lockCursor || CursorReleased) return;
            var mouse = Mouse.current; // Esc 交給 ESC 選單（PauseMenuUI 用 SetCursorReleased 放開）
            if (mouse != null && mouse.leftButton.wasPressedThisFrame && Cursor.lockState != CursorLockMode.Locked)
                SetCursorLocked(true);
        }

        void SetCursorLocked(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
            if (locked) skipPointerFrames = 3;
        }
    }
}
