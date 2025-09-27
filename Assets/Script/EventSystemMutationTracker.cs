using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Runtime helper that watches for changes to EventSystem.current and
/// EventSystem.current.currentInputModule. When a change is detected it
/// logs the previous and new values along with a stack trace to help locate
/// code that mutates EventSystem state.
///
/// Non-destructive: only observes and logs. Runs automatically on AfterSceneLoad.
/// </summary>
public class EventSystemMutationTracker : MonoBehaviour
{
    const float PollInterval = 0.15f;
    const float WatchDurationSeconds = 30f; // monitor first 30s of runtime

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureExists()
    {
        if (GameObject.Find("EventSystemMutationTracker_Runtime") != null) return;
        var go = new GameObject("EventSystemMutationTracker_Runtime");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<EventSystemMutationTracker>();
    }

    EventSystem lastEventSystem;
    string lastInputModuleName;

    IEnumerator Start()
    {
        float start = Time.realtimeSinceStartup;
        CaptureInitialState();

        while (Time.realtimeSinceStartup - start < WatchDurationSeconds)
        {
            CaptureAndDetect();
            yield return new WaitForSecondsRealtime(PollInterval);
        }

        Debug.Log("EventSystemMutationTracker: finished monitoring period.");
        Destroy(gameObject);
    }

    void CaptureInitialState()
    {
        lastEventSystem = EventSystem.current;
        lastInputModuleName = lastEventSystem != null && lastEventSystem.currentInputModule != null
            ? lastEventSystem.currentInputModule.GetType().Name
            : "<null>";

        Debug.Log($"EventSystemMutationTracker: initial EventSystem.current={(lastEventSystem!=null?lastEventSystem.name:"<null>")}, currentInputModule={lastInputModuleName}");
    }

    void CaptureAndDetect()
    {
        var es = EventSystem.current;
        string moduleName = "<null>";
        if (es != null && es.currentInputModule != null) moduleName = es.currentInputModule.GetType().Name;

        if (!ReferenceEquals(es, lastEventSystem))
        {
            LogChange("EventSystem.current", lastEventSystem, es, moduleName);
            lastEventSystem = es;
            lastInputModuleName = moduleName;
            return;
        }

        if (moduleName != lastInputModuleName)
        {
            LogChange("EventSystem.current.currentInputModule", lastInputModuleName, moduleName, moduleName);
            lastInputModuleName = moduleName;
        }
    }

    void LogChange(string what, object previous, object current, string currentModuleName)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"EventSystemMutationTracker: Detected change to {what} at t={Time.realtimeSinceStartup:F2}s");
        sb.AppendLine($"  previous={(previous==null?"<null>":GetObjectSnapshot(previous))}");
        sb.AppendLine($"  current={(current==null?"<null>":GetObjectSnapshot(current))}");

        // also list all EventSystems and their modules for context
        var systems = Resources.FindObjectsOfTypeAll<EventSystem>();
        sb.AppendLine($"  Found {systems.Length} EventSystem(s):");
        for (int i = 0; i < systems.Length; i++)
        {
            var s = systems[i];
            if (s == null) continue;
            sb.AppendLine($"   [{i}] name={s.gameObject.name}, activeInHierarchy={s.gameObject.activeInHierarchy}, currentInputModule={(s.currentInputModule!=null?s.currentInputModule.GetType().Name:"<null>")}");
            var comps = s.gameObject.GetComponents<Behaviour>();
            foreach (var c in comps)
            {
                if (c == null) continue;
                sb.AppendLine($"      - comp={c.GetType().Name}, enabled={c.enabled}");
            }
        }

        // include a stack trace to help find who is running at this moment
        try
        {
            var st = new System.Diagnostics.StackTrace(true);
            sb.AppendLine("  StackTrace (current):");
            sb.AppendLine(st.ToString());
        }
        catch (System.Exception ex)
        {
            sb.AppendLine("  (Could not capture stacktrace: " + ex.Message + ")");
        }

        Debug.LogWarning(sb.ToString());
    }

    string GetObjectSnapshot(object o)
    {
        if (o == null) return "<null>";
        if (o is EventSystem es)
        {
            return $"EventSystem(name={es.gameObject.name}, currentInputModule={(es.currentInputModule!=null?es.currentInputModule.GetType().Name:"<null>")})";
        }

        if (o is string s) return s;
        return o.ToString();
    }
}
