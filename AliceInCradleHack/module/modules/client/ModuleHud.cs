using AliceInCradleHack.hud;
using AliceInCradleHack.hud.components;

namespace AliceInCradleHack.module.modules.client
{
    /// <summary>
    /// Hosts all HUD components (TargetHud, Hypixel battle text, ClickGUI window anchor, ...).
    /// Each component has its own Enabled switch and settings tree under this module;
    /// positions are edited visually with the HudDesigner module.
    /// </summary>
    public class ModuleHud : Module
    {
        public ModuleHud() : base("Hud", "HUD components: enable, style and arrange overlays. Use HudDesigner to drag them into place.", "Client")
        {
        }

        public override bool IsEnabled { get; set; } = true;

        public TargetHudComponent TargetHud { get; private set; }
        public HypixelHudComponent HypixelHud { get; private set; }
        public ClickGuiWindowComponent ClickGuiWindow { get; private set; }

        public override void Initialize()
        {
            TargetHud = HudManager.Register(new TargetHudComponent(), Settings);
            HypixelHud = HudManager.Register(new HypixelHudComponent(), Settings);
            ClickGuiWindow = HudManager.Register(new ClickGuiWindowComponent(), Settings);
            HudLegacyMigration.Apply(Settings);
        }

        public override void Enable()
        {
            HudManager.MasterEnabled = true;
            HudRenderer.EnsureCreated();
        }

        public override void Disable()
        {
            HudManager.MasterEnabled = false;
        }
    }
}
