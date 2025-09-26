using UnityEditor;
using UnityEngine;

// Utility to configure Android keystore from environment variables in batch mode.
// Usage (PowerShell):
// $env:ANDROID_KEYSTORE_PATH = "D:\\Programming\\Projects\\Commission\\TattooVisionApp2-main\\tools\\keystore\\release-keystore.jks";
// $env:ANDROID_KEYSTORE_PASSWORD = "MyStorePass123";
// $env:ANDROID_KEY_ALIAS = "release_key";
// $env:ANDROID_KEY_PASSWORD = "MyKeyPass123";
// & "<UnityExe>" -batchmode -nographics -projectPath "<project>" -executeMethod ConfigureAndroidKeystore.ConfigureKeystoreFromEnv -quit -logFile setkeystore.log

public static class ConfigureAndroidKeystore
{
    public static void ConfigureKeystoreFromEnv()
    {
        try
        {
            string keystorePath = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PATH");
            string storePass = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASSWORD");
            string alias = System.Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS");
            string keyPass = System.Environment.GetEnvironmentVariable("ANDROID_KEY_PASSWORD");

            if (string.IsNullOrEmpty(keystorePath))
            {
                Debug.LogError("ANDROID_KEYSTORE_PATH env var is not set. Aborting keystore configuration.");
                EditorApplication.Exit(2);
                return;
            }

            if (!System.IO.Path.IsPathRooted(keystorePath))
            {
                // make absolute relative to project root
                string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath);
                keystorePath = System.IO.Path.GetFullPath(System.IO.Path.Combine(projectRoot, keystorePath));
            }

            if (!System.IO.File.Exists(keystorePath))
            {
                Debug.LogError($"Keystore file not found at: {keystorePath}");
                EditorApplication.Exit(3);
                return;
            }

            if (string.IsNullOrEmpty(storePass) || string.IsNullOrEmpty(alias) || string.IsNullOrEmpty(keyPass))
            {
                Debug.LogError("One or more required env vars are missing: ANDROID_KEYSTORE_PASSWORD, ANDROID_KEY_ALIAS, ANDROID_KEY_PASSWORD");
                EditorApplication.Exit(4);
                return;
            }

            Debug.Log($"Configuring Android keystore: {keystorePath}");

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystorePath;
            PlayerSettings.Android.keystorePass = storePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = keyPass;

            // Save asset changes
            AssetDatabase.SaveAssets();

            Debug.Log("Keystore configuration applied to PlayerSettings.Android.");
            EditorApplication.Exit(0);
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Exception while configuring keystore: {ex}");
            EditorApplication.Exit(99);
        }
    }

    // Apply keystore from environment variables but do not exit the editor.
    // Returns true if keystore was applied, false otherwise.
    public static bool ApplyKeystoreFromEnv()
    {
        try
        {
            string keystorePath = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PATH");
            string storePass = System.Environment.GetEnvironmentVariable("ANDROID_KEYSTORE_PASSWORD");
            string alias = System.Environment.GetEnvironmentVariable("ANDROID_KEY_ALIAS");
            string keyPass = System.Environment.GetEnvironmentVariable("ANDROID_KEY_PASSWORD");

            if (string.IsNullOrEmpty(keystorePath) || string.IsNullOrEmpty(storePass) || string.IsNullOrEmpty(alias) || string.IsNullOrEmpty(keyPass))
            {
                Debug.Log("No keystore environment variables found (ANDROID_KEYSTORE_PATH / ANDROID_KEYSTORE_PASSWORD / ANDROID_KEY_ALIAS / ANDROID_KEY_PASSWORD). Skipping automatic keystore configuration.");
                return false;
            }

            if (!System.IO.Path.IsPathRooted(keystorePath))
            {
                string projectRoot = System.IO.Path.GetDirectoryName(Application.dataPath);
                keystorePath = System.IO.Path.GetFullPath(System.IO.Path.Combine(projectRoot, keystorePath));
            }

            if (!System.IO.File.Exists(keystorePath))
            {
                Debug.LogError($"Keystore file not found at: {keystorePath}");
                return false;
            }

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystorePath;
            PlayerSettings.Android.keystorePass = storePass;
            PlayerSettings.Android.keyaliasName = alias;
            PlayerSettings.Android.keyaliasPass = keyPass;

            AssetDatabase.SaveAssets();
            Debug.Log("Keystore configuration applied to PlayerSettings.Android (from env vars)");
            return true;
        }
        catch (System.Exception ex)
        {
            Debug.LogError($"Exception while applying keystore from env: {ex}");
            return false;
        }
    }
}
