using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

// Che do VR cho nhan vat local. Dat tren goc NET_Player; XR Origin la con va TAT san tren prefab.
// Chi owner goi Activate() va chi khi vrEnabled = true -> desktop va nhan vat remote giu nguyen hanh vi cu.
public class VrRigController : MonoBehaviour
{
    private const string LEFT_STICK_PATH = "<XRController>{LeftHand}/joystick";
    private const float STICK_DEADZONE = 0.15f;

    [Tooltip("Tick de bat che do VR cho nhan vat local. Bo tick = chay nhu desktop.")]
    [SerializeField] private bool vrEnabled = false;
    [SerializeField] private GameObject xrOriginRoot;
    [SerializeField] private Camera xrCamera;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private InputReader inputReader;

    private Vector2Control leftStick;
    private bool isActive;
    private CharacterVisual hiddenVisual;

    public bool IsActive => isActive;

    public void Activate()
    {
        if (!vrEnabled || isActive)
        {
            return;
        }

        if (xrOriginRoot == null || xrCamera == null || movement == null || inputReader == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VrRigController)} on '{name}' is missing references.", this);
#endif
            return;
        }

        isActive = true;
        xrOriginRoot.SetActive(true);
        DisableSceneMainCameras();

        leftStick = InputSystem.FindControl(LEFT_STICK_PATH) as Vector2Control;
        if (leftStick == null)
        {
            Debug.LogWarning($"{nameof(VrRigController)}: khong tim thay '{LEFT_STICK_PATH}'. Kiem tra tay cau Oculus Touch da bat trong OpenXR.");
        }
    }

    public void Deactivate()
    {
        if (!isActive)
        {
            return;
        }

        isActive = false;
        inputReader.SetMove(Vector2.zero);
        if (xrOriginRoot != null)
        {
            xrOriginRoot.SetActive(false);
        }
    }

    void Update()
    {
        if (!isActive)
        {
            return;
        }

        HideOwnBodyVisual();

        // Huong di chuyen theo dau nguoi choi, khong theo camera scene
        movement.SetCameraTransform(xrCamera.transform);

        Vector2 stick = leftStick != null ? leftStick.ReadValue() : Vector2.zero;
        if (stick.sqrMagnitude < STICK_DEADZONE * STICK_DEADZONE)
        {
            stick = Vector2.zero;
        }

        inputReader.SetMove(stick);
    }

    // Visual duoc tao sau khi Activate (PlayerSpawner.Apply), nen kiem tra moi frame.
    // Chi tat Renderer tren owner: nguoi choi khac van thay nhan vat cua ban.
    private void HideOwnBodyVisual()
    {
        CharacterVisual visual = transform.GetComponentInChildren<CharacterVisual>(true);
        if (visual == null || visual == hiddenVisual)
        {
            return;
        }

        foreach (Renderer renderer in visual.GetComponentsInChildren<Renderer>(true))
        {
            renderer.enabled = false;
        }

        hiddenVisual = visual;
    }

    // Camera Main cua scene (Cinemachine) khong duoc ve song song voi camera VR
    private void DisableSceneMainCameras()
    {
        foreach (Camera candidate in Object.FindObjectsByType<Camera>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (candidate.CompareTag("MainCamera") && !candidate.transform.IsChildOf(transform))
            {
                candidate.gameObject.SetActive(false);
            }
        }
    }
}
