using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Lightweight runtime diagnostic helper.
// Auto-finds a GameObject named "ModeToggleButton" (or you can set Target in inspector)
// and performs several GraphicRaycaster.Raycast tests across the button rect.
// Logs Canvas / GraphicRaycaster / CanvasGroup state and all Graphics hit (if any).
public class UIRaycastDiagnostics : MonoBehaviour
{
    public GameObject Target; // optional, falls back to name lookup
    public int SamplesPerAxis = 3; // number of sample points per axis (3 -> center + corners + edges)

    void Start()
    {
        if (Target == null)
        {
            var go = GameObject.Find("ModeToggleButton");
            if (go != null) Target = go;
        }

        StartCoroutine(RunAfterOneFrame());
    }

    System.Collections.IEnumerator RunAfterOneFrame()
    {
        // Wait a short time so UI layout and other start-up code settle.
        yield return null;
        yield return new WaitForSeconds(0.05f);

        RunDiagnostics();
    }

    void RunDiagnostics()
    {
        if (Target == null)
        {
            Debug.LogWarning("UIRaycastDiagnostics: No Target assigned and 'ModeToggleButton' not found in scene.");
            return;
        }

        var rt = Target.GetComponent<RectTransform>();
        if (rt == null)
        {
            Debug.LogWarning($"UIRaycastDiagnostics: Target '{Target.name}' has no RectTransform.");
            return;
        }

        var canvas = Target.GetComponentInParent<Canvas>();
        var gr = canvas ? canvas.GetComponent<GraphicRaycaster>() : null;

        Debug.Log($"UIRaycastDiagnostics: Target='{Target.name}' activeInHierarchy={Target.activeInHierarchy} interactable={GetButtonInteractable(Target)}");
        Debug.Log($"UIRaycastDiagnostics: EventSystem present={(EventSystem.current!=null)} currentInputModule={(EventSystem.current!=null? EventSystem.current.currentInputModule: null)}");

        if (canvas != null)
        {
            Debug.Log($"UIRaycastDiagnostics: Canvas name={canvas.name}, enabled={canvas.enabled}, renderMode={canvas.renderMode}, worldCamera={(canvas.worldCamera!=null?canvas.worldCamera.name:"null")}, overrideSorting={canvas.overrideSorting}, sortingOrder={canvas.sortingOrder}");
        }
        else
        {
            Debug.Log("UIRaycastDiagnostics: No Canvas found for target.");
        }

        if (gr != null)
        {
            Debug.Log($"UIRaycastDiagnostics: GraphicRaycaster.enabled={gr.enabled}, blockingObjects={gr.blockingObjects}, ignoreReversedGraphics={gr.ignoreReversedGraphics}");
        }
        else
        {
            Debug.Log("UIRaycastDiagnostics: No GraphicRaycaster found on parent Canvas.");
        }

        // Log CanvasGroup chain (from target up to root)
        var cgList = new List<CanvasGroup>();
        Transform t = Target.transform;
        while (t != null)
        {
            var cg = t.GetComponent<CanvasGroup>();
            if (cg != null) cgList.Add(cg);
            t = t.parent;
        }
        if (cgList.Count > 0)
        {
            Debug.Log($"UIRaycastDiagnostics: Found {cgList.Count} CanvasGroup(s) on the ancestor chain:");
            for (int i = 0; i < cgList.Count; i++)
            {
                var cg = cgList[i];
                Debug.Log($"  [{i}] obj={cg.gameObject.name}, alpha={cg.alpha}, interactable={cg.interactable}, blocksRaycasts={cg.blocksRaycasts}");
            }
        }

        // Compute sample points in screen space across the rect
    Vector3[] worldCorners = new Vector3[4];
    rt.GetWorldCorners(worldCorners);
    Vector2[] samplePoints = BuildSamplePoints(worldCorners, SamplesPerAxis, canvas);

    Camera cam = canvas ? (canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera) : null;

        var eventSystem = EventSystem.current;
        var evModule = eventSystem != null ? eventSystem.currentInputModule : null;

        for (int i = 0; i < samplePoints.Length; i++)
        {
            var sp = samplePoints[i];
            Debug.Log($"UIRaycastDiagnostics: Sample[{i}] screenPos={sp}");

            if (gr != null && eventSystem != null)
            {
                var ped = new PointerEventData(eventSystem) { position = sp };
                var results = new List<RaycastResult>();
                gr.Raycast(ped, results);
                Debug.Log($"  GraphicRaycaster.Raycast -> {results.Count} result(s)");
                for (int r = 0; r < results.Count; r++)
                {
                    var rr = results[r];
                    Debug.Log($"    [{r}] go={rr.gameObject.name}, module={rr.module}, depth={rr.depth}, index={rr.index}, worldPos={rr.worldPosition}");
                    var g = rr.gameObject.GetComponent<Graphic>();
                    if (g != null)
                    {
                        Debug.Log($"         Graphic name={g.gameObject.name}, raycastTarget={g.raycastTarget}, enabled={g.enabled}, canvasRenderer={g.GetComponent<CanvasRenderer>()!=null}");
                    }
                }
            }
            else
            {
                Debug.Log("  Skipping GraphicRaycaster.Raycast because GraphicRaycaster or EventSystem is missing.");
            }
        }

        // Also try a full canvas raycast: enumerate all Graphics and test Graphic.IsRaycastLocationValid
        // GraphicRegistry.GetGraphicsForCanvas may return a specialized collection (IndexedSet) that doesn't implement
        // a usable enumerator in this Unity version. Copy safely by using indexed access when possible, with reflection
        // fallbacks.
        var allGraphics = new List<Graphic>();
        var regObj = GraphicRegistry.GetGraphicsForCanvas(canvas);
        if (regObj != null)
        {
            // Try to enumerate using non-generic IList first (works for many collection types)
            var asIList = regObj as System.Collections.IList;
            if (asIList != null)
            {
                for (int i = 0; i < asIList.Count; i++)
                {
                    if (asIList[i] is Graphic gg) allGraphics.Add(gg);
                }
            }
            else
            {
                // Reflection fallback: try Count and indexer/get_Item
                var regType = regObj.GetType();
                var countProp = regType.GetProperty("Count");
                var indexerProp = regType.GetProperty("Item");
                var getItemMethod = regType.GetMethod("get_Item");
                if (countProp != null && (indexerProp != null || getItemMethod != null))
                {
                    int c = (int)countProp.GetValue(regObj, null);
                    for (int i = 0; i < c; i++)
                    {
                        object val = null;
                        if (indexerProp != null)
                            val = indexerProp.GetValue(regObj, new object[] { i });
                        else if (getItemMethod != null)
                            val = getItemMethod.Invoke(regObj, new object[] { i });

                        if (val is Graphic gg) allGraphics.Add(gg);
                    }
                }
                else
                {
                    // As a last resort try CopyTo into an array (sized first). Wrap in try/catch.
                    try
                    {
                        var countP = regType.GetProperty("Count");
                        if (countP != null)
                        {
                            int c = (int)countP.GetValue(regObj, null);
                            var arr = new Graphic[c];
                            var copyTo = regType.GetMethod("CopyTo", new System.Type[] { arr.GetType(), typeof(int) });
                            if (copyTo != null)
                            {
                                copyTo.Invoke(regObj, new object[] { arr, 0 });
                                for (int i = 0; i < arr.Length; i++) if (arr[i] != null) allGraphics.Add(arr[i]);
                            }
                        }
                    }
                    catch
                    {
                        Debug.LogWarning("UIRaycastDiagnostics: Couldn't enumerate graphics from GraphicRegistry safely.");
                    }
                }
            }
        }
        Debug.Log($"UIRaycastDiagnostics: All graphics on canvas = {allGraphics.Count}");
        for (int i = 0; i < samplePoints.Length; i++)
        {
            var sp = samplePoints[i];
            Debug.Log($"UIRaycastDiagnostics: Per-graphic IsRaycastLocationValid checks at {sp}:");
            foreach (var g in allGraphics)
            {
                if (!g.raycastTarget || !g.enabled || g.canvasRenderer == null) continue;
                Vector2 localPoint;
                var rtG = g.rectTransform;
                var cameraForGraphic = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
                bool inside = RectTransformUtility.ScreenPointToLocalPointInRectangle(rtG, sp, cameraForGraphic, out localPoint) && rtG.rect.Contains(localPoint);
                if (inside)
                {
                    // Some Unity versions don't expose IsRaycastLocationValid on Graphic publicly.
                    // Instead, log equivalent diagnostic info: raycastTarget, enabled, MaskableGraphic.maskable,
                    // and whether an ancestor Mask/RectMask2D exists which could clip the graphic.
                    var mg = g as UnityEngine.UI.MaskableGraphic;
                    string extra = "";
                    if (mg != null) extra += $", maskable={mg.maskable}";

                    bool ancestorMaskFound = false;
                    Transform at = g.transform.parent;
                    while (at != null)
                    {
                        if (at.GetComponent<UnityEngine.UI.Mask>() != null || at.GetComponent<UnityEngine.UI.RectMask2D>() != null)
                        {
                            ancestorMaskFound = true;
                            break;
                        }
                        at = at.parent;
                    }
                    extra += $", ancestorMaskPresent={ancestorMaskFound}";

                    Debug.Log($"    Graphic '{g.gameObject.name}' inside rect -> raycastTarget={g.raycastTarget}, enabled={g.enabled}{extra}");
                }
            }
        }

        Debug.Log("UIRaycastDiagnostics: Diagnostics complete.");
    }

    bool GetButtonInteractable(GameObject go)
    {
        var b = go.GetComponent<Button>();
        return b != null ? b.interactable : false;
    }

    // Build sample points evenly spaced inside the rect defined by worldCorners (clockwise lower-left..upper-left..)
    Vector2[] BuildSamplePoints(Vector3[] worldCorners, int perAxis, Canvas canvas)
    {
        // worldCorners: 0=bottom-left,1=top-left,2=top-right,3=bottom-right
        var bl = worldCorners[0];
        var tl = worldCorners[1];
        var tr = worldCorners[2];
        var br = worldCorners[3];

        // Choose the correct camera for ScreenPoint conversions: use canvas.worldCamera when not ScreenSpaceOverlay
        Camera cam = null;
        if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            cam = canvas.worldCamera;

        var bls = RectTransformUtility.WorldToScreenPoint(cam, bl);
        var tls = RectTransformUtility.WorldToScreenPoint(cam, tl);
        var trs = RectTransformUtility.WorldToScreenPoint(cam, tr);
        var brs = RectTransformUtility.WorldToScreenPoint(cam, br);

        var minX = Mathf.Min(bls.x, tls.x, trs.x, brs.x);
        var maxX = Mathf.Max(bls.x, tls.x, trs.x, brs.x);
        var minY = Mathf.Min(bls.y, tls.y, trs.y, brs.y);
        var maxY = Mathf.Max(bls.y, tls.y, trs.y, brs.y);

        var pts = new List<Vector2>();
        for (int xi = 0; xi < perAxis; xi++)
        {
            for (int yi = 0; yi < perAxis; yi++)
            {
                float nx = perAxis == 1 ? 0.5f : xi / (float)(perAxis - 1);
                float ny = perAxis == 1 ? 0.5f : yi / (float)(perAxis - 1);
                pts.Add(new Vector2(Mathf.Lerp(minX, maxX, nx), Mathf.Lerp(minY, maxY, ny)));
            }
        }
        return pts.ToArray();
    }
}
