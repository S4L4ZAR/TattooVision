using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using TMPro;
using UnityEngine.EventSystems;
using System.Linq;

[RequireComponent(typeof(ARRaycastManager))]
public class TattooPlacement : MonoBehaviour
{
    public enum PlacementMode { TapPlacement, MarkerTracking }
    [Header("Mode")]
    public PlacementMode placementMode = PlacementMode.TapPlacement;

    [Tooltip("Prefab used for the tattoo. Assign a prefab with the visual mesh in the Inspector.")]
    public GameObject tattooPrefab; // assign in Inspector

    [Header("Debug UI (optional)")]
    public TMP_Text debugText;
    public bool showDebugLogs = true;
    [Header("Debug / Fallback")]
    [Tooltip("If true, when AR raycast returns no hits the system will place the tattoo at a fixed distance in front of the camera for testing.")]
    public bool useFallbackPlaneForTesting = true;
    public float fallbackDistance = 0.4f; // meters in front of camera

    [HideInInspector] public GameObject spawnedTattoo;

    private ARRaycastManager raycastManager;
    private ARAnchorManager anchorManager;
    private ARAnchor currentAnchor;
    private ARPointCloudManager pointCloudManager;
    private PointCloudVisualizer pointCloudVisualizer;
    private ARPlaneManager planeManager;
    private ARTrackedImageManager trackedImageManager;

    private static List<ARRaycastHit> hits = new List<ARRaycastHit>();

    void Start()
    {
        // Prefer the ARRaycastManager on the same GameObject (common setup), fall back to a scene search.
    raycastManager = GetComponent<ARRaycastManager>();
    if (raycastManager == null)
    {
#if UNITY_2023_1_OR_NEWER
        raycastManager = UnityEngine.Object.FindFirstObjectByType<ARRaycastManager>();
#else
        raycastManager = FindObjectOfType<ARRaycastManager>();
#endif
    }


#if UNITY_2023_1_OR_NEWER
    anchorManager = UnityEngine.Object.FindFirstObjectByType<ARAnchorManager>();
#else
    anchorManager = FindObjectOfType<ARAnchorManager>();
#endif

#if UNITY_2023_1_OR_NEWER
        planeManager = UnityEngine.Object.FindFirstObjectByType<ARPlaneManager>();
#else
        planeManager = FindObjectOfType<ARPlaneManager>();
#endif

        // Try to find an ARPointCloudManager for diagnostics / visualization
#if UNITY_2023_1_OR_NEWER
        pointCloudManager = UnityEngine.Object.FindFirstObjectByType<ARPointCloudManager>();
#else
        pointCloudManager = FindObjectOfType<ARPointCloudManager>();
#endif

#if UNITY_2023_1_OR_NEWER
    trackedImageManager = UnityEngine.Object.FindFirstObjectByType<ARTrackedImageManager>();
#else
    trackedImageManager = FindObjectOfType<ARTrackedImageManager>();
#endif

        // Attach or find a PointCloudVisualizer (optional runtime-created) for quick diagnostics
        if (pointCloudManager != null)
        {
            // Use modern find APIs if available
#if UNITY_2023_1_OR_NEWER
            pointCloudVisualizer = UnityEngine.Object.FindFirstObjectByType<PointCloudVisualizer>();
#else
            pointCloudVisualizer = FindObjectOfType<PointCloudVisualizer>();
#endif
            if (pointCloudVisualizer == null)
            {
                var go = new GameObject("PointCloudVisualizer");
                pointCloudVisualizer = go.AddComponent<PointCloudVisualizer>();
                pointCloudVisualizer.pointCloudManager = pointCloudManager;
                pointCloudVisualizer.maxPoints = 200;
            }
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
        if (placementMode != PlacementMode.TapPlacement)
            return;
        if (Input.touchCount == 0)
            return;

        Touch touch = Input.GetTouch(0);

        // Place on tap began. You can expand to support moving while dragging by checking TouchPhase.Moved.
        if (touch.phase == TouchPhase.Began)
        {
            // Ignore touches over UI
            if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(touch.fingerId))
            {
                if (showDebugLogs) Debug.Log("Touch over UI, ignoring");
                if (debugText != null) debugText.text = "Touch over UI";
                return;
            }

            // We will prefer Plane and FeaturePoint raycasts for placement

            if (showDebugLogs) Debug.Log($"Touch began at {touch.position}, ARSession.state={ARSession.state}");
            if (debugText != null)
            {
                int totalPoints = GetTotalPointCount();
                debugText.text = $"Touch: {touch.position}\nARState: {ARSession.state}\nPoints: {totalPoints}";
            }

            // Only attempt AR raycasts if session is tracking and we have enough feature points
            int availablePoints = GetTotalPointCount();
            bool sessionGood = ARSession.state == UnityEngine.XR.ARFoundation.ARSessionState.SessionTracking;

            if (!sessionGood || availablePoints < 20)
            {
                if (showDebugLogs) Debug.Log($"Skipping AR raycast: ARState={ARSession.state}, points={availablePoints}");
                if (debugText != null) debugText.text += $"\nSkipping AR raycast (tracking:{ARSession.state}, pts:{availablePoints})";
            }

            // Prefer plane/feature point raycasts; try plane-attached anchor when possible
            bool didPlace = false;
            if (raycastManager != null && sessionGood && availablePoints >= 20)
            {
                // Narrower filter: planes and feature points (user supplied code suggested this)
                TrackableType planeFeatureFilter = TrackableType.Planes | TrackableType.FeaturePoint;
                if (raycastManager.Raycast(touch.position, hits, planeFeatureFilter))
                {
                    Pose hitPose = hits[0].pose;
                    if (showDebugLogs) Debug.Log($"Raycast hits: {hits.Count}, pose: {hitPose.position}");
                    if (debugText != null) debugText.text = $"Hits: {hits.Count}\nPose: {hitPose.position}";

                    // Try to attach anchor to ARPlane if the hit references one
                    ARAnchor createdAnchor = null;
                    try
                    {
                        // If the hit has a trackableId for a plane, attempt to find the plane and attach an anchor
                        var hitTrackableId = hits[0].trackableId;
                        if (planeManager != null)
                        {
                            var plane = planeManager.GetPlane(hitTrackableId);
                            if (plane != null && anchorManager != null)
                            {
                                // Try AttachAnchor(ARPlane, Pose) if available
                                var attachMethod = anchorManager.GetType().GetMethod("AttachAnchor", new[] { plane.GetType(), typeof(Pose) });
                                if (attachMethod != null)
                                {
                                    var result = attachMethod.Invoke(anchorManager, new object[] { plane, hitPose });
                                    createdAnchor = result as ARAnchor;
                                }
                                else
                                {
                                    // Some ARFoundation versions have AttachAnchor(ARTrackable, Pose) or AttachAnchor(ARPlane, Pose) overloads
                                    try
                                    {
                                        createdAnchor = anchorManager.AttachAnchor(plane, hitPose);
                                    }
                                    catch
                                    {
                                        // ignore and fallback
                                    }
                                }
                            }
                        }
                    }
                    catch
                    {
                        // fallback to generic anchor creation below
                    }

                    // If attach to plane failed, try generic AddAnchor or fallback anchor creation
                    if (createdAnchor == null)
                    {
                        if (anchorManager != null)
                        {
                            var addAnchorMethod = anchorManager.GetType().GetMethod("AddAnchor", new[] { typeof(Pose) });
                            if (addAnchorMethod != null)
                            {
                                var result = addAnchorMethod.Invoke(anchorManager, new object[] { hitPose });
                                createdAnchor = result as ARAnchor;
                            }
                        }

                        if (createdAnchor == null)
                        {
                            var anchorGO = new GameObject("TattooAnchor");
                            anchorGO.transform.position = hitPose.position;
                            anchorGO.transform.rotation = hitPose.rotation;
                            createdAnchor = anchorGO.AddComponent<ARAnchor>();
                        }
                    }

                    // Remove old anchor
                    if (currentAnchor != null)
                    {
                        Destroy(currentAnchor.gameObject);
                        currentAnchor = null;
                    }

                    currentAnchor = createdAnchor;

                    if (currentAnchor != null)
                    {
                        if (spawnedTattoo == null)
                        {
                            spawnedTattoo = Instantiate(tattooPrefab, currentAnchor.transform);
                            spawnedTattoo.transform.localPosition = Vector3.zero;
                            spawnedTattoo.transform.localRotation = Quaternion.identity;
                        }
                        else
                        {
                            spawnedTattoo.transform.SetParent(currentAnchor.transform, false);
                            spawnedTattoo.transform.localPosition = Vector3.zero;
                            spawnedTattoo.transform.localRotation = Quaternion.identity;
                        }

                        if (showDebugLogs) Debug.Log("Spawned tattoo as child of anchor (plane/feature)");
                        if (debugText != null) debugText.text += "\nSpawned tattoo (anchored)";
                        didPlace = true;
                    }
                    else
                    {
                        if (showDebugLogs) Debug.Log("Failed to create anchor, falling back to direct placement");
                        if (spawnedTattoo == null)
                            spawnedTattoo = Instantiate(tattooPrefab, hitPose.position, hitPose.rotation);
                        else
                            spawnedTattoo.transform.SetPositionAndRotation(hitPose.position, hitPose.rotation);

                        didPlace = true;
                    }

                    if (didPlace)
                        return;
                }
                else
                {
                    if (showDebugLogs) Debug.Log("Raycast returned no hits (Plane/FeaturePoint). Trying fallback later.");
                    if (debugText != null) debugText.text = "No AR hit at touch position";
                }
            }
            // Fallback placement when raycasts are skipped or returned no hits
            if (useFallbackPlaneForTesting && Camera.main != null)
            {
                Vector3 fallbackPos = Camera.main.transform.position + Camera.main.transform.forward * fallbackDistance;
                Quaternion fallbackRot = Quaternion.LookRotation(Camera.main.transform.forward, Vector3.up);

                if (spawnedTattoo == null)
                {
                    spawnedTattoo = Instantiate(tattooPrefab, fallbackPos, fallbackRot);
                    if (showDebugLogs) Debug.Log("Spawned fallback tattoo in front of camera");
                    if (debugText != null) debugText.text += "\nSpawned fallback tattoo";
                }
                else
                {
                    spawnedTattoo.transform.position = fallbackPos;
                    spawnedTattoo.transform.rotation = fallbackRot;
                    if (showDebugLogs) Debug.Log("Moved tattoo to fallback position");
                    if (debugText != null) debugText.text += "\nMoved to fallback";
                }
            }
        }
    }

    private int GetTotalPointCount()
    {
        if (pointCloudManager == null)
            return 0;

        int total = 0;
        try
        {
            foreach (var cloud in pointCloudManager.trackables)
            {
                try
                {
                    var positions = cloud.positions;
                    if (positions != null)
                    {
                        foreach (var p in positions)
                            total++;
                    }
                }
                catch
                {
                    // older/newer ARFoundation variations may throw; ignore
                }
            }
        }
        catch
        {
            // ignore
        }

        return total;
    }

    // ARTrackedImagesChangedEventArgs is obsolete in AR Foundation 6+, suppress the warning to remain compatible
#pragma warning disable 618
    private void OnTrackedImagesChanged(ARTrackedImagesChangedEventArgs args)
    {
#pragma warning restore 618
        if (placementMode != PlacementMode.MarkerTracking)
            return;

        foreach (var added in args.added)
            SpawnOrUpdateOnMarker(added);

        foreach (var updated in args.updated)
            SpawnOrUpdateOnMarker(updated);

        foreach (var removed in args.removed)
        {
            if (spawnedTattoo != null)
                spawnedTattoo.SetActive(false);
        }
    }

    private void SpawnOrUpdateOnMarker(ARTrackedImage trackedImage)
    {
        if (tattooPrefab == null) return;

        if (spawnedTattoo == null)
        {
            spawnedTattoo = Instantiate(tattooPrefab, trackedImage.transform);
        }

        spawnedTattoo.transform.SetParent(trackedImage.transform);
        spawnedTattoo.transform.localPosition = Vector3.zero;
        spawnedTattoo.transform.localRotation = Quaternion.identity;

        // scale tattoo to match marker size
        Vector2 size = trackedImage.size;
        spawnedTattoo.transform.localScale = new Vector3(size.x, size.y, 1f);

        spawnedTattoo.SetActive(trackedImage.trackingState == TrackingState.Tracking);
    }
}
