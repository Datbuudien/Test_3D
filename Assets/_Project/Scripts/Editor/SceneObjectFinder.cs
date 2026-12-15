using UnityEngine;
using UnityEngine.SceneManagement;

// Tim theo ten trong scene, ke ca object dang tat (GameObject.Find bo qua object tat)
public static class SceneObjectFinder
{
    public static Transform Find(Scene scene, string objectName)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == objectName)
                {
                    return child;
                }
            }
        }

        return null;
    }
}
