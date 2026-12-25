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

        [Header("墜月・三裂：拉遠、抬高一點，三塊石碑立在哪裡看得清楚（取代平常跳斬的上仰）")]
        public float crackDistance = 4.5f;
        public float crackPitch = 9f;
        public float crackLookHeight = 0.6f;
        [Min(0f)] public float crackIn = 0.5f;
        [Min(0f)] public float crackOut = 0.6f;

        [Header("墜月・看向場地中央：升月到力竭，自由視角自己轉到玩家背後、面向月亮（玩家轉視角就讓開）")]
        [Tooltip("升月時轉過去的平滑時間（秒）")]
        [Min(0.01f)] public float focusRiseSmooth = 0.32f;
        [Tooltip("膨脹時（玩家在跑位）慢慢跟著轉的平滑時間（秒）")]
        [Min(0.01f)] public float focusGrowSmooth = 0.9f;
        [Tooltip("第三聲鐘之後的平滑時間（秒）")]
        [Min(0.01f)] public float focusLeapSmooth = 0.22f;
        [Tooltip("玩家轉過視角後，停手幾秒才再接著轉")]
        [Min(0f)] public float focusIdleDelay = 1.2f;
        [Tooltip("玩家離場地中央多近就不轉 (m，太近方向會亂跳)")]
        [Min(0f)] public float focusNear = 4f;

        [Header("墜月・升月：仰拍飛上去的刀與綻開的月亮（擲刀到膨脹開始）")]
        public float moonRisePitch = -9f;
        public float moonRiseLookHeight = 0f;
        public float moonRiseDistance = -2f;
        [Min(0f)] public float moonRiseIn = 0.45f;
        [Min(0f)] public float moonRiseOut = 1f;

        [Header("墜月・躍起：狂戰貓停在月亮前面、斬月（第三聲鐘到斬下）")]
        public float leapPitch = -6f;
        public float leapLookHeight = 0f;
        public float leapDistance = -1.5f;
        [Tooltip("視野加多少（度，負 = 拉近）")]
        public float leapFov = -5f;
        [Min(0f)] public float leapIn = 0.55f;
        [Min(0f)] public float leapOut = 0.35f;

        [Header("墜月・亮點：月亮縮成一點時往裡吸（視野變窄），爆炸時彈開")]
        public float implodeFov = -10f;
        [Min(0f)] public float implodeIn = 0.4f;
        [Min(0f)] public float implodeOut = 0.12f;

        [Header("墜月・摔落：狂戰貓從天上摔下來到著地，視野拉近看著中央")]
        public float fallFov = -24f;
        [Min(0f)] public float fallIn = 0.45f;
        [Min(0f)] public float fallOut = 0.8f;

        [Header("墜月・全程：升月到力竭（Dec 4 使用者：正常視角不抬頭也看得到月亮）")]
        [Tooltip("拉遠 (m)")]
        public float finisherDistance = 6f;
        [Tooltip("整個鏡頭軌道往上升 (m)：鏡頭跟看的點一起升高，從高處平視才看得到天上的月亮，被岩板擠近時也不會變成往上看")]
        public float finisherRise = 4.6f;
        [Tooltip("俯仰（負 = 往上看；鏡頭預設往下 15°，-23 = 往上約 8°）")]
        public float finisherPitch = -23f;
        [Tooltip("看的點往上 (m)")]
        public float finisherLookHeight = 0f;
        [Tooltip("視野加多少（度）：天上的月亮與腳邊的影子同時在畫面裡")]
        public float finisherFov = 14f;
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
        public CameraFraming Crack => new CameraFraming(crackDistance, crackPitch, crackLookHeight);
        public CameraFraming MoonRise => new CameraFraming(moonRiseDistance, moonRisePitch, moonRiseLookHeight);
        public CameraFraming Leap => new CameraFraming(leapDistance, leapPitch, leapLookHeight, 0f, leapFov);
        public CameraFraming Fall => new CameraFraming(0f, 0f, 0f, 0f, fallFov);
        public CameraFraming Implode => new CameraFraming(0f, 0f, 0f, 0f, implodeFov);
        public CameraFraming Finisher => new CameraFraming(finisherDistance, finisherPitch, finisherLookHeight, finisherRise, finisherFov);
    }
}
