using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Gan den pin vao tay trai trong prefab NET_Player: than den + luong sang + Spot Light duoi Left Controller,
// VrFlashlight (TAT san) tren goc, noi vao VrRigController, va chu thich nut X. Chay lai = dung lai, khong sinh trung
public static class VrFlashlightBuilder
{
    private const string PREFAB_PATH = "Assets/_Project/Prefabs/Characters/NET_Player.prefab";
    private const string MESH_FOLDER = "Assets/_Project/Models/Characters/Flashlight";
    private const string MATERIAL_FOLDER = "Assets/_Project/Materials/Characters/Flashlight";
    private const string BODY_SHADER = "Universal Render Pipeline/Simple Lit";
    private const string BEAM_SHADER = "Test3D/Player/Flashlight Beam";
    private const string XR_ORIGIN_NAME = "XR Origin (XR Rig)";
    private const string LEFT_CONTROLLER_NAME = "Left Controller";
    private const string MAIN_CAMERA_NAME = "Main Camera";
    private const string ROOT_NAME = "Flashlight";
    private const string HAND_ANCHOR_NAME = "BeamAnchor";
    private const string HEAD_ANCHOR_NAME = "FlashlightHeadAnchor";
    private const string BEAM_NAME = "FlashlightBeam";
    private const string HINT_GROUP_NAME = "LeftHandCallouts";

    private const float BEAM_INTENSITY = 110f;
    private const float BEAM_RANGE = 30f;
    private const float BEAM_ANGLE = 50f;
    private const float BEAM_INNER_ANGLE = 18f;

    // Kich thuoc den pin (m), truc z huong ra truoc, goc = duoi than
    private const float BODY_LENGTH = 0.1f;
    private const float HEAD_LENGTH = 0.035f;
    private const float BODY_RADIUS = 0.013f;
    private const float HEAD_RADIUS = 0.021f;
    private const int SIDES = 16;
    private const float CONE_LENGTH = 4f;
    private const float CONE_END_RADIUS = 0.75f;
    private const int CONE_RINGS = 6;
    private const float CONE_BRIGHTNESS = 0.1f;
    private const float LENS_BRIGHTNESS = 1f;

    private static readonly Vector3 HAND_OFFSET = new Vector3(0f, -0.013f, -0.028f);
    // Khong co tay cam: chieu tu ngang vai trai, lech khoi mat de con thay bong va khoi
    private static readonly Vector3 HEAD_OFFSET = new Vector3(-0.15f, -0.2f, 0.1f);
    private static readonly Color BODY_COLOR = new Color(0.2f, 0.21f, 0.22f);
    private static readonly Color BEAM_COLOR = new Color(1f, 0.96f, 0.88f);

    // Model tay trai dung chung voi tay phai: nut X co ten Button_A. Chu hien trong game: tieng Anh
    private static readonly ControllerHintBuilder.CalloutSpec[] CALLOUTS =
    {
        new ControllerHintBuilder.CalloutSpec("Button_A", "<b>X</b>  Flashlight", new Vector3(-0.08f, 0.05f, -0.01f)),
    };

    public static string Build()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PREFAB_PATH);
        try
        {
            Transform xrOrigin = ControllerHintBuilder.FindDeep(contents.transform, XR_ORIGIN_NAME);
            Transform hand = xrOrigin != null ? ControllerHintBuilder.FindDeep(xrOrigin, LEFT_CONTROLLER_NAME) : null;
            Transform head = xrOrigin != null ? ControllerHintBuilder.FindDeep(xrOrigin, MAIN_CAMERA_NAME) : null;
            VrRigController rig = contents.GetComponentInChildren<VrRigController>(true);
            InputReader inputReader = contents.GetComponentInChildren<InputReader>(true);
            if (hand == null || head == null || rig == null || inputReader == null)
            {
                return $"skipped, '{LEFT_CONTROLLER_NAME}', '{MAIN_CAMERA_NAME}', VrRigController or InputReader missing in NET_Player.";
            }

            // Ban dau tien dat den thang duoi Left Controller
            DestroyChild(hand, BEAM_NAME);
            DestroyChild(hand, ROOT_NAME);
            DestroyChild(head, HEAD_ANCHOR_NAME);

            Directory.CreateDirectory(MESH_FOLDER);
            Transform root = CreateChild(hand, ROOT_NAME, HAND_OFFSET);
            CreateRenderer(root, "Body", BuildBodyMesh(), LoadBodyMaterial());
            Transform handAnchor = CreateChild(root, HAND_ANCHOR_NAME, new Vector3(0f, 0f, BODY_LENGTH + HEAD_LENGTH));
            MeshRenderer beamGlow = CreateRenderer(handAnchor, "BeamGlow", BuildBeamMesh(),
                EnvironmentAssetUtility.LoadOrCreateMaterial($"{MATERIAL_FOLDER}/M_FlashlightBeam.mat", BEAM_SHADER));
            beamGlow.enabled = false;
            Light beam = CreateBeam(handAnchor);
            Transform headAnchor = CreateChild(head, HEAD_ANCHOR_NAME, HEAD_OFFSET);

            VrFlashlight flashlight = rig.GetComponent<VrFlashlight>();
            if (flashlight == null)
            {
                flashlight = rig.gameObject.AddComponent<VrFlashlight>();
            }

            flashlight.enabled = false;
            SerializedObject serializedFlashlight = new SerializedObject(flashlight);
            serializedFlashlight.FindProperty("inputReader").objectReferenceValue = inputReader;
            serializedFlashlight.FindProperty("beam").objectReferenceValue = beam;
            serializedFlashlight.FindProperty("beamGlow").objectReferenceValue = beamGlow;
            serializedFlashlight.FindProperty("handAnchor").objectReferenceValue = handAnchor;
            serializedFlashlight.FindProperty("headAnchor").objectReferenceValue = headAnchor;
            serializedFlashlight.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject serializedRig = new SerializedObject(rig);
            serializedRig.FindProperty("flashlight").objectReferenceValue = flashlight;
            serializedRig.ApplyModifiedPropertiesWithoutUndo();

            List<string> missing = new List<string>();
            ControllerHintBuilder.BuildGroup(hand, head, HINT_GROUP_NAME, CALLOUTS, contents.GetComponentInChildren<VrMenuPanel>(true), missing);
            PrefabUtility.SaveAsPrefabAsset(contents, PREFAB_PATH);
            string hintNote = missing.Count > 0 ? " (no hint label: button model not found)" : string.Empty;
            return $"left hand, on by itself at night, X button (L key on PC) to switch{hintNote}.";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static Mesh BuildBodyMesh()
    {
        Vector3 neck = new Vector3(0f, 0f, BODY_LENGTH);
        ProceduralMeshBuilder body = new ProceduralMeshBuilder();
        body.AddCylinder(neck, Vector3.zero, BODY_RADIUS, BODY_RADIUS, SIDES);
        body.AddCylinder(neck + Vector3.forward * HEAD_LENGTH, neck - Vector3.forward * 0.005f, HEAD_RADIUS, BODY_RADIUS, SIDES);
        // Cong tac tren lung den
        body.AddBox(new Vector3(0f, BODY_RADIUS, BODY_LENGTH * 0.7f), new Vector3(0.008f, 0.005f, 0.016f), Quaternion.identity);
        Mesh mesh = MeshReductionUtility.LoadOrCreateEmptyMesh($"{MESH_FOLDER}/Flashlight_Body.asset");
        body.FillSolid(mesh);
        MeshReductionUtility.SaveMesh(mesh);
        return mesh;
    }

    // Non sang mo dan ve phia truoc + mat kinh tron o goc, chung 1 luoi de chi ton 1 lan ve
    private static Mesh BuildBeamMesh()
    {
        List<Vector3> vertices = new List<Vector3>();
        List<Vector3> normals = new List<Vector3>();
        List<Color> colors = new List<Color>();
        List<int> triangles = new List<int>();
        float slope = (CONE_END_RADIUS - HEAD_RADIUS) / CONE_LENGTH;
        for (int ring = 0; ring <= CONE_RINGS; ring++)
        {
            // Vong day hon o gan den, cho do sang doi nhanh nhat
            float along = Mathf.Pow((float)ring / CONE_RINGS, 2f);
            float fade = (1f - along) * (1f - along);
            for (int side = 0; side <= SIDES; side++)
            {
                float angle = side * Mathf.PI * 2f / SIDES;
                Vector3 outward = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                vertices.Add(outward * Mathf.Lerp(HEAD_RADIUS, CONE_END_RADIUS, along) + Vector3.forward * (along * CONE_LENGTH));
                normals.Add(new Vector3(outward.x, outward.y, -slope).normalized);
                colors.Add(Color.white * (CONE_BRIGHTNESS * fade));
                if (ring < CONE_RINGS && side < SIDES)
                {
                    int corner = ring * (SIDES + 1) + side;
                    int next = corner + SIDES + 1;
                    triangles.AddRange(new[] { corner, next, corner + 1, corner + 1, next, next + 1 });
                }
            }
        }

        int center = vertices.Count;
        vertices.Add(Vector3.zero);
        normals.Add(Vector3.forward);
        colors.Add(Color.white * LENS_BRIGHTNESS);
        for (int side = 0; side <= SIDES; side++)
        {
            float angle = side * Mathf.PI * 2f / SIDES;
            vertices.Add(new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * HEAD_RADIUS);
            normals.Add(Vector3.forward);
            colors.Add(Color.white * LENS_BRIGHTNESS);
            if (side < SIDES)
            {
                triangles.AddRange(new[] { center, center + 1 + side, center + 2 + side });
            }
        }

        Mesh mesh = MeshReductionUtility.LoadOrCreateEmptyMesh($"{MESH_FOLDER}/Flashlight_Beam.asset");
        mesh.SetVertices(vertices);
        mesh.SetNormals(normals);
        mesh.SetColors(colors);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
        MeshReductionUtility.SaveMesh(mesh);
        return mesh;
    }

    private static Material LoadBodyMaterial()
    {
        Material material = EnvironmentAssetUtility.LoadOrCreateMaterial($"{MATERIAL_FOLDER}/M_FlashlightBody.mat", BODY_SHADER);
        material.SetColor("_BaseColor", BODY_COLOR);
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Light CreateBeam(Transform anchor)
    {
        Light beam = CreateChild(anchor, BEAM_NAME, Vector3.zero).gameObject.AddComponent<Light>();
        beam.type = LightType.Spot;
        beam.color = BEAM_COLOR;
        beam.intensity = BEAM_INTENSITY;
        beam.range = BEAM_RANGE;
        beam.spotAngle = BEAM_ANGLE;
        beam.innerSpotAngle = BEAM_INNER_ANGLE;
        // Khong do bong: nhin tu mat gan nhu khong thay bong cua den minh cam, ma ton them 1 lan ve canh
        beam.shadows = LightShadows.None;
        beam.lightmapBakeType = LightmapBakeType.Realtime;
        beam.enabled = false;
        return beam;
    }

    private static MeshRenderer CreateRenderer(Transform parent, string objectName, Mesh mesh, Material material)
    {
        GameObject meshObject = CreateChild(parent, objectName, Vector3.zero).gameObject;
        meshObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer renderer = meshObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        return renderer;
    }

    private static Transform CreateChild(Transform parent, string objectName, Vector3 localPosition)
    {
        Transform child = new GameObject(objectName).transform;
        child.SetParent(parent, false);
        child.localPosition = localPosition;
        return child;
    }

    private static void DestroyChild(Transform parent, string childName)
    {
        Transform child = parent.Find(childName);
        if (child != null)
        {
            Object.DestroyImmediate(child.gameObject);
        }
    }
}
