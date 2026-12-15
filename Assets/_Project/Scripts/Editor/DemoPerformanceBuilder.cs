using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

// Gan san 2 phan toi uu cho demo VR, chay lai khong sinh trung:
// 1. NET_Player: man che den VrLoadingCover duoi Main Camera cua XR Origin.
// 2. Prefab be teleport: TeleportPadHighlight thay Interaction Affordance, tat do bong. Moi be trong scene tu an theo prefab
public static class DemoPerformanceBuilder
{
    private const string MENU_BUILD = "Tools/Test3D/Setup VR Demo Performance";
    private const string DIALOG_TITLE = "VR Demo Performance";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[DemoPerformanceBuilder]";
    private const string PLAYER_PREFAB_PATH = "Assets/_Project/Prefabs/Characters/NET_Player.prefab";
    private const string PAD_PREFAB_PATH = "Assets/_Project/Prefabs/Snap Teleport Anchor 1.prefab";
    private const string PAD_MATERIAL_PATH = "Assets/_Project/Materials/M_TeleportPad.mat";
    private const string PAD_HOVER_MATERIAL_PATH = "Assets/_Project/Materials/M_TeleportPadHover.mat";
    private const string XR_ORIGIN_NAME = "XR Origin (XR Rig)";
    private const string MAIN_CAMERA_NAME = "Main Camera";
    private const string AFFORDANCE_NAME = "Interaction Affordance";
    private const string COVER_NAME = "LoadingCover";
    private const string COVER_IMAGE_NAME = "Black";

    // Canvas 100 px * 0.03 = 3 m, cach mat 0.3 m -> che ~157 do, rong hon goc nhin cua kinh
    private const float COVER_CANVAS_SIZE = 100f;
    private const float COVER_SCALE = 0.03f;
    private const float COVER_DISTANCE = 0.3f;
    // Ve sau cung, de len ca chu thich tay cam (32000)
    private const int COVER_SORTING_ORDER = 32767;
    // Giong mau hover cua theme InteractionColor (XRI) dang dung
    private static readonly Color HOVER_COLOR = new Color(1f, 0.7843138f, 0.5686275f, 1f);

    [MenuItem(MENU_BUILD)]
    private static void Build()
    {
        string coverError = BuildLoadingCover();
        string padError = BuildTeleportPad();
        string message = $"Loading cover: {coverError ?? "OK"}\nTeleport pads: {padError ?? "OK"}";
        Debug.Log($"{LOG_PREFIX} {message}");
        EditorUtility.DisplayDialog(DIALOG_TITLE, message, DIALOG_OK);
    }

    // Tra ve null khi thanh cong, nguoc lai la ly do loi
    private static string BuildLoadingCover()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PLAYER_PREFAB_PATH);
        try
        {
            Transform xrOrigin = FindDeep(contents.transform, XR_ORIGIN_NAME);
            Transform head = xrOrigin != null ? FindDeep(xrOrigin, MAIN_CAMERA_NAME) : null;
            if (head == null)
            {
                return $"'{MAIN_CAMERA_NAME}' not found under '{XR_ORIGIN_NAME}' in {PLAYER_PREFAB_PATH}.";
            }

            Transform oldCover = head.Find(COVER_NAME);
            if (oldCover != null)
            {
                Object.DestroyImmediate(oldCover.gameObject);
            }

            GameObject coverObject = new GameObject(COVER_NAME, typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(VrLoadingCover));
            coverObject.transform.SetParent(head, false);
            RectTransform rect = (RectTransform)coverObject.transform;
            rect.sizeDelta = new Vector2(COVER_CANVAS_SIZE, COVER_CANVAS_SIZE);
            rect.localScale = Vector3.one * COVER_SCALE;
            rect.localPosition = new Vector3(0f, 0f, COVER_DISTANCE);

            Canvas canvas = coverObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = head.GetComponent<Camera>();
            canvas.sortingOrder = COVER_SORTING_ORDER;

            GameObject imageObject = new GameObject(COVER_IMAGE_NAME, typeof(RectTransform), typeof(Image));
            imageObject.transform.SetParent(coverObject.transform, false);
            RectTransform imageRect = (RectTransform)imageObject.transform;
            imageRect.anchorMin = Vector2.zero;
            imageRect.anchorMax = Vector2.one;
            imageRect.offsetMin = Vector2.zero;
            imageRect.offsetMax = Vector2.zero;
            Image image = imageObject.GetComponent<Image>();
            image.color = Color.black;
            image.raycastTarget = false;

            SerializedObject serialized = new SerializedObject(coverObject.GetComponent<VrLoadingCover>());
            serialized.FindProperty("rigRoot").objectReferenceValue = xrOrigin;
            serialized.FindProperty("cover").objectReferenceValue = coverObject.GetComponent<CanvasGroup>();
            serialized.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contents, PLAYER_PREFAB_PATH);
            return null;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static string BuildTeleportPad()
    {
        Material normalMaterial = AssetDatabase.LoadAssetAtPath<Material>(PAD_MATERIAL_PATH);
        if (normalMaterial == null)
        {
            return $"{PAD_MATERIAL_PATH} not found.";
        }

        Material hoverMaterial = LoadOrCreateHoverMaterial(normalMaterial);
        GameObject contents = PrefabUtility.LoadPrefabContents(PAD_PREFAB_PATH);
        try
        {
            XRBaseInteractable anchor = contents.GetComponentInChildren<XRBaseInteractable>(true);
            MeshRenderer padRenderer = FindRendererUsing(contents, normalMaterial);
            Transform affordance = FindDeep(contents.transform, AFFORDANCE_NAME);
            if (anchor == null || padRenderer == null)
            {
                return $"Teleportation Anchor or a renderer using {normalMaterial.name} not found in {PAD_PREFAB_PATH}.";
            }

            TeleportPadHighlight highlight = contents.GetComponent<TeleportPadHighlight>();
            if (highlight == null)
            {
                highlight = contents.AddComponent<TeleportPadHighlight>();
            }

            SerializedObject serialized = new SerializedObject(highlight);
            serialized.FindProperty("anchor").objectReferenceValue = anchor;
            serialized.FindProperty("padRenderer").objectReferenceValue = padRenderer;
            serialized.FindProperty("normalMaterial").objectReferenceValue = normalMaterial;
            serialized.FindProperty("hoverMaterial").objectReferenceValue = hoverMaterial;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            // Be dep sat dat: bong gan nhu khong thay nhung van phai ve them 110 lan vao shadow map
            padRenderer.shadowCastingMode = ShadowCastingMode.Off;
            // Chi tat, khong xoa: bat lai object nay (va bo TeleportPadHighlight) la ve nhu cu
            if (affordance != null)
            {
                affordance.gameObject.SetActive(false);
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PAD_PREFAB_PATH);
            return null;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static Material LoadOrCreateHoverMaterial(Material source)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(PAD_HOVER_MATERIAL_PATH);
        if (material != null)
        {
            return material;
        }

        material = new Material(source) { color = HOVER_COLOR };
        AssetDatabase.CreateAsset(material, PAD_HOVER_MATERIAL_PATH);
        return material;
    }

    private static MeshRenderer FindRendererUsing(GameObject root, Material material)
    {
        foreach (MeshRenderer meshRenderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (meshRenderer.sharedMaterial == material)
            {
                return meshRenderer;
            }
        }

        return null;
    }

    private static Transform FindDeep(Transform root, string objectName)
    {
        if (root.name == objectName)
        {
            return root;
        }

        foreach (Transform child in root)
        {
            Transform found = FindDeep(child, objectName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }
}
