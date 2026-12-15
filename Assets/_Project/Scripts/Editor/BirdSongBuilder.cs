using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Dung tieng chim hot mot cham: lay het AudioClip trong Audio/Birds, chinh import cho am thanh 3D ngan,
// dat N diem phat rai 2 vong quanh giua map (BG), moi diem nam tren be mat cao nhat o do (ngon cay / mai nha / mat dat),
// roi gan san vao BirdSongPlayer. Chay lai = dung lai tu dau
public static class BirdSongBuilder
{
    private const string MENU_BUILD = "Tools/Test3D/Build Bird Songs";
    private const string DIALOG_TITLE = "Bird Songs";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[BirdSongBuilder]";
    private const string AUDIO_FOLDER_PARENT = "Assets/_Project/Audio";
    private const string CLIPS_FOLDER_NAME = "Birds";
    private const string CLIPS_FOLDER = "Assets/_Project/Audio/Birds";
    private const string CLIP_SEARCH_FILTER = "t:AudioClip";
    private const string MAP_ROOT_NAME = "BG";
    private const string SONGS_ROOT_NAME = "BirdSongs";
    private const string EMITTER_NAME_FORMAT = "BirdSong_{0:00}";
    private const string UNDO_BUILD = "Build Bird Songs";
    private const string SOURCES_PROPERTY = "sources";
    private const string CLIPS_PROPERTY = "clips";

    private const int EMITTER_COUNT = 6;
    // 2 vong xen ke (gan / xa giua map) de nguoi choi o dau cung co cho hot gan
    private const float INNER_RING_RATIO = 0.25f;
    private const float OUTER_RING_RATIO = 0.5f;
    // Treo diem phat cao hon be mat mot chut: tieng chim tu tren cay / mai vong xuong
    private const float EMITTER_HEIGHT_ABOVE_SURFACE = 1f;
    private const float RAY_START_ABOVE = 1f;
    private const float RAY_EXTRA_LENGTH = 2f;
    // Nghe ro trong ~4 m, nho dan toi im han o 50 m
    private const float MIN_HEARING_DISTANCE = 4f;
    private const float MAX_HEARING_DISTANCE = 50f;
    private const float FULLY_3D = 1f;

    [MenuItem(MENU_BUILD)]
    private static void Build()
    {
        GameObject mapRoot = FindRoot(SceneManager.GetActiveScene(), MAP_ROOT_NAME);
        if (mapRoot == null)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"Open the Gameplay scene first (no root object named '{MAP_ROOT_NAME}').", DIALOG_OK);
            return;
        }

        if (!AssetDatabase.IsValidFolder(CLIPS_FOLDER))
        {
            AssetDatabase.CreateFolder(AUDIO_FOLDER_PARENT, CLIPS_FOLDER_NAME);
        }

        List<AudioClip> clips = LoadAndConfigureClips();
        if (clips.Count == 0)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE,
                $"No audio found. Put 2-4 short bird chirp files (.mp3 / .wav) into '{CLIPS_FOLDER}', then run this again.", DIALOG_OK);
            return;
        }

        BirdSongPlayer player = BuildInScene(mapRoot, clips);
        Selection.activeGameObject = player.gameObject;
        Debug.Log($"{LOG_PREFIX} Built '{SONGS_ROOT_NAME}' with {EMITTER_COUNT} emitters and {clips.Count} clips.");
        EditorUtility.DisplayDialog(DIALOG_TITLE,
            $"Created '{SONGS_ROOT_NAME}' with {EMITTER_COUNT} song spots and {clips.Count} clips.\n" +
            "Move the BirdSong_xx objects onto trees if you like, then Ctrl+S to save the scene.",
            DIALOG_OK);
    }

    // Tieng ngan + 3D: mono (am thanh 3D tu tron ve mono, stereo chi ton bo nho), giai nen san de phat tuc thi
    private static List<AudioClip> LoadAndConfigureClips()
    {
        List<AudioClip> clips = new List<AudioClip>();
        foreach (string guid in AssetDatabase.FindAssets(CLIP_SEARCH_FILTER, new[] { CLIPS_FOLDER }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            AudioImporter importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer != null)
            {
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                bool changed = !importer.forceToMono || settings.loadType != AudioClipLoadType.DecompressOnLoad || !settings.preloadAudioData;
                if (changed)
                {
                    importer.forceToMono = true;
                    settings.loadType = AudioClipLoadType.DecompressOnLoad;
                    // Nap cung scene: lan hot dau khong phai doc file luc dang choi
                    settings.preloadAudioData = true;
                    importer.defaultSampleSettings = settings;
                    importer.SaveAndReimport();
                }
            }

            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip != null)
            {
                clips.Add(clip);
            }
        }

        return clips;
    }

    private static BirdSongPlayer BuildInScene(GameObject mapRoot, List<AudioClip> clips)
    {
        Scene scene = mapRoot.scene;
        Bounds mapBounds = CalculateRendererBounds(mapRoot);
        HashSet<Collider> mapColliders = new HashSet<Collider>(mapRoot.GetComponentsInChildren<Collider>());
        Physics.SyncTransforms();

        Undo.SetCurrentGroupName(UNDO_BUILD);
        int undoGroup = Undo.GetCurrentGroup();
        GameObject root = FindRoot(scene, SONGS_ROOT_NAME);
        if (root == null)
        {
            root = new GameObject(SONGS_ROOT_NAME);
            SceneManager.MoveGameObjectToScene(root, scene);
            Undo.RegisterCreatedObjectUndo(root, UNDO_BUILD);
        }

        Undo.RecordObject(root.transform, UNDO_BUILD);
        root.transform.SetPositionAndRotation(new Vector3(mapBounds.center.x, mapBounds.min.y, mapBounds.center.z), Quaternion.identity);
        for (int i = root.transform.childCount - 1; i >= 0; i--)
        {
            Undo.DestroyObjectImmediate(root.transform.GetChild(i).gameObject);
        }

        BirdSongPlayer player = root.GetComponent<BirdSongPlayer>();
        if (player == null)
        {
            player = Undo.AddComponent<BirdSongPlayer>(root);
        }

        float halfShortSide = Mathf.Min(mapBounds.size.x, mapBounds.size.z) * 0.5f;
        List<AudioSource> sources = new List<AudioSource>();
        for (int i = 0; i < EMITTER_COUNT; i++)
        {
            float angle = i * Mathf.PI * 2f / EMITTER_COUNT;
            float radius = halfShortSide * (i % 2 == 0 ? INNER_RING_RATIO : OUTER_RING_RATIO);
            Vector3 flat = new Vector3(mapBounds.center.x + Mathf.Cos(angle) * radius, 0f, mapBounds.center.z + Mathf.Sin(angle) * radius);
            float surfaceY = FindTopSurfaceY(flat, mapBounds, mapColliders);

            GameObject emitter = new GameObject(string.Format(EMITTER_NAME_FORMAT, i + 1));
            emitter.transform.SetParent(root.transform, false);
            emitter.transform.position = new Vector3(flat.x, surfaceY + EMITTER_HEIGHT_ABOVE_SURFACE, flat.z);
            Undo.RegisterCreatedObjectUndo(emitter, UNDO_BUILD);
            sources.Add(ConfigureSource(emitter.AddComponent<AudioSource>()));
        }

        SerializedObject serializedPlayer = new SerializedObject(player);
        AssignArray(serializedPlayer.FindProperty(SOURCES_PROPERTY), sources);
        AssignArray(serializedPlayer.FindProperty(CLIPS_PROPERTY), clips);
        serializedPlayer.ApplyModifiedProperties();

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(scene);
        return player;
    }

    private static AudioSource ConfigureSource(AudioSource source)
    {
        source.playOnAwake = false;
        source.loop = false;
        source.spatialBlend = FULLY_3D;
        source.rolloffMode = AudioRolloffMode.Logarithmic;
        source.minDistance = MIN_HEARING_DISTANCE;
        source.maxDistance = MAX_HEARING_DISTANCE;
        // Chim dung yen: tat doppler de nguoi choi chay qua khong lam meo tieng
        source.dopplerLevel = 0f;
        return source;
    }

    // Be mat cao nhat cua map tai diem do (ngon cay, mai nha hoac mat dat); khong cham gi thi lay day map
    private static float FindTopSurfaceY(Vector3 flat, Bounds mapBounds, HashSet<Collider> mapColliders)
    {
        Vector3 origin = new Vector3(flat.x, mapBounds.max.y + RAY_START_ABOVE, flat.z);
        float length = mapBounds.size.y + RAY_START_ABOVE + RAY_EXTRA_LENGTH;
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, length, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        float surfaceY = mapBounds.min.y;
        foreach (RaycastHit hit in hits)
        {
            if (mapColliders.Contains(hit.collider) && hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                surfaceY = hit.point.y;
            }
        }

        return surfaceY;
    }

    private static void AssignArray<T>(SerializedProperty property, List<T> values) where T : Object
    {
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }

    private static Bounds CalculateRendererBounds(GameObject root)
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
