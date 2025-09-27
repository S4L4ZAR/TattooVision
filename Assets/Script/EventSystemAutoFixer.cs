using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Runtime helper that ensures there is a usable EventSystem and input module so
/// UI pointer events are delivered. It is conservative and non-destructive:
/// - If no EventSystem exists it creates one with a StandaloneInputModule or
///   the Input System UI module when available.
/// - If EventSystem(s) exist but none expose a currentInputModule, it will
///   attempt to add/enable a preferred input module on a living EventSystem.
/// - It retries a few frames to cope with packages or other code that
///   initialize input modules slightly later.
///
/// Place in Assets/Script and it will run automatically on play (AfterSceneLoad).
/// </summary>
public class EventSystemAutoFixer : MonoBehaviour
{
    const int MaxRetries = 6;
    const float RetryDelaySeconds = 0.05f;

    // Cached Type for the new Input System UI module if present in the player/editor.
    static readonly System.Type InputSystemUIInputModuleType = FindInputSystemUIInputModuleType();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureInstanceExists()
    {
        // Avoid creating multiple helper objects
        var existing = GameObject.Find("EventSystemAutoFixer_Runtime");
        if (existing != null)
            return;

        var go = new GameObject("EventSystemAutoFixer_Runtime");
        DontDestroyOnLoad(go);
        go.hideFlags = HideFlags.HideAndDontSave;
        go.AddComponent<EventSystemAutoFixer>();
    }

    IEnumerator Start()
    {
        int attempt = 0;
        while (attempt < MaxRetries)
        {
            if (TryEnsureEventSystem())
            {
                Debug.Log("EventSystemAutoFixer: EventSystem is healthy.");
                Destroy(gameObject);
                yield break;
            }

            attempt++;
            yield return new WaitForSecondsRealtime(RetryDelaySeconds);
        }

        // Final attempt: if still not healthy, create a fresh EventSystem
        CreateCleanEventSystem("EventSystem_Clean");
        Debug.LogWarning("EventSystemAutoFixer: Created fallback EventSystem_Clean after retries.");
        Destroy(gameObject);
    }

    bool TryEnsureEventSystem()
    {
        var systems = Resources.FindObjectsOfTypeAll<EventSystem>();

        if (systems == null || systems.Length == 0)
        {
            Debug.Log("EventSystemAutoFixer: No EventSystem found — creating one.");
            CreateCleanEventSystem("EventSystem_Auto");
            return true;
        }

        // Prefer an EventSystem that already has a valid currentInputModule
        foreach (var es in systems)
        {
            if (es == null) continue;
            // often currentInputModule is populated after the module's Awake/OnEnable,
            // so we treat a non-null value as healthy.
            if (es.currentInputModule != null)
            {
                EventSystem.current = es;
                Debug.Log($"EventSystemAutoFixer: Using existing EventSystem '{es.gameObject.name}' with input module {es.currentInputModule.GetType().Name}.");
                return true;
            }
        }

        // No EventSystem has a currentInputModule yet. Try to add/enable a preferred input module
        // on the first active EventSystem we can find.
        EventSystem target = null;
        foreach (var es in systems)
        {
            if (es == null) continue;
            if (es.gameObject.activeInHierarchy)
            {
                target = es;
                break;
            }
        }

        if (target == null)
            target = systems[0];

        if (target != null)
        {
            // Prefer the new Input System UI module when available; otherwise add/enable StandaloneInputModule.
            if (InputSystemUIInputModuleType != null)
            {
                var existing = target.GetComponent(InputSystemUIInputModuleType);
                if (existing == null)
                {
                    target.gameObject.AddComponent(InputSystemUIInputModuleType);
                    Debug.Log($"EventSystemAutoFixer: Added {InputSystemUIInputModuleType.Name} to existing EventSystem '{target.gameObject.name}'.");
                }
                else
                {
                    var comp = existing as Behaviour;
                    if (comp != null && !comp.enabled) comp.enabled = true;
                    Debug.Log($"EventSystemAutoFixer: Enabled existing {InputSystemUIInputModuleType.Name} on '{target.gameObject.name}'.");
                }
            }
            else
            {
                // If there's already a StandaloneInputModule, enable it. Otherwise add one.
                var sim = target.GetComponent<StandaloneInputModule>();
                if (sim == null)
                {
                    sim = target.gameObject.AddComponent<StandaloneInputModule>();
                    Debug.Log("EventSystemAutoFixer: Added StandaloneInputModule to existing EventSystem '" + target.gameObject.name + "'.");
                }
                else if (!sim.enabled)
                {
                    sim.enabled = true;
                    Debug.Log("EventSystemAutoFixer: Enabled existing StandaloneInputModule on '" + target.gameObject.name + "'.");
                }
            }

            // Assign EventSystem.current to make sure Unity's static reference is set.
            EventSystem.current = target;

            // If currentInputModule is still null, allow a retry (module may initialize next frame)
            if (target.currentInputModule == null)
            {
                Debug.Log("EventSystemAutoFixer: Added/enabled input module but target.currentInputModule is still null; will retry shortly.");
                return false;
            }

            Debug.Log($"EventSystemAutoFixer: Repaired EventSystem '{target.gameObject.name}', currentInputModule={target.currentInputModule.GetType().Name}.");
            return true;
        }

        return false;
    }

    void CreateCleanEventSystem(string name)
    {
        var go = new GameObject(name);
        var es = go.AddComponent<EventSystem>();
        if (InputSystemUIInputModuleType != null)
        {
            go.AddComponent(InputSystemUIInputModuleType);
            Debug.Log($"EventSystemAutoFixer: Created clean EventSystem '{name}' with {InputSystemUIInputModuleType.Name}.");
        }
        else
        {
            go.AddComponent<StandaloneInputModule>();
            Debug.Log($"EventSystemAutoFixer: Created clean EventSystem '{name}' with StandaloneInputModule.");
        }
        EventSystem.current = es;
        // keep it available across scene loads while we fix things at startup
        DontDestroyOnLoad(go);

        // Disable input modules on other EventSystems (conservative, non-destructive)
        // so the newly created EventSystem remains the active receiver for pointer events.
        try
        {
            var others = Resources.FindObjectsOfTypeAll<EventSystem>();
            foreach (var other in others)
            {
                if (other == null || other == es) continue;

                // Disable StandaloneInputModule if present
                var sim = other.GetComponent<StandaloneInputModule>();
                if (sim != null && sim.enabled)
                {
                    sim.enabled = false;
                    Debug.Log($"EventSystemAutoFixer: Disabled StandaloneInputModule on '{other.gameObject.name}'.");
                }

                // Disable InputSystemUIInputModule if present
                if (InputSystemUIInputModuleType != null)
                {
                    var comp = other.GetComponent(InputSystemUIInputModuleType) as Behaviour;
                    if (comp != null && comp.enabled)
                    {
                        comp.enabled = false;
                        Debug.Log($"EventSystemAutoFixer: Disabled {InputSystemUIInputModuleType.Name} on '{other.gameObject.name}'.");
                    }
                }
            }
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("EventSystemAutoFixer: Exception while disabling other input modules: " + ex.Message);
        }
    }

    static System.Type FindInputSystemUIInputModuleType()
    {
        // Search loaded assemblies for a type named InputSystemUIInputModule (new Input System package)
        var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
        foreach (var a in assemblies)
        {
            System.Type t = null;
            try { t = a.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule", false); } catch { }
            if (t != null) return t;

            // fallback: type name only
            try { t = a.GetType("InputSystemUIInputModule", false); } catch { }
            if (t != null) return t;
        }

        return null;
    }
}
