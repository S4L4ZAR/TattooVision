using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using System.Collections.Generic;

public class UIBlockerInspectorWindow : EditorWindow
{
    GameObject selectedGO;
    Button targetButton;
    Vector2 scroll;
    List<Graphic> found = new List<Graphic>();
    static System.Collections.Generic.Dictionary<Graphic, bool> tempOriginalStates = new System.Collections.Generic.Dictionary<Graphic, bool>();

    [MenuItem("Tools/UI Blocker Inspector")]
    public static void Open()
    {
        GetWindow<UIBlockerInspectorWindow>("UI Blocker Inspector");
    }

    void OnSelectionChange()
    {
        Repaint();
    }

    void OnGUI()
    {
        EditorGUILayout.LabelField("UI Blocker Inspector", EditorStyles.boldLabel);
        EditorGUILayout.Space();

        selectedGO = Selection.activeGameObject;
        EditorGUILayout.LabelField("Selected GameObject:", selectedGO ? selectedGO.name : "None");

        if (selectedGO != null)
        {
            targetButton = selectedGO.GetComponent<Button>();
            if (targetButton == null)
                EditorGUILayout.HelpBox("Selected object is not a Button. Select the Button you want to inspect.", MessageType.Info);
            else
            {
                EditorGUILayout.LabelField("Target Button:", targetButton.name);
                if (GUILayout.Button("Scan scene for overlapping Graphics"))
                {
                    ScanForBlockers();
                }
            }
        }

        EditorGUILayout.Space();
        if (found.Count > 0)
        {
            EditorGUILayout.LabelField($"Found {found.Count} overlapping Graphic(s):", EditorStyles.boldLabel);
            scroll = EditorGUILayout.BeginScrollView(scroll, GUILayout.Height(200));
            foreach (var g in found)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.ObjectField(g.gameObject, typeof(GameObject), true);
                if (g is TextMeshProUGUI tmp)
                {
                    EditorGUILayout.LabelField($"TMP.raycastTarget={tmp.raycastTarget}", GUILayout.Width(140));
                    if (GUILayout.Button("Toggle raycastTarget", GUILayout.Width(140)))
                    {
                        Undo.RecordObject(tmp, "Toggle TMP raycastTarget");
                        tmp.raycastTarget = !tmp.raycastTarget;
                        EditorUtility.SetDirty(tmp);
                    }
                }
                else if (g is Graphic graphic)
                {
                    EditorGUILayout.LabelField($"raycastTarget={(graphic.raycastTarget)}", GUILayout.Width(140));
                    if (GUILayout.Button("Toggle raycastTarget", GUILayout.Width(140)))
                    {
                        Undo.RecordObject(graphic, "Toggle Graphic raycastTarget");
                        graphic.raycastTarget = !graphic.raycastTarget;
                        EditorUtility.SetDirty(graphic);
                    }
                }

                if (GUILayout.Button("Ping", GUILayout.Width(60)))
                {
                    EditorGUIUtility.PingObject(g.gameObject);
                }

                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Disable raycastTarget on all found"))
            {
                foreach (var g in found)
                {
                    if (g is TextMeshProUGUI t)
                    {
                        Undo.RecordObject(t, "Disable TMP raycastTarget");
                        t.raycastTarget = false;
                        EditorUtility.SetDirty(t);
                    }
                    else
                    {
                        Undo.RecordObject(g, "Disable Graphic raycastTarget");
                        g.raycastTarget = false;
                        EditorUtility.SetDirty(g);
                    }
                }
            }

            if (GUILayout.Button("Disable all except target (Undoable)"))
            {
                foreach (var g in found)
                {
                    if (targetButton != null && g.gameObject == targetButton.gameObject) continue;
                    Undo.RecordObject(g, "Disable Graphic raycastTarget");
                    g.raycastTarget = false;
                    EditorUtility.SetDirty(g);
                }
            }

            if (GUILayout.Button("Select all found"))
            {
                var gos = new List<GameObject>();
                foreach (var g in found) gos.Add(g.gameObject);
                Selection.objects = gos.ToArray();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Temporarily disable in Editor (revertable)"))
            {
                tempOriginalStates.Clear();
                foreach (var g in found)
                {
                    if (!tempOriginalStates.ContainsKey(g))
                        tempOriginalStates[g] = g.raycastTarget;
                    g.raycastTarget = false;
                    EditorUtility.SetDirty(g);
                }
                Debug.Log($"UIBlockerInspector: Temporarily disabled raycastTarget on {found.Count} Graphics");
            }

            if (GUILayout.Button("Revert temporary changes"))
            {
                int restored = 0;
                foreach (var kv in tempOriginalStates)
                {
                    if (kv.Key != null)
                    {
                        kv.Key.raycastTarget = kv.Value;
                        EditorUtility.SetDirty(kv.Key);
                        restored++;
                    }
                }
                tempOriginalStates.Clear();
                Debug.Log($"UIBlockerInspector: Reverted temporary changes for {restored} Graphics");
            }
            EditorGUILayout.EndHorizontal();
        }
        else
        {
            EditorGUILayout.LabelField("No overlapping Graphics found yet.");
        }
    }

    void ScanForBlockers()
    {
        found.Clear();
        if (targetButton == null)
        {
            Debug.LogWarning("UIBlockerInspector: No Button selected to scan for.");
            return;
        }

        var btnRT = targetButton.GetComponent<RectTransform>();
        var parentCanvas = targetButton.GetComponentInParent<Canvas>();
        Camera cam = null;
        if (parentCanvas != null)
            cam = parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : (parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main);

        // Get screen rect of button by projecting its world corners
        Vector3[] corners = new Vector3[4];
        btnRT.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
            min = Vector2.Min(min, sp);
            max = Vector2.Max(max, sp);
        }
        Rect targetRect = new Rect(min, max - min);

        // Search all Graphics in open scenes
    Graphic[] graphics;
#if UNITY_2023_1_OR_NEWER
    graphics = GameObject.FindObjectsByType<Graphic>(FindObjectsSortMode.None);
#else
    graphics = GameObject.FindObjectsOfType<Graphic>(true);
#endif
        foreach (var g in graphics)
        {
            var rt = g.GetComponent<RectTransform>();
            if (rt == null) continue;

            Vector3[] gcorners = new Vector3[4];
            rt.GetWorldCorners(gcorners);
            Vector2 gmin = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 gmax = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, gcorners[i]);
                gmin = Vector2.Min(gmin, sp);
                gmax = Vector2.Max(gmax, sp);
            }
            Rect gRect = new Rect(gmin, gmax - gmin);

            if (targetRect.Overlaps(gRect, true))
            {
                // overlapping in screen space — candidate blocker
                found.Add(g);
            }
        }

        Debug.Log($"UIBlockerInspector: Found {found.Count} overlapping Graphics for '{targetButton.name}'");
    }

    [MenuItem("Tools/UI Blocker Inspector/Auto Fix Selected Button")]
    public static void AutoFixSelectedButton()
    {
        var sel = Selection.activeGameObject;
        if (sel == null)
        {
            Debug.LogWarning("AutoFixSelectedButton: No GameObject selected.");
            return;
        }

        var target = sel.GetComponent<Button>();
        if (target == null)
        {
            Debug.LogWarning("AutoFixSelectedButton: Selected GameObject is not a Button.");
            return;
        }

        // Compute target screen rect
        var btnRT = target.GetComponent<RectTransform>();
        var parentCanvas = target.GetComponentInParent<Canvas>();
        Camera cam = null;
        if (parentCanvas != null)
            cam = parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : (parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main);

        Vector3[] corners = new Vector3[4];
        btnRT.GetWorldCorners(corners);
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue);
        Vector2 max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 4; i++)
        {
            Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, corners[i]);
            min = Vector2.Min(min, sp);
            max = Vector2.Max(max, sp);
        }
        Rect targetRect = new Rect(min, max - min);

        // Find all Graphics
        Graphic[] graphics;
#if UNITY_2023_1_OR_NEWER
        graphics = GameObject.FindObjectsByType<Graphic>(FindObjectsSortMode.None);
#else
        graphics = GameObject.FindObjectsOfType<Graphic>(true);
#endif

        int changed = 0;
        foreach (var g in graphics)
        {
            if (g == null) continue;
            if (g.gameObject == target.gameObject) continue;

            var rt = g.GetComponent<RectTransform>();
            if (rt == null) continue;
            Vector3[] gcorners = new Vector3[4];
            rt.GetWorldCorners(gcorners);
            Vector2 gmin = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 gmax = new Vector2(float.MinValue, float.MinValue);
            for (int i = 0; i < 4; i++)
            {
                Vector2 sp = RectTransformUtility.WorldToScreenPoint(cam, gcorners[i]);
                gmin = Vector2.Min(gmin, sp);
                gmax = Vector2.Max(gmax, sp);
            }
            Rect gRect = new Rect(gmin, gmax - gmin);

            if (targetRect.Overlaps(gRect, true))
            {
                Undo.RecordObject(g, "AutoFix: disable raycastTarget");
                g.raycastTarget = false;
                EditorUtility.SetDirty(g);
                changed++;
            }
        }

        Debug.Log($"AutoFixSelectedButton: Disabled raycastTarget on {changed} overlapping Graphic(s) for '{target.name}'.");
    }
}
