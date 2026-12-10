using UnityEngine;

public class CharacterVisual : MonoBehaviour
{
    [SerializeField] private Transform rightHandSocket;
    [Tooltip("Renderer cua than nhan vat (SkinnedMeshRenderer trong model). VR an than cua chinh minh qua danh sach nay.")]
    [SerializeField] private Renderer[] bodyRenderers;

    public Transform RightHandSocket => rightHandSocket;

    public void SetBodyVisible(bool isVisible)
    {
        if (bodyRenderers == null)
        {
            return;
        }

        foreach (Renderer bodyRenderer in bodyRenderers)
        {
            if (bodyRenderer != null)
            {
                bodyRenderer.enabled = isVisible;
            }
        }
    }
}
