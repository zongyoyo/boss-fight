using System;
using UnityEngine;
using UnityEngine.Timeline;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 演出 Timeline 的音效軌（Dec 9）：片段是音效 ID（SoundCueClip），檔案與音量在音效對照表。
    /// 繼承 Timeline 的 AudioTrack，排程、緩衝、淡入淡出、軌道音量與編輯模式的預覽都照 AudioTrack；綁定一樣是 AudioSource（演出物件上的 cutsceneSources）。
    /// </summary>
    [Serializable]
    [TrackClipType(typeof(SoundCueClip))]
    [TrackBindingType(typeof(AudioSource))]
    [TrackColor(0.98f, 0.62f, 0.2f)]
    public class SoundCueTrack : AudioTrack
    {
    }
}
