using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Quet BG: tim duong nhua (dai, mong) va 2 san trong (khoi tuong o thoang hai ben dau duong), roi dat waypoint theo
// quy dao nguoi dung ve: len duong lan trai -> vong san trai -> vong qua khe tren -> vong san phai -> xuong duong lan phai.
// Chay lai giu ten WP_xx va object cha -> tham chieu trong VehicleShuttle khong bi mat
public static class VehiclePathBuilder
{
    private const string MENU_BUILD = "Tools/Test3D/Build Vehicle Path From Selected BG";
    private const string DIALOG_TITLE = "Vehicle Path";
    private const string DIALOG_OK = "OK";
    private const string LOG_PREFIX = "[VehiclePathBuilder]";
    private const string PATH_ROOT_NAME = "VehiclePath";
    private const string WAYPOINT_NAME_FORMAT = "WP_{0:00}";
    private const string WAYPOINTS_PROPERTY = "waypoints";

    // Duong nhua: tam phang, rong 4-20 m, dai gap it nhat 5 lan rong (loai via he, bon cay, tuong rao)
    private const float ROAD_MAX_THICKNESS = 1f;
    private const float ROAD_MIN_WIDTH = 4f;
    private const float ROAD_MAX_WIDTH = 20f;
    private const float ROAD_MIN_ASPECT = 5f;
    // San: khoi tuong o thoang dung tren mat dat, cao 5-10 m (thap hon khoi nha 12 m, cao hon tuong rao), khong de len duong
    private const float GROUND_TOLERANCE = 1f;
    private const float COURTYARD_MIN_HEIGHT = 5f;
    private const float COURTYARD_MAX_HEIGHT = 10f;
    private const float COURTYARD_MIN_SIZE = 20f;

    // Bo cuc do theo hinh nguoi dung ve (m)
    private const float ROAD_LANE_RATIO = 0.25f;
    // 2 lan trong san cach tim san ~1/3 be sau: ne hang cay o giua ma khong sat tuong
    private const float YARD_LANE_RATIO = 0.31f;
    private const float ENTRY_TURN_RADIUS = 8f;
    private const float END_TURN_MARGIN = 4f;
    private const float ROAD_END_MARGIN = 2f;
    private const float TOP_LOOP_HEIGHT = 7f;
    private const float TOP_LOOP_INSET = 4f;

    // Tia ban tu thap hon mai nha xuong de lay mat san that, khong cham mai
    private const float RAYCAST_START_HEIGHT = 3f;
    private const float RAYCAST_DISTANCE = 10f;

    [MenuItem(MENU_BUILD)]
    private static void Build()
    {
        GameObject bg = Selection.activeGameObject;
        if (bg == null || !bg.scene.IsValid())
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Select BG in the Hierarchy first.", DIALOG_OK);
            return;
        }

        MeshRenderer[] renderers = bg.GetComponentsInChildren<MeshRenderer>();
        if (!TryFindRoad(renderers, out Bounds road))
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"No asphalt road found under '{bg.name}' (flat strip 4-20 m wide, at least 5x longer than wide).", DIALOG_OK);
            return;
        }

        List<Bounds> candidates = FindCourtyardCandidates(renderers, road);
        if (candidates.Count < 2)
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, $"Found the road but not the two courtyards under '{bg.name}'.", DIALOG_OK);
            return;
        }

        // forward: tu dau duong ngoai vao dau duong phia san; right: ben phai khi di theo forward
        Vector3 axis = road.size.z >= road.size.x ? Vector3.forward : Vector3.right;
        Vector3 forward = Vector3.Dot(AverageCenter(candidates), axis) >= Vector3.Dot(road.center, axis) ? axis : -axis;
        Vector3 right = Vector3.Cross(Vector3.up, forward);
        Vector2 roadAcross = Project(road, right);
        float roadCenter = Mid(roadAcross);

        if (!TryPickCourtyard(candidates, right, roadCenter, true, out Bounds leftYard)
            || !TryPickCourtyard(candidates, right, roadCenter, false, out Bounds rightYard))
        {
            EditorUtility.DisplayDialog(DIALOG_TITLE, "Need one courtyard on each side of the road.", DIALOG_OK);
            return;
        }

        List<Vector2> route = BuildRoute(roadAcross, Project(road, forward),
            Project(leftYard, right), Project(leftYard, forward),
            Project(rightYard, right), Project(rightYard, forward));

        Physics.SyncTransforms();
        float fallbackHeight = road.max.y;
        int missedRaycasts = 0;
        List<Vector3> points = new List<Vector3>(route.Count);
        for (int i = 0; i < route.Count; i++)
        {
            Vector3 flat = right * route[i].x + forward * route[i].y;
            if (!TrySampleGroundHeight(bg.transform, flat, fallbackHeight, out float height))
            {
                height = fallbackHeight;
                missedRaycasts++;
            }

            points.Add(new Vector3(flat.x, height, flat.z));
        }

        Undo.IncrementCurrentGroup();
        int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName(MENU_BUILD);
        Transform pathRoot = PlaceWaypoints(points, out Transform[] waypoints);
        int vehicleCount = AssignToVehicles(waypoints);
        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(bg.scene);
        Selection.activeTransform = pathRoot;

        string summary = $"{waypoints.Length} waypoints placed under '{PATH_ROOT_NAME}'.\n"
            + $"Assigned to {vehicleCount} VehicleShuttle(s).\n"
            + $"{missedRaycasts} point(s) had no collider below and use the road height.";
        Debug.Log($"{LOG_PREFIX} {summary.Replace('\n', ' ')}", pathRoot);
        EditorUtility.DisplayDialog(DIALOG_TITLE, summary, DIALOG_OK);
    }

    [MenuItem(MENU_BUILD, true)]
    private static bool ValidateBuild()
    {
        return Selection.activeGameObject != null;
    }

    private static bool TryFindRoad(MeshRenderer[] renderers, out Bounds road)
    {
        road = default;
        float bestLength = 0f;
        for (int i = 0; i < renderers.Length; i++)
        {
            Bounds bounds = renderers[i].bounds;
            float width = Mathf.Min(bounds.size.x, bounds.size.z);
            float length = Mathf.Max(bounds.size.x, bounds.size.z);
            bool isRoad = bounds.size.y <= ROAD_MAX_THICKNESS
                && width >= ROAD_MIN_WIDTH && width <= ROAD_MAX_WIDTH
                && length >= width * ROAD_MIN_ASPECT;
            if (isRoad && length > bestLength)
            {
                bestLength = length;
                road = bounds;
            }
        }

        return bestLength > 0f;
    }

    private static List<Bounds> FindCourtyardCandidates(MeshRenderer[] renderers, Bounds road)
    {
        List<Bounds> result = new List<Bounds>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Bounds bounds = renderers[i].bounds;
            bool standsOnGround = bounds.min.y <= road.max.y + GROUND_TOLERANCE;
            bool rightHeight = bounds.size.y >= COURTYARD_MIN_HEIGHT && bounds.size.y <= COURTYARD_MAX_HEIGHT;
            bool bigEnough = bounds.size.x >= COURTYARD_MIN_SIZE && bounds.size.z >= COURTYARD_MIN_SIZE;
            if (standsOnGround && rightHeight && bigEnough && !OverlapsFootprint(bounds, road))
            {
                result.Add(bounds);
            }
        }

        return result;
    }

    private static bool TryPickCourtyard(List<Bounds> candidates, Vector3 right, float roadCenter, bool leftSide, out Bounds courtyard)
    {
        courtyard = default;
        float bestArea = 0f;
        for (int i = 0; i < candidates.Count; i++)
        {
            Bounds bounds = candidates[i];
            bool isLeft = Vector3.Dot(bounds.center, right) < roadCenter;
            float area = bounds.size.x * bounds.size.z;
            if (isLeft == leftSide && area > bestArea)
            {
                bestArea = area;
                courtyard = bounds;
            }
        }

        return bestArea > 0f;
    }

    // Toa do (ngang, doc) theo khung right/forward; y = doc: nho = gan duong, lon = sau vao san
    private static List<Vector2> BuildRoute(Vector2 roadAcross, Vector2 roadAlong,
        Vector2 leftAcross, Vector2 leftAlong, Vector2 rightAcross, Vector2 rightAlong)
    {
        float roadCenter = Mid(roadAcross);
        float laneOffset = (roadAcross.y - roadAcross.x) * ROAD_LANE_RATIO;
        // Theo hinh ve: len bang lan trai, xuong bang lan phai
        float upLane = roadCenter - laneOffset;
        float downLane = roadCenter + laneOffset;
        float roadInner = roadAlong.y;
        float roadTip = roadAlong.x + ROAD_END_MARGIN;
        float roadTurn = roadTip + laneOffset;

        GetYardLanes(leftAlong, out float leftSouth, out float leftCenter, out float leftNorth);
        GetYardLanes(rightAlong, out float rightSouth, out float rightCenter, out float rightNorth);
        float leftInner = leftAcross.y;
        float leftTip = leftAcross.x + END_TURN_MARGIN;
        float leftTurn = leftTip + (leftNorth - leftSouth) * 0.5f;
        float rightInner = rightAcross.x;
        float rightTip = rightAcross.y - END_TURN_MARGIN;
        float rightTurn = rightTip - (rightNorth - rightSouth) * 0.5f;
        float topLoop = Mathf.Max(leftAlong.y, rightAlong.y) + TOP_LOOP_HEIGHT;

        return new List<Vector2>
        {
            new Vector2(upLane, roadTurn),
            new Vector2(upLane, roadInner),
            new Vector2(upLane, leftSouth - ENTRY_TURN_RADIUS),
            new Vector2(upLane - ENTRY_TURN_RADIUS, leftSouth),
            new Vector2(leftInner, leftSouth),
            new Vector2(leftTurn, leftSouth),
            new Vector2(leftTip, leftCenter),
            new Vector2(leftTurn, leftNorth),
            new Vector2(leftInner, leftNorth),
            new Vector2(leftInner + TOP_LOOP_INSET, topLoop),
            new Vector2(rightInner - TOP_LOOP_INSET, topLoop),
            new Vector2(rightInner, rightNorth),
            new Vector2(rightTurn, rightNorth),
            new Vector2(rightTip, rightCenter),
            new Vector2(rightTurn, rightSouth),
            new Vector2(rightInner, rightSouth),
            new Vector2(downLane + ENTRY_TURN_RADIUS, rightSouth),
            new Vector2(downLane, rightSouth - ENTRY_TURN_RADIUS),
            new Vector2(downLane, roadInner),
            new Vector2(downLane, roadTurn),
            new Vector2(roadCenter, roadTip),
        };
    }

    private static void GetYardLanes(Vector2 along, out float south, out float center, out float north)
    {
        center = Mid(along);
        float offset = (along.y - along.x) * YARD_LANE_RATIO;
        south = center - offset;
        north = center + offset;
    }

    // Chi lay va cham cua BG: bo qua xe, nguoi choi va cac object khac dat trong scene
    private static bool TrySampleGroundHeight(Transform bgRoot, Vector3 point, float referenceHeight, out float height)
    {
        Vector3 origin = new Vector3(point.x, referenceHeight + RAYCAST_START_HEIGHT, point.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, RAYCAST_DISTANCE, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        height = float.NegativeInfinity;
        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i].transform.IsChildOf(bgRoot) && hits[i].point.y > height)
            {
                height = hits[i].point.y;
            }
        }

        return !float.IsNegativeInfinity(height);
    }

    private static Transform PlaceWaypoints(List<Vector3> points, out Transform[] waypoints)
    {
        GameObject root = GameObject.Find(PATH_ROOT_NAME);
        if (root == null)
        {
            root = new GameObject(PATH_ROOT_NAME);
            Undo.RegisterCreatedObjectUndo(root, MENU_BUILD);
        }

        waypoints = new Transform[points.Count];
        for (int i = 0; i < points.Count; i++)
        {
            string waypointName = string.Format(WAYPOINT_NAME_FORMAT, i);
            Transform waypoint = root.transform.Find(waypointName);
            if (waypoint == null)
            {
                GameObject created = new GameObject(waypointName);
                Undo.RegisterCreatedObjectUndo(created, MENU_BUILD);
                Undo.SetTransformParent(created.transform, root.transform, MENU_BUILD);
                waypoint = created.transform;
            }
            else
            {
                Undo.RecordObject(waypoint, MENU_BUILD);
            }

            waypoint.position = points[i];
            waypoints[i] = waypoint;
        }

        // Chay lai = dung lai tu dau: bo cac diem thua cua lan truoc / diem them tay (Ctrl+Z de lay lai)
        for (int i = root.transform.childCount - 1; i >= 0; i--)
        {
            Transform child = root.transform.GetChild(i);
            if (System.Array.IndexOf(waypoints, child) < 0)
            {
                Undo.DestroyObjectImmediate(child.gameObject);
            }
        }

        for (int i = 0; i < waypoints.Length; i++)
        {
            waypoints[i].SetSiblingIndex(i);
        }

        return root.transform;
    }

    private static int AssignToVehicles(Transform[] waypoints)
    {
        VehicleShuttle[] vehicles = Object.FindObjectsByType<VehicleShuttle>(FindObjectsInactive.Include);
        for (int i = 0; i < vehicles.Length; i++)
        {
            SerializedObject serialized = new SerializedObject(vehicles[i]);
            SerializedProperty list = serialized.FindProperty(WAYPOINTS_PROPERTY);
            list.arraySize = waypoints.Length;
            for (int j = 0; j < waypoints.Length; j++)
            {
                list.GetArrayElementAtIndex(j).objectReferenceValue = waypoints[j];
            }

            serialized.ApplyModifiedProperties();
        }

        return vehicles.Length;
    }

    private static bool OverlapsFootprint(Bounds a, Bounds b)
    {
        return a.min.x < b.max.x && a.max.x > b.min.x && a.min.z < b.max.z && a.max.z > b.min.z;
    }

    // Khung right/forward luon la truc X hoac Z (+/-) nen chieu 2 goc min/max cua AABB la du
    private static Vector2 Project(Bounds bounds, Vector3 direction)
    {
        float a = Vector3.Dot(bounds.min, direction);
        float b = Vector3.Dot(bounds.max, direction);
        return new Vector2(Mathf.Min(a, b), Mathf.Max(a, b));
    }

    private static float Mid(Vector2 range)
    {
        return 0.5f * (range.x + range.y);
    }

    private static Vector3 AverageCenter(List<Bounds> boundsList)
    {
        Vector3 sum = Vector3.zero;
        for (int i = 0; i < boundsList.Count; i++)
        {
            sum += boundsList[i].center;
        }

        return sum / boundsList.Count;
    }
}
