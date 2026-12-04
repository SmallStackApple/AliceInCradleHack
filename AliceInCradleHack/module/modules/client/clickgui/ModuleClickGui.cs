using AliceInCradleHack.config;

namespace AliceInCradleHack.module.modules.client.clickgui
{
    public class ModuleClickGui : Module
    {
        public ModuleClickGui() : base("ClickGui", "Island-style ClickGUI. Left-click a module to toggle it, right-click for its settings.", "Client")
        {
            Keybind.Set("RightShift");
        }

        public readonly RangedValue<float> ListWidthPercent = new(56f, 40f, 85f, "%", "ClickGUI preferred width as a percentage of the screen width. The layout clamps this to a spacious, readable range.");
        public readonly RangedValue<float> SettingsWidthPercent = new(36f, 25f, 45f, "%", "Preferred settings drawer width as a percentage of the ClickGUI width.");
        public readonly RangedValue<float> MaxHeightPercent = new(68f, 40f, 90f, "%", "Maximum panel height as a percentage of the screen height.");

        public override void Initialize()
        {
            ListWidthPercent.OnChanged(_ => ApplySettings());
            SettingsWidthPercent.OnChanged(_ => ApplySettings());
            MaxHeightPercent.OnChanged(_ => ApplySettings());
            ApplySettings();
        }

        public override void Enable()
        {
            ClickGui.Instance.Open();
        }

        public override void Disable()
        {
            ClickGui.Instance.Close();
        }

        private void ApplySettings()
        {
            ClickGui.Instance.ListWidthPercent = ListWidthPercent.Get();
            ClickGui.Instance.SettingsWidthPercent = SettingsWidthPercent.Get();
            ClickGui.Instance.MaxHeightPercent = MaxHeightPercent.Get();
        }
    }
}
