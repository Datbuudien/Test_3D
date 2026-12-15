using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 1 lan bam chay het cac buoc toi uu cho Quest. Chay lai an toan: buoc nao xong roi thi bo qua hoac lam lai y het
public static class QuestOptimizationMenu
{
    private const string MENU_OPTIMIZE = "Tools/Test3D/Optimize For Quest";
    private const string DIALOG_TITLE = "Optimize For Quest";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[QuestOptimization]";

    [MenuItem(MENU_OPTIMIZE)]
    private static void OptimizeFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.name != Constants.SCENE_GAMEPLAY)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"Stop Play Mode and open the {Constants.SCENE_GAMEPLAY} scene first.", DIALOG_OK);
            return;
        }

        string report = Optimize(scene);
        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{report}\nPress Ctrl+S to save the scene.", DIALOG_OK);
    }

    public static string Optimize(Scene scene)
    {
        StringBuilder report = new StringBuilder();
        try
        {
            EditorUtility.DisplayProgressBar(DIALOG_TITLE, "Render settings", 0.1f);
            report.AppendLine($"Mobile pipeline: {QuestRenderSettingsOptimizer.ApplyPipeline()}");
            report.AppendLine($"Foveated rendering: {QuestRenderSettingsOptimizer.EnableFoveation()}");
            report.AppendLine($"GreenSwat: {QuestRenderSettingsOptimizer.MakeGreenSwatOpaque()}");
            EditorUtility.DisplayProgressBar(DIALOG_TITLE, "Map textures", 0.3f);
            report.AppendLine($"Ground: {MapTextureCompressor.CompressGround(scene)}");
            report.AppendLine($"Signs: {MapTextureCompressor.CompressSigns(scene)}");
            EditorUtility.DisplayProgressBar(DIALOG_TITLE, "PolishSoldier meshes", 0.5f);
            report.AppendLine($"PolishSoldier: {PolishSoldierMeshOptimizer.Optimize()}");
            EditorUtility.DisplayProgressBar(DIALOG_TITLE, "Trees", 0.8f);
            report.AppendLine($"Trees: {PineTreeOptimizer.Optimize(scene)}");
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"{LOG_PREFIX} {report}");
        return report.ToString();
    }
}
