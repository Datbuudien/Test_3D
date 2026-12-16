using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// Ban tia chi trung collider cua map (BG), bo qua cay / xe / be teleport -> tim mat dat
public sealed class MapSurfaceProbe
{
    private const string MAP_ROOT_NAME = "BG";
    private const float MAX_DISTANCE = 200f;
    private const float GROUND_RAY_HEIGHT = 5f;

    private readonly HashSet<Collider> mapColliders = new HashSet<Collider>();

    public MapSurfaceProbe(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == MAP_ROOT_NAME)
            {
                mapColliders.UnionWith(root.GetComponentsInChildren<MeshCollider>());
            }
        }

        Physics.SyncTransforms();
    }

    public bool IsValid => mapColliders.Count > 0;

    private bool TryHit(Vector3 origin, Vector3 direction, out float distance)
    {
        distance = float.MaxValue;
        foreach (RaycastHit hit in Physics.RaycastAll(origin, direction, MAX_DISTANCE, Physics.AllLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.distance < distance && mapColliders.Contains(hit.collider))
            {
                distance = hit.distance;
            }
        }

        return distance < float.MaxValue;
    }

    public Vector3 PlaceOnGround(float x, float z)
    {
        Vector3 origin = new Vector3(x, GROUND_RAY_HEIGHT, z);
        float height = TryHit(origin, Vector3.down, out float distance) ? GROUND_RAY_HEIGHT - distance : 0f;
        return new Vector3(x, height, z);
    }
}
