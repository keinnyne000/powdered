using Game.Core.Audio;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    /// <summary>
    /// Inspector for AudioDefinition: the default fields plus Play/Stop. Preview plays through AudioPlayback.PlayOnce
    /// on a hidden source, so pitch, offsets, filters and reverb sound as they do in game. While playing, volume, pitch,
    /// filter and reverb edits apply live. Note the Game view's "Mute Audio" toggle also mutes this preview.
    /// </summary>
    [CustomEditor(typeof(AudioDefinition))]
    public class AudioDefinitionEditor : UnityEditor.Editor
    {
        private FilteredSource _preview;

        private bool IsPlaying => _preview.Source != null && _preview.Source.isPlaying;

        private void OnDisable()
        {
            if (_preview.Source != null)
                DestroyImmediate(_preview.Source.gameObject);
            _preview = default;
        }

        public override bool RequiresConstantRepaint() => IsPlaying; // keep Play/Stop state and the progress bar current

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            bool changed = EditorGUI.EndChangeCheck();
            serializedObject.ApplyModifiedProperties();

            if (targets.Length != 1)
                return;

            var def = (AudioDefinition)target;
            if (changed && IsPlaying)
                ApplyLive(def);

            EditorGUILayout.Space();
            using (new EditorGUI.DisabledScope(def.clip == null))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Play"))
                    Play(def);
                using (new EditorGUI.DisabledScope(!IsPlaying))
                    if (GUILayout.Button("Stop"))
                        _preview.Source.Stop();
            }

            if (def.clip != null && AudioPlayback.PlayLength(def) <= 0f)
                EditorGUILayout.HelpBox("Offsets are longer than the clip; this will not play.", MessageType.Warning);

            if (IsPlaying)
            {
                var source = _preview.Source;
                float progress = source.time / Mathf.Max(0.0001f, source.clip.length);
                Rect bar = GUILayoutUtility.GetRect(18f, 18f, GUILayout.ExpandWidth(true));
                EditorGUI.ProgressBar(bar, progress, $"{source.time:0.00}s / {source.clip.length:0.00}s");
            }
        }

        private void Play(AudioDefinition def)
        {
            if (_preview.Source == null)
            {
                _preview = AudioPlayback.CreateSource("AudioDefinition Preview", null);
                _preview.Source.gameObject.hideFlags = HideFlags.HideAndDontSave;
            }

            AudioPlayback.PlayOnce(_preview, def);
        }

        // Volume, pitch, filters and reverb update in place; the scheduled end is moved to match the new pitch.
        // Clip and offset changes take effect on the next Play.
        private void ApplyLive(AudioDefinition def)
        {
            var source = _preview.Source;
            if (source.clip != def.clip)
                return;

            float pitch = Mathf.Max(0.01f, def.pitch);
            source.volume = def.volume;
            source.pitch = pitch;
            AudioPlayback.ApplyFilters(_preview, def.lowPassCutoff, def.highPassCutoff);
            AudioPlayback.ApplyReverb(_preview, def.reverbPreset);

            float remaining = def.clip.length - def.endOffset - source.time;
            if (remaining > 0f)
                source.SetScheduledEndTime(AudioSettings.dspTime + remaining / pitch);
            else
                source.Stop();
        }
    }
}
