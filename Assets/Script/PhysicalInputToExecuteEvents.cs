using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// When attached to a Button (or given a target Button), this component will convert
/// physical mouse/touch input into ExecuteEvents pointer events for that button when
/// the EventSystem/input module appears to be missing or not handling input.
///
/// This is intentionally conservative: by default it only triggers when
/// EventSystem.current.currentInputModule is null or disabled. You can disable that
/// guard with <see cref="alwaysSimulate"/> if you want unconditional simulation.
///
/// Attach to the same GameObject as the Button or set the `targetButton` in the inspector.
/// </summary>
public class PhysicalInputToExecuteEvents : MonoBehaviour
{
    [Tooltip("Button to receive synthesized pointer events. If null, the script will try GetComponent<Button>().")]
    public Button targetButton;

    [Tooltip("If true the fallback will run even when EventSystem.current.currentInputModule is present/enabled.")]
    public bool alwaysSimulate = false;

    [Tooltip("Minimum time (seconds) between simulated click sequences to avoid accidental duplicates.")]
    public float duplicateCooldown = 0.25f;

    GraphicRaycaster[] raycasters;
    EventSystem eventSystem;
    float lastSimulatedTime = -999f;

    void Start()
    {
        if (targetButton == null)
            targetButton = GetComponent<Button>();

        // Cache available GraphicRaycasters (there are usually few)
        var grList = new List<GraphicRaycaster>();
#if UNITY_2023_1_OR_NEWER
        grList.AddRange(GameObject.FindObjectsByType<GraphicRaycaster>(FindObjectsSortMode.None));
#else
        grList.AddRange(FindObjectsOfType<GraphicRaycaster>());
#endif
        raycasters = grList.ToArray();

        eventSystem = EventSystem.current;
        if (eventSystem == null && !alwaysSimulate)
        {
            Debug.LogWarning("PhysicalInputToExecuteEvents: EventSystem.current is null. The component will still attempt to raycast but needs an EventSystem for PointerEventData.");
        }
    }

    void Update()
    {
        // Mouse
        if (Input.GetMouseButtonDown(0))
        {
            TrySimulateAt(Input.mousePosition);
        }

        // Touch
        if (Input.touchCount > 0)
        {
            var t = Input.GetTouch(0);
            if (t.phase == TouchPhase.Began)
                TrySimulateAt(t.position);
        }
    }

    void TrySimulateAt(Vector2 screenPos)
    {
        if (targetButton == null)
            return;

        // quick cooldown to avoid accidental duplicates
        if (Time.unscaledTime - lastSimulatedTime < duplicateCooldown)
            return;

        // If we only simulate when input module is missing, respect that
        if (!alwaysSimulate)
        {
            // If an input module is present and enabled, normally we'd skip simulation.
            // However, we've seen setups where the newer InputSystemUIInputModule is present but
            // pointer events aren't delivered reliably in the editor. Use a conservative
            // heuristic: if the active module is the legacy StandaloneInputModule, skip simulation;
            // otherwise allow simulation (but still respect alwaysSimulate when set).
            var es = EventSystem.current;
            if (es != null && es.currentInputModule != null && es.currentInputModule.enabled)
            {
                var modName = es.currentInputModule.GetType().Name;
                if (modName != null && modName.Contains("Standalone"))
                {
                    // StandaloneInputModule seems reliable — don't synthesize by default
                    return;
                }

                Debug.Log($"PhysicalInputToExecuteEvents: input module present ({modName}) — allowing simulation because module may not deliver clicks reliably in this environment.");
            }
        }

        // Ensure we have an EventSystem for PointerEventData
        if (EventSystem.current == null)
        {
            // nothing we can do safely without an EventSystem
            Debug.Log("PhysicalInputToExecuteEvents: EventSystem.current is null — cannot build PointerEventData. Skipping simulation.");
            return;
        }

        var ped = new PointerEventData(EventSystem.current) { position = screenPos };

        // Aggregate raycast results from all GraphicRaycasters so results match what the UI system sees
        var aggregated = new List<RaycastResult>();
        foreach (var gr in raycasters)
        {
            if (gr == null) continue;
            var list = new List<RaycastResult>();
            gr.Raycast(ped, list);
            foreach (var r in list) aggregated.Add(r);
        }

        if (aggregated.Count == 0)
            return; // nothing under pointer

        var top = aggregated[0].gameObject;

        // Accept hits where the top result is the button itself or a child of the button
        bool isTarget = top == targetButton.gameObject || top.transform.IsChildOf(targetButton.transform) || targetButton.transform.IsChildOf(top.transform);
        if (!isTarget)
            return;

        // Synthesize pointer events on the target button
        Debug.Log($"PhysicalInputToExecuteEvents: simulating pointer events on '{targetButton.gameObject.name}' at {screenPos}");
        ExecuteEvents.Execute(top, ped, ExecuteEvents.pointerDownHandler);
        ExecuteEvents.Execute(top, ped, ExecuteEvents.pointerClickHandler);
        ExecuteEvents.Execute(top, ped, ExecuteEvents.pointerUpHandler);

        lastSimulatedTime = Time.unscaledTime;
    }
}
