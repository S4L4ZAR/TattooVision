using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Runtime telemetry: logs EventSystem.current and all EventSystems + their
/// input modules for the first few seconds after play, and whenever a change
/// to EventSystem.current or currentInputModule is observed.
/// Attach anywhere (or it'll auto-create itself at startup).
/// </summary>
public class EventSystemTelemetry : MonoBehaviour
{
    [SerializeField] float durationSeconds = 8f;
    [SerializeField] float pollInterval = 0.25f;

    GameObject tracerGo;
    string lastSnapshot = "";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Ensure()
    {
        var g = GameObject.Find("EventSystemTelemetry_Runtime");
        if (g != null) return;
        var go = new GameObject("EventSystemTelemetry_Runtime");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.DontSaveInEditor | HideFlags.HideAndDontSave;
        go.AddComponent<EventSystemTelemetry>();
    }

    IEnumerator Start()
    {
        float t = 0f;
        while (t < durationSeconds)
        {
            CaptureAndLog();
            yield return new WaitForSecondsRealtime(pollInterval);
            t += pollInterval;
        }

        // One final capture at end
        CaptureAndLog(force:true);
        Destroy(gameObject);
    }

    void CaptureAndLog(bool force=false)
    {
        var sb = new StringBuilder();
        var current = EventSystem.current;
        sb.AppendLine($"EventSystemTelemetry: Time={Time.realtimeSinceStartup:F2}s EventSystem.current={(current!=null?current.gameObject.name:"null")}, currentInputModule={(current!=null && current.currentInputModule!=null?current.currentInputModule.GetType().Name:"null")}");

        var systems = Resources.FindObjectsOfTypeAll<EventSystem>();
        sb.AppendLine($"  Found {systems.Length} EventSystem(s) (Resources.FindObjectsOfTypeAll)");
        for (int i=0;i<systems.Length;i++)
        {
            var es = systems[i];
            if (es==null) continue;
            sb.AppendLine($"  [{i}] name={es.gameObject.name}, activeInHierarchy={es.gameObject.activeInHierarchy}, enabled={es.enabled}, currentInputModule={(es.currentInputModule!=null?es.currentInputModule.GetType().Name:"null")}");
            var modules = es.GetComponents<BaseInputModule>();
            for (int m=0;m<modules.Length;m++)
            {
                var mod = modules[m];
                if (mod==null) continue;
                sb.AppendLine($"    - Module[{m}] type={mod.GetType().Name}, enabled={((Behaviour)mod).enabled}");
            }
        }

        var snap = sb.ToString();
        if (force || snap != lastSnapshot)
        {
            Debug.Log(snap.TrimEnd());
            lastSnapshot = snap;
        }
    }
}
