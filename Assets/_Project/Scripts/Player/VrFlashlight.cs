using UnityEngine;

// Den pin tren tay cam trai: tu bat khi troi toi, nut X (hoac phim L khi thu tren may tinh) de bat / tat.
// TAT san tren prefab; VrRigController bat khi vao VR -> nhan vat remote / desktop khong co den pin.
// Chi nguoi cam thay anh den (khong dong bo mang)
public class VrFlashlight : MonoBehaviour
{
    [SerializeField] private InputReader inputReader;
    [Tooltip("Spot Light cua den pin, TAT san tren prefab.")]
    [SerializeField] private Light beam;
    [Tooltip("Luong sang nhin thay duoc + mat kinh den, TAT san tren prefab.")]
    [SerializeField] private Renderer beamGlow;
    [Tooltip("Dau den pin duoi Left Controller.")]
    [SerializeField] private Transform handAnchor;
    [Tooltip("Cho gan den khi tay cam trai khong hoat dong (Play khong deo kinh, tay cam ngu), duoi Main Camera.")]
    [SerializeField] private Transform headAnchor;
    [Tooltip("Tick = troi toi thi den pin tu bat, troi sang thi tu tat.")]
    [SerializeField] private bool turnOnAtNight = true;

    private bool isReady;

    void Awake()
    {
        if (inputReader == null || beam == null || beamGlow == null || handAnchor == null || headAnchor == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VrFlashlight)} on '{name}' needs InputReader, Beam, Beam Glow, Hand Anchor and Head Anchor assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        isReady = true;
    }

    void OnEnable()
    {
        if (!isReady)
        {
            return;
        }

        inputReader.FlashlightTogglePressed += OnFlashlightTogglePressed;
        EventManager.SubscribeTo<TimeOfDayChangedEvent>(OnTimeOfDayChanged);
        // Nhan vat co the spawn luc troi da toi san -> khong co su kien nao de cho
        SetOn(turnOnAtNight && TimeOfDayController.HasCurrent && TimeOfDayController.Current == TimeOfDay.Night);
    }

    void OnDisable()
    {
        if (!isReady)
        {
            return;
        }

        inputReader.FlashlightTogglePressed -= OnFlashlightTogglePressed;
        EventManager.UnsubscribeFrom<TimeOfDayChangedEvent>(OnTimeOfDayChanged);
        SetOn(false);
    }

    // Tay cam co the mat / co lai tin hieu bat cu luc nao trong khi den dang bat
    void Update()
    {
        if (beam.enabled)
        {
            RefreshAnchor();
        }
    }

    private void OnFlashlightTogglePressed()
    {
        SetOn(!beam.enabled);
    }

    private void OnTimeOfDayChanged(ref TimeOfDayChangedEvent eventData)
    {
        if (turnOnAtNight)
        {
            SetOn(eventData.TimeOfDay == TimeOfDay.Night);
        }
    }

    private void SetOn(bool isOn)
    {
        if (isOn)
        {
            RefreshAnchor();
        }

        beam.enabled = isOn;
        beamGlow.enabled = isOn;
    }

    private void RefreshAnchor()
    {
        Transform anchor = handAnchor.gameObject.activeInHierarchy ? handAnchor : headAnchor;
        if (beam.transform.parent != anchor)
        {
            beam.transform.SetParent(anchor, false);
        }
    }
}
