using UnityEditor;
using UnityEngine;

namespace CogniVision.Editor
{
    /// <summary>HUMAN_CHECKS bug fix, 2026-12-17: the real built app launched exclusive/
    /// borderless full screen with no visible way to minimize or exit. SPEC never specifies
    /// a window mode for clinician screens (PROVISIONAL, see DECISIONS.md) -- the safest
    /// choice is an ordinary resizable window with normal OS title-bar chrome (minimize/
    /// restore/close always available), same as any other Windows desktop app a clinician
    /// already knows how to use. One-off setup tool, run once via `-batchmode -quit
    /// -executeMethod CogniVision.Editor.WindowModeSetup.SetWindowedMode` -- writes
    /// PlayerSettings through Unity's own API rather than hand-editing ProjectSettings.asset's
    /// YAML directly (same reasoning as AppIconSetup.cs).</summary>
    public static class WindowModeSetup
    {
        [MenuItem("CogniVision/Set Windowed Mode")]
        public static void SetWindowedMode()
        {
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            AssetDatabase.SaveAssets();
            Debug.Log("WindowModeSetup: fullScreenMode=Windowed, resizableWindow=true."); // allow-literal: Editor-only tooling diagnostic, never ships
        }
    }
}
