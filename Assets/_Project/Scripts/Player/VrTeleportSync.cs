using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Locomotion;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// XRI teleport bang cach dich XR Origin (con cua NET_Player). Nhan vat that (gốc, CharacterController, NetworkTransform)
// khong dich theo, nen sau moi lan teleport: dua gốc toi cho do roi dua XR Origin ve tam local.
// Dat tren goc NET_Player, chi hoat dong khi XR Origin dang bat (tuc la chi tren owner trong che do VR).
[RequireComponent(typeof(CharacterController))]
public class VrTeleportSync : MonoBehaviour
{
    [SerializeField] private TeleportationProvider teleportationProvider;
    [SerializeField] private Transform xrOriginRoot;
    [SerializeField] private CharacterController characterController;

    void OnEnable()
    {
        if (teleportationProvider != null)
        {
            teleportationProvider.locomotionEnded += OnLocomotionEnded;
        }
    }

    void OnDisable()
    {
        if (teleportationProvider != null)
        {
            teleportationProvider.locomotionEnded -= OnLocomotionEnded;
        }
    }

    private void OnLocomotionEnded(LocomotionProvider provider)
    {
        Vector3 destination = xrOriginRoot.position;
        float yaw = xrOriginRoot.eulerAngles.y;

        // Tat CharacterController khi dat vi tri moi, neu khong controller se day nguoc
        characterController.enabled = false;
        transform.SetPositionAndRotation(destination, Quaternion.Euler(0f, yaw, 0f));
        characterController.enabled = true;

        // XR Origin quay ve tam cua nhan vat; chieu cao van do Camera Offset quan ly
        xrOriginRoot.localPosition = Vector3.zero;
        xrOriginRoot.localRotation = Quaternion.identity;
    }
}
