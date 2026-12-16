using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

// Dung den dem: cot den quanh san + loi cay (den that co do bong o cac cot gan nguoi choi), den roi bien cong.
// Tat ca nam duoi object goc NightLights, dieu khien boi NightLightController. Chay lai = dung lai tu dau
public static class NightLightBuilder
{
    private const string ROOT_NAME = "NightLights";
    private const string GLOW_NAME = "Glow";
    private const string POOL_NAME = "Pool";
    // Ban truoc co den trong nha kho: luoi cu khong con ai dung thi xoa
    private const string OLD_INDOOR_MESH_PREFIX = "Warehouse_";
    private const string MESH_FOLDER = "Assets/_Project/Models/Environment/NightLights";
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/Environment/Night";
    private const string LAMP_PREFAB_PATH = "Assets/_Project/Prefabs/Environment/ENV_StreetLamp.prefab";
    private const string GLOW_SHADER = "Test3D/Environment/Night Glow";
    private const string SIGN_SHADER = "Test3D/Environment/Night Sign";
    private const string METAL_SHADER = "Universal Render Pipeline/Simple Lit";
    private const string GLTF_TEXTURE = "baseColorTexture";

    // Cot den: cao 5.5 m, bong nho ra 1.2 m theo huong truc z cua cot
    private const float LAMP_HEIGHT = 5.5f;
    private const float LAMP_REACH = 1.2f;
    private const float POOL_RADIUS = 7.5f;
    // Nang vung sang khoi mat dat de khong bi nhap nhay
    private const float SURFACE_GAP = 0.04f;
    // Cac cot cach nhau hon 30 m -> 2 den that la du, moi den co bong ton them 1 lan ve canh
    private const int REAL_LIGHT_COUNT = 2;
    private const float REAL_LIGHT_INTENSITY = 45f;
    private const float REAL_LIGHT_RANGE = 18f;
    // Goc rong de than cay cach cot 4 m van nam trong vung sang va do bong ro
    private const float REAL_LIGHT_ANGLE = 140f;
    private const float REAL_LIGHT_INNER_ANGLE = 105f;
    private const float SHADOW_STRENGTH = 0.9f;
    private const float SHADOW_NEAR_PLANE = 0.3f;
    // Bias mac dinh cua URP (1 / 1) an mat bong cua vat manh nhu cot den, rao sat
    private const float SHADOW_DEPTH_BIAS = 0.4f;
    private const float SHADOW_NORMAL_BIAS = 0.15f;

    // Bong trang nhat hon muc nay thi chim vao nen soi khi nhin bang mat nguoi choi
    private const float MIN_MOON_SHADOW = 0.8f;
    private const string MOON_SHADOW_PROPERTY = "night.shadowStrength";

    private static readonly Color WARM = new Color(1f, 0.72f, 0.38f);
    private static readonly Color METAL_COLOR = new Color(0.16f, 0.18f, 0.2f);

    // x, z, goc quay. Cach be teleport >= 2 m va duong xe >= 5 m
    private static readonly Vector3[] LAMP_SPOTS =
    {
        // Giua: canh khau phao (bong phao do dai tren dat) va canh cong
        new Vector3(22.3f, -3.8f, 53f), new Vector3(41.2f, -44f, -45f),
        // Loi cay ben trai, ben phai: moi cot cach 1 goc cay khoang 4 m de than cay do bong
        new Vector3(-44f, -4.4f, 180f), new Vector3(-9.3f, -4.4f, 180f),
        new Vector3(71.3f, -4.4f, 180f), new Vector3(105.9f, -4.4f, 180f),
    };

    private static readonly string[] SIGN_NAMES = { "Cube.032", "Plane.010" };

    public static string Build(Scene scene)
    {
        MapSurfaceProbe probe = new MapSurfaceProbe(scene);
        if (!probe.IsValid)
        {
            return "skipped, map 'BG' not found.";
        }

        Directory.CreateDirectory(MESH_FOLDER);
        Material glowMaterial = EnvironmentAssetUtility.LoadOrCreateMaterial($"{MATERIAL_FOLDER}/M_NightGlow.mat", GLOW_SHADER);
        GameObject lampPrefab = BuildLampPrefab(glowMaterial);
        Transform root = EnvironmentAssetUtility.RecreateRoot(scene, ROOT_NAME);
        DeleteOldIndoorMeshes();

        List<Renderer> glowRenderers = new List<Renderer>();
        List<Transform> lampPoints = new List<Transform>();
        List<Renderer> lampPools = new List<Renderer>();
        for (int i = 0; i < LAMP_SPOTS.Length; i++)
        {
            GameObject lamp = (GameObject)PrefabUtility.InstantiatePrefab(lampPrefab, root);
            lamp.name = $"StreetLamp_{i + 1:00}";
            lamp.transform.SetPositionAndRotation(probe.PlaceOnGround(LAMP_SPOTS[i].x, LAMP_SPOTS[i].y), Quaternion.Euler(0f, LAMP_SPOTS[i].z, 0f));
            MeshRenderer glow = lamp.transform.Find(GLOW_NAME).GetComponent<MeshRenderer>();
            glowRenderers.Add(glow);
            lampPoints.Add(glow.transform);
            lampPools.Add(lamp.transform.Find(POOL_NAME).GetComponent<MeshRenderer>());
        }

        foreach (string signName in SIGN_NAMES)
        {
            MeshRenderer sign = BuildSign(root, SceneObjectFinder.Find(scene, signName));
            if (sign != null)
            {
                glowRenderers.Add(sign);
            }
        }

        List<Light> realLights = BuildRealLights(root, lampPoints);
        SerializedObject controller = new SerializedObject(root.gameObject.AddComponent<NightLightController>());
        EnvironmentAssetUtility.AssignArray(controller, "glowRenderers", glowRenderers);
        EnvironmentAssetUtility.AssignArray(controller, "lampPoints", lampPoints);
        EnvironmentAssetUtility.AssignArray(controller, "lampPools", lampPools);
        EnvironmentAssetUtility.AssignArray(controller, "realLights", realLights);
        controller.ApplyModifiedPropertiesWithoutUndo();
        return $"{lampPoints.Count} street lamps, {realLights.Count} real lights with shadows that follow the player.";
    }

    // Chi nang len, khong ha: giu nguyen neu nguoi dung da chinh dam hon trong Inspector
    public static string StrengthenMoonShadow(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            TimeOfDayController controller = root.GetComponentInChildren<TimeOfDayController>(true);
            if (controller == null)
            {
                continue;
            }

            SerializedObject serialized = new SerializedObject(controller);
            SerializedProperty strength = serialized.FindProperty(MOON_SHADOW_PROPERTY);
            strength.floatValue = Mathf.Max(strength.floatValue, MIN_MOON_SHADOW);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return $"strength {strength.floatValue:0.##}.";
        }

        return "skipped, TimeOfDayController not found.";
    }

    private static GameObject BuildLampPrefab(Material glowMaterial)
    {
        Material metal = EnvironmentAssetUtility.LoadOrCreateMaterial($"{MATERIAL_FOLDER}/M_LampPost.mat", METAL_SHADER);
        metal.SetColor("_BaseColor", METAL_COLOR);
        EditorUtility.SetDirty(metal);

        Vector3 bulb = new Vector3(0f, LAMP_HEIGHT, LAMP_REACH);
        ProceduralMeshBuilder post = new ProceduralMeshBuilder();
        post.AddCylinder(Vector3.zero, new Vector3(0f, 0.35f, 0f), 0.16f, 0.14f, 8);
        post.AddCylinder(new Vector3(0f, 0.35f, 0f), new Vector3(0f, LAMP_HEIGHT - 0.1f, 0f), 0.08f, 0.05f, 8);
        post.AddCylinder(new Vector3(0f, LAMP_HEIGHT - 0.15f, 0f), new Vector3(0f, LAMP_HEIGHT + 0.12f, LAMP_REACH - 0.25f), 0.045f, 0.035f, 6);
        post.AddBox(bulb + new Vector3(0f, 0.09f, 0f), new Vector3(0.24f, 0.1f, 0.6f), Quaternion.Euler(-6f, 0f, 0f));
        Mesh postMesh = MeshReductionUtility.LoadOrCreateEmptyMesh($"{MESH_FOLDER}/StreetLamp_Post.asset");
        post.FillSolid(postMesh);
        MeshReductionUtility.SaveMesh(postMesh);

        // Goc cua luoi sang = bong den: shader va NightLightController cung lay vi tri nay de tinh pha
        ProceduralMeshBuilder glow = new ProceduralMeshBuilder();
        glow.AddFlatGlow(new Vector3(0f, 0.02f, 0f), new Vector3(0.09f, 0f, 0f), new Vector3(0f, 0f, 0.25f), Color.white);
        glow.AddHalo(Vector3.zero, 0.32f, 3f, Color.white * 0.9f);
        glow.AddHalo(Vector3.zero, 1.5f, 5f, Color.white * 0.28f);
        Mesh glowMesh = MeshReductionUtility.LoadOrCreateEmptyMesh($"{MESH_FOLDER}/StreetLamp_Glow.asset");
        glow.FillGlow(glowMesh, 1.5f);
        MeshReductionUtility.SaveMesh(glowMesh);

        // Tach rieng de tat duoc o cot dang co den that. Cung x, z voi bong den -> cung pha sang
        ProceduralMeshBuilder pool = new ProceduralMeshBuilder();
        pool.AddGlow(Vector3.zero, Vector3.right * POOL_RADIUS, Vector3.forward * POOL_RADIUS, 2.5f, Color.white * 0.3f);
        Mesh poolMesh = MeshReductionUtility.LoadOrCreateEmptyMesh($"{MESH_FOLDER}/StreetLamp_Pool.asset");
        pool.FillGlow(poolMesh, 0f);
        MeshReductionUtility.SaveMesh(poolMesh);

        GameObject lamp = new GameObject(Path.GetFileNameWithoutExtension(LAMP_PREFAB_PATH));
        try
        {
            CreateMeshObject(lamp.transform, "Post", postMesh, metal, true);
            CreateMeshObject(lamp.transform, GLOW_NAME, glowMesh, glowMaterial, false).transform.localPosition = bulb;
            CreateMeshObject(lamp.transform, POOL_NAME, poolMesh, glowMaterial, false).transform.localPosition = new Vector3(0f, SURFACE_GAP, LAMP_REACH);
            CapsuleCollider capsule = lamp.AddComponent<CapsuleCollider>();
            capsule.radius = 0.12f;
            capsule.height = LAMP_HEIGHT;
            capsule.center = new Vector3(0f, LAMP_HEIGHT * 0.5f, 0f);
            return PrefabUtility.SaveAsPrefabAsset(lamp, LAMP_PREFAB_PATH);
        }
        finally
        {
            Object.DestroyImmediate(lamp);
        }
    }

    // Ve de 1 lop sang len bien: dung chung luoi voi bien goc, material goc khong doi
    private static MeshRenderer BuildSign(Transform root, Transform sign)
    {
        if (sign == null)
        {
            return null;
        }

        Material[] sources = sign.GetComponent<MeshRenderer>().sharedMaterials;
        Material[] materials = new Material[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            materials[i] = EnvironmentAssetUtility.LoadOrCreateMaterial($"{MATERIAL_FOLDER}/M_NightSign_{sources[i].name}.mat", SIGN_SHADER);
            materials[i].SetTexture("_BaseMap", sources[i].GetTexture(GLTF_TEXTURE));
            EditorUtility.SetDirty(materials[i]);
        }

        GameObject overlay = CreateMeshObject(root, $"NightSign_{sign.name}", sign.GetComponent<MeshFilter>().sharedMesh, materials[0], false);
        overlay.transform.SetPositionAndRotation(sign.position, sign.rotation);
        overlay.transform.localScale = sign.lossyScale;
        MeshRenderer renderer = overlay.GetComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        return renderer;
    }

    private static List<Light> BuildRealLights(Transform root, List<Transform> lampPoints)
    {
        List<Light> lights = new List<Light>();
        for (int i = 0; i < REAL_LIGHT_COUNT; i++)
        {
            GameObject lightObject = new GameObject($"RealLight_{i + 1}");
            lightObject.transform.SetParent(root, false);
            lightObject.transform.SetPositionAndRotation(lampPoints[i].position, Quaternion.LookRotation(Vector3.down, Vector3.forward));
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = WARM;
            light.intensity = REAL_LIGHT_INTENSITY;
            light.range = REAL_LIGHT_RANGE;
            light.spotAngle = REAL_LIGHT_ANGLE;
            light.innerSpotAngle = REAL_LIGHT_INNER_ANGLE;
            light.shadows = LightShadows.Hard;
            light.shadowStrength = SHADOW_STRENGTH;
            // Bo qua hop den ngay tren bong, neu khong no che het anh sang cua chinh minh
            light.shadowNearPlane = SHADOW_NEAR_PLANE;
            light.GetUniversalAdditionalLightData().usePipelineSettings = false;
            light.shadowBias = SHADOW_DEPTH_BIAS;
            light.shadowNormalBias = SHADOW_NORMAL_BIAS;
            light.lightmapBakeType = LightmapBakeType.Realtime;
            // NightLightController bat khi troi toi
            light.enabled = false;
            lights.Add(light);
        }

        return lights;
    }

    private static void DeleteOldIndoorMeshes()
    {
        foreach (string guid in AssetDatabase.FindAssets($"{OLD_INDOOR_MESH_PREFIX} t:Mesh", new[] { MESH_FOLDER }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileName(path).StartsWith(OLD_INDOOR_MESH_PREFIX))
            {
                AssetDatabase.DeleteAsset(path);
            }
        }
    }

    private static GameObject CreateMeshObject(Transform parent, string objectName, Mesh mesh, Material material, bool isSolid)
    {
        GameObject meshObject = new GameObject(objectName);
        meshObject.transform.SetParent(parent, false);
        meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = meshObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = isSolid ? ShadowCastingMode.On : ShadowCastingMode.Off;
        renderer.receiveShadows = isSolid;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return meshObject;
    }
}
