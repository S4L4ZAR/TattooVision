using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Place this on a GameObject in the scene. It will raycast UI elements at the pointer and log what it finds.
public class UIRaycastTester : MonoBehaviour
{
    GraphicRaycaster[] raycasters;
    PointerEventData pointerEventData;
    EventSystem eventSystem;
    public bool dispatchPointerEvents = true; // when true, will call ExecuteEvents on the top hit (debug only)

    void Start()
    {
        eventSystem = EventSystem.current;
    var grs = new List<GraphicRaycaster>();
#if UNITY_2023_1_OR_NEWER
    grs.AddRange(GameObject.FindObjectsByType<GraphicRaycaster>(FindObjectsSortMode.None));
#else
    grs.AddRange(FindObjectsOfType<GraphicRaycaster>());
#endif
    raycasters = grs.ToArray();
        Debug.Log($"UIRaycastTester: found {raycasters.Length} GraphicRaycasters, EventSystem={(eventSystem!=null)}");
    }

    void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            Vector2 pos = Input.mousePosition;
            DoRaycast(pos);
        }

        if (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began)
        {
            DoRaycast(Input.GetTouch(0).position);
        }
    }

    void DoRaycast(Vector2 screenPos)
    {
        if (eventSystem == null)
        {
            Debug.Log("UIRaycastTester: No EventSystem present in the scene");
            return;
        }

        pointerEventData = new PointerEventData(eventSystem) { position = screenPos };

        List<RaycastResult> results = new List<RaycastResult>();
        foreach (var gr in raycasters)
        {
            gr.Raycast(pointerEventData, results);
        }

        if (results.Count == 0)
        {
            Debug.Log($"UIRaycastTester: No UI hit at {screenPos}");
            return;
        }

        Debug.Log($"UIRaycastTester: UI hits at {screenPos}: {results.Count}");
        foreach (var r in results)
        {
            Debug.Log($" - hit: {r.gameObject.name} (module={r.module}) depth={r.depth}");
        }

        // Optionally dispatch pointer events directly to the top-most hit (useful to bypass InputModule issues)
        if (dispatchPointerEvents && results.Count > 0)
        {
            var top = results[0].gameObject;
            Debug.Log($"UIRaycastTester: dispatching pointer events to {top.name}");

            // pointer down
            ExecuteEvents.Execute(top, pointerEventData, ExecuteEvents.pointerDownHandler);
            // pointer click
            ExecuteEvents.Execute(top, pointerEventData, ExecuteEvents.pointerClickHandler);
            // pointer up
            ExecuteEvents.Execute(top, pointerEventData, ExecuteEvents.pointerUpHandler);
        }
    }
}
