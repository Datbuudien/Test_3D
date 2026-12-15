using UnityEngine;

// Tieng chim hot quanh map: moi AudioSource 3D (dat tren cay / mai nha) tu hot ngau nhien, nghi vai giay roi hot tiep.
// Ban dem im lang: nghe TimeOfDayChangedEvent tu TimeOfDayController (KI-34). Chi la am thanh nen -> khong dong bo mang.
public class BirdSongPlayer : MonoBehaviour
{
    private const int NO_CLIP = -1;

    [Tooltip("Cac AudioSource 3D dat rai quanh map (Spatial Blend = 1, Play On Awake tat).")]
    [SerializeField] private AudioSource[] sources;
    [Tooltip("Cac tieng chim hot ngan. Moi lan hot chon ngau nhien 1 tieng, khong lap lai tieng vua hot o cung cho.")]
    [SerializeField] private AudioClip[] clips;
    [Tooltip("Nghi giua 2 lan hot o cung 1 cho (giay).")]
    [Min(0f)]
    [SerializeField] private float minInterval = 3f;
    [Min(0f)]
    [SerializeField] private float maxInterval = 9f;
    [Tooltip("Lech cao do moi lan hot (0.1 = +-10%): nghe nhu nhieu con chim khac nhau.")]
    [Range(0f, 0.5f)]
    [SerializeField] private float pitchJitter = 0.1f;
    [Tooltip("Am luong moi lan hot, ngau nhien trong khoang nay.")]
    [Range(0f, 1f)]
    [SerializeField] private float minVolume = 0.5f;
    [Range(0f, 1f)]
    [SerializeField] private float maxVolume = 1f;
    [Tooltip("Tick = chim im lang khi chuyen sang buoi toi.")]
    [SerializeField] private bool silentAtNight = true;

    private float[] nextSongTimes;
    private int[] lastClipIndices;
    private bool isSilent;

    void Awake()
    {
        if (sources == null || sources.Length == 0 || clips == null || clips.Length == 0)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(BirdSongPlayer)} on '{name}' needs Sources and Clips assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        nextSongTimes = new float[sources.Length];
        lastClipIndices = new int[sources.Length];
        for (int i = 0; i < sources.Length; i++)
        {
            // Lech gio bat dau -> cac cho khong hot cung luc ngay khi vao scene
            nextSongTimes[i] = Time.time + Random.Range(0f, maxInterval);
            lastClipIndices[i] = NO_CLIP;
        }
    }

    void OnEnable()
    {
        if (sources == null || clips == null)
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
        if (sources == null || clips == null)
        {
            return;
        }

        EventManager.UnsubscribeFrom<TimeOfDayChangedEvent>(OnTimeOfDayChanged);
    }

    void Update()
    {
        if (isSilent)
        {
            return;
        }

        float now = Time.time;
        for (int i = 0; i < sources.Length; i++)
        {
            AudioSource source = sources[i];
            if (source == null || now < nextSongTimes[i])
            {
                continue;
            }

            AudioClip clip = PickClip(i);
            if (clip == null)
            {
                nextSongTimes[i] = now + maxInterval;
                continue;
            }

            source.pitch = 1f + Random.Range(-pitchJitter, pitchJitter);
            source.PlayOneShot(clip, Random.Range(minVolume, maxVolume));
            // Doi hot xong roi moi tinh thoi gian nghi; pitch cao thi tieng ngan lai
            nextSongTimes[i] = now + clip.length / source.pitch + Random.Range(minInterval, maxInterval);
        }
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        maxInterval = Mathf.Max(maxInterval, minInterval);
        maxVolume = Mathf.Max(maxVolume, minVolume);
    }
#endif

    private void OnTimeOfDayChanged(ref TimeOfDayChangedEvent eventData)
    {
        ApplyTimeOfDay(eventData.TimeOfDay);
    }

    private void ApplyTimeOfDay(TimeOfDay timeOfDay)
    {
        bool wasSilent = isSilent;
        isSilent = silentAtNight && timeOfDay == TimeOfDay.Night;
        if (isSilent)
        {
            // Tieng dang hot do dang thi cat luon: troi toi ma con nghe chim thi la
            foreach (AudioSource source in sources)
            {
                if (source != null)
                {
                    source.Stop();
                }
            }

            return;
        }

        if (wasSilent)
        {
            // Sang lai: hot dan dan, khong ca dan cung hot mot luc
            float now = Time.time;
            for (int i = 0; i < nextSongTimes.Length; i++)
            {
                nextSongTimes[i] = now + Random.Range(0f, maxInterval);
            }
        }
    }

    private int PickClipIndex(int sourceIndex)
    {
        int lastIndex = lastClipIndices[sourceIndex];
        if (clips.Length == 1 || lastIndex == NO_CLIP)
        {
            return Random.Range(0, clips.Length);
        }

        // Rut trong (n - 1) tieng con lai roi nhay qua tieng vua hot
        int index = Random.Range(0, clips.Length - 1);
        if (index >= lastIndex)
        {
            index++;
        }

        return index;
    }

    private AudioClip PickClip(int sourceIndex)
    {
        int index = PickClipIndex(sourceIndex);
        lastClipIndices[sourceIndex] = index;
        return clips[index];
    }
}
