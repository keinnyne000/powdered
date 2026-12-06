using Game.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// Draws ShopTooltipState as a panel beside its target element: to the right, flipped left if it would overflow,
    /// clamped to the shop. Never mutates GameState. All visual styling lives in UpgradeShop.uss.
    /// </summary>
    public sealed class ShopTooltipPresentationSystem : IPresentationSystem
    {
        const float Gap = 8f;

        readonly GameState _state;
        readonly ShopTooltipState _tooltip;

        readonly VisualElement _panel;
        readonly Label _title;
        readonly Label _body;
        readonly Label _detail;

        public ShopTooltipPresentationSystem(GameState state, ShopTooltipState tooltip, VisualElement root)
        {
            _state = state;
            _tooltip = tooltip;

            _panel = root.Q<VisualElement>("shop-tooltip");
            _title = root.Q<Label>("shop-tooltip-title");
            _body = root.Q<Label>("shop-tooltip-body");
            _detail = root.Q<Label>("shop-tooltip-detail");

            _state.UpgradeShopOpen.Subscribe(OnShopOpenChanged);
            Hide();
        }

        public void Present(float deltaTime)
        {
            var target = _tooltip.Target;
            // A rebuild removes elements without a PointerLeaveEvent, so drop targets that left the panel
            if (target == null || target.panel == null)
            {
                _tooltip.Target = null;
                Hide();
                return;
            }

            if (_title.text != _tooltip.Title) _title.text = _tooltip.Title;
            if (_body.text != _tooltip.Body) _body.text = _tooltip.Body;
            if (_detail.text != _tooltip.Detail) _detail.text = _tooltip.Detail;
            _panel.style.display = DisplayStyle.Flex;

            // Size is last frame's layout; on the first frame it may be 0, which corrects itself next frame
            var parent = _panel.parent;
            var bounds = target.worldBound;
            float width = _panel.layout.width;
            float height = _panel.layout.height;
            var parentSize = parent.layout.size;

            var right = parent.WorldToLocal(new Vector2(bounds.xMax + Gap, bounds.yMin));
            var left = parent.WorldToLocal(new Vector2(bounds.xMin - Gap, bounds.yMin));
            float x = right.x + width <= parentSize.x ? right.x : left.x - width;
            x = Mathf.Clamp(x, 0f, Mathf.Max(0f, parentSize.x - width));
            float y = Mathf.Clamp(right.y, 0f, Mathf.Max(0f, parentSize.y - height));

            _panel.style.left = x;
            _panel.style.top = y;
        }

        // (!) Nothing calls this yet; Session does not dispose its systems (see Session.RequestRestart)
        public void Dispose()
        {
            _state.UpgradeShopOpen.Unsubscribe(OnShopOpenChanged);
        }

        void OnShopOpenChanged(bool _)
        {
            _tooltip.Target = null;
            Hide();
        }

        void Hide() => _panel.style.display = DisplayStyle.None;
    }
}
