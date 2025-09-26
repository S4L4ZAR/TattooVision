using UnityEditor;
using UnityEngine;
using System.Collections.Generic;

public class MissingReferenceFinder : EditorWindow
{
    [MenuItem("Tools/Find Missing References")]
    public static void ShowWindow()
    {
        GetWindow<MissingReferenceFinder>("Missing Refs");
    }

    Vector2 scroll;
    List<string> results = new List<string>();

    void OnGUI()
    {
        if (GUILayout.Button("Scan Current Scene"))
        {
            ScanCurrentScene();
        }

        if (GUILayout.Button("Scan All Prefabs in Project"))
        {
            ScanAllPrefabs();
        }

        if (GUILayout.Button("Repaint/Refresh"))
        {
            Repaint();
        }

        GUILayout.Label("Results:");
        scroll = GUILayout.BeginScrollView(scroll);
        foreach (var r in results)
        {
            if (GUILayout.Button(r, GUILayout.ExpandWidth(true)))
            {
                PingObjectFromPath(r);
            }
        }
        GUILayout.EndScrollView();
    }

    void ScanCurrentScene()
    {
        results.Clear();
        var roots = UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects();
        foreach (var go in roots)
        {
            ScanGameObject(go);
        }

        if (results.Count == 0) results.Add("No missing scripts found in scene.");
    }

    void ScanGameObject(GameObject go)
    {
        var components = go.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] == null)
            {
                results.Add($"Missing script on GameObject: {GetGameObjectPath(go)}");
            }
        }

        // Recurse
        foreach (Transform child in go.transform)
        {
            ScanGameObject(child.gameObject);
        }
    }

    void ScanAllPrefabs()
    {
        results.Clear();
        string[] guids = AssetDatabase.FindAssets("t:Prefab");
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) continue;

            var components = prefab.GetComponentsInChildren<Component>(true);
            for (int i = 0; i < components.Length; i++)
            {
                if (components[i] == null)
                {
                    results.Add($"Missing script in prefab: {path}");
                    break;
                }
            }
        }

        if (results.Count == 0) results.Add("No missing scripts found in project prefabs.");
    }

    string GetGameObjectPath(GameObject go)
    {
        string path = go.name;
        var t = go.transform.parent;
        while (t != null)
        {
            path = t.name + "/" + path;
            t = t.parent;
        }
        return path;
    }

    void PingObjectFromPath(string entry)
    {
        // Try to open scene or ping asset if possible
        if (entry.StartsWith("Missing script in prefab: "))
        {
            string path = entry.Substring("Missing script in prefab: ".Length);
            var asset = AssetDatabase.LoadMainAssetAtPath(path);
            if (asset != null)
            {
                EditorGUIUtility.PingObject(asset);
            }
        }
        else if (entry.StartsWith("Missing script on GameObject: "))
        {
            EditorUtility.DisplayDialog("Missing script", entry, "OK");
        }
    }
}
