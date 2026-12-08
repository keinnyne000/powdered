using Game.Core.Vfx;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Draws a VfxDefinition's spawn area (the band between its inner and outer edge) in the Scene view,
    /// in the frame of a request at position/rotation, matching VfxSystem.SpawnOffset. Call from duringSceneGui.
    /// </summary>
    public static class VfxSpawnGizmo
    {
        const int Spokes = 16;

        public static void Draw(VfxDefinition def, Vector3 position, Quaternion rotation, Color color)
        {
            if (def == null)
                return;

            Handles.color = color;
            Vector3 axis = rotation * Vector3.forward;
            Vector3 innerCentre = position + axis * def.innerEdge.height;
            Vector3 outerCentre = position + axis * def.outerEdge.height;
            float r0 = def.innerEdge.radius, r1 = def.outerEdge.radius;

            if (r0 <= 0f && r1 <= 0f)
            {
                // Point (or a segment along the axis when the heights differ)
                Handles.DrawLine(innerCentre, outerCentre);
                Handles.DrawWireDisc(position, axis, HandleUtility.GetHandleSize(position) * 0.1f);
                Handles.Label(position, def.name);
                return;
            }

            Handles.DrawWireDisc(innerCentre, axis, r0);
            Handles.DrawWireDisc(outerCentre, axis, r1);
            for (int i = 0; i < Spokes; i++)
            {
                float phi = i * 2f * Mathf.PI / Spokes;
                Vector3 dir = rotation * new Vector3(Mathf.Cos(phi), Mathf.Sin(phi), 0f);
                Handles.DrawLine(innerCentre + dir * r0, outerCentre + dir * r1);
            }
            Handles.Label(outerCentre + rotation * Vector3.right * r1, def.name);
        }
    }
}
