using System;
using UnityEngine;

namespace BossFight.Core
{
    /// <summary>
    /// 資料資產裡的一段文字：只存 key，文字在 `Assets/Text/&lt;語言&gt;/*.json`（GameText 查）。
    /// 可以直接當 string 用（隱式轉換）；格式字串用 Format。key 空的 = 沒有文字（空字串）。
    /// Inspector 在 key 下面顯示目前的文字，改了直接寫回 JSON（Editor 的 LocTextDrawer）。
    /// </summary>
    [Serializable]
    public struct LocText : IEquatable<LocText>
    {
        [SerializeField] string key;

        public LocText(string key)
        {
            this.key = key;
        }

        /// <summary>JSON 的 key。</summary>
        public string Key => key;

        /// <summary>沒有 key（不顯示任何字）。</summary>
        public bool IsEmpty => string.IsNullOrEmpty(key);

        /// <summary>目前語言的文字。</summary>
        public string Text => GameText.Get(key);

        /// <summary>把文字當格式字串套值。</summary>
        public string Format(params object[] args) => GameText.Format(key, args);

        public static implicit operator string(LocText text) => text.Text;

        public override string ToString() => Text;

        public bool Equals(LocText other) => key == other.key;
        public override bool Equals(object obj) => obj is LocText other && Equals(other);
        public override int GetHashCode() => key != null ? key.GetHashCode() : 0;
    }
}
