using System;
using UnityEngine;

namespace BossFight.Core
{
    /// <summary>一種事件的回饋：聲音（音效 ID，檔案與音量在音效對照表）與鏡頭震動強度。</summary>
    [Serializable]
    public struct FeedbackCue
    {
        [Tooltip("聲音（音效對照表的 ID；檔案、音量、變化版在表裡）。空的 = 沒有聲音")]
        public SoundId sound;
        [Tooltip("鏡頭震動強度（0 = 不震）；實際幅度再乘上 shakeScale")]
        [Min(0f)] public float shake;
        [Tooltip("這一種的震動長度（秒）；0 = 用共用的 shakeDuration（T45：狂戰貓的跳斬落地 0.3 秒）")]
        [Min(0f)] public float shakeDuration;

        public FeedbackCue(string sound, float shake)
        {
            this.sound = new SoundId(sound);
            this.shake = shake;
            shakeDuration = 0f;
        }
    }

    /// <summary>
    /// 戰鬥的打擊回饋（T11）：每個事件一個音效 ID（Dec 9 起聲音在音效對照表）與鏡頭震動，依重要程度分級（揮空、輕攻擊 &lt; 第三段、格擋 &lt; 重擊、被打中 &lt; 處決、Boss 撞牆、大迴旋落地）。
    /// 畫面停頓不在這裡：企劃書只有盾反停頓（PlayerStats.parryHitStop），其他事件不加。
    /// 玩家身上的 PlayerFeedback、Boss 身上的 BossImpactFeedback 讀，經同一物件上的 FeedbackEmitter 播放。
    /// </summary>
    [CreateAssetMenu(menuName = "BossFight/Combat Feedback", fileName = "CombatFeedback")]
    public class CombatFeedbackData : ScriptableObject
    {
        [Header("鏡頭震動")]
        [Tooltip("所有震動的總倍率；0 = 關掉鏡頭震動（不喜歡晃動的玩家用）")]
        [Min(0f)] public float shakeScale = 1f;
        [Tooltip("一次震動的長度（秒）")]
        [Min(0.01f)] public float shakeDuration = 0.25f;
        [Tooltip("震動傳得到的距離 (m)：鏡頭離事件越遠震得越小，超過就不震")]
        [Min(0.1f)] public float shakeDistance = 30f;
        [Tooltip("距離衰減的寬度（0 = 一離開事件點就開始變小，1 = 到很遠才變小）")]
        [Range(0f, 1f)] public float shakeSpread = 0.6f;

        [Header("玩家攻擊")]
        [Tooltip("輕攻擊揮刀（判定開始那一刻）")]
        public FeedbackCue swing = new FeedbackCue("sfx.player.swing", 0f);
        [Tooltip("重擊、處決揮刀")]
        public FeedbackCue heavySwing = new FeedbackCue("sfx.player.heavy_swing", 0f);
        [Tooltip("輕攻擊第 1、2 段命中")]
        public FeedbackCue hit = new FeedbackCue("sfx.player.hit", 0.12f);
        [Tooltip("輕攻擊第 3 段（最後一段）命中")]
        public FeedbackCue comboFinisherHit = new FeedbackCue("sfx.player.combo_finisher_hit", 0.22f);
        [Tooltip("重擊命中")]
        public FeedbackCue heavyHit = new FeedbackCue("sfx.player.heavy_hit", 0.4f);
        [Tooltip("處決命中")]
        public FeedbackCue executionHit = new FeedbackCue("sfx.player.execution_hit", 0.75f);
        [Tooltip("打到但沒有效果（Boss 無敵：轉階段、大迴旋浮空）")]
        public FeedbackCue hitDeflected = new FeedbackCue("sfx.player.hit_deflected", 0f);

        [Header("玩家防守")]
        [Tooltip("被直接打中")]
        public FeedbackCue hurt = new FeedbackCue("sfx.player.hurt", 0.45f);
        [Tooltip("舉盾擋下")]
        public FeedbackCue block = new FeedbackCue("sfx.player.block", 0.15f);
        [Tooltip("舉盾擋下但耐力歸零破防")]
        public FeedbackCue guardBreak = new FeedbackCue("sfx.player.guard_break", 0.45f);
        [Tooltip("盾反成功（畫面停頓照 PlayerStats.parryHitStop）")]
        public FeedbackCue parry = new FeedbackCue("sfx.player.parry", 0.3f);
        [Tooltip("無敵中被攻擊打到（翻滾閃過、受擊後無敵）")]
        public FeedbackCue evade = new FeedbackCue("sfx.player.evade", 0f);

        [Header("玩家動作")]
        public FeedbackCue roll = new FeedbackCue("sfx.player.roll", 0f);
        public FeedbackCue jump = new FeedbackCue("sfx.player.jump", 0f);
        [Tooltip("開始啃骨頭")]
        public FeedbackCue heal = new FeedbackCue("sfx.player.heal", 0f);
        [Tooltip("累積湊滿、多了一根骨頭")]
        public FeedbackCue boneEarned = new FeedbackCue("sfx.player.bone_earned", 0f);

        [Header("Boss 預兆（白光可擋、紅光不可擋，用聽的也分得出來）")]
        public FeedbackCue telegraphBlockable = new FeedbackCue("sfx.boss.telegraph_blockable", 0f);
        public FeedbackCue telegraphUnblockable = new FeedbackCue("sfx.boss.telegraph_unblockable", 0f);

        [Header("Boss 招式")]
        [Tooltip("貓掌每一下拍下去")]
        public FeedbackCue pawSwipe = new FeedbackCue("sfx.oiia_cat.paw_swipe", 0.08f);
        [Tooltip("三連拍第三下（帶電）")]
        public FeedbackCue pawFinisher = new FeedbackCue("sfx.oiia_cat.paw_finisher", 0.3f);
        [Tooltip("迴旋衝撞撞牆")]
        public FeedbackCue wallSlam = new FeedbackCue("sfx.oiia_cat.wall_slam", 0.65f);
        [Tooltip("扭屁股飛撲落地")]
        public FeedbackCue pounceLanding = new FeedbackCue("sfx.oiia_cat.pounce_landing", 0.3f);
        [Tooltip("幻影飛撲落地")]
        public FeedbackCue phantomLanding = new FeedbackCue("sfx.oiia_cat.phantom_landing", 0.12f);
        [Tooltip("衝擊波放出（每一圈）")]
        public FeedbackCue shockwave = new FeedbackCue("sfx.oiia_cat.shockwave", 0.25f);
        [Tooltip("一道落雷劈下")]
        public FeedbackCue lightning = new FeedbackCue("sfx.oiia_cat.lightning", 0.2f);
        [Tooltip("龍捲風成形")]
        public FeedbackCue tornado = new FeedbackCue("sfx.oiia_cat.tornado", 0.15f);
        [Tooltip("大迴旋落地")]
        public FeedbackCue grandSpinLanding = new FeedbackCue("sfx.oiia_cat.grand_spin_landing", 1f);

        [Header("大樹守衛招式（序章）")]
        [Tooltip("藤蔓橫掃、砸地每一段開判定")]
        public FeedbackCue vineStrike = new FeedbackCue("sfx.guardian.vine_strike", 0.15f);
        [Tooltip("葉刃、落葉每一波出手")]
        public FeedbackCue leafBlade = new FeedbackCue("sfx.guardian.leaf_blade", 0f);
        [Tooltip("樹根破土（突刺、環波、萬根齊發每一段）")]
        public FeedbackCue rootBurst = new FeedbackCue("sfx.guardian.root_burst", 0.3f);
        [Tooltip("種子炸彈爆炸")]
        public FeedbackCue seedBlast = new FeedbackCue("sfx.guardian.seed_blast", 0.25f);
        [Tooltip("呼喚孩子（守衛怒吼）")]
        public FeedbackCue summon = new FeedbackCue("sfx.guardian.summon", 0.2f);
        [Tooltip("二階段自損：樹皮剝落")]
        public FeedbackCue barkPeel = new FeedbackCue("sfx.guardian.bark_peel", 0f);

        [Header("狂戰貓招式（T39）")]
        [Tooltip("斜砍、反手斬揮出")]
        public FeedbackCue berserkerSlash = new FeedbackCue("sfx.berserker_cat.slash", 0.1f);
        [Tooltip("上斬揮出、帶起土石")]
        public FeedbackCue berserkerUpswing = new FeedbackCue("sfx.berserker_cat.upswing", 0.25f);
        [Tooltip("上斬被格擋（企劃書：中度震動）")]
        public FeedbackCue berserkerUpswingClash = new FeedbackCue("sfx.berserker_cat.upswing_clash", 0.45f);
        [Tooltip("水平斬轉一圈")]
        public FeedbackCue berserkerSpin = new FeedbackCue("sfx.berserker_cat.spin", 0.2f);
        [Tooltip("重踏、刀尖刮地（上斬、水平斬的前搖）")]
        public FeedbackCue berserkerScrape = new FeedbackCue("sfx.berserker_cat.scrape", 0.05f);
        [Tooltip("刀刃反光（架刀放刀前、快速斜砍）")]
        public FeedbackCue berserkerGlint = new FeedbackCue("sfx.berserker_cat.glint", 0f);
        [Tooltip("哈氣聲（不可格擋招的確認提示，跟紅眼閃同時；T40）")]
        public FeedbackCue berserkerHiss = new FeedbackCue("sfx.berserker_cat.hiss", 0f);
        [Tooltip("跳斬落地（企劃書：強烈震動）")]
        public FeedbackCue berserkerJumpLand = new FeedbackCue("sfx.berserker_cat.jump_land", 0.6f);
        [Tooltip("擲刃出手")]
        public FeedbackCue berserkerThrow = new FeedbackCue("sfx.berserker_cat.throw", 0.05f);
        [Tooltip("刀插進地面或牆邊")]
        public FeedbackCue berserkerSwordStick = new FeedbackCue("sfx.berserker_cat.sword_stick", 0.12f);
        [Tooltip("化為殘影消失（瞬刃劍氣）")]
        public FeedbackCue berserkerVanish = new FeedbackCue("sfx.berserker_cat.vanish", 0f);
        [Tooltip("劍氣揮出")]
        public FeedbackCue berserkerBladeWave = new FeedbackCue("sfx.berserker_cat.blade_wave", 0.15f);
        [Tooltip("空手的一爪：貓爪連擊每一下、壓制連抓（T41）")]
        public FeedbackCue berserkerClaw = new FeedbackCue("sfx.berserker_cat.claw", 0.05f);
        [Tooltip("飛撲壓制起撲")]
        public FeedbackCue berserkerPounce = new FeedbackCue("sfx.berserker_cat.pounce", 0.1f);
        [Tooltip("飛撲撲空、落地滑行")]
        public FeedbackCue berserkerPounceSlide = new FeedbackCue("sfx.berserker_cat.pounce_slide", 0.12f);
        [Tooltip("壓制後把玩家踢開")]
        public FeedbackCue berserkerKick = new FeedbackCue("sfx.berserker_cat.kick", 0.25f);
        [Tooltip("怒吼的咆哮（T42）：輕震")]
        public FeedbackCue berserkerRoar = new FeedbackCue("sfx.berserker_cat.roar", 0.15f);
        [Tooltip("回旋擲刃飛回手上（T43）")]
        public FeedbackCue berserkerCatch = new FeedbackCue("sfx.berserker_cat.catch", 0.08f);
        [Tooltip("狂嵐旋斬的每一圈（T43）")]
        public FeedbackCue berserkerWhirl = new FeedbackCue("sfx.berserker_cat.whirl", 0.15f);
        [Tooltip("轉階段時刀身裂紋亮起暗紅光（T43）")]
        public FeedbackCue berserkerRage = new FeedbackCue("sfx.berserker_cat.rage", 0.2f);
        [Tooltip("墜月三裂：岩板帶著碎石破土（T44）")]
        public FeedbackCue berserkerSlabRise = new FeedbackCue("sfx.berserker_cat.slab_rise", 0.2f);
        [Tooltip("墜月：刀擲上天化為刀月")]
        public FeedbackCue berserkerMoonRise = new FeedbackCue("sfx.berserker_cat.moon_rise", 0.05f);
        [Tooltip("墜月：月巡的心跳聲")]
        public FeedbackCue berserkerHeartbeat = new FeedbackCue("sfx.berserker_cat.heartbeat", 0f);
        [Tooltip("墜月：月巡撲擊撞上岩板的「哚」")]
        public FeedbackCue berserkerSlabBonk = new FeedbackCue("sfx.berserker_cat.slab_bonk", 0.1f);
        [Tooltip("墜月劈下（全樂團重拍的佔位）")]
        public FeedbackCue berserkerMoonfall = new FeedbackCue("sfx.berserker_cat.moonfall", 0.45f);
        [Tooltip("墜月之後岩板崩解（碎石聲）")]
        public FeedbackCue berserkerSlabBreak = new FeedbackCue("sfx.berserker_cat.slab_break", 0.15f);
        [Tooltip("低沉呼嚕（T45）：踱步、理毛、喘息、登場睡覺、月巡；不震")]
        public FeedbackCue berserkerPurr = new FeedbackCue("sfx.berserker_cat.purr", 0f);
        [Tooltip("登場打哈欠（T45）")]
        public FeedbackCue berserkerYawn = new FeedbackCue("sfx.berserker_cat.yawn", 0f);
        [Tooltip("墊步（Dec 4）：玩家幾乎貼近時往左或往右快速墊一步的腳步聲；不震")]
        public FeedbackCue berserkerSidestep = new FeedbackCue("sfx.berserker_cat.sidestep", 0f);
        [Tooltip("墜月：刀升到最高點，綻開成月亮（Dec 25）")]
        public FeedbackCue berserkerMoonBloom = new FeedbackCue("sfx.berserker_cat.moon_bloom", 0.2f);
        [Tooltip("墜月：每一拍往上推的嗡鳴，推到下一聲鐘（Dec 25）；不震")]
        public FeedbackCue berserkerMoonSwell = new FeedbackCue("sfx.berserker_cat.moon_swell", 0f);
        [Tooltip("墜月：倒數的三聲鐘（Dec 25）")]
        public FeedbackCue berserkerMoonToll = new FeedbackCue("sfx.berserker_cat.moon_toll", 0.15f);
        [Tooltip("墜月：躍起後斬斷月亮的一刀（Dec 25）")]
        public FeedbackCue berserkerMoonCut = new FeedbackCue("sfx.berserker_cat.moon_cut", 0.25f);
        [Tooltip("墜月：爆炸前把一切吸進亮點（Dec 25）；不震")]
        public FeedbackCue berserkerMoonImplode = new FeedbackCue("sfx.berserker_cat.moon_implode", 0f);
        [Tooltip("拖刀衝斬：刀尖拖地衝過來（Dec 25）")]
        public FeedbackCue berserkerDrag = new FeedbackCue("sfx.berserker_cat.drag", 0f);
        [Tooltip("突刺（Dec 25）")]
        public FeedbackCue berserkerThrust = new FeedbackCue("sfx.berserker_cat.thrust", 0.1f);
        [Tooltip("肩撞（Dec 25）")]
        public FeedbackCue berserkerBash = new FeedbackCue("sfx.berserker_cat.bash", 0.2f);
        [Tooltip("躍肩劈砍進地面（Dec 25）")]
        public FeedbackCue berserkerChop = new FeedbackCue("sfx.berserker_cat.chop", 0.25f);
        [Tooltip("十字月牙的每一道劍氣（Dec 25）")]
        public FeedbackCue berserkerCrossWave = new FeedbackCue("sfx.berserker_cat.cross_wave", 0.12f);
        [Tooltip("刀卡在地上，使勁拔（Dec 25）")]
        public FeedbackCue berserkerPull = new FeedbackCue("sfx.berserker_cat.pull", 0.05f);
        [Tooltip("刀從地上拔出來（Dec 25）")]
        public FeedbackCue berserkerPullFree = new FeedbackCue("sfx.berserker_cat.pull_free", 0.12f);

        [Header("OIIA 貓的連招新招")]
        [Tooltip("甩尾橫掃：尾巴掃過去")]
        public FeedbackCue oiiaTailSweep = new FeedbackCue("sfx.oiia_cat.tail_sweep", 0.12f);
        [Tooltip("蹬地衝出去（頭槌、殘影爪）")]
        public FeedbackCue oiiaDash = new FeedbackCue("sfx.oiia_cat.dash", 0.04f);
        [Tooltip("頭槌撞到人")]
        public FeedbackCue oiiaHeadButt = new FeedbackCue("sfx.oiia_cat.head_butt", 0.22f);
        [Tooltip("炸毛哈氣（後跳前）")]
        public FeedbackCue oiiaHiss = new FeedbackCue("sfx.oiia_cat.hiss", 0f);
        [Tooltip("乾嘔一下（毛球的預兆）")]
        public FeedbackCue oiiaGag = new FeedbackCue("sfx.oiia_cat.gag", 0f);
        [Tooltip("吐出毛球")]
        public FeedbackCue oiiaSpit = new FeedbackCue("sfx.oiia_cat.spit", 0.06f);
        [Tooltip("毛球破掉")]
        public FeedbackCue oiiaHairballPop = new FeedbackCue("sfx.oiia_cat.hairball_pop", 0.08f);
        [Tooltip("陀螺連爪的每一下")]
        public FeedbackCue oiiaSpinClaw = new FeedbackCue("sfx.oiia_cat.spin_claw", 0.12f);

        [Header("OIIA 大迴旋")]
        [Tooltip("突然停住（空氣被抽走、低音下沉）")]
        public FeedbackCue oiiaSpinStare = new FeedbackCue("sfx.oiia_cat.ult_stare", 0f);
        [Tooltip("彈起來升空")]
        public FeedbackCue oiiaSpinRise = new FeedbackCue("sfx.oiia_cat.ult_rise", 0.3f);
        [Tooltip("第一拍，大字 O")]
        public FeedbackCue oiiaSpinNoteO = new FeedbackCue("sfx.oiia_cat.ult_note_o", 0.12f);
        [Tooltip("中間的拍子，大字 I")]
        public FeedbackCue oiiaSpinNoteI = new FeedbackCue("sfx.oiia_cat.ult_note_i", 0.15f);
        [Tooltip("最後一拍，大字 I（最重）")]
        public FeedbackCue oiiaSpinNoteLast = new FeedbackCue("sfx.oiia_cat.ult_note_last", 0.18f);
        [Tooltip("拍子裡的滴答")]
        public FeedbackCue oiiaSpinTick = new FeedbackCue("sfx.oiia_cat.ult_tick", 0f);
        [Tooltip("一拍結束、圈外判定")]
        public FeedbackCue oiiaSpinBeat = new FeedbackCue("sfx.oiia_cat.ult_beat", 0.25f);
        [Tooltip("鑽頭往下砸 A")]
        public FeedbackCue oiiaSpinDive = new FeedbackCue("sfx.oiia_cat.ult_dive", 0.1f);
        [Tooltip("像快停的陀螺晃幾圈坐倒")]
        public FeedbackCue oiiaSpinTopple = new FeedbackCue("sfx.oiia_cat.ult_topple", 0f);
        [Tooltip("一個安全圈碎掉")]
        public FeedbackCue oiiaSpinBreak = new FeedbackCue("sfx.oiia_cat.ult_zone_break", 0.15f);

        [Header("序章角色")]
        [Tooltip("小樹精被砍中（木頭聲）")]
        public FeedbackCue saplingHurt = new FeedbackCue("sfx.tutorial.sapling_hurt", 0f);
        [Tooltip("菊花說一句話（嘰嘰的咕噥，不配音）")]
        public FeedbackCue daisyChatter = new FeedbackCue("sfx.tutorial.daisy_chatter", 0f);

        [Header("Boss 狀態")]
        [Tooltip("失衡滿、頭暈（大迴旋落地的頭暈也算）")]
        public FeedbackCue stunned = new FeedbackCue("sfx.boss.stunned", 0f);
        [Tooltip("Boss 倒下")]
        public FeedbackCue defeated = new FeedbackCue("sfx.boss.defeated", 0.8f);
    }
}
