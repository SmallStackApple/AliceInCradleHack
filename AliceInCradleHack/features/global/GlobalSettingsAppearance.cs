using AliceInCradleHack.config;
using AliceInCradleHack.config.group;
using AliceInCradleHack.module.modules.client.glass;

namespace AliceInCradleHack.features.global
{
    /// <summary>Client-wide drawing preferences shared by ClickGUI and the dynamic island.</summary>
    internal static class GlobalSettingsAppearance
    {
        internal static void Initialize(Config settings)
        {
            if (settings.GetNodeByPath("Appearance") is not ValueGroup appearance)
            {
                appearance = new ValueGroup("Appearance", "ClickGUI and dynamic island appearance.");
                settings.Add(appearance);
            }

            // Add missing values as well as creating a new tree so existing configuration files
            // upgrade in place without losing the user's Style or Quality selection.
            if (appearance.GetNodeByPath("Theme") is not EnumChoiceValue<GuiAppearanceTheme> theme)
                theme = appearance.EnumChoice("Theme", GuiAppearance.Theme,
                    "Dark or Light palette. Applied immediately to ClickGUI and the dynamic island.");
            if (appearance.GetNodeByPath("Style") is not EnumChoiceValue<GuiAppearanceStyle> style)
                style = appearance.EnumChoice("Style", GuiAppearance.Style,
                    "Classic preserves the original layout; LiquidGlass enables the FlClash-style workspace and glass renderer.");
            if (appearance.GetNodeByPath("Quality") is not EnumChoiceValue<LiquidGlassQuality> quality)
                quality = appearance.EnumChoice("Quality", GuiAppearance.Quality,
                    "Standard uses lighter glass optics; Ultra keeps the full optical treatment. Fill, blur, haze, refraction and rim are adjusted below.");
            if (appearance.GetNodeByPath("GlassFill") is not RangedValue<float> fill)
                fill = appearance.Float("GlassFill", GuiAppearance.FillOpacity, 0f, 0.8f, "",
                    "Tint opacity for glass surfaces. Zero is fully transparent; increase for a colored glass tint.");
            if (appearance.GetNodeByPath("GlassBlur") is not RangedValue<float> blur)
                blur = appearance.Float("GlassBlur", GuiAppearance.Blur, 0f, 18f, "px",
                    "Backdrop blur. Zero leaves the game image sharp behind the glass.");
            if (appearance.GetNodeByPath("GlassRefraction") is not RangedValue<float> refraction)
                refraction = appearance.Float("GlassRefraction", GuiAppearance.Refraction, 0f, 60f, "px",
                    "Distortion of the image seen through glass. Zero is undistorted and clear.");
            if (appearance.GetNodeByPath("GlassHaze") is not RangedValue<float> haze)
                haze = appearance.Float("GlassHaze", GuiAppearance.Haze, 0f, 1f, "",
                    "Frosted haze blend. Zero is clear; higher values diffuse the backdrop.");
            if (appearance.GetNodeByPath("GlassRim") is not RangedValue<float> rim)
                rim = appearance.Float("GlassRim", GuiAppearance.Rim, 0f, 0.8f, "",
                    "Brightness of the thin glass edge highlight.");

            theme.OnChanged(value => GuiAppearance.Theme = value);
            style.OnChanged(value => GuiAppearance.Style = value);
            quality.OnChanged(value => GuiAppearance.Quality = value);
            fill.OnChanged(value => GuiAppearance.FillOpacity = value);
            blur.OnChanged(value => GuiAppearance.Blur = value);
            refraction.OnChanged(value => GuiAppearance.Refraction = value);
            haze.OnChanged(value => GuiAppearance.Haze = value);
            rim.OnChanged(value => GuiAppearance.Rim = value);
            GuiAppearance.Theme = theme.Get();
            GuiAppearance.Style = style.Get();
            GuiAppearance.Quality = quality.Get();
            GuiAppearance.FillOpacity = fill.Get();
            GuiAppearance.Blur = blur.Get();
            GuiAppearance.Refraction = refraction.Get();
            GuiAppearance.Haze = haze.Get();
            GuiAppearance.Rim = rim.Get();
        }
    }
}
