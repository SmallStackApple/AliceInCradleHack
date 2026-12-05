using UnityEngine;

namespace AliceInCradleHack.module.modules.client.glass
{
    public enum GuiAppearanceStyle
    {
        Classic,
        LiquidGlass
    }

    public enum GuiAppearanceTheme
    {
        Dark,
        Light
    }

    public enum LiquidGlassQuality
    {
        Standard,
        Ultra
    }

    public enum GlassSurfaceRole
    {
        Panel,
        HeaderButton,
        Category,
        Module,
        Drawer,
        CloseButton,
        ScrollTrack,
        ScrollThumb,
        SettingRow,
        SliderTrack,
        SliderFill,
        SliderKnob,
        Input,
        Swatch,
        Selector,
        Option,
        GroupHeader,
        Island,
        Notification,
        HintBar,
        ToggleTrack,
        ToggleKnob
    }

    /// <summary>Interaction values are normalized so the renderer can share them with every control.</summary>
    public struct LiquidGlassInteraction
    {
        public float Hover;
        public float Press;
        public bool Selected;
        public bool Enabled;
        public bool Focused;
        public bool Dragging;
        public Vector2 GlowCenter;

        // Optional FlClash-style glow state. A positive reach selects these values
        // instead of the renderer's smaller generic control glow.
        public float Glow;
        public float GlowSpread;
        public float GlowReach;

        public static LiquidGlassInteraction Basic(float hover = 0f, bool selected = false, bool enabled = false)
        {
            return new LiquidGlassInteraction
            {
                Hover = hover,
                Selected = selected,
                Enabled = enabled
            };
        }
    }

    public static class GuiAppearance
    {
        public static GuiAppearanceStyle Style { get; set; } = GuiAppearanceStyle.LiquidGlass;

        public static GuiAppearanceTheme Theme { get; set; } = GuiAppearanceTheme.Dark;

        public static LiquidGlassQuality Quality { get; set; } = LiquidGlassQuality.Ultra;

        /// <summary>Glass fill opacity for surfaces, from fully clear to strongly tinted.</summary>
        public static float FillOpacity { get; set; } = 0f;

        /// <summary>Backdrop blur radius. Zero keeps the game image sharp and fully visible.</summary>
        public static float Blur { get; set; } = 0f;

        /// <summary>Glass distortion amount; zero disables refraction.</summary>
        public static float Refraction { get; set; } = 0f;

        /// <summary>Frosted haze blend, from clear to diffuse.</summary>
        public static float Haze { get; set; } = 0f;

        /// <summary>Strength of the glass edge highlight.</summary>
        public static float Rim { get; set; } = 0.14f;

        public static bool IsLight => Theme == GuiAppearanceTheme.Light;

        /// <summary>
        /// Transparent glass exposes the busy game scene beneath the GUI, so light-theme ink
        /// needs to switch to a bright foreground until the user adds enough surface fill.
        /// </summary>
        public static bool UsesTransparentGlassText =>
            Style == GuiAppearanceStyle.LiquidGlass && FillOpacity < 0.25f;

        /// <summary>
        /// The renderer may be unavailable while its shader bundle is not installed. In that case
        /// every drawing entry point deliberately falls back to the original Classic implementation.
        /// </summary>
        public static bool UseLiquidGlass =>
            Style == GuiAppearanceStyle.LiquidGlass && LiquidGlassRenderer.IsAvailable;
    }
}
