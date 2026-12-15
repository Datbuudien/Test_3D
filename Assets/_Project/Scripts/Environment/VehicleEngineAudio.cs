using UnityEngine;

// Tieng may bam theo toc do that cua VehicleShuttle: duong thang chay deu -> tieng dung yen, phanh vao cua -> ha ga tram xuong,
// ra cua tang toc -> len ga. Xe chi chay 9-29 km/h nen giu nguyen 1 so, khong gia lap sang so
public class VehicleEngineAudio : MonoBehaviour
{
    private const float MIN_RANGE = 0.1f;

    [Header("References")]
    [Tooltip("Xe can phat tieng: lay toc do va gia toc chinh xac tu day")]
    [SerializeField] private VehicleShuttle vehicle;
    [Tooltip("AudioSource tren xe. Clip phai la loop GA DEU: trong file co doan len ga thi xe chay deu van nghe ru len xuong")]
    [SerializeField] private AudioSource engineSource;
    [Tooltip("AudioLowPassFilter nam cung object voi Engine Source")]
    [SerializeField] private AudioLowPassFilter engineFilter;

    [Header("Engine Speed")]
    [Tooltip("Toc do (m/s) ung voi Max Pitch. Bang Max Speed cua VehicleShuttle")]
    [SerializeField] private float speedForMaxPitch = 8f;
    [Tooltip("Pitch khi xe dung yen")]
    [SerializeField] private float idlePitch = 0.6f;
    [Tooltip("Pitch khi chay toi da")]
    [SerializeField] private float maxPitch = 1f;
    [Tooltip("Do nhay cua vong tua (1/s). Cang nho tieng may len xuong cang tu tu")]
    [SerializeField] private float pitchResponse = 5f;

    [Header("Throttle")]
    [Tooltip("Gia toc (m/s2) coi la dap het ga. Bang Acceleration cua VehicleShuttle")]
    [SerializeField] private float accelerationForFullThrottle = 2.5f;
    [Tooltip("Muc ga khi chay deu. Cang gan 1 thi tieng luc tang toc va luc chay deu cang giong nhau")]
    [Range(0f, 1f)]
    [SerializeField] private float cruiseThrottle = 0.6f;
    [Tooltip("Do nhay cua chan ga (1/s)")]
    [SerializeField] private float throttleResponse = 4f;

    [Header("Tone And Volume")]
    [Tooltip("Tan so loc (Hz) khi nha ga: thap = tieng tram, nghet")]
    [SerializeField] private float offThrottleCutoff = 600f;
    [Tooltip("Tan so loc (Hz) khi dap het ga: cao = tieng sang, gan")]
    [SerializeField] private float fullThrottleCutoff = 3000f;
    [Tooltip("Am luong khi xe dung yen")]
    [Range(0f, 1f)]
    [SerializeField] private float idleVolume = 0.45f;
    [Tooltip("Am luong khi chay toi da")]
    [Range(0f, 1f)]
    [SerializeField] private float maxVolume = 0.9f;
    [Tooltip("He so am luong khi nha ga hoan toan")]
    [Range(0f, 1f)]
    [SerializeField] private float offThrottleVolumeScale = 0.65f;

    private float smoothedSpeed01;
    private float smoothedThrottle;

    void Awake()
    {
        if (!HasValidSetup())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VehicleEngineAudio)} on '{name}' needs Vehicle, Engine Source and Engine Filter assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        engineSource.loop = true;
        ApplySound();
    }

    void OnEnable()
    {
        if (HasValidSetup())
        {
            engineSource.Play();
        }
    }

    void OnDisable()
    {
        if (engineSource != null)
        {
            engineSource.Stop();
        }
    }

    void Update()
    {
        vehicle.GetMotion(out float speed, out float acceleration);
        float targetSpeed01 = Mathf.Clamp01(speed / Mathf.Max(MIN_RANGE, speedForMaxPitch));
        // Tang toc -> len toi 1, chay deu -> cruiseThrottle, phanh -> ve 0
        float targetThrottle = Mathf.Clamp01(cruiseThrottle + acceleration / Mathf.Max(MIN_RANGE, accelerationForFullThrottle));
        smoothedSpeed01 = Mathf.Lerp(smoothedSpeed01, targetSpeed01, GetBlend(pitchResponse));
        smoothedThrottle = Mathf.Lerp(smoothedThrottle, targetThrottle, GetBlend(throttleResponse));
        ApplySound();
    }

    private bool HasValidSetup()
    {
        return vehicle != null && engineSource != null && engineFilter != null;
    }

    private void ApplySound()
    {
        engineSource.pitch = Mathf.Lerp(idlePitch, maxPitch, smoothedSpeed01);
        engineSource.volume = Mathf.Lerp(idleVolume, maxVolume, smoothedSpeed01) * Mathf.Lerp(offThrottleVolumeScale, 1f, smoothedThrottle);
        engineFilter.cutoffFrequency = Mathf.Lerp(offThrottleCutoff, fullThrottleCutoff, smoothedThrottle);
    }

    // He so noi suy khong phu thuoc FPS
    private static float GetBlend(float rate)
    {
        return 1f - Mathf.Exp(-rate * Time.deltaTime);
    }
}
