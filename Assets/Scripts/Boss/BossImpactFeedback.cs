using BossFight.Core;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// OIIA 貓這一側的打擊回饋（T11）：預兆音效（白光可擋、紅光不可擋各一種聲音）、招式衝擊（拍下去、撞牆、落地、衝擊波、落雷、龍捲風、大迴旋落地）、
    /// 頭暈與倒下的音效與鏡頭震動。只訂閱同一物件上的 BossController、BossStagger、BossHealth 的事件；
    /// 數值在 CombatFeedbackData，經 FeedbackEmitter 播放（離鏡頭越遠震得越小）。
    /// 玩家打到 Boss 的聲音在玩家那邊（PlayerFeedback）；視覺的火花、閃白在 BossDamageFeedback。
    /// </summary>
    [RequireComponent(typeof(FeedbackEmitter))]
    [DisallowMultipleComponent]
    public class BossImpactFeedback : MonoBehaviour
    {
        [Tooltip("預兆、頭暈、倒下的音效與震動位置：Boss 腳底往上的高度 (m)")]
        [SerializeField] float bodyHeight = 1.2f;

        FeedbackEmitter emitter;
        BossController boss;
        BossStagger stagger;
        BossHealth health;

        CombatFeedbackData Data => emitter.Data;
        Vector3 Body => transform.position + Vector3.up * bodyHeight;

        void Awake()
        {
            emitter = GetComponent<FeedbackEmitter>();
            boss = GetComponent<BossController>();
            stagger = GetComponent<BossStagger>();
            health = GetComponent<BossHealth>();
        }

        void OnEnable()
        {
            if (boss != null)
            {
                boss.OnMoveTelegraph += HandleTelegraph;
                boss.OnMoveImpact += HandleImpact;
            }
            if (stagger != null) stagger.OnStunned += HandleStunned;
            if (health != null) health.OnDefeated += HandleDefeated;
        }

        void OnDisable()
        {
            if (boss != null)
            {
                boss.OnMoveTelegraph -= HandleTelegraph;
                boss.OnMoveImpact -= HandleImpact;
            }
            if (stagger != null) stagger.OnStunned -= HandleStunned;
            if (health != null) health.OnDefeated -= HandleDefeated;
        }

        void HandleTelegraph(MoveTelegraph telegraph)
        {
            if (Data == null) return;
            emitter.Play(telegraph.canBlock ? Data.telegraphBlockable : Data.telegraphUnblockable, Body);
        }

        void HandleImpact(BossImpact impact)
        {
            if (Data == null) return;
            emitter.Play(Cue(impact.kind), impact.position);
        }

        FeedbackCue Cue(BossImpactKind kind)
        {
            switch (kind)
            {
                case BossImpactKind.PawSwipe: return Data.pawSwipe;
                case BossImpactKind.PawFinisher: return Data.pawFinisher;
                case BossImpactKind.WallSlam: return Data.wallSlam;
                case BossImpactKind.PounceLanding: return Data.pounceLanding;
                case BossImpactKind.PhantomLanding: return Data.phantomLanding;
                case BossImpactKind.Shockwave: return Data.shockwave;
                case BossImpactKind.Lightning: return Data.lightning;
                case BossImpactKind.Tornado: return Data.tornado;
                case BossImpactKind.GrandSpinLanding: return Data.grandSpinLanding;
                case BossImpactKind.VineStrike: return Data.vineStrike;
                case BossImpactKind.LeafBlade: return Data.leafBlade;
                case BossImpactKind.RootBurst: return Data.rootBurst;
                case BossImpactKind.SeedBlast: return Data.seedBlast;
                case BossImpactKind.Summon: return Data.summon;
                case BossImpactKind.BerserkerSlash: return Data.berserkerSlash;
                case BossImpactKind.BerserkerUpswing: return Data.berserkerUpswing;
                case BossImpactKind.BerserkerUpswingClash: return Data.berserkerUpswingClash;
                case BossImpactKind.BerserkerSpin: return Data.berserkerSpin;
                case BossImpactKind.BerserkerScrape: return Data.berserkerScrape;
                case BossImpactKind.BerserkerGlint: return Data.berserkerGlint;
                case BossImpactKind.BerserkerHiss: return Data.berserkerHiss;
                case BossImpactKind.BerserkerJumpLand: return Data.berserkerJumpLand;
                case BossImpactKind.BerserkerThrow: return Data.berserkerThrow;
                case BossImpactKind.BerserkerSwordStick: return Data.berserkerSwordStick;
                case BossImpactKind.BerserkerVanish: return Data.berserkerVanish;
                case BossImpactKind.BerserkerBladeWave: return Data.berserkerBladeWave;
                case BossImpactKind.BerserkerClaw: return Data.berserkerClaw;
                case BossImpactKind.BerserkerPounce: return Data.berserkerPounce;
                case BossImpactKind.BerserkerPounceSlide: return Data.berserkerPounceSlide;
                case BossImpactKind.BerserkerKick: return Data.berserkerKick;
                case BossImpactKind.BerserkerRoar: return Data.berserkerRoar;
                case BossImpactKind.BerserkerCatch: return Data.berserkerCatch;
                case BossImpactKind.BerserkerWhirl: return Data.berserkerWhirl;
                case BossImpactKind.BerserkerRage: return Data.berserkerRage;
                case BossImpactKind.BerserkerSlabRise: return Data.berserkerSlabRise;
                case BossImpactKind.BerserkerMoonRise: return Data.berserkerMoonRise;
                case BossImpactKind.BerserkerHeartbeat: return Data.berserkerHeartbeat;
                case BossImpactKind.BerserkerSlabBonk: return Data.berserkerSlabBonk;
                case BossImpactKind.BerserkerMoonfall: return Data.berserkerMoonfall;
                case BossImpactKind.BerserkerSlabBreak: return Data.berserkerSlabBreak;
                case BossImpactKind.BerserkerPurr: return Data.berserkerPurr;
                case BossImpactKind.BerserkerYawn: return Data.berserkerYawn;
                case BossImpactKind.BerserkerSidestep: return Data.berserkerSidestep;
                case BossImpactKind.BerserkerMoonBloom: return Data.berserkerMoonBloom;
                case BossImpactKind.BerserkerMoonSwell: return Data.berserkerMoonSwell;
                case BossImpactKind.BerserkerMoonToll: return Data.berserkerMoonToll;
                case BossImpactKind.BerserkerMoonCut: return Data.berserkerMoonCut;
                case BossImpactKind.BerserkerMoonImplode: return Data.berserkerMoonImplode;
                case BossImpactKind.BerserkerDrag: return Data.berserkerDrag;
                case BossImpactKind.BerserkerThrust: return Data.berserkerThrust;
                case BossImpactKind.BerserkerBash: return Data.berserkerBash;
                case BossImpactKind.BerserkerChop: return Data.berserkerChop;
                case BossImpactKind.BerserkerCrossWave: return Data.berserkerCrossWave;
                case BossImpactKind.BerserkerPull: return Data.berserkerPull;
                case BossImpactKind.BerserkerPullFree: return Data.berserkerPullFree;
                case BossImpactKind.OiiaTailSweep: return Data.oiiaTailSweep;
                case BossImpactKind.OiiaDash: return Data.oiiaDash;
                case BossImpactKind.OiiaHeadButt: return Data.oiiaHeadButt;
                case BossImpactKind.OiiaHiss: return Data.oiiaHiss;
                case BossImpactKind.OiiaGag: return Data.oiiaGag;
                case BossImpactKind.OiiaSpit: return Data.oiiaSpit;
                case BossImpactKind.OiiaHairballPop: return Data.oiiaHairballPop;
                case BossImpactKind.OiiaSpinClaw: return Data.oiiaSpinClaw;
                case BossImpactKind.OiiaSpinStare: return Data.oiiaSpinStare;
                case BossImpactKind.OiiaSpinRise: return Data.oiiaSpinRise;
                case BossImpactKind.OiiaSpinNoteO: return Data.oiiaSpinNoteO;
                case BossImpactKind.OiiaSpinNoteI: return Data.oiiaSpinNoteI;
                case BossImpactKind.OiiaSpinNoteLast: return Data.oiiaSpinNoteLast;
                case BossImpactKind.OiiaSpinTick: return Data.oiiaSpinTick;
                case BossImpactKind.OiiaSpinBreak: return Data.oiiaSpinBreak;
                case BossImpactKind.OiiaSpinBeat: return Data.oiiaSpinBeat;
                case BossImpactKind.OiiaSpinDive: return Data.oiiaSpinDive;
                case BossImpactKind.OiiaSpinTopple: return Data.oiiaSpinTopple;
                default: return default;
            }
        }

        void HandleStunned(float duration)
        {
            if (Data != null) emitter.Play(Data.stunned, Body);
        }

        void HandleDefeated()
        {
            if (Data != null) emitter.Play(Data.defeated, Body);
        }
    }
}
