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
    public PlacementMode placementMode = PlacementMode.MarkerTracking;

    [Header("Prefab / UI")]
    public GameObject tattooPrefab;                 // assign prefab
    public TMP_Text debugText;
    public bool showDebugLogs = true;

    [Header("Tap Mode (fallback)")]
    public bool useFallbackPlaneForTesting = true;
    public float fallbackDistance = 0.4f;
    [Header("Distance Scaling")]
    public bool enableDistanceScaling = true; // shrink/enlarge based on distance to camera
    public float distanceReference = 1.0f; // meters: reference distance that produces scale factor 1 (use ~1m for marker)
    public float minDistanceScale = 0.5f; // minimum multiplier (keep at least half-size)
    public float maxDistanceScale = 2.0f; // maximum multiplier
    [Header("Startup")]
    public bool startInMarkerTracking = true; // if true, force MarkerTracking on Start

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
    GameObject currentTapTattoo;
    readonly List<GameObject> placedTapTattoos = new List<GameObject>();
    readonly System.Collections.Generic.Dictionary<GameObject, Vector3> baseScales = new System.Collections.Generic.Dictionary<GameObject, Vector3>();

    void Awake()
    {
        raycastManager = GetComponent<ARRaycastManager>() ?? UnityEngine.Object.FindAnyObjectByType<ARRaycastManager>();
        trackedImageManager = UnityEngine.Object.FindAnyObjectByType<ARTrackedImageManager>();
        anchorManager = UnityEngine.Object.FindAnyObjectByType<ARAnchorManager>();
        planeManager = UnityEngine.Object.FindAnyObjectByType<ARPlaneManager>();
        pointCloudManager = UnityEngine.Object.FindAnyObjectByType<ARPointCloudManager>();
    }

    void Start()
    {
        // ensure UI shows initial mode
        if (startInMarkerTracking)
        {
            SetMode(PlacementMode.MarkerTracking);
        }
        else
        {
            SetMode(placementMode);
        }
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
            CreateOrMoveTapTattoo(new Pose(pos, rot));
            DebugLog("Placed fallback tattoo in front of camera");
        }
    }

    // Create or move the single tap-placed tattoo (one instance the user moves by tapping)
    void CreateOrMoveTapTattoo(Pose pose)
    {
        if (tattooPrefab == null) return;
        // Switching to a tap tattoo: remove any marker-spawned tattoos to keep only one tattoo visible.
        DestroyAllMarkerSpawned();
        // Also clear any previously spawned tap tattoos to ensure a single active tattoo.
        DestroyAllTapSpawned();

        if (currentTapTattoo == null)
        {
            ARAnchor anchor = CreateAnchorAtPose(pose);
            if (anchor != null)
            {
                currentTapTattoo = Instantiate(tattooPrefab, anchor.transform);
                currentTapTattoo.transform.localPosition = Vector3.zero;
                currentTapTattoo.transform.localRotation = Quaternion.identity;
            }
            else
            {
                currentTapTattoo = Instantiate(tattooPrefab, pose.position, pose.rotation);
            }
            EnsureRenderable(currentTapTattoo);
            // capture base scale for this tattoo's visual so distance scaling is stable
            var tapVisual = currentTapTattoo.transform.Find("TattooQuad") ?? currentTapTattoo.GetComponentInChildren<Renderer>()?.transform;
            if (tapVisual != null)
            {
                baseScales[currentTapTattoo] = tapVisual.localScale;
            }
        }
        else
        {
            currentTapTattoo.transform.SetPositionAndRotation(pose.position, pose.rotation);
        }

        // set base scale to tracked image size if available, otherwise leave as-is
        // apply distance scaling immediately
        var tapVisual2 = currentTapTattoo.transform.Find("TattooQuad") ?? currentTapTattoo.GetComponentInChildren<Renderer>()?.transform;
        if (tapVisual2 != null)
        {
            if (enableDistanceScaling && Camera.main != null)
            {
                Vector3 baseScale = tapVisual2.localScale;
                if (baseScales.TryGetValue(currentTapTattoo, out var s)) baseScale = s;
                ApplyDistanceScaling(tapVisual2, baseScale);
            }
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

        // On any mode change, clear all existing tattoos so the screen is clean.
        // The active mode will re-create tattoos as appropriate (marker-spawn when markers are seen,
        // or tap-spawn when the user taps).
        DestroyFallback();
        DestroyAllMarkerSpawned();
        DestroyAllTapSpawned();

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
            DestroyAllTapSpawned();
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

        // If user is in marker mode, ensure any tap-placed tattoos are removed so only
        // the marker-based tattoo is visible.
        DestroyAllTapSpawned();

        string key = trackedImage.referenceImage.name;

        // instantiate if missing
        if (!spawnedByImage.ContainsKey(key))
        {
            GameObject inst = Instantiate(tattooPrefab, trackedImage.transform);
            // normalize transform to avoid prefab-local offsets
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            inst.transform.localScale = Vector3.one;
            // force a clean quad renderable for marker-spawned tattoos to avoid corrupted meshes
            EnsureRenderable(inst, true);
            spawnedByImage[key] = inst;
            DebugLog($"Spawned tattoo for marker {key}");
        }

        GameObject spawned = spawnedByImage[key];
        // parent to tracked image transform so it follows automatically
        spawned.transform.SetParent(trackedImage.transform, false);

        // Ensure the root is centered on the tracked image and has neutral scale. The visible
        // quad (created by EnsureRenderable) will be positioned/scaled to match the reference image.
        spawned.transform.localPosition = Vector3.zero;
        spawned.transform.localScale = Vector3.one;

        // scale to match tracked image physical size (apply to visual child)
        Vector2 size = trackedImage.size; // meters

        // Try to find the visual child (created by EnsureRenderable) named TattooQuad
        Transform visual = spawned.transform.Find("TattooQuad");
        if (visual == null)
        {
            // fallback to any child that has a Renderer
            var childR = spawned.GetComponentInChildren<Renderer>();
            if (childR != null) visual = childR.transform;
        }

            if (visual != null)
        {
            visual.localPosition = Vector3.zero;

            // orient visual so it faces the camera in world space while remaining child of the marker
            if (Camera.main != null)
            {
                // Use vector from visual to camera to face the camera reliably (avoids using camera.forward)
                Vector3 worldPos = visual.transform.position;
                Vector3 toCam = Camera.main.transform.position - worldPos;
                if (toCam.sqrMagnitude < 0.000001f) toCam = Camera.main.transform.forward;
                Quaternion desiredWorld = Quaternion.LookRotation(toCam, Vector3.up);
                Quaternion localRot = Quaternion.Inverse(trackedImage.transform.rotation) * desiredWorld;
                visual.localRotation = localRot;

                // Nudge the visual slightly toward the camera in world space to avoid z-fighting/occlusion
                try
                {
                    Vector3 worldForward = visual.transform.forward; // after rotation
                    visual.transform.position = visual.transform.position + worldForward * 0.002f; // 2mm
                }
                catch { }
            }
            else visual.localRotation = Quaternion.identity;

            // base scale matches tracked image physical size exactly
            Vector3 baseScale = new Vector3(size.x, size.y, 1f);
            visual.localScale = baseScale;
            if (showDebugLogs) Debug.Log($"[TattooPlacement] Marker visual positioned: rootLocalPos={spawned.transform.localPosition}, visualWorldPos={visual.transform.position}, visualLocalScale={visual.localScale}");
            DebugLog($"Marker tattoo ready for {key}: worldPos={visual.transform.position}, localScale={visual.localScale}");
        }
        else
        {
            // no visual child found — fallback to setting the root transform
            if (Camera.main != null)
            {
                Quaternion desiredWorld = Quaternion.LookRotation(Camera.main.transform.forward, Vector3.up);
                Quaternion localRot = Quaternion.Inverse(trackedImage.transform.rotation) * desiredWorld;
                spawned.transform.localRotation = localRot;
            }
            spawned.transform.localScale = new Vector3(size.x, size.y, 1f);
        }

        // visibility by tracking state
        bool visible = trackedImage.trackingState == TrackingState.Tracking;
        if (spawned.activeSelf != visible) spawned.SetActive(visible);
        DebugLog($"Marker tattoo visibility for {key}: trackingState={trackedImage.trackingState}, visible={visible}");
    }

    // create or move fallback tattoo (tap mode)
    void CreateOrMoveFallbackTattoo(Pose pose)
    {
        // Legacy single fallback behaviour preserved: move existing fallback tattoo if present,
        // otherwise create one instance as fallback. New tap placement will spawn distinct tattoos.
        // If creating/moving a fallback tattoo, remove any marker-spawned tattoos so only the
        // fallback/tap tattoo is visible on screen.
        DestroyAllMarkerSpawned();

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
            DebugLog($"Created fallback tattoo at {spawnedFallbackTattoo.transform.position}");
        }
        else
        {
            spawnedFallbackTattoo.transform.SetPositionAndRotation(pose.position, pose.rotation);
            DebugLog($"Moved fallback tattoo to {pose.position}");
        }
    }

    // Spawn a new tattoo at the specified pose (used by TapPlacement and fallback placement)
    void SpawnTattooAtPose(Pose pose)
    {
        if (tattooPrefab == null) return;
        // When explicitly spawning a tattoo (tap placement), remove any marker-spawned tattoos
        // and also remove other tap-spawned tattoos so there's exactly one on-screen if desired.
        DestroyAllMarkerSpawned();
        DestroyAllTapSpawned();

        ARAnchor anchor = CreateAnchorAtPose(pose);
        GameObject inst;
        if (anchor != null)
        {
            inst = Instantiate(tattooPrefab, anchor.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
        }
        else
        {
            inst = Instantiate(tattooPrefab, pose.position, pose.rotation);
        }

        EnsureRenderable(inst);
        // apply distance scaling for tap-spawned tattoos too
        if (enableDistanceScaling && Camera.main != null)
        {
            var visual = inst.transform.Find("TattooQuad") ?? inst.GetComponentInChildren<Renderer>()?.transform;
            if (visual != null) ApplyDistanceScaling(visual, visual.localScale);
        }

        placedTapTattoos.Add(inst);
        DebugLog("Spawned tattoo at tap/fallback pose");
    }

    void ApplyDistanceScaling(Transform visual, Vector3 baseScale)
    {
        if (visual == null || Camera.main == null) return;
        float dist = Vector3.Distance(visual.position, Camera.main.transform.position);
        if (dist <= 0f) { visual.localScale = baseScale; return; }

        float factor = distanceReference / dist;
        factor = Mathf.Clamp(factor, minDistanceScale, maxDistanceScale);
        visual.localScale = baseScale * factor;
    }

    void DestroyAllTapSpawned()
    {
        if (currentTapTattoo != null) { Destroy(currentTapTattoo); currentTapTattoo = null; }
        foreach (var t in placedTapTattoos) if (t != null)
            {
                // remove any base scale entry
                if (baseScales.ContainsKey(t)) baseScales.Remove(t);
                Destroy(t);
            }
        placedTapTattoos.Clear();
        // Also remove base scale for currentTapTattoo if present
        // (currentTapTattoo already set to null above)
        var keysToRemove = new List<GameObject>();
        foreach (var kv in baseScales)
        {
            if (kv.Key == null) keysToRemove.Add(kv.Key);
        }
        foreach (var k in keysToRemove) baseScales.Remove(k);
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
    void EnsureRenderable(GameObject go, bool forceReplace = false)
    {
        if (go == null) return;

        var existing = go.GetComponentInChildren<Renderer>();
        // If an existing renderer exists and forceReplace is false, only use it if it looks valid.
        if (existing != null && !forceReplace)
        {
            var mf = existing.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh == null)
            {
                // treat as missing mesh and fall through to create quad
            }
            else
            {
                return; // existing renderer looks usable
            }
        }

        // Capture original main texture from existing renderer (if any) so we can reuse it on the quad.
        Texture originalTex = null;
        if (existing != null)
        {
            try
            {
                var existingMat = existing.sharedMaterial;
                if (existingMat != null) originalTex = existingMat.mainTexture;
            }
            catch { }
        }

        // If forceReplace is true, remove any existing renderers/meshfilters under this object so we can create a clean quad.
        if (forceReplace)
        {
            try
            {
                var rends = go.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rends) Destroy(r);

                var mfs = go.GetComponentsInChildren<MeshFilter>(true);
                foreach (var m in mfs) Destroy(m);
            }
            catch { }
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
            // If we captured an original texture, apply it to the new material so the tattoo artwork remains.
            if (originalTex != null)
            {
                mat.mainTexture = originalTex;
            }
            rend.material = mat;
            // ensure renderer is enabled and visible
            try
            {
                rend.enabled = true;
                // ensure neutral tint
                if (rend.material.HasProperty("_Color")) rend.material.color = Color.white;
            }
            catch { }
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

        // also update the tap-placed tattoo(s)
        if (currentTapTattoo != null)
        {
            var r = currentTapTattoo.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                r.material = new Material(r.sharedMaterial);
                r.material.mainTexture = tex;
            }
        }

        foreach (var t in placedTapTattoos)
        {
            if (t == null) continue;
            var r2 = t.GetComponentInChildren<Renderer>();
            if (r2 != null)
            {
                r2.material = new Material(r2.sharedMaterial);
                r2.material.mainTexture = tex;
            }
        }

        DebugLog("Applied new tattoo texture to spawned instances");
    }

    void DestroyAllMarkerSpawned()
    {
        foreach (var kv in spawnedByImage)
        {
            if (kv.Value != null)
            {
                if (baseScales.ContainsKey(kv.Value)) baseScales.Remove(kv.Value);
                Destroy(kv.Value);
            }
        }
        spawnedByImage.Clear();
    }

    void DestroyFallback()
    {
        if (spawnedFallbackTattoo != null)
        {
            if (baseScales.ContainsKey(spawnedFallbackTattoo)) baseScales.Remove(spawnedFallbackTattoo);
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
