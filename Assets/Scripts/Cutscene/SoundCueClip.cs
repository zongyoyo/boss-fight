using System;
using System.Reflection;
using BossFight.Core;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Playables;
using UnityEngine.Timeline;
#if UNITY_EDITOR
using System.ComponentModel;
#endif

namespace BossFight.Cutscene
{
    /// <summary>
    /// 演出 Timeline 的一個音效片段（Dec 9）：播 sound 這個音效 ID（音效對照表隨機挑一個檔案，音量 = 那一列的音量）。
    /// 放在 SoundCueTrack 上；片段的開始、長度、淡入淡出照 Timeline。音高隨機不套用（Timeline 的音效片段沒有音高）。
    /// </summary>
    [Serializable]
#if UNITY_EDITOR
    [DisplayName("Sound Cue")]
#endif
    public class SoundCueClip : PlayableAsset, ITimelineClipAsset
    {
        [Tooltip("播的聲音（音效對照表的 ID）")]
        public SoundId sound;
        [Tooltip("片段比聲音長時循環播放")]
        public bool loop;

        // Timeline 的 AudioTrack 要每個音效片段帶一份 AudioClipProperties（Timeline 內部型別，存片段音量），只能用反射建
        static readonly Type ClipPropertiesType = typeof(AudioTrack).Assembly.GetType("UnityEngine.Timeline.AudioClipProperties");
        static readonly FieldInfo ClipVolumeField = ClipPropertiesType?.GetField("volume");
        static readonly MethodInfo SetScriptInstance = typeof(PlayableHandle).GetMethod("SetScriptInstance", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        static bool reportedMissingType;

        SoundEntry Entry
        {
            get
            {
                var table = SoundTable.Load();
                return table != null ? table.Find(sound) : null;
            }
        }

        /// <summary>播一次的長度（第一個檔案）；沒有檔案時用 Timeline 的預設長度。</summary>
        public override double duration
        {
            get
            {
                var entry = Entry;
                var clip = entry != null && entry.HasClip ? entry.clips[0] : null;
                return clip != null ? (double)clip.samples / clip.frequency : base.duration;
            }
        }

        public ClipCaps clipCaps => ClipCaps.ClipIn | ClipCaps.SpeedMultiplier | ClipCaps.Blending | (loop ? ClipCaps.Looping : ClipCaps.None);

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var entry = Entry;
            var clip = entry?.PickClip();
            if (clip == null) return Playable.Null;
            if (ClipPropertiesType == null || ClipVolumeField == null || SetScriptInstance == null)
            {
                if (!reportedMissingType) Debug.LogError("[Sound] 找不到 Timeline 的 AudioClipProperties，演出的音效片段不能播（Timeline 套件改版了？）");
                reportedMissingType = true;
                return Playable.Null;
            }
            var playable = AudioClipPlayable.Create(graph, clip, loop);
            var properties = Activator.CreateInstance(ClipPropertiesType, true);
            ClipVolumeField.SetValue(properties, Mathf.Clamp01(entry.volume));
            SetScriptInstance.Invoke(playable.GetHandle(), new[] { properties });
            return playable;
        }
    }
}
