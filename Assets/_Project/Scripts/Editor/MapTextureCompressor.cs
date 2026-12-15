using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.SceneManagement;

// Nen texture cua san va bien hieu trong map, xem GlbMaterialExtractor. Cac vat khac cua BG.glb giu nguyen
public static class MapTextureCompressor
{
    private const string TEXTURE_ROOT = "Assets/_Project/Textures/Environment";
    private const string MATERIAL_ROOT = "Assets/_Project/Materials/Environment";
    private const string GROUND_FOLDER = "Ground";
    private const string SIGN_FOLDER = "Signs";
    private const int SIGN_MAX_SIZE = 2048;

    // Plane.012: san nhua ca map. Plane.005: mat duong
    private static readonly string[] GROUND_OBJECT_NAMES = { "Plane.012", "Plane.005" };
    // 2 anh 6000x4000 (~240 MB khi chua nen) chi dung cho 2 tam nay
    private static readonly string[] SIGN_OBJECT_NAMES = { "Cube.032", "Plane.010" };

    public static string CompressGround(Scene scene)
    {
        return Compress(scene, GROUND_OBJECT_NAMES, GROUND_FOLDER, int.MaxValue);
    }

    public static string CompressSigns(Scene scene)
    {
        return Compress(scene, SIGN_OBJECT_NAMES, SIGN_FOLDER, SIGN_MAX_SIZE);
    }

    private static string Compress(Scene scene, string[] objectNames, string folderName, int maxSize)
    {
        string textureFolder = $"{TEXTURE_ROOT}/{folderName}";
        string materialFolder = $"{MATERIAL_ROOT}/{folderName}";
        Directory.CreateDirectory(textureFolder);
        Directory.CreateDirectory(materialFolder);
        Dictionary<Texture2D, Texture2D> convertedTextures = new Dictionary<Texture2D, Texture2D>();
        Dictionary<Material, Material> convertedMaterials = new Dictionary<Material, Material>();
        List<string> missing = new List<string>();
        foreach (string objectName in objectNames)
        {
            Transform target = SceneObjectFinder.Find(scene, objectName);
            MeshRenderer renderer = target != null ? target.GetComponent<MeshRenderer>() : null;
            if (renderer == null)
            {
                missing.Add(objectName);
                continue;
            }

            ReplaceMaterials(renderer, materialFolder, textureFolder, maxSize, convertedMaterials, convertedTextures);
        }

        string missingNote = missing.Count > 0 ? $" Not found: {string.Join(", ", missing)}." : string.Empty;
        if (convertedMaterials.Count == 0)
        {
            return $"nothing to compress.{missingNote}";
        }

        return $"{GlbMaterialExtractor.DescribeSavings(convertedTextures)}.{missingNote}";
    }

    private static void ReplaceMaterials(MeshRenderer renderer, string materialFolder, string textureFolder, int maxSize,
        Dictionary<Material, Material> convertedMaterials, Dictionary<Texture2D, Texture2D> convertedTextures)
    {
        Material[] materials = renderer.sharedMaterials;
        bool hasChanged = false;
        for (int i = 0; i < materials.Length; i++)
        {
            if (!GlbMaterialExtractor.IsInsideModel(materials[i]) || !HasTexture(materials[i]))
            {
                continue;
            }

            if (!convertedMaterials.TryGetValue(materials[i], out Material converted))
            {
                converted = GlbMaterialExtractor.ConvertMaterial(materials[i], materialFolder, textureFolder, convertedTextures, maxSize);
                convertedMaterials.Add(materials[i], converted);
            }

            materials[i] = converted;
            hasChanged = true;
        }

        if (hasChanged)
        {
            Undo.RecordObject(renderer, nameof(MapTextureCompressor));
            renderer.sharedMaterials = materials;
        }
    }

    // Material chi co mau tron (tuongvang) thi khong co gi de nen
    private static bool HasTexture(Material material)
    {
        foreach (string propertyName in material.GetTexturePropertyNames())
        {
            if (material.GetTexture(propertyName) != null)
            {
                return true;
            }
        }

        return false;
    }
}
