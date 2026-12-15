using UnityEngine;

// Nhom chu thich nut tay cam phai (moi chu thich co duong ke chi thang vao nut). Hien khi nguoi choi nhin vao tay
// (va vai giay dau khi vao VR), mo dan khi nhin cho khac -> khong che tam nhin luc choi. An khi menu VR dang mo.
// Nam duoi XR Origin (TAT san tren prefab) -> chi chay tren owner o che do VR.
// Cac Canvas khong co GraphicRaycaster: tia laser xuyen qua, khong bam nham vao nhan
public class ControllerHintPanel : MonoBehaviour
{
    [Tooltip("Camera VR (Main Camera trong XR Origin).")]
    [SerializeField] private Transform head;
    [Tooltip("Tay cam phai (Right Controller trong XR Origin): nhin vao day thi hien chu thich.")]
    [SerializeField] private Transform hand;
    [SerializeField] private ControllerCallout[] callouts;
    [Tooltip("Menu VR (khong bat buoc): dang mo thi an chu thich.")]
    [SerializeField] private VrMenuPanel menuPanel;
    [Tooltip("Tay nam trong goc nay quanh huong nhin thi hien chu thich (do).")]
    [Range(5f, 90f)]
    [SerializeField] private float showAngle = 30f;
    [Tooltip("Hien san bao nhieu giay dau khi vao VR de nguoi moi biet nut.")]
    [Min(0f)]
    [SerializeField] private float introDuration = 8f;
    [Tooltip("Toc do hien / mo (alpha moi giay).")]
    [Min(0.1f)]
    [SerializeField] private float fadeSpeed = 4f;

    private float introEndTime;
    private float alpha;

    void Awake()
    {
        if (head == null || hand == null || callouts == null || callouts.Length == 0)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(ControllerHintPanel)} on '{name}' needs Head, Hand and Callouts assigned in the Inspector. Component disabled.", this);
#endif
            enabled = false;
        }
    }

    void OnEnable()
    {
        if (head == null)
        {
            return;
        }

        // Moi lan vao VR (XR Origin bat lai) deu hien lai phan gioi thieu, bat dau tu trong suot
        introEndTime = Time.time + introDuration;
        SetAlpha(0f);
    }

    void OnDisable()
    {
        if (head == null)
        {
            return;
        }

        SetAlpha(0f);
    }

    // LateUpdate: tay cam va dau da cap nhat tracking trong frame nay -> duong ke khong bi tre 1 frame
    void LateUpdate()
    {
        float targetAlpha = ShouldShow() ? 1f : 0f;
        // Dang an han: khong dung vao Canvas / LineRenderer nua
        if (alpha <= 0f && targetAlpha <= 0f)
        {
            return;
        }

        SetAlpha(Mathf.MoveTowards(alpha, targetAlpha, fadeSpeed * Time.deltaTime));
    }

    private bool ShouldShow()
    {
        if (menuPanel != null && menuPanel.IsOpen)
        {
            return false;
        }

        if (Time.time < introEndTime)
        {
            return true;
        }

        return Vector3.Angle(head.forward, hand.position - head.position) <= showAngle;
    }

    private void SetAlpha(float value)
    {
        alpha = value;
        if (callouts == null)
        {
            return;
        }

        foreach (ControllerCallout callout in callouts)
        {
            if (callout != null)
            {
                callout.Refresh(head.position, alpha);
            }
        }
    }
}
