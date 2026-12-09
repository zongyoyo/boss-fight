using System;
using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 資料裡的一個聲音：只存音效 ID，檔案、音量、音高與 3D 距離在音效對照表 `SoundTable`（`Assets/Audio/Resources/SoundTable.asset`）。
    /// 播放一律經過 AudioManager（`Play`／`Play3D`／`PlayUi`／`PlayMusic`），它用 ID 查表。ID 空的 = 沒有聲音。
    /// Inspector 是可以搜尋的下拉選單加試聽鈕（Editor 的 SoundIdDrawer）。
    /// </summary>
    [Serializable]
    public struct SoundId : IEquatable<SoundId>
    {
        [SerializeField] string id;

        public SoundId(string id)
        {
            this.id = id;
        }

        /// <summary>對照表裡的 ID（例如 sfx.player.swing）。</summary>
        public string Id => id;

        /// <summary>沒有聲音。</summary>
        public bool IsEmpty => string.IsNullOrEmpty(id);

        public override string ToString() => id ?? string.Empty;

        public bool Equals(SoundId other) => id == other.id;
        public override bool Equals(object obj) => obj is SoundId other && Equals(other);
        public override int GetHashCode() => id != null ? id.GetHashCode() : 0;
    }
}
