using UnityEngine;

// Tieng may lap vo han, pitch/volume theo toc do that cua xe + bu them khi dang tang toc (dap ga) -> phanh vao cua thi ha ga.
// Do toc do tu chuyen dong cua transform nen khong phu thuoc script di chuyen nao
public class VehicleEngineAudio : MonoBehaviour
{
    // Xe nhay xa hon muc nay trong 1 frame la dich chuyen tuc thoi (luc vao duong), khong tinh la toc do
    private const float TELEPORT_DISTANCE = 5f;
    private const float MIN_DELTA_TIME = 0.0001f;
    private const float MIN_SPEED_RANGE = 0.1f;

    [Tooltip("AudioSource tren xe: clip tieng may dang loop (khong co doan tang/giam ga trong file)")]
    [SerializeField] private AudioSource engineSource;
    [Tooltip("Toc do (m/s) ung voi tieng may cao nhat. Nen bang Max Speed cua VehicleShuttle")]
    [SerializeField] private float speedForMaxPitch = 8f;
    [Tooltip("Pitch khi xe dung yen / ra-lang-ti")]
    [SerializeField] private float idlePitch = 0.8f;
    [Tooltip("Pitch khi chay toi da")]
    [SerializeField] private float maxPitch = 1.6f;
    [Tooltip("Am luong khi dung yen")]
    [Range(0f, 1f)]
    [SerializeField] private float idleVolume = 0.4f;
    [Tooltip("Am luong khi chay toi da")]
    [Range(0f, 1f)]
    [SerializeField] private float maxVolume = 0.9f;
    [Tooltip("Gia toc (m/s2) coi la dap het ga. Bang Acceleration cua VehicleShuttle")]
    [SerializeField] private float accelerationForFullThrottle = 2.5f;
    [Tooltip("Pitch cong them khi dap het ga")]
    [SerializeField] private float throttlePitchBoost = 0.15f;
    [Tooltip("Am luong cong them khi dap het ga")]
    [Range(0f, 1f)]
    [SerializeField] private float throttleVolumeBoost = 0.1f;
    [Tooltip("Do nhay doi tieng (1/s). Cang nho tieng may len xuong cang muot nhung tre")]
    [SerializeField] private float response = 6f;

    private Vector3 lastPosition;
    private float smoothedSpeed;
    private float smoothedThrottle;

    void Awake()
    {
        if (engineSource == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VehicleEngineAudio)} on '{name}' needs Engine Source assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        engineSource.loop = true;
        engineSource.pitch = idlePitch;
        engineSource.volume = idleVolume;
        lastPosition = transform.position;
    }

    void OnEnable()
    {
        if (engineSource == null)
        {
            return;
        }

        engineSource.Play();
    }

    void OnDisable()
    {
        if (engineSource == null)
        {
            return;
        }

        engineSource.Stop();
    }

    // LateUpdate: doc vi tri sau khi VehicleShuttle / Rigidbody interpolation da dat xe trong frame
    void LateUpdate()
    {
        float deltaTime = Mathf.Max(MIN_DELTA_TIME, Time.deltaTime);
        Vector3 delta = transform.position - lastPosition;
        lastPosition = transform.position;
        if (delta.sqrMagnitude > TELEPORT_DISTANCE * TELEPORT_DISTANCE)
        {
            return;
        }

        float blend = 1f - Mathf.Exp(-response * deltaTime);
        float previousSpeed = smoothedSpeed;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, delta.magnitude / deltaTime, blend);
        // Chi tang toc moi la dap ga; phanh thi throttle ve 0 -> tieng may tu ha xuong
        float acceleration = (smoothedSpeed - previousSpeed) / deltaTime;
        float targetThrottle = Mathf.Clamp01(acceleration / Mathf.Max(MIN_SPEED_RANGE, accelerationForFullThrottle));
        smoothedThrottle = Mathf.Lerp(smoothedThrottle, targetThrottle, blend);

        float speed01 = Mathf.Clamp01(smoothedSpeed / Mathf.Max(MIN_SPEED_RANGE, speedForMaxPitch));
        engineSource.pitch = Mathf.Lerp(idlePitch, maxPitch, speed01) + throttlePitchBoost * smoothedThrottle;
        engineSource.volume = Mathf.Clamp01(Mathf.Lerp(idleVolume, maxVolume, speed01) + throttleVolumeBoost * smoothedThrottle);
    }
}
