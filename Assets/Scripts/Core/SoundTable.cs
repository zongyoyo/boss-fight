using System;
using System.Collections.Generic;
using UnityEngine;

namespace BossFight.Core
{
    /// <summary>音效對照表的一列：一個音效 ID（一個「事件」，不是一個檔案）與它的檔案和播放設定。</summary>
    [Serializable]
    public class SoundEntry
    {
        [Tooltip("音效 ID：小寫英數與底線、用 . 分段，第一段是分類（music、sfx、amb、ui），例如 sfx.player.swing")]
        public string id;
        [Tooltip("檔案；放多個時每次隨機挑一個。兩個 ID 可以用同一個檔案")]
        public AudioClip[] clips = new AudioClip[0];
        [Tooltip("音量（玩家設定的音量再乘在上面）")]
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("音高的隨機範圍（1 = 原音高）；兩個都是 1 時不變")]
        [Range(0.1f, 3f)] public float pitchMin = 1f;
        [Range(0.1f, 3f)] public float pitchMax = 1f;
        [Tooltip("3D 音效（AudioManager.Play3D）：這個距離 (m) 內不衰減")]
        [Min(0.01f)] public float minDistance = 1f;
        [Tooltip("3D 音效：這個距離 (m) 外不再變小聲")]
        [Min(0.1f)] public float maxDistance = 40f;
        [Tooltip("還是佔位音（Builder 合成的）。取消勾選後，重跑 Builder 不會覆寫這一列的檔案")]
        public bool placeholder = true;
        [Tooltip("備註（在哪裡用、想要什麼感覺）")]
        public string note;

        /// <summary>分類 = ID 的第一段（music、sfx、amb、ui）。</summary>
        public string Category => SoundTable.CategoryOf(id);

        public bool HasClip
        {
            get
            {
                if (clips == null) return false;
                foreach (var c in clips) if (c != null) return true;
                return false;
            }
        }

        /// <summary>隨機挑一個檔案；沒有檔案時回傳 null。</summary>
        public AudioClip PickClip()
        {
            if (clips == null || clips.Length == 0) return null;
            if (clips.Length == 1) return clips[0];
            var clip = clips[UnityEngine.Random.Range(0, clips.Length)];
            return clip != null ? clip : Array.Find(clips, c => c != null);
        }

        /// <summary>這一次的音高（pitchMin..pitchMax 隨機）。</summary>
        public float PickPitch() => Mathf.Approximately(pitchMin, pitchMax) ? pitchMin : UnityEngine.Random.Range(Mathf.Min(pitchMin, pitchMax), Mathf.Max(pitchMin, pitchMax));
    }

    /// <summary>
    /// 音效對照表（Dec 9，使用者決定）：音效 ID → 檔案、音量、音高隨機、3D 距離、是不是佔位音。
    /// 遊戲裡所有的聲音（音效、背景音樂、環境音、選單音、演出 Timeline 的音效片段）都由資料存 SoundId、播放時經 AudioManager 查這份表；
    /// 程式與資料不直接引用音檔。資產在 `Assets/Audio/Resources/SoundTable.asset`（AudioManager 在 Awake 用 Resources.Load 讀，不用接線）。
    /// 編輯：Inspector 或 Tools > Audio > Sound Table（表格、試聽、誰在用）；檢查：Tools > Audio > Validate（打包前也會跑）。
    /// 執行期不要寫入這份資產。
    /// </summary>
    [CreateAssetMenu(menuName = "BossFight/Sound Table", fileName = "SoundTable")]
    public class SoundTable : ScriptableObject
    {
        /// <summary>Resources.Load 的路徑。</summary>
        public const string ResourcePath = "SoundTable";

        /// <summary>分類（ID 的第一段）。</summary>
        public static readonly string[] Categories = { "music", "sfx", "amb", "ui" };

        [SerializeField] List<SoundEntry> entries = new List<SoundEntry>();

        public IReadOnlyList<SoundEntry> Entries => entries;

        /// <summary>讀對照表（Resources.Load；Unity 會快取）。AudioManager、SoundLoop 與演出的音效片段用。</summary>
        public static SoundTable Load() => Resources.Load<SoundTable>(ResourcePath);

        Dictionary<string, SoundEntry> lookup;
        readonly HashSet<string> reported = new HashSet<string>();

        void OnEnable() => lookup = null;
        void OnValidate() => lookup = null;

        /// <summary>依 ID 找一列；找不到回傳 null（並警告一次）。ID 空的回傳 null、不警告。</summary>
        public SoundEntry Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (lookup == null)
            {
                lookup = new Dictionary<string, SoundEntry>();
                foreach (var e in entries)
                    if (e != null && !string.IsNullOrEmpty(e.id)) lookup[e.id] = e;
            }
            if (lookup.TryGetValue(id, out var entry)) return entry;
            if (reported.Add(id)) Debug.LogWarning($"[Sound] 音效對照表裡沒有「{id}」，這個聲音不會播。", this);
            return null;
        }

        public SoundEntry Find(SoundId sound) => Find(sound.Id);

        /// <summary>ID 的第一段（分類）。</summary>
        public static string CategoryOf(string id)
        {
            if (string.IsNullOrEmpty(id)) return string.Empty;
            int dot = id.IndexOf('.');
            return dot < 0 ? id : id.Substring(0, dot);
        }

#if UNITY_EDITOR
        /// <summary>編輯器工具（SoundTableEditor）改表用；執行期不要呼叫。</summary>
        public List<SoundEntry> EditorEntries
        {
            get { lookup = null; return entries; }
        }
#endif
    }
}
