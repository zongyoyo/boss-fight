using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace BossFight.Core
{
    /// <summary>音量的種類。</summary>
    public enum VolumeChannel
    {
        /// <summary>主音量：AudioListener.volume，所有聲音。</summary>
        Master,
        /// <summary>戰鬥音樂。</summary>
        Music,
        /// <summary>戰鬥音效、演出的 Timeline 音軌、選單試聽。</summary>
        Sfx,
    }

    /// <summary>
    /// 玩家設定（ESC 選單的「設定」與「難度」）：音量（主音量、音樂、音效，0..1）、開發者模式、改鍵、難度。存在 PlayerPrefs，重試（重新載入場景）與下次啟動都會套用；
    /// 沒有存檔時用 GameOptionsData 的預設值。改鍵存的是 Project-wide Input Actions（InputSystem.actions）的 binding override JSON，Awake 時套回去。
    /// 這裡只放設定值與存檔，怎麼套用由訂閱方決定：音量是 AudioManager，開發者模式是 Debug 的 DeveloperMode，
    /// 難度是 BattleManager（Awake 時讀 Difficulty，交給玩家與 Boss；戰鬥中改了要重新挑戰才生效）。
    /// Start 時把目前的值各送一次 OnVolumeChanged／OnDeveloperModeChanged／OnDifficultyChanged，訂閱方在 OnEnable 訂閱就會拿到初始值，不用另外讀欄位。
    /// DefaultExecutionOrder(-1200)：先讀設定，再由 SceneFlow（-1100）分流，PlayerSpawner（-1000）最後生成玩家。
    /// </summary>
    [DefaultExecutionOrder(-1200)]
    [DisallowMultipleComponent]
    public class GameOptions : MonoBehaviour
    {
        const string KeyPrefix = "BossFight.Options.";
        const string BindingsKey = KeyPrefix + "Bindings";
        const string DeveloperModeKey = KeyPrefix + "DeveloperMode";
        const string DifficultyKey = KeyPrefix + "Difficulty";
        const string SkipPrologueKey = KeyPrefix + "SkipPrologue";
        const string BerserkerBellKey = KeyPrefix + "BerserkerBellSound";
        const string LookSensitivityKey = KeyPrefix + "LookSensitivity";
        const string InvertLookYKey = KeyPrefix + "InvertLookY";
        const string CameraShakeKey = KeyPrefix + "CameraShake";

        [Tooltip("沒有存檔時的預設值")]
        [SerializeField] GameOptionsData data;

        /// <summary>某一種音量改變（Start 時每種也各送一次初始值）。</summary>
        public event Action<VolumeChannel, float> OnVolumeChanged;
        /// <summary>開發者模式開關改變（Start 時也送一次初始值）。</summary>
        public event Action<bool> OnDeveloperModeChanged;
        /// <summary>難度改變（Start 時也送一次初始值）。</summary>
        public event Action<Difficulty> OnDifficultyChanged;
        /// <summary>開發者的略過序章設定（Start 也送一次初始值）。</summary>
        public event Action<bool> OnSkipPrologueChanged;
        /// <summary>狂戰貓鈴聲（測試）的偏好改變（Start 也送一次初始值）。</summary>
        public event Action<bool> OnBerserkerBellSoundChanged;

        /// <summary>視角靈敏度、上下反轉或鏡頭震動強度改變（Start 也送一次初始值）；值讀屬性。</summary>
        public event Action OnViewOptionsChanged;

        /// <summary>視角靈敏度倍率（乘在角色與拍照模式的靈敏度上）。</summary>
        public float LookSensitivity { get; private set; } = 1f;
        public bool InvertLookY { get; private set; }
        /// <summary>鏡頭震動強度 0..1。</summary>
        public float CameraShake { get; private set; } = 1f;
        public float MinLookSensitivity => data != null ? data.minLookSensitivity : 1f;
        public float MaxLookSensitivity => data != null ? data.maxLookSensitivity : 1f;

        /// <summary>狂戰貓鈴聲（測試）的偏好；實際響不響看 BerserkerBellSoundOn。</summary>
        public bool BerserkerBellSound { get; private set; }
        /// <summary>狂戰貓刀柄的鈴聲要不要響（試玩回饋 1）：開發者模式開著而且勾了才響，正式版一律不響。</summary>
        public bool BerserkerBellSoundOn
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
                return DeveloperMode && BerserkerBellSound;
#else
                return false;
#endif
            }
        }

        public bool SkipPrologue { get; private set; }
        /// <summary>正式版不接受開發者略過。開發者模式每次開或關都把「略過序章」清成關（Dec 11 使用者決定：打開開發者模式時不預設略過）。</summary>
        public bool CanSkipPrologue
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || BOSSFIGHT_DEV_TOOLS
                return DeveloperMode && SkipPrologue;
#else
                return false;
#endif
            }
        }

        public bool DeveloperMode { get; private set; }
        /// <summary>存檔的難度；這一場套用的是 BattleManager Awake 時讀到的值。</summary>
        public Difficulty Difficulty { get; private set; }

        static readonly VolumeChannel[] Channels = (VolumeChannel[])Enum.GetValues(typeof(VolumeChannel));
        readonly float[] volumes = new float[Channels.Length];

        public float GetVolume(VolumeChannel channel) => volumes[(int)channel];

        void Awake()
        {
            foreach (var channel in Channels)
                volumes[(int)channel] = Mathf.Clamp01(PlayerPrefs.GetFloat(VolumeKey(channel), DefaultVolume(channel)));
            DeveloperMode = PlayerPrefs.GetInt(DeveloperModeKey, data != null && data.defaultDeveloperMode ? 1 : 0) != 0;
            SkipPrologue = PlayerPrefs.GetInt(SkipPrologueKey, data != null && data.defaultSkipPrologue ? 1 : 0) != 0;
            if (!DeveloperMode && SkipPrologue)
            {
                // 舊版在開發者模式關掉時保留了「略過序章」：清掉，下次打開開發者模式時才不會直接略過
                SkipPrologue = false;
                PlayerPrefs.SetInt(SkipPrologueKey, 0);
            }
            BerserkerBellSound = PlayerPrefs.GetInt(BerserkerBellKey, data != null && data.defaultBerserkerBellSound ? 1 : 0) != 0;
            if (data != null)
            {
                LookSensitivity = ClampSensitivity(PlayerPrefs.GetFloat(LookSensitivityKey, data.defaultLookSensitivity));
                InvertLookY = PlayerPrefs.GetInt(InvertLookYKey, data.defaultInvertLookY ? 1 : 0) != 0;
                CameraShake = Mathf.Clamp01(PlayerPrefs.GetFloat(CameraShakeKey, data.defaultCameraShake));
            }
            int difficulty = PlayerPrefs.GetInt(DifficultyKey, (int)(data != null ? data.defaultDifficulty : Difficulty.Hard));
            Difficulty = Enum.IsDefined(typeof(Difficulty), difficulty) ? (Difficulty)difficulty : Difficulty.Hard;
            LoadBindings();
        }

        void Start()
        {
            foreach (var channel in Channels) OnVolumeChanged?.Invoke(channel, volumes[(int)channel]);
            OnDeveloperModeChanged?.Invoke(DeveloperMode);
            OnDifficultyChanged?.Invoke(Difficulty);
            OnSkipPrologueChanged?.Invoke(SkipPrologue);
            OnBerserkerBellSoundChanged?.Invoke(BerserkerBellSound);
            OnViewOptionsChanged?.Invoke();
        }

        void OnDisable() => PlayerPrefs.Save();

        public void SetVolume(VolumeChannel channel, float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(volumes[(int)channel], value)) return;
            volumes[(int)channel] = value;
            PlayerPrefs.SetFloat(VolumeKey(channel), value);
            OnVolumeChanged?.Invoke(channel, value);
        }

        float ClampSensitivity(float value) => Mathf.Clamp(value, MinLookSensitivity, MaxLookSensitivity);

        public void SetLookSensitivity(float value)
        {
            value = ClampSensitivity(value);
            if (Mathf.Approximately(LookSensitivity, value)) return;
            LookSensitivity = value;
            PlayerPrefs.SetFloat(LookSensitivityKey, value);
            OnViewOptionsChanged?.Invoke();
        }

        public void SetInvertLookY(bool on)
        {
            if (InvertLookY == on) return;
            InvertLookY = on;
            PlayerPrefs.SetInt(InvertLookYKey, on ? 1 : 0);
            OnViewOptionsChanged?.Invoke();
        }

        public void SetCameraShake(float value)
        {
            value = Mathf.Clamp01(value);
            if (Mathf.Approximately(CameraShake, value)) return;
            CameraShake = value;
            PlayerPrefs.SetFloat(CameraShakeKey, value);
            OnViewOptionsChanged?.Invoke();
        }

        public void SetDeveloperMode(bool on)
        {
            if (DeveloperMode == on) return;
            SetSkipPrologue(false); // Dec 11：開關開發者模式時「略過序章」回到關（在換模式之前，序章不會因為打開開發者模式就被送回休息區）
            DeveloperMode = on;
            PlayerPrefs.SetInt(DeveloperModeKey, on ? 1 : 0);
            OnDeveloperModeChanged?.Invoke(on);
        }

        public void SetSkipPrologue(bool on)
        {
            if (SkipPrologue == on) return;
            SkipPrologue = on;
            PlayerPrefs.SetInt(SkipPrologueKey, on ? 1 : 0);
            PlayerPrefs.Save();
            OnSkipPrologueChanged?.Invoke(on);
        }

        public void SetBerserkerBellSound(bool on)
        {
            if (BerserkerBellSound == on) return;
            BerserkerBellSound = on;
            PlayerPrefs.SetInt(BerserkerBellKey, on ? 1 : 0);
            PlayerPrefs.Save();
            OnBerserkerBellSoundChanged?.Invoke(on);
        }

        /// <summary>改難度並立刻存檔；這一場不會變，要重新挑戰（重新載入場景）才套用。</summary>
        public void SetDifficulty(Difficulty difficulty)
        {
            if (Difficulty == difficulty) return;
            Difficulty = difficulty;
            PlayerPrefs.SetInt(DifficultyKey, (int)difficulty);
            PlayerPrefs.Save();
            OnDifficultyChanged?.Invoke(difficulty);
        }

        /// <summary>把 InputSystem.actions 目前的 binding override 存起來（改鍵、恢復預設之後呼叫）。</summary>
        public void SaveBindings()
        {
            var actions = InputSystem.actions;
            if (actions == null) return;
            PlayerPrefs.SetString(BindingsKey, actions.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        // 沒有存檔時也清掉 override：Editor 裡 Project-wide Actions 是同一份資產，上一次 Play 的改鍵可能還留在記憶體
        static void LoadBindings()
        {
            var actions = InputSystem.actions;
            if (actions == null) return;
            string json = PlayerPrefs.GetString(BindingsKey, string.Empty);
            if (string.IsNullOrEmpty(json)) actions.RemoveAllBindingOverrides();
            else actions.LoadBindingOverridesFromJson(json);
        }

        float DefaultVolume(VolumeChannel channel)
        {
            if (data == null) return 1f;
            switch (channel)
            {
                case VolumeChannel.Music: return data.defaultMusicVolume;
                case VolumeChannel.Sfx: return data.defaultSfxVolume;
                default: return data.defaultMasterVolume;
            }
        }

        static string VolumeKey(VolumeChannel channel) => KeyPrefix + "Volume." + channel;
    }
}
