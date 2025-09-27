using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// ButtonClickBridge is a small optional component that forwards IPointerClick events to the Button.onClick UnityEvent.
/// Use when the normal EventSystem->Button path is unreliable in a particular scene. It includes a short debounce
/// to avoid accidental double-invokes.
/// Attach this to the same GameObject as the Button.
/// </summary>
[RequireComponent(typeof(Button))]
public class ButtonClickBridge : MonoBehaviour, IPointerClickHandler
{
    public bool enableBridge = true;
    [Tooltip("Minimum seconds between forwarded invokes to avoid duplicates.")]
    public float debounceSeconds = 0.05f;

    Button btn;
    float lastInvokeTime = -10f;

    void Awake()
    {
        btn = GetComponent<Button>();
        if (btn == null)
            Debug.LogWarning("ButtonClickBridge: no Button component found on the GameObject.");
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!enableBridge) return;
        if (btn == null) return;

        var now = Time.unscaledTime;
        if (now - lastInvokeTime < debounceSeconds)
        {
            // Skip rapid duplicate
            return;
        }

        Debug.Log($"ButtonClickBridge: forwarding pointer click on '{gameObject.name}' to Button.onClick");
        try
        {
            btn.onClick.Invoke();
            lastInvokeTime = now;
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"ButtonClickBridge: exception while invoking onClick: {ex}");
        }
    }
}
