using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

// Xe chay vong lap qua cac waypoint dat tay (diem cuoi tu noi ve diem dau), duong cong muot di qua dung tung diem,
// tu giam toc o khuc cua gat. Vi tri la ham thuan cua thoi gian -> dung ServerTime thi moi may thay xe cung cho
public class VehicleShuttle : MonoBehaviour
{
    private const int MIN_WAYPOINTS = 3;
    private const float SAMPLE_SPACING = 0.25f;
    private const float MIN_DISTANCE = 0.001f;
    private const float MIN_SPEED = 0.1f;
    // Chay 2 vong de gioi han tang/giam toc lan qua cho noi diem cuoi -> diem dau
    private const int SPEED_PASS_LAPS = 2;
    private const float GIZMO_WAYPOINT_RADIUS = 0.4f;
    // Tia do dat bat dau tren duong chay 2 m, dai 4 m: bat duoc mat dat cao/thap hon waypoint toi 2 m, van duoi mai nha
    private const float GROUND_RAY_START_HEIGHT = 2f;
    private const float GROUND_RAY_LENGTH = 4f;
    private const int GROUND_HIT_BUFFER_SIZE = 8;

    [Tooltip("Cac diem xe di qua, theo dung thu tu. Diem cuoi tu noi ve diem dau")]
    [SerializeField] private Transform[] waypoints;
    [Tooltip("Toc do toi da tren doan thang (m/s)")]
    [SerializeField] private float maxSpeed = 8f;
    [Tooltip("Toc do thap nhat khi vao cua gat (m/s)")]
    [SerializeField] private float minSpeed = 2.5f;
    [Tooltip("Do bam duong khi cua (m/s2). Cang nho xe cang giam toc nhieu o khuc cua")]
    [SerializeField] private float cornerGrip = 3f;
    [Tooltip("Gia toc tang toc / phanh (m/s2). Cang nho toc do doi cang tu tu")]
    [SerializeField] private float acceleration = 2.5f;
    [Tooltip("Lech vi tri xuat phat tren vong (0..1), dung khi nhieu xe chung mot duong")]
    [Range(0f, 1f)]
    [SerializeField] private float startOffset;
    [Tooltip("Do cao goc xe so voi mat dat (m). Tang neu banh lun xuong dat, giam neu xe lo lung")]
    [SerializeField] private float heightOffset = 0.15f;
    [Tooltip("Khoang cach tu goc object nay toi tam truc banh sau, ve phia duoi xe (m). Lamborghini trong project: 1.4")]
    [SerializeField] private float rearAxleOffset = 1.4f;
    [Tooltip("Bat: 4 banh do mat dat that ben duoi -> xe nang/ha, chui/nghieng theo mat duong go ghe")]
    [SerializeField] private bool followGround = true;
    [Tooltip("Layer mat dat de do. De Nothing = tu dung layer Ground")]
    [SerializeField] private LayerMask groundMask;
    [Tooltip("Khoang cach truc truoc - truc sau (m). Lamborghini trong project: 2.67")]
    [SerializeField] private float wheelbase = 2.67f;
    [Tooltip("Khoang cach banh trai - banh phai (m). Lamborghini trong project: 1.72")]
    [SerializeField] private float trackWidth = 1.72f;
    [Tooltip("Bat: dung gio server khi dang trong phien mang de moi may thay xe cung vi tri")]
    [SerializeField] private bool syncWithServerTime = true;
    [Tooltip("Tuy chon: Rigidbody (Is Kinematic) tren chinh object nay de xe va cham va day duoc vat the. De trong = chi di chuyen hinh anh")]
    [SerializeField] private Rigidbody body;

    private Vector3[] positions;
    private Vector3[] tangents;
    private float[] speeds;
    private float[] times;
    // Vi tri + huong xe tinh san tai tung diem mau luc load -> khi chay chi noi suy, khong raycast
    private Vector3[] posePositions;
    private Quaternion[] poseRotations;
    private float loopTime;
    private double serverTimeOffset;
    private readonly RaycastHit[] groundHits = new RaycastHit[GROUND_HIT_BUFFER_SIZE];

    void Awake()
    {
        if (!TryBuildPath())
        {
#if UNITY_EDITOR
            Debug.LogError($"{nameof(VehicleShuttle)} on '{name}' needs at least {MIN_WAYPOINTS} Waypoints assigned in the Inspector, with no empty slot. Component disabled.", this);
#endif
            enabled = false;
            return;
        }

        if (groundMask.value == 0)
        {
            groundMask = LayerMask.GetMask(Constants.LAYER_GROUND);
        }

#if UNITY_EDITOR
        if (body != null && !body.isKinematic)
        {
            Debug.LogError($"{nameof(VehicleShuttle)} on '{name}': Rigidbody must have Is Kinematic ticked, otherwise gravity fights the path.", this);
        }
#endif
    }

    // Start (khong Awake): collider mat dat trong scene phai san sang truoc khi do
    void Start()
    {
        BakePoses();
    }

    void Update()
    {
        RefreshServerTimeOffset();
        if (body != null)
        {
            return;
        }

        EvaluatePose(GetTime(), out Vector3 position, out Quaternion rotation);
        transform.SetPositionAndRotation(position, rotation);
    }

    // MovePosition cho Rigidbody kinematic van toc that -> day vat the dung vat ly; Interpolate tren Rigidbody lo phan muot hinh
    void FixedUpdate()
    {
        if (body == null)
        {
            return;
        }

        EvaluatePose(GetTime(), out Vector3 position, out Quaternion rotation);
        body.MovePosition(position);
        body.MoveRotation(rotation);
    }

#if UNITY_EDITOR
    // Sua thong so trong Play Mode thay ngay (do cao, toc do...) thay vi phai dung Play de Awake dung lai path
    void OnValidate()
    {
        if (Application.isPlaying && positions != null && TryBuildPath())
        {
            BakePoses();
        }
    }

    void OnDrawGizmosSelected()
    {
        if (!TryBuildPath())
        {
            return;
        }

        // Keo waypoint trong Play Mode lam doi so diem mau -> pose phai tinh lai cung luc, neu khong lech chi so mang
        if (Application.isPlaying)
        {
            BakePoses();
        }

        float speedRange = Mathf.Max(MIN_SPEED, maxSpeed - minSpeed);
        for (int i = 0; i < positions.Length; i++)
        {
            // Do = cham (khuc cua), xanh = nhanh: nhin la biet xe se phanh o dau
            Gizmos.color = Color.Lerp(Color.red, Color.green, (speeds[i] - minSpeed) / speedRange);
            Gizmos.DrawLine(positions[i], positions[(i + 1) % positions.Length]);
        }

        Gizmos.color = Color.yellow;
        for (int i = 0; i < waypoints.Length; i++)
        {
            Gizmos.DrawWireSphere(waypoints[i].position, GIZMO_WAYPOINT_RADIUS);
        }
    }
#endif

    // Toc do (m/s) va gia toc (m/s2, am = dang phanh) tai thoi diem hien tai, doc thang tu bang toc do cua duong chay
    public void GetMotion(out float speed, out float acceleration)
    {
        speed = 0f;
        acceleration = 0f;
        if (speeds == null || loopTime <= 0f)
        {
            return;
        }

        FindPhase(GetTime(), out int index, out int next, out float fraction);
        speed = Mathf.Lerp(speeds[index], speeds[next], fraction);
        float duration = times[index + 1] - times[index];
        acceleration = duration > 0f ? (speeds[next] - speeds[index]) / duration : 0f;
    }

    // Trong FixedUpdate, Time.timeAsDouble la gio fixed (deu tung buoc) con ServerTime chi cap nhat moi frame
    // -> luu do lech server-local moi frame, cong vao gio hien tai thay vi doc ServerTime truc tiep
    private double GetTime()
    {
        return Time.timeAsDouble + serverTimeOffset;
    }

    private void RefreshServerTimeOffset()
    {
        serverTimeOffset = 0d;
        if (!syncWithServerTime || NetworkSession.Instance == null)
        {
            return;
        }

        NetworkManager manager = NetworkSession.Instance.Manager;
        // Client dang ket noi chua dong bo gio -> ServerTime chua dung, tam dung gio local
        if (manager != null && (manager.IsServer || manager.IsConnectedClient))
        {
            serverTimeOffset = manager.ServerTime.Time - Time.timeAsDouble;
        }
    }

    private void EvaluatePose(double time, out Vector3 position, out Quaternion rotation)
    {
        FindPhase(time, out int index, out int next, out float fraction);
        position = Vector3.Lerp(posePositions[index], posePositions[next], fraction);
        rotation = Quaternion.Slerp(poseRotations[index], poseRotations[next], fraction);
    }

    private void FindPhase(double time, out int index, out int next, out float fraction)
    {
        float phase = (float)((time + startOffset * loopTime) % loopTime);
        index = FindSegment(phase);
        next = (index + 1) % speeds.Length;
        float duration = times[index + 1] - times[index];
        fraction = duration > 0f ? Mathf.Clamp01((phase - times[index]) / duration) : 0f;
    }

    // Mat duong la collider tinh, khong doi luc choi -> do 1 lan cho ca vong.
    // Mat duong ma di chuyen duoc thi phai goi lai ham nay
    private void BakePoses()
    {
        int count = positions.Length;
        Vector3[] newPosePositions = new Vector3[count];
        Quaternion[] newPoseRotations = new Quaternion[count];
        for (int i = 0; i < count; i++)
        {
            ComputePose(positions[i], tangents[i], out newPosePositions[i], out newPoseRotations[i]);
        }

        posePositions = newPosePositions;
        poseRotations = newPoseRotations;
    }

    private void ComputePose(Vector3 rearAxlePosition, Vector3 heading, out Vector3 position, out Quaternion rotation)
    {
        // Truc sau bam duong chay va xe huong theo tiep tuyen tai do: van toc truc sau luon doc than xe nen banh sau
        // khong truot ngang khi cua, dau xe tu vong rong ra ngoai nhu xe that. Dat tam xe o giua thi duoi xe quet ngang
        Vector3 flatHeading = Vector3.ProjectOnPlane(heading, Vector3.up);
        if (!followGround || flatHeading.sqrMagnitude <= 0f)
        {
            rotation = heading.sqrMagnitude > 0f ? Quaternion.LookRotation(heading, Vector3.up) : transform.rotation;
            position = rearAxlePosition + rotation * Vector3.forward * rearAxleOffset;
            return;
        }

        // Waypoint chi biet do cao tai cho dat diem, giua 2 diem mat dat go ghe -> 4 banh tu do dat ben duoi,
        // than xe chui/nghieng theo mat phang 4 diem tiep dat
        Vector3 forward = flatHeading.normalized;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector3 halfTrack = right * (trackWidth * 0.5f);
        Vector3 frontAxle = rearAxlePosition + forward * wheelbase;
        float referenceHeight = rearAxlePosition.y - heightOffset;
        float rearLeft = SampleGroundHeight(rearAxlePosition - halfTrack, referenceHeight);
        float rearRight = SampleGroundHeight(rearAxlePosition + halfTrack, referenceHeight);
        float frontLeft = SampleGroundHeight(frontAxle - halfTrack, referenceHeight);
        float frontRight = SampleGroundHeight(frontAxle + halfTrack, referenceHeight);

        float rearHeight = 0.5f * (rearLeft + rearRight);
        float frontHeight = 0.5f * (frontLeft + frontRight);
        float leftHeight = 0.5f * (rearLeft + frontLeft);
        float rightHeight = 0.5f * (rearRight + frontRight);
        Vector3 tiltedForward = (forward * wheelbase + Vector3.up * (frontHeight - rearHeight)).normalized;
        Vector3 tiltedRight = (right * trackWidth + Vector3.up * (rightHeight - leftHeight)).normalized;
        rotation = Quaternion.LookRotation(tiltedForward, Vector3.Cross(tiltedForward, tiltedRight));
        Vector3 rearGround = new Vector3(rearAxlePosition.x, rearHeight, rearAxlePosition.z);
        position = rearGround + rotation * (Vector3.forward * rearAxleOffset + Vector3.up * heightOffset);
    }

    // Bam thang vao mat dat, KHONG loc tre theo thoi gian: loc tre lam xe lo lung khi xuong doc / chim khi len doc
    // (doc dau duong 0.34 m, 8 m/s -> lech ~7 cm). Banh gan cung vao than nen than phai theo dat ngay
    private float SampleGroundHeight(Vector3 point, float referenceHeight)
    {
        Vector3 origin = new Vector3(point.x, referenceHeight + GROUND_RAY_START_HEIGHT, point.z);
        int hitCount = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, GROUND_RAY_LENGTH, groundMask, QueryTriggerInteraction.Ignore);
        float highest = float.NegativeInfinity;
        for (int i = 0; i < hitCount; i++)
        {
            // Bo qua collider cua chinh xe phong khi xe bi dat nham vao layer mat dat
            if (!groundHits[i].transform.IsChildOf(transform) && groundHits[i].point.y > highest)
            {
                highest = groundHits[i].point.y;
            }
        }

        return float.IsNegativeInfinity(highest) ? referenceHeight : highest;
    }

    // Dung vao mang tam roi moi gan field: Gizmo goi lai trong Play Mode ma loi thi path dang chay khong bi hong
    private bool TryBuildPath()
    {
        if (waypoints == null || waypoints.Length < MIN_WAYPOINTS)
        {
            return false;
        }

        int waypointCount = waypoints.Length;
        for (int i = 0; i < waypointCount; i++)
        {
            if (waypoints[i] == null)
            {
                return false;
            }
        }

        Vector3[] controlPoints = new Vector3[waypointCount];
        for (int i = 0; i < waypointCount; i++)
        {
            controlPoints[i] = waypoints[i].position + Vector3.up * heightOffset;
        }

        // Tiep tuyen dai bang doan ke NGAN hon: doan thang dai canh khuc quay dau ngan khong bi phinh ra mep duong
        // (Catmull-Rom keo dan tiep tuyen theo doan dai -> lech ~3 m)
        Vector3[] controlTangents = new Vector3[waypointCount];
        for (int i = 0; i < waypointCount; i++)
        {
            Vector3 previous = controlPoints[(i - 1 + waypointCount) % waypointCount];
            Vector3 next = controlPoints[(i + 1) % waypointCount];
            float limit = Mathf.Min(Vector3.Distance(previous, controlPoints[i]), Vector3.Distance(controlPoints[i], next));
            controlTangents[i] = (next - previous).normalized * limit;
        }

        List<Vector3> sampled = new List<Vector3>();
        for (int i = 0; i < waypointCount; i++)
        {
            int next = (i + 1) % waypointCount;
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(controlPoints[i], controlPoints[next]) / SAMPLE_SPACING));
            for (int step = 0; step < steps; step++)
            {
                sampled.Add(EvaluateHermite(controlPoints[i], controlTangents[i], controlPoints[next], controlTangents[next], (float)step / steps));
            }
        }

        Vector3[] newPositions = sampled.ToArray();
        int count = newPositions.Length;
        float[] lengths = new float[count];
        float totalLength = 0f;
        for (int i = 0; i < count; i++)
        {
            lengths[i] = Vector3.Distance(newPositions[i], newPositions[(i + 1) % count]);
            totalLength += lengths[i];
        }

        if (totalLength <= MIN_DISTANCE)
        {
            return false;
        }

        Vector3[] newTangents = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            newTangents[i] = (newPositions[(i + 1) % count] - newPositions[(i - 1 + count) % count]).normalized;
        }

        float[] newSpeeds = BuildSpeedProfile(newPositions, lengths);
        float[] newTimes = new float[count + 1];
        for (int i = 0; i < count; i++)
        {
            float averageSpeed = 0.5f * (newSpeeds[i] + newSpeeds[(i + 1) % count]);
            newTimes[i + 1] = newTimes[i] + lengths[i] / Mathf.Max(MIN_SPEED, averageSpeed);
        }

        positions = newPositions;
        tangents = newTangents;
        speeds = newSpeeds;
        times = newTimes;
        loopTime = newTimes[count];
        return true;
    }

    private float[] BuildSpeedProfile(Vector3[] points, float[] lengths)
    {
        int count = points.Length;
        float top = Mathf.Max(MIN_SPEED, maxSpeed);
        float bottom = Mathf.Clamp(minSpeed, MIN_SPEED, top);
        float grip = Mathf.Max(MIN_SPEED, cornerGrip);
        float accel = Mathf.Max(MIN_SPEED, acceleration);
        float[] result = new float[count];

        for (int i = 0; i < count; i++)
        {
            Vector3 incoming = points[i] - points[(i - 1 + count) % count];
            Vector3 outgoing = points[(i + 1) % count] - points[i];
            float arc = 0.5f * (incoming.magnitude + outgoing.magnitude);
            float curvature = arc > MIN_DISTANCE ? Vector3.Angle(incoming, outgoing) * Mathf.Deg2Rad / arc : 0f;
            // v = sqrt(grip / do cong): luc ly tam khi cua khong vuot qua do bam duong
            float cornerSpeed = curvature > MIN_DISTANCE ? Mathf.Sqrt(grip / curvature) : top;
            result[i] = Mathf.Clamp(cornerSpeed, bottom, top);
        }

        // Chieu xuoi gioi han tang toc sau khuc cua, chieu nguoc gioi han phanh truoc khuc cua
        int passLength = count * SPEED_PASS_LAPS;
        for (int step = 1; step <= passLength; step++)
        {
            int i = step % count;
            int previous = (step - 1) % count;
            result[i] = Mathf.Min(result[i], Mathf.Sqrt(result[previous] * result[previous] + 2f * accel * lengths[previous]));
        }

        for (int step = passLength - 1; step >= 0; step--)
        {
            int i = step % count;
            int next = (step + 1) % count;
            result[i] = Mathf.Min(result[i], Mathf.Sqrt(result[next] * result[next] + 2f * accel * lengths[i]));
        }

        return result;
    }

    private int FindSegment(float phase)
    {
        int low = 0;
        int high = times.Length - 2;
        while (low < high)
        {
            int middle = (low + high + 1) / 2;
            if (times[middle] <= phase)
            {
                low = middle;
            }
            else
            {
                high = middle - 1;
            }
        }

        return low;
    }

    // Cubic Hermite, u chay 0..1 tu start toi end
    private static Vector3 EvaluateHermite(Vector3 start, Vector3 startTangent, Vector3 end, Vector3 endTangent, float u)
    {
        float u2 = u * u;
        float u3 = u2 * u;
        return (2f * u3 - 3f * u2 + 1f) * start
            + (u3 - 2f * u2 + u) * startTangent
            + (-2f * u3 + 3f * u2) * end
            + (u3 - u2) * endTangent;
    }
}
