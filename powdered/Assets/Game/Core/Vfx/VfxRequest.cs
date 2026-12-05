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

        public VfxRequest(VfxDefinition definition, Vector3 position, Quaternion rotation)
        {
            Definition = definition;
            Position = position;
            Rotation = rotation;
        }
    }
}
