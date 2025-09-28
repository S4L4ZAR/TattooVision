using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.EventSystems;
using TMPro;

[RequireComponent(typeof(ARRaycastManager))]
public class TattooPlacement : MonoBehaviour
{
    public enum PlacementMode { TapPlacement, MarkerTracking }
    [Header("Mode")]
    public PlacementMode placementMode = PlacementMode.TapPlacement;

    [Header("Prefab / UI")]
    public GameObject tattooPrefab;                 // assign prefab
    public TMP_Text debugText;
    public bool showDebugLogs = true;

    [Header("Tap Mode (fallback)")]
    public bool useFallbackPlaneForTesting = true;
    public float fallbackDistance = 0.4f;

    // AR managers (found at Awake)
    ARRaycastManager raycastManager;
    ARTrackedImageManager trackedImageManager;
    ARAnchorManager anchorManager;
    ARPlaneManager planeManager;
    ARPointCloudManager pointCloudManager;

    // runtime state
    readonly static List<ARRaycastHit> hits = new List<ARRaycastHit>();
    readonly Dictionary<string, GameObject> spawnedByImage = new Dictionary<string, GameObject>(); // key: referenceImage.name
    GameObject spawnedFallbackTattoo; // for Tap mode fallback placement

    void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>() ?? UnityEngine.Object.FindAnyObjectByType<ARRaycastManager>();
        trackedImageManager = UnityEngine.Object.FindAnyObjectByType<ARTrackedImageManager>();
        anchorManager = UnityEngine.Object.FindAnyObjectByType<ARAnchorManager>();
        planeManager = UnityEngine.Object.FindAnyObjectByType<ARPlaneManager>();
        pointCloudManager = UnityEngine.Object.FindAnyObjectByType<ARPointCloudManager>();
    }

    void OnEnable()
    {
    if (trackedImageManager != null)
    {
#pragma warning disable 618
        trackedImageManager.trackedImagesChanged += OnTrackedImagesChanged;
#pragma warning restore 618
    }
    }

    void OnDisable()
    {
    if (trackedImageManager != null)
    {
#pragma warning disable 618
        trackedImageManager.trackedImagesChanged -= OnTrackedImagesChanged;
#pragma warning restore 618
    }
    }

    void Update()
    {
        if (placementMode != PlacementMode.TapPlacement) return;
        if (Input.touchCount == 0) return;

        Touch touch = Input.GetTouch(0);
        if (touch.phase != TouchPhase.Began) return;

        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId))
        {
            DebugLog("Touch over UI, ignoring");
            return;
        }

        // Prefer plane raycasts first (more stable for placement). If no plane hit, fall back to
        // feature points, then finally the camera-forward fallback used for testing.
        bool didPlace = false;
        if (raycastManager != null && ARSession.state == ARSessionState.SessionTracking)
        {
            // 1) Plane hit
            if (raycastManager.Raycast(touch.position, hits, TrackableType.Planes | TrackableType.PlaneWithinPolygon))
            {
                Pose hitPose = hits[0].pose;
                CreateOrMoveFallbackTattoo(hitPose);
                DebugLog($"Placed on AR plane at {hitPose.position}");
                didPlace = true;
            }
            else if (raycastManager.Raycast(touch.position, hits, TrackableType.FeaturePoint))
            {
                Pose hitPose = hits[0].pose;
                CreateOrMoveFallbackTattoo(hitPose);
                DebugLog($"Placed on AR feature point at {hitPose.position}");
                didPlace = true;
            }
        }

        if (!didPlace && useFallbackPlaneForTesting && Camera.main != null)
        {
            Vector3 pos = Camera.main.transform.position + Camera.main.transform.forward * fallbackDistance;
            Quaternion rot = Quaternion.LookRotation(Camera.main.transform.forward, Vector3.up);
            CreateOrMoveFallbackTattoo(new Pose(pos, rot));
            DebugLog("Placed fallback tattoo in front of camera");
        }
    }

    // toggles mode from UI
    public void ToggleMode()
    {
        if (placementMode == PlacementMode.TapPlacement) SetMode(PlacementMode.MarkerTracking);
        else SetMode(PlacementMode.TapPlacement);
    }

    public void SetMode(PlacementMode mode)
    {
        if (placementMode == mode) return;
        placementMode = mode;

        if (placementMode == PlacementMode.MarkerTracking)
        {
            // clear tap fallback placements
            DestroyFallback();
        }
        else // switched to tap
        {
            // clear marker-based spawned objects (they will re-spawn when marker seen again)
            DestroyAllMarkerSpawned();
        }

        DebugLog($"Mode set to {placementMode}");
        UpdateDebugText($"Mode: {placementMode}");

        // Enforce visibility rules after changing mode: remove any on-screen tattoos
        // unless we're in TapPlacement mode or a marker is currently tracked.
        EnforceModeVisibility(placementMode);
    }

    // Remove on-screen tattoos when changing modes unless tap placement or a marker is currently seen.
    void EnforceModeVisibility(PlacementMode mode)
    {
        if (mode == PlacementMode.TapPlacement) return; // keep tap/fallback tattoos

        // For MarkerTracking mode: if we currently see a tracked marker, allow marker-spawned tattoos.
        bool sawMarker = false;
        if (trackedImageManager != null)
        {
            try
            {
                foreach (var img in trackedImageManager.trackables)
                {
                    if (img.trackingState == TrackingState.Tracking)
                    {
                        sawMarker = true;
                        break;
                    }
                }
            }
            catch { }
        }

        if (!sawMarker)
        {
            // No marker visible: remove any fallback or previously spawned tattoos so the screen is clean.
            DestroyFallback();
            DestroyAllMarkerSpawned();
            DebugLog("EnforceModeVisibility: No marker tracked — removed on-screen tattoos due to mode change");
        }
    }

    // tracked image events
#pragma warning disable 618
    private void OnTrackedImagesChanged(ARTrackedImagesChangedEventArgs args)
#pragma warning restore 618
    {
        if (placementMode != PlacementMode.MarkerTracking) return;

        foreach (var added in args.added)     SpawnOrUpdateOnMarker(added);
        foreach (var updated in args.updated) SpawnOrUpdateOnMarker(updated);
        foreach (var removed in args.removed)
        {
            string key = removed.referenceImage.name;
            if (spawnedByImage.TryGetValue(key, out var go))
            {
                Destroy(go);
                spawnedByImage.Remove(key);
                DebugLog($"Removed spawned tattoo for {key}");
            }
        }
    }

    private void SpawnOrUpdateOnMarker(ARTrackedImage trackedImage)
    {
        if (tattooPrefab == null) return;

        string key = trackedImage.referenceImage.name;

        // instantiate if missing
        if (!spawnedByImage.ContainsKey(key))
        {
            GameObject inst = Instantiate(tattooPrefab, trackedImage.transform);
            EnsureRenderable(inst);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            spawnedByImage[key] = inst;
            DebugLog($"Spawned tattoo for marker {key}");
        }

        GameObject spawned = spawnedByImage[key];
        // parent to tracked image transform so it follows automatically
        spawned.transform.SetParent(trackedImage.transform, false);

        // scale to match tracked image physical size
        Vector2 size = trackedImage.size; // meters
        spawned.transform.localScale = new Vector3(size.x, size.y, 1f);

        // visibility by tracking state
        bool visible = trackedImage.trackingState == TrackingState.Tracking;
        if (spawned.activeSelf != visible) spawned.SetActive(visible);
    }

    // create or move fallback tattoo (tap mode)
    void CreateOrMoveFallbackTattoo(Pose pose)
    {
        if (spawnedFallbackTattoo == null)
        {
            // try to attach to anchor if possible
            ARAnchor anchor = CreateAnchorAtPose(pose);
            if (anchor != null)
            {
                spawnedFallbackTattoo = Instantiate(tattooPrefab, anchor.transform);
                EnsureRenderable(spawnedFallbackTattoo);
                spawnedFallbackTattoo.transform.localPosition = Vector3.zero;
                spawnedFallbackTattoo.transform.localRotation = Quaternion.identity;
            }
            else
            {
                spawnedFallbackTattoo = Instantiate(tattooPrefab, pose.position, pose.rotation);
                EnsureRenderable(spawnedFallbackTattoo);
            }
        }
        else
        {
            spawnedFallbackTattoo.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }
    }

    ARAnchor CreateAnchorAtPose(Pose pose)
    {
        if (anchorManager != null)
        {
            // Try to call available Add/TryAdd methods via reflection to support multiple ARFoundation versions
            try
            {
                var t = anchorManager.GetType();

                // 1) AddAnchor(Pose) -> returns ARAnchor
                var addMethod = t.GetMethod("AddAnchor", new[] { typeof(Pose) });
                if (addMethod != null)
                {
                    var result = addMethod.Invoke(anchorManager, new object[] { pose });
                    return result as ARAnchor;
                }

                // 2) TryAddAnchor(Pose, out ARAnchor) -> returns bool and out parameter
                var tryAdd = t.GetMethod("TryAddAnchor", new[] { typeof(Pose), typeof(ARAnchor).MakeByRefType() });
                if (tryAdd != null)
                {
                    var args = new object[] { pose, null };
                    var ok = (bool)tryAdd.Invoke(anchorManager, args);
                    if (ok) return args[1] as ARAnchor;
                }

                // 3) TryAddAnchor(Pose) -> returns ARAnchor (some versions)
                var tryAddAlt = t.GetMethod("TryAddAnchor", new[] { typeof(Pose) });
                if (tryAddAlt != null)
                {
                    var res = tryAddAlt.Invoke(anchorManager, new object[] { pose });
                    return res as ARAnchor;
                }
            }
            catch {
                // ignore and fallback to GameObject-based anchor
            }
        }

        // fallback: create empty GO and add ARAnchor if available
        var go = new GameObject("TattooAnchor");
        go.transform.position = pose.position;
        go.transform.rotation = pose.rotation;
        return go.AddComponent<ARAnchor>();
    }

    // Ensure the spawned tattoo has a visible Renderer. If the prefab does not contain one,
    // create a simple Quad child and assign a transparent tattoo material if available.
    void EnsureRenderable(GameObject go)
    {
        if (go == null) return;

        var existing = go.GetComponentInChildren<Renderer>();
        // If there's an existing renderer, ensure it has a valid mesh/texture. If not, create a visible quad child.
        if (existing != null)
        {
            var mf = existing.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh == null)
            {
                // treat as missing mesh and create quad fallback
            }
            else
            {
                return; // existing renderer looks usable
            }
        }

        // create a quad child
        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "TattooQuad";
        // parent to the tattoo root
        quad.transform.SetParent(go.transform, false);
        quad.transform.localPosition = Vector3.zero;
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = Vector3.one;

        // remove collider
        var col = quad.GetComponent<Collider>();
        if (col != null) Destroy(col);

        // try to find a TransparentTattoo material in project (editor-only). Fallback to a simple
        // transparent material at runtime if not available.
        Material mat = null;
#if UNITY_EDITOR
        var matPath = "Assets/TransparentTattoo.mat";
        try
        {
            mat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(matPath);
        }
        catch { }
#endif

        if (mat == null)
        {
            // fallback material using Sprites/Default so transparency works
            var shader = Shader.Find("Sprites/Default");
            if (shader != null) mat = new Material(shader);
        }

        var rend = quad.GetComponent<Renderer>();
        if (rend != null && mat != null)
        {
            rend.material = mat;
        }
    }

    // change texture on all spawned tattoos (call after NativeGallery load)
    public void ChangeSpawnedTattooTexture(Texture2D tex)
    {
        if (tex == null) return;

        foreach (var kv in spawnedByImage)
        {
            var r = kv.Value.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                r.material = new Material(r.sharedMaterial);
                r.material.mainTexture = tex;
            }
        }

        if (spawnedFallbackTattoo != null)
        {
            var r = spawnedFallbackTattoo.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                r.material = new Material(r.sharedMaterial);
                r.material.mainTexture = tex;
            }
        }

        DebugLog("Applied new tattoo texture to spawned instances");
    }

    void DestroyAllMarkerSpawned()
    {
        foreach (var kv in spawnedByImage)
            if (kv.Value != null) Destroy(kv.Value);
        spawnedByImage.Clear();
    }

    void DestroyFallback()
    {
        if (spawnedFallbackTattoo != null)
        {
            Destroy(spawnedFallbackTattoo);
            spawnedFallbackTattoo = null;
        }
    }

    int GetTotalPointCount()
    {
        if (pointCloudManager == null) return 0;
        int total = 0;
        try
        {
            foreach (var cloud in pointCloudManager.trackables)
            {
                var positions = cloud.positions;
                if (positions == null) continue;

                // positions can be different collection types across ARFoundation versions
                try
                {
                    var posType = positions.GetType();
                    // property Count
                    var prop = posType.GetProperty("Count");
                    if (prop != null)
                    {
                        var val = prop.GetValue(positions);
                        if (val is int cnt) { total += cnt; continue; }
                    }

                    // property Length
                    var propLen = posType.GetProperty("Length");
                    if (propLen != null)
                    {
                        var val = propLen.GetValue(positions);
                        if (val is int cnt) { total += cnt; continue; }
                    }

                    // method Count()
                    var meth = posType.GetMethod("Count", System.Type.EmptyTypes);
                    if (meth != null)
                    {
                        var val = meth.Invoke(positions, null);
                        if (val is int cnt) { total += cnt; continue; }
                    }

                    // fallback: enumerate non-generic IEnumerable
                    var ienum = positions as System.Collections.IEnumerable;
                    if (ienum != null)
                    {
                        int c = 0;
                        foreach (var _ in ienum) c++;
                        total += c;
                    }
                }
                catch { }
            }
        }
        catch { }
        return total;
    }

    void DebugLog(string s)
    {
        if (showDebugLogs) Debug.Log("[TattooPlacement] " + s);
        UpdateDebugText(s);
    }

    void UpdateDebugText(string s)
    {
        if (debugText != null) debugText.text = s;
    }
}
