using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Cot co giua san + cac he hat theo gio (WindParticleBuilder), duoi object goc WindDetails.
// Cay dung dua: xem PineTreeWindMaterials. Chay lai = dung lai tu dau
public static class WindDetailBuilder
{
    private const string ROOT_NAME = "WindDetails";
    private const string MESH_FOLDER = "Assets/_Project/Models/Environment/Wind";
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/Environment/Wind";
    private const string FLAG_TEXTURE_PATH = "Assets/_Project/Textures/Environment/Wind/T_Flag.png";
    private const string FLAG_SHADER = "Test3D/Environment/Wind Flag";
    private const string METAL_SHADER = "Universal Render Pipeline/Simple Lit";

    private const float FLAG_X = 32.6f;
    private const float FLAG_Z = -12f;
    private const float POLE_HEIGHT = 10f;
    // Than cot that (4.5 - 7 cm) nho hon 1-2 o shadow map -> bong dut doan, chim vao nen soi.
    // Cho 1 ong vo hinh day hon do bong thay
    private const float POLE_SHADOW_RADIUS = 0.12f;
    private const int POLE_SHADOW_SIDES = 8;
    private const string PROPERTY_RECEIVE_SHADOWS = "_ReceiveShadows";
    private const string KEYWORD_RECEIVE_SHADOWS_OFF = "_RECEIVE_SHADOWS_OFF";
    private const float FLAG_LENGTH = 3f;
    private const float FLAG_HEIGHT = 2f;
    private const int FLAG_COLUMNS = 24;
    private const int FLAG_ROWS = 10;
    private const int FLAG_TEXTURE_SIZE = 512;

    // Ngoi sao: ban kinh = 1/5 chieu dai co, khop co Viet Nam
    private const float STAR_RADIUS = 0.2f;
    private const float STAR_INNER_RATIO = 0.382f;
    private const int STAR_POINTS = 5;
    // Lay 4x4 mau moi pixel cho canh sao min
    private const int STAR_SAMPLES = 4;

    private static readonly Color FLAG_RED = new Color32(218, 37, 29, 255);
    private static readonly Color FLAG_YELLOW = new Color32(255, 255, 0, 255);
    private static readonly Color POLE_COLOR = new Color(0.72f, 0.74f, 0.76f);
    private static readonly Color BASE_COLOR = new Color(0.62f, 0.6f, 0.56f);
    // Khop WIND_DIRECTION trong WindCommon.hlsl
    private static readonly Vector3 WIND = new Vector3(0.94f, 0f, 0.34f);

    public static string Build(Scene scene)
    {
        MapSurfaceProbe probe = new MapSurfaceProbe(scene);
        if (!probe.IsValid)
        {
            return "skipped, map 'BG' not found.";
        }

        Directory.CreateDirectory(MESH_FOLDER);
        Transform root = EnvironmentAssetUtility.RecreateRoot(scene, ROOT_NAME);
        BuildFlag(root, probe.PlaceOnGround(FLAG_X, FLAG_Z));
        WindParticleBuilder.Build(root, probe);
        return "flag, falling leaves, ground leaves and dust.";
    }

    private static void BuildFlag(Transform root, Vector3 position)
    {
        Material pole = CreateSolidMaterial("M_FlagPole", POLE_COLOR);
        // Than cot nam ben trong ong do bong -> neu nhan bong se tu toi den
        pole.SetFloat(PROPERTY_RECEIVE_SHADOWS, 0f);
        pole.EnableKeyword(KEYWORD_RECEIVE_SHADOWS_OFF);
        Material concrete = CreateSolidMaterial("M_FlagBase", BASE_COLOR);
        Material cloth = EnvironmentAssetUtility.LoadOrCreateMaterial($"{MATERIAL_FOLDER}/M_Flag.mat", FLAG_SHADER);
        cloth.SetTexture("_BaseMap", EnvironmentAssetUtility.LoadOrCreateTexture(FLAG_TEXTURE_PATH, FLAG_TEXTURE_SIZE, FLAG_TEXTURE_SIZE, false, PaintFlag));
        cloth.SetFloat("_FlagLength", FLAG_LENGTH);
        EditorUtility.SetDirty(cloth);

        ProceduralMeshBuilder baseBuilder = new ProceduralMeshBuilder();
        baseBuilder.AddBox(new Vector3(0f, 0.1f, 0f), new Vector3(2.2f, 0.24f, 2.2f), Quaternion.identity);
        baseBuilder.AddBox(new Vector3(0f, 0.32f, 0f), new Vector3(1.5f, 0.2f, 1.5f), Quaternion.identity);
        baseBuilder.AddBox(new Vector3(0f, 0.52f, 0f), new Vector3(0.8f, 0.2f, 0.8f), Quaternion.identity);
        ProceduralMeshBuilder poleBuilder = new ProceduralMeshBuilder();
        poleBuilder.AddCylinder(new Vector3(0f, 0.6f, 0f), new Vector3(0f, POLE_HEIGHT, 0f), 0.07f, 0.045f, 10);
        poleBuilder.AddCylinder(new Vector3(0f, POLE_HEIGHT, 0f), new Vector3(0f, POLE_HEIGHT + 0.12f, 0f), 0.09f, 0.05f, 10);

        ProceduralMeshBuilder shadowBuilder = new ProceduralMeshBuilder();
        shadowBuilder.AddCylinder(new Vector3(0f, 0.6f, 0f), new Vector3(0f, POLE_HEIGHT, 0f), POLE_SHADOW_RADIUS, POLE_SHADOW_RADIUS, POLE_SHADOW_SIDES);

        GameObject flagPole = new GameObject("FlagPole");
        flagPole.transform.SetParent(root, false);
        flagPole.transform.position = position;
        CreateMeshObject(flagPole.transform, "Base", SaveSolid(baseBuilder, "FlagPole_Base"), concrete);
        CreateMeshObject(flagPole.transform, "Pole", SaveSolid(poleBuilder, "FlagPole_Pole"), pole).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        CreateMeshObject(flagPole.transform, "PoleShadow", SaveSolid(shadowBuilder, "FlagPole_Shadow"), pole).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.ShadowsOnly;

        GameObject flag = CreateMeshObject(flagPole.transform, "Flag", BuildClothMesh(), cloth);
        // Truc x cua luoi = huong gio (dau co bay theo gio)
        flag.transform.SetPositionAndRotation(
            position + Vector3.up * (POLE_HEIGHT - 0.15f),
            Quaternion.LookRotation(Vector3.Cross(WIND, Vector3.up), Vector3.up));

        CapsuleCollider capsule = flagPole.AddComponent<CapsuleCollider>();
        capsule.radius = 0.1f;
        capsule.height = POLE_HEIGHT;
        capsule.center = new Vector3(0f, POLE_HEIGHT * 0.5f, 0f);
        BoxCollider box = flagPole.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, 0.1f, 0f);
        box.size = new Vector3(2.2f, 0.24f, 2.2f);
    }

    private static Material CreateSolidMaterial(string materialName, Color color)
    {
        Material material = EnvironmentAssetUtility.LoadOrCreateMaterial($"{MATERIAL_FOLDER}/{materialName}.mat", METAL_SHADER);
        material.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Mesh SaveSolid(ProceduralMeshBuilder builder, string meshName)
    {
        Mesh mesh = MeshReductionUtility.LoadOrCreateEmptyMesh($"{MESH_FOLDER}/{meshName}.asset");
        builder.FillSolid(mesh);
        MeshReductionUtility.SaveMesh(mesh);
        return mesh;
    }

    private static Mesh BuildClothMesh()
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> triangles = new List<int>();
        for (int row = 0; row <= FLAG_ROWS; row++)
        {
            for (int column = 0; column <= FLAG_COLUMNS; column++)
            {
                float u = (float)column / FLAG_COLUMNS;
                float v = (float)row / FLAG_ROWS;
                vertices.Add(new Vector3(u * FLAG_LENGTH, (v - 1f) * FLAG_HEIGHT, 0f));
                uvs.Add(new Vector2(u, v));
                if (row == FLAG_ROWS || column == FLAG_COLUMNS)
                {
                    continue;
                }

                int corner = row * (FLAG_COLUMNS + 1) + column;
                int above = corner + FLAG_COLUMNS + 1;
                triangles.AddRange(new[] { corner, above, corner + 1, corner + 1, above, above + 1 });
            }
        }

        Mesh mesh = MeshReductionUtility.LoadOrCreateEmptyMesh($"{MESH_FOLDER}/Flag_Cloth.asset");
        mesh.SetVertices(vertices);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        // Song va do ru chi co trong shader -> noi rong khung bao de co khong bi an mat o ria man hinh
        mesh.bounds = new Bounds(
            new Vector3(FLAG_LENGTH * 0.5f, -FLAG_HEIGHT * 0.5f - 0.2f, 0f),
            new Vector3(FLAG_LENGTH, FLAG_HEIGHT + 1f, 1.2f));
        MeshReductionUtility.SaveMesh(mesh);
        return mesh;
    }

    private static Color PaintFlag(float u, float v)
    {
        int inside = 0;
        for (int i = 0; i < STAR_SAMPLES * STAR_SAMPLES; i++)
        {
            float du = ((i % STAR_SAMPLES + 0.5f) / STAR_SAMPLES - 0.5f) / FLAG_TEXTURE_SIZE;
            float dv = ((i / STAR_SAMPLES + 0.5f) / STAR_SAMPLES - 0.5f) / FLAG_TEXTURE_SIZE;
            if (IsInsideStar(u + du - 0.5f, (v + dv - 0.5f) * FLAG_HEIGHT / FLAG_LENGTH))
            {
                inside++;
            }
        }

        return Color.Lerp(FLAG_RED, FLAG_YELLOW, (float)inside / (STAR_SAMPLES * STAR_SAMPLES));
    }

    // Gap ngoi sao ve 1 nua canh (goc 0 = dinh nhon) roi xet diem nam phia trong duong noi dinh nhon - goc lom
    private static bool IsInsideStar(float x, float y)
    {
        float sector = Mathf.PI * 2f / STAR_POINTS;
        float angle = Mathf.Abs(Mathf.Repeat(Mathf.Atan2(x, y) + sector * 0.5f, sector) - sector * 0.5f);
        Vector2 point = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * Mathf.Sqrt(x * x + y * y);
        Vector2 tip = new Vector2(STAR_RADIUS, 0f);
        Vector2 notch = new Vector2(Mathf.Cos(sector * 0.5f), Mathf.Sin(sector * 0.5f)) * (STAR_RADIUS * STAR_INNER_RATIO);
        Vector2 edge = notch - tip;
        Vector2 toPoint = point - tip;
        return edge.x * toPoint.y - edge.y * toPoint.x >= 0f;
    }

    private static GameObject CreateMeshObject(Transform parent, string objectName, Mesh mesh, Material material)
    {
        GameObject meshObject = new GameObject(objectName);
        meshObject.transform.SetParent(parent, false);
        meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = meshObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return meshObject;
    }
}
