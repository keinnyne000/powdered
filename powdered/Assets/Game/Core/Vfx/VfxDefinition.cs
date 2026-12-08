using UnityEngine;

namespace Game.Core.Vfx
{
    public enum VfxFacing
    {
        /// <summary>Quad/mesh faces the camera; rotation spins around the view axis</summary>
        Billboard,
        /// <summary>Mesh keeps a world orientation; rotation spins around a random axis per particle</summary>
        World,
    }

    public enum VfxFlipbookMode
    {
        /// <summary>Plays every frame exactly once over the particle's lifetime</summary>
        OverLifetime,
        /// <summary>Loops frames at a fixed rate</summary>
        Fps,
    }

    /// <summary>A circle around the request's forward axis: Radius from the axis, Height along it</summary>
    [System.Serializable]
    public struct VfxSpawnEdge
    {
        public float radius;
        public float height;
    }

    /// <summary>
    /// Data describing one particle effect. Read by VfxSystem; holds no behaviour.
    /// Ranges (Vector2) are (min, max), picked uniformly per particle.
    /// Curves and gradients are evaluated over normalized lifetime (0 = born, 1 = dead).
    /// </summary>
    [CreateAssetMenu(menuName = "Powdered/Vfx Definition", fileName = "Vfx")]
    public sealed class VfxDefinition : ScriptableObject
    {
        [Header("Render")]
        [Tooltip("Null = built-in camera-facing quad")]
        public Mesh mesh;
        [Tooltip("A material using Powdered/ToonParticle")]
        public Material material;
        public VfxFacing facing = VfxFacing.Billboard;
        [Tooltip("Columns, rows of the flipbook sheet. 1x1 = single sprite or mesh texture")]
        public Vector2Int flipbookGrid = Vector2Int.one;
        public VfxFlipbookMode flipbookMode = VfxFlipbookMode.OverLifetime;
        [Tooltip("Frames per second, used by Fps mode")]
        public float flipbookFps = 12f;

        [Header("Emission")]
        [Tooltip("Particles spawned immediately when the effect is requested")]
        public int burstCount = 10;
        [Tooltip("Particles per second while the effect is active")]
        public float rate;
        [Tooltip("Seconds the effect keeps emitting at Rate. 0 = burst only")]
        public float duration;
        [Tooltip("Hard cap on live particles for this definition")]
        public int maxParticles = 256;

        [Header("Particle")]
        public Vector2 lifetime = new(0.4f, 0.8f);
        public Vector2 speed = new(2f, 5f);
        [Tooltip("Half-angle in degrees around the request's forward. 180 = full sphere")]
        [Range(0f, 180f)] public float coneAngle = 30f;
        [Tooltip("Spawn area is the band between Inner and Outer Edge: circles around the request's forward axis, " +
                 "Height along forward. Both zero = point; equal = ring; inner radius 0 = disc/cone")]
        public VfxSpawnEdge innerEdge;
        [Tooltip("See Inner Edge")]
        public VfxSpawnEdge outerEdge;
        [Tooltip("Velocity toward the axis, added at spawn. Negative pushes outward. Ignored when the spawn area is a point")]
        public float inwardSpeed;
        public Vector3 gravity = new(0f, -9.81f, 0f);
        [Tooltip("Fraction of velocity lost per second")]
        public float drag;
        public Vector2 startSize = new(0.1f, 0.2f);
        public AnimationCurve sizeOverLife = AnimationCurve.Constant(0f, 1f, 1f);
        [Tooltip("Degrees")]
        public Vector2 startRotation = new(0f, 360f);
        [Tooltip("Degrees per second")]
        public Vector2 angularSpeed = new(-180f, 180f);

        [Header("Look")]
        [Tooltip("Multiplied by Emission Intensity. final = base * (1 + emission)")]
        public AnimationCurve emissionOverLife = AnimationCurve.Linear(0f, 1f, 1f, 0f);
        public float emissionIntensity = 3f;
        [Tooltip("Multiplies the texture. Alpha takes part in the alpha clip")]
        public Gradient tintOverLife = new();
        [Tooltip("Sampled at a random point per particle on spawn; multiplies Tint Over Life. White = no change")]
        public Gradient startColor = new();
    }
}
