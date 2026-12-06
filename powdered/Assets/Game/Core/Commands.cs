using UnityEngine;

namespace Game.Core
{
    public interface ICommand { }

    public sealed class MoveInput : ICommand
    {
        public readonly Vector2 Direction;
        public MoveInput(Vector2 direction) => Direction = direction;
    }
    /// <summary>
    /// Asks to buy the upgrade tree node at NodeIndex (an index into GameState.UpgradeTree)
    /// </summary>
    public sealed class PurchaseUpgradeCommand : ICommand
    {
        public readonly int NodeIndex;
        public PurchaseUpgradeCommand(int nodeIndex) => NodeIndex = nodeIndex;
    }
    /// <summary>
    /// Closes the end-of-wave upgrade shop, resuming the simulation
    /// </summary>
    public sealed class CloseUpgradeShopCommand : ICommand { }
    /// <summary>
    /// Opens or closes the pause menu. Opening is ignored while the upgrade shop is open
    /// </summary>
    public sealed class SetPauseMenuOpenCommand : ICommand
    {
        public readonly bool Open;
        public SetPauseMenuOpenCommand(bool open) => Open = open;
    }
    public sealed class SetMouseSensitivityCommand : ICommand
    {
        public readonly float Value;
        public SetMouseSensitivityCommand(float value) => Value = value;
    }
    public sealed class SetMasterVolumeCommand : ICommand
    {
        public readonly float Value;
        public SetMasterVolumeCommand(float value) => Value = value;
    }
    public sealed class SetMusicVolumeCommand : ICommand
    {
        public readonly float Value;
        public SetMusicVolumeCommand(float value) => Value = value;
    }
    /// <summary>
    /// Quits the game (stops play mode in the editor)
    /// </summary>
    public sealed class QuitGameCommand : ICommand { }
    /* EXAMPLE:
    public sealed class TakeDamage : ICommand
    {
        public readonly int Amount;
        public TakeDamage(int amount) => Amount = amount;
     }
     */
}