namespace Game.Core.Systems
{
    public class CommandSystem : ISimulationSystem
    {
        readonly GameState _state;
        readonly CommandQueue _commands;
        public CommandSystem(GameState state, CommandQueue commands)
        {
            _state = state;
            _commands = commands;
        }
        
        public void Tick(float deltaTime)
        {
            while(_commands.TryDequeue(out var command))
                Apply(command);
        }

        public void Apply(ICommand command)
        {
            if (command is PurchaseUpgradeCommand purchase)
            {
                _state.UpgradePurchaseRequests.Add(purchase.NodeIndex);
                return;
            }
            if (command is CloseUpgradeShopCommand)
            {
                _state.UpgradeShopOpen.Value = false;
                _state.EnemyUpgradesRequested = true;
                return;
            }
            if (command is SetPauseMenuOpenCommand pause)
            {
                if (pause.Open && _state.UpgradeShopOpen.Value) return;
                _state.PauseMenuOpen.Value = pause.Open;
                return;
            }
            if (command is SetMouseSensitivityCommand sensitivity)
            {
                _state.MouseSensitivity.Value = UnityEngine.Mathf.Clamp(sensitivity.Value, SettingsSystem.MinSensitivity, SettingsSystem.MaxSensitivity);
                return;
            }
            if (command is SetMasterVolumeCommand volume)
            {
                _state.MasterVolume.Value = UnityEngine.Mathf.Clamp01(volume.Value);
                return;
            }
            if (command is SetMusicVolumeCommand music)
            {
                _state.MusicVolume.Value = UnityEngine.Mathf.Clamp01(music.Value);
                return;
            }
            if (command is QuitGameCommand)
            {
                _state.QuitRequested = true;
                return;
            }
            return;
            if(command is MoveInput m && m.Direction != UnityEngine.Vector2.zero)
                UnityEngine.Debug.Log($"Move: {m.Direction}");
            // TODO: Handle commands, probably using some kind of Command Router
        }    
    }
    
}