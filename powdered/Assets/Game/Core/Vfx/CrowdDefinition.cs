using UnityEngine;

namespace Game.Core.Vfx
{
    /// <summary>
    /// Crowd effects in the stands: camera flashes whose rate follows ambient intensity, and confetti puffs that
    /// follow intensity during a wave plus a burst when it is cleared. Both are requested at Centre facing up, so
    /// the definitions' spawn areas lie flat around the arena. Read by CrowdVfxSystem; holds no behaviour.
    /// </summary>
    [CreateAssetMenu(menuName = "Powdered/Crowd Definition", fileName = "Crowd")]
    public sealed class CrowdDefinition : ScriptableObject
    {
        /// <summary>Rotation crowd effects are requested with: forward (+Z) to +Y, so spawn areas lie flat and cones spray up</summary>
        public static readonly Quaternion RequestRotation = Quaternion.Euler(-90f, 0f, 0f);

        [Tooltip("Arena centre; the spawn area of both effects is placed around it")]
        public Vector3 centre;

        [Header("Flashes")]
        [Tooltip("Requested once per flash, so its Burst Count is particles per flash (usually 1)")]
        public VfxDefinition flash;
        [Tooltip("Flashes per second at ambient intensity 0")]
        [Min(0f)] public float flashesPerSecondCalm = 2f;
        [Tooltip("Flashes per second at ambient intensity 1")]
        [Min(0f)] public float flashesPerSecondExcited = 30f;

        [Header("Confetti")]
        [Tooltip("Requested per puff, so its Burst Count is particles per puff")]
        public VfxDefinition confetti;
        [Tooltip("Puffs per second during a wave at ambient intensity 0")]
        [Min(0f)] public float confettiPerSecondCalm;
        [Tooltip("Puffs per second during a wave at ambient intensity 1")]
        [Min(0f)] public float confettiPerSecondExcited = 10f;
        [Tooltip("Puffs requested at once when a wave is cleared")]
        [Min(0)] public int confettiClearPuffs = 60;
    }
}
