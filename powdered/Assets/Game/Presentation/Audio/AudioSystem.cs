using Game.Core;
using Game.Core.Audio;
using UnityEngine;

namespace Game.Presentation.Audio
{
    /// <summary>
    /// Plays every AudioRequest queued this frame on a pooled AudioSource.
    /// Applies the definition's volume, pitch, start/end offsets and filters (via AudioPlayback).
    /// Each pooled source lives on its own child GameObject so its filters affect only it.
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

            if (AudioPlayback.PlayLength(def) <= 0f)
            {
                if (_audio.Warned.Add(def))
                    Debug.LogWarning($"AudioSystem: '{def.name}' offsets are longer than its clip and will not play", def);
                return;
            }

            AudioPlayback.PlayOnce(GetFreeSource(), def);
        }

        FilteredSource GetFreeSource()
        {
            foreach (var voice in _audio.Sources)
                if (!voice.Source.isPlaying)
                    return voice;

            var created = AudioPlayback.CreateSource($"Voice {_audio.Sources.Count}", _root.transform);
            _audio.Sources.Add(created);
            return created;
        }
    }
}
