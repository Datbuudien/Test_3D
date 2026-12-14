using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Luc build, scene duoc mo voi day du LightingData nhu trong Editor -> RenderSettings.ambientProbe luc nay la dung.
// Ghi san vao TimeOfDayController de ban build khong phai doc probe trong Awake (luc do co the con la probe cua scene truoc).
// Chi sua ban sao scene dua vao build, scene goc tren dia khong doi.
public class TimeOfDayAmbientBaker : IProcessSceneWithReport
{
    private const float EMPTY_PROBE_EPSILON = 1e-6f;
    private const int SH_CHANNEL_COUNT = 3;
    private const int SH_COEFFICIENT_COUNT = 9;

    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        // OnProcessScene cung chay khi vao Play Mode: Editor van doc probe binh thuong, khong can ghi
        if (!BuildPipeline.isBuildingPlayer)
        {
            return;
        }

        SphericalHarmonicsL2 probe = RenderSettings.ambientProbe;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (TimeOfDayController controller in root.GetComponentsInChildren<TimeOfDayController>(true))
            {
                if (IsEmpty(probe))
                {
                    Debug.LogWarning($"{nameof(TimeOfDayAmbientBaker)}: ambient probe of scene '{scene.name}' is empty, '{controller.name}' will read it at runtime instead.", controller);
                    continue;
                }

                controller.StoreBakedAmbientProbe(probe);
            }
        }
    }

    private static bool IsEmpty(SphericalHarmonicsL2 probe)
    {
        for (int channel = 0; channel < SH_CHANNEL_COUNT; channel++)
        {
            for (int coefficient = 0; coefficient < SH_COEFFICIENT_COUNT; coefficient++)
            {
                if (Mathf.Abs(probe[channel, coefficient]) > EMPTY_PROBE_EPSILON)
                {
                    return false;
                }
            }
        }

        return true;
    }
}
