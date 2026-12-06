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

        // Most pips drawn per color before collapsing to one pip + "×n" (Taxation surcharge is unbounded)
        const int PipCap = 4;

        static readonly UpgradeColor[] Colors = { UpgradeColor.Red, UpgradeColor.Green, UpgradeColor.Blue };

        readonly GameState _state;
        readonly ShopTooltipState _tooltip;
        readonly VisualElement _paths;

        // (step index, card). A double has two entries, one per row
        readonly List<(int Step, VisualElement Card)> _cards = new();
        readonly List<int> _projected = new();

        public EnemyUpgradePathsPresentationSystem(GameState state, ShopTooltipState tooltip, VisualElement root)
        {
            _state = state;
            _tooltip = tooltip;
            _paths = root.Q<VisualElement>("enemy-paths");

            _state.UpgradeShopOpen.Subscribe(OnShopOpenChanged);
            _state.EnemyUpgradeStepCount.Subscribe(OnStepCountChanged);
            _state.EnemyTokens.Subscribe(OnTokensChanged);
            // A purchase can change costs (Stats.EnemyCostSurcharge), which are baked into the card pips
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

            card.Add(MakeLabel(upgrade.Name.Substring(0, 1), "enemy-card__icon"));

            // One pip per token of effective cost, colored by token; past PipCap a color collapses to one pip + "×n"
            var cost = EnemyUpgradeSystem.EffectiveCost(upgrade, _state);
            var pips = new VisualElement { pickingMode = PickingMode.Ignore };
            pips.AddToClassList("shop-node__pips");
            foreach (var color in Colors)
            {
                int n = cost.Get(color);
                if (n <= PipCap)
                {
                    for (int i = 0; i < n; i++)
                        pips.Add(MakePip(color));
                }
                else
                {
                    pips.Add(MakePip(color));
                    pips.Add(MakeLabel($"×{n}", "shop-node__mult"));
                }
            }
            card.Add(pips);

            string detail = $"Cost {cost}";
            card.RegisterCallback<PointerEnterEvent>(_ =>
            {
                _tooltip.Target = card;
                _tooltip.Title = upgrade.Name;
                _tooltip.Body = upgrade.Description;
                _tooltip.Detail = detail;
            });
            card.RegisterCallback<PointerLeaveEvent>(_ =>
            {
                if (_tooltip.Target == card) _tooltip.Target = null;
            });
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

        static VisualElement MakePip(UpgradeColor color)
        {
            var pip = new VisualElement { pickingMode = PickingMode.Ignore };
            pip.AddToClassList("shop-pip");
            pip.AddToClassList(ColorClass("shop-pip-", color)); // shop-pip--red etc
            return pip;
        }

        static string ColorClass(string prefix, UpgradeColor color) => color switch
        {
            UpgradeColor.Red => prefix + "-red",
            UpgradeColor.Green => prefix + "-green",
            _ => prefix + "-blue",
        };
    }
}
