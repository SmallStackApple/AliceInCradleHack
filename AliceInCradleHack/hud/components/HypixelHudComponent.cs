using AliceInCradleHack.config;
using AliceInCradleHack.utils.client;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using SdBitmap = System.Drawing.Bitmap;
using SdBrushes = System.Drawing.Brushes;
using SdColor = System.Drawing.Color;
using SdFont = System.Drawing.Font;
using SdFontFamily = System.Drawing.FontFamily;
using SdGraphics = System.Drawing.Graphics;
using SdImageLockMode = System.Drawing.Imaging.ImageLockMode;
using SdPixelFormat = System.Drawing.Imaging.PixelFormat;
using SdPrivateFontCollection = System.Drawing.Text.PrivateFontCollection;
using SdStringFormat = System.Drawing.StringFormat;
using SdTextRenderingHint = System.Drawing.Text.TextRenderingHint;

namespace AliceInCradleHack.hud.components
{
    /// <summary>
    /// Hypixel-style battle text (countdown, victory, defeat) rendered with the embedded
    /// Minecraft font. Battle events are fed by the Hypixel module's Harmony patches;
    /// this component owns the visual state, timing and drawing.
    /// </summary>
    public class HypixelHudComponent : HudComponent
    {
        private enum Phase
        {
            None,
            Countdown,
            Victory,
            Defeat
        }

        private const float LineSpacing = 10f;

        private const string PreviewTitle = "VICTORY!";
        private const string PreviewSubtitle = "You were the last (wo)man standing!";

        public readonly RangedValue<float> TitleFontSize = new(48f, 12f, 200f, "px", "Font size of the main title.");
        public readonly RangedValue<float> SubtitleFontSize = new(24f, 8f, 120f, "px", "Font size of the subtitle.");
        public readonly RangedValue<float> CountdownInterval = new(1f, 0.2f, 5f, "s", "Seconds each countdown digit is shown.");
        public readonly RangedValue<float> ResultDuration = new(4f, 1f, 20f, "s", "Seconds the victory / defeat message stays visible.");

        private static readonly Color ColorCountdownTitle = new(1f, 0.333f, 0.333f);
        private static readonly Color ColorCountdownSubtitle = new(1f, 1f, 0.333f);
        private static readonly Color ColorVictoryTitle = new(1f, 0.667f, 0f);
        private static readonly Color ColorResultSubtitle = new(0.667f, 0.667f, 0.667f);
        private static readonly Color ColorDefeatTitle = new(1f, 0.333f, 0.333f);

        private Phase _phase = Phase.None;
        private string _title = "";
        private string _subtitle = "";
        private Color _titleColor = UnityEngine.Color.white;
        private Color _subtitleColor = UnityEngine.Color.white;
        private float _elapsed;

        public HypixelHudComponent()
            : base("HypixelHud", false,
                new HudAlignment(HudAlignment.AxisX.CenterTranslated, 0f, HudAlignment.AxisY.CenterTranslated, 0f),
                "Hypixel-style battle text (3-2-1, VICTORY!, YOU DIED!). Also enable the Hypixel module to feed battle events.")
        {
        }

        public override bool IsVisible => _phase != Phase.None && ComputeAlpha() > 0f;

        public override bool HasPreview => true;

        public override Vector2 Measure()
        {
            // Without an active battle, measure the preview content instead so the
            // designer frame matches what the preview draws.
            string title = _phase == Phase.None ? PreviewTitle : _title;
            string subtitle = _phase == Phase.None ? PreviewSubtitle : _subtitle;
            if (!MinecraftFontRenderer.IsAvailable)
                return new Vector2(320f, 90f);
            var titleEntry = MinecraftFontRenderer.Render(title, TitleFontSize.Get());
            var subtitleEntry = string.IsNullOrEmpty(subtitle)
                ? null
                : MinecraftFontRenderer.Render(subtitle, SubtitleFontSize.Get());
            float width = Math.Max(titleEntry.Width, subtitleEntry?.Width ?? 0);
            float height = titleEntry.Height + (subtitleEntry == null ? 0f : LineSpacing + subtitleEntry.Height);
            return new Vector2(Mathf.Max(1f, width), Mathf.Max(1f, height));
        }

        public void Clear()
        {
            _phase = Phase.None;
            _title = "";
            _subtitle = "";
            _elapsed = 0f;
        }

        public void OnBattleStart()
        {
            if (!Enabled) return;
            _phase = Phase.Countdown;
            _title = "3";
            _subtitle = "Prepare to fight!";
            _titleColor = ColorCountdownTitle;
            _subtitleColor = ColorCountdownSubtitle;
            _elapsed = 0f;
        }

        public void OnVictory()
        {
            if (!Enabled) return;
            _phase = Phase.Victory;
            _title = "VICTORY!";
            _subtitle = "You were the last (wo)man standing!";
            _titleColor = ColorVictoryTitle;
            _subtitleColor = ColorResultSubtitle;
            _elapsed = 0f;
        }

        public void OnBattleEnd()
        {
            if (_phase == Phase.Countdown)
            {
                Clear();
            }
        }

        public void OnDefeat()
        {
            if (!Enabled || _phase == Phase.None) return;
            _phase = Phase.Defeat;
            _title = "YOU DIED!";
            _subtitle = "You are now a spectator!";
            _titleColor = ColorDefeatTitle;
            _subtitleColor = ColorResultSubtitle;
            _elapsed = 0f;
        }

        public override void Tick(float dt)
        {
            if (_phase == Phase.None) return;

            _elapsed += dt;

            if (_phase == Phase.Countdown)
            {
                int digit = 3 - (int)(_elapsed / Mathf.Max(0.05f, CountdownInterval.Get()));
                if (digit >= 1)
                {
                    _title = digit.ToString();
                }
                else
                {
                    _phase = Phase.None;
                }
            }
            else if (_elapsed >= ResultDuration.Get())
            {
                _phase = Phase.None;
            }
        }

        public override void Render(Rect bounds)
        {
            if (_phase == Phase.None) return;
            float alpha = ComputeAlpha();
            if (alpha <= 0f) return;
            DrawContent(bounds, _title, _subtitle, _titleColor, _subtitleColor, alpha);
        }

        /// <summary>Designer preview: the victory title and subtitle at full opacity.</summary>
        public override void RenderPreview(Rect bounds)
        {
            DrawContent(bounds, PreviewTitle, PreviewSubtitle, ColorVictoryTitle, ColorResultSubtitle, 1f);
        }

        private void DrawContent(Rect bounds, string title, string subtitle, Color titleColor, Color subtitleColor, float alpha)
        {
            if (!MinecraftFontRenderer.IsAvailable)
            {
                DrawWithDefaultFont(bounds, title, subtitle, titleColor, subtitleColor, alpha);
                return;
            }

            var titleEntry = MinecraftFontRenderer.Render(title, TitleFontSize.Get());
            var subtitleEntry = string.IsNullOrEmpty(subtitle) ? null : MinecraftFontRenderer.Render(subtitle, SubtitleFontSize.Get());

            ComputeCenteredLayout(bounds,
                new Vector2(titleEntry.Width, titleEntry.Height),
                subtitleEntry == null ? Vector2.zero : new Vector2(subtitleEntry.Width, subtitleEntry.Height),
                out var titleRect, out var subtitleRect);

            var previous = GUI.color;

            GUI.color = Tinted(titleColor, alpha);
            GUI.DrawTexture(titleRect, titleEntry.Texture, ScaleMode.StretchToFill, true);

            if (subtitleEntry != null)
            {
                GUI.color = Tinted(subtitleColor, alpha);
                GUI.DrawTexture(subtitleRect, subtitleEntry.Texture, ScaleMode.StretchToFill, true);
            }

            GUI.color = previous;
        }

        private static Color Tinted(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, color.a * alpha);
        }

        /// <summary>
        /// Fallback path used when the embedded Minecraft font failed to load:
        /// renders with the default IMGUI font instead.
        /// </summary>
        private void DrawWithDefaultFont(Rect bounds, string title, string subtitle, Color titleColor, Color subtitleColor, float alpha)
        {
            var titleStyle = MakeStyle(null, TitleFontSize.Get(), titleColor);
            var subtitleStyle = MakeStyle(null, SubtitleFontSize.Get(), subtitleColor);

            var titleSize = titleStyle.CalcSize(new GUIContent(title));
            bool hasSubtitle = !string.IsNullOrEmpty(subtitle);
            var subtitleSize = hasSubtitle ? subtitleStyle.CalcSize(new GUIContent(subtitle)) : Vector2.zero;

            ComputeCenteredLayout(bounds, titleSize, subtitleSize, out var titleRect, out var subtitleRect);

            var previous = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);

            GUI.Label(titleRect, title, titleStyle);
            if (hasSubtitle)
            {
                GUI.Label(subtitleRect, subtitle, subtitleStyle);
            }

            GUI.color = previous;
        }

        /// <summary>
        /// Computes the rects of a title/subtitle stack centered on the component bounds.
        /// <paramref name="subtitleRect"/> is <c>default</c> when there is no subtitle.
        /// </summary>
        private static void ComputeCenteredLayout(Rect bounds, Vector2 titleSize, Vector2 subtitleSize, out Rect titleRect, out Rect subtitleRect)
        {
            bool hasSubtitle = subtitleSize.y > 0f;
            float centerX = bounds.center.x;
            float anchorY = bounds.center.y;
            float totalHeight = titleSize.y + (hasSubtitle ? LineSpacing + subtitleSize.y : 0f);
            float titleTop = anchorY - totalHeight * 0.5f;

            titleRect = new Rect(centerX - titleSize.x * 0.5f, titleTop, titleSize.x, titleSize.y);
            subtitleRect = hasSubtitle
                ? new Rect(centerX - subtitleSize.x * 0.5f, titleTop + titleSize.y + LineSpacing, subtitleSize.x, subtitleSize.y)
                : default;
        }

        private static GUIStyle MakeStyle(Font font, float fontSize, Color color)
        {
            var style = new GUIStyle
            {
                font = font,
                fontSize = Mathf.Max(8, Mathf.RoundToInt(fontSize)),
                alignment = TextAnchor.MiddleCenter,
                richText = false,
                wordWrap = false
            };
            style.normal.textColor = color;
            return style;
        }

        private float ComputeAlpha()
        {
            if (_phase == Phase.Countdown)
            {
                float digitProgress = (_elapsed % Mathf.Max(0.05f, CountdownInterval.Get())) / Mathf.Max(0.05f, CountdownInterval.Get());
                return Mathf.SmoothStep(0f, 1f, digitProgress);
            }

            float remain = ResultDuration.Get() - _elapsed;
            if (remain <= 0f) return 0f;
            if (remain <= 0.3f) return remain / 0.3f;
            return Mathf.Clamp01(_elapsed / 0.1f);
        }

        /// <summary>
        /// Renders text with the embedded Minecraft font via GDI+ (System.Drawing)
        /// into textures, bypassing Unity's OS font lookup entirely: Unity 2021+
        /// cannot enumerate fonts registered with AddFontResource, so
        /// Font.CreateDynamicFontFromOSFont silently falls back to a default font.
        /// </summary>
        private static class MinecraftFontRenderer
        {
            private const string ResourceName = Client.ClientName + ".resources.fonts.Minecraft.otf";

            public sealed class Entry
            {
                public Texture2D Texture;
                public int Width;
                public int Height;
            }

            private static readonly Dictionary<string, Entry> _cache = new();
            private static SdPrivateFontCollection _collection;
            private static SdFontFamily _family;
            private static IntPtr _fontData; // must stay alive while the collection is used
            private static bool _loadAttempted;

            public static bool IsAvailable => EnsureLoaded();

            public static Entry Render(string text, float sizePx)
            {
                if (string.IsNullOrEmpty(text)) text = " ";
                int size = Mathf.Max(8, Mathf.RoundToInt(sizePx));
                string key = size + "|" + text;
                if (_cache.TryGetValue(key, out var entry)) return entry;

                entry = RenderUncached(text, size);
                _cache[key] = entry;
                return entry;
            }

            private static bool EnsureLoaded()
            {
                if (_family != null) return true;
                if (_loadAttempted) return false;
                _loadAttempted = true;

                try
                {
                    var assembly = typeof(MinecraftFontRenderer).Assembly;
                    var stream = assembly.GetManifestResourceStream(ResourceName);
                    if (stream == null)
                    {
                        foreach (var name in assembly.GetManifestResourceNames())
                        {
                            if (name.EndsWith("Minecraft.otf", StringComparison.OrdinalIgnoreCase))
                            {
                                stream = assembly.GetManifestResourceStream(name);
                                break;
                            }
                        }
                    }

                    if (stream == null)
                    {
                        Log.Error("Minecraft font resource not found in assembly");
                        return false;
                    }

                    byte[] data;
                    using (stream)
                    {
                        using var ms = new MemoryStream();
                        stream.CopyTo(ms);
                        data = ms.ToArray();
                    }

                    // AddMemoryFont does not copy the font data; the buffer must
                    // stay valid for the lifetime of the collection.
                    _fontData = Marshal.AllocCoTaskMem(data.Length);
                    Marshal.Copy(data, 0, _fontData, data.Length);

                    _collection = new SdPrivateFontCollection();
                    _collection.AddMemoryFont(_fontData, data.Length);
                    _family = _collection.Families[0];
                    Log.Info($"Loaded the embedded Minecraft font family '{_family.Name}' via GDI+");
                    return true;
                }
                catch (Exception ex)
                {
                    Log.Error("Failed to load the Minecraft font", ex);
                    return false;
                }
            }

            private static Entry RenderUncached(string text, int sizePx)
            {
                using var font = new SdFont(_family, sizePx, System.Drawing.GraphicsUnit.Pixel);

                int width, height;
                using (var probe = new SdBitmap(1, 1))
                using (var g = SdGraphics.FromImage(probe))
                {
                    var measured = g.MeasureString(text, font, System.Drawing.PointF.Empty, SdStringFormat.GenericTypographic);
                    width = Math.Max(1, (int)Math.Ceiling(measured.Width));
                    height = Math.Max(1, (int)Math.Ceiling(measured.Height));
                }

                byte[] pixels;
                using (var bitmap = new SdBitmap(width, height, SdPixelFormat.Format32bppArgb))
                {
                    using (var g = SdGraphics.FromImage(bitmap))
                    {
                        g.Clear(SdColor.Transparent);
                        g.TextRenderingHint = SdTextRenderingHint.SingleBitPerPixelGridFit;
                        g.DrawString(text, font, SdBrushes.White, 0f, 0f, SdStringFormat.GenericTypographic);
                    }

                    var rect = new System.Drawing.Rectangle(0, 0, width, height);
                    var data = bitmap.LockBits(rect, SdImageLockMode.ReadOnly, SdPixelFormat.Format32bppArgb);
                    try
                    {
                        pixels = new byte[width * height * 4];
                        var row = new byte[width * 4];
                        for (int y = 0; y < height; y++)
                        {
                            // GDI+ bitmaps are top-down, Unity textures bottom-up: flip rows.
                            Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                            Buffer.BlockCopy(row, 0, pixels, (height - 1 - y) * row.Length, row.Length);
                        }
                    }
                    finally
                    {
                        bitmap.UnlockBits(data);
                    }
                }

                var texture = new Texture2D(width, height, TextureFormat.BGRA32, false)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp
                };
                texture.LoadRawTextureData(pixels);
                texture.Apply(false, false);

                return new Entry { Texture = texture, Width = width, Height = height };
            }
        }
    }
}
