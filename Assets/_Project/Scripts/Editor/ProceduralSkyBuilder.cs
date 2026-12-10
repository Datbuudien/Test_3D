using System.IO;
using UnityEditor;
using UnityEngine;

// Sinh texture noise may (lap lien mach) + material M_SkyProcedural dung shader Test3D/Sky/Procedural Sky.
// Gan material vao Lighting > Environment > Skybox Material bang tay. Chay lai an toan, giu GUID
internal static class ProceduralSkyBuilder
{
    private const string MENU_BUILD = "Tools/Test3D/Build Procedural Sky";
    private const string LOG_PREFIX = "[ProceduralSkyBuilder]";
    private const string SHADER_NAME = "Test3D/Sky/Procedural Sky";
    private const string TEXTURE_PATH = "Assets/_Project/Textures/Skybox/T_SkyCloudNoise.png";
    private const string MATERIAL_PATH = "Assets/_Project/Materials/M_SkyProcedural.mat";
    private const string CLOUD_TEXTURE_PROPERTY = "_CloudTexture";

    private const int TEXTURE_SIZE = 256;
    // So o luoi cua octave dau tren ca texture; moi octave gap doi. Chu ky = so o -> mep trai/phai, tren/duoi khop nhau
    private const int BASE_CELLS = 4;
    private const int OCTAVES = 5;
    private const float PERSISTENCE = 0.5f;
    private const int SEED = 1337;
    private const int GRADIENT_STEPS = 1024;

    [MenuItem(MENU_BUILD)]
    private static void BuildFromMenu()
    {
        bool built = Build();
        EditorUtility.DisplayDialog("Test3D Builder",
            built ? "Procedural sky built. Assign M_SkyProcedural in Lighting > Environment > Skybox Material." : "Build failed - see Console.", "OK");
    }

    internal static bool Build()
    {
        Texture2D texture = BuildTexture();
        Material material = BuildMaterial(texture);
        if (material == null)
        {
            return false;
        }

        Debug.Log($"{LOG_PREFIX} Done. {TEXTURE_PATH}, {MATERIAL_PATH}.");
        return true;
    }

    private static Texture2D BuildTexture()
    {
        float[] values = new float[TEXTURE_SIZE * TEXTURE_SIZE];
        float min = float.MaxValue;
        float max = float.MinValue;
        for (int y = 0; y < TEXTURE_SIZE; y++)
        {
            for (int x = 0; x < TEXTURE_SIZE; x++)
            {
                float value = Fbm((float)x / TEXTURE_SIZE, (float)y / TEXTURE_SIZE);
                values[y * TEXTURE_SIZE + x] = value;
                min = Mathf.Min(min, value);
                max = Mathf.Max(max, value);
            }
        }

        // Keo gian ve 0..1 de Coverage trong shader co nghia (0.5 = phu nua troi)
        Color32[] pixels = new Color32[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            byte level = (byte)Mathf.RoundToInt(Mathf.InverseLerp(min, max, values[i]) * byte.MaxValue);
            pixels[i] = new Color32(level, level, level, byte.MaxValue);
        }

        Texture2D texture = new Texture2D(TEXTURE_SIZE, TEXTURE_SIZE, TextureFormat.RGBA32, false);
        texture.SetPixels32(pixels);
        texture.Apply();
        File.WriteAllBytes(TEXTURE_PATH, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(TEXTURE_PATH, ImportAssetOptions.ForceUpdate);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(TEXTURE_PATH);
        importer.textureType = TextureImporterType.Default;
        // Du lieu noise, khong phai mau -> linear, neu de sRGB thi may mong di
        importer.sRGBTexture = false;
        importer.alphaSource = TextureImporterAlphaSource.None;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.filterMode = FilterMode.Bilinear;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(TEXTURE_PATH);
    }

    private static Material BuildMaterial(Texture2D texture)
    {
        Shader shader = Shader.Find(SHADER_NAME);
        if (shader == null)
        {
            Debug.LogError($"{LOG_PREFIX} Shader '{SHADER_NAME}' not found (Assets/_Project/Shaders/SkyProcedural.shader).");
            return null;
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MATERIAL_PATH);
        }

        material.shader = shader;
        material.SetTexture(CLOUD_TEXTURE_PROPERTY, texture);
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static float Fbm(float u, float v)
    {
        float sum = 0f;
        float amplitude = 1f;
        int cells = BASE_CELLS;
        for (int octave = 0; octave < OCTAVES; octave++)
        {
            sum += PeriodicGradientNoise(u * cells, v * cells, cells, SEED + octave) * amplitude;
            amplitude *= PERSISTENCE;
            cells *= 2;
        }

        return sum;
    }

    // Perlin 2D voi luoi quan lai sau 'period' o -> texture lap lien mach khi wrap Repeat
    private static float PeriodicGradientNoise(float x, float y, int period, int seed)
    {
        int x0 = Mathf.FloorToInt(x);
        int y0 = Mathf.FloorToInt(y);
        float fx = x - x0;
        float fy = y - y0;
        float u = Fade(fx);
        float v = Fade(fy);

        float n00 = DotGradient(x0, y0, fx, fy, period, seed);
        float n10 = DotGradient(x0 + 1, y0, fx - 1f, fy, period, seed);
        float n01 = DotGradient(x0, y0 + 1, fx, fy - 1f, period, seed);
        float n11 = DotGradient(x0 + 1, y0 + 1, fx - 1f, fy - 1f, period, seed);
        return Mathf.Lerp(Mathf.Lerp(n00, n10, u), Mathf.Lerp(n01, n11, u), v);
    }

    private static float DotGradient(int cellX, int cellY, float offsetX, float offsetY, int period, int seed)
    {
        int wrappedX = ((cellX % period) + period) % period;
        int wrappedY = ((cellY % period) + period) % period;
        int hash = Hash(wrappedX, wrappedY, seed);
        float angle = (float)(hash & (GRADIENT_STEPS - 1)) / GRADIENT_STEPS * Mathf.PI * 2f;
        return Mathf.Cos(angle) * offsetX + Mathf.Sin(angle) * offsetY;
    }

    private static float Fade(float t)
    {
        return t * t * t * (t * (t * 6f - 15f) + 10f);
    }

    private static int Hash(int x, int y, int seed)
    {
        unchecked
        {
            int hash = seed;
            hash ^= x * 374761393;
            hash ^= y * 668265263;
            hash = (hash ^ (hash >> 13)) * 1274126177;
            return hash ^ (hash >> 16);
        }
    }
}
