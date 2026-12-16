using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// BG.glb co 3 "cay", moi cay that ra la 1 hang 5 cay giong het nhau (66.000 tam giac), va hang .002 nam chong len hang dau.
// -> lay 1 cay lam mau, giam luoi + LOD thanh prefab ENV_PineTree, dat lai dung vi tri cu, bo cay trung.
// Collider: Capsule om than cay thay cho MeshCollider.
// 3 hang cu bi tat + tag EditorOnly (khong vao build), khong xoa. Quay ve ban cu: xoa object PineTrees, bat lai 3 hang, tag Untagged
public static class PineTreeOptimizer
{
    private const string ROOT_NAME = "PineTrees";
    private const string TREE_NAME = "PineTree";
    private const string MESH_FOLDER = "Assets/_Project/Models/Environment/PineTree";
    private const string PREFAB_PATH = "Assets/_Project/Prefabs/Environment/ENV_PineTree.prefab";
    private const string TAG_EDITOR_ONLY = "EditorOnly";
    private const int BARK_SUBMESH = 0;
    private const int LEAF_SUBMESH = 1;
    private const int INDICES_PER_TRIANGLE = 3;

    // Than cay la manh lien duy nhat cao hon muc nay -> dung de dem cay trong 1 hang
    private const float TRUNK_MIN_HEIGHT = 10f;
    private const float WELD_PRECISION = 1000f;
    // Hang .002 lech hang dau 2 cm
    private const float DUPLICATE_DISTANCE = 0.1f;
    private const float COLLIDER_RADIUS = 0.35f;
    // La thua di nhung to ra de tan cay khong bi thung
    private const float MAX_LEAF_SCALE = 1.9f;

    private static readonly string[] ROW_NAMES =
    {
        "Large Evergreen Tree Mid-Poly 2",
        "Large Evergreen Tree Mid-Poly 2.001",
        "Large Evergreen Tree Mid-Poly 2.002",
    };

    // Moi LOD: so tam giac than + canh, ti le la giu lai, ti le chieu cao man hinh de chuyen sang LOD ke tiep
    private static readonly int[] BARK_TRIANGLES = { 4500, 1400, 300 };
    private static readonly float[] LEAF_RATIOS = { 1f, 0.5f, 0.28f };
    // Goc nhin doc cua Quest ~96 do, cay cao 14 m: ~18 m, ~50 m, khong bao gio bien mat trong map
    private static readonly float[] SCREEN_HEIGHTS = { 0.35f, 0.125f, 0.005f };

    private sealed class TreeSource
    {
        public Mesh mesh;
        public int[] barkIndices;
        public int[] leafIndices;
        // Chan than cay: goc toa do cua cay mau
        public Vector3 pivot;
    }

    public static string Optimize(Scene scene)
    {
        List<Transform> rows = new List<Transform>();
        foreach (string rowName in ROW_NAMES)
        {
            Transform row = SceneObjectFinder.Find(scene, rowName);
            // Hang nao da bi xoa tay (vi du hang trung) thi thoi, van lam cac hang con lai
            if (row != null)
            {
                rows.Add(row);
            }
        }

        if (rows.Count == 0)
        {
            return "no tree rows found, skipped.";
        }

        Transform parent = rows[0].parent;
        Transform oldRoot = SceneObjectFinder.Find(scene, ROOT_NAME);
        if (oldRoot != null)
        {
            Undo.DestroyObjectImmediate(oldRoot.gameObject);
        }

        GameObject prefab = null;
        GameObject root = new GameObject(ROOT_NAME) { layer = rows[0].gameObject.layer };
        root.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(root, nameof(PineTreeOptimizer));

        List<Vector3> placed = new List<Vector3>();
        int trianglesBefore = 0;
        int treesBefore = 0;
        foreach (Transform row in rows)
        {
            Mesh mesh = MeshReductionUtility.CreateReadableCopy(row.GetComponent<MeshFilter>().sharedMesh);
            List<Vector3> pivots = FindTreePivots(mesh);
            trianglesBefore += (mesh.GetIndices(BARK_SUBMESH).Length + mesh.GetIndices(LEAF_SUBMESH).Length) / INDICES_PER_TRIANGLE;
            treesBefore += pivots.Count;
            if (prefab == null && pivots.Count > 0)
            {
                prefab = BuildPrefab(ExtractTree(mesh, pivots, 0), row.GetComponent<MeshRenderer>());
            }

            foreach (Vector3 pivot in pivots)
            {
                Vector3 position = root.transform.InverseTransformPoint(row.TransformPoint(pivot));
                if (placed.Exists(other => Vector3.Distance(other, position) < DUPLICATE_DISTANCE))
                {
                    continue;
                }

                GameObject tree = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.transform);
                tree.name = $"{TREE_NAME}_{placed.Count + 1:00}";
                tree.transform.localPosition = position;
                tree.transform.rotation = row.rotation;
                placed.Add(position);
            }

            Object.DestroyImmediate(mesh);
            Undo.RecordObject(row.gameObject, nameof(PineTreeOptimizer));
            row.gameObject.SetActive(false);
            row.gameObject.tag = TAG_EDITOR_ONLY;
        }

        return $"{treesBefore} trees -> {placed.Count} (duplicates removed), {trianglesBefore:N0} triangles -> "
            + $"{placed.Count * CountTriangles(prefab, 0):N0} up close, {placed.Count * CountTriangles(prefab, SCREEN_HEIGHTS.Length - 1):N0} far away.";
    }

    private static int CountTriangles(GameObject prefab, int lod)
    {
        Renderer renderer = prefab.GetComponent<LODGroup>().GetLODs()[lod].renderers[0];
        Mesh mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
        return (int)((mesh.GetIndexCount(BARK_SUBMESH) + mesh.GetIndexCount(LEAF_SUBMESH)) / INDICES_PER_TRIANGLE);
    }

    private static List<Vector3> FindTreePivots(Mesh mesh)
    {
        List<Vector3> pivots = new List<Vector3>();
        foreach (List<int> piece in SplitPieces(mesh.vertices, mesh.GetIndices(BARK_SUBMESH), true))
        {
            Bounds bounds = GetBounds(mesh.vertices, piece);
            if (bounds.size.y >= TRUNK_MIN_HEIGHT)
            {
                pivots.Add(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            }
        }

        pivots.Sort((a, b) => a.x.CompareTo(b.x));
        return pivots;
    }

    // Moi tam giac thuoc ve than cay gan nhat (cac cay cach nhau 17 m, tan chi rong 3.7 m)
    private static TreeSource ExtractTree(Mesh mesh, List<Vector3> pivots, int treeIndex)
    {
        return new TreeSource
        {
            mesh = mesh,
            pivot = pivots[treeIndex],
            barkIndices = FilterByTree(mesh, BARK_SUBMESH, pivots, treeIndex),
            leafIndices = FilterByTree(mesh, LEAF_SUBMESH, pivots, treeIndex),
        };
    }

    private static int[] FilterByTree(Mesh mesh, int submesh, List<Vector3> pivots, int treeIndex)
    {
        Vector3[] vertices = mesh.vertices;
        int[] indices = mesh.GetIndices(submesh);
        List<int> kept = new List<int>();
        for (int i = 0; i < indices.Length; i += INDICES_PER_TRIANGLE)
        {
            float x = vertices[indices[i]].x;
            int nearest = 0;
            for (int p = 1; p < pivots.Count; p++)
            {
                if (Mathf.Abs(pivots[p].x - x) < Mathf.Abs(pivots[nearest].x - x))
                {
                    nearest = p;
                }
            }

            if (nearest == treeIndex)
            {
                kept.Add(indices[i]);
                kept.Add(indices[i + 1]);
                kept.Add(indices[i + 2]);
            }
        }

        return kept.ToArray();
    }

    private static GameObject BuildPrefab(TreeSource source, MeshRenderer originalRenderer)
    {
        Directory.CreateDirectory(MESH_FOLDER);
        Material[] materials = PineTreeWindMaterials.Convert(originalRenderer.sharedMaterials);
        GameObject tree = new GameObject(TREE_NAME) { layer = originalRenderer.gameObject.layer };
        try
        {
            LOD[] lods = new LOD[BARK_TRIANGLES.Length];
            float height = 0f;
            for (int i = 0; i < lods.Length; i++)
            {
                string lodName = $"{TREE_NAME}_LOD{i}";
                Mesh mesh = MeshReductionUtility.LoadOrCreateEmptyMesh($"{MESH_FOLDER}/{lodName}.asset");
                FillLodMesh(mesh, source, i);
                height = Mathf.Max(height, mesh.bounds.max.y);
                GameObject lodObject = new GameObject(lodName) { layer = tree.layer };
                lodObject.transform.SetParent(tree.transform, false);
                lodObject.AddComponent<MeshFilter>().sharedMesh = mesh;
                MeshRenderer renderer = lodObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = originalRenderer.shadowCastingMode;
                renderer.receiveShadows = originalRenderer.receiveShadows;
                lods[i] = new LOD(SCREEN_HEIGHTS[i], new Renderer[] { renderer });
            }

            LODGroup lodGroup = tree.AddComponent<LODGroup>();
            lodGroup.SetLODs(lods);
            lodGroup.RecalculateBounds();

            CapsuleCollider capsule = tree.AddComponent<CapsuleCollider>();
            capsule.radius = COLLIDER_RADIUS;
            capsule.height = height;
            capsule.center = new Vector3(0f, height * 0.5f, 0f);

            return PrefabUtility.SaveAsPrefabAsset(tree, PREFAB_PATH);
        }
        finally
        {
            Object.DestroyImmediate(tree);
        }
    }

    private static void FillLodMesh(Mesh mesh, TreeSource source, int lod)
    {
        Vector3[] sourceVertices = source.mesh.vertices;
        Vector3[] sourceNormals = source.mesh.normals;
        Vector2[] sourceUvs = source.mesh.uv;
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> bark = new List<int>();
        List<int> leaves = new List<int>();

        Dictionary<int, int> remap = new Dictionary<int, int>();
        foreach (int index in ReduceBark(source, BARK_TRIANGLES[lod]))
        {
            if (!remap.TryGetValue(index, out int mapped))
            {
                mapped = vertices.Count;
                remap.Add(index, mapped);
                vertices.Add(sourceVertices[index] - source.pivot);
                normals.Add(sourceNormals[index]);
                uvs.Add(sourceUvs[index]);
            }

            bark.Add(mapped);
        }

        float ratio = LEAF_RATIOS[lod];
        float leafScale = Mathf.Min(MAX_LEAF_SCALE, Mathf.Sqrt(1f / ratio));
        float accumulated = 0f;
        foreach (List<int> card in SplitPieces(sourceVertices, source.leafIndices, false))
        {
            // Rai deu: cu du 1 don vi thi giu 1 la -> ket qua co dinh moi lan chay
            accumulated += ratio;
            if (accumulated < 1f)
            {
                continue;
            }

            accumulated -= 1f;
            Vector3 center = GetBounds(sourceVertices, card).center;
            remap.Clear();
            foreach (int index in card)
            {
                if (!remap.TryGetValue(index, out int mapped))
                {
                    mapped = vertices.Count;
                    remap.Add(index, mapped);
                    vertices.Add(center + (sourceVertices[index] - center) * leafScale - source.pivot);
                    normals.Add(sourceNormals[index]);
                    uvs.Add(sourceUvs[index]);
                }

                leaves.Add(mapped);
            }
        }

        mesh.indexFormat = vertices.Count > ushort.MaxValue ? IndexFormat.UInt32 : IndexFormat.UInt16;
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetUVs(0, uvs);
        mesh.subMeshCount = 2;
        mesh.SetTriangles(bark, BARK_SUBMESH);
        mesh.SetTriangles(leaves, LEAF_SUBMESH);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        mesh.Optimize();
        MeshReductionUtility.SaveMesh(mesh);
    }

    // Giam than rieng, canh rieng: giam chung 1 lan thi bo sinh LOD bo mat ca than cay o muc thap nhat
    private static List<int> ReduceBark(TreeSource source, int targetTriangles)
    {
        Vector3[] vertices = source.mesh.vertices;
        List<int> trunk = new List<int>();
        List<int> branches = new List<int>();
        foreach (List<int> piece in SplitPieces(vertices, source.barkIndices, true))
        {
            bool isTrunk = GetBounds(vertices, piece).size.y >= TRUNK_MIN_HEIGHT;
            (isTrunk ? trunk : branches).AddRange(piece);
        }

        int trunkTarget = Mathf.Min(trunk.Count / INDICES_PER_TRIANGLE, targetTriangles / 2);
        List<int> kept = new List<int>(MeshReductionUtility.Reduce(source.mesh, trunk.ToArray(), trunkTarget));
        kept.AddRange(MeshReductionUtility.Reduce(source.mesh, branches.ToArray(), targetTriangles - trunkTarget));
        return kept;
    }

    // Tach thanh cac manh roi nhau. isWelded: coi 2 dinh trung vi tri la 1 (duong noi UV khong tach manh)
    private static List<List<int>> SplitPieces(Vector3[] vertices, int[] indices, bool isWelded)
    {
        int[] parents = new int[vertices.Length];
        for (int i = 0; i < parents.Length; i++)
        {
            parents[i] = i;
        }

        if (isWelded)
        {
            Dictionary<Vector3Int, int> firstAtPosition = new Dictionary<Vector3Int, int>();
            foreach (int index in indices)
            {
                Vector3Int key = Vector3Int.RoundToInt(vertices[index] * WELD_PRECISION);
                if (firstAtPosition.TryGetValue(key, out int first))
                {
                    parents[FindRoot(parents, index)] = FindRoot(parents, first);
                }
                else
                {
                    firstAtPosition.Add(key, index);
                }
            }
        }

        for (int i = 0; i < indices.Length; i += INDICES_PER_TRIANGLE)
        {
            int root = FindRoot(parents, indices[i]);
            parents[FindRoot(parents, indices[i + 1])] = root;
            parents[FindRoot(parents, indices[i + 2])] = root;
        }

        Dictionary<int, List<int>> pieces = new Dictionary<int, List<int>>();
        List<List<int>> ordered = new List<List<int>>();
        for (int i = 0; i < indices.Length; i += INDICES_PER_TRIANGLE)
        {
            int root = FindRoot(parents, indices[i]);
            if (!pieces.TryGetValue(root, out List<int> piece))
            {
                piece = new List<int>();
                pieces.Add(root, piece);
                ordered.Add(piece);
            }

            piece.Add(indices[i]);
            piece.Add(indices[i + 1]);
            piece.Add(indices[i + 2]);
        }

        return ordered;
    }

    private static int FindRoot(int[] parents, int index)
    {
        while (parents[index] != index)
        {
            parents[index] = parents[parents[index]];
            index = parents[index];
        }

        return index;
    }

    private static Bounds GetBounds(Vector3[] vertices, List<int> indices)
    {
        Bounds bounds = new Bounds(vertices[indices[0]], Vector3.zero);
        foreach (int index in indices)
        {
            bounds.Encapsulate(vertices[index]);
        }

        return bounds;
    }
}
