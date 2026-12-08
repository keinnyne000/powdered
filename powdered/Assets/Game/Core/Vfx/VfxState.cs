using System.Collections.Generic;
using UnityEngine;

namespace Game.Core.Vfx
{
    /// <summary>
    /// Runtime particle data for every effect, owned by Session and processed by VfxSystem
    /// </summary>
    public sealed class VfxState
    {
        /// <summary>One pool per definition; created the first time a definition is requested</summary>
        public readonly Dictionary<VfxDefinition, ParticlePool> Pools = new();

        /// <summary>Effects that are still emitting at their Rate (Duration > 0)</summary>
        public readonly List<VfxEmitter> Emitters = new();
    }

    /// <summary>
    /// Live particles of one definition, stored as parallel arrays.
    /// Only indices [0, Count) are alive; removal swaps the last particle into the hole.
    /// </summary>
    public sealed class ParticlePool
    {
        public readonly VfxDefinition Definition;
        public int Count;

        public readonly Vector3[] Position;
        public readonly Vector3[] Velocity;
        /// <summary>Spin axis, used by VfxFacing.World</summary>
        public readonly Vector3[] Axis;
        /// <summary>Degrees</summary>
        public readonly float[] Rotation;
        /// <summary>Degrees per second</summary>
        public readonly float[] AngularSpeed;
        public readonly float[] Age;
        public readonly float[] Lifetime;
        public readonly float[] Size;
        /// <summary>Sampled from VfxDefinition.startColor on spawn</summary>
        public readonly Color[] StartColor;

        public int Capacity => Position.Length;

        public ParticlePool(VfxDefinition definition)
        {
            Definition = definition;
            int n = Mathf.Max(1, definition.maxParticles);
            Position = new Vector3[n];
            Velocity = new Vector3[n];
            Axis = new Vector3[n];
            Rotation = new float[n];
            AngularSpeed = new float[n];
            Age = new float[n];
            Lifetime = new float[n];
            Size = new float[n];
            StartColor = new Color[n];
        }
    }

    public struct VfxEmitter
    {
        public VfxDefinition Definition;
        public Vector3 Position;
        public Quaternion Rotation;
        public float TimeLeft;
        /// <summary>Fractional particles carried over between frames</summary>
        public float Accumulator;

        /// <summary>Set when created with a Follow transform. Separate from Follow because a destroyed transform also reads as null</summary>
        public bool Following;
        public Transform Follow;
        /// <summary>Follow's position last frame; particles are spread from here to the current position</summary>
        public Vector3 PrevPosition;
    }
}
