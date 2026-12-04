using System;
using BossFight.Core;
using BossFight.Hazards;
using UnityEngine;

namespace BossFight.Hub
{
    /// <summary>
    /// 休息區靶場的稻草人與箭靶（Dec 4，使用者決定）：可以被刀、投擲物打的目標，不會壞、不扣血。
    /// 傷害照規則走 Hitbox → Hurtbox（子物件的受擊範圍，Hurtbox 層）→ TakeDamage：回傳 Hit、跳傷害數字，模型往遠離攻擊來源的方向晃一下
    /// （帶硬直的攻擊——投擲物——晃得比較大）。實心碰撞在根物件上（HubSceneryBuilder 加），投擲物撞到它時會停下來讓受擊範圍結算。
    /// 晃動、數字顏色都是純表現的參數，不影響玩法。
    /// </summary>
    [DisallowMultipleComponent]
    public class RangeTarget : MonoBehaviour, IDamageable
    {
        [Tooltip("會晃的模型（以底部為支點）")]
        [SerializeField] Transform wobbleRoot;
        [Tooltip("傷害數字（Prefabs/Hazards/Fx_DamageNumber）")]
        [SerializeField] DamageNumber damageNumberPrefab;
        [Tooltip("傷害數字面向的鏡頭（Main Camera）")]
        [SerializeField] Transform view;
        [Tooltip("傷害數字出現的高度 (m)")]
        [SerializeField] float numberHeight = 2f;

        [Header("晃動（純表現）")]
        [Tooltip("每一點傷害晃幾度")]
        [SerializeField] float degreesPerDamage = 0.6f;
        [Tooltip("一下最多晃幾度")]
        [SerializeField] float maxDegrees = 18f;
        [Tooltip("帶硬直的攻擊（投擲物）的倍率")]
        [SerializeField] float flinchScale = 1.6f;
        [Tooltip("回彈的頻率（Hz）")]
        [SerializeField] float frequency = 2.2f;
        [Tooltip("阻尼（0 = 一直晃、1 = 不過頭）")]
        [Range(0f, 1f)] [SerializeField] float damping = 0.22f;

        [Header("傷害數字（純表現）")]
        [SerializeField] Color numberColor = Color.white;
        [Tooltip("帶硬直的攻擊（投擲物）的數字顏色")]
        [SerializeField] Color flinchNumberColor = new Color(1f, 0.6f, 0.2f);
        [SerializeField] float numberSize = 1f;

        /// <summary>被打中：(攻擊, 位置)。</summary>
        public event Action<DamageInfo, Vector3> OnHit;

        Quaternion restRotation;
        Vector3 axis = Vector3.right;
        float angle, velocity;

        void Awake()
        {
            if (wobbleRoot != null) restRotation = wobbleRoot.localRotation;
        }

        public DamageOutcome TakeDamage(in DamageInfo info)
        {
            Vector3 away = transform.position - info.sourcePosition;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = -transform.forward;
            // 往遠離來源的方向倒：繞「上 × 遠離」轉
            axis = Vector3.Cross(Vector3.up, away.normalized);
            float kick = Mathf.Min(maxDegrees, info.damage * degreesPerDamage) * (info.flinchTime > 0f ? flinchScale : 1f);
            velocity += kick * 2f * Mathf.PI * frequency;

            Vector3 at = transform.position + Vector3.up * numberHeight;
            if (damageNumberPrefab != null)
                DamageNumber.Spawn(damageNumberPrefab, at, Mathf.RoundToInt(info.damage).ToString(),
                                   info.flinchTime > 0f ? flinchNumberColor : numberColor, numberSize, view);
            OnHit?.Invoke(info, at);
            return DamageResult.Hit;
        }

        void Update()
        {
            if (wobbleRoot == null) return;
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            // 阻尼彈簧：角度回到 0
            float w = 2f * Mathf.PI * frequency;
            velocity += (-w * w * angle - 2f * damping * w * velocity) * dt;
            angle += velocity * dt;
            if (Mathf.Abs(angle) < 0.01f && Mathf.Abs(velocity) < 0.05f)
            {
                angle = velocity = 0f;
            }
            Vector3 localAxis = transform.InverseTransformDirection(axis);
            wobbleRoot.localRotation = Quaternion.AngleAxis(Mathf.Clamp(angle, -maxDegrees * flinchScale, maxDegrees * flinchScale), localAxis) * restRotation;
        }
    }
}
