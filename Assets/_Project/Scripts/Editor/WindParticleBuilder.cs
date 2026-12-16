using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// He hat theo gio: la roi tu hang cay (co dinh), la luot tren dat + bui lo lung (di theo nguoi choi).
// So hat it va khong do bong de nhe cho Quest
public static class WindParticleBuilder
{
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/Environment/Wind";
    private const string TEXTURE_FOLDER = "Assets/_Project/Textures/Environment/Wind";
    private const string PARTICLE_SHADER = "Universal Render Pipeline/Particles/Simple Lit";
    private const string QUAD_MESH = "Quad.fbx";
    private const int LEAF_TEXTURE_SIZE = 64;
    private const int DUST_TEXTURE_SIZE = 32;
    private const float LEAF_HALF_WIDTH = 0.26f;
    private const float LEAF_VEIN_HALF_WIDTH = 0.02f;
    private const float FULL_TURN = Mathf.PI * 2f;

    // Tam tung hang cay, be ngang moi hang (xem PineTrees trong scene)
    private static readonly Vector2[] TREE_ROWS = { new Vector2(-40f, -6.4f), new Vector2(102f, -6.4f) };
    private const float TREE_ROW_LENGTH = 74f;
    private const float TREE_CROWN_HEIGHT = 8f;

    public static void Build(Transform root, MapSurfaceProbe probe)
    {
        Material leafMaterial = CreateLeafMaterial();
        Material dustMaterial = CreateDustMaterial();
        for (int i = 0; i < TREE_ROWS.Length; i++)
        {
            Vector3 position = probe.PlaceOnGround(TREE_ROWS[i].x, TREE_ROWS[i].y) + Vector3.up * TREE_CROWN_HEIGHT;
            CreateFallingLeaves(root, $"FallingLeaves_{i + 1}", position, leafMaterial);
        }

        GameObject follower = new GameObject("AroundPlayer");
        follower.transform.SetParent(root, false);
        List<ParticleSystem> systems = new List<ParticleSystem>
        {
            CreateGroundLeaves(follower.transform, leafMaterial),
            CreateDust(follower.transform, dustMaterial),
        };
        SerializedObject serialized = new SerializedObject(follower.AddComponent<PlayerParticleFollower>());
        EnvironmentAssetUtility.AssignArray(serialized, "systems", systems);
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static Material CreateLeafMaterial()
    {
        Material material = EnvironmentAssetUtility.LoadOrCreateMaterial($"{MATERIAL_FOLDER}/M_LeafParticle.mat", PARTICLE_SHADER);
        material.SetTexture("_BaseMap", EnvironmentAssetUtility.LoadOrCreateTexture($"{TEXTURE_FOLDER}/T_Leaf.png", LEAF_TEXTURE_SIZE, LEAF_TEXTURE_SIZE, true, PaintLeaf));
        material.SetFloat("_AlphaClip", 1f);
        material.SetFloat("_Cutoff", 0.5f);
        material.SetFloat("_Cull", (float)CullMode.Off);
        material.EnableKeyword("_ALPHATEST_ON");
        material.SetOverrideTag("RenderType", "TransparentCutout");
        material.renderQueue = (int)RenderQueue.AlphaTest;
        EditorUtility.SetDirty(material);
        return material;
    }

    // Hinh la nhon 2 dau, gan giua dam hon
    private static Color PaintLeaf(float u, float v)
    {
        float halfWidth = LEAF_HALF_WIDTH * Mathf.Pow(Mathf.Sin(Mathf.PI * v), 0.8f);
        float side = Mathf.Abs(u - 0.5f);
        float shade = side < LEAF_VEIN_HALF_WIDTH ? 0.72f : Mathf.Lerp(1f, 0.85f, side / LEAF_HALF_WIDTH);
        return new Color(shade, shade, shade, side < halfWidth ? 1f : 0f);
    }

    private static Material CreateDustMaterial()
    {
        Material material = EnvironmentAssetUtility.LoadOrCreateMaterial($"{MATERIAL_FOLDER}/M_DustParticle.mat", PARTICLE_SHADER);
        material.SetTexture("_BaseMap", EnvironmentAssetUtility.LoadOrCreateTexture($"{TEXTURE_FOLDER}/T_Dust.png", DUST_TEXTURE_SIZE, DUST_TEXTURE_SIZE, true, PaintDust));
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 0f);
        material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.SetOverrideTag("RenderType", "Transparent");
        material.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Color PaintDust(float u, float v)
    {
        float distance = new Vector2(u - 0.5f, v - 0.5f).magnitude * 2f;
        return new Color(1f, 1f, 1f, Mathf.Pow(Mathf.Clamp01(1f - distance), 1.5f));
    }

    private static void CreateFallingLeaves(Transform root, string objectName, Vector3 position, Material material)
    {
        ParticleSystem system = CreateSystem(root, objectName, 110, 11f, 9f);
        system.transform.position = position;
        SetLeafLook(system, material, 0.12f, 0.2f);
        SetBox(system, new Vector3(TREE_ROW_LENGTH, 7f, 3f));
        SetVelocity(system, new Vector3(0.3f, -1.1f, 0f), new Vector3(0.9f, -0.7f, 0.4f));
        AddNoise(system, 0.5f, 0.35f);
    }

    private static ParticleSystem CreateGroundLeaves(Transform parent, Material material)
    {
        ParticleSystem system = CreateSystem(parent, "GroundLeaves", 30, 7f, 4f);
        system.transform.localPosition = Vector3.up * 0.12f;
        SetLeafLook(system, material, 0.1f, 0.16f);
        SetBox(system, new Vector3(16f, 0.12f, 16f));
        SetVelocity(system, new Vector3(0.5f, 0f, 0.1f), new Vector3(1.4f, 0f, 0.6f));
        return system;
    }

    private static ParticleSystem CreateDust(Transform parent, Material material)
    {
        ParticleSystem system = CreateSystem(parent, "Dust", 50, 9f, 5f);
        system.transform.localPosition = Vector3.up * 1.5f;
        ParticleSystem.MainModule main = system.main;
        main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.022f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.85f, 0.35f), new Color(1f, 0.97f, 0.9f, 0.7f));
        SetBox(system, new Vector3(9f, 3f, 9f));
        SetVelocity(system, new Vector3(0.05f, -0.04f, 0f), new Vector3(0.25f, 0.05f, 0.1f));
        AddNoise(system, 0.12f, 0.4f);
        AddFade(system);
        system.GetComponent<ParticleSystemRenderer>().sharedMaterial = material;
        return system;
    }

    private static ParticleSystem CreateSystem(Transform parent, string objectName, int maxParticles, float lifetime, float rate)
    {
        GameObject systemObject = new GameObject(objectName);
        systemObject.transform.SetParent(parent, false);
        ParticleSystem system = systemObject.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = lifetime;
        main.startSpeed = 0f;
        main.maxParticles = maxParticles;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        // Ra ngoai tam nhin thi ngung tinh
        main.cullingMode = ParticleSystemCullingMode.PauseAndCatchup;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = rate;

        ParticleSystemRenderer renderer = systemObject.GetComponent<ParticleSystemRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return system;
    }

    private static void SetBox(ParticleSystem system, Vector3 size)
    {
        ParticleSystem.ShapeModule shape = system.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = size;
    }

    private static void SetVelocity(ParticleSystem system, Vector3 min, Vector3 max)
    {
        ParticleSystem.VelocityOverLifetimeModule velocity = system.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(min.x, max.x);
        velocity.y = new ParticleSystem.MinMaxCurve(min.y, max.y);
        velocity.z = new ParticleSystem.MinMaxCurve(min.z, max.z);
    }

    private static void SetLeafLook(ParticleSystem system, Material material, float minSize, float maxSize)
    {
        ParticleSystem.MainModule main = system.main;
        main.startSize = new ParticleSystem.MinMaxCurve(minSize, maxSize);
        main.startRotation3D = true;
        main.startRotationX = new ParticleSystem.MinMaxCurve(0f, FULL_TURN);
        main.startRotationY = new ParticleSystem.MinMaxCurve(0f, FULL_TURN);
        main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, FULL_TURN);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.36f, 0.45f, 0.14f), new Color(0.62f, 0.42f, 0.14f));

        ParticleSystem.RotationOverLifetimeModule rotation = system.rotationOverLifetime;
        rotation.enabled = true;
        rotation.separateAxes = true;
        rotation.x = new ParticleSystem.MinMaxCurve(-2.5f, 2.5f);
        rotation.y = new ParticleSystem.MinMaxCurve(-1.5f, 1.5f);
        rotation.z = new ParticleSystem.MinMaxCurve(-2f, 2f);

        // La cat theo alpha nen khong mo dan duoc -> phong to luc sinh, thu nho luc mat, khong hien / mat dot ngot
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.08f, 1f), new Keyframe(0.92f, 1f), new Keyframe(1f, 0f)));

        ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Mesh;
        renderer.mesh = Resources.GetBuiltinResource<Mesh>(QUAD_MESH);
        renderer.alignment = ParticleSystemRenderSpace.World;
        renderer.sharedMaterial = material;
    }

    private static void AddNoise(ParticleSystem system, float strength, float frequency)
    {
        ParticleSystem.NoiseModule noise = system.noise;
        noise.enabled = true;
        noise.strength = strength;
        noise.frequency = frequency;
        noise.quality = ParticleSystemNoiseQuality.Low;
    }

    private static void AddFade(ParticleSystem system)
    {
        Gradient gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
        color.enabled = true;
        color.color = gradient;
    }
}
