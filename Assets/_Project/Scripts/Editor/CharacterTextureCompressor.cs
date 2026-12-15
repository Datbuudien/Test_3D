using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Tach texture cua 2 nhan vat ra khoi .glb va nen lai (xem GlbMaterialExtractor), roi gan material moi de len prefab.
// Build chi lay object duoc tham chieu -> texture trong .glb khong vao build nua.
// Chay lai: material da tach roi thi bo qua. Quay ve ban cu: Revert override Materials tren prefab CHR_xxx
public static class CharacterTextureCompressor
{
    private const string MENU_COMPRESS = "Tools/Test3D/Compress Character Textures";
    private const string DIALOG_TITLE = "Compress Character Textures";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[CharacterTextureCompressor]";
    private const string TEXTURE_ROOT = "Assets/_Project/Textures/Characters";
    private const string MATERIAL_ROOT = "Assets/_Project/Materials/Characters";

    private static readonly string[] CHARACTER_PREFAB_PATHS =
    {
        "Assets/_Project/Prefabs/Characters/CHR_GreenSwat.prefab",
        "Assets/_Project/Prefabs/Characters/CHR_PolishSoldier.prefab",
    };

    [MenuItem(MENU_COMPRESS)]
    private static void CompressFromMenu()
    {
        string report = Compress();
        EditorUtility.DisplayDialog(DIALOG_TITLE, report, DIALOG_OK);
    }

    public static string Compress()
    {
        StringBuilder report = new StringBuilder();
        try
        {
            for (int i = 0; i < CHARACTER_PREFAB_PATHS.Length; i++)
            {
                EditorUtility.DisplayProgressBar(DIALOG_TITLE, CHARACTER_PREFAB_PATHS[i], (float)i / CHARACTER_PREFAB_PATHS.Length);
                report.AppendLine(CompressPrefab(CHARACTER_PREFAB_PATHS[i]));
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        AssetDatabase.SaveAssets();
        Debug.Log($"{LOG_PREFIX} {report}");
        return report.ToString();
    }

    private static string CompressPrefab(string prefabPath)
    {
        string characterName = Path.GetFileNameWithoutExtension(prefabPath);
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
        {
            return $"{characterName}: prefab not found at {prefabPath}.";
        }

        string textureFolder = $"{TEXTURE_ROOT}/{characterName}";
        string materialFolder = $"{MATERIAL_ROOT}/{characterName}";
        Directory.CreateDirectory(textureFolder);
        Directory.CreateDirectory(materialFolder);

        Dictionary<Material, Material> convertedMaterials = new Dictionary<Material, Material>();
        Dictionary<Texture2D, Texture2D> convertedTextures = new Dictionary<Texture2D, Texture2D>();
        GameObject contents = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            foreach (Renderer renderer in contents.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                bool hasChanged = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (!GlbMaterialExtractor.IsInsideModel(materials[i]))
                    {
                        continue;
                    }

                    if (!convertedMaterials.TryGetValue(materials[i], out Material converted))
                    {
                        converted = GlbMaterialExtractor.ConvertMaterial(materials[i], materialFolder, textureFolder, convertedTextures);
                        convertedMaterials.Add(materials[i], converted);
                    }

                    materials[i] = converted;
                    hasChanged = true;
                }

                if (hasChanged)
                {
                    renderer.sharedMaterials = materials;
                }
            }

            if (convertedMaterials.Count == 0)
            {
                return $"{characterName}: already compressed, nothing to do.";
            }

            PrefabUtility.SaveAsPrefabAsset(contents, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        return $"{characterName}: {convertedMaterials.Count} materials, {GlbMaterialExtractor.DescribeSavings(convertedTextures)}.";
    }
}
