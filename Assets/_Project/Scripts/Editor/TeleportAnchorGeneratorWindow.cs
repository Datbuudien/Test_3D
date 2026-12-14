using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

// Quet collider cua map (BG) roi rai Snap Teleport Anchor deu khap cho dung duoc: mat dat, box, bục.
// Khoang cach luoi tinh tu tam teleport -> diem ke nhau luon teleport toi duoc. Luoi luc giac: cach deu hon luoi vuong.
// Bo diem: doc qua, sat mep, bi tuong/cay chan than nguoi, tren mai nha cao, tren duong xe chay, khong toi duoc tu cho spawn.
// Chay lai = xoa het anchor cu trong TeleportPoints roi sinh moi (Ctrl+Z hoan tac duoc)
public class TeleportAnchorGeneratorWindow : EditorWindow
{
    private const string MENU_OPEN = "Tools/Test3D/Teleport Anchor Generator";
    private const string WINDOW_TITLE = "Teleport Anchors";
    private const string DIALOG_OK = "OK";
    private const string DIALOG_CANCEL = "Cancel";
    private const string LOG_PREFIX = "[TeleportAnchorGenerator]";
    private const string DEFAULT_MAP_ROOT_NAME = "BG";
    private const string ROOT_NAME = "TeleportPoints";
    private const string ANCHOR_NAME_FORMAT = "TP_{0:000}";
    private const string PREFAB_SEARCH_FILTER = "\"Snap Teleport Anchor\" t:Prefab";
    private const string PROJECT_FOLDER = "Assets/_Project/";
    private const string PREFS_PREFAB_GUID = "Test3D.TeleportAnchorGenerator.PrefabGuid";
    private const string WAYPOINTS_PROPERTY = "waypoints";
    private const string SPAWN_POINTS_PROPERTY = "spawnPoints";
    private const string UNDO_GENERATE = "Generate Teleport Anchors";
    private const string UNDO_CLEAR = "Clear Teleport Anchors";

    // Luoi cach = 75% tam teleport: hut 1 diem (bi loai) van con diem khac trong tam
    private const float SPACING_RATIO = 0.75f;
    // sqrt(3)/2: khoang cach hang cua luoi luc giac deu
    private const float HEX_ROW_RATIO = 0.8660254f;
    // Diem luoi roi vao tuong / mep thi thu lech quanh do mot chut truoc khi bo
    private const float SEARCH_RADIUS_RATIO = 0.3f;
    private const int SEARCH_DIRECTIONS = 6;
    private const float RAY_START_ABOVE = 1f;
    private const float RAY_EXTRA_LENGTH = 2f;
    // Kiem tra mat phang quanh diem: tia ngan tu ngang hong xuong, khong cham tan cay / mai phia tren
    private const float EDGE_PROBE_HEIGHT = 0.5f;
    private const float EDGE_HEIGHT_TOLERANCE = 0.15f;
    // Capsule than nguoi nhac len khoi san de doc nhe khong bi tinh la chan
    private const float CLEARANCE_LIFT = 0.2f;
    // Box thap hon muc nay coi nhu mat dat (via he, tam lot), luoi da phu
    private const float MIN_ELEVATION = 0.3f;
    private const float ELEVATED_MIN_SEPARATION = 1.5f;
    // Diem mat dat qua gan anchor tren box thi bo cho do roi
    private const float ELEVATED_CLEAR_RATIO = 0.5f;
    // Tam nhin tu mat nguoi dung o diem A toi chan diem B: bi chan = khong teleport duoc
    private const float EYE_HEIGHT = 1.5f;
    private const float TARGET_LIFT = 0.3f;
    private const float MIN_TELEPORT_DISTANCE = 2f;
    private const float MAX_SLOPE_LIMIT = 45f;
    private const int MAX_ANCHORS_WITHOUT_CONFIRM = 300;

    [SerializeField] private GameObject mapRoot;
    [SerializeField] private GameObject anchorPrefab;
    [SerializeField] private float maxTeleportDistance = 8f;
    [SerializeField] private float maxStandHeight = 2.5f;
    [SerializeField] private float maxSlopeAngle = 20f;
    [SerializeField] private float playerRadius = 0.35f;
    [SerializeField] private float playerHeight = 1.8f;
    [SerializeField] private float minTopSize = 0.6f;
    [SerializeField] private bool avoidVehiclePath = true;
    [SerializeField] private float vehicleClearance = 3f;
    [SerializeField] private bool requireReachableFromSpawn = true;
    [SerializeField] private bool removeGroundAreas = true;
    [SerializeField] private float surfaceOffset = 0.01f;

    private readonly List<Collider> mapColliderList = new List<Collider>();
    private readonly HashSet<Collider> mapColliders = new HashSet<Collider>();
    private Bounds mapBounds;
    private GameObject measuredRoot;
    private Vector2 scroll;

    private float Spacing => maxTeleportDistance * SPACING_RATIO;

    [MenuItem(MENU_OPEN)]
    private static void Open()
    {
        GetWindow<TeleportAnchorGeneratorWindow>(WINDOW_TITLE);
    }

    void OnEnable()
    {
        if (anchorPrefab == null)
        {
            anchorPrefab = LoadDefaultPrefab();
        }

        if (mapRoot == null)
        {
            mapRoot = FindDefaultMapRoot();
        }
    }

    void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.HelpBox(
            "Scans the map colliders and spreads teleport anchors evenly over every standable spot " +
            "(ground, boxes, platforms) that can be reached from the player spawn. " +
            "Generate again to replace the previous anchors (Ctrl+Z to undo).",
            MessageType.Info);

        mapRoot = (GameObject)EditorGUILayout.ObjectField(new GUIContent("Map Root", "Object cha chua toan bo map (BG)."), mapRoot, typeof(GameObject), true);
        EditorGUI.BeginChangeCheck();
        anchorPrefab = (GameObject)EditorGUILayout.ObjectField("Anchor Prefab", anchorPrefab, typeof(GameObject), false);
        if (EditorGUI.EndChangeCheck() && anchorPrefab != null)
        {
            EditorPrefs.SetString(PREFS_PREFAB_GUID, AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(anchorPrefab)));
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Distribution", EditorStyles.boldLabel);
        maxTeleportDistance = Mathf.Max(MIN_TELEPORT_DISTANCE, EditorGUILayout.FloatField(
            new GUIContent("Max Teleport Distance", "Tam teleport thoai mai (m). Luoi cach = 75% gia tri nay."), maxTeleportDistance));
        EditorGUILayout.LabelField("Grid Spacing", $"{Spacing:0.0} m");
        maxStandHeight = EditorGUILayout.FloatField(new GUIContent("Max Stand Height", "Cho dung cao hon mat dat qua muc nay (mai nha, dinh tuong) bi bo."), maxStandHeight);
        maxSlopeAngle = EditorGUILayout.Slider(new GUIContent("Max Slope", "Mat doc hon goc nay khong dat anchor."), maxSlopeAngle, 0f, MAX_SLOPE_LIMIT);
        minTopSize = EditorGUILayout.FloatField(new GUIContent("Min Box Top Size", "Mat box hep hon muc nay (cot, rao) khong dat anchor."), minTopSize);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Player", EditorStyles.boldLabel);
        playerRadius = EditorGUILayout.FloatField(new GUIContent("Radius", "Ban kinh CharacterController: kiem tra du cho dung, khong sat mep."), playerRadius);
        playerHeight = EditorGUILayout.FloatField(new GUIContent("Height", "Chieu cao than: duoi tan cay / mai thap thi bo."), playerHeight);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Filters", EditorStyles.boldLabel);
        avoidVehiclePath = EditorGUILayout.Toggle(new GUIContent("Avoid Vehicle Path", "Khong dat anchor tren duong xe chay (VehicleShuttle)."), avoidVehiclePath);
        if (avoidVehiclePath)
        {
            vehicleClearance = EditorGUILayout.FloatField(new GUIContent("Vehicle Clearance", "Cach tim duong xe it nhat (m)."), vehicleClearance);
        }

        requireReachableFromSpawn = EditorGUILayout.Toggle(new GUIContent("Reachable From Spawn", "Chi giu diem teleport noi tiep duoc tu spawn point (bo vung ngoai tuong rao)."), requireReachableFromSpawn);
        removeGroundAreas = EditorGUILayout.Toggle(new GUIContent("Remove Teleport Areas", "Go Teleportation Area tren mat duong cu -> chi con teleport toi anchor."), removeGroundAreas);
        surfaceOffset = EditorGUILayout.FloatField(new GUIContent("Surface Offset", "Nang anchor khoi mat san (m) de khong nhap nhay."), surfaceOffset);

        EditorGUILayout.Space();
        DrawMapInfo();
        using (new EditorGUI.DisabledScope(mapRoot == null || anchorPrefab == null))
        {
            if (GUILayout.Button("Generate", GUILayout.Height(EditorGUIUtility.singleLineHeight * 2f)))
            {
                Generate();
            }
        }

        using (new EditorGUI.DisabledScope(mapRoot == null))
        {
            if (GUILayout.Button("Clear Anchors"))
            {
                Clear();
            }
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawMapInfo()
    {
        if (mapRoot == null)
        {
            EditorGUILayout.HelpBox("Assign the map root (BG).", MessageType.Warning);
            return;
        }

        if (measuredRoot != mapRoot)
        {
            Measure();
        }

        if (mapColliderList.Count == 0)
        {
            EditorGUILayout.HelpBox($"'{mapRoot.name}' has no colliders.", MessageType.Warning);
            return;
        }

        Vector3 size = mapBounds.size;
        int columns = Mathf.Max(1, Mathf.FloorToInt(size.x / Spacing));
        int rows = Mathf.Max(1, Mathf.FloorToInt(size.z / (Spacing * HEX_ROW_RATIO)));
        EditorGUILayout.HelpBox(
            $"Map: {size.x:0} x {size.z:0} m (height {size.y:0.0} m), {mapColliderList.Count} colliders.\n" +
            $"Grid: ~{columns} x {rows} = {columns * rows} sample points before filtering.",
            MessageType.None);
    }

    private static GameObject LoadDefaultPrefab()
    {
        string savedGuid = EditorPrefs.GetString(PREFS_PREFAB_GUID, string.Empty);
        if (!string.IsNullOrEmpty(savedGuid))
        {
            GameObject saved = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(savedGuid));
            if (saved != null)
            {
                return saved;
            }
        }

        // Uu tien ban copy trong _Project: xoa Samples thi tool van chay
        string fallbackPath = null;
        foreach (string guid in AssetDatabase.FindAssets(PREFAB_SEARCH_FILTER))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith(PROJECT_FOLDER))
            {
                return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }

            if (fallbackPath == null)
            {
                fallbackPath = path;
            }
        }

        return fallbackPath != null ? AssetDatabase.LoadAssetAtPath<GameObject>(fallbackPath) : null;
    }

    private static GameObject FindDefaultMapRoot()
    {
        foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
        {
            if (root.name == DEFAULT_MAP_ROOT_NAME)
            {
                return root;
            }
        }

        return null;
    }

    private void Measure()
    {
        measuredRoot = mapRoot;
        mapColliderList.Clear();
        mapColliders.Clear();
        if (mapRoot == null)
        {
            return;
        }

        foreach (Collider collider in mapRoot.GetComponentsInChildren<Collider>())
        {
            if (!collider.enabled || collider.isTrigger)
            {
                continue;
            }

            if (mapColliderList.Count == 0)
            {
                mapBounds = collider.bounds;
            }
            else
            {
                mapBounds.Encapsulate(collider.bounds);
            }

            mapColliderList.Add(collider);
            mapColliders.Add(collider);
        }
    }

    private void Generate()
    {
        if (anchorPrefab.GetComponentInChildren<TeleportationAnchor>(true) == null)
        {
            EditorUtility.DisplayDialog(WINDOW_TITLE, $"'{anchorPrefab.name}' has no TeleportationAnchor component.", DIALOG_OK);
            return;
        }

        // Edit mode khong tu dong bo transform sang physics -> raycast co the trung vi tri cu
        Physics.SyncTransforms();
        Measure();
        if (mapColliderList.Count == 0)
        {
            EditorUtility.DisplayDialog(WINDOW_TITLE, $"'{mapRoot.name}' has no colliders to stand on.", DIALOG_OK);
            return;
        }

        float minNormalY = Mathf.Cos(maxSlopeAngle * Mathf.Deg2Rad);
        List<Vector3> elevated = FindElevatedTops(minNormalY);
        List<Vector3> ground = SampleGrid(minNormalY);
        RemoveNearHorizontal(ground, elevated, Spacing * ELEVATED_CLEAR_RATIO);

        List<Vector3> points = new List<Vector3>(elevated);
        points.AddRange(ground);

        int removedByVehicle = 0;
        if (avoidVehiclePath)
        {
            int before = points.Count;
            RemoveNearVehiclePaths(points);
            removedByVehicle = before - points.Count;
        }

        int removedUnreachable = 0;
        string reachNote = string.Empty;
        if (requireReachableFromSpawn)
        {
            List<Vector3> seeds = CollectSpawnPositions(mapRoot.scene);
            if (seeds.Count == 0)
            {
                reachNote = "\nNo NetworkPlayerSpawner spawn points found: reachability check skipped.";
            }
            else
            {
                int before = points.Count;
                points = KeepReachable(points, seeds);
                removedUnreachable = before - points.Count;
            }
        }

        if (points.Count == 0)
        {
            EditorUtility.DisplayDialog(WINDOW_TITLE, "No standable spot found. Try a larger Max Stand Height / Max Slope or a smaller player Radius.", DIALOG_OK);
            return;
        }

        if (points.Count > MAX_ANCHORS_WITHOUT_CONFIRM &&
            !EditorUtility.DisplayDialog(WINDOW_TITLE, $"This will create {points.Count} anchors. Continue?", DIALOG_OK, DIALOG_CANCEL))
        {
            return;
        }

        Undo.SetCurrentGroupName(UNDO_GENERATE);
        int undoGroup = Undo.GetCurrentGroup();
        Transform root = GetOrCreateRoot(mapRoot.scene);
        DestroyChildren(root);
        for (int i = 0; i < points.Count; i++)
        {
            CreateAnchor(root, points[i], i);
        }

        int removedAreas = removeGroundAreas ? RemoveTeleportationAreas(mapRoot) : 0;
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(mapRoot.scene);
        Selection.activeGameObject = root.gameObject;

        int elevatedKept = CountElevatedKept(points, elevated);
        string summary =
            $"Created {points.Count} anchors ({elevatedKept} on boxes / platforms, {points.Count - elevatedKept} on the ground).\n" +
            $"Grid spacing {Spacing:0.0} m.\n" +
            $"Skipped: {removedByVehicle} on the vehicle path, {removedUnreachable} unreachable from spawn.\n" +
            $"Removed {removedAreas} old Teleportation Area component(s)." + reachNote;
        Debug.Log($"{LOG_PREFIX} {summary}");
        EditorUtility.DisplayDialog(WINDOW_TITLE, summary + "\n\nPress Ctrl+S to save the scene.", DIALOG_OK);
    }

    private void Clear()
    {
        Transform root = FindRoot(mapRoot.scene);
        if (root == null || root.childCount == 0)
        {
            EditorUtility.DisplayDialog(WINDOW_TITLE, "There are no generated anchors to clear.", DIALOG_OK);
            return;
        }

        Undo.SetCurrentGroupName(UNDO_CLEAR);
        int undoGroup = Undo.GetCurrentGroup();
        DestroyChildren(root);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(mapRoot.scene);
    }

    // Box / bục nho hon o luoi de bi luoi bo qua -> dat rieng 1 anchor giua mat tren moi cai
    private List<Vector3> FindElevatedTops(float minNormalY)
    {
        List<Vector3> result = new List<Vector3>();
        foreach (Collider collider in mapColliderList)
        {
            Bounds bounds = collider.bounds;
            float footprintMax = Mathf.Max(bounds.size.x, bounds.size.z);
            float footprintMin = Mathf.Min(bounds.size.x, bounds.size.z);
            if (footprintMax > Spacing || footprintMin < minTopSize)
            {
                continue;
            }

            List<RaycastHit> hits = RaycastMapDown(new Vector3(bounds.center.x, mapBounds.max.y + RAY_START_ABOVE, bounds.center.z));
            // Phai la mat tren cua chinh box nay, khong bi vat khac che phia tren
            if (hits.Count == 0 || hits[0].collider != collider || hits[0].normal.y < minNormalY)
            {
                continue;
            }

            Vector3 top = hits[0].point;
            float groundY = hits.Count > 1 ? hits[hits.Count - 1].point.y : bounds.min.y;
            float elevation = top.y - groundY;
            if (elevation < MIN_ELEVATION || elevation > maxStandHeight)
            {
                continue;
            }

            if (!HasClearance(top) || IsNear(result, top, ELEVATED_MIN_SEPARATION))
            {
                continue;
            }

            result.Add(top);
        }

        return result;
    }

    private List<Vector3> SampleGrid(float minNormalY)
    {
        List<Vector3> result = new List<Vector3>();
        float spacing = Spacing;
        float rowStep = spacing * HEX_ROW_RATIO;
        float half = spacing * 0.5f;
        int row = 0;
        for (float z = mapBounds.min.z + half; z <= mapBounds.max.z - half; z += rowStep)
        {
            float offset = row % 2 == 0 ? 0f : half;
            for (float x = mapBounds.min.x + half + offset; x <= mapBounds.max.x - half; x += spacing)
            {
                if (TryFindStandPointNear(x, z, spacing * SEARCH_RADIUS_RATIO, minNormalY, out Vector3 point))
                {
                    result.Add(point);
                }
            }

            row++;
        }

        return result;
    }

    private bool TryFindStandPointNear(float x, float z, float searchRadius, float minNormalY, out Vector3 point)
    {
        if (TryGetStandPoint(x, z, minNormalY, out point))
        {
            return true;
        }

        for (int i = 0; i < SEARCH_DIRECTIONS; i++)
        {
            float angle = i * Mathf.PI * 2f / SEARCH_DIRECTIONS;
            float sampleX = x + Mathf.Cos(angle) * searchRadius;
            float sampleZ = z + Mathf.Sin(angle) * searchRadius;
            if (TryGetStandPoint(sampleX, sampleZ, minNormalY, out point))
            {
                return true;
            }
        }

        return false;
    }

    private bool TryGetStandPoint(float x, float z, float minNormalY, out Vector3 point)
    {
        point = Vector3.zero;
        List<RaycastHit> hits = RaycastMapDown(new Vector3(x, mapBounds.max.y + RAY_START_ABOVE, z));
        if (hits.Count == 0)
        {
            return false;
        }

        RaycastHit top = hits[0];
        if (top.normal.y < minNormalY)
        {
            return false;
        }

        // Mat tren cao hon mat dat thap nhat qua nhieu = mai nha / dinh tuong / tan cay
        float groundY = hits[hits.Count - 1].point.y;
        if (top.point.y - groundY > maxStandHeight)
        {
            return false;
        }

        if (!IsFlatAround(top.point) || !HasClearance(top.point))
        {
            return false;
        }

        point = top.point;
        return true;
    }

    // Du rong cho 1 nguoi: 4 diem quanh ban kinh than deu co san cung do cao (khong sat mep box / bac thang)
    private bool IsFlatAround(Vector3 center)
    {
        Vector3[] directions = { Vector3.forward, Vector3.back, Vector3.left, Vector3.right };
        float length = EDGE_PROBE_HEIGHT + EDGE_HEIGHT_TOLERANCE * 2f;
        foreach (Vector3 direction in directions)
        {
            Vector3 origin = center + direction * playerRadius + Vector3.up * EDGE_PROBE_HEIGHT;
            List<RaycastHit> hits = RaycastMap(origin, Vector3.down, length);
            if (hits.Count == 0 || Mathf.Abs(hits[0].point.y - center.y) > EDGE_HEIGHT_TOLERANCE)
            {
                return false;
            }
        }

        return true;
    }

    private bool HasClearance(Vector3 feet)
    {
        Vector3 bottom = feet + Vector3.up * (playerRadius + CLEARANCE_LIFT);
        Vector3 top = feet + Vector3.up * Mathf.Max(playerHeight - playerRadius, playerRadius + CLEARANCE_LIFT);
        Collider[] overlaps = Physics.OverlapCapsule(bottom, top, playerRadius, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        foreach (Collider overlap in overlaps)
        {
            if (mapColliders.Contains(overlap))
            {
                return false;
            }
        }

        return true;
    }

    private List<RaycastHit> RaycastMapDown(Vector3 origin)
    {
        return RaycastMap(origin, Vector3.down, mapBounds.size.y + RAY_START_ABOVE + RAY_EXTRA_LENGTH);
    }

    // Chi tinh collider cua map: bo qua xe, nguoi choi, anchor cu
    private List<RaycastHit> RaycastMap(Vector3 origin, Vector3 direction, float length)
    {
        RaycastHit[] all = Physics.RaycastAll(origin, direction, length, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        List<RaycastHit> hits = new List<RaycastHit>();
        foreach (RaycastHit hit in all)
        {
            if (mapColliders.Contains(hit.collider))
            {
                hits.Add(hit);
            }
        }

        hits.Sort(CompareByDistance);
        return hits;
    }

    private static int CompareByDistance(RaycastHit a, RaycastHit b)
    {
        return a.distance.CompareTo(b.distance);
    }

    private bool IsSegmentBlocked(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        float length = delta.magnitude;
        if (length <= Mathf.Epsilon)
        {
            return false;
        }

        return RaycastMap(from, delta / length, length).Count > 0;
    }

    private void RemoveNearVehiclePaths(List<Vector3> points)
    {
        List<List<Vector3>> paths = CollectVehiclePaths(mapRoot.scene);
        if (paths.Count == 0)
        {
            return;
        }

        float clearanceSqr = vehicleClearance * vehicleClearance;
        for (int i = points.Count - 1; i >= 0; i--)
        {
            if (IsNearAnyPath(points[i], paths, clearanceSqr))
            {
                points.RemoveAt(i);
            }
        }
    }

    // Duong xe la vong kin (VehicleShuttle noi diem cuoi ve diem dau)
    private static bool IsNearAnyPath(Vector3 point, List<List<Vector3>> paths, float clearanceSqr)
    {
        Vector2 p = new Vector2(point.x, point.z);
        foreach (List<Vector3> path in paths)
        {
            for (int i = 0; i < path.Count; i++)
            {
                Vector3 a = path[i];
                Vector3 b = path[(i + 1) % path.Count];
                if (DistanceToSegmentSqr(p, new Vector2(a.x, a.z), new Vector2(b.x, b.z)) < clearanceSqr)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static float DistanceToSegmentSqr(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float lengthSqr = ab.sqrMagnitude;
        float t = lengthSqr > Mathf.Epsilon ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSqr) : 0f;
        return (p - (a + ab * t)).sqrMagnitude;
    }

    private static List<List<Vector3>> CollectVehiclePaths(Scene scene)
    {
        List<List<Vector3>> paths = new List<List<Vector3>>();
        foreach (VehicleShuttle shuttle in Object.FindObjectsByType<VehicleShuttle>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (shuttle.gameObject.scene != scene)
            {
                continue;
            }

            List<Vector3> path = ReadTransformArray(shuttle, WAYPOINTS_PROPERTY);
            if (path.Count >= 2)
            {
                paths.Add(path);
            }
        }

        return paths;
    }

    private static List<Vector3> CollectSpawnPositions(Scene scene)
    {
        List<Vector3> seeds = new List<Vector3>();
        foreach (NetworkPlayerSpawner spawner in Object.FindObjectsByType<NetworkPlayerSpawner>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (spawner.gameObject.scene == scene)
            {
                seeds.AddRange(ReadTransformArray(spawner, SPAWN_POINTS_PROPERTY));
            }
        }

        return seeds;
    }

    private static List<Vector3> ReadTransformArray(Object target, string propertyName)
    {
        List<Vector3> positions = new List<Vector3>();
        SerializedProperty array = new SerializedObject(target).FindProperty(propertyName);
        if (array == null || !array.isArray)
        {
            return positions;
        }

        for (int i = 0; i < array.arraySize; i++)
        {
            Transform element = array.GetArrayElementAtIndex(i).objectReferenceValue as Transform;
            if (element != null)
            {
                positions.Add(element.position);
            }
        }

        return positions;
    }

    // Loang tu diem gan spawn nhat: A -> B duoc neu trong tam teleport va mat nguoi o A nhin thay chan B
    private List<Vector3> KeepReachable(List<Vector3> points, List<Vector3> seeds)
    {
        bool[] visited = new bool[points.Count];
        Queue<int> queue = new Queue<int>();
        foreach (Vector3 seed in seeds)
        {
            int nearest = FindNearest(points, seed);
            if (nearest >= 0 && !visited[nearest])
            {
                visited[nearest] = true;
                queue.Enqueue(nearest);
            }
        }

        float rangeSqr = maxTeleportDistance * maxTeleportDistance;
        while (queue.Count > 0)
        {
            Vector3 from = points[queue.Dequeue()];
            for (int j = 0; j < points.Count; j++)
            {
                if (visited[j])
                {
                    continue;
                }

                Vector3 to = points[j];
                Vector2 horizontal = new Vector2(to.x - from.x, to.z - from.z);
                if (horizontal.sqrMagnitude > rangeSqr || Mathf.Abs(to.y - from.y) > maxStandHeight)
                {
                    continue;
                }

                if (IsSegmentBlocked(from + Vector3.up * EYE_HEIGHT, to + Vector3.up * TARGET_LIFT))
                {
                    continue;
                }

                visited[j] = true;
                queue.Enqueue(j);
            }
        }

        List<Vector3> reachable = new List<Vector3>();
        for (int i = 0; i < points.Count; i++)
        {
            if (visited[i])
            {
                reachable.Add(points[i]);
            }
        }

        return reachable;
    }

    private static int FindNearest(List<Vector3> points, Vector3 target)
    {
        int nearest = -1;
        float bestSqr = float.MaxValue;
        for (int i = 0; i < points.Count; i++)
        {
            float distanceSqr = (points[i] - target).sqrMagnitude;
            if (distanceSqr < bestSqr)
            {
                bestSqr = distanceSqr;
                nearest = i;
            }
        }

        return nearest;
    }

    private static bool IsNear(List<Vector3> points, Vector3 target, float distance)
    {
        float distanceSqr = distance * distance;
        foreach (Vector3 point in points)
        {
            if ((point - target).sqrMagnitude < distanceSqr)
            {
                return true;
            }
        }

        return false;
    }

    private static void RemoveNearHorizontal(List<Vector3> points, List<Vector3> obstacles, float distance)
    {
        float distanceSqr = distance * distance;
        for (int i = points.Count - 1; i >= 0; i--)
        {
            Vector2 p = new Vector2(points[i].x, points[i].z);
            foreach (Vector3 obstacle in obstacles)
            {
                if ((p - new Vector2(obstacle.x, obstacle.z)).sqrMagnitude < distanceSqr)
                {
                    points.RemoveAt(i);
                    break;
                }
            }
        }
    }

    private static int CountElevatedKept(List<Vector3> points, List<Vector3> elevated)
    {
        HashSet<Vector3> elevatedSet = new HashSet<Vector3>(elevated);
        int count = 0;
        foreach (Vector3 point in points)
        {
            if (elevatedSet.Contains(point))
            {
                count++;
            }
        }

        return count;
    }

    private static Transform FindRoot(Scene scene)
    {
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            if (rootObject.name == ROOT_NAME)
            {
                return rootObject.transform;
            }
        }

        return null;
    }

    private static Transform GetOrCreateRoot(Scene scene)
    {
        Transform existing = FindRoot(scene);
        if (existing != null)
        {
            return existing;
        }

        GameObject root = new GameObject(ROOT_NAME);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, UNDO_GENERATE);
        return root.transform;
    }

    private static void DestroyChildren(Transform root)
    {
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            Undo.DestroyObjectImmediate(root.GetChild(i).gameObject);
        }
    }

    private void CreateAnchor(Transform root, Vector3 point, int index)
    {
        GameObject anchor = (GameObject)PrefabUtility.InstantiatePrefab(anchorPrefab, root.gameObject.scene);
        anchor.name = string.Format(ANCHOR_NAME_FORMAT, index);
        anchor.transform.SetParent(root, false);
        anchor.transform.SetPositionAndRotation(point + Vector3.up * surfaceOffset, Quaternion.identity);

        // Giong Teleportation Area cu tren mat duong: giu huong nhin, can phai xoay mui ten huong teleport (VrRigController)
        foreach (TeleportationAnchor teleportAnchor in anchor.GetComponentsInChildren<TeleportationAnchor>(true))
        {
            teleportAnchor.matchOrientation = MatchOrientation.WorldSpaceUp;
            teleportAnchor.matchDirectionalInput = true;
            PrefabUtility.RecordPrefabInstancePropertyModifications(teleportAnchor);
        }

        Undo.RegisterCreatedObjectUndo(anchor, UNDO_GENERATE);
    }

    private static int RemoveTeleportationAreas(GameObject root)
    {
        int removed = 0;
        foreach (TeleportationArea area in root.GetComponentsInChildren<TeleportationArea>(true))
        {
            Undo.DestroyObjectImmediate(area);
            removed++;
        }

        return removed;
    }
}
