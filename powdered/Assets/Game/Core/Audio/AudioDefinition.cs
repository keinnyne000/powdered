using UnityEngine;

namespace Game.Core.Audio
{
    /// <summary>
    /// A raw AudioClip plus the playback settings layered on top of it. Read by AudioSystem; holds no behaviour.
    /// </summary>
    [CreateAssetMenu(menuName = "Powdered/Audio Definition", fileName = "Audio")]
    public sealed class AudioDefinition : ScriptableObject
    {
        public AudioClip clip;
        [Range(0f, 1f)] public float volume = 1f;
        [Tooltip("Varispeed: changes speed and pitch together. 2 = double speed, one octave up")]
        [Range(0.1f, 3f)] public float pitch = 1f;
        [Tooltip("Seconds skipped at the start of the clip")]
        [Min(0f)] public float startOffset;
        [Tooltip("Seconds cut from the end of the clip")]
        [Min(0f)] public float endOffset;
    }
}
