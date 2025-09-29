using UnityEngine;
using TMPro; // if you use TMP for button text
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class PlacementModeToggle : MonoBehaviour
{
    public TattooPlacement tattooPlacement; // drag the TattooPlacement script here
    public TMP_Text buttonText; // assign the button’s TMP text
    public Button uiButton; // optional: assign the Button component so we can auto-wire OnClick

    void Start()
    {
        if (tattooPlacement == null)
        {
#if UNITY_2023_1_OR_NEWER
            tattooPlacement = UnityEngine.Object.FindFirstObjectByType<TattooPlacement>();
#else
            tattooPlacement = FindObjectOfType<TattooPlacement>();
#endif
        }

        if (tattooPlacement == null)
            Debug.LogWarning("PlacementModeToggle: No TattooPlacement found. Assign one in the Inspector or ensure a TattooPlacement exists in the scene.");
        else
            Debug.Log("PlacementModeToggle: Found TattooPlacement instance.");

        UpdateButtonText();
    // Some other components may change the mode on Start; refresh after a frame to ensure UI matches runtime state
    StartCoroutine(RefreshButtonTextNextFrame());

        // Leave wiring to OnEnable so listeners are correctly registered when the object is enabled.
    }

    System.Collections.IEnumerator RefreshButtonTextNextFrame()
    {
        yield return null; // wait one frame
        UpdateButtonText();
    }

    void OnEnable()
    {
        // Auto-wire a Button click listener if available so users don't have to assign OnClick manually
        if (uiButton == null)
        {
            // Prefer a Button on the same GameObject or in children
            uiButton = GetComponent<Button>();
            if (uiButton == null)
                uiButton = GetComponentInChildren<Button>();
        }

        if (uiButton != null)
        {
            uiButton.onClick.AddListener(ToggleMode);
            Debug.Log("PlacementModeToggle: auto-wired Button.onClick -> ToggleMode");
        }
        else
        {
            Debug.Log("PlacementModeToggle: no Button found to auto-wire. Make sure Button.OnClick calls ToggleMode().");
        }

        // If a TMP text is used as the button label, its raycastTarget can block clicks; disable it for convenience
        if (buttonText != null)
        {
            if (buttonText.raycastTarget)
            {
                buttonText.raycastTarget = false;
                Debug.Log("PlacementModeToggle: disabled TMP_Text.raycastTarget on buttonText to prevent it blocking clicks");
            }
        }

        // Run a quick UI sanity check so we can diagnose invisible blocking issues at runtime.
        // Use a coroutine that retries briefly because input modules sometimes initialize a few frames later.
        StartCoroutine(CheckUIButtonReceivesClicksRoutine());
    }
    // Quick diagnostics: logs EventSystem, GraphicRaycaster, Button active/interactable and performs a UI raycast at the button's center
    System.Collections.IEnumerator CheckUIButtonReceivesClicksRoutine()
    {
        // EventSystem
        var es = EventSystem.current;
        Debug.Log($"PlacementModeToggle: EventSystem present = { (es != null) }");

        if (es != null)
        {
            var module = es.currentInputModule;
            Debug.Log($"PlacementModeToggle: EventSystem.currentInputModule = {(module != null ? module.GetType().Name : "null")}, enabled={(module != null ? module.enabled.ToString() : "n/a")}");
        }

        if (uiButton == null)
        {
            Debug.Log("PlacementModeToggle: no uiButton assigned/found for diagnostics");
            yield break;
        }

        Debug.Log($"PlacementModeToggle: uiButton activeInHierarchy={uiButton.gameObject.activeInHierarchy}, interactable={uiButton.interactable}");

        // Find a GraphicRaycaster on the parent canvas
        var gr = uiButton.GetComponentInParent<GraphicRaycaster>();
        Debug.Log($"PlacementModeToggle: GraphicRaycaster on parent canvas = { (gr != null) }");

        if (gr != null)
        {
            Debug.Log($"PlacementModeToggle: GraphicRaycaster enabled={gr.enabled}, ignoreReversedGraphics={gr.ignoreReversedGraphics}, blockingObjects={gr.blockingObjects}, blockingMask={gr.blockingMask}");
        }

        // Log parent canvas properties
        var parentCanvas = uiButton.GetComponentInParent<Canvas>();
        if (parentCanvas != null)
        {
            Debug.Log($"PlacementModeToggle: Parent Canvas name={parentCanvas.name}, enabled={parentCanvas.enabled}, renderMode={parentCanvas.renderMode}, overrideSorting={parentCanvas.overrideSorting}, sortingOrder={parentCanvas.sortingOrder}");
            // List graphics on this canvas
            var canvasGraphics = parentCanvas.GetComponentsInChildren<Graphic>(true);
            Debug.Log($"PlacementModeToggle: Parent canvas has {canvasGraphics.Length} Graphic(s).");
            for (int i = 0; i < canvasGraphics.Length; i++)
            {
                var g = canvasGraphics[i];
                Debug.Log($"  CanvasGraphic[{i}]: name={g.gameObject.name}, raycastTarget={g.raycastTarget}, enabled={g.enabled}");
            }
        }

        // Walk up from the button and log any CanvasGroup that may block raycasts
        var cg = uiButton.GetComponentInParent<CanvasGroup>();
        if (cg != null)
        {
            Debug.Log($"PlacementModeToggle: Nearest CanvasGroup found on '{cg.gameObject.name}': interactable={cg.interactable}, blocksRaycasts={cg.blocksRaycasts}, ignoreParentGroups={cg.ignoreParentGroups}");
        }

        // If EventSystem or GraphicRaycaster missing, we can't do the raycast test now. But input modules often initialize a frame or two later,
        // so we'll retry a few times before giving up.
        const int retries = 6;
        const float delay = 0.05f;

        int attempt = 0;
        while ((es == null || es.currentInputModule == null || gr == null) && attempt < retries)
        {
            Debug.Log($"PlacementModeToggle: waiting for EventSystem/input module/GraphicRaycaster to initialize (attempt {attempt + 1}/{retries})");
            attempt++;
            yield return new WaitForSecondsRealtime(delay);
            es = EventSystem.current;
            gr = uiButton.GetComponentInParent<GraphicRaycaster>();
            if (es != null)
            {
                var module = es.currentInputModule;
                Debug.Log($"PlacementModeToggle: rechecked EventSystem.currentInputModule = {(module != null ? module.GetType().Name : "null")}");
            }
        }

        if (es == null || gr == null)
        {
            Debug.Log("PlacementModeToggle: skipping UI raycast test because EventSystem or GraphicRaycaster is missing after retries");
            yield break;
        }

        // Build a PointerEventData at the center of the button. Use the parent Canvas's camera for camera-space canvases.
        var rt = uiButton.GetComponent<RectTransform>();
        Camera cam = null;
        if (parentCanvas != null)
        {
            cam = parentCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : (parentCanvas.worldCamera != null ? parentCanvas.worldCamera : Camera.main);
        }
        else
        {
            cam = Camera.main;
        }

        Debug.Log($"PlacementModeToggle: using camera = {(cam != null ? cam.name : "null (ScreenSpaceOverlay or no camera)")}");

        // Compute a more accurate screen-space center by averaging world corners
        Vector3[] corners = new Vector3[4];
        rt.GetWorldCorners(corners);
        Vector3 worldCenter = (corners[0] + corners[1] + corners[2] + corners[3]) * 0.25f;
        Vector2 screenPos = RectTransformUtility.WorldToScreenPoint(cam, worldCenter);

        Debug.Log($"PlacementModeToggle: Button rect size = {rt.rect.size}, worldCenter={worldCenter}, screenPos={screenPos}");

        var ped = new PointerEventData(es)
        {
            position = screenPos
        };

        var results = new System.Collections.Generic.List<RaycastResult>();
        gr.Raycast(ped, results);

        Debug.Log($"PlacementModeToggle: UI raycast at button center hit {results.Count} Graphic(s)");
        for (int i = 0; i < results.Count; i++)
        {
            var r = results[i];
            Debug.Log($"  [{i}] hit {r.gameObject.name} (go==uiButton? {r.gameObject == uiButton.gameObject}) depth={r.depth} module={r.module}");
        }

        if (results.Count > 0 && results[0].gameObject == uiButton.gameObject)
        {
            Debug.Log("PlacementModeToggle: UI raycast top hit is the button — clicks should reach it");
        }
        else if (results.Count > 0)
        {
            Debug.Log("PlacementModeToggle: UI raycast top hit is NOT the button — another Graphic may be blocking clicks");
        }
        else
        {
            Debug.Log("PlacementModeToggle: UI raycast hit 0 graphics at the button center");

            // Try non-destructive runtime fix: temporarily disable overlapping Graphics and re-check.
            try
            {
                Debug.Log("PlacementModeToggle: attempting UIBlockerRuntimeFixer to disable overlapping Graphics and re-run raycast");
                var fixer = uiButton.GetComponent<UIBlockerRuntimeFixer>();
                bool createdFixer = false;
                if (fixer == null)
                {
                    fixer = uiButton.gameObject.AddComponent<UIBlockerRuntimeFixer>();
                    fixer.targetButton = uiButton;
                    fixer.runOnStart = false; // we'll call ApplyFix() explicitly
                    fixer.revertOnStop = true;
                    createdFixer = true;
                }

                fixer.ApplyFix();

                // re-run the raycast
                results.Clear();
                gr.Raycast(ped, results);
                Debug.Log($"PlacementModeToggle: After UIBlockerRuntimeFixer, UI raycast at button center hit {results.Count} Graphic(s)");
                if (results.Count > 0 && results[0].gameObject == uiButton.gameObject)
                {
                    Debug.Log("PlacementModeToggle: UIBlockerRuntimeFixer appeared to fix blocking — clicks should reach the button now");
                }
                else if (results.Count > 0)
                {
                    Debug.Log("PlacementModeToggle: After fixing, top hit is still not the button — further inspection needed");
                }
                else
                {
                    Debug.Log("PlacementModeToggle: After fixing, raycast still hit 0 graphics at button center");
                }

                // If we created the temporary fixer component and it didn't need to persist, remove it (it will have already modified Graphics and stored original states.)
                if (createdFixer)
                {
                    // Defer cleanup until end of frame to allow other systems to react; but calling RevertFix now would restore states.
                    // Keep the component so it will revert on scene stop or we can remove it safely.
                    // If you prefer auto-removal, uncomment the following lines to revert and destroy immediately:
                    // fixer.RevertFix();
                    // Destroy(fixer);
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("PlacementModeToggle: Exception while attempting UIBlockerRuntimeFixer: " + ex.Message);
            }
        }
    }


    public void ToggleMode()
    {
        Debug.Log("PlacementModeToggle.ToggleMode called");
        if (tattooPlacement == null)
        {
            Debug.LogWarning("PlacementModeToggle.ToggleMode: tattooPlacement is null");
            return;
        }

        var prev = tattooPlacement.placementMode;
        if (prev == TattooPlacement.PlacementMode.TapPlacement)
            tattooPlacement.placementMode = TattooPlacement.PlacementMode.MarkerTracking;
        else
            tattooPlacement.placementMode = TattooPlacement.PlacementMode.TapPlacement;

        Debug.Log($"PlacementModeToggle: mode changed {prev} -> {tattooPlacement.placementMode}");
        UpdateButtonText();
    }

    void UpdateButtonText()
    {
        if (buttonText != null && tattooPlacement != null)
        {
            var text = $"Mode: {tattooPlacement.placementMode}";
            buttonText.text = text;
            Debug.Log($"PlacementModeToggle: button text set to '{text}'");
        }
    }

    void Update()
    {
        // Debug hotkey: press 'T' in Play to toggle mode (useful when UI clicks don't register)
        if (Input.GetKeyDown(KeyCode.T))
        {
            Debug.Log("PlacementModeToggle: hotkey T pressed - calling ToggleMode()");
            ToggleMode();
        }


    }

    void OnDestroy()
    {
        if (uiButton != null)
        {
            uiButton.onClick.RemoveListener(ToggleMode);
            Debug.Log("PlacementModeToggle: removed auto-wired Button.onClick listener on destroy");
        }
    }

    void OnDisable()
    {
        if (uiButton != null)
        {
            uiButton.onClick.RemoveListener(ToggleMode);
            Debug.Log("PlacementModeToggle: removed auto-wired Button.onClick listener on disable");
        }
    }
}
