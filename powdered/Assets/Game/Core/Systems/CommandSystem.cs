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
                return;
            }
            return;
            if(command is MoveInput m && m.Direction != UnityEngine.Vector2.zero)
                UnityEngine.Debug.Log($"Move: {m.Direction}");
            // TODO: Handle commands, probably using some kind of Command Router
        }    
    }
    
}