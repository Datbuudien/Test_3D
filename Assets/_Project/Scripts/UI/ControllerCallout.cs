using UnityEngine;

// 1 chu thich tren tay cam: nhan chu (Canvas World Space) + duong ke noi tu nut that tren model toi nhan.
// Nhan la con cua model tay cam -> di theo tay; moi frame chi quay mat chu ve nguoi choi va keo lai duong ke.
// ControllerHintPanel quyet dinh hien / an ca nhom qua Refresh
public class ControllerCallout : MonoBehaviour
{
    private const int LINE_POINT_COUNT = 2;
    private const float MIN_DIRECTION_SQR = 0.0001f;

    [Tooltip("Bo phan nut tren model tay cam (Button_A, ThumbStick, Trigger...). Duong ke bat dau tu day.")]
    [SerializeField] private Transform target;
    [SerializeField] private LineRenderer line;
    [Tooltip("CanvasGroup cua nhan chu: doi alpha de hien / an.")]
    [SerializeField] private CanvasGroup labelGroup;
    [SerializeField] private Color lineColor = new Color(0.31f, 0.85f, 1f, 1f);

    private bool isValid;

    void Awake()
    {
        isValid = target != null && line != null && labelGroup != null;
        if (!isValid)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(ControllerCallout)} on '{name}' needs Target, Line and Label Group assigned in the Inspector.", this);
#endif
            return;
        }

        line.useWorldSpace = true;
        line.positionCount = LINE_POINT_COUNT;
        labelGroup.interactable = false;
        labelGroup.blocksRaycasts = false;
    }

    public void Refresh(Vector3 headPosition, float alpha)
    {
        if (!isValid)
        {
            return;
        }

        labelGroup.alpha = alpha;
        bool isVisible = alpha > 0f;
        line.enabled = isVisible;
        if (!isVisible)
        {
            return;
        }

        Vector3 awayFromHead = transform.position - headPosition;
        if (awayFromHead.sqrMagnitude > MIN_DIRECTION_SQR)
        {
            transform.rotation = Quaternion.LookRotation(awayFromHead, Vector3.up);
        }

        // Duong ke ket thuc o tam nhan: nen nhan ve de len -> nhin nhu duong ke cham vao mep nhan
        line.SetPosition(0, target.position);
        line.SetPosition(1, transform.position);
        Color color = lineColor;
        color.a *= alpha;
        line.startColor = color;
        line.endColor = color;
    }
}
