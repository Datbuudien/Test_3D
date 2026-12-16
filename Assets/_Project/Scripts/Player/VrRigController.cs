using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Jump;

// Che do VR cho nhan vat local. Dat tren goc NET_Player; XR Origin la con va TAT san tren prefab.
// Chi owner goi Activate() (PlayerNetwork) va chi khi vrEnabled = true -> desktop va nhan vat remote giu nguyen hanh vi cu.
// Analog trai di qua action Move cua InputReader; Teleport Only (mac dinh) khoa no -> chi di chuyen bang teleport tay phai.
// Analog phai KHONG xoay man hinh (gay chong mat):
// no chi xoay mui ten huong teleport cua XRI (Teleportation Area bat Match Directional Input).
// Camera scene do LocalPlayerBinder tat khi thay PlayerNetwork.IsVrActive.
public class VrRigController : MonoBehaviour
{
    [Tooltip("Tick de bat che do VR cho nhan vat local. Bo tick = chay nhu desktop.")]
    [SerializeField] private bool vrEnabled = false;
    [SerializeField] private GameObject xrOriginRoot;
    [SerializeField] private Camera xrCamera;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private InputReader inputReader;
    [Tooltip("PlayerSpawner tren goc NET_Player: bao visual moi de an than cua chinh minh.")]
    [SerializeField] private PlayerSpawner spawner;
    [Tooltip("Menu VR (nut A tay phai), TAT san tren prefab.")]
    [SerializeField] private VrMenuPanel menuPanel;
    [Tooltip("Den pin tay trai (nut X), TAT san tren prefab.")]
    [SerializeField] private VrFlashlight flashlight;
    [Tooltip("JumpProvider cua XR Origin (Locomotion/Jump). Rig Starter Assets gan nut A cho Jump -> tat khi vao VR.")]
    [SerializeField] private JumpProvider rigJump;
    [Tooltip("Tick = VR chi di chuyen bang teleport (tay phai): khoa can trai va cac kieu di chuyen khac cua rig.")]
    [SerializeField] private bool teleportOnly = true;
    [Tooltip("Object di chuyen cua XR Origin bi tat khi Teleport Only: Locomotion/Move va Locomotion/Grab Move.")]
    [SerializeField] private GameObject[] rigMoveObjects;
    [Tooltip("Giam do net o ria tam nhin de nhe GPU (Quest). 0 = tat, 0.5 = vua, 1 = manh nhat. May khong ho tro thi bo qua.")]
    [Range(0f, 1f)]
    [SerializeField] private float foveationLevel = 0.5f;

    private readonly List<XRDisplaySubsystem> displays = new List<XRDisplaySubsystem>();

    public bool IsActive { get; private set; }

    void OnEnable()
    {
        if (spawner != null)
        {
            spawner.VisualChanged += OnVisualChanged;
        }
    }

    void OnDisable()
    {
        if (spawner != null)
        {
            spawner.VisualChanged -= OnVisualChanged;
        }
    }

    public void Activate()
    {
        if (!vrEnabled || IsActive)
        {
            return;
        }

        if (xrOriginRoot == null || xrCamera == null || movement == null || inputReader == null || spawner == null)
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VrRigController)} on '{name}' needs XR Origin Root, XR Camera, Movement, Input Reader and Spawner assigned in the Inspector.", this);
#endif
            return;
        }

        IsActive = true;
        if (rigJump != null)
        {
            rigJump.enabled = false;
        }

        // Tat truoc khi bat XR Origin -> provider di chuyen cua rig khong kip chay frame nao
        SetRigMoveObjectsActive(!teleportOnly);
        xrOriginRoot.SetActive(true);
        ApplyFoveation();
        // Huong di chuyen theo dau nguoi choi, khong theo camera scene
        movement.SetCameraTransform(xrCamera.transform);
        // Can trai chi tinh tien; quay nguoi bang cach quay dau that, khong xoay root (chong chong mat)
        movement.SetRotateTowardsMovement(false);
        movement.SetMoveInputEnabled(!teleportOnly);
        SetBodyVisible(spawner.CurrentVisual, false);
        if (menuPanel != null)
        {
            menuPanel.enabled = true;
        }

        if (flashlight != null)
        {
            flashlight.enabled = true;
        }
    }

    public void Deactivate()
    {
        if (!IsActive)
        {
            return;
        }

        IsActive = false;
        if (movement != null)
        {
            movement.SetRotateTowardsMovement(true);
            movement.SetMoveInputEnabled(true);
        }

        if (menuPanel != null)
        {
            menuPanel.enabled = false;
        }

        if (flashlight != null)
        {
            flashlight.enabled = false;
        }

        if (spawner != null)
        {
            SetBodyVisible(spawner.CurrentVisual, true);
        }

        if (xrOriginRoot != null)
        {
            xrOriginRoot.SetActive(false);
        }
    }

    // Visual moi (doi nhan vat) sinh sau Activate -> an lai. Chi tat tren may cua owner: nguoi khac van thay ban
    private void OnVisualChanged(CharacterVisual visual)
    {
        if (IsActive)
        {
            SetBodyVisible(visual, false);
        }
    }

    // OpenXR mac dinh de muc 0 (tat) moi lan mo app, du da bat feature trong Project Settings
    private void ApplyFoveation()
    {
        SubsystemManager.GetSubsystems(displays);
        foreach (XRDisplaySubsystem display in displays)
        {
            display.foveatedRenderingLevel = foveationLevel;
        }
    }

    private void SetRigMoveObjectsActive(bool isActive)
    {
        if (rigMoveObjects == null)
        {
            return;
        }

        foreach (GameObject moveObject in rigMoveObjects)
        {
            if (moveObject != null)
            {
                moveObject.SetActive(isActive);
            }
        }
    }

    private static void SetBodyVisible(CharacterVisual visual, bool isVisible)
    {
        if (visual != null)
        {
            visual.SetBodyVisible(isVisible);
        }
    }
}
