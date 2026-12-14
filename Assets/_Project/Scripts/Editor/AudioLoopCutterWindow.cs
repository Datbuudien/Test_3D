using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

// Cat 1 doan cua AudioClip thanh file .wav lap lien mach (tieng may xe...). Giai ma bang chinh Unity -> khong can ffmpeg.
// Cho noi vong: dau doan tron dan voi phan am thanh NGAY SAU doan cat (equal-power) -> cuoi file chay sang dau file khong bi "tach"
public class AudioLoopCutterWindow : EditorWindow
{
    private const string MENU_OPEN = "Tools/Test3D/Audio Loop Cutter";
    private const string WINDOW_TITLE = "Audio Loop Cutter";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[AudioLoopCutter]";
    private const string OUTPUT_SUFFIX = "_loop";
    private const string WAV_EXTENSION = ".wav";
    private const float DEFAULT_LENGTH_SECONDS = 3f;
    private const float DEFAULT_CROSSFADE_SECONDS = 0.25f;
    private const float MIN_LENGTH_SECONDS = 0.1f;
    private const short PCM_FORMAT = 1;
    private const short BITS_PER_SAMPLE = 16;
    private const int BYTES_PER_SAMPLE = 2;
    private const int FMT_CHUNK_SIZE = 16;
    // Kich thuoc header RIFF tinh tu sau truong ChunkSize: "WAVE" + chunk fmt (8 + 16) + header chunk data (8)
    private const int RIFF_HEADER_REMAINDER = 36;

    [SerializeField] private AudioClip sourceClip;
    [SerializeField] private float startSeconds;
    [SerializeField] private float lengthSeconds = DEFAULT_LENGTH_SECONDS;
    [SerializeField] private float crossfadeSeconds = DEFAULT_CROSSFADE_SECONDS;

    [MenuItem(MENU_OPEN)]
    private static void Open()
    {
        AudioLoopCutterWindow window = GetWindow<AudioLoopCutterWindow>(WINDOW_TITLE);
        if (Selection.activeObject is AudioClip selectedClip)
        {
            window.sourceClip = selectedClip;
        }
    }

    void OnGUI()
    {
        sourceClip = (AudioClip)EditorGUILayout.ObjectField("Source Clip", sourceClip, typeof(AudioClip), false);
        startSeconds = Mathf.Max(0f, EditorGUILayout.FloatField("Start (s)", startSeconds));
        lengthSeconds = Mathf.Max(MIN_LENGTH_SECONDS, EditorGUILayout.FloatField("Length (s)", lengthSeconds));
        crossfadeSeconds = Mathf.Max(0f, EditorGUILayout.FloatField("Loop Crossfade (s)", crossfadeSeconds));
        if (sourceClip != null)
        {
            EditorGUILayout.HelpBox($"Source length: {sourceClip.length:0.00} s, {sourceClip.channels} channel(s), {sourceClip.frequency} Hz", MessageType.None);
        }

        using (new EditorGUI.DisabledScope(sourceClip == null))
        {
            if (GUILayout.Button("Create Loop"))
            {
                CreateLoop();
            }
        }
    }

    private void CreateLoop()
    {
        string sourcePath = AssetDatabase.GetAssetPath(sourceClip);
        AudioClip clip = LoadDecompressed(sourcePath);
        if (clip == null || !clip.LoadAudioData())
        {
            EditorUtility.DisplayDialog(WINDOW_TITLE, "Could not load the audio data of this clip.", DIALOG_OK);
            return;
        }

        int channels = clip.channels;
        int frequency = clip.frequency;
        int totalFrames = clip.samples;
        float[] source = new float[totalFrames * channels];
        if (!clip.GetData(source, 0))
        {
            EditorUtility.DisplayDialog(WINDOW_TITLE, "Unity could not decode this clip. Check its import settings.", DIALOG_OK);
            return;
        }

        int startFrame = Mathf.Clamp(Mathf.RoundToInt(startSeconds * frequency), 0, totalFrames - 1);
        int loopFrames = Mathf.Clamp(Mathf.RoundToInt(lengthSeconds * frequency), 1, totalFrames - startFrame);
        // Can am thanh SAU doan cat de tron vao dau: het file thi crossfade ngan lai
        int availableTail = totalFrames - startFrame - loopFrames;
        int fadeFrames = Mathf.Clamp(Mathf.RoundToInt(crossfadeSeconds * frequency), 0, Mathf.Min(loopFrames / 2, availableTail));

        float[] output = new float[loopFrames * channels];
        for (int frame = 0; frame < loopFrames; frame++)
        {
            float fadeIn = 1f;
            float fadeOut = 0f;
            if (frame < fadeFrames)
            {
                float t = (float)frame / fadeFrames;
                fadeIn = Mathf.Sin(t * Mathf.PI * 0.5f);
                fadeOut = Mathf.Cos(t * Mathf.PI * 0.5f);
            }

            for (int channel = 0; channel < channels; channel++)
            {
                float head = source[(startFrame + frame) * channels + channel];
                float tail = frame < fadeFrames ? source[(startFrame + loopFrames + frame) * channels + channel] : 0f;
                output[frame * channels + channel] = head * fadeIn + tail * fadeOut;
            }
        }

        string outputPath = Path.Combine(Path.GetDirectoryName(sourcePath), Path.GetFileNameWithoutExtension(sourcePath) + OUTPUT_SUFFIX + WAV_EXTENSION).Replace('\\', '/');
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        WriteWav(Path.Combine(projectRoot, outputPath), output, channels, frequency);
        AssetDatabase.ImportAsset(outputPath);
        AudioClip result = AssetDatabase.LoadAssetAtPath<AudioClip>(outputPath);
        Selection.activeObject = result;
        EditorGUIUtility.PingObject(result);

        string summary = $"Created {outputPath}\n{(float)loopFrames / frequency:0.00} s, crossfade {(float)fadeFrames / frequency:0.00} s.";
        Debug.Log($"{LOG_PREFIX} {summary.Replace('\n', ' ')}", result);
        EditorUtility.DisplayDialog(WINDOW_TITLE, summary, DIALOG_OK);
    }

    // GetData chi doc duoc clip Decompress On Load; clip nen/streaming thi doi import setting roi nap lai
    private static AudioClip LoadDecompressed(string assetPath)
    {
        AudioImporter importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
        if (importer == null)
        {
            return null;
        }

        AudioImporterSampleSettings settings = importer.defaultSampleSettings;
        if (settings.loadType != AudioClipLoadType.DecompressOnLoad)
        {
            settings.loadType = AudioClipLoadType.DecompressOnLoad;
            importer.defaultSampleSettings = settings;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
    }

    private static void WriteWav(string fullPath, float[] samples, int channels, int frequency)
    {
        int dataSize = samples.Length * BYTES_PER_SAMPLE;
        using (FileStream stream = new FileStream(fullPath, FileMode.Create))
        using (BinaryWriter writer = new BinaryWriter(stream))
        {
            writer.Write(Encoding.ASCII.GetBytes("RIFF"));
            writer.Write(RIFF_HEADER_REMAINDER + dataSize);
            writer.Write(Encoding.ASCII.GetBytes("WAVE"));
            writer.Write(Encoding.ASCII.GetBytes("fmt "));
            writer.Write(FMT_CHUNK_SIZE);
            writer.Write(PCM_FORMAT);
            writer.Write((short)channels);
            writer.Write(frequency);
            writer.Write(frequency * channels * BYTES_PER_SAMPLE);
            writer.Write((short)(channels * BYTES_PER_SAMPLE));
            writer.Write(BITS_PER_SAMPLE);
            writer.Write(Encoding.ASCII.GetBytes("data"));
            writer.Write(dataSize);
            for (int i = 0; i < samples.Length; i++)
            {
                writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * short.MaxValue));
            }
        }
    }
}
