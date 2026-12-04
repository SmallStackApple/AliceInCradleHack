using AliceInCradleHack.utils.client;
using System;
using System.IO;
using System.Linq;
using UnityEngine;

namespace AliceInCradleHack.module.modules.client.glass
{
    /// <summary>Draws FlClash-style glass surfaces from the shared URP scene capture.</summary>
    public static class LiquidGlassRenderer
    {
        private const string BundleResourceSuffix = "liquidglass.bundle";
        private const string GlassShaderName = "AliceInCradleHack/LiquidGlass";
        private const string BlurShaderName = "AliceInCradleHack/LiquidGlassBlur";
        private static bool _initialized;
        private static AssetBundle _bundle;
        private static Material _material;
        private static Material _blurMaterial;

        internal static Material BlurMaterial => _blurMaterial;

        public static bool IsAvailable
        {
            get
            {
                EnsureInitialized();
                return _material != null && _blurMaterial != null;
            }
        }

        public static bool DrawShadow(Rect rect, int radius, float opacity)
        {
            if (!CanDraw()) return false;
            if (Event.current == null || Event.current.type != EventType.Repaint) return true;

            const float reach = 30f;
            var drawRect = new Rect(rect.x - reach, rect.y - reach,
                rect.width + reach * 2f, rect.height + reach * 2f);
            SetGeometry(rect, drawRect, radius, LiquidGlassStyle.Regular,
                LiquidGlassInteraction.Basic(), 1f, null);
            _material.SetFloat("_GlassOpacity", Mathf.Clamp01(opacity) * GUI.color.a);
            // Graphics.DrawTexture inherits the active IMGUI group transform in the game's
            // runtime. Keep local coordinates for geometry; SetGeometry separately converts
            // the backdrop mapping uniforms to screen space.
            Graphics.DrawTexture(drawRect, Texture2D.whiteTexture, _material, 0);
            return true;
        }

        public static bool Draw(Rect rect, int radius, LiquidGlassStyle style,
            LiquidGlassInteraction interaction, float opacity = 1f, Rect? clipRect = null,
            float layerOpacity = 1f)
        {
            if (!CanDraw()) return false;
            if (Event.current == null || Event.current.type != EventType.Repaint) return true;
            if (rect.width <= 0f || rect.height <= 0f || opacity <= 0f) return true;

            var screenRect = GUIUtility.GUIToScreenRect(rect);
            var screenClip = clipRect ?? new Rect(0f, 0f, Screen.width, Screen.height);
            if (!screenRect.Overlaps(screenClip)) return true;

            if (interaction.GlowCenter == Vector2.zero)
            {
                interaction.GlowCenter = Event.current != null
                    ? Event.current.mousePosition - rect.position
                    : rect.center;
            }
            SetGeometry(rect, rect, radius, style, interaction, layerOpacity, clipRect);
            _material.SetFloat("_GlassOpacity", Mathf.Clamp01(opacity) * GUI.color.a);
            Graphics.DrawTexture(rect, Texture2D.whiteTexture, _material, 1);
            return true;
        }

        public static LiquidGlassStyle StyleForRole(GlassSurfaceRole role, Color background,
            Color? accent, LiquidGlassInteraction interaction)
        {
            LiquidGlassStyle style;
            switch (role)
            {
                case GlassSurfaceRole.Panel:
                    style = LiquidGlassStyle.Regular;
                    break;
                case GlassSurfaceRole.Drawer:
                    style = LiquidGlassStyle.Menu;
                    break;
                case GlassSurfaceRole.Island:
                case GlassSurfaceRole.HintBar:
                    style = LiquidGlassStyle.Pill;
                    break;
                case GlassSurfaceRole.Notification:
                    style = LiquidGlassStyle.Banner(background);
                    break;
                case GlassSurfaceRole.Module:
                    style = LiquidGlassStyle.Regular
                        .WithOptics(refraction: 24f, bevel: 12f, saturation: 1.12f,
                            brightness: 1f);
                    break;
                case GlassSurfaceRole.SliderKnob:
                case GlassSurfaceRole.ToggleKnob:
                    style = LiquidGlassStyle.Lens;
                    break;
                case GlassSurfaceRole.Swatch:
                    style = accent.HasValue
                        ? LiquidGlassStyle.LensContent.WithOptics(blur: 0f,
                            refraction: 14f, bevel: 8f, saturation: 1.1f)
                        : LiquidGlassStyle.LensContent;
                    break;
                case GlassSurfaceRole.SliderFill:
                    style = LiquidGlassStyle.Regular;
                    break;
                case GlassSurfaceRole.ToggleTrack:
                    style = LiquidGlassStyle.Pill;
                    break;
                case GlassSurfaceRole.HeaderButton:
                case GlassSurfaceRole.CloseButton:
                case GlassSurfaceRole.Selector:
                    style = LiquidGlassStyle.Pill;
                    break;
                case GlassSurfaceRole.ScrollTrack:
                case GlassSurfaceRole.SliderTrack:
                    style = LiquidGlassStyle.Regular
                        .WithOptics(blur: 0f, refraction: 0f, bevel: 4f, saturation: 1.1f);
                    break;
                case GlassSurfaceRole.ScrollThumb:
                    style = LiquidGlassStyle.LensContent;
                    break;
                case GlassSurfaceRole.Input:
                    style = LiquidGlassStyle.EditMenu;
                    break;
                default:
                    style = LiquidGlassStyle.Regular;
                    break;
            }

            style = style.Themed(GuiAppearance.IsLight);
            if (GuiAppearance.Quality == LiquidGlassQuality.Standard)
                style = style.Standard();
            if (role is not (GlassSurfaceRole.SliderKnob or GlassSurfaceRole.ToggleKnob or
                GlassSurfaceRole.ScrollThumb or GlassSurfaceRole.Swatch))
            {
                var fill = role == GlassSurfaceRole.SliderFill && accent.HasValue
                    ? accent.Value
                    : background;
                style = style.WithAppearance(fill, GuiAppearance.FillOpacity, GuiAppearance.Blur,
                    GuiAppearance.Haze, GuiAppearance.Refraction, GuiAppearance.Rim);
            }
            return style;
        }

        internal static float LayerOpacity(GlassSurfaceRole role)
        {
            switch (role)
            {
                case GlassSurfaceRole.SliderKnob:
                case GlassSurfaceRole.ToggleKnob:
                    return 0.82f;
                default:
                    return 1f;
            }
        }

        private static bool CanDraw() => IsAvailable && LiquidGlassCapture.HasCurrentFrame;

        private static void SetGeometry(Rect rect, Rect drawRect, int radius,
            LiquidGlassStyle style, LiquidGlassInteraction interaction, float layerOpacity,
            Rect? clipRect)
        {
            var screenRect = GUIUtility.GUIToScreenRect(rect);
            var screenDrawRect = GUIUtility.GUIToScreenRect(drawRect);
            var screenClip = clipRect ?? new Rect(0f, 0f, Screen.width, Screen.height);

            _material.SetTexture("_GlassBackdrop", LiquidGlassCapture.Scene);
            _material.SetTexture("_GlassBlur", LiquidGlassCapture.Blur);
            _material.SetTexture("_GlassHaze", LiquidGlassCapture.Haze);
            _material.SetColor("_GlassTint", style.Tint);
            _material.SetVector("_GlassRect", new Vector4(screenRect.x, screenRect.y,
                screenRect.width, screenRect.height));
            _material.SetVector("_GlassDrawRect", new Vector4(screenDrawRect.x, screenDrawRect.y,
                screenDrawRect.width, screenDrawRect.height));
            _material.SetVector("_GlassClip", new Vector4(screenClip.x, screenClip.y,
                screenClip.xMax, screenClip.yMax));
            _material.SetVector("_GlassScreen", new Vector2(Screen.width, Screen.height));
            _material.SetVector("_GlassShape", new Vector4(rect.width, rect.height,
                style.Bevel, style.Blur));
            _material.SetFloat("_GlassRadius", Mathf.Min(radius, rect.height * 0.5f, rect.width * 0.5f));
            _material.SetVector("_GlassOptics", new Vector3(style.Refraction,
                style.Saturation, style.Brightness));
            _material.SetVector("_GlassLight", new Vector3(style.Rim,
                style.RimWidth, style.EndShade));
            _material.SetVector("_GlassEdge", new Vector3(style.Hairline,
                style.Dispersion, style.RimBlur));
            _material.SetVector("_GlassRim", new Vector4(style.RimTail,
                style.RimFocus, style.RimAdded, style.HairlineSide));
            _material.SetVector("_GlassHazeOptics", new Vector3(style.Haze,
                style.HazeBlur, style.Contrast));
            _material.SetVector("_GlassInteraction", new Vector4(interaction.Hover,
                interaction.Press, interaction.Selected ? 1f : 0f,
                interaction.Focused || interaction.Dragging ? 1f : 0f));
            bool touchGlow = interaction.GlowReach > 0f;
            float glow = touchGlow
                ? 0.06f * interaction.Glow * interaction.Glow
                : interaction.Press * 0.06f + interaction.Hover * 0.015f;
            float glowReach = touchGlow
                ? interaction.GlowReach * (1f + 3f * interaction.GlowSpread)
                : rect.height / 1.4142135f;
            _material.SetVector("_GlassGlow", new Vector4(interaction.GlowCenter.x,
                interaction.GlowCenter.y, glow, glowReach));
            _material.SetFloat("_GlassGlowWash", touchGlow ? 0.7f : 0.08f);
            _material.SetFloat("_GlassLayerOpacity", Mathf.Clamp01(layerOpacity));
        }

        private static Color Alpha(Color color, float alpha) =>
            new(color.r, color.g, color.b, Mathf.Clamp01(alpha));

        private static void EnsureInitialized()
        {
            if (_initialized) return;
            _initialized = true;

            try
            {
                var assembly = typeof(LiquidGlassRenderer).Assembly;
                string resourceName = assembly.GetManifestResourceNames().FirstOrDefault(name =>
                    name.EndsWith(BundleResourceSuffix, StringComparison.OrdinalIgnoreCase));
                if (resourceName == null) return;

                using var stream = assembly.GetManifestResourceStream(resourceName);
                if (stream == null) return;
                using var memory = new MemoryStream();
                stream.CopyTo(memory);
                _bundle = AssetBundle.LoadFromMemory(memory.ToArray());
                if (_bundle == null) throw new InvalidOperationException("AssetBundle.LoadFromMemory returned null");

                var shaders = _bundle.LoadAllAssets(typeof(Shader)).OfType<Shader>().ToArray();
                var glass = shaders.FirstOrDefault(shader => shader.name == GlassShaderName);
                var blur = shaders.FirstOrDefault(shader => shader.name == BlurShaderName);
                if (glass == null || blur == null)
                    throw new InvalidOperationException("The bundle does not contain both liquid glass Shaders");
                if (!glass.isSupported || !blur.isSupported)
                    throw new InvalidOperationException("The liquid glass Shaders are not supported");

                _material = new Material(glass) { hideFlags = HideFlags.HideAndDontSave };
                _blurMaterial = new Material(blur) { hideFlags = HideFlags.HideAndDontSave };
                Log.Info("Liquid glass shaders loaded.");
            }
            catch (Exception ex)
            {
                _material = null;
                _blurMaterial = null;
                Log.Warn($"Liquid glass is unavailable; using Classic rendering: {ex.Message}");
            }
        }
    }
}
