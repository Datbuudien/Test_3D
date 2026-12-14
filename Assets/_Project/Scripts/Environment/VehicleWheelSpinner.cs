using UnityEngine;

// Quay banh theo quang duong xe di that va be lai banh truoc theo do cong quy dao, khong phu thuoc script di chuyen nao.
// Pivot banh trong model nam o goc xe chu khong o tam banh -> xoay quanh tam bounds cua mesh banh thay vi pivot
public class VehicleWheelSpinner : MonoBehaviour
{
    // Xe nhay xa hon muc nay trong 1 frame la dich chuyen tuc thoi (luc vao duong), khong phai lan banh
    private const float TELEPORT_DISTANCE = 5f;
    private const float MIN_RADIUS = 0.01f;
    private const float FULL_TURN_DEGREES = 360f;
    // Duoi muc nay coi nhu dung yen: chia cho quang duong ~0 lam goc lai giat loan
    private const float MIN_TRAVEL = 0.0005f;
    // Dung khi khong co banh sau de do chieu dai co so
    private const float DEFAULT_WHEELBASE = 2.7f;

    [Tooltip("Mesh Renderer cua tat ca banh xe (banh_1 .. banh_4)")]
    [SerializeField] private Renderer[] wheels;
    [Tooltip("Banh lai: 2 banh truoc (banh_1, banh_4). Phai nam trong Wheels")]
    [SerializeField] private Renderer[] steeringWheels;
    [Tooltip("Goc be lai toi da cua banh truoc (do)")]
    [SerializeField] private float maxSteerAngle = 35f;
    [Tooltip("Toc do be lai (do/giay). Cang nho banh xoay cang tu tu")]
    [SerializeField] private float steerSpeed = 120f;
    [Tooltip("Bat neu banh quay nguoc chieu xe chay")]
    [SerializeField] private bool reverseSpin;

    private Transform[] wheelTransforms;
    private Vector3[] basePositions;
    private Quaternion[] baseRotations;
    private Vector3[] localCenters;
    private Vector3[] localAxles;
    private Vector3[] localUps;
    private bool[] isSteering;
    private float[] radii;
    private float[] angles;
    private float wheelbase;
    private float steerAngle;
    private float targetSteerAngle;
    private Vector3 lastPosition;
    private Vector3 lastForward;

    void Awake()
    {
        if (!HasValidWheels())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VehicleWheelSpinner)} on '{name}' needs every Wheels slot assigned with a wheel Mesh Renderer in the Inspector. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        int count = wheels.Length;
        wheelTransforms = new Transform[count];
        basePositions = new Vector3[count];
        baseRotations = new Quaternion[count];
        localCenters = new Vector3[count];
        localAxles = new Vector3[count];
        localUps = new Vector3[count];
        isSteering = new bool[count];
        radii = new float[count];
        angles = new float[count];

        Vector3 frontSum = Vector3.zero;
        Vector3 rearSum = Vector3.zero;
        int frontCount = 0;
        int rearCount = 0;
        for (int i = 0; i < count; i++)
        {
            Transform wheel = wheels[i].transform;
            Transform parent = wheel.parent;
            Bounds bounds = wheels[i].bounds;
            wheelTransforms[i] = wheel;
            basePositions[i] = wheel.localPosition;
            baseRotations[i] = wheel.localRotation;
            // Tinh trong khong gian cha: xe di chuyen/xoay thi tam va truc van dung cho banh
            localCenters[i] = parent.InverseTransformPoint(bounds.center);
            localAxles[i] = parent.InverseTransformDirection(transform.right).normalized;
            localUps[i] = parent.InverseTransformDirection(transform.up).normalized;
            // Luc Awake xe dang dung thang: chieu cao AABB world = duong kinh banh (truoc/sau khac nhau)
            radii[i] = Mathf.Max(MIN_RADIUS, bounds.extents.y);
            isSteering[i] = steeringWheels != null && System.Array.IndexOf(steeringWheels, wheels[i]) >= 0;
            if (isSteering[i])
            {
                frontSum += bounds.center;
                frontCount++;
            }
            else
            {
                rearSum += bounds.center;
                rearCount++;
            }
        }

        wheelbase = frontCount > 0 && rearCount > 0
            ? Mathf.Abs(Vector3.Dot(frontSum / frontCount - rearSum / rearCount, transform.forward))
            : DEFAULT_WHEELBASE;
        lastPosition = transform.position;
        lastForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
    }

    // LateUpdate: doc vi tri sau khi VehicleShuttle / Rigidbody interpolation da dat xe trong frame
    void LateUpdate()
    {
        Vector3 delta = transform.position - lastPosition;
        Vector3 forward = transform.forward;
        // Chi lay goc xoay tren mat phang ngang: xe chui/nghieng qua go ghe khong duoc tinh thanh be lai
        Vector3 flatForward = Vector3.ProjectOnPlane(forward, Vector3.up);
        float yawDelta = Vector3.SignedAngle(lastForward, flatForward, Vector3.up);
        lastPosition = transform.position;
        lastForward = flatForward;
        if (delta.sqrMagnitude > TELEPORT_DISTANCE * TELEPORT_DISTANCE)
        {
            return;
        }

        // Chieu len huong dau xe: lui thi banh quay nguoc, truot ngang thi khong quay
        float travel = Vector3.Dot(delta, forward);
        UpdateSteerAngle(travel, yawDelta);
        float spinDistance = reverseSpin ? -travel : travel;

        for (int i = 0; i < wheelTransforms.Length; i++)
        {
            angles[i] = Mathf.Repeat(angles[i] + spinDistance / radii[i] * Mathf.Rad2Deg, FULL_TURN_DEGREES);
            // Quay quanh truc banh truoc, roi moi be ca truc theo phuong dung -> banh lai van lan dung huong
            Quaternion spin = Quaternion.AngleAxis(angles[i], localAxles[i]);
            Quaternion pose = isSteering[i] ? Quaternion.AngleAxis(steerAngle, localUps[i]) * spin : spin;
            wheelTransforms[i].localRotation = pose * baseRotations[i];
            wheelTransforms[i].localPosition = localCenters[i] + pose * (basePositions[i] - localCenters[i]);
        }
    }

    // Mo hinh xe dap: goc lai = atan(chieu dai co so * do cong), do cong = goc xe xoay / quang duong di
    private void UpdateSteerAngle(float travel, float yawDelta)
    {
        if (Mathf.Abs(travel) > MIN_TRAVEL)
        {
            float curvature = yawDelta * Mathf.Deg2Rad / travel;
            float ackermann = Mathf.Atan(wheelbase * curvature) * Mathf.Rad2Deg;
            targetSteerAngle = Mathf.Clamp(ackermann, -maxSteerAngle, maxSteerAngle);
        }

        steerAngle = Mathf.MoveTowards(steerAngle, targetSteerAngle, steerSpeed * Time.deltaTime);
    }

    private bool HasValidWheels()
    {
        if (wheels == null || wheels.Length == 0)
        {
            return false;
        }

        for (int i = 0; i < wheels.Length; i++)
        {
            if (wheels[i] == null || wheels[i].transform.parent == null)
            {
                return false;
            }
        }

        return true;
    }
}
