using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// Run this in Play mode. On mouse click or touch, it will list UI elements whose RectTransforms contain
// the screen point and report whether they are raycast targets or are blocked by CanvasGroup.
public class UIBlockingInspector : MonoBehaviour
{
    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            InspectAt(Input.mousePosition);
        }

        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
        {
            InspectAt(Input.GetTouch(0).position);
        }
    }

    void InspectAt(Vector2 screenPos)
    {
    Canvas[] canvases;
#if UNITY_2023_1_OR_NEWER
    canvases = GameObject.FindObjectsByType<Canvas>(FindObjectsSortMode.None);
#else
    canvases = FindObjectsOfType<Canvas>();
#endif
        Debug.Log($"UIBlockingInspector: Inspecting at {screenPos}, found {canvases.Length} canvases");

        bool any = false;
        foreach (var canvas in canvases)
        {
            Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : (canvas.worldCamera != null ? canvas.worldCamera : Camera.main);
            var graphicList = new List<Graphic>(canvas.GetComponentsInChildren<Graphic>(true));
            foreach (var g in graphicList)
            {
                if (g == null) continue;
                var rt = g.rectTransform;
                bool contains = RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, cam);
                if (contains)
                {
                    any = true;
                    bool raycastTarget = g.raycastTarget;
                    var cg = g.GetComponentInParent<CanvasGroup>();
                    Debug.Log($"UIBlockingInspector: Canvas '{canvas.name}' Graphic '{g.gameObject.name}' contains point. raycastTarget={raycastTarget}, CanvasGroup.blocksRaycasts={(cg!=null?cg.blocksRaycasts:false)}, parentCanvasGroupInteractable={(cg!=null?cg.interactable:true)}, depth={g.depth}");
                }
            }
        }

        if (!any)
            Debug.Log($"UIBlockingInspector: No UI Rect found at {screenPos}");
    }
}
