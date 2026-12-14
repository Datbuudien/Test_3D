using System;
using UnityEngine;
using UnityEngine.Rendering;

// Dat trong scene Gameplay. Nhan TimeOfDayRequestedEvent (menu VR) -> chuyen dan Directional Light (huong + do dai bong),
// mau/cuong do/do dam bong, ambient, phan chieu va bau troi procedural sang buoi moi. Chi doi tren may local, khong dong bo qua mang.
// Den phai de Realtime: den Baked/Mixed xoay luc chay thi bong khong doi theo.
// Skybox Material cua scene phai dung shader Test3D/Sky/Procedural Sky (M_SkyProcedural), shader khac thi phan troi bi bo qua.
public class TimeOfDayController : MonoBehaviour
{
    // Thu tu vong ngay theo enum TimeOfDay: Morning -> Noon -> Afternoon -> Night -> Morning
    private const int TIME_OF_DAY_COUNT = 4;
    private const int TWO_STEPS_AHEAD = 2;
    // Diem dau + toi da 1 buoi trung gian + diem cuoi
    private const int MAX_WAYPOINTS = 3;
    private const int SH_COEFFICIENT_COUNT = 9;
    private const int SH_CHANNEL_COUNT = 3;
    private const int BAKED_AMBIENT_LENGTH = SH_CHANNEL_COUNT * SH_COEFFICIENT_COUNT;

    private static readonly int ZENITH_COLOR_ID = Shader.PropertyToID("_ZenithColor");
    private static readonly int HORIZON_COLOR_ID = Shader.PropertyToID("_HorizonColor");
    private static readonly int GROUND_COLOR_ID = Shader.PropertyToID("_GroundColor");
    private static readonly int SUN_DIRECTION_ID = Shader.PropertyToID("_SunDirection");
    private static readonly int SUN_DISC_COLOR_ID = Shader.PropertyToID("_SunDiscColor");
    private static readonly int SUN_DISC_INTENSITY_ID = Shader.PropertyToID("_SunDiscIntensity");
    private static readonly int SUN_DISC_SIZE_ID = Shader.PropertyToID("_SunDiscSize");
    private static readonly int SUN_GLOW_COLOR_ID = Shader.PropertyToID("_SunGlowColor");
    private static readonly int SUN_GLOW_INTENSITY_ID = Shader.PropertyToID("_SunGlowIntensity");
    private static readonly int CLOUD_LIT_COLOR_ID = Shader.PropertyToID("_CloudLitColor");
    private static readonly int CLOUD_SHADE_COLOR_ID = Shader.PropertyToID("_CloudShadeColor");
    private static readonly int STAR_INTENSITY_ID = Shader.PropertyToID("_StarIntensity");

    // Mau tach rieng cuong do: SetColor doi gamma -> linear tung kenh, mau HDR > 1 se bi phong dai sai
    [Serializable]
    private struct SkyPreset
    {
        public Color zenithColor;
        public Color horizonColor;
        public Color groundColor;
        [Tooltip("Mau dia mat troi (ban dem = mat trang).")]
        public Color sunDiscColor;
        public float sunDiscIntensity;
        [Tooltip("Ban kinh dia mat troi/mat trang (do).")]
        public float sunDiscSize;
        [Tooltip("Quang sang quanh mat troi, cung lam vien may sang len.")]
        public Color sunGlowColor;
        public float sunGlowIntensity;
        public Color cloudLitColor;
        public Color cloudShadeColor;
        [Tooltip("Do sang cua sao. 0 = tat (ban ngay).")]
        public float starIntensity;

        public static SkyPreset Lerp(SkyPreset from, SkyPreset to, float t)
        {
            return new SkyPreset
            {
                zenithColor = Color.Lerp(from.zenithColor, to.zenithColor, t),
                horizonColor = Color.Lerp(from.horizonColor, to.horizonColor, t),
                groundColor = Color.Lerp(from.groundColor, to.groundColor, t),
                sunDiscColor = Color.Lerp(from.sunDiscColor, to.sunDiscColor, t),
                sunDiscIntensity = Mathf.Lerp(from.sunDiscIntensity, to.sunDiscIntensity, t),
                sunDiscSize = Mathf.Lerp(from.sunDiscSize, to.sunDiscSize, t),
                sunGlowColor = Color.Lerp(from.sunGlowColor, to.sunGlowColor, t),
                sunGlowIntensity = Mathf.Lerp(from.sunGlowIntensity, to.sunGlowIntensity, t),
                cloudLitColor = Color.Lerp(from.cloudLitColor, to.cloudLitColor, t),
                cloudShadeColor = Color.Lerp(from.cloudShadeColor, to.cloudShadeColor, t),
                starIntensity = Mathf.Lerp(from.starIntensity, to.starIntensity, t),
            };
        }
    }

    [Serializable]
    private struct LightingPreset
    {
        [Tooltip("Goc cao mat troi so voi mat dat (do). Thap = bong dai.")]
        public float sunElevation;
        [Tooltip("Huong mat troi quanh truc Y (do) = huong bong do.")]
        public float sunAzimuth;
        public Color sunColor;
        public float sunIntensity;
        [Tooltip("Do dam cua bong (0 = khong bong, 1 = den dac).")]
        [Range(0f, 1f)] public float shadowStrength;
        [Tooltip("Mau anh sang moi truong (nhan voi ambient goc da bake). Trang = giu nguyen.")]
        public Color ambientTint;
        [Tooltip("Do sang anh sang moi truong. 1 = nhu ban bake ban ngay.")]
        public float ambientIntensity;
        [Tooltip("Do manh phan chieu bau troi len vat the. Dem phai thap, khong vat bong loang se nhu tu phat sang.")]
        [Range(0f, 1f)] public float reflectionIntensity;
        public SkyPreset sky;

        public LightingPreset(float elevation, float azimuth, Color color, float intensity, float shadow,
            Color ambientColor, float ambient, float reflection, SkyPreset skyPreset)
        {
            sunElevation = elevation;
            sunAzimuth = azimuth;
            sunColor = color;
            sunIntensity = intensity;
            shadowStrength = shadow;
            ambientTint = ambientColor;
            ambientIntensity = ambient;
            reflectionIntensity = reflection;
            sky = skyPreset;
        }

        // LerpAngle cho huong: buoi ke nhau lech 90 do -> mat troi di duong ngan nhat, khong quay ca vong
        public static LightingPreset Lerp(LightingPreset from, LightingPreset to, float t)
        {
            return new LightingPreset(
                Mathf.Lerp(from.sunElevation, to.sunElevation, t),
                Mathf.LerpAngle(from.sunAzimuth, to.sunAzimuth, t),
                Color.Lerp(from.sunColor, to.sunColor, t),
                Mathf.Lerp(from.sunIntensity, to.sunIntensity, t),
                Mathf.Lerp(from.shadowStrength, to.shadowStrength, t),
                Color.Lerp(from.ambientTint, to.ambientTint, t),
                Mathf.Lerp(from.ambientIntensity, to.ambientIntensity, t),
                Mathf.Lerp(from.reflectionIntensity, to.reflectionIntensity, t),
                SkyPreset.Lerp(from.sky, to.sky, t));
        }
    }

    [SerializeField] private Light sun;
    [Tooltip("Buoi ap dung khi vao scene; menu VR to sang san o nay.")]
    [SerializeField] private TimeOfDay startTimeOfDay = TimeOfDay.Noon;
    [Tooltip("Thoi gian chuyen qua MOT buoi (giay). Cach 2 buoi (vd chieu -> sang qua toi) mat gap doi. 0 = doi ngay.")]
    [Min(0f)]
    [SerializeField] private float transitionDuration = 4f;
    // Noon = anh sang goc cua scene; sang/chieu lech +-90 do quanh truc Y de bong do ve hai phia nguoc nhau.
    // Dem: den chi con la anh trang xanh mo, dia mat troi thanh mat trang, sao hien; ambient + phan chieu gan nhu tat.
    // May ban ngay giu gan trang: Shade lech xa Lit thi long may day thanh dom xam.
    // Sang: pastel binh minh (den #FFE3B3, ambient #FAD0C4, chan troi #FFD3B6, quang #FFB74D, dia #FAD02E)
    [SerializeField] private LightingPreset morning = new LightingPreset(18f, -151.5f, new Color(1f, 0.89f, 0.702f), 1.35f, 0.85f,
        new Color(0.98f, 0.816f, 0.769f), 0.85f, 0.75f,
        new SkyPreset
        {
            zenithColor = new Color(0.42f, 0.62f, 0.88f),
            horizonColor = new Color(1f, 0.827f, 0.714f),
            groundColor = new Color(0.36f, 0.33f, 0.31f),
            sunDiscColor = new Color(0.98f, 0.816f, 0.18f),
            sunDiscIntensity = 6f,
            sunDiscSize = 1.6f,
            sunGlowColor = new Color(1f, 0.718f, 0.302f),
            sunGlowIntensity = 0.6f,
            cloudLitColor = new Color(1f, 0.97f, 0.94f),
            cloudShadeColor = new Color(0.94f, 0.92f, 0.92f),
            starIntensity = 0f,
        });
    [SerializeField] private LightingPreset noon = new LightingPreset(61.5f, -61.5f, new Color(1f, 0.965f, 0.918f), 2.1f, 1f,
        Color.white, 1.15f, 1f,
        new SkyPreset
        {
            zenithColor = new Color(0.16f, 0.4f, 0.82f),
            horizonColor = new Color(0.62f, 0.78f, 0.95f),
            groundColor = new Color(0.38f, 0.36f, 0.33f),
            sunDiscColor = new Color(1f, 0.97f, 0.92f),
            sunDiscIntensity = 10f,
            sunDiscSize = 1.3f,
            sunGlowColor = new Color(1f, 0.95f, 0.85f),
            sunGlowIntensity = 0.5f,
            cloudLitColor = Color.white,
            cloudShadeColor = new Color(0.95f, 0.96f, 0.98f),
            starIntensity = 0f,
        });
    // Chieu: vang nang am, khong do (den #FFCA7C, ambient #FFF6C9, chan troi #FFE3A3, quang #FFAB49, dia + may #FFFDE2).
    // Cam/do bao hoa + tonemapping ACES + Saturation cua Volume -> troi do nhu mau, nen giu tong vang nhat
    [SerializeField] private LightingPreset afternoon = new LightingPreset(25f, 28.5f, new Color(1f, 0.792f, 0.486f), 1.55f, 0.9f,
        new Color(1f, 0.965f, 0.788f), 0.8f, 0.7f,
        new SkyPreset
        {
            zenithColor = new Color(0.3f, 0.5f, 0.82f),
            horizonColor = new Color(1f, 0.89f, 0.639f),
            groundColor = new Color(0.34f, 0.31f, 0.27f),
            sunDiscColor = new Color(1f, 0.992f, 0.886f),
            sunDiscIntensity = 7f,
            sunDiscSize = 1.6f,
            sunGlowColor = new Color(1f, 0.671f, 0.286f),
            sunGlowIntensity = 0.6f,
            cloudLitColor = new Color(1f, 0.992f, 0.886f),
            cloudShadeColor = new Color(0.95f, 0.93f, 0.88f),
            starIntensity = 0f,
        });
    [SerializeField] private LightingPreset night = new LightingPreset(35f, 118.5f, new Color(0.6f, 0.7f, 1f), 0.12f, 0.5f,
        new Color(0.45f, 0.55f, 1f), 0.08f, 0.05f,
        new SkyPreset
        {
            zenithColor = new Color(0.01f, 0.015f, 0.035f),
            horizonColor = new Color(0.035f, 0.05f, 0.1f),
            groundColor = new Color(0.015f, 0.015f, 0.02f),
            sunDiscColor = new Color(0.85f, 0.9f, 1f),
            sunDiscIntensity = 1.5f,
            sunDiscSize = 1.1f,
            sunGlowColor = new Color(0.4f, 0.5f, 0.8f),
            sunGlowIntensity = 0.15f,
            cloudLitColor = new Color(0.14f, 0.16f, 0.22f),
            cloudShadeColor = new Color(0.04f, 0.05f, 0.07f),
            starIntensity = 1f,
        });
    // Ambient probe cua scene, TimeOfDayAmbientBaker ghi vao luc build (scene mo du LightingData nhu trong Editor).
    // Doc RenderSettings.ambientProbe trong Awake o ban build co the ra probe cua scene truoc / dang nap do
    // (Bootstrap -> ScenarioSetup -> Gameplay) -> mat trong bong ram mau sai theo huong be mat. Rong = Play trong Editor
    [HideInInspector]
    [SerializeField] private float[] bakedAmbientProbe;

    private readonly LightingPreset[] waypoints = new LightingPreset[MAX_WAYPOINTS];
    private Material skyboxInstance;
    // Ambient bake san cua scene; moi buoi chi nhan mau/do sang len ban nay.
    // Khong goi DynamicGI.UpdateEnvironment: no tinh lai bat dong bo -> anh sang nhay sang/toi lien tuc khi goi trong luc chuyen
    private SphericalHarmonicsL2 baseAmbientProbe;
    // Trang thai dang hien thi: doi buoi giua chung thi chuyen tiep tu day, khong giat ve preset cu
    private LightingPreset currentState;
    private int waypointCount;
    private float transitionElapsed;
    private float transitionTotalDuration;
    private bool isTransitioning;

    // Menu bat SAU khi TimeOfDayChangedEvent da phat (nhan vat spawn muon) thi doc o day (cung cach PlayerNetwork.Local)
    public static bool HasCurrent { get; private set; }
    public static TimeOfDay Current { get; private set; }

    // Enter Play Mode khong reload domain -> static con giu gia tri cua lan Play truoc
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        HasCurrent = false;
        Current = TimeOfDay.Noon;
    }

    void Awake()
    {
        if (sun == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(TimeOfDayController)} on '{name}' needs the Directional Light assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        baseAmbientProbe = HasBakedAmbientProbe() ? ReadBakedAmbientProbe() : RenderSettings.ambientProbe;
    }

    void OnEnable()
    {
        EventManager.SubscribeTo<TimeOfDayRequestedEvent>(OnTimeOfDayRequested);
    }

    void OnDisable()
    {
        EventManager.UnsubscribeFrom<TimeOfDayRequestedEvent>(OnTimeOfDayRequested);
    }

    void Start()
    {
        Apply(startTimeOfDay);
    }

    void Update()
    {
        if (!isTransitioning)
        {
            return;
        }

        transitionElapsed += Time.deltaTime;
        float progress = Mathf.Clamp01(transitionElapsed / transitionTotalDuration);
        // Ease chi o hai dau ca hanh trinh; giua cac buoi noi tuyen tinh -> do sang di mot chieu, khong dung lai o buoi trung gian
        ApplyState(EvaluatePath(Mathf.SmoothStep(0f, 1f, progress)));

        if (progress >= 1f)
        {
            isTransitioning = false;
        }
    }

    void OnDestroy()
    {
        HasCurrent = false;
        if (skyboxInstance != null)
        {
            Destroy(skyboxInstance);
        }
    }

    // Doi ngay, khong chuyen tiep (dung luc vao scene)
    public void Apply(TimeOfDay timeOfDay)
    {
        isTransitioning = false;
        ApplyState(GetPreset(timeOfDay));
        SetCurrent(timeOfDay);
    }

    // Buoi ke nhau (truoc hoac sau) -> chuyen thang. Cach 2 buoi -> di tiep theo chieu ngay qua buoi giua
    // (chieu -> toi -> sang, trua -> chieu -> toi) thay vi tua nguoc
    public void TransitionTo(TimeOfDay timeOfDay)
    {
        if (HasCurrent && timeOfDay == Current)
        {
            return;
        }

        if (transitionDuration <= 0f || !HasCurrent)
        {
            Apply(timeOfDay);
            return;
        }

        waypointCount = 0;
        waypoints[waypointCount++] = currentState;

        int stepsAhead = ((int)timeOfDay - (int)Current + TIME_OF_DAY_COUNT) % TIME_OF_DAY_COUNT;
        if (stepsAhead == TWO_STEPS_AHEAD)
        {
            TimeOfDay middle = (TimeOfDay)(((int)Current + 1) % TIME_OF_DAY_COUNT);
            waypoints[waypointCount++] = GetPreset(middle);
        }

        waypoints[waypointCount++] = GetPreset(timeOfDay);

        transitionElapsed = 0f;
        transitionTotalDuration = transitionDuration * (waypointCount - 1);
        isTransitioning = true;
        // Bao ngay de menu to sang nut vua bam, khong doi het luc chuyen
        SetCurrent(timeOfDay);
    }

#if UNITY_EDITOR
    // Chi TimeOfDayAmbientBaker goi luc build: ghi vao ban sao scene trong build, scene goc tren dia khong doi
    public void StoreBakedAmbientProbe(SphericalHarmonicsL2 probe)
    {
        bakedAmbientProbe = new float[BAKED_AMBIENT_LENGTH];
        for (int channel = 0; channel < SH_CHANNEL_COUNT; channel++)
        {
            for (int coefficient = 0; coefficient < SH_COEFFICIENT_COUNT; coefficient++)
            {
                bakedAmbientProbe[channel * SH_COEFFICIENT_COUNT + coefficient] = probe[channel, coefficient];
            }
        }
    }
#endif

    private void OnTimeOfDayRequested(ref TimeOfDayRequestedEvent eventData)
    {
        TransitionTo(eventData.TimeOfDay);
    }

    private bool HasBakedAmbientProbe()
    {
        return bakedAmbientProbe != null && bakedAmbientProbe.Length == BAKED_AMBIENT_LENGTH;
    }

    private SphericalHarmonicsL2 ReadBakedAmbientProbe()
    {
        SphericalHarmonicsL2 probe = new SphericalHarmonicsL2();
        for (int channel = 0; channel < SH_CHANNEL_COUNT; channel++)
        {
            for (int coefficient = 0; coefficient < SH_COEFFICIENT_COUNT; coefficient++)
            {
                probe[channel, coefficient] = bakedAmbientProbe[channel * SH_COEFFICIENT_COUNT + coefficient];
            }
        }

        return probe;
    }

    private LightingPreset EvaluatePath(float t)
    {
        int segmentCount = waypointCount - 1;
        float position = t * segmentCount;
        int segment = Mathf.Min(Mathf.FloorToInt(position), segmentCount - 1);
        return LightingPreset.Lerp(waypoints[segment], waypoints[segment + 1], position - segment);
    }

    private void ApplyState(LightingPreset state)
    {
        sun.transform.rotation = Quaternion.Euler(state.sunElevation, state.sunAzimuth, 0f);
        sun.color = state.sunColor;
        sun.intensity = state.sunIntensity;
        sun.shadowStrength = state.shadowStrength;

        ApplyAmbient(state.ambientTint, state.ambientIntensity);
        RenderSettings.reflectionIntensity = state.reflectionIntensity;
        ApplySky(state.sky);
        currentState = state;
    }

    // Nhan tung kenh mau cua ambient probe goc: tinh dong bo, re, doi muot moi frame
    private void ApplyAmbient(Color tint, float intensity)
    {
        SphericalHarmonicsL2 probe = baseAmbientProbe;
        for (int coefficient = 0; coefficient < SH_COEFFICIENT_COUNT; coefficient++)
        {
            probe[0, coefficient] *= tint.r * intensity;
            probe[1, coefficient] *= tint.g * intensity;
            probe[2, coefficient] *= tint.b * intensity;
        }

        RenderSettings.ambientProbe = probe;
    }

    // Sua ban sao cua skybox de khong ghi de file material goc trong Editor.
    // Dia mat troi/mat trang trong shader lay huong tu chinh Directional Light -> luon khop bong do
    private void ApplySky(SkyPreset sky)
    {
        Material skybox = RenderSettings.skybox;
        if (skybox == null)
        {
            return;
        }

        if (skybox != skyboxInstance)
        {
            if (skyboxInstance != null)
            {
                Destroy(skyboxInstance);
            }

            skyboxInstance = new Material(skybox);
            RenderSettings.skybox = skyboxInstance;
        }

        skyboxInstance.SetColor(ZENITH_COLOR_ID, sky.zenithColor);
        skyboxInstance.SetColor(HORIZON_COLOR_ID, sky.horizonColor);
        skyboxInstance.SetColor(GROUND_COLOR_ID, sky.groundColor);
        skyboxInstance.SetVector(SUN_DIRECTION_ID, -sun.transform.forward);
        skyboxInstance.SetColor(SUN_DISC_COLOR_ID, sky.sunDiscColor);
        skyboxInstance.SetFloat(SUN_DISC_INTENSITY_ID, sky.sunDiscIntensity);
        skyboxInstance.SetFloat(SUN_DISC_SIZE_ID, sky.sunDiscSize);
        skyboxInstance.SetColor(SUN_GLOW_COLOR_ID, sky.sunGlowColor);
        skyboxInstance.SetFloat(SUN_GLOW_INTENSITY_ID, sky.sunGlowIntensity);
        skyboxInstance.SetColor(CLOUD_LIT_COLOR_ID, sky.cloudLitColor);
        skyboxInstance.SetColor(CLOUD_SHADE_COLOR_ID, sky.cloudShadeColor);
        skyboxInstance.SetFloat(STAR_INTENSITY_ID, sky.starIntensity);
    }

    private void SetCurrent(TimeOfDay timeOfDay)
    {
        Current = timeOfDay;
        HasCurrent = true;
        EventManager.Raise(new TimeOfDayChangedEvent(timeOfDay));
    }

    private LightingPreset GetPreset(TimeOfDay timeOfDay)
    {
        switch (timeOfDay)
        {
            case TimeOfDay.Morning:
                return morning;
            case TimeOfDay.Afternoon:
                return afternoon;
            case TimeOfDay.Night:
                return night;
            default:
                return noon;
        }
    }
}
