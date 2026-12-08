using Game.Core.Vfx;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Inspector for CrowdDefinition: the default fields, plus Scene view handles while selected. It draws each effect's
    /// spawn area around Centre, laid flat as CrowdVfxSystem requests it, and a position handle to move Centre.
    /// </summary>
    [CustomEditor(typeof(CrowdDefinition))]
    public class CrowdDefinitionEditor : UnityEditor.Editor
    {
        internal static readonly Color FlashColor = new(1f, 0.95f, 0.5f);
        internal static readonly Color ConfettiColor = new(1f, 0.4f, 0.8f);

        private void OnEnable() => SceneView.duringSceneGui += OnSceneGUI;
        private void OnDisable() => SceneView.duringSceneGui -= OnSceneGUI;

        private void OnSceneGUI(SceneView view)
        {
            var def = (CrowdDefinition)target;
            if (def == null)
                return;

            VfxSpawnGizmo.Draw(def.flash, def.centre, CrowdDefinition.RequestRotation, FlashColor);
            VfxSpawnGizmo.Draw(def.confetti, def.centre, CrowdDefinition.RequestRotation, ConfettiColor);

            EditorGUI.BeginChangeCheck();
            Vector3 centre = Handles.PositionHandle(def.centre, Quaternion.identity);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(def, "Move Crowd Centre");
                def.centre = centre;
                EditorUtility.SetDirty(def);
            }
        }
    }
}
