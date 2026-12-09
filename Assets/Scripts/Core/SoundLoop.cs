using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 場景裡循環播放的環境音（休息區的營火與鳥叫、序章的風與鳥叫、狂戰貓場景的雨）：同一物件上的 AudioSource 播 sound 這個音效 ID（Dec 9）。
    /// Awake 時從音效對照表填 AudioSource 的檔案與音量（音量 = 那一列的音量）、設成循環並開始播（playOnStart 關掉就不播）。
    /// AudioSource 自己的 Play On Awake 要關著（那時還沒有檔案，Unity 會警告）；Builder 建的都關著。
    /// 比 AudioManager 早跑（DefaultExecutionOrder），登記在 AudioManager.ambientSources 的（雨聲）會以這個音量為基準乘上玩家的音效音量。
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [RequireComponent(typeof(AudioSource))]
    [DisallowMultipleComponent]
    public class SoundLoop : MonoBehaviour
    {
        [Tooltip("循環播放的聲音（音效 ID）")]
        [SerializeField] SoundId sound;
        [Tooltip("進場景就開始播")]
        [SerializeField] bool playOnStart = true;

        public SoundId Sound => sound;

        void Awake()
        {
            var source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            var table = SoundTable.Load();
            var entry = table != null ? table.Find(sound) : null;
            var clip = entry?.PickClip();
            source.loop = true;
            if (clip == null) return;
            source.clip = clip;
            source.volume = entry.volume;
            source.pitch = entry.PickPitch();
            if (playOnStart && isActiveAndEnabled) source.Play();
        }
    }
}
