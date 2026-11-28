using AliceInCradleHack.module.modules.client.island;
using UnityEngine;

namespace AliceInCradleHack.module.modules.client.clickgui
{
    /// <summary>
    /// HUD element that lets the dynamic island morph into the ClickGUI: while the GUI is
    /// open and attached, the island becomes visible with the ClickGUI's measured size and
    /// translates downward by the configured offset. The panel background and the
    /// interactive content itself are drawn by <see cref="ClickGuiBehaviour"/> over the
    /// island's rect, so this renders nothing and requests no island background.
    /// </summary>
    public class ClickGuiHudElement : HudElement
    {
        public override bool IsVisible => (ClickGui.Instance.IsOpen || ClickGui.Instance.IsClosing) && ClickGui.Instance.AttachToIsland;

        public override bool HasBackground => false;

        public override IHudElement.Alignment HudAnchor => IHudElement.Alignment.Top;

        public override float HudOffsetY => Screen.height * (ClickGui.Instance.OffsetYPercent / 100f) * ClickGui.Instance.IslandMorph;

        public override IHudElement.Size HudSize
        {
            get
            {
                var size = ClickGui.Instance.Measure();
                float morph = ClickGui.Instance.IslandMorph;
                if (morph >= 0.999f) return size;
                // While closing, shrink back toward the island's resting pill shape.
                float restHeight = DynamicIsland.Instance.ContentHeight;
                const float restWidth = 170f;
                return new IHudElement.Size(
                    Mathf.Lerp(restWidth, size.Width, morph),
                    Mathf.Lerp(restHeight, size.Height, morph));
            }
        }
    }
}
