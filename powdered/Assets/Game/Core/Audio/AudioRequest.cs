namespace Game.Core.Audio
{
    /// <summary>
    /// A request to play a sound. Any system may add one to GameState.AudioRequests;
    /// AudioSystem drains the list every frame.
    /// </summary>
    public struct AudioRequest
    {
        public AudioDefinition Definition;

        public AudioRequest(AudioDefinition definition)
        {
            Definition = definition;
        }
    }
}
