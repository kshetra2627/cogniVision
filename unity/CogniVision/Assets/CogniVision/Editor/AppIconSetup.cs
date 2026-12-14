using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace CogniVision.Editor
{
    /// <summary>SPEC.md section 22 Step 20: "app icon." One-off setup tool, run once via
    /// `-batchmode -quit -executeMethod CogniVision.Editor.AppIconSetup.SetAppIcon` --
    /// writes PlayerSettings' icon list into ProjectSettings.asset through Unity's own API
    /// rather than hand-editing that YAML file directly. The icon itself
    /// (Assets/CogniVision/Textures/AppIcon/app_icon_1024.png) is procedurally generated
    /// (a Python/Pillow script, not committed, matching design_tokens.json's exact
    /// bg-deep-space/accent-blue colors and the app's own fixation-target motif) --
    /// project-authored, not sourced externally, so it needs no asset_licenses.md entry
    /// beyond noting it here.</summary>
    public static class AppIconSetup
    {
        private const string IconPath = "Assets/CogniVision/Textures/AppIcon/app_icon_1024.png";

        [MenuItem("CogniVision/Set App Icon")]
        public static void SetAppIcon()
        {
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon == null)
            {
                Debug.LogError($"AppIconSetup: no texture found at {IconPath}"); // allow-literal: Editor-only tooling diagnostic, never ships (Editor folder excluded from check_hardcoding.py's Debug.Log* rule)
                return;
            }

            // Standalone expects one icon per required size bucket (Windows .ico's multiple
            // resolutions) -- the same 1024px source works for every slot; Unity downsamples
            // each on build. GetIconSizes reports exactly how many slots this Unity version
            // expects, rather than a guessed/hardcoded count.
            var target = NamedBuildTarget.Standalone;
            int[] sizes = PlayerSettings.GetIconSizes(target, IconKind.Any);
            var icons = new Texture2D[sizes.Length];
            for (int i = 0; i < icons.Length; i++) icons[i] = icon;

            PlayerSettings.SetIcons(target, icons, IconKind.Any);
            AssetDatabase.SaveAssets();
            Debug.Log($"AppIconSetup: app icon set for Standalone ({icons.Length} slot(s))."); // allow-literal: Editor-only tooling diagnostic, never ships
        }
    }
}
