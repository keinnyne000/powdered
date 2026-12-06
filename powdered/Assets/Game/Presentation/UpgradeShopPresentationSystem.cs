using System.Collections.Generic;
using Game.Core;
using Game.Core.Guns;
using Game.Core.Systems;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// End-of-wave upgrade shop overlay. Shown while GameState.UpgradeShopOpen is true.
    /// Draws GameState.UpgradeTree as one column per root branch, and sends PurchaseUpgradeCommand /
    /// CloseUpgradeShopCommand. Never mutates GameState. All visual styling lives in UpgradeShop.uss.
    /// </summary>
    public sealed class UpgradeShopPresentationSystem : IPresentationSystem
    {
        const string NodeOwned = "shop-node--owned";
        const string NodeAvailable = "shop-node--available";
        const string NodeUnaffordable = "shop-node--unaffordable";
        const string NodeLocked = "shop-node--locked";

        readonly GameState _state;
        readonly ICommandSink _commands;

        readonly VisualElement _shopRoot;
        readonly TabView _tabs;
        readonly VisualElement _tree;
        readonly Label _wave;
        readonly Label _souls;
        readonly Label _tokens;

        // Index = node index in GameState.UpgradeTree. Null for the root, which isn't drawn
        readonly List<Button> _nodeButtons = new();

        public UpgradeShopPresentationSystem(GameState state, ICommandSink commands, VisualElement root)
        {
            _state = state;
            _commands = commands;

            _shopRoot = root.Q<VisualElement>("shop-root");
            _tabs = root.Q<TabView>("shop-tabs");
            _tree = root.Q<VisualElement>("shop-tree");
            _wave = root.Q<Label>("shop-wave");
            _souls = root.Q<Label>("shop-souls");
            _tokens = root.Q<Label>("shop-tokens");
            root.Q<Button>("shop-continue").clicked += Close;

            _state.UpgradeShopOpen.Subscribe(OnShopOpenChanged);
            _state.Souls.Subscribe(OnSoulsChanged);
            _state.OwnedUpgradeCount.Subscribe(OnOwnedCountChanged);
            _state.EnemyTokens.Subscribe(RefreshTokens);
            _state.CurrentWave.Subscribe(RefreshWave);

            SetVisible(_state.UpgradeShopOpen.Value);
            RefreshSouls(_state.Souls.Value);
            RefreshTokens(_state.EnemyTokens.Value);
            RefreshWave(_state.CurrentWave.Value);
        }

        public void Present(float deltaTime)
        {
            if (!_state.UpgradeShopOpen.Value) return;

            // (!) PROTOTYPE: reads the keyboard directly, like QuitSystem. Move to the input actions asset later
            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.tabKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame))
                Close();
        }

        // (!) Nothing calls this yet; Session does not dispose its systems (see Session.RequestRestart)
        public void Dispose()
        {
            _state.UpgradeShopOpen.Unsubscribe(OnShopOpenChanged);
            _state.Souls.Unsubscribe(OnSoulsChanged);
            _state.OwnedUpgradeCount.Unsubscribe(OnOwnedCountChanged);
            _state.EnemyTokens.Unsubscribe(RefreshTokens);
            _state.CurrentWave.Unsubscribe(RefreshWave);
        }

        void Close() => _commands.Enqueue(new CloseUpgradeShopCommand());

        void OnShopOpenChanged(bool open)
        {
            // The tree is regenerated on run reset, so rebuild it every time the shop opens
            if (open)
            {
                // Always open on the Player tab
                _tabs.selectedTabIndex = 0;
                RebuildTree();
                RefreshNodes();
            }

            SetVisible(open);
            // UnityEngine.UIElements also defines a Cursor
            UnityEngine.Cursor.lockState = open ? CursorLockMode.None : CursorLockMode.Locked;
            UnityEngine.Cursor.visible = open;
        }

        void OnSoulsChanged(int souls)
        {
            RefreshSouls(souls);
            RefreshNodes();
        }

        void OnOwnedCountChanged(int _) => RefreshNodes();

        void SetVisible(bool visible) =>
            _shopRoot.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;

        void RebuildTree()
        {
            _tree.Clear();
            _nodeButtons.Clear();
            var tree = _state.UpgradeTree;
            for (int i = 0; i < tree.Count; i++)
                _nodeButtons.Add(null);
            if (tree.Count == 0) return;

            // One column per root branch: the first stratum's subtree, then each later stratum's gate subtree under it.
            // Gates are listed by no node, and come in depth order because the tree is built breadth-first
            foreach (int child in tree[0].Children)
            {
                var column = new VisualElement();
                column.AddToClassList("shop-column");
                column.Add(BuildNode(child));
                for (int i = 0; i < tree.Count; i++)
                {
                    if (!UpgradeSystem.IsGate(tree[i]) || tree[i].Branch != tree[child].Branch) continue;
                    var stratum = BuildNode(i);
                    stratum.AddToClassList("shop-stratum");
                    column.Add(stratum);
                }
                _tree.Add(column);
            }
        }

        /// <summary>
        /// A node's button with a row of its children's subtrees under it
        /// </summary>
        VisualElement BuildNode(int index)
        {
            var node = _state.UpgradeTree[index];
            var upgrade = node.Upgrade;

            var subtree = new VisualElement();
            subtree.AddToClassList("shop-subtree");

            var button = new Button(() => _commands.Enqueue(new PurchaseUpgradeCommand(index)));
            button.AddToClassList("shop-node");
            button.AddToClassList(ColorClass(upgrade.Color));
            button.Add(MakeLabel(upgrade.Name, "shop-node__name"));
            button.Add(MakeLabel(upgrade.Description, "shop-node__description"));
            button.Add(MakeLabel($"{UpgradeSystem.NodeCost(node)} souls", "shop-node__cost"));
            button.Add(MakeLabel($"Enemies +{UpgradeSystem.NodeTokens(node)}", "shop-node__tokens"));
            subtree.Add(button);
            _nodeButtons[index] = button;

            if (node.Children.Count > 0)
            {
                var children = new VisualElement();
                children.AddToClassList("shop-children");
                foreach (int child in node.Children)
                    children.Add(BuildNode(child));
                subtree.Add(children);
            }
            return subtree;
        }

        void RefreshNodes()
        {
            // Buttons are only valid for the tree they were built from, which is rebuilt on open
            if (!_state.UpgradeShopOpen.Value) return;

            for (int i = 0; i < _nodeButtons.Count; i++)
            {
                var button = _nodeButtons[i];
                if (button == null) continue;

                var result = UpgradeSystem.CanPurchase(_state, i);
                button.RemoveFromClassList(NodeOwned);
                button.RemoveFromClassList(NodeAvailable);
                button.RemoveFromClassList(NodeUnaffordable);
                button.RemoveFromClassList(NodeLocked);
                button.AddToClassList(result switch
                {
                    PurchaseResult.Ok => NodeAvailable,
                    PurchaseResult.AlreadyOwned => NodeOwned,
                    PurchaseResult.NotEnoughSouls => NodeUnaffordable,
                    _ => NodeLocked,
                });
                button.SetEnabled(result == PurchaseResult.Ok);
            }
        }

        void RefreshSouls(int souls) => _souls.text = souls.ToString();
        void RefreshTokens(TokenCounts tokens) => _tokens.text = tokens.ToString();
        void RefreshWave(int wave) => _wave.text = $"WAVE {wave} CLEARED";

        static Label MakeLabel(string text, string className)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList(className);
            return label;
        }

        static string ColorClass(UpgradeColor color) => color switch
        {
            UpgradeColor.Red => "shop-node--red",
            UpgradeColor.Green => "shop-node--green",
            _ => "shop-node--blue",
        };
    }
}
