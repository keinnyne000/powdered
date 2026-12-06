using Game.Core;
using Game.Core.Audio;
using UnityEngine;

namespace Game.Presentation.Audio
{
    /// <summary>
    /// Plays every AudioRequest queued this frame on a pooled AudioSource.
    /// Applies the definition's volume, pitch, and start/end offsets.
    /// </summary>
    public sealed class AudioSystem : IPresentationSystem
    {
        readonly GameState _state;
        readonly AudioState _audio;
        readonly GameObject _root;

        public AudioSystem(GameState state, AudioState audio)
        {
            _state = state;
            _audio = audio;
            _root = new GameObject("Audio");

            _state.MasterVolume.Subscribe(ApplyMasterVolume);
            ApplyMasterVolume(_state.MasterVolume.Value);
        }

        static void ApplyMasterVolume(float volume) => AudioListener.volume = volume;

        public void Present(float dt)
        {
            foreach (var request in _state.AudioRequests)
                Play(request);
            _state.AudioRequests.Clear();
        }

        void Play(in AudioRequest request)
        {
            var def = request.Definition;
            if (def == null || def.clip == null)
                return;

            AudioClip clip = def.clip;
            float playLength = clip.length - def.startOffset - def.endOffset;
            if (playLength <= 0f)
            {
                if (_audio.Warned.Add(def))
                    Debug.LogWarning($"AudioSystem: '{def.name}' offsets are longer than its clip and will not play", def);
                return;
            }

            float pitch = Mathf.Max(0.01f, def.pitch);
            AudioSource source = GetFreeSource();
            source.clip = clip;
            source.volume = def.volume;
            source.pitch = pitch;
            source.timeSamples = Mathf.Clamp((int)(def.startOffset * clip.frequency), 0, clip.samples - 1);
            source.Play();
            source.SetScheduledEndTime(AudioSettings.dspTime + playLength / pitch);
        }

        AudioSource GetFreeSource()
        {
            foreach (var source in _audio.Sources)
                if (!source.isPlaying)
                    return source;

            var created = _root.AddComponent<AudioSource>();
            created.playOnAwake = false;
            _audio.Sources.Add(created);
            return created;
        }
    }
}
