using System.Collections.Generic;
using Game.Core;
using Game.Core.Guns;
using Game.Core.Systems;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// The enemy upgrade paths section of the end-of-wave shop: one horizontally scrolling row per color.
    /// A double appears in both of its rows. Cards show acquired / will be acquired (pending) / locked.
    /// Never mutates GameState. All visual styling lives in UpgradeShop.uss.
    /// </summary>
    public sealed class EnemyUpgradePathsPresentationSystem : IPresentationSystem
    {
        const string CardAcquired = "enemy-card--acquired";
        const string CardPending = "enemy-card--pending";
        const string CardLocked = "enemy-card--locked";

        static readonly UpgradeColor[] Colors = { UpgradeColor.Red, UpgradeColor.Green, UpgradeColor.Blue };

        readonly GameState _state;
        readonly VisualElement _paths;

        // (step index, card). A double has two entries, one per row
        readonly List<(int Step, VisualElement Card)> _cards = new();
        readonly List<int> _projected = new();

        public EnemyUpgradePathsPresentationSystem(GameState state, VisualElement root)
        {
            _state = state;
            _paths = root.Q<VisualElement>("enemy-paths");

            _state.UpgradeShopOpen.Subscribe(OnShopOpenChanged);
            _state.EnemyUpgradeStepCount.Subscribe(OnStepCountChanged);
            _state.EnemyTokens.Subscribe(OnTokensChanged);
            // A purchase can change costs (Stats.EnemyCostSurcharge), which are baked into the card labels
            _state.OwnedUpgradeCount.Subscribe(OnStepCountChanged);
        }

        public void Present(float deltaTime) { }

        // (!) Nothing calls this yet; Session does not dispose its systems (see Session.RequestRestart)
        public void Dispose()
        {
            _state.UpgradeShopOpen.Unsubscribe(OnShopOpenChanged);
            _state.EnemyUpgradeStepCount.Unsubscribe(OnStepCountChanged);
            _state.EnemyTokens.Unsubscribe(OnTokensChanged);
            _state.OwnedUpgradeCount.Unsubscribe(OnStepCountChanged);
        }

        void OnShopOpenChanged(bool open)
        {
            // Paths are regenerated on run reset, so rebuild every time the shop opens
            if (open) Rebuild();
        }

        void OnStepCountChanged(int _)
        {
            if (_state.UpgradeShopOpen.Value) Rebuild();
        }

        void OnTokensChanged(TokenCounts _)
        {
            if (_state.UpgradeShopOpen.Value) RefreshCards();
        }

        void Rebuild()
        {
            _paths.Clear();
            _cards.Clear();
            var steps = _state.EnemyUpgradeSteps;

            foreach (var color in Colors)
            {
                var row = new VisualElement();
                row.AddToClassList("enemy-row");
                var caption = MakeLabel(color.ToString().ToUpperInvariant(), "enemy-row__caption");
                caption.AddToClassList(ColorClass("enemy-row__caption", color));
                row.Add(caption);

                for (int i = 0; i < steps.Count; i++)
                {
                    if (!steps[i].Upgrade.InPath(color)) continue;
                    var card = BuildCard(steps[i].Upgrade);
                    row.Add(card);
                    _cards.Add((i, card));
                }
                _paths.Add(row);
            }
            RefreshCards();
        }

        VisualElement BuildCard(EnemyUpgradeDefinition upgrade)
        {
            var card = new VisualElement();
            card.AddToClassList("enemy-card");

            // Singles color the left border; doubles color left with their first color and right with the second
            bool left = true;
            foreach (var color in Colors)
            {
                if (!upgrade.InPath(color)) continue;
                card.AddToClassList(ColorClass(left ? "enemy-card--left" : "enemy-card--right", color));
                left = false;
            }
            if (upgrade.PathCount > 1) card.AddToClassList("enemy-card--double");

            card.Add(MakeLabel(upgrade.Name, "enemy-card__name"));
            card.Add(MakeLabel(upgrade.Description, "enemy-card__description"));
            card.Add(MakeLabel($"Cost {EnemyUpgradeSystem.EffectiveCost(upgrade, _state)}", "enemy-card__cost"));
            return card;
        }

        void RefreshCards()
        {
            EnemyUpgradeSystem.Project(_state, _projected);
            var steps = _state.EnemyUpgradeSteps;
            foreach (var (step, card) in _cards)
            {
                // Cards are only valid for the steps they were built from (the list is cleared on reset)
                if (step >= steps.Count) continue;

                card.RemoveFromClassList(CardAcquired);
                card.RemoveFromClassList(CardPending);
                card.RemoveFromClassList(CardLocked);
                card.AddToClassList(steps[step].Acquired ? CardAcquired
                    : _projected.Contains(step) ? CardPending
                    : CardLocked);
            }
        }

        static Label MakeLabel(string text, string className)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }

        static string ColorClass(string prefix, UpgradeColor color) => color switch
        {
            UpgradeColor.Red => prefix + "-red",
            UpgradeColor.Green => prefix + "-green",
            _ => prefix + "-blue",
        };
    }
}
