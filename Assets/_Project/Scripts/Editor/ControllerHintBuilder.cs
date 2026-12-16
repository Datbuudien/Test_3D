using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

// Dung chu thich nut tay phai vao prefab NET_Player kieu demo: moi nhan co duong ke chi thang vao nut that tren model
// (Button_A, ThumbStick, Trigger cua model tay cam). Nhan la con cua Right Controller -> di theo tay.
// Khong GraphicRaycaster: tia laser xuyen qua. Chay lai = dung lai (xoa ban cu), khong sinh trung.
// Vi tri nhan chinh duoc trong prefab sau khi dung: keo object Callout_xx, duong ke tu noi theo
public static class ControllerHintBuilder
{
    private const string MENU_BUILD = "Tools/Test3D/Build Right Controller Hints";
    private const string DIALOG_TITLE = "Controller Hints";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[ControllerHintBuilder]";
    private const string PREFAB_PATH = "Assets/_Project/Prefabs/Characters/NET_Player.prefab";
    private const string XR_ORIGIN_NAME = "XR Origin (XR Rig)";
    private const string RIGHT_CONTROLLER_NAME = "Right Controller";
    private const string MAIN_CAMERA_NAME = "Main Camera";
    private const string OLD_HINTS_NAME = "RightHandHints";
    private const string GROUP_NAME = "RightHandCallouts";
    private const string CALLOUT_NAME_FORMAT = "Callout_{0}";
    private const string BACKGROUND_NAME = "Background";
    private const string TEXT_NAME = "Text";
    private const string LINE_MATERIAL_RESOURCE = "Sprites-Default.mat";
    private const string HEAD_PROPERTY = "head";
    private const string HAND_PROPERTY = "hand";
    private const string CALLOUTS_PROPERTY = "callouts";
    private const string MENU_PANEL_PROPERTY = "menuPanel";
    private const string TARGET_PROPERTY = "target";
    private const string LINE_PROPERTY = "line";
    private const string LABEL_GROUP_PROPERTY = "labelGroup";

    // 1 px canvas = 0.4 mm: nhan 1 dong cao ~2.8 cm, doc ro o tam tay
    private const float CANVAS_SCALE = 0.0004f;
    private const float LABEL_WIDTH = 340f;
    private const float LINE_HEIGHT = 50f;
    private const float LABEL_PADDING = 10f;
    private const float FONT_SIZE = 28f;
    private const float LINE_WIDTH = 0.0015f;
    private const int LINE_CAP_VERTICES = 2;
    // Duoi menu VR (32767): menu mo len van de len chu thich
    private const int SORTING_ORDER = 32000;
    private static readonly Color BACKGROUND_COLOR = new Color(0.05f, 0.07f, 0.1f, 0.85f);

    // Chu hien trong game: tieng Anh. Offset tinh trong khung Right Controller (x phai, y len, z huong tay chi), don vi m
    private static readonly CalloutSpec[] CALLOUTS =
    {
        new CalloutSpec("ThumbStick", "<b>Push forward</b>  Teleport\n<b>Rotate</b>  Choose facing", new Vector3(-0.08f, 0.06f, 0.01f)),
        new CalloutSpec("Button_A", "<b>A</b>  Menu", new Vector3(0.08f, 0.05f, -0.01f)),
        new CalloutSpec("Trigger", "<b>Trigger</b>  Press buttons", new Vector3(0.08f, -0.03f, 0.06f)),
    };

    public readonly struct CalloutSpec
    {
        public readonly string PartName;
        public readonly string Text;
        public readonly Vector3 Offset;

        public CalloutSpec(string partName, string text, Vector3 offset)
        {
            PartName = partName;
            Text = text;
            Offset = offset;
        }
    }

    [MenuItem(MENU_BUILD)]
    private static void Build()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PREFAB_PATH);
        try
        {
            Transform xrOrigin = FindDeep(contents.transform, XR_ORIGIN_NAME);
            Transform hand = xrOrigin != null ? FindDeep(xrOrigin, RIGHT_CONTROLLER_NAME) : null;
            Transform head = xrOrigin != null ? FindDeep(xrOrigin, MAIN_CAMERA_NAME) : null;
            if (hand == null || head == null)
            {
                EditorUtility.DisplayDialog(DIALOG_TITLE,
                    $"Could not find '{RIGHT_CONTROLLER_NAME}' and '{MAIN_CAMERA_NAME}' under '{XR_ORIGIN_NAME}' in {PREFAB_PATH}.",
                    DIALOG_OK);
                return;
            }

            DestroyChild(hand, OLD_HINTS_NAME);
            System.Collections.Generic.List<string> missing = new System.Collections.Generic.List<string>();
            int calloutCount = BuildGroup(hand, head, GROUP_NAME, CALLOUTS, contents.GetComponentInChildren<VrMenuPanel>(true), missing);
            PrefabUtility.SaveAsPrefabAsset(contents, PREFAB_PATH);

            string missingNote = missing.Count > 0 ? "\nMissing controller parts (skipped): " + string.Join(", ", missing) : string.Empty;
            Debug.Log($"{LOG_PREFIX} Built {calloutCount} callouts under '{RIGHT_CONTROLLER_NAME}'.{missingNote}");
            EditorUtility.DisplayDialog(DIALOG_TITLE,
                $"Added {calloutCount} button callouts to the right controller in NET_Player.{missingNote}\n" +
                "Move the Callout_xx objects in the prefab to adjust label positions; the lines follow.",
                DIALOG_OK);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // Dung chung cho ca 2 tay (tay trai: VrFlashlightBuilder). Xoa nhom cu cung ten roi dung lai, tra ve so chu thich
    public static int BuildGroup(Transform hand, Transform head, string groupName, CalloutSpec[] specs, VrMenuPanel menuPanel,
        System.Collections.Generic.List<string> missing)
    {
        DestroyChild(hand, groupName);
        GameObject group = new GameObject(groupName, typeof(ControllerHintPanel));
        group.transform.SetParent(hand, false);
        Material lineMaterial = AssetDatabase.GetBuiltinExtraResource<Material>(LINE_MATERIAL_RESOURCE);
        Camera headCamera = head.GetComponent<Camera>();

        System.Collections.Generic.List<ControllerCallout> callouts = new System.Collections.Generic.List<ControllerCallout>();
        foreach (CalloutSpec spec in specs)
        {
            // Model tay cam la prefab long trong rig (ten 'Right Controller Visual'): tim nut theo ten duoi ca tay
            Transform part = FindDeep(hand, spec.PartName);
            if (part == null)
            {
                missing.Add(spec.PartName);
                continue;
            }

            callouts.Add(CreateCallout(group.transform, hand, part, spec, headCamera, lineMaterial));
        }

        WireGroup(group.GetComponent<ControllerHintPanel>(), head, hand, callouts, menuPanel);
        return callouts.Count;
    }

    private static ControllerCallout CreateCallout(Transform group, Transform hand, Transform part, CalloutSpec spec, Camera headCamera, Material lineMaterial)
    {
        int lineCount = spec.Text.Split('\n').Length;
        GameObject callout = new GameObject(string.Format(CALLOUT_NAME_FORMAT, spec.PartName),
            typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup), typeof(LineRenderer), typeof(ControllerCallout));
        callout.transform.SetParent(group, false);
        callout.transform.localPosition = hand.InverseTransformPoint(part.position) + spec.Offset;

        RectTransform rect = (RectTransform)callout.transform;
        rect.sizeDelta = new Vector2(LABEL_WIDTH, LINE_HEIGHT * lineCount + LABEL_PADDING * 2f);
        rect.localScale = Vector3.one * CANVAS_SCALE;

        Canvas canvas = callout.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = headCamera;
        canvas.sortingOrder = SORTING_ORDER;

        CanvasGroup labelGroup = callout.GetComponent<CanvasGroup>();
        labelGroup.alpha = 0f;
        labelGroup.interactable = false;
        labelGroup.blocksRaycasts = false;

        LineRenderer line = callout.GetComponent<LineRenderer>();
        line.useWorldSpace = true;
        line.positionCount = 2;
        line.widthMultiplier = LINE_WIDTH;
        line.numCapVertices = LINE_CAP_VERTICES;
        line.sharedMaterial = lineMaterial;
        line.shadowCastingMode = ShadowCastingMode.Off;
        line.receiveShadows = false;
        line.enabled = false;

        CreateBackground(callout.transform);
        CreateText(callout.transform, spec.Text);

        ControllerCallout component = callout.GetComponent<ControllerCallout>();
        SerializedObject serialized = new SerializedObject(component);
        serialized.FindProperty(TARGET_PROPERTY).objectReferenceValue = part;
        serialized.FindProperty(LINE_PROPERTY).objectReferenceValue = line;
        serialized.FindProperty(LABEL_GROUP_PROPERTY).objectReferenceValue = labelGroup;
        serialized.ApplyModifiedPropertiesWithoutUndo();
        return component;
    }

    private static void CreateBackground(Transform parent)
    {
        GameObject background = new GameObject(BACKGROUND_NAME, typeof(RectTransform), typeof(Image));
        background.transform.SetParent(parent, false);
        Stretch((RectTransform)background.transform, 0f);
        Image image = background.GetComponent<Image>();
        image.color = BACKGROUND_COLOR;
        image.raycastTarget = false;
    }

    private static void CreateText(Transform parent, string content)
    {
        GameObject textObject = new GameObject(TEXT_NAME, typeof(RectTransform), typeof(TextMeshProUGUI));
        textObject.transform.SetParent(parent, false);
        Stretch((RectTransform)textObject.transform, LABEL_PADDING);
        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = FONT_SIZE;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.richText = true;
        text.raycastTarget = false;
    }

    private static void WireGroup(ControllerHintPanel panel, Transform head, Transform hand,
        System.Collections.Generic.List<ControllerCallout> callouts, VrMenuPanel menuPanel)
    {
        SerializedObject serialized = new SerializedObject(panel);
        serialized.FindProperty(HEAD_PROPERTY).objectReferenceValue = head;
        serialized.FindProperty(HAND_PROPERTY).objectReferenceValue = hand;
        serialized.FindProperty(MENU_PANEL_PROPERTY).objectReferenceValue = menuPanel;
        SerializedProperty array = serialized.FindProperty(CALLOUTS_PROPERTY);
        array.arraySize = callouts.Count;
        for (int i = 0; i < callouts.Count; i++)
        {
            array.GetArrayElementAtIndex(i).objectReferenceValue = callouts[i];
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void DestroyChild(Transform parent, string childName)
    {
        Transform child = parent.Find(childName);
        if (child != null)
        {
            Object.DestroyImmediate(child.gameObject);
        }
    }

    private static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    public static Transform FindDeep(Transform root, string objectName)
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
