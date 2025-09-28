using UnityEngine;

// Simple helper to pick an image from the device gallery and apply it to spawned tattoos.
// Place this on a UI Button and assign the TattooPlacement reference in the inspector.
public class UploadTattooButton : MonoBehaviour
{
    public TattooPlacement placement;

    // Call from a UI Button OnClick
    public void OnPickImage()
    {
        // ensure we have a placement reference
        if (placement == null)
        {
            placement = UnityEngine.Object.FindAnyObjectByType<TattooPlacement>();
            if (placement == null)
            {
                Debug.LogWarning("UploadTattooButton: No TattooPlacement found in scene. Assign one in the inspector.");
                return;
            }
        }

        // Try to find a NativeGallery type via reflection so this script compiles even when the plugin
        // isn't present. If found, invoke GetImageFromGallery and LoadImageAtPath using reflection.
        System.Type ngType = null;
        foreach (var asm in System.AppDomain.CurrentDomain.GetAssemblies())
        {
            ngType = asm.GetType("NativeGallery");
            if (ngType != null) break;
        }

        if (ngType == null)
        {
            Debug.LogWarning("UploadTattooButton: NativeGallery not found. Please add the NativeGallery plugin (or the 'NativeGallery' class) to enable gallery picking.");
            return;
        }

        // find methods
        var getImageMethod = ngType.GetMethod("GetImageFromGallery");
        var loadImageMethod = ngType.GetMethod("LoadImageAtPath", new[] { typeof(string), typeof(int) })
                              ?? ngType.GetMethod("LoadImageAtPath", new[] { typeof(string) });

        if (getImageMethod == null)
        {
            Debug.LogWarning("UploadTattooButton: NativeGallery.GetImageFromGallery method not found on type.");
            return;
        }

        // build callback action<string>
        System.Action<string> callback = (path) =>
        {
            if (string.IsNullOrEmpty(path))
            {
                Debug.Log("UploadTattooButton: No image selected (user cancelled).");
                return;
            }

            Texture2D tex = null;
            try
            {
                if (loadImageMethod != null)
                {
                    object[] args = loadImageMethod.GetParameters().Length == 2 ? new object[] { path, 2048 } : new object[] { path };
                    var texObj = loadImageMethod.Invoke(null, args);
                    tex = texObj as Texture2D;
                }
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("UploadTattooButton: Exception while loading image via NativeGallery: " + ex);
            }

            if (tex != null)
            {
                placement.ChangeSpawnedTattooTexture(tex);
            }
            else
            {
                Debug.LogWarning("UploadTattooButton: Failed to load image at path: " + path);
            }
        };

        // invoke method. Expecting signature like: Permission GetImageFromGallery(Action<string> callback, string title, string mime)
        try
        {
            object[] invokeArgs = new object[] { callback, "Select Tattoo Image", "image/*" };
            var ret = getImageMethod.Invoke(null, invokeArgs);
            if (ret != null) Debug.Log("UploadTattooButton: NativeGallery.GetImageFromGallery returned: " + ret.ToString());
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("UploadTattooButton: Failed to invoke NativeGallery.GetImageFromGallery: " + ex);
        }
    }
}
