using AliceInCradleHack.module.modules.client.glass;
using System.Collections.Generic;
using UnityEngine;

namespace AliceInCradleHack.module.modules.client.island
{
    public static class ImGuiRenderUtil
    {
        public static float BackgroundOpacity { get; set; } = 0.16f;

        private static Color _backgroundColor = Color.black;
        private static Color _textColor = Color.white;
        private static Color _subTextColor = new Color(0.9f, 0.92f, 0.95f);
        private static float _islandHover;
        private static float _islandPress;
        private static float _lastIslandFrame;

        public static Color BackgroundColor
        {
            get => GuiAppearance.IsLight ? new Color(0.992f, 0.992f, 0.992f) : _backgroundColor;
            set => _backgroundColor = value;
        }

        public static Color TextColor
        {
            get => GuiAppearance.IsLight
                ? GuiAppearance.UsesTransparentGlassText ? new Color(0.97f, 0.98f, 1f) : new Color(0.10f, 0.11f, 0.13f)
                : _textColor;
            set => _textColor = value;
        }

        public static Color SubTextColor
        {
            get => GuiAppearance.IsLight
                ? GuiAppearance.UsesTransparentGlassText ? new Color(0.84f, 0.88f, 0.93f) : new Color(0.25f, 0.27f, 0.31f)
                : GuiAppearance.UsesTransparentGlassText ? Color.Lerp(_subTextColor, Color.white, 0.35f) : _subTextColor;
            set => _subTextColor = value;
        }

        public static float FontSize { get; set; } = 14f;

        public static float SubFontSize { get; set; } = 10.5f;

        public static float TitleSubtitleSpacing { get; set; } = 0f;

        public static float ClientNameFontSize { get; set; } = 14f;

        private static readonly Dictionary<int, GUIStyle> _backgroundStyles = new();
        private static GUIStyle _labelStyle;
        private static GUIStyle _subLabelStyle;

        /// <summary>Screen-space clip used by immediate glass draws inside IMGUI groups.</summary>
        public static Rect? GlassClip { get; private set; }

        public static Rect? PushGlassClip(Rect viewport)
        {
            var previous = GlassClip;
            var current = GUIUtility.GUIToScreenRect(viewport);
            if (previous.HasValue)
            {
                float left = Mathf.Max(previous.Value.xMin, current.xMin);
                float top = Mathf.Max(previous.Value.yMin, current.yMin);
                float right = Mathf.Min(previous.Value.xMax, current.xMax);
                float bottom = Mathf.Min(previous.Value.yMax, current.yMax);
                current = new Rect(left, top, Mathf.Max(0f, right - left), Mathf.Max(0f, bottom - top));
            }
            GlassClip = current;
            return previous;
        }

        public static void PopGlassClip(Rect? previous) => GlassClip = previous;

        private static GUIStyle BackgroundStyle(int radius)
        {
            radius = Mathf.Max(1, radius);
            if (!_backgroundStyles.TryGetValue(radius, out var style))
            {
                // Leave a two-pixel center strip for Unity's 9-slice renderer. Without it,
                // the top and bottom border meet exactly and small capsules can show a seam.
                var texture = CreateRoundedRectTexture(radius * 4 + 2, radius * 2 + 2, radius);
                style = new GUIStyle
                {
                    border = new RectOffset(radius, radius, radius, radius),
                    normal = { background = texture }
                };
                _backgroundStyles[radius] = style;
            }
            return style;
        }

        private static GUIStyle LabelStyle => LabelStyleFor(FontSize);

        private static GUIStyle LabelStyleFor(float fontSize)
        {
            if (_labelStyle == null)
            {
                _labelStyle = new GUIStyle
                {
                    alignment = TextAnchor.MiddleCenter,
                    richText = true,
                    wordWrap = false
                };
            }
            _labelStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(fontSize));
            _labelStyle.normal.textColor = TextColor;
            return _labelStyle;
        }

        private static GUIStyle SubLabelStyle
        {
            get
            {
                if (_subLabelStyle == null)
                {
                    _subLabelStyle = new GUIStyle
                    {
                        alignment = TextAnchor.MiddleCenter,
                        richText = true,
                        wordWrap = false
                    };
                }
                _subLabelStyle.fontSize = Mathf.Max(6, Mathf.RoundToInt(SubFontSize));
                _subLabelStyle.normal.textColor = SubTextColor;
                return _subLabelStyle;
            }
        }

        public static void DrawBackground(Rect rect)
        {
            int radius = Mathf.Max(1, Mathf.RoundToInt(rect.height / 2f));
            if (GuiAppearance.UseLiquidGlass)
            {
                var e = Event.current;
                bool hovered = e != null && rect.Contains(e.mousePosition);
                bool pressed = hovered && UnityEngine.Input.GetMouseButton(0);
                float now = Time.realtimeSinceStartup;
                float dt = _lastIslandFrame <= 0f ? 0.016f : Mathf.Clamp(now - _lastIslandFrame, 0f, 0.05f);
                _lastIslandFrame = now;
                _islandHover = Mathf.MoveTowards(_islandHover, hovered ? 1f : 0f, dt * 8f);
                _islandPress = Mathf.MoveTowards(_islandPress, pressed ? 1f : 0f,
                    dt * (pressed ? 10f : 3f));
                var interaction = LiquidGlassInteraction.Basic(_islandHover);
                interaction.Press = _islandPress;
                interaction.GlowCenter = hovered && e != null
                    ? e.mousePosition - rect.position
                    : rect.center;
                LiquidGlassRenderer.DrawShadow(rect, radius, GuiAppearance.IsLight ? 0.12f : 0.2f);
                var style = LiquidGlassRenderer.StyleForRole(GlassSurfaceRole.Island,
                    BackgroundColor, null, interaction);
                if (LiquidGlassRenderer.Draw(rect, radius, style, interaction,
                    Mathf.Clamp01(0.5f + BackgroundOpacity * 2f))) return;
            }

            var previous = GUI.color;
            var color = BackgroundColor;
            GUI.color = new Color(color.r, color.g, color.b, color.a * Mathf.Clamp01(BackgroundOpacity));
            GUI.Box(rect, GUIContent.none, BackgroundStyle(radius));
            GUI.color = previous;
        }

        /// <summary>
        /// Draws a solid-tinted rounded rect using the shared rounded texture cache.
        /// </summary>
        public static void DrawRoundedRect(Rect rect, Color color, int radius = -1)
        {
            var previous = GUI.color;
            GUI.color = color;
            if (radius < 0) radius = Mathf.Max(1, Mathf.RoundToInt(rect.height / 2f));
            GUI.Box(rect, GUIContent.none, BackgroundStyle(radius));
            GUI.color = previous;
        }

        /// <summary>
        /// Draws a control surface using the selected appearance. The Classic branch is kept
        /// intact and is also the fallback when the optional glass shader cannot be loaded.
        /// </summary>
        public static void DrawSurface(Rect rect, Color classicColor, int radius,
            GlassSurfaceRole role, LiquidGlassInteraction interaction = default,
            Color? accent = null, Rect? clipRect = null)
        {
            if (GuiAppearance.UseLiquidGlass)
            {
                if (role == GlassSurfaceRole.Panel || role == GlassSurfaceRole.Drawer ||
                    role == GlassSurfaceRole.HintBar)
                    LiquidGlassRenderer.DrawShadow(rect, radius,
                        GuiAppearance.IsLight
                            ? role == GlassSurfaceRole.Panel ? 0.035f : 0.03f
                            : role == GlassSurfaceRole.Panel ? 0.05f : 0.04f);
                var style = LiquidGlassRenderer.StyleForRole(role, BackgroundColor,
                    accent, interaction);
                if (LiquidGlassRenderer.Draw(rect, radius, style, interaction,
                    clipRect: clipRect ?? GlassClip, layerOpacity: LiquidGlassRenderer.LayerOpacity(role))) return;
            }
            if (GuiAppearance.IsLight && role != GlassSurfaceRole.Panel &&
                role != GlassSurfaceRole.Drawer && role != GlassSurfaceRole.HintBar &&
                role != GlassSurfaceRole.Swatch && role != GlassSurfaceRole.SliderFill &&
                role != GlassSurfaceRole.SliderKnob && classicColor.r > 0.8f &&
                classicColor.g > 0.8f && classicColor.b > 0.8f)
            {
                classicColor = new Color(0.08f, 0.10f, 0.13f, classicColor.a * 0.72f);
            }
            DrawRoundedRect(rect, classicColor, radius);
        }

        /// <summary>
        /// Draws an animated capsule switch. <paramref name="amount"/> is 0 for off and 1 for on.
        /// </summary>
        public static void DrawToggle(Rect capsule, float amount, Color accent) =>
            DrawToggle(capsule, amount, accent, LiquidGlassInteraction.Basic(enabled: amount > 0.5f));

        /// <summary>
        /// FlClash/M3 geometry: a 52x32 track and a 24px thumb at the default size.
        /// Pressing widens and lifts the thumb while the optical lens remains clipped to the track.
        /// </summary>
        public static void DrawToggle(Rect capsule, float amount, Color accent,
            LiquidGlassInteraction interaction)
        {
            amount = Mathf.Clamp(amount, -0.06f, 1.06f);
            float opticalAmount = Mathf.Clamp01(amount);
            interaction.Enabled = opticalAmount > 0.5f;
            float margin = Mathf.Max(2f, capsule.height * 0.125f);
            float knobSize = Mathf.Max(1f, capsule.height - margin * 2f);
            float press = Mathf.Clamp01(interaction.Press);
            float knobWidth = knobSize + press * Mathf.Min(7f, capsule.width * 0.14f);
            float knobHeight = knobSize + press * 2f;
            float left = capsule.x + margin;
            float right = capsule.xMax - margin - knobWidth;
            float knobX = Mathf.Lerp(left, right, amount);
            var knobRect = new Rect(knobX,
                capsule.center.y - knobHeight * 0.5f - press, knobWidth, knobHeight);

            if (GuiAppearance.UseLiquidGlass)
            {
                // Keep a quiet track visible even in fully-transparent glass mode; the
                // configured fill/blur/haze controls still govern its material.
                var offTint = GuiAppearance.IsLight
                    ? new Color(0.30f, 0.35f, 0.42f)
                    : new Color(0.62f, 0.70f, 0.80f);
                var trackColor = Color.Lerp(offTint, accent, opticalAmount);
                float trackFill = Mathf.Max(0.14f, GuiAppearance.FillOpacity);
                var trackStyle = LiquidGlassStyle.Pill.WithTint(Alpha(trackColor, trackFill))
                    .WithOptics(bevel: 8f, saturation: 1.02f)
                    .WithAppearance(trackColor, trackFill, GuiAppearance.Blur,
                        GuiAppearance.Haze, GuiAppearance.Refraction, GuiAppearance.Rim)
                    .Themed(GuiAppearance.IsLight);
                if (LiquidGlassRenderer.Draw(capsule, Mathf.RoundToInt(capsule.height * 0.5f),
                    trackStyle, interaction, clipRect: GlassClip))
                {
                    // A soft tinted thumb with a fine top glint reads as glass without
                    // becoming a chalk-white pill. Press widens and lifts the lens.
                    var thumbColor = Color.Lerp(
                        GuiAppearance.IsLight ? new Color(0.94f, 0.96f, 0.99f) : new Color(0.18f, 0.21f, 0.25f),
                        Color.Lerp(accent, Color.white, 0.18f), opticalAmount);
                    thumbColor.a = 0.88f * GUI.color.a;
                    DrawRoundedRect(knobRect, thumbColor);
                    float glintAlpha = (0.12f + press * 0.12f) * GUI.color.a;
                    var glint = new Color(1f, 1f, 1f, glintAlpha);
                    var glintRect = new Rect(knobRect.x + knobRect.width * 0.28f,
                        knobRect.y + knobRect.height * 0.20f, knobRect.width * 0.44f,
                        Mathf.Max(1f, knobRect.height * 0.08f));
                    DrawRoundedRect(glintRect, glint, 2);
                    if (press > 0.015f || interaction.Dragging)
                    {
                        var knobStyle = LiquidGlassStyle.Lens.Scale(0.38f + press * 0.28f)
                            .WithAppearance(Color.clear, 0f, 0f, 0f, 0f, GuiAppearance.Rim)
                            .Themed(GuiAppearance.IsLight);
                        LiquidGlassRenderer.Draw(knobRect, Mathf.RoundToInt(knobHeight * 0.5f),
                            knobStyle, interaction, clipRect: GlassClip);
                    }
                    return;
                }
            }

            DrawRoundedRect(capsule, Color.Lerp(
                GuiAppearance.IsLight ? new Color(0f, 0f, 0f, 0.14f) : new Color(1f, 1f, 1f, 0.15f),
                new Color(accent.r, accent.g, accent.b, 0.9f), opticalAmount));
            DrawRoundedRect(knobRect, GuiAppearance.IsLight ? Color.white : new Color(0.96f, 0.98f, 1f));
        }

        private static Color Alpha(Color color, float alpha) =>
            new(color.r, color.g, color.b, Mathf.Clamp01(alpha));

        /// <summary>
        /// Returns a cached GUIStyle whose normal background is a rounded rect texture
        /// of the given radius. Clone it if you need per-style customization.
        /// </summary>
        public static GUIStyle GetRoundedStyle(int radius) => BackgroundStyle(radius);

        public static void DrawLabel(Rect rect, string text, float alpha, float titleFontSize = -1f)
        {
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            GUI.Label(rect, text, titleFontSize >= 0f ? LabelStyleFor(titleFontSize) : LabelStyle);
            GUI.color = previous;
        }

        public static void DrawLabel(Rect rect, string title, string subtitle, float alpha, float titleFontSize = -1f)
        {
            if (string.IsNullOrEmpty(subtitle))
            {
                DrawLabel(rect, title, alpha, titleFontSize);
                return;
            }
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            var titleStyle = titleFontSize >= 0f ? LabelStyleFor(titleFontSize) : LabelStyle;
            float titleHeight = titleStyle.CalcSize(new GUIContent(title)).y;
            float subHeight = SubLabelStyle.CalcSize(new GUIContent(subtitle)).y;
            float totalHeight = titleHeight + TitleSubtitleSpacing + subHeight;
            float y = rect.y + (rect.height - totalHeight) / 2f;
            GUI.Label(new Rect(rect.x, y, rect.width, titleHeight), title, titleStyle);
            GUI.Label(new Rect(rect.x, y + titleHeight + TitleSubtitleSpacing, rect.width, subHeight), subtitle, SubLabelStyle);
            GUI.color = previous;
        }

        public static Vector2 MeasureSize(string title, string subtitle, float titleFontSize = -1f)
        {
            var titleStyle = titleFontSize >= 0f ? LabelStyleFor(titleFontSize) : LabelStyle;
            var titleSize = titleStyle.CalcSize(new GUIContent(title));
            if (string.IsNullOrEmpty(subtitle)) return titleSize;
            var subSize = SubLabelStyle.CalcSize(new GUIContent(subtitle));
            return new Vector2(Mathf.Max(titleSize.x, subSize.x), titleSize.y + TitleSubtitleSpacing + subSize.y);
        }

        private static float SeparatorGap => FontSize * 0.6f;

        private static float SeparatorWidth => SubLabelStyle.CalcSize(new GUIContent("|")).x;

        public static Vector2 MeasureSegments(IReadOnlyList<(string Title, string Subtitle)> segments, float titleFontSize = -1f)
        {
            float width = 0f;
            float height = 0f;
            for (int i = 0; i < segments.Count; i++)
            {
                float fontSize = i == 0 && titleFontSize >= 0f ? titleFontSize : FontSize;
                var size = MeasureSize(segments[i].Title, segments[i].Subtitle, fontSize);
                width += size.x;
                height = Mathf.Max(height, size.y);
                if (i < segments.Count - 1)
                {
                    width += SeparatorGap * 2f + SeparatorWidth;
                }
            }
            return new Vector2(width, height);
        }

        public static void DrawSegment(Rect rect, string title, string subtitle, float alpha, float titleFontSize = -1f)
        {
            DrawLabel(rect, title, subtitle, alpha, titleFontSize);
        }

        public static void DrawSegments(Rect rect, IReadOnlyList<(string Title, string Subtitle)> segments, float alpha, float titleFontSize = -1f)
        {
            if (segments == null || segments.Count == 0) return;
            if (segments.Count == 1)
            {
                DrawSegment(rect, segments[0].Title, segments[0].Subtitle, alpha,
                    titleFontSize >= 0f ? titleFontSize : FontSize);
                return;
            }
            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            var total = MeasureSegments(segments, titleFontSize);
            float cursorX = rect.x + (rect.width - total.x) / 2f;
            for (int i = 0; i < segments.Count; i++)
            {
                float fontSize = i == 0 && titleFontSize >= 0f ? titleFontSize : FontSize;
                var size = MeasureSize(segments[i].Title, segments[i].Subtitle, fontSize);
                DrawSegment(new Rect(cursorX, rect.y, size.x, rect.height),
                    segments[i].Title, segments[i].Subtitle, alpha, fontSize);
                cursorX += size.x;
                if (i < segments.Count - 1)
                {
                    cursorX += SeparatorGap;
                    GUI.Label(new Rect(cursorX, rect.y, SeparatorWidth, rect.height), "|", SubLabelStyle);
                    cursorX += SeparatorWidth + SeparatorGap;
                }
            }
            GUI.color = previous;
        }

        private static Texture2D CreateRoundedRectTexture(int width, int height, int radius)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    float sx = x + 0.5f;
                    float sy = y + 0.5f;
                    float cx = Mathf.Clamp(sx, radius, width - radius);
                    float cy = Mathf.Clamp(sy, radius, height - radius);
                    float dx = sx - cx;
                    float dy = sy - cy;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    byte alpha = (byte)(Mathf.Clamp01(radius - distance) * 255f);
                    pixels[y * width + x] = new Color32(255, 255, 255, alpha);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            return texture;
        }
    }
}
