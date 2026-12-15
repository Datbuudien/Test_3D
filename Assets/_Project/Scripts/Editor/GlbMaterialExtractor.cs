using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

// glTFast import texture trong .glb thanh RGBA32 khong nen va khong co tuy chon nen -> tach ra PNG rieng de TextureImporter nen
// (Quest: ASTC, PC: BC7), tao material .mat giu nguyen shader + thong so. File .glb giu nguyen.
// Dung chung cho texture nhan vat va texture san
public static class GlbMaterialExtractor
{
    public const float BYTES_PER_MEGABYTE = 1024f * 1024f;

    private const string MODEL_EXTENSION = ".glb";
    private const string NORMAL_KEYWORD = "normal";
    private const string PLATFORM_ANDROID = "Android";
    private const int COMPRESSION_QUALITY = 50;

    // Mau: 3.56 bit/pixel. Normal map de lo vet nen hon nen dung block nho hon: 5.12 bit/pixel
    private const TextureImporterFormat COLOR_FORMAT = TextureImporterFormat.ASTC_6x6;
    private const TextureImporterFormat NORMAL_FORMAT = TextureImporterFormat.ASTC_5x5;

    // "x textures, a MB -> b MB" cho bao cao
    public static string DescribeSavings(Dictionary<Texture2D, Texture2D> convertedTextures)
    {
        long before = 0L;
        long after = 0L;
        foreach (KeyValuePair<Texture2D, Texture2D> pair in convertedTextures)
        {
            before += GetDeviceSize(pair.Key);
            after += GetDeviceSize(pair.Value);
        }

        return $"{convertedTextures.Count} textures, {before / BYTES_PER_MEGABYTE:0.#} MB -> {after / BYTES_PER_MEGABYTE:0.#} MB "
            + $"({EditorUserBuildSettings.activeBuildTarget})";
    }

    // maxSize: anh lon hon thi thu nho truoc khi ghi PNG -> khong dua anh 6000x4000 vao repo
    public static Material ConvertMaterial(Material source, string materialFolder, string textureFolder,
        Dictionary<Texture2D, Texture2D> convertedTextures, int maxSize = int.MaxValue)
    {
        Material material = new Material(source) { name = source.name };
        foreach (string propertyName in source.GetTexturePropertyNames())
        {
            Texture2D texture = source.GetTexture(propertyName) as Texture2D;
            if (!IsInsideModel(texture))
            {
                continue;
            }

            if (!convertedTextures.TryGetValue(texture, out Texture2D converted))
            {
                string fileName = MakeFileName($"{source.name}_{propertyName}");
                converted = ExtractTexture(texture, $"{textureFolder}/{fileName}.png", IsNormalMap(propertyName), maxSize);
                convertedTextures.Add(texture, converted);
            }

            material.SetTexture(propertyName, converted);
        }

        string path = AssetDatabase.GenerateUniqueAssetPath($"{materialFolder}/{MakeFileName(source.name)}.mat");
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    // Texture trong .glb khong Read/Write -> ve qua RenderTexture cung kich thuoc, cung khong gian mau de lay lai dung pixel goc
    private static Texture2D ExtractTexture(Texture2D source, string path, bool isNormalMap, int maxSize)
    {
        Vector2Int size = GetOutputSize(source, maxSize);
        bool isSrgb = source.isDataSRGB;
        RenderTexture target = RenderTexture.GetTemporary(size.x, size.y, 0, RenderTextureFormat.ARGB32,
            isSrgb ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
        RenderTexture previous = RenderTexture.active;
        Texture2D readable = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false, !isSrgb);
        try
        {
            Graphics.Blit(source, target);
            RenderTexture.active = target;
            readable.ReadPixels(new Rect(0f, 0f, size.x, size.y), 0, 0);
            readable.Apply();
            File.WriteAllBytes(path, readable.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
            Object.DestroyImmediate(readable);
        }

        AssetDatabase.ImportAsset(path);
        ConfigureImporter((TextureImporter)AssetImporter.GetAtPath(path), source, isNormalMap, Mathf.Max(size.x, size.y));
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    private static Vector2Int GetOutputSize(Texture2D source, int maxSize)
    {
        int largestSide = Mathf.Max(source.width, source.height);
        if (largestSide <= maxSize)
        {
            return new Vector2Int(source.width, source.height);
        }

        // Canh phai la luy thua 2: co mipmap ma khac di thi Unity bo nen, de nguyen RGBA32. UV theo 0-1 nen hinh khong meo
        return new Vector2Int(Mathf.Min(Mathf.NextPowerOfTwo(source.width), maxSize),
            Mathf.Min(Mathf.NextPowerOfTwo(source.height), maxSize));
    }

    private static void ConfigureImporter(TextureImporter importer, Texture2D source, bool isNormalMap, int largestSide)
    {
        // Kieu NormalMap: Unity tu ma hoa dung cach shader giai ma tren tung nen tang
        importer.textureType = isNormalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        if (!isNormalMap)
        {
            importer.sRGBTexture = source.isDataSRGB;
        }

        int maxSize = Mathf.NextPowerOfTwo(largestSide);
        importer.mipmapEnabled = true;
        importer.isReadable = false;
        importer.wrapModeU = source.wrapModeU;
        importer.wrapModeV = source.wrapModeV;
        importer.filterMode = source.filterMode;
        importer.anisoLevel = source.anisoLevel;
        importer.maxTextureSize = maxSize;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.SetPlatformTextureSettings(new TextureImporterPlatformSettings
        {
            name = PLATFORM_ANDROID,
            overridden = true,
            maxTextureSize = maxSize,
            format = isNormalMap ? NORMAL_FORMAT : COLOR_FORMAT,
            compressionQuality = COMPRESSION_QUALITY,
        });
        importer.SaveAndReimport();
    }

    public static bool IsInsideModel(Object asset)
    {
        return asset != null
            && AssetDatabase.GetAssetPath(asset).EndsWith(MODEL_EXTENSION, System.StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsNormalMap(string propertyName)
    {
        return propertyName.IndexOf(NORMAL_KEYWORD, System.StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private static string MakeFileName(string rawName)
    {
        foreach (char invalid in Path.GetInvalidFileNameChars())
        {
            rawName = rawName.Replace(invalid, '_');
        }

        return rawName.Replace(' ', '_');
    }

    // Khong dung Profiler: GPU tren PC khong ho tro ASTC nen Editor giai nen ra RGBA32, so do duoc to hon thuc te tren Quest
    private static long GetDeviceSize(Texture2D texture)
    {
        return GraphicsFormatUtility.ComputeMipChainSize(texture.width, texture.height, texture.format, texture.mipmapCount);
    }
}
