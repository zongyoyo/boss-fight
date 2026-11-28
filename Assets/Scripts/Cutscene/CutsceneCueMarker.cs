using System;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 演出交給上層的提示點。SequenceEnd 是正常播完的標記（CutsceneDirector 自己處理），其他由上層流程（PrologueCutsceneFlow）
    /// 指揮對白與角色；Cutscene 不引用上層。新增種類往後加，不要插在中間（資產存的是數字）。
    /// </summary>
    public enum CutsceneCue
    {
        None,
        SequenceEnd,
        TransitionLine,
        Power,
        Farewell,
        FlowerEmerge,
        Surprise,
        FlowerBurrow,
        /// <summary>序章開場：中央土堆動一下（菊花還藏在土裡）。</summary>
        MoundPeek,
        /// <summary>狂戰貓轉階段（T43）：瞳孔縮成細線。</summary>
        BerserkerPupils,
        /// <summary>狂戰貓轉階段：全身炸毛、仰天咆哮、推開玩家。</summary>
        BerserkerRoar,
        /// <summary>狂戰貓轉階段：刀身裂紋透出暗紅光。</summary>
        BerserkerBladeGlow,
        /// <summary>狂戰貓登場（T45）：睡夢中耳朵轉動。</summary>
        BerserkerIntroEar,
        /// <summary>狂戰貓登場：伸懶腰。</summary>
        BerserkerIntroStretch,
        /// <summary>狂戰貓登場：打哈欠。</summary>
        BerserkerIntroYawn,
        /// <summary>狂戰貓登場：單手拔起重刃刀。</summary>
        BerserkerIntroDraw,
        /// <summary>狂戰貓登場：刀扛上肩。</summary>
        BerserkerIntroShoulder,
        /// <summary>狂戰貓登場：咆哮。</summary>
        BerserkerIntroRoar,
        /// <summary>狂戰貓登場：放下刀成「無」架式（之後混回戰鬥視角）。</summary>
        BerserkerIntroReady,
    }

    /// <summary>Timeline 標記：播到時把 kind 交給 CutsceneDirector.OnCue。</summary>
    public class CutsceneCueMarker : Marker, INotification, INotificationOptionProvider, ISerializationCallbackReceiver
    {
        [Tooltip("交給上層的提示種類")] public CutsceneCue kind;
        // 舊版存字串；讀到時轉成 kind（重新存檔後就清空）
        [SerializeField, HideInInspector] string cue;

        public PropertyName id => new PropertyName(nameof(CutsceneCueMarker));
        public NotificationFlags flags => NotificationFlags.TriggerOnce;

        void ISerializationCallbackReceiver.OnBeforeSerialize() { }

        void ISerializationCallbackReceiver.OnAfterDeserialize()
        {
            if (string.IsNullOrEmpty(cue)) return;
            if (kind == CutsceneCue.None && Enum.TryParse(cue, out CutsceneCue parsed)) kind = parsed;
            cue = null;
        }
    }
}
