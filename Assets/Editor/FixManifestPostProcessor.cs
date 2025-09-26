using UnityEditor.Android;
using System.IO;
using UnityEngine;

// Runs after Unity generates the Gradle Android project so we can fix the
// AndroidManifest.xml before Unity attempts to locate a launchable activity.
public class FixManifestPostProcessor : IPostGenerateGradleAndroidProject
{
    // Ensure this runs late so other post-processors (if any) can run first.
    public int callbackOrder => 999;

    public void OnPostGenerateGradleAndroidProject(string path)
    {
        // Scan all AndroidManifest.xml files under the generated Gradle project and apply fixes.
        string[] manifests = Directory.GetFiles(path, "AndroidManifest.xml", SearchOption.AllDirectories);

        if (manifests.Length == 0)
        {
            Debug.LogWarning($"[FixManifest] No AndroidManifest.xml files found under: {path}");
            return;
        }

        // Determine presence of Unity player java classes anywhere in the generated project
        bool hasPlayerClass = Directory.GetFiles(path, "UnityPlayerActivity.java", SearchOption.AllDirectories).Length > 0;
        bool hasGameClass = Directory.GetFiles(path, "UnityPlayerGameActivity.java", SearchOption.AllDirectories).Length > 0;

        const string unityPlayer = "com.unity3d.player.UnityPlayerActivity";
        const string unityGame = "com.unity3d.player.UnityPlayerGameActivity";

        foreach (var manifestPath in manifests)
        {
            try
            {
                string content = File.ReadAllText(manifestPath);
                string originalContent = content;

                // Replace android:enabled="false" with android:enabled="true"
                if (content.Contains("android:enabled=\"false\""))
                {
                    content = content.Replace("android:enabled=\"false\"", "android:enabled=\"true\"");
                }

                // If the manifest references the classic UnityPlayerActivity but that class
                // is not present in the generated project, and the GameActivity variant is present,
                // switch the manifest to reference the GameActivity-based class.
                if (content.Contains(unityPlayer) && !hasPlayerClass && hasGameClass)
                {
                    content = content.Replace(unityPlayer, unityGame);
                    Debug.Log($"[FixManifest] Replaced {unityPlayer} with {unityGame} in: {manifestPath}");
                }

                if (content != originalContent)
                {
                    File.WriteAllText(manifestPath, content);
                    Debug.Log($"[FixManifest] Updated manifest: {manifestPath}");
                }
                else
                {
                    Debug.Log($"[FixManifest] No changes needed in: {manifestPath}");
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning($"[FixManifest] Failed to process manifest {manifestPath}: {ex.Message}");
            }
        }
    }
}
