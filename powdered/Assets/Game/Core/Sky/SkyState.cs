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
    }
}
