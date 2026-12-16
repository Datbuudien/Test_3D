using UnityEngine;

// Tieng nen ban dem (de keu): cac AudioSource 3D lap vong, to dan khi troi toi va nho dan khi troi sang.
// Nguoc voi BirdSongPlayer (chim im lang ban dem). Chi la am thanh nen -> khong dong bo mang
public class NightAmbientSound : MonoBehaviour
{
    [Tooltip("Cac AudioSource 3D dat quanh map (Loop bat, Play On Awake tat, da gan clip).")]
    [SerializeField] private AudioSource[] sources;
    [Range(0f, 1f)]
    [SerializeField] private float volume = 0.35f;
    [Tooltip("Thoi gian to dan / nho dan (giay).")]
    [Min(0.1f)]
    [SerializeField] private float fadeDuration = 4f;

    private float level;
    private float targetLevel;

    void Awake()
    {
        if (sources == null || sources.Length == 0)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(NightAmbientSound)} on '{name}' needs Sources assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
        }
    }

    void OnEnable()
    {
        if (sources == null || sources.Length == 0)
        {
            return;
        }

        EventManager.SubscribeTo<TimeOfDayChangedEvent>(OnTimeOfDayChanged);
        // Scene da ap buoi mac dinh truoc khi component nay bat -> doc trang thai hien tai thay vi doi su kien
        if (TimeOfDayController.HasCurrent)
        {
            ApplyTimeOfDay(TimeOfDayController.Current);
        }
    }

    void OnDisable()
    {
        if (sources == null || sources.Length == 0)
        {
            return;
        }

        EventManager.UnsubscribeFrom<TimeOfDayChangedEvent>(OnTimeOfDayChanged);
        targetLevel = 0f;
        SetLevel(0f);
    }

    void Update()
    {
        if (Mathf.Approximately(level, targetLevel))
        {
            return;
        }

        SetLevel(Mathf.MoveTowards(level, targetLevel, Time.deltaTime / fadeDuration));
    }

    private void OnTimeOfDayChanged(ref TimeOfDayChangedEvent eventData)
    {
        ApplyTimeOfDay(eventData.TimeOfDay);
    }

    private void ApplyTimeOfDay(TimeOfDay timeOfDay)
    {
        targetLevel = timeOfDay == TimeOfDay.Night ? 1f : 0f;
    }

    private void SetLevel(float value)
    {
        bool wasPlaying = level > 0f;
        bool shouldPlay = value > 0f;
        level = value;
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            if (source == null)
            {
                continue;
            }

            source.volume = volume * level;
            if (shouldPlay && !wasPlaying)
            {
                // Cung 1 clip o nhieu cho: lech diem bat dau de khong keu dong loat
                source.time = source.clip != null ? source.clip.length * i / sources.Length : 0f;
                source.Play();
            }
            else if (!shouldPlay)
            {
                // Ban ngay dung han, khong de phat am luong 0
                source.Stop();
            }
        }
    }
}
