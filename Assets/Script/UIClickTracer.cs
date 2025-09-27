using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// UIClickTracer performs a GraphicRaycaster.Raycast at the real pointer/touch position when the user clicks/touches.
/// It logs every hit (GameObject, module, depth/sorting) so we can see which UI elements the GraphicRaycaster finds during real input.
/// Set simulateClick = true to also dispatch a PointerClick to the top hit (useful for testing, off by default).
/// Attach to a persistent GameObject (Canvas root or an empty "Debug" object) and run Play.
/// </summary>
public class UIClickTracer : MonoBehaviour
{
    [Tooltip("Optional camera for Screen Space - Camera canvases. Leave null to let GraphicRaycaster decide.")]
    public Camera uiCamera;

    [Tooltip("If true, the tracer will also call ExecuteEvents.pointerClickHandler on the top hit (can change runtime behavior).")]
    public bool simulateClick = false;

    GraphicRaycaster[] raycasters;
    EventSystem eventSystem;

    void Awake()
    {
    eventSystem = EventSystem.current;
    raycasters = Resources.FindObjectsOfTypeAll<GraphicRaycaster>();
    Debug.Log($"UIClickTracer: Awake found EventSystem={(eventSystem!=null)} raycasters={raycasters.Length}");
    }

    void Update()
    {
        // Mouse
        if (Input.GetMouseButtonDown(0))
        {
            TraceAt(Input.mousePosition);
        }

        // Touch
        if (Input.touchCount > 0)
        {
            var t = Input.touches[0];
            if (t.phase == TouchPhase.Began)
                TraceAt(t.position);
        }
    }

    void TraceAt(Vector2 screenPosition)
    {
        if (eventSystem == null)
        {
            Debug.LogWarning("UIClickTracer: EventSystem.current is null — cannot build PointerEventData.");
            return;
        }

        var ped = new PointerEventData(eventSystem) { position = screenPosition };
        var aggregated = new List<RaycastResult>();

        foreach (var gr in raycasters)
        {
            if (gr == null) continue;
            // If a specific uiCamera is set and the GraphicRaycaster belongs to a different canvas type, it's fine — GraphicRaycaster will use its Canvas settings.
            var list = new List<RaycastResult>();
            gr.Raycast(ped, list);
            // merge preserving order (GraphicRaycaster returns sorted results)
            foreach (var r in list) aggregated.Add(r);
        }

        Debug.Log($"UIClickTracer: Click at {screenPosition} — EventSystem present={(eventSystem!=null)}, raycasters={raycasters.Length}, results={aggregated.Count}");

        for (int i = 0; i < aggregated.Count; i++)
        {
            var r = aggregated[i];
            Debug.Log($"  Hit[{i}]: go={r.gameObject.name}, module={(r.module!=null?r.module.GetType().Name:"null")}, depth={r.depth}, sortingOrder={r.sortingOrder}, screenPos={r.screenPosition}");
        }

        if (aggregated.Count == 0)
        {
            Debug.Log("UIClickTracer: No UI Graphics hit at that position.");
            return;
        }

        // Top-most hit
        var top = aggregated[0].gameObject;
        Debug.Log($"UIClickTracer: Top-most hit = {top.name}");

        if (simulateClick)
        {
            Debug.Log($"UIClickTracer: Simulating PointerClick on {top.name}");
            ExecuteEvents.Execute(top, ped, ExecuteEvents.pointerClickHandler);
        }
    }
}
