using UnityEngine;

namespace Game.Core.Audio
{
    /// <summary>
    /// Pure helpers that apply an AudioDefinition to a FilteredSource. Shared by AudioSystem, MusicSystem,
    /// AmbientSystem and the AudioDefinition inspector preview, so what you audition is what plays in game.
    /// </summary>
    public static class AudioPlayback
    {
        public const float MinCutoff = 10f;
        public const float MaxCutoff = 22000f;

        /// <summary>Seconds of the clip that play once offsets are removed. &lt;= 0 means unplayable</summary>
        public static float PlayLength(AudioDefinition def) => def.clip.length - def.startOffset - def.endOffset;

        /// <summary>Interpolates a cutoff in log space so sweeps sound even across octaves</summary>
        public static float LogLerpCutoff(float from, float to, float t) =>
            Mathf.Exp(Mathf.Lerp(Mathf.Log(Mathf.Max(MinCutoff, from)), Mathf.Log(Mathf.Max(MinCutoff, to)), t));

        /// <summary>Sets both filters; each is disabled when at its "off" value to skip its DSP cost</summary>
        public static void ApplyFilters(in FilteredSource voice, float lowPassCutoff, float highPassCutoff)
        {
            voice.LowPass.cutoffFrequency = lowPassCutoff;
            // Tolerance: log-space lerps land a hair off the endpoints
            voice.LowPass.enabled = lowPassCutoff < MaxCutoff - 1f;
            voice.HighPass.cutoffFrequency = highPassCutoff;
            voice.HighPass.enabled = highPassCutoff > MinCutoff + 0.01f;
        }

        /// <summary>Sets the reverb preset; disabled when Off. Only writes on change, as setting a preset resets the reverb</summary>
        public static void ApplyReverb(in FilteredSource voice, AudioReverbPreset preset)
        {
            if (voice.Reverb.reverbPreset != preset)
                voice.Reverb.reverbPreset = preset;
            voice.Reverb.enabled = preset != AudioReverbPreset.Off;
        }

        /// <summary>
        /// Plays def once on voice with its volume, pitch, offsets and filters. Returns false (and plays nothing)
        /// if the offsets leave nothing to play; the caller decides how to report that.
        /// </summary>
        public static bool PlayOnce(in FilteredSource voice, AudioDefinition def)
        {
            AudioClip clip = def.clip;
            float playLength = PlayLength(def);
            if (playLength <= 0f)
                return false;

            float pitch = Mathf.Max(0.01f, def.pitch);
            AudioSource source = voice.Source;
            source.loop = false;
            source.clip = clip;
            source.volume = def.volume;
            source.pitch = pitch;
            ApplyFilters(voice, def.lowPassCutoff, def.highPassCutoff);
            ApplyReverb(voice, def.reverbPreset);
            source.timeSamples = Mathf.Clamp((int)(def.startOffset * clip.frequency), 0, clip.samples - 1);
            source.Play();
            source.SetScheduledEndTime(AudioSettings.dspTime + playLength / pitch);
            return true;
        }

        /// <summary>Creates a GameObject holding an AudioSource and its (disabled) filters. Component order = DSP order</summary>
        public static FilteredSource CreateSource(string name, Transform parent)
        {
            var go = new GameObject(name);
            if (parent != null)
                go.transform.SetParent(parent, false);
            var voice = new FilteredSource(go.AddComponent<AudioSource>(), go.AddComponent<AudioReverbFilter>(),
                go.AddComponent<AudioLowPassFilter>(), go.AddComponent<AudioHighPassFilter>());
            voice.Source.playOnAwake = false;
            ApplyFilters(voice, MaxCutoff, MinCutoff);
            ApplyReverb(voice, AudioReverbPreset.Off);
            return voice;
        }
    }
}
