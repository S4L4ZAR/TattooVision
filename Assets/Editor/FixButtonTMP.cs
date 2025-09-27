#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using TMPro;

// Utility: disables TextMeshProUGUI.raycastTarget on selected GameObjects (and their children)
public static class FixButtonTMP
{
    [MenuItem("Tools/Fix Button TMP RaycastTarget on Selected %#r")]
    public static void FixSelected()
    {
        var sels = Selection.transforms;
        if (sels == null || sels.Length == 0)
        {
            Debug.Log("FixButtonTMP: nothing selected");
            return;
        }

        int changed = 0;
        foreach (var t in sels)
        {
            var tmps = t.GetComponentsInChildren<TextMeshProUGUI>(true);
            foreach (var tmp in tmps)
            {
                if (tmp == null) continue;
                if (tmp.raycastTarget)
                {
                    Undo.RecordObject(tmp, "Disable TMP.raycastTarget");
                    tmp.raycastTarget = false;
                    EditorUtility.SetDirty(tmp);
                    changed++;
                }
            }
        }

        Debug.Log($"FixButtonTMP: disabled raycastTarget on {changed} TextMeshProUGUI component(s)");
    }
}
#endif
