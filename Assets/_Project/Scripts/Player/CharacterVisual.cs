using UnityEngine;

public class CharacterVisual : MonoBehaviour
{
    [SerializeField] private Transform rightHandSocket;

    public Transform RightHandSocket => rightHandSocket;

    // VR an hinh cua chinh minh: tat ca object nen mu, mat na va vu khi tren tay cung khong phai ve nua.
    // Vu khi sinh duoi socket dang tat se chua chay Awake -> luu dan tren tay khong rut chot duoc khi dang VR.
    // Lam bom cho VR thi gan vu khi vao tay cam thay vi vao socket nay
    public void SetBodyVisible(bool isVisible)
    {
        gameObject.SetActive(isVisible);
    }
}
