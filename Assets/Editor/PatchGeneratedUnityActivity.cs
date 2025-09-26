using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class PatchGeneratedUnityActivity
{
    private const string SearchPattern = "UnityPlayerGameActivity.java";

    [MenuItem("Tools/Android/Patch Generated UnityPlayerGameActivity")]
    public static void PatchFiles()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;

        // Search common generated gradle locations for UnityPlayerGameActivity.java
        var files = Directory.GetFiles(projectRoot, SearchPattern, SearchOption.AllDirectories)
            .Where(p => p.Replace("\\","/").Contains("/Gradle/" ) || p.Replace("\\","/").Contains("/unityLibrary/"))
            .ToArray();

        if (files.Length == 0)
        {
            UnityEngine.Debug.Log("PatchGeneratedUnityActivity: No generated UnityPlayerGameActivity.java files found.");
            return;
        }

        int patched = 0;
        foreach (var file in files)
        {
            string text = File.ReadAllText(file);
            string before = "@Override protected InputEnabledSurfaceView createSurfaceView()";
            if (text.Contains(before))
            {
                string after = "// Patched by PatchGeneratedUnityActivity: avoid @Override for compatibility\n    protected InputEnabledSurfaceView createSurfaceView()";
                text = text.Replace(before, after);
                File.WriteAllText(file, text);
                UnityEngine.Debug.Log($"Patched: {file}");
                patched++;
            }
        }

        UnityEngine.Debug.Log($"PatchGeneratedUnityActivity: Completed. Files patched: {patched}");
    }
}
