using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Temporarily disables raycastTarget on Graphics that overlap the specified Button while playing.
/// Restores original states on OnDisable/OnDestroy. Safe for testing without editing assets.
/// Attach this to the Button GameObject or any GameObject and assign the Button reference.
/// </summary>
public class UIBlockerRuntimeFixer : MonoBehaviour
{
    public Button targetButton;
    public bool runOnStart = true;
    public bool revertOnStop = true;

    Dictionary<Graphic, bool> originalStates = new Dictionary<Graphic, bool>();

    void Start()
    {
        if (!Application.isPlaying) return;
        if (runOnStart)
            ApplyFix();
    }

    [ContextMenu("Apply UI Blocker Fix")]
    public void ApplyFix()
    {
        if (targetButton == null)
            targetButton = GetComponent<Button>();
        if (targetButton == null)
        {
            Debug.LogWarning("UIBlockerRuntimeFixer: No target Button assigned or found on this GameObject.");
            return;
        }

        var btnRT = targetButton.GetComponent<RectTransform>();
        var parentCanvas = targetButton.GetComponentInParent<Canvas>();
        Camera cam = null;
        if (parentCanvas != null)
            cam = parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : (parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main);

        // compute target screen rect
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

    // find all Graphics in scenes (use newer API when available)
    // Use Resources.FindObjectsOfTypeAll to include inactive Graphics. This works across Unity versions.
    Graphic[] graphics = Resources.FindObjectsOfTypeAll<Graphic>();
        int changed = 0;
        foreach (var g in graphics)
        {
            if (g == null) continue;
            if (g.gameObject == targetButton.gameObject) continue;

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
                if (!originalStates.ContainsKey(g))
                    originalStates[g] = g.raycastTarget;
                if (g.raycastTarget)
                {
                    g.raycastTarget = false;
                    changed++;
                }
            }
        }

        Debug.Log($"UIBlockerRuntimeFixer: Temporarily disabled raycastTarget on {changed} overlapping Graphic(s)");
    }

    [ContextMenu("Revert UI Blocker Fix")]
    public void RevertFix()
    {
        int restored = 0;
        foreach (var kv in originalStates)
        {
            if (kv.Key != null)
            {
                kv.Key.raycastTarget = kv.Value;
                restored++;
            }
        }
        originalStates.Clear();
        Debug.Log($"UIBlockerRuntimeFixer: Reverted {restored} Graphics to original raycastTarget states");
    }

    void OnDisable()
    {
        if (revertOnStop && Application.isPlaying)
            RevertFix();
    }

    void OnDestroy()
    {
        if (revertOnStop && Application.isPlaying)
            RevertFix();
    }
}
