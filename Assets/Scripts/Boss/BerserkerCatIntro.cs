using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓登場演出（T45，`docs/boss-berserker-cat.md`「登場」）的動作：Boss 根物件上。
    /// 演出（Cutscene 層的 BerserkerCatIntroStage 照 Timeline 的提示點）依序呼叫：
    /// BeginSleep（開始播：趴在橫放地上的刀上睡覺、呼嚕）→ TwitchEar（玩家走近，耳朵轉動）→ Stretch（伸懶腰，讓玩家看清體型與刀長）→
    /// Yawn（坐起來打哈欠）→ Draw（單手把刀拔起）→ Shoulder（扛上肩 = 左上架式）→ Roar（咆哮；登場的咆哮不推開，玩家在遠處）→
    /// Finish（演出結束或跳過：收掉登場的姿勢，回到「無」架式開打）。
    /// 跳過演出時中間的提示點不會送，Finish 一次回到開打的樣子。這裡的數字都是純視覺參數。
    /// </summary>
    [RequireComponent(typeof(BossController))]
    [DisallowMultipleComponent]
    public class BerserkerCatIntro : MonoBehaviour
    {
        [Tooltip("狂戰貓的程序化姿勢")]
        [SerializeField] BerserkerCatPoser poser;
        [Tooltip("睡覺時的呼嚕")]
        [SerializeField] BerserkerCatPurr purr;
        [Tooltip("拔刀舉起的時間（秒，視覺）")]
        [Min(0.01f)] [SerializeField] float drawTime = 0.35f;

        BossController boss;

        /// <summary>登場演出進行中（BeginSleep 到 Finish）。</summary>
        public bool Playing { get; private set; }
        /// <summary>最近一個執行的步驟（Debug 與驗收讀）。</summary>
        public string LastStep { get; private set; } = string.Empty;

        void Awake() => boss = GetComponent<BossController>();

        /// <summary>開始播：馬上擺成趴在刀上睡覺。</summary>
        public void BeginSleep()
        {
            Playing = true;
            Step(GameText.Get("debug.berserker_cat_intro.begin_sleep.0"));
            if (purr != null) purr.SetExternal(true);
            if (poser == null) return;
            poser.ClearMovePose();
            poser.SetEarsFlat(false);
            poser.SetTail(BerserkerCatTail.Low);
            poser.SetAction(BerserkerCatAction.Sleep);
            poser.SetStanceImmediate(BerserkerCatStance.None);
        }

        public void TwitchEar()
        {
            if (!Playing) return;
            Step(GameText.Get("debug.berserker_cat_intro.twitch_ear.0"));
            if (poser != null) poser.TwitchEar(true);
        }

        public void Stretch()
        {
            if (!Playing) return;
            Step(GameText.Get("debug.berserker_cat_intro.stretch.0"));
            if (purr != null) purr.SetExternal(false);
            if (poser == null) return;
            poser.SetAction(BerserkerCatAction.None);
            poser.SetMovePose(BerserkerCatMovePose.IntroStretch, 0.9f, 0.6f);
        }

        public void Yawn()
        {
            if (!Playing) return;
            Step(GameText.Get("debug.berserker_cat_intro.yawn.0"));
            if (poser != null) poser.SetMovePose(BerserkerCatMovePose.IntroYawn, 0.6f, 0.6f);
            boss.NotifyImpact(BossImpactKind.BerserkerYawn, HeadPosition);
        }

        public void Draw()
        {
            if (!Playing) return;
            Step(GameText.Get("debug.berserker_cat_intro.draw.0"));
            if (poser == null) return;
            boss.NotifyImpact(BossImpactKind.BerserkerScrape, poser.SwordTip);
            poser.Swing(BerserkerCatMovePose.IntroDraw, drawTime);
        }

        public void Shoulder()
        {
            if (!Playing) return;
            Step(GameText.Get("debug.berserker_cat_intro.shoulder.0"));
            if (poser == null) return;
            poser.SetStanceVia(BerserkerCatStance.LeftShoulder, BerserkerCatMovePose.ShoulderVia, 0.35f); // 刀從臉前繞到左肩
        }

        public void Roar()
        {
            if (!Playing) return;
            Step(GameText.Get("debug.berserker_cat_intro.roar.0"));
            if (poser != null)
            {
                poser.Swing(BerserkerCatMovePose.Roar, 0.45f, BerserkerCatMovePose.RoarInhale, 0.6f); // 先放下刀縮身吸氣，再咆哮
                poser.SetTail(BerserkerCatTail.Bristle);
            }
            boss.NotifyImpact(BossImpactKind.BerserkerRoar, HeadPosition);
        }

        /// <summary>演出結束（播完或跳過）：回到「無」架式開打。</summary>
        public void Finish()
        {
            if (!Playing) return;
            Playing = false;
            Step(GameText.Get("debug.berserker_cat_intro.finish.0"));
            if (purr != null) purr.SetExternal(false);
            if (poser == null) return;
            poser.ClearMovePose();
            poser.SetAction(BerserkerCatAction.None);
            poser.SetTail(BerserkerCatTail.Low);
            poser.SetStance(BerserkerCatStance.None);
        }

        Vector3 HeadPosition => poser != null && poser.head != null ? poser.head.position : transform.position + Vector3.up * 2.6f;

        void Step(string name) => LastStep = name;
    }
}
