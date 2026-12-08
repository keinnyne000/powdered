using System.Collections.Generic;
using UnityEngine;

namespace Game.Core.Audio
{
    /// <summary>
    /// Runtime audio data, owned by Session and processed by AudioSystem
    /// </summary>
    public sealed class AudioState
    {
        /// <summary>Pooled sources; grown by AudioSystem when every source is busy</summary>
        public readonly List<FilteredSource> Sources = new();

        /// <summary>Definitions already warned about, so each bad definition logs once</summary>
        public readonly HashSet<AudioDefinition> Warned = new();
    }
}
