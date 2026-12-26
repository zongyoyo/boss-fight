using System.Collections.Generic;
using System.IO;
using BossFight.Boss;
using BossFight.Core;
using BossFight.Hazards;
using BossFight.Player;
using BossFight.Progression;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 投擲物（Dec 4，使用者決定）：Tools > Progression > Build Throwables。
    /// 建立投擲物欄 Slot_Throwable、被捕捉的 OIIA 的飛行物件（OIIA 貓的模型 × 0.75，伸直了頭朝前、繞身體轉圈）、
    /// 數值 ThrowableData、效果 ThrowableEffect 與裝備 captured_oiia，加進 GameDatabase 與刀盾狗的裝備欄（排在最後，要先學技能才有）。
    /// 第一次跑（刀盾狗的技能樹還沒有「投擲物」節點）時套用獎勵與技能樹的改版：技能樹只剩一格「投擲物」（1 點、解鎖投擲物欄），
    /// OIIA 貓首通獎勵改成解鎖被捕捉的 OIIA、任務「轉暈那隻小笨貓！」改成技能點 ×1；厚皮項圈與反擊護符留著但不再發（來源提示改掉）。
    /// 之後只補空欄位，數值在資產調；飛行物件的 prefab 每次重建。Build Game Database 結尾也會跑。
    /// </summary>
    public static class ThrowableBuilder
    {
        const string EquipmentDir = "Assets/ScriptableObjects/Progression/Equipment";
        const string ThrowablesDir = "Assets/ScriptableObjects/Progression/Throwables";
        public const string SlotPath = EquipmentDir + "/Slot_Throwable.asset";
        public const string ItemPath = EquipmentDir + "/CapturedOiia.asset";
        public const string EffectPath = EquipmentDir + "/CapturedOiiaThrow.asset";
        public const string DataPath = ThrowablesDir + "/CapturedOiia.asset";
        const string PrefabDir = "Assets/Prefabs/Throwables";
        public const string PrefabPath = PrefabDir + "/CapturedOiia.prefab";
        const string OiiaPrefabPath = "Assets/Prefabs/OiiaCat.prefab";
        const string IconPath = "Assets/Models/UI/Equipment/Icon_CapturedOiia.png";
        const string ExplosionFxPath = "Assets/Prefabs/Hazards/Fx_BerserkerBlast.prefab";
        const string ThrowableNodeId = "throwable";
        // 改版的獎勵（使用者決定）；之後在資產調
        const int QuestSkillPoints = 1;
        const string RetiredSourceHint = "目前沒有取得方式";
        // 外觀：設計圖的 1 m 是投擲物的幾公尺；定在 Boss 放大之前的 75%（使用者決定），之後 Boss 改大小時投擲物不變
        const float ModelUnit = 0.69f;
        const int HurtboxLayer = 9;

        [MenuItem("Tools/Progression/Build Throwables")]
        public static void BuildFromMenu()
        {
            var database = ProgressionBuilder.EnsureAssets(); // 結尾會呼叫 Ensure
            GameDatabaseValidator.Validate(database, true);
            PlayerSpawnerBuilder.Wire();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<EquipmentData>(ItemPath);
        }

        /// <summary>建立（或補齊）投擲物的資產並套用改版；ProgressionBuilder.EnsureAssets 結尾呼叫。</summary>
        public static void Ensure(GameDatabase database, CharacterDefinition dog)
        {
            DaoDunDogBuilder.EnsureFolder(EquipmentDir);
            DaoDunDogBuilder.EnsureFolder(ThrowablesDir);
            DaoDunDogBuilder.EnsureFolder(PrefabDir);

            var slot = LoadOrCreate<EquipmentSlotType>(SlotPath);
            if (slot.displayName.IsEmpty) slot.displayName = GameTextEditor.Ensure("equipment.slot.slot_throwable.display_name", "投擲物");
            EditorUtility.SetDirty(slot);

            var icon = GetIcon();
            var projectile = BuildProjectilePrefab();

            var data = LoadOrCreate<ThrowableData>(DataPath);
            if (data.displayName.IsEmpty) data.displayName = GameTextEditor.Ensure("equipment.throwable.captured_oiia.display_name", "被捕捉的 OIIA");
            if (data.icon == null) data.icon = icon;
            data.projectilePrefab = projectile;
            if (data.explosionFx == null) data.explosionFx = AssetDatabase.LoadAssetAtPath<TimedFx>(ExplosionFxPath);
            // 聲音：佔位借狂戰貓的擲刃與岩板炸碎（同一個檔案，自己的音效 ID 與音量）
            BerserkerCatAudioBuilder.BuildCombatSounds();
            FillSound(ref data.throwCue, "sfx.throwable.throw", "sfx.berserker_cat.throw", 0.7f);
            FillSound(ref data.explodeCue, "sfx.throwable.explode", "sfx.berserker_cat.slab_break", 0.9f);
            SoundTableEditor.Save();
            EditorUtility.SetDirty(data);

            var effect = LoadOrCreate<ThrowableEffect>(EffectPath);
            if (effect.throwable == null) effect.throwable = data;
            // 效果的顯示名稱留空：鐵匠鋪的數值差異不列這一行（使用者決定，Dec 4）
            EditorUtility.SetDirty(effect);

            var item = LoadOrCreate<EquipmentData>(ItemPath);
            if (string.IsNullOrEmpty(item.id)) item.id = "captured_oiia";
            if (item.displayName.IsEmpty) item.displayName = GameTextEditor.Ensure($"equipment.{item.id}.display_name", "被捕捉的 OIIA");
            if (item.description.IsEmpty)
                item.description = GameTextEditor.Ensure($"equipment.{item.id}.description", "被捕捉的 OIIA 貓，被刀盾狗一頓胖揍後心態炸了。"); // 使用者定的文字（Dec 4）
            if (item.sourceHint.IsEmpty) item.sourceHint = GameTextEditor.Ensure($"equipment.{item.id}.source_hint", "擊敗 OIIA 貓");
            if (item.slotType == null) item.slotType = slot;
            if (item.icon == null) item.icon = icon;
            if (item.effects == null) item.effects = new List<PlayerEffect>();
            if (!item.effects.Contains(effect)) item.effects.Add(effect);
            EditorUtility.SetDirty(item);

            if (database.equipment == null) database.equipment = new List<EquipmentData>();
            if (!database.equipment.Contains(item)) database.equipment.Insert(0, item);
            EditorUtility.SetDirty(database);

            if (dog != null)
            {
                var slots = new List<EquipmentSlotType>(dog.equipmentSlots ?? new EquipmentSlotType[0]);
                if (!slots.Contains(slot))
                {
                    slots.Add(slot);
                    dog.equipmentSlots = slots.ToArray();
                    EditorUtility.SetDirty(dog);
                }
                ApplyRework(database, dog, slot, item, data);
            }
            AssetDatabase.SaveAssets();
        }

        // 獎勵與技能樹的改版（只在刀盾狗的樹還沒有「投擲物」時做一次）
        static void ApplyRework(GameDatabase database, CharacterDefinition dog, EquipmentSlotType slot, EquipmentData item, ThrowableData data)
        {
            var tree = dog.skillTree;
            if (tree == null || tree.Find(ThrowableNodeId) != null) return;

            var node = new SkillNode
            {
                id = ThrowableNodeId,
                displayName = GameTextEditor.Ensure("skill.dao_dun_dog_tree.nodes.throwable.display_name", "投擲物"),
                description = GameTextEditor.Ensure("skill.dao_dun_dog_tree.nodes.throwable.description", "解鎖投擲物裝備槽，按 {Throw} 丟出，對敵人造成一定傷害與軀幹值。"),
                cost = 1,
                gridPosition = Vector2Int.zero,
                icon = data.icon,
            };
            node.unlocksSlots.Add(slot);
            tree.nodes.Clear();
            tree.nodes.Add(node);
            EditorUtility.SetDirty(tree);

            foreach (var boss in database.bosses)
            {
                if (boss == null || boss.id != "oiia_cat") continue;
                boss.firstClearRewards.Clear();
                boss.firstClearRewards.Add(RewardData.Unlock(item));
                EditorUtility.SetDirty(boss);
            }
            foreach (var quest in database.quests)
            {
                if (quest == null || quest.id != "spin_the_cat") continue;
                quest.rewards.Clear();
                quest.rewards.Add(RewardData.SkillPoints(QuestSkillPoints));
                EditorUtility.SetDirty(quest);
            }
            foreach (var old in database.equipment)
            {
                if (old == null || old == item) continue;
                string hintKey = $"equipment.{old.id}.source_hint";
                GameTextEditor.SetText(hintKey, RetiredSourceHint);
                old.sourceHint = new LocText(hintKey);
                EditorUtility.SetDirty(old);
            }
            Debug.Log("[Throwables] 已套用獎勵與技能樹的改版：刀盾狗的技能樹只剩「投擲物」、OIIA 貓首通獎勵 = 被捕捉的 OIIA、任務獎勵 = 技能點 ×1");
        }

        // ---------- 飛行物件 ----------

        static ThrownProjectile BuildProjectilePrefab()
        {
            var root = new GameObject("CapturedOiia");
            var spin = new GameObject("Spin").transform;
            spin.SetParent(root.transform, false);

            var oiia = AssetDatabase.LoadAssetAtPath<GameObject>(OiiaPrefabPath);
            var cat = oiia != null ? Object.Instantiate(oiia) : null;
            var poser = cat != null ? cat.GetComponent<OiiaCatPoser>() : null;
            if (poser != null && poser.model != null)
            {
                poser.boss = null;
                poser.aura = null;
                poser.Freeze(poser.leap, OiiaCatEyes.Dizzy); // 伸直了飛、轉暈的漩渦眼
                var model = poser.model.gameObject;
                model.transform.SetParent(spin, false);
                model.name = "Model";
                StripToVisuals(model);
                model.transform.localRotation = Quaternion.identity; // 模型的 +Z 是臉，剛好朝飛行方向
                model.transform.localScale *= ModelUnit / BossBuilder.Unit;
                model.transform.localPosition = Vector3.zero;
                // 外觀的中心放在轉軸上
                if (TryBounds(model, out Bounds b)) model.transform.position -= b.center - root.transform.position;
            }
            else
            {
                Debug.LogWarning($"[Throwables] 找不到 {OiiaPrefabPath} 的 Model：請先跑 Tools > Boss > Build Boss。飛行物件先放一顆球。");
                var ball = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(ball.GetComponent<Collider>());
                ball.transform.SetParent(spin, false);
            }

            if (cat != null) Object.DestroyImmediate(cat);

            var hitbox = root.AddComponent<Hitbox>();
            var hso = new SerializedObject(hitbox);
            hso.FindProperty("targetMask").intValue = 1 << HurtboxLayer;
            hso.ApplyModifiedPropertiesWithoutUndo();
            hitbox.SetSphere(Vector3.zero, 0.9f);

            var projectile = root.AddComponent<ThrownProjectile>();
            var pso = new SerializedObject(projectile);
            pso.FindProperty("hitbox").objectReferenceValue = hitbox;
            pso.FindProperty("visual").objectReferenceValue = spin;
            pso.ApplyModifiedPropertiesWithoutUndo();

            var saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            return saved.GetComponent<ThrownProjectile>();
        }

        // 只留外觀：拿掉碰撞、腳本、粒子以外的元件；關著的子物件（星星、電光）刪掉
        static void StripToVisuals(GameObject model)
        {
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                if (t != null && t != model.transform && !t.gameObject.activeSelf) Object.DestroyImmediate(t.gameObject);
            }
            foreach (var script in model.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(script); // 先拿掉腳本，它們要求的碰撞才刪得掉
            foreach (var c in model.GetComponentsInChildren<Component>(true))
            {
                if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer || c is SkinnedMeshRenderer) continue;
                Object.DestroyImmediate(c);
            }
            foreach (var t in model.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 0;
        }

        static bool TryBounds(GameObject go, out Bounds bounds)
        {
            bounds = default;
            bool any = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            return any;
        }

        // ---------- 資產小工具 ----------

        static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        // 登記音效 ID（表裡沒有時借 borrow 那一列的檔案），資料的 ID 空的才填
        static void FillSound(ref FeedbackCue cue, string id, string borrow, float volume)
        {
            SoundTableEditor.Ensure(id, SoundTableEditor.Get(borrow)?.clips, volume);
            if (cue.sound.IsEmpty) cue.sound = new SoundId(id);
        }

        // ---------- 佔位圖示：躺平的 OIIA 貓頭與速度線（只在不存在時產生） ----------

        const int IconSize = 128;

        static Sprite GetIcon()
        {
            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
            if (sprite != null) return sprite;
            DaoDunDogBuilder.EnsureFolder(IconPath.Substring(0, IconPath.LastIndexOf('/')));
            var tex = new Texture2D(IconSize, IconSize, TextureFormat.RGBA32, false);
            var pixels = new Color[IconSize * IconSize];
            for (int y = 0; y < IconSize; y++)
            {
                for (int x = 0; x < IconSize; x++)
                    pixels[y * IconSize + x] = DrawIcon(new Vector2((x + 0.5f) / IconSize * 2f - 1f, (y + 0.5f) / IconSize * 2f - 1f));
            }
            tex.SetPixels(pixels);
            File.WriteAllBytes(IconPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(IconPath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(IconPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(IconPath);
        }

        static float Cover(float d) => Mathf.Clamp01(0.5f - d * IconSize * 0.5f);

        static Color Over(Color under, Color color, float coverage)
        {
            float a = color.a * coverage;
            float outA = a + under.a * (1f - a);
            if (outA <= 0f) return Color.clear;
            Color rgb = (color * a + under * (under.a * (1f - a))) / outA;
            rgb.a = outA;
            return rgb;
        }

        static float Segment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 pa = p - a, ba = b - a;
            float h = Mathf.Clamp01(Vector2.Dot(pa, ba) / Vector2.Dot(ba, ba));
            return (pa - ba * h).magnitude;
        }

        static float Triangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
        {
            float d = Mathf.Min(Segment(p, a, b), Mathf.Min(Segment(p, b, c), Segment(p, c, a)));
            float s1 = (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
            float s2 = (c.x - b.x) * (p.y - b.y) - (c.y - b.y) * (p.x - b.x);
            float s3 = (a.x - c.x) * (p.y - c.y) - (a.y - c.y) * (p.x - c.x);
            bool inside = (s1 >= 0f && s2 >= 0f && s3 >= 0f) || (s1 <= 0f && s2 <= 0f && s3 <= 0f);
            return inside ? -d : d;
        }

        // 往右飛、頭朝右的貓頭（側躺 90°），左邊三條速度線
        static Color DrawIcon(Vector2 p)
        {
            var c = Color.clear;
            var line = new Color(1f, 0.85f, 0.4f, 0.9f);
            for (int i = -1; i <= 1; i++)
            {
                float y = i * 0.28f;
                c = Over(c, line, Cover(Segment(p, new Vector2(-0.95f, y), new Vector2(-0.45f + Mathf.Abs(i) * 0.12f, y)) - 0.035f));
            }
            // 旋轉 90°：臉的「上」朝右
            Vector2 q = new Vector2(-p.y, p.x - 0.15f);
            var fur = new Color(0.92f, 0.9f, 0.86f);
            var outline = new Color(0.25f, 0.22f, 0.2f);
            float earL = Triangle(q, new Vector2(-0.52f, 0.2f), new Vector2(-0.42f, 0.72f), new Vector2(-0.1f, 0.38f));
            float earR = Triangle(q, new Vector2(0.52f, 0.2f), new Vector2(0.42f, 0.72f), new Vector2(0.1f, 0.38f));
            float head = new Vector2(q.x, q.y / 0.9f).magnitude - 0.55f;
            float shape = Mathf.Min(head, Mathf.Min(earL, earR));
            c = Over(c, outline, Cover(shape - 0.05f));
            c = Over(c, fur, Cover(shape));
            c = Over(c, new Color(1f, 0.6f, 0.65f), Cover(Mathf.Min(earL + 0.07f, earR + 0.07f)));
            // 眼睛（轉暈的螺旋用兩圈代替）
            foreach (float ex in new[] { -0.22f, 0.22f })
            {
                Vector2 e = q - new Vector2(ex, 0.05f);
                c = Over(c, outline, Cover(Mathf.Abs(e.magnitude - 0.1f) - 0.025f));
                c = Over(c, outline, Cover(e.magnitude - 0.03f));
            }
            c = Over(c, new Color(1f, 0.5f, 0.6f), Cover(Triangle(q, new Vector2(-0.06f, -0.12f), new Vector2(0.06f, -0.12f), new Vector2(0f, -0.2f))));
            // 張開的嘴（OIIA）
            float mouth = new Vector2(q.x / 0.6f, q.y + 0.33f).magnitude - 0.09f;
            c = Over(c, new Color(0.45f, 0.12f, 0.15f), Cover(mouth));
            return c;
        }
    }
}
