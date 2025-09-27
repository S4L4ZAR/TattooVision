using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// EventSystemInspector logs all EventSystem instances and their input modules at Start.
/// It also lets you press 'E' in Play to create a new clean EventSystem+StandaloneInputModule for testing.
/// Use this to diagnose why EventSystem.current.currentInputModule might be null.
/// </summary>
public class EventSystemInspector : MonoBehaviour
{
    [Tooltip("If true, pressing E in Play will create a clean EventSystem GameObject with StandaloneInputModule.")]
    public bool enableCreateHotkey = true;

    void Start()
    {
        LogAllEventSystems();
        if (EventSystem.current != null)
        {
            Debug.Log($"EventSystemInspector: EventSystem.current.name={EventSystem.current.gameObject.name}, currentInputModule={(EventSystem.current.currentInputModule!=null?EventSystem.current.currentInputModule.GetType().Name:"null")}");
        }
        else
        {
            Debug.Log("EventSystemInspector: EventSystem.current is null");
        }
    }

    void Update()
    {
        if (enableCreateHotkey && Input.GetKeyDown(KeyCode.E))
        {
            CreateCleanEventSystem();
        }
    }

    void LogAllEventSystems()
    {
        var list = Resources.FindObjectsOfTypeAll<EventSystem>();
        Debug.Log($"EventSystemInspector: Found {list.Length} EventSystem(s) in the build/editor (Resources.FindObjectsOfTypeAll)");
        for (int i = 0; i < list.Length; i++)
        {
            var es = list[i];
            if (es == null) continue;
            var go = es.gameObject;
            Debug.Log($"  [{i}] name={go.name}, activeInHierarchy={go.activeInHierarchy}, enabled={(es is Behaviour b? b.enabled.ToString(): "n/a")}, currentInputModule={(es.currentInputModule!=null?es.currentInputModule.GetType().Name:"null")}");

            var comps = go.GetComponents<Component>();
            foreach (var c in comps)
            {
                if (c == null) continue;
                var type = c.GetType().Name;
                bool isInputModule = c is BaseInputModule;
                var enabledStr = (c is Behaviour cb) ? cb.enabled.ToString() : "n/a";
                Debug.Log($"    - {type} enabled={enabledStr} isInputModule={isInputModule}");
            }
        }
    }

    void CreateCleanEventSystem()
    {
        var go = new GameObject("EventSystem_Clean");
        var es = go.AddComponent<EventSystem>();
        var sim = go.AddComponent<StandaloneInputModule>();
        Debug.Log("EventSystemInspector: Created EventSystem_Clean with StandaloneInputModule. If this fixes UI, remove the old EventSystem or disable it to keep a single one.");
    }
}
