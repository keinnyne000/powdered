using UnityEngine;

namespace Game.Core.Audio
{
    /// <summary>
    /// An AudioSource and the filters on its GameObject (DSP order: reverb, low-pass, high-pass). Unity filters process every source on their GameObject,
    /// so each FilteredSource needs a GameObject of its own. Created by AudioPlayback.CreateSource
    /// </summary>
    public readonly struct FilteredSource
    {
        public readonly AudioSource Source;
        public readonly AudioReverbFilter Reverb;
        public readonly AudioLowPassFilter LowPass;
        public readonly AudioHighPassFilter HighPass;

        public FilteredSource(AudioSource source, AudioReverbFilter reverb, AudioLowPassFilter lowPass,
            AudioHighPassFilter highPass)
        {
            Source = source;
            Reverb = reverb;
            LowPass = lowPass;
            HighPass = highPass;
        }
    }
}
