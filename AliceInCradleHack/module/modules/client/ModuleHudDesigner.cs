using AliceInCradleHack.hud.designer;

namespace AliceInCradleHack.module.modules.client
{
    /// <summary>
    /// Toggles the visual HUD layout editor. Enable to arrange HUD components with the
    /// mouse; Escape or toggling the keybind again closes the editor.
    /// </summary>
    public class ModuleHudDesigner : Module
    {
        public ModuleHudDesigner() : base("HudDesigner", "Visual HUD layout editor: drag components, snap to grid/others, wheel to scale, right-click to reset.", "Client")
        {
            Keybind.Set("H");
        }

        public override void Enable()
        {
            HudDesigner.Instance.Open();
        }

        public override void Disable()
        {
            HudDesigner.Instance.Close();
        }
    }
}
