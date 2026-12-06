using UnityEngine;

namespace Game.Core.Vfx
{
    /// <summary>
    /// A request to play an effect. Any system may add one to GameState.VfxRequests;
    /// VfxSystem drains the list every frame.
    /// </summary>
    public struct VfxRequest
    {
        public VfxDefinition Definition;
        public Vector3 Position;
        /// <summary>Particles are emitted in a cone around this rotation's forward (+Z)</summary>
        public Quaternion Rotation;
        /// <summary>
        /// Optional. When set, the emitter tracks this transform's position (not rotation) and keeps
        /// emitting at Rate until the transform is destroyed, ignoring Duration
        /// </summary>
        public Transform Follow;

        public VfxRequest(VfxDefinition definition, Vector3 position, Quaternion rotation)
        {
            Definition = definition;
            Position = position;
            Rotation = rotation;
            Follow = null;
        }

        public VfxRequest(VfxDefinition definition, Transform follow, Quaternion rotation)
        {
            Definition = definition;
            Position = follow.position;
            Rotation = rotation;
            Follow = follow;
        }
    }
}
