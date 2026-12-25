using System;
using UnityEngine;

namespace BossFight.Cameras
{
    /// <summary>
    /// 鏡頭構圖的偏移（T45）：疊在自由視角與鎖定視角原本的構圖上，由 CameraController.SetFraming 依來源（key）登記、各自淡入淡出後相加。
    /// 沒有人登記時全部是 0，鏡頭跟原本完全一樣（OIIA 貓、序章不用）。數值由呼叫的一方從自己的 ScriptableObject 讀。
    /// </summary>
    [Serializable]
    public struct CameraFraming
    {
        [Tooltip("鏡頭離跟隨點的距離加多少 (m)：正 = 拉遠，負 = 拉近")]
        public float distance;
        [Tooltip("俯仰加多少（度）：正 = 鏡頭抬高往下看，負 = 鏡頭放低往上看（上仰）")]
        public float pitch;
        [Tooltip("鏡頭看的點往上移多少 (m)：正 = 畫面往上帶")]
        public float lookHeight;
        [Tooltip("整個軌道（跟隨點與看的點一起）往上移多少 (m)：鏡頭跟著升高、視線角度不變（Dec 4：墜月拉遠時用；被岩板擠近時也不會變成往上看）")]
        public float riseHeight;
        [Tooltip("視野（垂直，度）加多少：正 = 看得更廣")]
        public float fov;

        public CameraFraming(float distance, float pitch, float lookHeight, float riseHeight = 0f, float fov = 0f)
        {
            this.distance = distance;
            this.pitch = pitch;
            this.lookHeight = lookHeight;
            this.riseHeight = riseHeight;
            this.fov = fov;
        }

        public static CameraFraming operator +(CameraFraming a, CameraFraming b) =>
            new CameraFraming(a.distance + b.distance, a.pitch + b.pitch, a.lookHeight + b.lookHeight, a.riseHeight + b.riseHeight, a.fov + b.fov);

        public static CameraFraming operator *(CameraFraming a, float k) => new CameraFraming(a.distance * k, a.pitch * k, a.lookHeight * k, a.riseHeight * k, a.fov * k);

        public bool IsZero => Mathf.Approximately(distance, 0f) && Mathf.Approximately(pitch, 0f) && Mathf.Approximately(lookHeight, 0f) && Mathf.Approximately(riseHeight, 0f) && Mathf.Approximately(fov, 0f);
    }
}
