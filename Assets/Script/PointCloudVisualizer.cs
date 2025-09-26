using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;

[RequireComponent(typeof(ARPointCloudManager))]
public class PointCloudVisualizer : MonoBehaviour
{
    public ARPointCloudManager pointCloudManager;
    public GameObject pointPrefab; // optional small sphere prefab. If null, uses Unity built-in Sphere scaled small.
    public int maxPoints = 500;
    public float pointScale = 0.01f;

    private Queue<GameObject> pool = new Queue<GameObject>();
    private List<GameObject> active = new List<GameObject>();

    private float pollInterval = 0.2f;
    private float pollAccum = 0f;

    void Start()
    {
        if (pointCloudManager == null)
            pointCloudManager = GetComponent<ARPointCloudManager>();
    }

    void Update()
    {
        pollAccum += Time.deltaTime;
        if (pollAccum < pollInterval) return;
        pollAccum = 0f;

        // Refresh visualization
        foreach (var go in active)
            Recycle(go);
        active.Clear();

        int shown = 0;
        if (pointCloudManager == null)
            return;

        foreach (var cloud in pointCloudManager.trackables)
        {
            var positions = cloud.positions;
            if (positions == null)
                continue;

            try
            {
                foreach (var p in positions)
                {
                    if (shown >= maxPoints) break;
                    var m = GetMarker();
                    m.transform.position = cloud.transform.TransformPoint(p);
                    m.transform.localScale = Vector3.one * pointScale;
                    m.SetActive(true);
                    active.Add(m);
                    shown++;
                }
            }
            catch
            {
                // ignore provider incompatibilities
            }

            if (shown >= maxPoints)
                break;
        }
    }

    private GameObject GetMarker()
    {
        if (pool.Count > 0)
            return pool.Dequeue();

        GameObject go;
        if (pointPrefab != null)
            go = Instantiate(pointPrefab, Vector3.zero, Quaternion.identity);
        else
        {
            go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
        }

        go.hideFlags = HideFlags.DontSave;
        go.SetActive(false);
        return go;
    }

    private void Recycle(GameObject go)
    {
        go.SetActive(false);
        pool.Enqueue(go);
    }
}
