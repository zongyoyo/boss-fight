using System;
using Unity.Collections;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace BossFight.EditorTools
{
    /// <summary>
    /// 把正式模型的一塊網格變成蒙皮網格（守衛的藤條、村長的斗篷與鬍子）：匯入的 FBX 不能讀寫，
    /// 所以從 MeshData 複製一份、加上骨頭權重存成資產，再把 MeshRenderer 換成 SkinnedMeshRenderer。
    /// </summary>
    static class SkinnedMeshCopy
    {
        /// <summary>複製 source、每個頂點用 weight 算權重，存到 folder/&lt;網格名稱&gt;.asset（每次覆寫內容，GUID 不變）。</summary>
        public static Mesh Save(Mesh source, string folder, Matrix4x4[] bind, Func<Vector3, BoneWeight> weight)
        {
            string path = folder + "/" + source.name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                DaoDunDogBuilder.EnsureFolder(folder);
                mesh = new Mesh { name = source.name };
                AssetDatabase.CreateAsset(mesh, path);
            }
            else mesh.Clear();
            using (var array = MeshUtility.AcquireReadOnlyMeshData(source))
            {
                var data = array[0];
                int count = data.vertexCount;
                using var vertices = new NativeArray<Vector3>(count, Allocator.Temp);
                using var normals = new NativeArray<Vector3>(count, Allocator.Temp);
                using var uv = new NativeArray<Vector2>(count, Allocator.Temp);
                data.GetVertices(vertices);
                data.GetNormals(normals);
                data.GetUVs(0, uv);
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                mesh.subMeshCount = data.subMeshCount;
                for (int s = 0; s < data.subMeshCount; s++)
                {
                    using var indices = new NativeArray<int>(data.GetSubMesh(s).indexCount, Allocator.Temp);
                    data.GetIndices(indices, s);
                    mesh.SetIndices(indices, MeshTopology.Triangles, s);
                }
                var weights = new BoneWeight[count];
                for (int i = 0; i < count; i++) weights[i] = weight(vertices[i]);
                mesh.boneWeights = weights;
            }
            mesh.bindposes = bind;
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        /// <summary>filter 的 MeshRenderer 換成用 mesh 與 bones 的 SkinnedMeshRenderer；bones[0] 是根。</summary>
        public static SkinnedMeshRenderer Replace(MeshFilter filter, Mesh mesh, Transform[] bones, Bounds bounds)
        {
            var go = filter.gameObject;
            var materials = go.GetComponent<MeshRenderer>().sharedMaterials;
            Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
            Object.DestroyImmediate(filter);
            var skin = go.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = mesh;
            skin.sharedMaterials = materials;
            skin.bones = bones;
            skin.rootBone = bones[0];
            skin.localBounds = bounds;
            return skin;
        }
    }
}
