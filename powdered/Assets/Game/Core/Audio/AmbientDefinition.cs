using System;
using UnityEngine;

namespace Game.Core.Audio
{
    /// <summary>
    /// Adaptive ambience: looping layers whose volume, pitch and low-pass follow a 0..1 intensity value, plus
    /// one-shot stingers on wave edges. Intensity is driven by game events (kills, hits, waves) and sustained
    /// pressure (enemies alive, low health). Read by AmbientSystem; holds no behaviour.
    /// </summary>
    [CreateAssetMenu(menuName = "Powdered/Ambient Definition", fileName = "Ambient")]
    public sealed class AmbientDefinition : ScriptableObject
    {
        [Serializable]
        public sealed class Layer
        {
            [Tooltip("Looped for the whole session. Volume, pitch and filters multiply/limit the curves below; offsets are ignored")]
            public AudioDefinition audio;
            [Tooltip("Volume multiplier by intensity (x: 0..1 intensity, y: 0..1 volume)")]
            public AnimationCurve volumeByIntensity = AnimationCurve.Linear(0f, 0f, 1f, 1f);
            [Tooltip("Pitch multiplier by intensity (x: 0..1 intensity, y: pitch multiplier)")]
            public AnimationCurve pitchByIntensity = AnimationCurve.Constant(0f, 1f, 1f);
            [Tooltip("Low-pass openness by intensity (x: 0..1 intensity, y: 0 = 100Hz, 1 = fully open), log scale")]
            public AnimationCurve lowPassByIntensity = AnimationCurve.Constant(0f, 1f, 1f);
        }

        public Layer[] layers = Array.Empty<Layer>();

        [Header("Impulses (added to intensity, then decay)")]
        [Tooltip("Intensity added per enemy killed")]
        [Min(0f)] public float killImpulse = 0.08f;
        [Tooltip("Intensity added each time the player takes damage")]
        [Min(0f)] public float hurtImpulse = 0.15f;
        [Tooltip("Intensity added when a wave starts")]
        [Min(0f)] public float waveStartImpulse = 0.2f;
        [Tooltip("Intensity added when a wave is cleared")]
        [Min(0f)] public float waveEndImpulse = 0.5f;
        [Tooltip("Intensity lost per second, down to the sustained floor")]
        [Min(0f)] public float decayPerSecond = 0.1f;

        [Header("Sustained floor (intensity never decays below this)")]
        [Tooltip("Floor contributed when aliveEnemiesForFull or more enemies are alive")]
        [Range(0f, 1f)] public float aliveEnemyWeight = 0.3f;
        [Min(1)] public int aliveEnemiesForFull = 20;
        [Tooltip("Floor contributed at 0 health, scaled linearly by health lost")]
        [Range(0f, 1f)] public float lowHealthWeight = 0.3f;

        [Header("Smoothing")]
        [Tooltip("How fast the heard intensity follows the target (per second). Higher = snappier swells")]
        [Min(0.01f)] public float smoothing = 3f;

        [Header("Stingers")]
        public AudioDefinition waveStartStinger;
        public AudioDefinition waveEndStinger;
    }
}
