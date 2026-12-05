using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// Builds a UIDocument at runtime from assets in Resources/UI. No scene wiring required.
    /// </summary>
    public static class UiDocumentFactory
    {
        const string PanelSettingsPath = "UI/GamePanelSettings";

        /// <param name="uxmlResourcePath">Resources-relative path to the UXML, e.g. "UI/Hud"</param>
        /// <param name="parent">Transform to parent the document under (App, which is DontDestroyOnLoad)</param>
        /// <returns>The document's root VisualElement, fully built</returns>
        public static VisualElement Create(string uxmlResourcePath, Transform parent)
        {
            var panelSettings = Resources.Load<PanelSettings>(PanelSettingsPath);
            Debug.Assert(panelSettings != null, $"Missing PanelSettings at Resources/{PanelSettingsPath}");

            var tree = Resources.Load<VisualTreeAsset>(uxmlResourcePath);
            Debug.Assert(tree != null, $"Missing UXML at Resources/{uxmlResourcePath}");

            // Created inactive so the UIDocument builds its tree exactly once, in OnEnable, with both assets assigned
            var go = new GameObject(tree != null ? tree.name : uxmlResourcePath);
            go.SetActive(false);
            go.transform.SetParent(parent, false);

            var document = go.AddComponent<UIDocument>();
            document.panelSettings = panelSettings;
            document.visualTreeAsset = tree;

            go.SetActive(true);
            return document.rootVisualElement;
        }
    }
}
