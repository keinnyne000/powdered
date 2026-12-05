using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Editor
{
    /// <summary>
    /// One-time creation of the PanelSettings asset loaded at runtime by UiDocumentFactory.
    /// </summary>
    public static class UiSetupMenu
    {
        const string Folder = "Assets/Resources/UI";
        const string PanelSettingsPath = Folder + "/GamePanelSettings.asset";
        const string ThemePath = Folder + "/GameTheme.tss";

        [MenuItem("Tools/Powdered/Create Panel Settings")]
        static void CreatePanelSettings()
        {
            if (AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath) != null)
            {
                Debug.LogWarning($"{PanelSettingsPath} already exists; edit it in the inspector.");
                Selection.activeObject = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
                return;
            }

            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            Debug.Assert(theme != null, $"Missing theme at {ThemePath}");

            var settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.themeStyleSheet = theme;
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            settings.match = 0.5f;

            AssetDatabase.CreateAsset(settings, PanelSettingsPath);
            AssetDatabase.SaveAssets();
            Selection.activeObject = settings;
            Debug.Log($"Created {PanelSettingsPath}");
        }
    }
}
