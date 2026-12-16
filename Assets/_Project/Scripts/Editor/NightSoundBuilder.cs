using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

// Dat cac diem phat tieng de quanh map, gan san vao NightAmbientSound.
// Muon doi tieng khac: thay file Audio/Night/crickets_loop.wav (giu ten) hoac gan clip khac vao cac AudioSource
public static class NightSoundBuilder
{
    private const string ROOT_NAME = "NightSounds";
    private const string CLIP_PATH = "Assets/_Project/Audio/Night/crickets_loop.wav";
    private const float HEIGHT = 0.3f;
    private const float MIN_HEARING_DISTANCE = 5f;
    private const float MAX_HEARING_DISTANCE = 45f;

    // x, z: goc cay 2 ben, sat tuong rao phia sau, canh cong
    private static readonly Vector2[] SPOTS =
    {
        new Vector2(-40f, -9f), new Vector2(-8f, -9f), new Vector2(30f, 28f), new Vector2(16f, -44f), new Vector2(70f, -9f), new Vector2(110f, -9f),
    };

    public static string Build(Scene scene)
    {
        AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(CLIP_PATH);
        if (clip == null)
        {
            return $"skipped, '{CLIP_PATH}' not found.";
        }

        ConfigureClip();
        MapSurfaceProbe probe = new MapSurfaceProbe(scene);
        Transform root = EnvironmentAssetUtility.RecreateRoot(scene, ROOT_NAME);
        List<AudioSource> sources = new List<AudioSource>();
        for (int i = 0; i < SPOTS.Length; i++)
        {
            GameObject spot = new GameObject($"Crickets_{i + 1:00}");
            spot.transform.SetParent(root, false);
            spot.transform.position = probe.PlaceOnGround(SPOTS[i].x, SPOTS[i].y) + Vector3.up * HEIGHT;
            AudioSource source = spot.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 1f;
            source.dopplerLevel = 0f;
            source.minDistance = MIN_HEARING_DISTANCE;
            source.maxDistance = MAX_HEARING_DISTANCE;
            sources.Add(source);
        }

        SerializedObject sound = new SerializedObject(root.gameObject.AddComponent<NightAmbientSound>());
        EnvironmentAssetUtility.AssignArray(sound, "sources", sources);
        sound.ApplyModifiedPropertiesWithoutUndo();
        return $"{sources.Count} cricket spots.";
    }

    private static void ConfigureClip()
    {
        AudioImporter importer = (AudioImporter)AssetImporter.GetAtPath(CLIP_PATH);
        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        // 1 clip ngan nhung phat cung luc o nhieu cho: giai nen san 1 lan, khong giai nen rieng cho tung cho
        settings.loadType = AudioClipLoadType.DecompressOnLoad;
        settings.preloadAudioData = true;
        importer.forceToMono = true;
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
    }
}
