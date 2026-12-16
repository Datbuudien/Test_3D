using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// 1 lan bam dung het: den dem, tieng de, den pin, cay / co / la / bui theo gio.
// Chay lai se xoa va dung lai 3 object goc NightLights, NightSounds, WindDetails -> cho nao da keo tay se ve vi tri mac dinh
public static class NightAndWindMenu
{
    private const string MENU_BUILD = "Tools/Test3D/Build Night And Wind";
    private const string DIALOG_TITLE = "Night And Wind";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[NightAndWind]";

    [MenuItem(MENU_BUILD)]
    private static void BuildFromMenu()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.name != Constants.SCENE_GAMEPLAY)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"Stop Play Mode and open the {Constants.SCENE_GAMEPLAY} scene first.", DIALOG_OK);
            return;
        }

        string report = Build(scene);
        EditorUtility.DisplayDialog(DIALOG_TITLE, $"{report}\nPress Ctrl+S to save the scene.", DIALOG_OK);
    }

    public static string Build(Scene scene)
    {
        StringBuilder report = new StringBuilder();
        report.AppendLine($"Night lights: {NightLightBuilder.Build(scene)}");
        report.AppendLine($"Lamp shadows on Quest: {QuestRenderSettingsOptimizer.EnableLampShadows()}");
        report.AppendLine($"Moon shadow: {NightLightBuilder.StrengthenMoonShadow(scene)}");
        report.AppendLine($"Night sounds: {NightSoundBuilder.Build(scene)}");
        report.AppendLine($"Flashlight: {VrFlashlightBuilder.Build()}");
        report.AppendLine($"Trees: {PineTreeWindMaterials.ApplyToPrefab()}");
        report.AppendLine($"Wind: {WindDetailBuilder.Build(scene)}");
        EditorSceneManager.MarkSceneDirty(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"{LOG_PREFIX} {report}");
        return report.ToString();
    }
}
