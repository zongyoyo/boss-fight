using UnityEngine;

namespace BossFight.Hub
{
    /// <summary>
    /// 營火的拍照模式（Dec 4，使用者決定）：PhotoMode 讀。鏡頭移動、轉動、放大縮小的速度，能走多遠，與預設角度 2。
    /// 預設角度 1 就是營火站點鏡頭；預設角度 2 是標題畫面的角度（營火站點鏡頭再位移、轉向，數值抄自 TitleLayoutData，兩邊各自調）。
    /// </summary>
    [CreateAssetMenu(menuName = "BossFight/Photo Mode", fileName = "PhotoMode")]
    public class PhotoModeData : ScriptableObject
    {
        [Header("鏡頭")]
        [Tooltip("拍照鏡頭開著時的優先度（要比站點鏡頭的 20 高）")]
        public int cameraPriority = 30;
        [Tooltip("WASD／左搖桿的移動速度 (m/s)，沿鏡頭的水平方向")]
        [Min(0f)] public float moveSpeed = 1.5f;
        [Tooltip("Ctrl、Space／LT、RT 的升降速度 (m/s)")]
        [Min(0f)] public float heightSpeed = 1.2f;
        [Tooltip("滑鼠轉動視角：每像素幾度")]
        [Min(0f)] public float mouseSensitivity = 0.08f;
        [Tooltip("右搖桿推到底時每秒轉幾度")]
        [Min(0f)] public float stickLookSpeed = 100f;
        [Tooltip("俯仰的下限（負 = 往上看）")]
        [Range(-89f, 0f)] public float minPitch = -70f;
        [Tooltip("俯仰的上限（正 = 往下看）")]
        [Range(0f, 89f)] public float maxPitch = 80f;

        [Header("放大縮小（改視野角度）")]
        [Min(1f)] public float minFov = 15f;
        [Min(1f)] public float maxFov = 80f;
        [Tooltip("滑鼠滾輪每一格改幾度（往前滾 = 放大）")]
        [Min(0f)] public float scrollFovStep = 4f;
        [Tooltip("十字鍵上下按住時每秒改幾度（上 = 放大）")]
        [Min(0f)] public float holdZoomSpeed = 30f;

        [Header("範圍（以營火的站位點為準）")]
        [Tooltip("鏡頭離刀盾狗的最遠水平距離 (m)")]
        [Min(0.5f)] public float maxDistance = 8f;
        [Tooltip("鏡頭的最低高度（站位點的地面往上 m）")]
        public float minHeight = 0.25f;
        [Tooltip("鏡頭的最高高度（站位點的地面往上 m）")]
        public float maxHeight = 5f;

        [Header("預設角度 2（標題畫面的角度）")]
        [Tooltip("位置的位移，營火站點鏡頭自己的座標（x = 畫面右、y = 上、z = 前）")]
        public Vector3 angle2LocalOffset = new Vector3(-1.4f, 0.15f, -0.3f);
        [Tooltip("位移後再往左右轉幾度（正 = 往右轉）")]
        [Range(-45f, 45f)] public float angle2Yaw = -15f;
        [Tooltip("上下再轉幾度（正 = 往下看）")]
        [Range(-30f, 30f)] public float angle2Pitch = 0f;
        [Tooltip("視野角度；0 = 沿用站點鏡頭")]
        [Range(0f, 90f)] public float angle2Fov = 0f;
    }
}
