using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

// Menu VR tren NET_Player: nut A tay cam phai (InputReader.MenuTogglePressed) bat/tat bang chon buoi + nut Quit thoat game.
// Dong bang = bam lai nut A.
// TAT san tren prefab; VrRigController bat khi vao VR -> nhan vat remote / desktop khong co menu.
// Doi buoi gui TimeOfDayRequestedEvent cho TimeOfDayController trong scene (KI-34)
public class VrMenuPanel : MonoBehaviour
{
    private const float MIN_FORWARD_SQR = 0.001f;

    [SerializeField] private InputReader inputReader;
    [Tooltip("Canvas World Space cua menu, TAT san trong prefab.")]
    [SerializeField] private GameObject menuRoot;
    [Tooltip("Camera VR (Main Camera trong XR Origin) de dat bang truoc mat.")]
    [SerializeField] private Transform head;
    [SerializeField] private Button morningButton;
    [SerializeField] private Button noonButton;
    [SerializeField] private Button afternoonButton;
    [SerializeField] private Button nightButton;
    [SerializeField] private Button quitButton;
    [Tooltip("Khoang cach tu dau nguoi choi toi bang UI (m).")]
    [SerializeField] private float distance = 1.2f;
    [Tooltip("Do lech chieu cao so voi tam mat (m). Am = thap hon tam mat.")]
    [SerializeField] private float heightOffset = -0.1f;
    [SerializeField] private Color normalColor = new Color(0.22f, 0.27f, 0.35f, 1f);
    [Tooltip("Mau o buoi dang duoc chon.")]
    [SerializeField] private Color selectedColor = new Color(0.2f, 0.55f, 0.9f, 1f);
    [Tooltip("Mau khi tia laser tro vao o (sang han de de nhin).")]
    [SerializeField] private Color hoverColor = new Color(0.55f, 0.85f, 1f, 1f);
    [SerializeField] private Color pressedColor = new Color(0.9f, 0.97f, 1f, 1f);
    [SerializeField] private Color quitColor = new Color(0.75f, 0.2f, 0.2f, 1f);
    [SerializeField] private Color quitHoverColor = new Color(1f, 0.5f, 0.45f, 1f);
    [Tooltip("Thoi gian chuyen mau khi tro vao / roi khoi o (giay).")]
    [SerializeField] private float colorFadeDuration = 0.05f;

    private bool isPrewarmed;

    public bool IsOpen => menuRoot != null && menuRoot.activeSelf;

    void Awake()
    {
        if (inputReader == null || menuRoot == null || head == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VrMenuPanel)} on '{name}' needs InputReader, Menu Root and Head assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        AddListener(morningButton, OnMorningClicked);
        AddListener(noonButton, OnNoonClicked);
        AddListener(afternoonButton, OnAfternoonClicked);
        AddListener(nightButton, OnNightClicked);
        AddListener(quitButton, OnQuitClicked);
        ApplyColors(morningButton, normalColor, hoverColor);
        ApplyColors(noonButton, normalColor, hoverColor);
        ApplyColors(afternoonButton, normalColor, hoverColor);
        ApplyColors(nightButton, normalColor, hoverColor);
        ApplyColors(quitButton, quitColor, quitHoverColor);
        menuRoot.SetActive(false);
    }

    void OnEnable()
    {
        if (inputReader == null)
        {
            return;
        }

        PrewarmMenu();
        inputReader.MenuTogglePressed += OnMenuTogglePressed;
        EventManager.SubscribeTo<TimeOfDayChangedEvent>(OnTimeOfDayChanged);
        // Nhan vat spawn sau khi scene da ap buoi mac dinh -> da lo su kien, doc trang thai hien tai
        if (TimeOfDayController.HasCurrent)
        {
            HighlightTimeOfDay(TimeOfDayController.Current);
        }
    }

    void OnDisable()
    {
        if (inputReader == null)
        {
            return;
        }

        inputReader.MenuTogglePressed -= OnMenuTogglePressed;
        EventManager.UnsubscribeFrom<TimeOfDayChangedEvent>(OnTimeOfDayChanged);
        Close();
    }

    void OnDestroy()
    {
        RemoveListeners(morningButton);
        RemoveListeners(noonButton);
        RemoveListeners(afternoonButton);
        RemoveListeners(nightButton);
        RemoveListeners(quitButton);
    }

    public void Open()
    {
        if (menuRoot == null || head == null)
        {
            return;
        }

        PlaceInFrontOfHead();
        menuRoot.SetActive(true);
    }

    public void Close()
    {
        if (menuRoot != null)
        {
            menuRoot.SetActive(false);
        }
    }

    // Dung chu + layout 1 lan ngay luc vao VR (man hinh con dang che) -> lan dau bam A khong khung.
    // Bat roi tat trong cung frame nen nguoi choi khong thay
    private void PrewarmMenu()
    {
        if (isPrewarmed || menuRoot == null)
        {
            return;
        }

        isPrewarmed = true;
        menuRoot.SetActive(true);
        Canvas.ForceUpdateCanvases();
        menuRoot.SetActive(false);
    }

    private void OnMenuTogglePressed()
    {
        if (IsOpen)
        {
            Close();
            return;
        }

        Open();
    }

    private void OnMorningClicked()
    {
        RequestTimeOfDay(TimeOfDay.Morning);
    }

    private void OnNoonClicked()
    {
        RequestTimeOfDay(TimeOfDay.Noon);
    }

    private void OnAfternoonClicked()
    {
        RequestTimeOfDay(TimeOfDay.Afternoon);
    }

    private void OnNightClicked()
    {
        RequestTimeOfDay(TimeOfDay.Night);
    }

    // Cung duong voi Esc tren desktop: roi phien mang tu te truoc (nguoi choi khac thay minh thoat) roi moi tat game
    private void OnQuitClicked()
    {
        Close();
        if (NetworkSession.Instance != null)
        {
            NetworkSession.Instance.LeaveAndQuit();
            return;
        }

        // Chay thang Gameplay khong qua Bootstrap (khong co mang)
        NetworkSession.QuitGame();
    }

    private void RequestTimeOfDay(TimeOfDay timeOfDay)
    {
        EventManager.Raise(new TimeOfDayRequestedEvent(timeOfDay));
    }

    // Chi to mau khi scene da doi anh sang that (khong co TimeOfDayController thi khong nut nao sang)
    private void OnTimeOfDayChanged(ref TimeOfDayChangedEvent eventData)
    {
        HighlightTimeOfDay(eventData.TimeOfDay);
    }

    private void HighlightTimeOfDay(TimeOfDay timeOfDay)
    {
        SetButtonColor(morningButton, timeOfDay == TimeOfDay.Morning);
        SetButtonColor(noonButton, timeOfDay == TimeOfDay.Noon);
        SetButtonColor(afternoonButton, timeOfDay == TimeOfDay.Afternoon);
        SetButtonColor(nightButton, timeOfDay == TimeOfDay.Night);
    }

    // Dat bang theo huong nhin ngang (bo goc cui/ngua) de bang luon dung thang
    private void PlaceInFrontOfHead()
    {
        Vector3 forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
        if (forward.sqrMagnitude < MIN_FORWARD_SQR)
        {
            forward = Vector3.ProjectOnPlane(head.up, Vector3.up);
        }

        forward.Normalize();
        menuRoot.transform.SetPositionAndRotation(
            head.position + forward * distance + Vector3.up * heightOffset,
            Quaternion.LookRotation(forward, Vector3.up));
    }

    private void SetButtonColor(Button button, bool isSelected)
    {
        ApplyColors(button, isSelected ? selectedColor : normalColor, hoverColor);
    }

    // Color Tint NHAN voi mau Image -> Image de trang, mau that nam het trong ColorBlock thi hover moi sang hon nen duoc.
    // selectedColor = normal: sau khi bam, EventSystem giu nut o trang thai Selected -> khong de dinh mau
    private void ApplyColors(Button button, Color normal, Color hover)
    {
        if (button == null)
        {
            return;
        }

        if (button.image != null)
        {
            button.image.color = Color.white;
        }

        ColorBlock colors = button.colors;
        colors.normalColor = normal;
        colors.selectedColor = normal;
        colors.highlightedColor = hover;
        colors.pressedColor = pressedColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = colorFadeDuration;
        button.colors = colors;
        button.transition = Selectable.Transition.ColorTint;
    }

    private static void AddListener(Button button, UnityAction action)
    {
        if (button != null)
        {
            button.onClick.AddListener(action);
        }
    }

    private static void RemoveListeners(Button button)
    {
        if (button != null)
        {
            button.onClick.RemoveAllListeners();
        }
    }
}
