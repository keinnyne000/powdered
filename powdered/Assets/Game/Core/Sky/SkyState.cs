using UnityEngine;

namespace Game.Core.Sky
{
    /// <summary>
    /// Runtime sky data, owned by Session and processed by SkySystem
    /// </summary>
    public sealed class SkyState
    {
        /// <summary>Instantiated sun mesh; null if GameConfig has no sun prefab</summary>
        public Transform Sun;

        /// <summary>Main light the sun is placed along (RenderSettings.sun)</summary>
        public Light SunLight;

        /// <summary>Seconds accumulated toward the next rotation snap</summary>
        public float StepTimer;

        /// <summary>Drifting clouds pinned to the camera; empty if GameConfig has no cloud material</summary>
        public Cloud[] Clouds = System.Array.Empty<Cloud>();
    }

    /// <summary>One cloud's position on the camera-centred sky dome, plus its procedural shape</summary>
    public struct Cloud
    {
        public Transform Transform;
        /// <summary>Generated mesh, rewritten in place on each billow step</summary>
        public Mesh Mesh;
        /// <summary>Base puff layout, generated once at spawn</summary>
        public CloudPuff[] Puffs;
        /// <summary>Seconds accumulated toward the next billow rebuild</summary>
        public float StepTimer;
        /// <summary>Stepped billow time; advances by one step interval per rebuild</summary>
        public float BillowTime;
        /// <summary>Degrees around world Z: 0 = +X horizon, 90 = overhead, 180 = -X horizon</summary>
        public float Arc;
        /// <summary>Degrees the arc is tilted toward +Z (positive) or -Z (negative)</summary>
        public float Lane;
        /// <summary>Distance from the camera (m); higher clouds are farther and faster</summary>
        public float Altitude;
        /// <summary>Arc degrees per second, derived from Altitude at spawn</summary>
        public float Speed;
    }

    /// <summary>One sphere of a cloud's puff cluster, in the cloud's unit (pre-scale) space</summary>
    public struct CloudPuff
    {
        public Vector3 Centre;
        public float Radius;
        /// <summary>Noise offset so puffs billow out of sync</summary>
        public float Phase;
        /// <summary>Toon palette entry (0 = top-left) this puff is coloured with</summary>
        public int PaletteIndex;
    }
}
