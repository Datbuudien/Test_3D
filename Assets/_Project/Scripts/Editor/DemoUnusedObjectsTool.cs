using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Tat / bat lai cac object ma demo VR (chi teleport + ngam canh + menu doi buoi) khong dung toi nhung van chay moi frame.
// Chi doi trang thai Active, khong xoa gi -> can lai bom / luu toa do / tay trai thi chay menu Enable
public static class DemoUnusedObjectsTool
{
    private const string MENU_DISABLE = "Tools/Test3D/Demo Unused Objects/Disable";
    private const string MENU_ENABLE = "Tools/Test3D/Demo Unused Objects/Enable";
    private const string DIALOG_TITLE = "Demo Unused Objects";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[DemoUnusedObjectsTool]";
    private const string PLAYER_PREFAB_PATH = "Assets/_Project/Prefabs/Characters/NET_Player.prefab";
    private const string XR_ORIGIN_NAME = "XR Origin (XR Rig)";

    // Duong dan tinh tu XR Origin
    private static readonly string[] RIG_PATHS =
    {
        // PlayerMovement da lo trong luc cho ca nhan vat -> Gravity cua rig la lam trung (spherecast moi frame).
        // Jump can Gravity va da bi VrRigController tat -> tat cung luc
        "Locomotion/Gravity",
        "Locomotion/Jump",
        "Locomotion/Climb",
        // Menu bam bang tia laser + Trigger, khong cham bang dau tay cam
        "Camera Offset/Left Controller/Poke Interactor",
        "Camera Offset/Right Controller/Poke Interactor",
        // Teleport va menu deu dung tay phai; tay trai chi con hien model
        "Camera Offset/Left Controller/Near-Far Interactor",
        "Camera Offset/Left Controller Teleport Stabilized Origin",
    };

    // Object goc trong scene Gameplay
    private static readonly string[] SCENE_ROOT_NAMES =
    {
        // Quy dao nem luu dan
        "GrenadeTrajectory",
        // F5 luu toa do + chup toa do moi giay
        "ScenarioPositionRecorder",
    };

    [MenuItem(MENU_DISABLE)]
    private static void Disable()
    {
        Apply(false);
    }

    [MenuItem(MENU_ENABLE)]
    private static void Enable()
    {
        Apply(true);
    }

    private static void Apply(bool isActive)
    {
        Scene scene = SceneManager.GetActiveScene();
        if (Application.isPlaying || scene.name != Constants.SCENE_GAMEPLAY)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"Stop Play Mode and open the {Constants.SCENE_GAMEPLAY} scene first.", DIALOG_OK);
            return;
        }

        List<string> missing = new List<string>();
        int rigCount = ApplyToRig(isActive, missing);
        int sceneCount = ApplyToScene(scene, isActive, missing);
        string state = isActive ? "Enabled" : "Disabled";
        string missingNote = missing.Count > 0 ? "\nNot found: " + string.Join(", ", missing) : string.Empty;
        string message = $"{state} {rigCount} objects in NET_Player and {sceneCount} in the scene.{missingNote}\nPress Ctrl+S to save the scene.";
        Debug.Log($"{LOG_PREFIX} {message}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, message, DIALOG_OK);
    }

    private static int ApplyToRig(bool isActive, List<string> missing)
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PLAYER_PREFAB_PATH);
        try
        {
            Transform xrOrigin = contents.transform.Find(XR_ORIGIN_NAME);
            if (xrOrigin == null)
            {
                missing.Add(XR_ORIGIN_NAME);
                return 0;
            }

            int count = 0;
            foreach (string path in RIG_PATHS)
            {
                Transform target = xrOrigin.Find(path);
                if (target == null)
                {
                    missing.Add(path);
                    continue;
                }

                target.gameObject.SetActive(isActive);
                count++;
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PLAYER_PREFAB_PATH);
            return count;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static int ApplyToScene(Scene scene, bool isActive, List<string> missing)
    {
        int count = 0;
        GameObject[] roots = scene.GetRootGameObjects();
        foreach (string rootName in SCENE_ROOT_NAMES)
        {
            GameObject target = System.Array.Find(roots, root => root.name == rootName);
            if (target == null)
            {
                missing.Add(rootName);
                continue;
            }

            Undo.RecordObject(target, DIALOG_TITLE);
            target.SetActive(isActive);
            count++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        return count;
    }
}
