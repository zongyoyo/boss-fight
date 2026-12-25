using System.Collections.Generic;
using BossFight.Boss;
using BossFight.Boss.Moves;
using BossFight.Core;
using BossFight.Hazards;
using UnityEditor;
using UnityEngine;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 狂戰貓的六個新招（Dec 25，使用者確認的方案）：招式資料、架式表的候選與元件的接線。都只在不存在時建立，之後在資產調。
    /// 第一階段：拖刀衝斬（遠距起手）、突刺（中距起手）、肩撞（近距起手）、躍肩劈（左上的慢招）；第二階段：十字月牙（上）、瞬身背斬（右後、左上）。
    /// </summary>
    public static partial class BerserkerCatBuilder
    {
        static void AddMoveSetData(List<BerserkerCatMoveData> list)
        {
            const BerserkerCatStance None = BerserkerCatStance.None, Left = BerserkerCatStance.LeftShoulder, Right = BerserkerCatStance.RightBack, Up = BerserkerCatStance.Overhead;
            // 拖刀衝斬：壓低 0.35 → 衝刺（11 m/s，最多 0.9 秒）→ 煞住 0.25 → 斜撩 0.16；結束在上，接得到跳斬與擲刃
            list.Add(GetOrCreate<BerserkerCatDragSlashData>($"{MoveDir}/DragSlash.asset", d =>
            {
                InitCommon(d, Spec("DragSlash", "拖刀衝斬", S(None), Up, 0f, 0f, 0f), 0.35f, 0.35f, 1.3f, 12f);
                InitSword(d, 0.16f, 5.1f, 90f, 3.5f, 0.6f, HitReaction.Medium, false);
            }));
            // 突刺：平拉 0.5 → 刺出 0.14，弓步踏 2.4 m；1.3 × 5.4 m 的長直線
            list.Add(GetOrCreate<BerserkerCatThrustData>($"{MoveDir}/Thrust.asset", d =>
            {
                InitCommon(d, Spec("Thrust", "突刺", S(None, Right), Right, 0f, 0f, 0f), 0.5f, 0.3f, 1.1f, 10f);
                InitSword(d, 0.14f, 5.4f, 0f, 2.5f, 2.4f, HitReaction.Medium, false);
                d.lungeDuration = 0.12f;
                d.lineWidth = 1.3f;
            }));
            // 肩撞：0.35 → 往前撞 1.5 m；傷害 0.6 倍、一定接下一刀
            list.Add(GetOrCreate<BerserkerCatBashData>($"{MoveDir}/Bash.asset", d =>
            {
                InitCommon(d, Spec("Bash", "肩撞", S(None, Right), Right, 0f, 0f, 0f), 0.35f, 0.25f, 0.6f, 6f);
                InitSword(d, 0.14f, 3f, 90f, 2.5f, 1.5f, HitReaction.Medium, false);
                d.lungeDuration = 0.14f;
                d.lungeStopGap = 0.3f;
                d.mustFollowUp = true;
            }));
            // 躍肩劈：頂起 0.3 ＋ 拉滿 0.35 → 小跳劈下 0.16；比快速斜砍慢半拍，重
            list.Add(GetOrCreate<BerserkerCatHopChopData>($"{MoveDir}/HopChop.asset", d =>
            {
                InitCommon(d, Spec("HopChop", "躍肩劈", S(Left), BerserkerCatStance.Landed, 0f, 0f, 0f), 0.65f, 0.4f, 1.6f, 18f);
                InitSword(d, 0.16f, 4.4f, 0f, 4f, 2.6f, HitReaction.Heavy, false);
                d.lungeDuration = 0.16f;
                d.lungeStopGap = 0.9f;
                d.lineWidth = 2.2f;
            }));
            // 十字月牙（第二階段）：兩刀各一道劍氣，在玩家的位置交叉
            list.Add(GetOrCreate<BerserkerCatCrossWaveData>($"{Move2Dir}/CrossWave.asset", d =>
            {
                InitCommon(d, Spec("CrossWave", "十字月牙", S(Up), Right, 0f, 0f, 0f), 0.5f, 0.45f, 0.9f, 10f);
                d.phase = 2;
                d.phaseScaling = false;
            }));
            // 瞬身背斬（第二階段）：消失 0.25 → 在玩家另一側現身蓄 0.45 → 橫掃 0.14
            list.Add(GetOrCreate<BerserkerCatBlinkSlashData>($"{Move2Dir}/BlinkSlash.asset", d =>
            {
                InitCommon(d, Spec("BlinkSlash", "瞬身背斬", S(Right, Left), Left, 0f, 0f, 0f), 0.45f, 0.35f, 1.1f, 12f);
                InitSword(d, 0.14f, 4.6f, 150f, 3f, 0.4f, HitReaction.Medium, false);
                d.phase = 2;
                d.phaseScaling = false;
                d.cooldown = 8f;
            }));
        }

        // 新招排進架式表：起手不再只有斜砍；表上已經有拖刀衝斬就不動（之後在資產調）
        static void UpgradeStancesMoveSet(BerserkerCatStanceData stances, Dictionary<string, BerserkerCatMoveData> m)
        {
            foreach (var name in new[] { "DragSlash", "Thrust", "Bash", "HopChop", "CrossWave", "BlinkSlash" })
                if (!m.ContainsKey(name)) return;
            foreach (var e in stances.stances)
                foreach (var list in new[] { e.near, e.mid, e.far })
                    foreach (var c in list)
                        if (c != null && c.move == m["DragSlash"]) return;

            // 改已有候選的權重（move 是 null = 依種類找），沒有就加上
            BerserkerCatCandidate[] Set(BerserkerCatCandidate[] list, params (string move, BerserkerCatChoiceKind kind, float weight)[] changes)
            {
                var result = new List<BerserkerCatCandidate>(list);
                foreach (var (move, kind, weight) in changes)
                {
                    var data = move != null ? m[move] : null;
                    var found = result.Find(c => move != null ? c.move == data : c.kind == kind);
                    if (found != null) found.weight = weight;
                    else result.Add(new BerserkerCatCandidate { kind = kind, move = data, weight = weight, minPhase = data != null && data.phase > 1 ? data.phase : 1 });
                }
                return result.ToArray();
            }
            (string, BerserkerCatChoiceKind, float) Do(string move, float weight) => (move, BerserkerCatChoiceKind.Move, weight);
            (string, BerserkerCatChoiceKind, float) By(BerserkerCatChoiceKind kind, float weight) => (null, kind, weight);

            foreach (var e in stances.stances)
            {
                switch (e.stance)
                {
                    case BerserkerCatStance.None:
                        e.near = Set(e.near, Do("Slash", 20f), Do("Guard", 22f), Do("Bash", 30f));
                        e.mid = Set(e.mid, Do("Slash", 15f), Do("Guard", 20f), Do("Thrust", 32f), Do("DragSlash", 10f), By(BerserkerCatChoiceKind.Approach, 18f));
                        e.far = Set(e.far, By(BerserkerCatChoiceKind.Dash, 35f), Do("Guard", 15f), Do("DragSlash", 50f));
                        break;
                    case BerserkerCatStance.LeftShoulder:
                        e.near = Set(e.near, Do("Slash", 60f), Do("HopChop", 40f), Do("BlinkSlash", 20f));
                        e.mid = Set(e.mid, Do("Slash", 50f), Do("HopChop", 50f), Do("BlinkSlash", 25f));
                        e.far = Set(e.far, Do("BlinkSlash", 60f));
                        break;
                    case BerserkerCatStance.RightBack:
                        e.near = Set(e.near, Do("Bash", 12f), Do("BlinkSlash", 15f));
                        e.mid = Set(e.mid, Do("Thrust", 15f), Do("BlinkSlash", 25f));
                        e.far = Set(e.far, Do("BlinkSlash", 30f));
                        break;
                    case BerserkerCatStance.Overhead:
                        e.near = Set(e.near, Do("CrossWave", 12f));
                        e.mid = Set(e.mid, Do("CrossWave", 30f));
                        e.far = Set(e.far, Do("CrossWave", 45f));
                        break;
                }
            }
            EditorUtility.SetDirty(stances);
            Debug.Log("[BerserkerCat] 架式表補上六個新招（Dec 25）");
        }

        // 新招的元件；不是新招回傳 null。持刀的共通欄位在 AddMove 接，這裡給刀光的樣子
        static BossMove AddMoveSetComponent(GameObject go, BerserkerCatMoveData d, ref float tilt, ref float size, ref float height)
        {
            switch (d)
            {
                case BerserkerCatDragSlashData _:
                    tilt = 145f;
                    size = 3.4f;
                    height = 1.7f;
                    return go.AddComponent<BerserkerCatDragSlashMove>();
                case BerserkerCatThrustData _:
                    height = 1.45f;
                    return go.AddComponent<BerserkerCatThrustMove>();
                case BerserkerCatBashData _:
                    size = 1.5f;
                    height = 1.6f;
                    return go.AddComponent<BerserkerCatBashMove>();
                case BerserkerCatHopChopData _:
                    tilt = 90f;
                    size = 3.3f;
                    height = 1.6f;
                    return go.AddComponent<BerserkerCatHopChopMove>();
                case BerserkerCatBlinkSlashData _:
                    tilt = 180f;
                    size = 3.6f;
                    height = 1.15f;
                    return go.AddComponent<BerserkerCatBlinkSlashMove>();
                case BerserkerCatCrossWaveData _: return go.AddComponent<BerserkerCatCrossWaveMove>();
                default: return null;
            }
        }

        static void WireMoveSet(SerializedObject so, BossMove move, GameObject go, Transform attacker, int hurtLayer, MoveParts parts)
        {
            switch (move)
            {
                case BerserkerCatThrustMove _: so.FindProperty("slashPrefab").objectReferenceValue = parts.fx.thrust; break;
                case BerserkerCatBashMove _: so.FindProperty("slashPrefab").objectReferenceValue = parts.fx.bash; break;
                case BerserkerCatHopChopMove _: so.FindProperty("crackPrefab").objectReferenceValue = parts.fx.crack; break;
                case BerserkerCatBlinkSlashMove _: so.FindProperty("afterimage").objectReferenceValue = parts.afterimage; break;
                case BerserkerCatCrossWaveMove _:
                    var hitboxes = so.FindProperty("hitboxes");
                    hitboxes.arraySize = 2;
                    for (int i = 0; i < 2; i++)
                    {
                        // 判定每幀擺到劍氣前緣，放在自己的子物件上
                        var hb = HazardBuilder.AddHitbox(DaoDunDogBuilder.Node(go.transform, $"WaveHitbox{i}", Vector3.zero).gameObject, hurtLayer);
                        DaoDunDogBuilder.SetReference(hb, "attacker", attacker);
                        hitboxes.GetArrayElementAtIndex(i).objectReferenceValue = hb;
                    }
                    so.FindProperty("telegraphPrefab").objectReferenceValue = LoadFx<GroundTelegraph>(TelegraphPath);
                    so.FindProperty("wavePrefab").objectReferenceValue = parts.fx.wave;
                    so.FindProperty("slashPrefab").objectReferenceValue = LoadFx<TimedFx>(SlashFxPath);
                    so.FindProperty("emberPrefab").objectReferenceValue = parts.fx.sparks;
                    break;
            }
        }
    }
}
