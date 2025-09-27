using UnityEngine;
using UnityEngine.EventSystems;

// Attach this to a UI Button (or its child) to see whether pointer events reach the UI element.
public class UIButtonDebug : MonoBehaviour, IPointerClickHandler, IPointerDownHandler, IPointerUpHandler
{
    public string label = "Button";
    public PlacementModeToggle placementModeToggleTarget;

    void Start()
    {
        Debug.Log($"UIButtonDebug: attached to '{gameObject.name}', enabled={enabled}, activeInHierarchy={gameObject.activeInHierarchy}");
    if (placementModeToggleTarget == null)
    {
#if UNITY_2023_1_OR_NEWER
        placementModeToggleTarget = UnityEngine.Object.FindFirstObjectByType<PlacementModeToggle>();
#else
        placementModeToggleTarget = FindObjectOfType<PlacementModeToggle>();
#endif
    }
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        Debug.Log($"UIButtonDebug: OnPointerClick '{label}' - pointerId={eventData.pointerId}, button={eventData.button}");
        if (placementModeToggleTarget != null)
        {
            Debug.Log("UIButtonDebug: Invoking PlacementModeToggle.ToggleMode() via fallback");
            placementModeToggleTarget.ToggleMode();
        }
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        Debug.Log($"UIButtonDebug: OnPointerDown '{label}' - pointerId={eventData.pointerId}, button={eventData.button}");
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        Debug.Log($"UIButtonDebug: OnPointerUp '{label}' - pointerId={eventData.pointerId}, button={eventData.button}");
    }
}
