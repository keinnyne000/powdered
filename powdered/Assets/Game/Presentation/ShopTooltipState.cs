using UnityEngine.UIElements;

namespace Game.Presentation
{
    /// <summary>
    /// The shop's hover tooltip, owned by Session. Written by the shop presentation systems on pointer enter / leave,
    /// drawn by ShopTooltipPresentationSystem
    /// </summary>
    public sealed class ShopTooltipState
    {
        /// <summary>Element the tooltip is anchored to. Null = hidden</summary>
        public VisualElement Target;

        public string Title;
        public string Body;

        /// <summary>Cost / grant lines</summary>
        public string Detail;
    }
}
