using BossFight.Boss;
using BossFight.Core;
using UnityEngine;

namespace BossFight.Battle
{
    [CreateAssetMenu(menuName = "BossFight/Tutorial/Sequence", fileName = "Tutorial")]
    public class TutorialData : ScriptableObject
    {
        [Header("開場觸發")]
        [Min(0f), Tooltip("玩家進入此水平距離 (m) 時，小花冒出並招呼玩家")]
        public float greetingRadius = 10f;
        [Tooltip("小花冒出後的招呼台詞")][TextArea]
        public LocText greeting = new LocText("tutorial.greeting");
        [Tooltip("招呼時菊花的動作")] public DaisyGesture greetingGesture = DaisyGesture.Wave;
        [Min(0f), Tooltip("招呼文字出現後，經過幾秒自動收起；不影響靠近互動")]
        public float greetingDuration = 2f;
        [Min(0f), Tooltip("玩家進入此水平距離 (m) 後按互動鍵，才開始正式劇情")]
        public float startRadius = 1.5f;
        [Tooltip("接近後顯示的互動提示，{0} 為目前裝置的互動鍵")]
        public LocText interactionHint = new LocText("tutorial.interaction_hint");
        [Header("開始對話時的站位")]
        [Range(0f, 360f), Tooltip("按互動鍵後刀盾狗走到小花的哪一邊（度，以小花為中心，0 = 北、順時針）；對白鏡頭照這個站位構圖")]
        public float talkAngle = 180f;
        [Min(0f), Tooltip("站位離小花的水平距離 (m)：雙人鏡頭在刀盾狗右後方，太近時狗會擋住小花")]
        public float talkDistance = 2.6f;
        [Min(0.1f), Tooltip("走過去的速度 (m/s)；繞著小花走，不會穿過她")]
        public float talkMoveSpeed = 3f;
        [Min(0f), Tooltip("被擋住走不到時，最多走幾秒就直接開始對話")]
        public float talkMoveTimeout = 3f;
        [Header("劇本")]
        [Tooltip("說話者名稱")] public LocText speaker;
        [Tooltip("完整開場與召喚時點")] public TutorialLine[] opening;
        [Tooltip("依序執行的步驟")] public TutorialStepData[] steps;
        [Tooltip("完整結尾")] public TutorialLine[] ending;
        [Tooltip("結尾最後一句之後菊花維持的動作（笑臉咧開，停到鑽回）")] public DaisyGesture endingGesture = DaisyGesture.BigGrin;
        [Tooltip("盾反額外稱讚")][TextArea] public LocText parryPraise;
        [Tooltip("說盾反稱讚時菊花的動作")] public DaisyGesture parryGesture = DaisyGesture.Surprised;
        [Tooltip("打菊花的彩蛋台詞")][TextArea] public LocText prankLine;
        [Header("補給與節奏")]
        [Min(0), Tooltip("教學開始持有量")] public int initialBones;
        [Min(0), Tooltip("指定台詞後給的骨頭")] public int grantedBones;
        [Min(0f), Tooltip("打勾後等多久才稱讚")] public float completionDelay;
        [Min(0f), Tooltip("結尾揭穿陷阱後的停頓")] public float endingPause;
        [Min(0f), Tooltip("地鳴（Rumble 動作）持續多久才播下一句（秒）")] public float rumbleTime = 1.2f;

        [Header("大樹守衛的伏筆（H7）")]
        [Tooltip("教學中段的地鳴：聲音與鏡頭震動")] public FeedbackCue rumble = new FeedbackCue("sfx.tutorial.rumble", 0.35f);
        [Tooltip("處決小樹精後，北方傳來的低吼")] public FeedbackCue distantRoar = new FeedbackCue("sfx.tutorial.distant_roar", 0.12f);
        [Tooltip("菊花丟骨頭的聲音")] public FeedbackCue boneToss = new FeedbackCue("sfx.tutorial.bone_toss", 0f);
    }
}
