using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Giam luoi bang bo sinh Mesh LOD cua Unity (chi dung duoc trong Editor). Dung chung cho cay thong va PolishSoldier
public static class MeshReductionUtility
{
    private const int INDICES_PER_TRIANGLE = 3;

    // Tra ve chi so cua muc chi tiet cao nhat co so tam giac <= targetTriangles.
    // Luoi nho khong giam sau duoc thi tra ve muc thap nhat bo sinh lam ra
    public static int[] Reduce(Mesh source, int[] indices, int targetTriangles)
    {
        if (indices.Length / INDICES_PER_TRIANGLE <= targetTriangles)
        {
            return indices;
        }

        // Chi dua cac dinh dang dung vao luoi tam: goi cho tung canh cay thi khong phai chep ca 94.000 dinh moi lan
        Vector3[] vertices = source.vertices;
        Vector3[] normals = source.normals;
        Vector2[] uvs = source.uv;
        List<int> sourceIndices = new List<int>();
        Dictionary<int, int> remap = new Dictionary<int, int>();
        int[] workIndices = new int[indices.Length];
        for (int i = 0; i < indices.Length; i++)
        {
            if (!remap.TryGetValue(indices[i], out int mapped))
            {
                mapped = sourceIndices.Count;
                remap.Add(indices[i], mapped);
                sourceIndices.Add(indices[i]);
            }

            workIndices[i] = mapped;
        }

        Mesh work = new Mesh { indexFormat = IndexFormat.UInt32 };
        try
        {
            work.SetVertices(sourceIndices.ConvertAll(index => vertices[index]));
            work.SetNormals(sourceIndices.ConvertAll(index => normals[index]));
            work.SetUVs(0, sourceIndices.ConvertAll(index => uvs[index]));
            work.SetIndices(workIndices, MeshTopology.Triangles, 0);
            MeshLodUtility.GenerateMeshLods(work);

            int[] reduced = workIndices;
            for (int level = 1; level < work.lodCount; level++)
            {
                reduced = work.GetIndices(0, level, true);
                if (reduced.Length / INDICES_PER_TRIANGLE <= targetTriangles)
                {
                    break;
                }
            }

            return System.Array.ConvertAll(reduced, index => sourceIndices[index]);
        }
        finally
        {
            Object.DestroyImmediate(work);
        }
    }

    // glTFast co the import mesh khong Read/Write -> lam viec tren ban sao da mo khoa
    public static Mesh CreateReadableCopy(Mesh source)
    {
        Mesh copy = Object.Instantiate(source);
        if (!copy.isReadable)
        {
            SerializedObject serialized = new SerializedObject(copy);
            serialized.FindProperty("m_IsReadable").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        return copy;
    }

    // Lay asset cu da xoa trang de do lai du lieu bang API cua Mesh, hoac tao moi.
    // Khong dung CopySerialized / xoa roi tao lai: GPU giu du lieu cu (la bi ve bang texture vo cay), prefab mat tham chieu mesh
    public static Mesh LoadOrCreateEmptyMesh(string path)
    {
        Mesh mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (mesh == null)
        {
            mesh = new Mesh { name = Path.GetFileNameWithoutExtension(path) };
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        mesh.Clear(false);
        return mesh;
    }

    public static void SaveMesh(Mesh mesh)
    {
        EditorUtility.SetDirty(mesh);
        AssetDatabase.SaveAssetIfDirty(mesh);
    }
}
