#if UNITY_EDITOR
using UnityEditor;

namespace DinoParkour.EditorTools
{
    /// <summary>
    /// One-time project settings for the game:
    ///  - allow http:// so the game can talk to the local Node.js server (http://localhost:3000)
    ///  - phones: auto-rotate between portrait and landscape
    /// </summary>
    [InitializeOnLoad]
    static class DinoProjectSetup
    {
        static DinoProjectSetup()
        {
            if (PlayerSettings.insecureHttpOption != InsecureHttpOption.AlwaysAllowed)
                PlayerSettings.insecureHttpOption = InsecureHttpOption.AlwaysAllowed;

            if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.AutoRotation)
            {
                PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
                PlayerSettings.allowedAutorotateToPortrait = true;
                PlayerSettings.allowedAutorotateToPortraitUpsideDown = true;
                PlayerSettings.allowedAutorotateToLandscapeLeft = true;
                PlayerSettings.allowedAutorotateToLandscapeRight = true;
            }
        }
    }
}
#endif
