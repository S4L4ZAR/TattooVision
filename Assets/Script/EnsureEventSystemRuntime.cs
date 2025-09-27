using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Runtime utility to ensure an EventSystem with an input module exists so UI receives pointer events.
/// If you are using the new Input System's InputSystemUIInputModule, remove or adjust this script accordingly.
/// </summary>
public static class EnsureEventSystemRuntime
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void EnsureEventSystem()
    {
        // If there is no EventSystem at all, create one with a StandaloneInputModule
        if (EventSystem.current == null)
        {
            var go = new GameObject("EventSystem");
            go.AddComponent<EventSystem>();
            go.AddComponent<StandaloneInputModule>();
            Debug.Log("EnsureEventSystemRuntime: Created EventSystem with StandaloneInputModule (was missing). Please remove if you use other input modules.");
            return;
        }

        // If EventSystem exists but has no current input module, try to add a StandaloneInputModule
        if (EventSystem.current != null && EventSystem.current.currentInputModule == null)
        {
            var esGO = EventSystem.current.gameObject;
            if (esGO != null)
            {
                var sim = esGO.GetComponent<StandaloneInputModule>();
                if (sim == null)
                {
                    esGO.AddComponent<StandaloneInputModule>();
                    Debug.Log("EnsureEventSystemRuntime: Added StandaloneInputModule to existing EventSystem (currentInputModule was null).");
                }
                else
                {
                    Debug.Log("EnsureEventSystemRuntime: EventSystem present but currentInputModule was null; StandaloneInputModule already present on GameObject.");
                }
            }
        }
    }
}
