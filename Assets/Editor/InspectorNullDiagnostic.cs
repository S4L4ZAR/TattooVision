using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

#if UNITY_EDITOR
public static class InspectorNullDiagnostic
{
    [MenuItem("Tools/Diagnose/Inspector Null Diagnostics (Current Scene)")]
    public static void ScanCurrentScene()
    {
        try
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene();
            if (!scene.isLoaded)
            {
                Debug.LogWarning("No active scene loaded to scan.");
                return;
            }

            var roots = scene.GetRootGameObjects();
            int problemCount = 0;
            foreach (var go in roots)
            {
                problemCount += ScanGameObjectSafely(go);
            }

            Debug.Log($"InspectorNullDiagnostic: Scan complete for scene '{scene.name}'. Problems found: {problemCount}");
        }
        catch (Exception ex)
        {
            Debug.LogError("InspectorNullDiagnostic failed: " + ex);
        }
    }

    [MenuItem("Tools/Diagnose/Inspector Null Diagnostics (All Prefabs)")]
    public static void ScanAllPrefabs()
    {
        try
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab");
            int problemCount = 0;
            foreach (var guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;

                try
                {
                    problemCount += ScanPrefabSafely(prefab, path);
                }
                catch (Exception e)
                {
                    Debug.LogError($"Exception while scanning prefab '{path}': {e}");
                    problemCount++;
                }
            }

            Debug.Log($"InspectorNullDiagnostic: Prefab scan complete. Problems found: {problemCount}");
        }
        catch (Exception ex)
        {
            Debug.LogError("InspectorNullDiagnostic failed: " + ex);
        }
    }

    static int ScanGameObjectSafely(GameObject go)
    {
        int problems = 0;

        // Check components array for null entries (missing scripts)
        var components = go.GetComponents<Component>();
        for (int i = 0; i < components.Length; i++)
        {
            if (components[i] == null)
            {
                Debug.LogWarning($"Missing script on GameObject '{GetGameObjectPath(go)}' (component index {i})", go);
                problems++;
            }
            else
            {
                // Try creating a SerializedObject for the component to detect CreateSerializedObject issues
                try
                {
                    var so = new SerializedObject(components[i]);
                    // access a property to ensure the internal creation succeeded
                    var copy = so.targetObject;
                    _ = copy; // no-op to avoid warnings
                }
                catch (Exception ex)
                {
                    Debug.LogError($"SerializedObject failed for component '{components[i].GetType().Name}' on '{GetGameObjectPath(go)}': {ex}", go);
                    problems++;
                }

                // Try PrefabUtility API calls that often throw when given a bad object
                try
                {
                    bool isVariant = PrefabUtility.IsPartOfVariantPrefab(components[i]);
                    _ = isVariant; // no-op
                }
                catch (Exception ex)
                {
                    Debug.LogError($"PrefabUtility.IsPartOfVariantPrefab threw for component '{components[i].GetType().Name}' on '{GetGameObjectPath(go)}': {ex}", go);
                    problems++;
                }
            }
        }

        // Recurse into children
        foreach (Transform child in go.transform)
        {
            problems += ScanGameObjectSafely(child.gameObject);
        }

        return problems;
    }

    static int ScanPrefabSafely(GameObject prefab, string path)
    {
        int problems = 0;
        var components = prefab.GetComponentsInChildren<Component>(true);
        foreach (var comp in components)
        {
            if (comp == null)
            {
                Debug.LogWarning($"Missing script inside prefab '{path}'", AssetDatabase.LoadMainAssetAtPath(path));
                problems++;
                continue;
            }

            try
            {
                // Try SerializedObject on prefab component
                var so = new SerializedObject(comp);
                _ = so.targetObject;
            }
            catch (Exception ex)
            {
                Debug.LogError($"SerializedObject failed for component '{comp.GetType().Name}' inside prefab '{path}': {ex}", AssetDatabase.LoadMainAssetAtPath(path));
                problems++;
            }

            try
            {
                bool isVariant = PrefabUtility.IsPartOfVariantPrefab(comp);
                _ = isVariant;
            }
            catch (Exception ex)
            {
                Debug.LogError($"PrefabUtility.IsPartOfVariantPrefab threw for component '{comp.GetType().Name}' inside prefab '{path}': {ex}", AssetDatabase.LoadMainAssetAtPath(path));
                problems++;
            }
        }

        return problems;
    }

    static string GetGameObjectPath(GameObject go)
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
}
#endif
