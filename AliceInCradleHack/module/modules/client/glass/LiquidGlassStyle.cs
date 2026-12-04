using UnityEngine;

namespace AliceInCradleHack.module.modules.client.glass
{
    /// <summary>
    /// Immutable optical description based on FlClash/prism_ui's LiquidGlassStyle.
    /// Keeping this independent from the renderer allows layout and interaction work to proceed
    /// before the Unity shader bundle is built.
    /// </summary>
    public sealed class LiquidGlassStyle
    {
        public static readonly LiquidGlassStyle Regular = new(
            Color.clear,
            contrast: 0f,
            blur: 0f,
            refraction: 0f,
            saturation: 1f,
            rim: 0.14f,
            rimWidth: 1.2f,
            rimTail: 0.17f,
            rimFocus: 1f,
            rimAdded: 0.12f,
            hairlineSide: 0.75f);

        public static readonly LiquidGlassStyle Pill = new(
            Color.clear,
            contrast: 0f,
            blur: 0f,
            refraction: 0f,
            haze: 0f,
            hazeBlur: 0f,
            saturation: 1f,
            rim: 0.14f);

        public static readonly LiquidGlassStyle Menu = new(
            Color.clear,
            contrast: 0f,
            blur: 0f,
            refraction: 0f,
            saturation: 1f,
            brightness: 1f,
            rim: 0f);

        public static readonly LiquidGlassStyle EditMenu = new(
            Color.clear,
            contrast: 0f,
            blur: 0f,
            refraction: 0f,
            haze: 0f,
            hazeBlur: 0f,
            saturation: 1f,
            brightness: 1f,
            rim: 0.14f,
            rimWidth: 1.2f,
            rimTail: 0.17f,
            rimFocus: 1f,
            rimAdded: 0.12f,
            hairlineSide: 0.75f);

        public static readonly LiquidGlassStyle Lens = new(
            Color.clear,
            blur: 0f,
            refraction: -4.3f,
            bevel: 5.5f,
            saturation: 1f,
            brightness: 1.33f,
            rim: 0.3f,
            rimWidth: 1.1f,
            endShade: 0.045f,
            dispersion: 6.5f,
            rimBlur: 1.5f,
            hairline: 0.42f);

        public static readonly LiquidGlassStyle LensContent = new(
            Color.clear,
            blur: 0f,
            refraction: 14f,
            bevel: 11.2f,
            saturation: 1f,
            brightness: 1.33f,
            rim: 0f,
            dispersion: 3.6f,
            rimBlur: 2.5f);

        public LiquidGlassStyle(
            Color tint,
            float contrast = 0f,
            float blur = 2.5f,
            float haze = 0f,
            float hazeBlur = 0f,
            float refraction = 60f,
            float bevel = 20f,
            float saturation = 1.5f,
            float brightness = 1f,
            float rim = 0.6f,
            float rimWidth = 1.3f,
            float rimTail = 0f,
            float rimFocus = 0f,
            float rimAdded = 0f,
            float endShade = 0f,
            float dispersion = 0f,
            float rimBlur = 0f,
            float hairline = 0f,
            float hairlineSide = -1f)
        {
            Tint = tint;
            Contrast = contrast;
            Blur = blur;
            Haze = haze;
            HazeBlur = hazeBlur;
            Refraction = refraction;
            Bevel = bevel;
            Saturation = saturation;
            Brightness = brightness;
            Rim = rim;
            RimWidth = rimWidth;
            RimTail = rimTail;
            RimFocus = rimFocus;
            RimAdded = rimAdded;
            EndShade = endShade;
            Dispersion = dispersion;
            RimBlur = rimBlur;
            Hairline = hairline;
            HairlineSide = hairlineSide < 0f ? hairline : hairlineSide;
        }

        public Color Tint { get; }
        public float Contrast { get; }
        public float Blur { get; }
        public float Haze { get; }
        public float HazeBlur { get; }
        public float Refraction { get; }
        public float Bevel { get; }
        public float Saturation { get; }
        public float Brightness { get; }
        public float Rim { get; }
        public float RimWidth { get; }
        public float RimTail { get; }
        public float RimFocus { get; }
        public float RimAdded { get; }
        public float EndShade { get; }
        public float Dispersion { get; }
        public float RimBlur { get; }
        public float Hairline { get; }
        public float HairlineSide { get; }

        public static LiquidGlassStyle Banner(Color? fill = null)
        {
            var regular = Regular;
            return new LiquidGlassStyle(
                Color.clear,
                blur: 0f,
                refraction: 0f,
                haze: 0f,
                hazeBlur: 0f,
                saturation: 1f,
                rim: 0.12f,
                rimWidth: regular.RimWidth,
                rimTail: regular.RimTail,
                rimFocus: regular.RimFocus,
                rimAdded: 0.1f,
                hairline: 0.12f,
                hairlineSide: regular.HairlineSide);
        }

        public static LiquidGlassStyle Tinted(Color color)
        {
            return new LiquidGlassStyle(
                new Color(color.r, color.g, color.b, 0.82f),
                saturation: 1.2f,
                rim: 0.14f,
                rimWidth: 1.2f,
                rimTail: 0.17f,
                rimFocus: 1f,
                rimAdded: 0.38f,
                hairlineSide: 0.73f);
        }

        public LiquidGlassStyle WithTint(Color tint)
        {
            return Copy(tint: tint);
        }

        /// <summary>
        /// Applies FlClash's light-glass optics without replacing role-specific refraction.
        /// Dark values remain untouched; light surfaces use a bright tint, positive contrast
        /// and a slightly quieter saturation so dark text stays legible over busy scenes.
        /// </summary>
        public LiquidGlassStyle Themed(bool light)
        {
            if (!light) return this;
            float lightSaturation = Saturation > 2.5f ? 2.08f : Saturation;
            return new LiquidGlassStyle(
                Tint,
                Contrast < 0f ? -Contrast : Contrast,
                Blur,
                Haze,
                HazeBlur,
                Refraction,
                Bevel,
                lightSaturation,
                Brightness,
                Rim,
                RimWidth,
                RimTail,
                RimFocus,
                RimAdded,
                EndShade,
                Dispersion,
                RimBlur,
                Mathf.Max(Hairline, 0.18f),
                Mathf.Max(HairlineSide, 0.28f));
        }

        public LiquidGlassStyle WithOptics(float? blur = null, float? refraction = null,
            float? bevel = null, float? saturation = null, float? brightness = null)
        {
            return Copy(blur: blur, refraction: refraction, bevel: bevel,
                saturation: saturation, brightness: brightness);
        }

        /// <summary>Applies the user's global glass material controls to a surface.</summary>
        public LiquidGlassStyle WithAppearance(Color fill, float fillOpacity, float blur,
            float haze, float refraction, float rim)
        {
            return new LiquidGlassStyle(
                new Color(fill.r, fill.g, fill.b, Mathf.Clamp01(fillOpacity)),
                0f,
                Mathf.Max(0f, blur),
                Mathf.Clamp01(haze),
                HazeBlur,
                Mathf.Max(0f, refraction),
                Bevel,
                1f,
                Brightness,
                Mathf.Clamp(rim, 0f, 1f),
                RimWidth,
                RimTail,
                RimFocus,
                RimAdded,
                EndShade,
                Dispersion,
                RimBlur,
                Hairline * Mathf.Clamp01(rim / 0.14f),
                HairlineSide * Mathf.Clamp01(rim / 0.14f));
        }

        /// <summary>Materializes glass through its optics rather than only fading its color.</summary>
        public LiquidGlassStyle Scale(float amount)
        {
            amount = Mathf.Clamp01(amount);
            return new LiquidGlassStyle(
                new Color(Tint.r, Tint.g, Tint.b, Tint.a * amount),
                Contrast * amount,
                Blur * amount,
                Haze * amount,
                HazeBlur,
                Refraction * amount,
                Bevel,
                1f + (Saturation - 1f) * amount,
                1f + (Brightness - 1f) * amount,
                Rim * amount,
                RimWidth,
                RimTail,
                RimFocus,
                RimAdded,
                EndShade * amount,
                Dispersion * amount,
                RimBlur * amount,
                Hairline * amount,
                HairlineSide * amount);
        }

        public LiquidGlassStyle Standard()
        {
            if (Haze == 0f && Dispersion == 0f) return this;
            return new LiquidGlassStyle(
                Tint,
                Contrast,
                Haze > 0f ? HazeBlur : Blur,
                0f,
                0f,
                Refraction,
                Bevel,
                Saturation,
                Brightness,
                Rim,
                RimWidth,
                RimTail,
                RimFocus,
                RimAdded,
                EndShade,
                0f,
                RimBlur,
                Hairline,
                HairlineSide);
        }

        private LiquidGlassStyle Copy(Color? tint = null, float? blur = null,
            float? refraction = null, float? bevel = null, float? saturation = null,
            float? brightness = null)
        {
            return new LiquidGlassStyle(
                tint ?? Tint,
                Contrast,
                blur ?? Blur,
                Haze,
                HazeBlur,
                refraction ?? Refraction,
                bevel ?? Bevel,
                saturation ?? Saturation,
                brightness ?? Brightness,
                Rim,
                RimWidth,
                RimTail,
                RimFocus,
                RimAdded,
                EndShade,
                Dispersion,
                RimBlur,
                Hairline,
                HairlineSide);
        }
    }
}
