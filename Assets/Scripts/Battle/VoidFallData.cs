using UnityEngine;

namespace BossFight.Battle
{
    /// <summary>
    /// 掉進虛空的規則（狂戰貓場景：熔岩山頂四周是懸崖、沒有空氣牆；使用者決定的規格）。VoidFallHandler 讀；
    /// 資產在 ScriptableObjects/Boss/BerserkerCat/VoidFall.asset。執行期只讀不寫。
    /// </summary>
    [CreateAssetMenu(fileName = "VoidFall", menuName = "BossFight/Battle/Void Fall")]
    public class VoidFallData : ScriptableObject
    {
        [Tooltip("玩家腳底比山頂地面低這麼多 (m) 就算掉下去")]
        [Min(0.1f)] public float fallDepth = 2f;
        [Tooltip("扣血：最大血量的比例（使用者決定 25%；血不夠就摔死）")]
        [Range(0f, 1f)] public float damageFraction = 0.25f;
        [Tooltip("鏡頭停在懸崖上方目送玩家掉下去的時間（秒）")]
        [Min(0f)] public float watchTime = 1.2f;
        [Tooltip("目送時鏡頭停在懸崖邊緣上方多高 (m，從最後站著的地面算)")]
        [Min(0f)] public float watchHeight = 5f;
        [Tooltip("目送時鏡頭從邊緣往外（虛空那一側）多遠 (m)：在地面外面往下看，才不會被山頂擋住")]
        public float watchOutward = 1f;
        [Tooltip("鏡頭移到目送位置的時間（秒，先快後慢）")]
        [Min(0f)] public float watchMoveTime = 0.35f;
        [Tooltip("目送後轉黑的時間（秒，真實時間）")]
        [Min(0f)] public float fadeOutTime = 0.2f;
        [Tooltip("全黑停留（秒），這時傳送回來")]
        [Min(0f)] public float blackHoldTime = 0.1f;
        [Tooltip("傳送回來後淡入的時間（秒）")]
        [Min(0f)] public float fadeInTime = 0.3f;
        [Tooltip("傳送回來的位置：從掉下去前最後站著的地方往場地中心退這麼多 (m)")]
        [Min(0f)] public float respawnInset = 3f;
        [Tooltip("傳送回來後的無敵（秒；Boss 照常行動，使用者決定）")]
        [Min(0f)] public float respawnInvulnerableTime = 1f;
    }
}
