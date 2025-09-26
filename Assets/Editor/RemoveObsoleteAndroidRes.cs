using System.IO;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public class RemoveObsoleteAndroidRes
{
    const string resPath = "Assets/Plugins/Android/res";

    static RemoveObsoleteAndroidRes()
    {
        // Attempt removal automatically when the Editor loads, but skip in batch mode
        // so automated CI builds are not impacted. The menu is still available.
        if (!Application.isBatchMode)
        {
            RemoveResFolder();
        }
    }

    [MenuItem("Tools/Repair/Remove Obsolete Android res folder")]
    public static void RemoveResFolder()
    {
        if (AssetDatabase.IsValidFolder(resPath))
        {
            bool deleted = AssetDatabase.DeleteAsset(resPath);
            if (!deleted)
            {
                // Fallback: try File IO
                try
                {
                    var full = Path.GetFullPath(resPath);
                    if (Directory.Exists(full)) Directory.Delete(full, true);
                    var meta = full + ".meta";
                    if (File.Exists(meta)) File.Delete(meta);
                    AssetDatabase.Refresh();
                    Debug.Log("Removed obsolete folder: " + resPath);
                }
                catch (System.Exception e)
                {
                    Debug.LogError("Failed to remove " + resPath + ": " + e.Message);
                }
            }
            else
            {
                AssetDatabase.Refresh();
                Debug.Log("Removed obsolete folder via AssetDatabase: " + resPath);
            }
        }
        else
        {
            Debug.Log("No obsolete res folder found at " + resPath);
        }
    }
}
