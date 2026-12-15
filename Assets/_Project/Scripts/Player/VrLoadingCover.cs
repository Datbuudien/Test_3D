using System.Collections;
using UnityEngine;

// Man che den truoc mat luc vua vao VR. Sau man che, XR Origin quay du 1 vong de camera ve that moi huong cua map:
// shader / texture / mesh duoc GPU nap het o day thay vi khung lan dau nguoi choi nhin toi. Xong thi mo dan roi tu tat.
// Nam duoi Main Camera cua XR Origin (TAT san tren prefab) -> chi chay tren owner o che do VR, 1 lan moi nhan vat.
// Ve bang chinh camera XR vi pipeline Vulkan phu thuoc render pass stereo: lam nong bang camera khac khong dung lai duoc
public class VrLoadingCover : MonoBehaviour
{
    private const float FULL_TURN_DEGREES = 360f;

    [Tooltip("Goc XR Origin: bi quay tam thoi trong luc che man hinh.")]
    [SerializeField] private Transform rigRoot;
    [Tooltip("CanvasGroup cua man che den (Canvas World Space ngay truoc mat).")]
    [SerializeField] private CanvasGroup cover;
    [Tooltip("So huong nhin trong 1 vong. Goc nhin Quest khoang 100 do -> 6 huong la phu chong len nhau.")]
    [Range(4, 12)]
    [SerializeField] private int directionCount = 6;
    [Tooltip("So frame giu moi huong.")]
    [Range(1, 10)]
    [SerializeField] private int framesPerDirection = 2;
    [Tooltip("Thoi gian mo man che (giay).")]
    [Min(0f)]
    [SerializeField] private float fadeDuration = 0.4f;

    private Quaternion originalRotation;
    private bool isRotating;

    void Awake()
    {
        if (rigRoot == null || cover == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VrLoadingCover)} on '{name}' needs Rig Root and Cover assigned in the Inspector. Cover hidden.", this);
#endif
            // Khong de ket man hinh den khi thieu tham chieu
            gameObject.SetActive(false);
            return;
        }

        cover.alpha = 1f;
        cover.interactable = false;
        cover.blocksRaycasts = false;
    }

    void OnEnable()
    {
        if (rigRoot == null || cover == null)
        {
            return;
        }

        StartCoroutine(Prewarm());
    }

    // Roi phien giua chung: coroutine bi dung -> tra goc quay lai, neu khong nguoi choi bi lech huong
    void OnDisable()
    {
        if (rigRoot == null || cover == null)
        {
            return;
        }

        RestoreRotation();
    }

    private IEnumerator Prewarm()
    {
        originalRotation = rigRoot.localRotation;
        isRotating = true;
        float step = FULL_TURN_DEGREES / directionCount;
        for (int direction = 0; direction < directionCount; direction++)
        {
            rigRoot.localRotation = originalRotation * Quaternion.Euler(0f, step * direction, 0f);
            for (int frame = 0; frame < framesPerDirection; frame++)
            {
                yield return null;
            }
        }

        RestoreRotation();
        // Don rac cua luc load ngay khi con dang che, khong de GC chay luc nguoi choi dang nhin
        System.GC.Collect();
        yield return null;

        float elapsedTime = 0f;
        while (elapsedTime < fadeDuration)
        {
            cover.alpha = 1f - elapsedTime / fadeDuration;
            yield return null;
            elapsedTime += Time.deltaTime;
        }

        gameObject.SetActive(false);
    }

    private void RestoreRotation()
    {
        if (!isRotating)
        {
            return;
        }

        isRotating = false;
        if (rigRoot != null)
        {
            rigRoot.localRotation = originalRotation;
        }
    }
}
