using AliceInCradleHack.module.modules.client.clickgui;
using UnityEngine;

namespace AliceInCradleHack.hud.components
{
    /// <summary>
    /// Carries the screen anchor of the standalone (non-island-attached) ClickGUI window.
    /// Renders nothing itself: <see cref="ClickGui"/> reads <see cref="HudComponent.Alignment"/>
    /// when positioning its panel. The window is positioned by dragging its own title
    /// bar, so this component never appears in the HUD designer.
    /// </summary>
    public class ClickGuiWindowComponent : HudComponent
    {
        public ClickGuiWindowComponent()
            : base("ClickGuiWindow", true,
                new HudAlignment(HudAlignment.AxisX.CenterTranslated, 0f, HudAlignment.AxisY.Top, 88f),
                "Position of the standalone ClickGUI window. Drag its title bar directly to move it.")
        {
        }

        public override bool RendersContent => false;

        public override bool IsVisible => ClickGui.Instance.IsOpen;

        // The ClickGUI is moved via its own title bar, not through the designer.
        public override bool DesignerVisible => false;

        public override Vector2 Measure()
        {
            var size = ClickGui.Instance.Measure();
            return new Vector2(size.Width, size.Height);
        }

        public override void Render(Rect bounds)
        {
            // Settings-only component; the ClickGUI draws itself.
        }
    }
}
