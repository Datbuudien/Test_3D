using UnityEngine;

// Dan chim trang tri bay luon tren map. Moi con: vong tron quanh tam + troi lech bang Perlin noise + nhap nho len xuong,
// nghieng canh khi re. Vi tri la ham thuan theo thoi gian -> khong can trang thai, khong can dong bo mang (chi de nhin).
// Chim la object con gan tay vao mang birds; model ben trong phai quay mo ve +Z cua object chim.
public class BirdFlock : MonoBehaviour
{
    // Lay 2 diem phia truoc de suy ra huong bay va toc do re (giay)
    private const float LOOK_AHEAD_SECONDS = 0.1f;
    private const float NOISE_SEED_RANGE = 1000f;
    private const float NOISE_CENTER = 0.5f;
    private const float NOISE_TO_SIGNED = 2f;
    private const int ANIMATOR_BASE_LAYER = 0;
    // Hash 0 = giu state hien tai, chi doi thoi diem -> lech nhip vo canh giua cac con
    private const int CURRENT_STATE_HASH = 0;
#if UNITY_EDITOR
    private const int GIZMO_SEGMENTS = 48;
#endif

    [Tooltip("Cac con chim (object con). Mui chim phai quay ve truc Z xanh duong.")]
    [SerializeField] private Transform[] birds;
    [Tooltip("Animator vo canh cua tung con (khong bat buoc): moi con lech nhip va toc do vo canh mot chut.")]
    [SerializeField] private Animator[] wingAnimators;
    [Tooltip("So nay doi = doi kieu bay cua ca dan.")]
    [SerializeField] private int seed = 12345;
    [Tooltip("Ban kinh vong bay nho nhat / lon nhat quanh tam (m).")]
    [Min(1f)]
    [SerializeField] private float minRadius = 15f;
    [Min(1f)]
    [SerializeField] private float maxRadius = 35f;
    [Tooltip("Do cao bay so voi object nay (m).")]
    [SerializeField] private float minHeight = 12f;
    [SerializeField] private float maxHeight = 25f;
    [Tooltip("Toc do bay (m/s).")]
    [Min(0.1f)]
    [SerializeField] private float minSpeed = 5f;
    [Min(0.1f)]
    [SerializeField] private float maxSpeed = 9f;
    [Tooltip("Bay nguoc chieu kim dong ho (nhin tu tren xuong).")]
    [SerializeField] private bool counterClockwise = true;
    [Tooltip("Do troi lech khoi vong tron (m): lon = bay lang thang hon.")]
    [Min(0f)]
    [SerializeField] private float wanderAmplitude = 8f;
    [Tooltip("Toc do troi lech (lan/giay). Nho = luon dai, mem.")]
    [Min(0f)]
    [SerializeField] private float wanderFrequency = 0.05f;
    [Tooltip("Bien do nhap nho len xuong (m).")]
    [Min(0f)]
    [SerializeField] private float bobAmplitude = 1.5f;
    [Min(0f)]
    [SerializeField] private float bobFrequency = 0.2f;
    [Tooltip("Goc nghieng canh toi da khi re (do).")]
    [Range(0f, 80f)]
    [SerializeField] private float maxBankAngle = 35f;
    [Tooltip("Do nghieng theo toc do re: do nghieng / (do re moi giay).")]
    [Min(0f)]
    [SerializeField] private float bankPerTurnRate = 0.6f;
    [Tooltip("Lech toc do vo canh giua cac con (0.15 = +-15%).")]
    [Range(0f, 0.5f)]
    [SerializeField] private float flapSpeedJitter = 0.15f;

    private float[] radii;
    private float[] heights;
    private float[] angularSpeeds;
    private float[] phases;
    private float[] noiseSeedsX;
    private float[] noiseSeedsZ;
    private float[] bobPhases;

    void Awake()
    {
        if (birds == null || birds.Length == 0)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(BirdFlock)} on '{name}' needs the birds assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        BuildFlightParameters();
    }

    void Start()
    {
        DesyncWingAnimators();
    }

    void Update()
    {
        float time = Time.time;
        for (int i = 0; i < birds.Length; i++)
        {
            if (birds[i] == null)
            {
                continue;
            }

            Vector3 position = Evaluate(i, time);
            Vector3 ahead = Evaluate(i, time + LOOK_AHEAD_SECONDS);
            Vector3 further = Evaluate(i, time + LOOK_AHEAD_SECONDS * 2f);
            Vector3 forward = ahead - position;
            if (forward.sqrMagnitude <= Mathf.Epsilon)
            {
                continue;
            }

            // Re phai -> SignedAngle duong -> roll am = ha canh phai (nghieng vao phia trong vong re)
            float turnRate = Vector3.SignedAngle(Flatten(ahead - position), Flatten(further - ahead), Vector3.up) / LOOK_AHEAD_SECONDS;
            float roll = Mathf.Clamp(-turnRate * bankPerTurnRate, -maxBankAngle, maxBankAngle);
            Quaternion rotation = Quaternion.LookRotation(forward, Vector3.up) * Quaternion.Euler(0f, 0f, roll);
            birds[i].SetPositionAndRotation(position, rotation);
        }
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        maxRadius = Mathf.Max(maxRadius, minRadius);
        maxHeight = Mathf.Max(maxHeight, minHeight);
        maxSpeed = Mathf.Max(maxSpeed, minSpeed);
        if (Application.isPlaying && birds != null && birds.Length > 0)
        {
            BuildFlightParameters();
        }
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        DrawCircle(minRadius, minHeight);
        DrawCircle(maxRadius, maxHeight);
    }

    private void DrawCircle(float radius, float height)
    {
        Vector3 center = transform.position + Vector3.up * height;
        Vector3 previous = center + new Vector3(radius, 0f, 0f);
        for (int i = 1; i <= GIZMO_SEGMENTS; i++)
        {
            float angle = i * Mathf.PI * 2f / GIZMO_SEGMENTS;
            Vector3 next = center + new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);
            Gizmos.DrawLine(previous, next);
            previous = next;
        }
    }
#endif

    // Tham so rieng tung con lay tu seed co dinh -> moi lan chay dan chim bay giong nhau, chinh Inspector de thay ngay
    private void BuildFlightParameters()
    {
        int count = birds.Length;
        radii = new float[count];
        heights = new float[count];
        angularSpeeds = new float[count];
        phases = new float[count];
        noiseSeedsX = new float[count];
        noiseSeedsZ = new float[count];
        bobPhases = new float[count];

        System.Random random = new System.Random(seed);
        float direction = counterClockwise ? 1f : -1f;
        for (int i = 0; i < count; i++)
        {
            radii[i] = Lerp(random, minRadius, maxRadius);
            heights[i] = Lerp(random, minHeight, maxHeight);
            angularSpeeds[i] = direction * Lerp(random, minSpeed, maxSpeed) / radii[i];
            phases[i] = Lerp(random, 0f, Mathf.PI * 2f);
            noiseSeedsX[i] = Lerp(random, 0f, NOISE_SEED_RANGE);
            noiseSeedsZ[i] = Lerp(random, 0f, NOISE_SEED_RANGE);
            bobPhases[i] = Lerp(random, 0f, Mathf.PI * 2f);
        }
    }

    private void DesyncWingAnimators()
    {
        if (wingAnimators == null)
        {
            return;
        }

        System.Random random = new System.Random(seed);
        foreach (Animator animator in wingAnimators)
        {
            if (animator == null)
            {
                continue;
            }

            animator.speed = 1f + Lerp(random, -flapSpeedJitter, flapSpeedJitter);
            animator.Play(CURRENT_STATE_HASH, ANIMATOR_BASE_LAYER, (float)random.NextDouble());
        }
    }

    private Vector3 Evaluate(int index, float time)
    {
        float angle = phases[index] + angularSpeeds[index] * time;
        float radius = radii[index];
        Vector3 circle = new Vector3(Mathf.Cos(angle) * radius, 0f, Mathf.Sin(angle) * radius);

        float noiseTime = time * wanderFrequency;
        Vector3 wander = new Vector3(
            SignedNoise(noiseSeedsX[index], noiseTime),
            0f,
            SignedNoise(noiseSeedsZ[index], noiseTime)) * wanderAmplitude;

        float bob = Mathf.Sin(bobPhases[index] + time * bobFrequency * Mathf.PI * 2f) * bobAmplitude;
        return transform.position + circle + wander + Vector3.up * (heights[index] + bob);
    }

    private static float SignedNoise(float seedOffset, float time)
    {
        return (Mathf.PerlinNoise(seedOffset, time) - NOISE_CENTER) * NOISE_TO_SIGNED;
    }

    private static Vector3 Flatten(Vector3 vector)
    {
        return new Vector3(vector.x, 0f, vector.z);
    }

    private static float Lerp(System.Random random, float min, float max)
    {
        return Mathf.Lerp(min, max, (float)random.NextDouble());
    }
}
