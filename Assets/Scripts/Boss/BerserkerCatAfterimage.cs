using System.Collections.Generic;
using UnityEngine;

namespace BossFight.Boss
{
    /// <summary>
    /// 狂戰貓化為殘影時留在原地的半透明影子（T40，瞬刃劍氣）：Capture 記下模型每個網格此刻的姿勢（蒙皮的尾巴 BakeMesh 一份），
    /// lifetime 秒內用半透明材質直接畫（Graphics.RenderMesh，不產生物件）並淡出。做法照 BossPhaseVisual 的殘影。全是視覺參數。
    /// </summary>
    [DisallowMultipleComponent]
    public class BerserkerCatAfterimage : MonoBehaviour
    {
        [Tooltip("複製這個模型底下所有的 MeshRenderer 與 SkinnedMeshRenderer")]
        [SerializeField] Transform model;
        [Tooltip("殘影材質（半透明、吃 _BaseColor）")]
        [SerializeField] Material ghostMaterial;
        [SerializeField] [ColorUsage(true, true)] Color ghostColor = new Color(1.6f, 1.6f, 1.8f, 0.5f);
        [Tooltip("淡出的時間（秒）")]
        [Min(0.01f)] [SerializeField] float lifetime = 0.6f;

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        struct Part
        {
            public Mesh mesh;
            public Renderer renderer;
            public Transform transform;
            public SkinnedMeshRenderer skin;
        }

        readonly List<Part> parts = new List<Part>();
        Matrix4x4[] matrices = new Matrix4x4[0];
        bool[] visible = new bool[0];
        Mesh[] baked = new Mesh[0];
        MaterialPropertyBlock block;
        float age = -1f;
        Color tint;

        void Awake()
        {
            block = new MaterialPropertyBlock();
            if (model == null) return;
            foreach (var filter in model.GetComponentsInChildren<MeshFilter>(true))
            {
                var r = filter.GetComponent<MeshRenderer>();
                if (r == null || filter.sharedMesh == null) continue;
                parts.Add(new Part { mesh = filter.sharedMesh, renderer = r, transform = filter.transform });
            }
            foreach (var skin in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                parts.Add(new Part { renderer = skin, transform = skin.transform, skin = skin });
            matrices = new Matrix4x4[parts.Count];
            visible = new bool[parts.Count];
            baked = new Mesh[parts.Count];
        }

        void OnDestroy()
        {
            foreach (var m in baked)
            {
                if (m != null) Destroy(m);
            }
        }

        /// <summary>記下目前的姿勢，開始淡出（只留一個；再呼叫會蓋掉上一個）。color 留空 = ghostColor。</summary>
        public void Capture(Color? color = null)
        {
            tint = color ?? ghostColor;
            if (ghostMaterial == null) return;
            for (int i = 0; i < parts.Count; i++)
            {
                var p = parts[i];
                visible[i] = p.renderer.enabled && p.renderer.gameObject.activeInHierarchy;
                if (p.skin != null)
                {
                    if (baked[i] == null) baked[i] = new Mesh { name = "BerserkerCatAfterimage" };
                    p.skin.BakeMesh(baked[i], true);
                    // BakeMesh(useScale) 已經含縮放，矩陣只用位置與旋轉
                    matrices[i] = Matrix4x4.TRS(p.transform.position, p.transform.rotation, Vector3.one);
                }
                else matrices[i] = p.transform.localToWorldMatrix;
            }
            age = 0f;
        }

        void Update()
        {
            if (age < 0f || ghostMaterial == null) return;
            age += Time.deltaTime;
            if (age >= lifetime)
            {
                age = -1f;
                return;
            }
            float k = 1f - age / lifetime;
            Color c = tint * k;
            c.a = tint.a * k;
            block.SetColor(BaseColorId, c);
            var rp = new RenderParams(ghostMaterial)
            {
                matProps = block,
                shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
                receiveShadows = false,
            };
            for (int i = 0; i < parts.Count; i++)
            {
                if (!visible[i]) continue;
                var mesh = parts[i].skin != null ? baked[i] : parts[i].mesh;
                if (mesh != null) Graphics.RenderMesh(rp, mesh, 0, matrices[i]);
            }
        }
    }
}
