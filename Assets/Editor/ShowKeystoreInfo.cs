using UnityEditor;
using UnityEngine;

// Small Editor utility: Tools -> Show Keystore Info
// Logs current Android keystore settings from PlayerSettings to the Console.
public static class ShowKeystoreInfo
{
    [MenuItem("Tools/Show Keystore Info")]
    public static void Show()
    {
        try
        {
            Debug.Log("--- Android Keystore Info ---");
            Debug.Log($"useCustomKeystore: {PlayerSettings.Android.useCustomKeystore}");
            Debug.Log($"keystoreName (path): {PlayerSettings.Android.keystoreName}");
            Debug.Log($"keyaliasName: {PlayerSettings.Android.keyaliasName}");
            Debug.Log($"keystorePass set?: {!string.IsNullOrEmpty(PlayerSettings.Android.keystorePass)}");
            Debug.Log($"keyaliasPass set?: {!string.IsNullOrEmpty(PlayerSettings.Android.keyaliasPass)}");
            Debug.Log("------------------------------");
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Error reading PlayerSettings Android keystore info: {ex}");
        }
    }
}
