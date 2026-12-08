using System.Collections.Generic;

namespace Game.Core.Audio
{
    /// <summary>
    /// Runtime ambience data, owned by Session and processed by AmbientSystem
    /// </summary>
    public sealed class AmbientState
    {
        /// <summary>One looping source per AmbientDefinition layer, same order. Source is null for layers without a clip</summary>
        public readonly List<FilteredSource> Layers = new();

        /// <summary>0..1 target intensity: impulses added on events, decays toward the sustained floor</summary>
        public float Intensity;

        /// <summary>0..1 intensity actually heard; follows Intensity at AmbientDefinition.smoothing</summary>
        public float Smoothed;

        // Previous-frame snapshot, diffed each frame to detect events
        public int LastKillCount;
        public float LastHealth;
        public bool LastWaveActive;
    }
}
