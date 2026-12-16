using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Doi material cay (shader glTF) sang Wind Foliage de cay dung dua. Giu nguyen anh va mau goc, chi doi shader
public static class PineTreeWindMaterials
{
    private const string SHADER_NAME = "Test3D/Environment/Wind Foliage";
    private const string FOLDER = "Assets/_Project/Materials/Environment/PineTree";
    private const string TREE_PREFAB_PATH = "Assets/_Project/Prefabs/Environment/ENV_PineTree.prefab";
    private const string GLTF_TEXTURE = "baseColorTexture";
    private const string GLTF_COLOR = "baseColorFactor";
    private const string GLTF_CUTOFF = "alphaCutoff";
    private const string KEYWORD_ALPHA_TEST = "_ALPHATEST_ON";
    private const float LEAF_FLUTTER = 0.018f;
    private const float LEAF_TRANSLUCENCY = 0.35f;

    public static string ApplyToPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(TREE_PREFAB_PATH) == null)
        {
            return "skipped, run Optimize For Quest first (no ENV_PineTree prefab).";
        }

        GameObject contents = PrefabUtility.LoadPrefabContents(TREE_PREFAB_PATH);
        try
        {
            MeshRenderer[] renderers = contents.GetComponentsInChildren<MeshRenderer>(true);
            Material[] materials = Convert(renderers[0].sharedMaterials);
            foreach (MeshRenderer renderer in renderers)
            {
                renderer.sharedMaterials = materials;
            }

            PrefabUtility.SaveAsPrefabAsset(contents, TREE_PREFAB_PATH);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }

        return "pine trees sway in the wind.";
    }

    public static Material[] Convert(Material[] sources)
    {
        Material[] converted = new Material[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            converted[i] = Convert(sources[i]);
        }

        return converted;
    }

    private static Material Convert(Material source)
    {
        // Da doi roi: giu nguyen cac so nguoi dung chinh tay
        if (source.shader.name == SHADER_NAME)
        {
            return source;
        }

        bool isLeaf = source.IsKeywordEnabled(KEYWORD_ALPHA_TEST);
        Material material = EnvironmentAssetUtility.LoadOrCreateMaterial($"{FOLDER}/{source.name}_Wind.mat", SHADER_NAME);
        material.SetTexture("_BaseMap", source.GetTexture(GLTF_TEXTURE));
        material.SetColor("_BaseColor", source.GetColor(GLTF_COLOR));
        material.SetFloat("_Cutoff", source.GetFloat(GLTF_CUTOFF));
        material.SetFloat("_AlphaClip", isLeaf ? 1f : 0f);
        material.SetFloat("_Cull", (float)(isLeaf ? CullMode.Off : CullMode.Back));
        material.SetFloat("_Flutter", isLeaf ? LEAF_FLUTTER : 0f);
        material.SetFloat("_Translucency", isLeaf ? LEAF_TRANSLUCENCY : 0f);
        material.renderQueue = (int)(isLeaf ? RenderQueue.AlphaTest : RenderQueue.Geometry);
        if (isLeaf)
        {
            material.EnableKeyword(KEYWORD_ALPHA_TEST);
        }
        else
        {
            material.DisableKeyword(KEYWORD_ALPHA_TEST);
        }

        EditorUtility.SetDirty(material);
        return material;
    }
}
