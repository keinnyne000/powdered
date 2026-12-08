using System.Collections.Generic;
using Game.Core.Vfx;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Inspector for VfxDefinition: the default fields, plus the spawn area in the Scene view while selected.
    /// A definition has no position of its own: where a CrowdDefinition uses it, it is drawn at that crowd's Centre
    /// as requested; otherwise a preview is drawn at the Scene view pivot, forward = up.
    /// Referencing crowds are found when selected; reselect after re-assigning them.
    /// </summary>
    [CustomEditor(typeof(VfxDefinition))]
    public class VfxDefinitionEditor : UnityEditor.Editor
    {
        static readonly Color PreviewColor = new(0.5f, 0.9f, 1f);

        private readonly List<CrowdDefinition> _crowds = new();

        private void OnEnable()
        {
            _crowds.Clear();
            foreach (string guid in AssetDatabase.FindAssets($"t:{nameof(CrowdDefinition)}"))
            {
                var crowd = AssetDatabase.LoadAssetAtPath<CrowdDefinition>(AssetDatabase.GUIDToAssetPath(guid));
                if (crowd != null && (crowd.flash == target || crowd.confetti == target))
                    _crowds.Add(crowd);
            }

            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable() => SceneView.duringSceneGui -= OnSceneGUI;

        private void OnSceneGUI(SceneView view)
        {
            var def = (VfxDefinition)target;
            if (def == null)
                return;

            bool drawn = false;
            foreach (var crowd in _crowds)
            {
                if (crowd == null)
                    continue;
                var color = crowd.flash == def ? CrowdDefinitionEditor.FlashColor : CrowdDefinitionEditor.ConfettiColor;
                VfxSpawnGizmo.Draw(def, crowd.centre, CrowdDefinition.RequestRotation, color);
                drawn = true;
            }

            if (!drawn)
                VfxSpawnGizmo.Draw(def, view.pivot, Quaternion.Euler(-90f, 0f, 0f), PreviewColor);
        }
    }
}
