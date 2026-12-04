using BossFight.Cameras;
using UnityEngine;

namespace BossFight.Cutscene
{
    /// <summary>
    /// 狂戰貓戰鬥中的鏡頭重點（T45，`docs/boss-berserker-cat.md`「鏡頭重點」，墜月的鏡頭見「終結技・視覺與音效」）：BerserkerCatCameraCues 讀。
    /// 每個時機一組構圖偏移（距離、俯仰、看的點高度，CameraFraming）與淡入、淡出秒數；欄位攤平，F12 才調得到。
    /// 距離正 = 拉遠；俯仰正 = 鏡頭抬高往下看、負 = 放低往上看；看的點高度正 = 畫面往上帶。資產在 ScriptableObjects/Cutscene/BerserkerCatCamera.asset。
    /// </summary>
    [CreateAssetMenu(fileName = "BerserkerCatCamera", menuName = "BossFight/Cutscene/Berserker Cat Camera")]
    public class BerserkerCatCameraData : ScriptableObject
    {
        [Header("上斬格擋成功：略拉遠，讓後滑與火花完整入鏡")]
        public float upswingBlockDistance = 1.5f;
        [Min(0f)] public float upswingBlockIn = 0.2f;
        [Tooltip("維持多久才開始還原（秒，含後滑 0.5 秒）")]
        [Min(0f)] public float upswingBlockHold = 0.6f;
        [Min(0f)] public float upswingBlockOut = 0.5f;

        [Header("上斬命中擊飛：鏡頭跟著玩家上升，落地後還原")]
        public float launchDistance = 1.5f;
        [Tooltip("看的點往上補玩家離地高度的幾成（鎖定時看的是玩家與 Boss 的中點，玩家才不會出框）")]
        [Min(0f)] public float launchFollowShare = 0.5f;
        [Min(0f)] public float launchIn = 0.15f;
        [Tooltip("落地後多久開始還原（秒）")]
        [Min(0f)] public float launchLandHold = 0f;
        [Min(0f)] public float launchOut = 0.4f;
        [Tooltip("保險：擊飛後最久幾秒一定還原")]
        [Min(0.1f)] public float launchMaxTime = 2.5f;

        [Header("跳斬起跳：鏡頭稍微上仰，Boss 與地面落點圈同時入鏡（預兆開始到落地）")]
        public float jumpPitch = -10f;
        public float jumpLookHeight = 1.5f;
        public float jumpDistance = 0f;
        [Min(0f)] public float jumpIn = 0.3f;
        [Min(0f)] public float jumpOut = 0.4f;

        [Header("狂嵐旋斬：鏡頭拉遠，看得見整段推進路線（蓄力到收尾）")]
        public float whirlwindDistance = 3f;
        public float whirlwindPitch = 8f;
        [Min(0f)] public float whirlwindIn = 0.4f;
        [Min(0f)] public float whirlwindOut = 0.6f;

        [Header("暈眩：輕微拉近，提示玩家處決（含墜月後的力竭）")]
        public float stunDistance = -1f;
        [Min(0f)] public float stunIn = 0.4f;
        [Min(0f)] public float stunOut = 0.4f;

        [Header("墜月・歸位：鏡頭拉遠到全場（觸發到三裂第一跳）")]
        public float returnDistance = 6f;
        public float returnPitch = 15f;
        [Min(0f)] public float returnIn = 0.5f;
        [Min(0f)] public float returnOut = 0.8f;

        [Header("墜月・升月：鏡頭仰拍刀月（升月到膨脹開始）")]
        public float moonRisePitch = -25f;
        public float moonRiseLookHeight = 6f;
        public float moonRiseDistance = 0f;
        [Min(0f)] public float moonRiseIn = 0.6f;
        [Min(0f)] public float moonRiseOut = 0.8f;

        [Header("墜月・躍起：狂戰貓跳向月亮、砍下、月亮墜落（躍起到爆炸，Dec 4）")]
        public float leapPitch = -22f;
        public float leapLookHeight = 5f;
        public float leapDistance = 2f;
        [Min(0f)] public float leapIn = 0.4f;
        [Min(0f)] public float leapOut = 0.35f;

        [Header("墜月・全程拉遠：升月到力竭（Dec 4 使用者：正常視角不抬頭也看得到月亮）")]
        [Tooltip("拉遠 (m)")]
        public float finisherDistance = 7f;
        [Tooltip("整個鏡頭軌道往上升 (m)：鏡頭跟看的點一起升高，從高處平視才看得到天上的月亮，被岩板擠近時也不會變成往上看")]
        public float finisherRise = 4f;
        [Tooltip("俯仰（負 = 往上看；鏡頭預設往下 15°，-8.5 = 往下約 6.5°）")]
        public float finisherPitch = -8.5f;
        [Tooltip("看的點往上 (m)")]
        public float finisherLookHeight = 0f;
        [Min(0f)] public float finisherIn = 1f;
        [Min(0f)] public float finisherOut = 1f;

        [Header("其他")]
        [Tooltip("轉階段、Boss 倒下時收掉所有偏移的秒數")]
        [Min(0f)] public float clearAllOut = 0.3f;

        public CameraFraming UpswingBlock => new CameraFraming(upswingBlockDistance, 0f, 0f);
        public CameraFraming Jump => new CameraFraming(jumpDistance, jumpPitch, jumpLookHeight);
        public CameraFraming Whirlwind => new CameraFraming(whirlwindDistance, whirlwindPitch, 0f);
        public CameraFraming Stun => new CameraFraming(stunDistance, 0f, 0f);
        public CameraFraming Return => new CameraFraming(returnDistance, returnPitch, 0f);
        public CameraFraming MoonRise => new CameraFraming(moonRiseDistance, moonRisePitch, moonRiseLookHeight);
        public CameraFraming Leap => new CameraFraming(leapDistance, leapPitch, leapLookHeight);
        public CameraFraming Finisher => new CameraFraming(finisherDistance, finisherPitch, finisherLookHeight, finisherRise);
    }
}
