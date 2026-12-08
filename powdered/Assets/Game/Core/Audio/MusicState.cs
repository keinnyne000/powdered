using UnityEngine;

namespace Game.Core.Audio
{
    /// <summary>
    /// Runtime music data, owned by Session and processed by MusicSystem
    /// </summary>
    public sealed class MusicState
    {
        /// <summary>Looping music source; null if GameConfig has no music track</summary>
        public AudioSource Source;

        /// <summary>Reverb on the music source, from the track's AudioDefinition. Before the low-pass so muffling dulls its tail</summary>
        public AudioReverbFilter Reverb;

        /// <summary>Low-pass on the music source, min of the track's cutoff and the muffle sweep</summary>
        public AudioLowPassFilter LowPass;

        /// <summary>High-pass on the music source, from the track's AudioDefinition</summary>
        public AudioHighPassFilter HighPass;

        /// <summary>Distortion on the music source, raised while muffled</summary>
        public AudioDistortionFilter Distortion;

        /// <summary>0..1 muffle blend. 0 = clear, 1 = fully muffled ("around the corner")</summary>
        public float Muffle;
    }
}
