using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Tao / lay lai material va texture cho cac cong cu dung canh. Chay lai thi sua asset cu, khong sinh ban trung
public static class EnvironmentAssetUtility
{
    public static Material LoadOrCreateMaterial(string path, string shaderName)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            throw new InvalidOperationException($"Shader '{shaderName}' not found.");
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        material.shader = shader;
        return material;
    }

    // Co file roi thi dung lai: nguoi dung co the da thay bang anh cua minh
    public static Texture2D LoadOrCreateTexture(string path, int width, int height, bool hasAlpha, Func<float, float, Color> paint)
    {
        Texture2D existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null)
        {
            return existing;
        }

        Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                texture.SetPixel(x, y, paint((x + 0.5f) / width, (y + 0.5f) / height));
            }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);
        AssetDatabase.ImportAsset(path);
        TextureImporter importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.alphaIsTransparency = hasAlpha;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Xoa object goc cu cung ten roi tao lai trong -> chay lai khong sinh trung
    public static Transform RecreateRoot(Scene scene, string rootName)
    {
        foreach (GameObject existing in scene.GetRootGameObjects())
        {
            if (existing.name == rootName)
            {
                Undo.DestroyObjectImmediate(existing);
            }
        }

        GameObject root = new GameObject(rootName);
        SceneManager.MoveGameObjectToScene(root, scene);
        Undo.RegisterCreatedObjectUndo(root, rootName);
        return root.transform;
    }

    public static void AssignArray<T>(SerializedObject target, string propertyName, IReadOnlyList<T> values) where T : Object
    {
        SerializedProperty property = target.FindProperty(propertyName);
        property.arraySize = values.Count;
        for (int i = 0; i < values.Count; i++)
        {
            property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }
    }
}
