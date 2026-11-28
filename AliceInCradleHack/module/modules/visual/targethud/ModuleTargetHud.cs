using AliceInCradleHack.config;
using AliceInCradleHack.utils.combat;

namespace AliceInCradleHack.module.modules.visual.targethud
{
    /// <summary>
    /// Independently toggleable target information overlay.
    /// </summary>
    public class ModuleTargetHud : Module
    {
        public ModuleTargetHud() : base("TargetHud", "Shows health and distance information for the current combat target.", "Visual")
        {
        }

        public readonly RangedValue<float> OffsetX = new(0f, -2000f, 2000f, "px", "Horizontal HUD offset from the screen center.");
        public readonly RangedValue<float> OffsetY = new(24f, -2000f, 2000f, "px", "Vertical HUD offset from the top of the screen.");

        public override void Initialize()
        {
            OffsetX.OnChanged(_ => ApplySettings());
            OffsetY.OnChanged(_ => ApplySettings());
            ApplySettings();
        }

        public override void Enable()
        {
            TargetHud.EnsureCreated();
            CombatManager.TargetChanged += OnTargetChanged;
            TargetHud.Target = CombatManager.CurrentTarget;
            ApplySettings();
            TargetHud.Visible = true;
        }

        public override void Disable()
        {
            CombatManager.TargetChanged -= OnTargetChanged;
            TargetHud.Visible = false;
            TargetHud.Target = null;
        }

        private void ApplySettings()
        {
            TargetHud.OffsetX = OffsetX.Get();
            TargetHud.OffsetY = OffsetY.Get();
        }

        private static void OnTargetChanged(object sender, TargetChangedEventArgs eventArgs)
        {
            TargetHud.Target = eventArgs.Target;
        }
    }
}
