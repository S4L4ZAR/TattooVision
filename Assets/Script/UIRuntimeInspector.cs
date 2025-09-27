using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using System;
using System.Linq;

/// <summary>
/// UIRuntimeInspector inspects a UI Button GameObject (default name 'ModeToggleButton') at Start and logs:
/// - components attached and whether they implement IPointerClickHandler
/// - presence/state of Button and ButtonClickBridge
/// - EventSystem current input module
/// - result of a GraphicRaycaster.Raycast at the button center
/// Optionally simulates a click to test the full path.
/// Attach to any active GameObject and run Play.
/// </summary>
public class UIRuntimeInspector : MonoBehaviour
{
    public string targetName = "ModeToggleButton";
    public bool simulateClick = false;

    void Start()
    {
        Debug.Log($"UIRuntimeInspector: Looking for '{targetName}'");
        var go = GameObject.Find(targetName);
        if (go == null)
        {
            Debug.LogWarning($"UIRuntimeInspector: GameObject named '{targetName}' not found in the scene.");
            return;
        }

        Debug.Log($"UIRuntimeInspector: Found GameObject '{go.name}' activeInHierarchy={go.activeInHierarchy}");

        var comps = go.GetComponents<Component>();
        Debug.Log($"UIRuntimeInspector: Components on '{go.name}': count={comps.Length}");
        foreach (var c in comps)
        {
            if (c == null) continue;
            bool isClickHandler = c is IPointerClickHandler;
            Debug.Log($"  - {c.GetType().Name} (enabled={(c is Behaviour b? b.enabled.ToString(): "n/a")}), implements IPointerClickHandler={isClickHandler}");
        }

        var btn = go.GetComponent<Button>();
        if (btn != null)
        {
            Debug.Log($"UIRuntimeInspector: Button found. interactable={btn.interactable}, activeInHierarchy={btn.gameObject.activeInHierarchy}");
            try
            {
                var count = btn.onClick.GetPersistentEventCount();
                Debug.Log($"UIRuntimeInspector: Button.onClick persistent listener count={count}");
            }
            catch (Exception)
            {
                Debug.Log("UIRuntimeInspector: Unable to read persistent listener count (API may be limited in this runtime).\n");
            }
        }
        else
        {
            Debug.Log("UIRuntimeInspector: No Button component found on target.");
        }

        var bridge = go.GetComponent("ButtonClickBridge") as Component;
        if (bridge != null)
        {
            var enabledField = bridge.GetType().GetField("enableBridge");
            var enabledVal = enabledField != null ? enabledField.GetValue(bridge) : "unknown";
            Debug.Log($"UIRuntimeInspector: ButtonClickBridge present, enableBridge={enabledVal}");
        }
        else
        {
            Debug.Log("UIRuntimeInspector: ButtonClickBridge not present on target");
        }

        var es = EventSystem.current;
        Debug.Log($"UIRuntimeInspector: EventSystem present={(es!=null)}");
        if (es != null)
        {
            Debug.Log($"UIRuntimeInspector: currentInputModule={(es.currentInputModule!=null?es.currentInputModule.GetType().Name:"null")}");
        }

        // Do a GraphicRaycaster raycast test using the parent Canvas's GraphicRaycaster
        var gr = go.GetComponentInParent<GraphicRaycaster>();
        if (gr == null)
        {
            Debug.Log("UIRuntimeInspector: No GraphicRaycaster found on parent Canvas");
        }
        else if (es == null)
        {
            Debug.Log("UIRuntimeInspector: No EventSystem, cannot perform PointerEventData raycast test");
        }
        else
        {
            var rt = go.GetComponent<RectTransform>();
            Camera cam = null;
            var parentCanvas = go.GetComponentInParent<Canvas>();
            if (parentCanvas != null)
                cam = parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : (parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main);

            Vector3[] corners = new Vector3[4];
            rt.GetWorldCorners(corners);
            Vector3 worldCenter = (corners[0] + corners[1] + corners[2] + corners[3]) * 0.25f;
            Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(cam, worldCenter);

            Debug.Log($"UIRuntimeInspector: Button worldCenter={worldCenter}, screenPos={screenPos}, using camera={(cam!=null?cam.name:"null")}");

            var ped = new PointerEventData(es) { position = screenPos };
            var results = new System.Collections.Generic.List<RaycastResult>();
            gr.Raycast(ped, results);
            Debug.Log($"UIRuntimeInspector: GraphicRaycaster.Raycast at button center returned {results.Count} results");
            for (int i = 0; i < results.Count; i++)
            {
                var r = results[i];
                Debug.Log($"  [{i}] {r.gameObject.name} module={(r.module!=null?r.module.GetType().Name:"null")} depth={r.depth} screenPos={r.screenPosition}");
            }

            if (simulateClick && results.Count > 0)
            {
                Debug.Log($"UIRuntimeInspector: Simulating ExecuteEvents.pointerClickHandler on top result '{results[0].gameObject.name}'");
                ExecuteEvents.Execute(results[0].gameObject, ped, ExecuteEvents.pointerClickHandler);
            }
        }
    }
}
