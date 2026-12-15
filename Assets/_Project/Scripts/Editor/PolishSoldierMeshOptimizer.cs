using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Giam luoi tung phan cua PolishSoldier roi gop tat ca thanh 1 SkinnedMeshRenderer, moi material 1 submesh, kem Mesh LOD tu dong.
// Phan cung (non, mat na, bang dan...) gan 100% vao xuong la transform cu cua no -> van di theo tay / dau nhu truoc.
// Quay ve ban cu: xoa Body_Merged trong CHR_PolishSoldier va Revert cac Removed Component
public static class PolishSoldierMeshOptimizer
{
    private const string PREFAB_PATH = "Assets/_Project/Prefabs/Characters/CHR_PolishSoldier.prefab";
    private const string MESH_PATH = "Assets/_Project/Models/Characters/Polish/PolishSoldier_Merged.asset";
    private const string MERGED_NAME = "Body_Merged";
    private const int INDICES_PER_TRIANGLE = 3;

    // Bo sinh LOD giam theo bac ~50% -> 0.55 lay dung 1 bac. Giam 2 bac thi ao giap bi thung khi dung sat.
    // Phan nho da it tam giac san, giam nua se vo hinh
    private const float KEEP_RATIO = 0.55f;
    private const int MIN_PART_TRIANGLES = 700;
    // Animation vuon tay / nhay ra ngoai khung dung yen -> noi khung de khong bi cat hinh khi van con thay
    private const float BOUNDS_MARGIN = 0.6f;
    // Cac bac xa hon chi con vai tram tam giac, vo hinh ma van ton RAM
    private const int MAX_FAR_LODS = 4;
    private const float BIND_POSE_TOLERANCE = 0.0001f;

    private sealed class MergedMesh
    {
        public readonly List<Vector3> vertices = new List<Vector3>();
        public readonly List<Vector3> normals = new List<Vector3>();
        public readonly List<Vector4> tangents = new List<Vector4>();
        public readonly List<Vector2> uvs = new List<Vector2>();
        public readonly List<BoneWeight> weights = new List<BoneWeight>();
        public readonly List<Transform> bones = new List<Transform>();
        public readonly List<Matrix4x4> bindPoses = new List<Matrix4x4>();
        public readonly List<Material> materials = new List<Material>();
        public readonly List<List<int>> submeshes = new List<List<int>>();
    }

    public static string Optimize()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PREFAB_PATH) == null)
        {
            return $"prefab not found at {PREFAB_PATH}.";
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(PREFAB_PATH);
        try
        {
            if (contents.transform.Find(MERGED_NAME) != null)
            {
                return "already merged, nothing to do.";
            }

            List<Renderer> parts = new List<Renderer>();
            foreach (Renderer renderer in contents.GetComponentsInChildren<Renderer>(false))
            {
                if (renderer.enabled && GetMesh(renderer) != null)
                {
                    parts.Add(renderer);
                }
            }

            MergedMesh merged = new MergedMesh();
            int trianglesBefore = 0;
            foreach (Renderer part in parts)
            {
                trianglesBefore += AddPart(part, contents.transform, merged);
            }

            Mesh mesh = MeshReductionUtility.LoadOrCreateEmptyMesh(MESH_PATH);
            FillMesh(mesh, merged);
            CreateRenderer(contents.transform, mesh, merged, parts[0]);
            foreach (Renderer part in parts)
            {
                RemoveRenderer(part);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PREFAB_PATH);
            return $"{parts.Count} meshes -> 1 ({merged.materials.Count} materials), {trianglesBefore:N0} triangles -> {CountTriangles(mesh, 0):N0} up close, "
                + $"{CountTriangles(mesh, mesh.lodCount - 1):N0} far away.";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static Mesh GetMesh(Renderer renderer)
    {
        if (renderer is SkinnedMeshRenderer skinned)
        {
            return skinned.sharedMesh;
        }

        MeshFilter filter = renderer.GetComponent<MeshFilter>();
        return filter != null ? filter.sharedMesh : null;
    }

    // Tra ve so tam giac goc cua phan nay
    private static int AddPart(Renderer part, Transform root, MergedMesh merged)
    {
        Mesh mesh = MeshReductionUtility.CreateReadableCopy(GetMesh(part));
        try
        {
            SkinnedMeshRenderer skinned = part as SkinnedMeshRenderer;
            Transform[] partBones = skinned != null ? skinned.bones : new Transform[] { part.transform };
            Matrix4x4[] partBindPoses = skinned != null ? mesh.bindposes : new Matrix4x4[] { Matrix4x4.identity };

            // Dua moi phan ve chung khong gian cua goc nhan vat: bo sinh LOD do sai so theo kich thuoc that
            Matrix4x4 toRoot = root.worldToLocalMatrix * partBones[0].localToWorldMatrix * partBindPoses[0];
            int[] boneMap = new int[partBones.Length];
            for (int i = 0; i < partBones.Length; i++)
            {
                boneMap[i] = GetOrAddBone(merged, partBones[i], partBindPoses[i] * toRoot.inverse);
            }

            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Vector2[] uvs = mesh.uv;
            BoneWeight[] weights = skinned != null ? mesh.boneWeights : null;
            Material[] materials = part.sharedMaterials;
            Matrix4x4 normalMatrix = toRoot.inverse.transpose;
            // Scale am lat chieu tam giac
            bool isFlipped = toRoot.determinant < 0f;
            Dictionary<int, int> remap = new Dictionary<int, int>();
            int triangleCount = 0;
            for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
            {
                int[] indices = mesh.GetIndices(submesh);
                int triangles = indices.Length / INDICES_PER_TRIANGLE;
                triangleCount += triangles;
                int target = Mathf.Max(MIN_PART_TRIANGLES, Mathf.RoundToInt(triangles * KEEP_RATIO));
                List<int> output = GetSubmesh(merged, materials[Mathf.Min(submesh, materials.Length - 1)]);
                int[] reduced = MeshReductionUtility.Reduce(mesh, indices, target);
                for (int i = 0; i < reduced.Length; i++)
                {
                    int index = isFlipped ? reduced[i - i % INDICES_PER_TRIANGLE + (INDICES_PER_TRIANGLE - 1 - i % INDICES_PER_TRIANGLE)] : reduced[i];
                    if (!remap.TryGetValue(index, out int mapped))
                    {
                        mapped = merged.vertices.Count;
                        remap.Add(index, mapped);
                        merged.vertices.Add(toRoot.MultiplyPoint3x4(vertices[index]));
                        merged.normals.Add(normalMatrix.MultiplyVector(normals[index]).normalized);
                        merged.tangents.Add(TransformTangent(toRoot, tangents.Length > 0 ? tangents[index] : new Vector4(1f, 0f, 0f, 1f)));
                        merged.uvs.Add(uvs.Length > 0 ? uvs[index] : Vector2.zero);
                        merged.weights.Add(weights != null ? RemapWeight(weights[index], boneMap) : new BoneWeight { boneIndex0 = boneMap[0], weight0 = 1f });
                    }

                    output.Add(mapped);
                }
            }

            return triangleCount;
        }
        finally
        {
            Object.DestroyImmediate(mesh);
        }
    }

    private static Vector4 TransformTangent(Matrix4x4 matrix, Vector4 tangent)
    {
        Vector3 direction = matrix.MultiplyVector(new Vector3(tangent.x, tangent.y, tangent.z)).normalized;
        return new Vector4(direction.x, direction.y, direction.z, tangent.w);
    }

    private static int GetOrAddBone(MergedMesh merged, Transform bone, Matrix4x4 bindPose)
    {
        for (int i = 0; i < merged.bones.Count; i++)
        {
            if (merged.bones[i] == bone && IsClose(merged.bindPoses[i], bindPose))
            {
                return i;
            }
        }

        merged.bones.Add(bone);
        merged.bindPoses.Add(bindPose);
        return merged.bones.Count - 1;
    }

    private static bool IsClose(Matrix4x4 a, Matrix4x4 b)
    {
        for (int i = 0; i < 16; i++)
        {
            if (Mathf.Abs(a[i] - b[i]) > BIND_POSE_TOLERANCE * Mathf.Max(1f, Mathf.Abs(a[i])))
            {
                return false;
            }
        }

        return true;
    }

    private static BoneWeight RemapWeight(BoneWeight weight, int[] boneMap)
    {
        weight.boneIndex0 = boneMap[weight.boneIndex0];
        weight.boneIndex1 = boneMap[weight.boneIndex1];
        weight.boneIndex2 = boneMap[weight.boneIndex2];
        weight.boneIndex3 = boneMap[weight.boneIndex3];
        return weight;
    }

    private static List<int> GetSubmesh(MergedMesh merged, Material material)
    {
        int index = merged.materials.IndexOf(material);
        if (index < 0)
        {
            index = merged.materials.Count;
            merged.materials.Add(material);
            merged.submeshes.Add(new List<int>());
        }

        return merged.submeshes[index];
    }

    private static void FillMesh(Mesh mesh, MergedMesh merged)
    {
        mesh.indexFormat = merged.vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(merged.vertices);
        mesh.SetNormals(merged.normals);
        mesh.SetTangents(merged.tangents);
        mesh.SetUVs(0, merged.uvs);
        mesh.boneWeights = merged.weights.ToArray();
        mesh.bindposes = merged.bindPoses.ToArray();
        mesh.subMeshCount = merged.submeshes.Count;
        for (int i = 0; i < merged.submeshes.Count; i++)
        {
            mesh.SetTriangles(merged.submeshes[i], i);
        }

        mesh.RecalculateBounds();
        mesh.Optimize();
        MeshLodUtility.GenerateMeshLods(mesh, MAX_FAR_LODS);
        MeshReductionUtility.SaveMesh(mesh);
    }

    private static void CreateRenderer(Transform root, Mesh mesh, MergedMesh merged, Renderer template)
    {
        GameObject body = new GameObject(MERGED_NAME) { layer = template.gameObject.layer };
        body.transform.SetParent(root, false);
        SkinnedMeshRenderer renderer = body.AddComponent<SkinnedMeshRenderer>();
        renderer.sharedMesh = mesh;
        renderer.bones = merged.bones.ToArray();
        renderer.sharedMaterials = merged.materials.ToArray();
        renderer.rootBone = root;
        renderer.shadowCastingMode = template.shadowCastingMode;
        renderer.receiveShadows = template.receiveShadows;
        renderer.updateWhenOffscreen = false;
        Bounds bounds = mesh.bounds;
        bounds.Expand(BOUNDS_MARGIN * 2f);
        renderer.localBounds = bounds;
    }

    private static void RemoveRenderer(Renderer part)
    {
        MeshFilter filter = part.GetComponent<MeshFilter>();
        Object.DestroyImmediate(part);
        if (filter != null)
        {
            Object.DestroyImmediate(filter);
        }
    }

    private static long CountTriangles(Mesh mesh, int level)
    {
        long indices = 0L;
        for (int submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            indices += mesh.GetLod(submesh, level).indexCount;
        }

        return indices / INDICES_PER_TRIANGLE;
    }
}
