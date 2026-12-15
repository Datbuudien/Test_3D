using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Dung dan chim mot cham: chinh import Pigeon.fbx (Generic, clip Fly lap), tao material + Animator Controller + prefab PF_Bird,
// roi dat object Birds giua map (BG) voi BirdFlock va N con chim da gan san vao mang.
// Pigeon.fbx xuat tu SourceArt/Bird/*.blend bang Blender: da xoay mo ve +Z, clip Fly = vo canh + chan gap.
// Chay lai = dung lai tu dau, khong sinh trung
public static class BirdFlockBuilder
{
    private const string MENU_BUILD = "Tools/Test3D/Build Bird Flock";
    private const string DIALOG_TITLE = "Bird Flock";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[BirdFlockBuilder]";
    private const string MODEL_PATH = "Assets/_Project/Models/Bird/Pigeon.fbx";
    private const string MATERIAL_PATH = "Assets/_Project/Models/Bird/M_Pigeon.mat";
    private const string CONTROLLER_PATH = "Assets/_Project/Models/Bird/AC_PigeonFly.controller";
    private const string PREFAB_FOLDER_PARENT = "Assets/_Project/Prefabs";
    private const string PREFAB_FOLDER_NAME = "Environment";
    private const string PREFAB_PATH = "Assets/_Project/Prefabs/Environment/PF_Bird.prefab";
    private const string SOURCE_MATERIAL_NAME = "Pigeon";
    private const string PREVIEW_CLIP_PREFIX = "__preview__";
    private const string URP_LIT_SHADER = "Universal Render Pipeline/Lit";
    private const string BASE_COLOR_PROPERTY = "_BaseColor";
    private const string SMOOTHNESS_PROPERTY = "_Smoothness";
    private const string MAP_ROOT_NAME = "BG";
    private const string FLOCK_ROOT_NAME = "Birds";
    private const string PREFAB_ROOT_NAME = "PF_Bird";
    private const string BIRD_NAME_FORMAT = "Bird_{0:00}";
    private const string UNDO_BUILD = "Build Bird Flock";
    private const string BIRDS_PROPERTY = "birds";
    private const string WING_ANIMATORS_PROPERTY = "wingAnimators";
    private const string MIN_RADIUS_PROPERTY = "minRadius";
    private const string MAX_RADIUS_PROPERTY = "maxRadius";
    private const string MIN_HEIGHT_PROPERTY = "minHeight";
    private const string MAX_HEIGHT_PROPERTY = "maxHeight";

    private const int BIRD_COUNT = 8;
    // Xam xanh kieu chim bo cau; mo, khong bong
    private static readonly Color PIGEON_COLOR = new Color(0.42f, 0.45f, 0.5f);
    private const float PIGEON_SMOOTHNESS = 0.15f;
    // Vong bay theo kich thuoc map: trong khoang 30-70% nua canh ngan -> khong bay ra ngoai bien
    private const float MIN_RADIUS_RATIO = 0.3f;
    private const float MAX_RADIUS_RATIO = 0.7f;
    // Bay cao hon vat cao nhat cua map de khong xuyen qua mai nha
    private const float HEIGHT_CLEARANCE = 3f;
    private const float HEIGHT_RANGE = 10f;

    [MenuItem(MENU_BUILD)]
    private static void Build()
    {
        ModelImporter importer = AssetImporter.GetAtPath(MODEL_PATH) as ModelImporter;
        if (importer == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"Model not found at '{MODEL_PATH}'.", DIALOG_OK);
            return;
        }

        GameObject mapRoot = FindRoot(SceneManager.GetActiveScene(), MAP_ROOT_NAME);
        if (mapRoot == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"Open the Gameplay scene first (no root object named '{MAP_ROOT_NAME}').", DIALOG_OK);
            return;
        }

        Material material = CreateOrUpdateMaterial();
        ConfigureImporter(importer, material);
        AnimationClip clip = LoadFlyClip();
        if (clip == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"No animation clip found in '{MODEL_PATH}'.", DIALOG_OK);
            return;
        }

        AnimatorController controller = CreateOrUpdateController(clip);
        GameObject prefab = BuildPrefab(controller);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Could not save the bird prefab. See the Console.", DIALOG_OK);
            return;
        }

        BirdFlock flock = BuildFlockInScene(mapRoot, prefab);
        Selection.activeGameObject = flock.gameObject;
        Debug.Log($"{LOG_PREFIX} Built '{FLOCK_ROOT_NAME}' with {BIRD_COUNT} birds using clip '{clip.name}'.");
        EditorUtility.DisplayDialog(DIALOG_TITLE,
            $"Created '{FLOCK_ROOT_NAME}' with {BIRD_COUNT} birds over '{MAP_ROOT_NAME}'.\nPress Play to see them, then Ctrl+S to save the scene.",
            DIALOG_OK);
    }

    private static Material CreateOrUpdateMaterial()
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MATERIAL_PATH);
        if (material == null)
        {
            material = new Material(Shader.Find(URP_LIT_SHADER));
            AssetDatabase.CreateAsset(material, MATERIAL_PATH);
        }

        material.SetColor(BASE_COLOR_PROPERTY, PIGEON_COLOR);
        material.SetFloat(SMOOTHNESS_PROPERTY, PIGEON_SMOOTHNESS);
        // Quest: GPU instancing gop 8 con chim cung material
        material.enableInstancing = true;
        EditorUtility.SetDirty(material);
        AssetDatabase.SaveAssets();
        return material;
    }

    private static void ConfigureImporter(ModelImporter importer, Material material)
    {
        importer.animationType = ModelImporterAnimationType.Generic;
        importer.importCameras = false;
        importer.importLights = false;
        importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), SOURCE_MATERIAL_NAME), material);
        importer.SaveAndReimport();

        // Clip chi co sau khi import lan dau -> lay danh sach mac dinh roi bat lap
        ModelImporterClipAnimation[] clips = importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations;
        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.loopTime = true;
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();
    }

    private static AnimationClip LoadFlyClip()
    {
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(MODEL_PATH))
        {
            if (asset is AnimationClip clip && !clip.name.StartsWith(PREVIEW_CLIP_PREFIX))
            {
                return clip;
            }
        }

        return null;
    }

    private static AnimatorController CreateOrUpdateController(AnimationClip clip)
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CONTROLLER_PATH);
        if (controller == null)
        {
            return AnimatorController.CreateAnimatorControllerAtPathWithClip(CONTROLLER_PATH, clip);
        }

        AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
        AnimatorState state = stateMachine.defaultState != null ? stateMachine.defaultState : stateMachine.AddState(clip.name);
        state.motion = clip;
        stateMachine.defaultState = state;
        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        return controller;
    }

    private static GameObject BuildPrefab(AnimatorController controller)
    {
        if (!AssetDatabase.IsValidFolder(PREFAB_FOLDER_PARENT + "/" + PREFAB_FOLDER_NAME))
        {
            AssetDatabase.CreateFolder(PREFAB_FOLDER_PARENT, PREFAB_FOLDER_NAME);
        }

        GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(MODEL_PATH);
        GameObject root = new GameObject(PREFAB_ROOT_NAME);
        GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
        model.transform.SetParent(root.transform, false);

        Animator animator = model.GetComponent<Animator>();
        if (animator == null)
        {
            animator = model.AddComponent<Animator>();
        }

        animator.runtimeAnimatorController = controller;
        animator.applyRootMotion = false;
        // Chim ngoai tam nhin thi khong tinh xuong canh
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

        // Chim nho bay cao: bong gan nhu khong thay ma ton shadow pass tren Quest
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
        {
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PREFAB_PATH);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static BirdFlock BuildFlockInScene(GameObject mapRoot, GameObject prefab)
    {
        Scene scene = mapRoot.scene;
        Bounds mapBounds = CalculateBounds(mapRoot);
        Undo.SetCurrentGroupName(UNDO_BUILD);
        int undoGroup = Undo.GetCurrentGroup();

        GameObject flockRoot = FindRoot(scene, FLOCK_ROOT_NAME);
        if (flockRoot == null)
        {
            flockRoot = new GameObject(FLOCK_ROOT_NAME);
            SceneManager.MoveGameObjectToScene(flockRoot, scene);
            Undo.RegisterCreatedObjectUndo(flockRoot, UNDO_BUILD);
        }

        Undo.RecordObject(flockRoot.transform, UNDO_BUILD);
        flockRoot.transform.SetPositionAndRotation(new Vector3(mapBounds.center.x, mapBounds.min.y, mapBounds.center.z), Quaternion.identity);
        for (int i = flockRoot.transform.childCount - 1; i >= 0; i--)
        {
            Undo.DestroyObjectImmediate(flockRoot.transform.GetChild(i).gameObject);
        }

        BirdFlock flock = flockRoot.GetComponent<BirdFlock>();
        if (flock == null)
        {
            flock = Undo.AddComponent<BirdFlock>(flockRoot);
        }

        List<Transform> birds = new List<Transform>();
        List<Animator> animators = new List<Animator>();
        for (int i = 0; i < BIRD_COUNT; i++)
        {
            GameObject bird = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            bird.name = string.Format(BIRD_NAME_FORMAT, i + 1);
            bird.transform.SetParent(flockRoot.transform, false);
            Undo.RegisterCreatedObjectUndo(bird, UNDO_BUILD);
            birds.Add(bird.transform);
            Animator animator = bird.GetComponentInChildren<Animator>();
            if (animator != null)
            {
                animators.Add(animator);
            }
        }

        float halfShortSide = Mathf.Min(mapBounds.size.x, mapBounds.size.z) * 0.5f;
        float minHeight = mapBounds.size.y + HEIGHT_CLEARANCE;
        SerializedObject serializedFlock = new SerializedObject(flock);
        AssignArray(serializedFlock.FindProperty(BIRDS_PROPERTY), birds);
        AssignArray(serializedFlock.FindProperty(WING_ANIMATORS_PROPERTY), animators);
        serializedFlock.FindProperty(MIN_RADIUS_PROPERTY).floatValue = halfShortSide * MIN_RADIUS_RATIO;
        serializedFlock.FindProperty(MAX_RADIUS_PROPERTY).floatValue = halfShortSide * MAX_RADIUS_RATIO;
        serializedFlock.FindProperty(MIN_HEIGHT_PROPERTY).floatValue = minHeight;
        serializedFlock.FindProperty(MAX_HEIGHT_PROPERTY).floatValue = minHeight + HEIGHT_RANGE;
        serializedFlock.ApplyModifiedProperties();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        return flock;
    }

    private static void AssignArray<T>(SerializedProperty property, List<T> values) where T : Object
    {
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static Bounds CalculateBounds(GameObject root)
    {
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
        {
            return new Bounds(root.transform.position, Vector3.zero);
        }

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            bounds.Encapsulate(renderers[i].bounds);
        }

        return bounds;
    }

    private static GameObject FindRoot(Scene scene, string rootName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == rootName)
            {
                return root;
            }
        }

        return null;
    }
}
