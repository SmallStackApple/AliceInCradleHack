using AliceInCradleHack.config;
using AliceInCradleHack.module.modules.client.island;
using AliceInCradleHack.utils.animation;
using AliceInCradleHack.utils.combat;
using m2d;
using nel;
using System;
using UnityEngine;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.hud.components
{
    /// <summary>
    /// Target information panel (health, distance) with spring-driven visibility and
    /// health animations. Enable it via Hud &gt; TargetHud; arrange it in the HUD designer.
    /// </summary>
    public class TargetHudComponent : HudComponent
    {
        public enum TargetHudStyle
        {
            /// <summary>Full panel: type, name, HP, distance and health bar.</summary>
            Default,
            /// <summary>Compact panel: name, HP and health bar only.</summary>
            Compact
        }

        private const float PanelWidth = 244f;
        private const float PanelHeight = 88f;
        private const float CompactPanelHeight = 52f;

        public readonly EnumChoiceValue<TargetHudStyle> Style =
            new(TargetHudStyle.Default, "Layout style of the target panel.");
        public readonly ColorValue AccentColor =
            new("#7EE787", "Accent color of the eyebrow, decoration and health bar (hex).");
        public readonly ColorValue BackgroundColor =
            new("#060809", "Panel background color (hex).");

        private readonly SpringAnimation _visibilityAnim = new(300f, 1f, 24f, 0f);
        private readonly SpringAnimation _contentAnim = new(330f, 1f, 26f, 0f);
        private readonly SpringAnimation _healthAnim = new(280f, 1f, 25f, 0f);
        private readonly SpringAnimation _distanceAnim = new(260f, 1f, 24f, 0f);

        private M2Mover _target;
        private M2Mover _trackedTarget;
        private TargetSnapshot _snapshot;
        private GUIStyle _eyebrowStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _valueStyle;

        public TargetHudComponent()
            : base("TargetHud", false,
                new HudAlignment(HudAlignment.AxisX.CenterTranslated, 0f, HudAlignment.AxisY.Top, 24f),
                "Shows health and distance information for the current combat target.")
        {
        }

        public override bool IsVisible =>
            _snapshot != null && _visibilityAnim.CurrentValue > 0.001f;

        public override Vector2 Measure() =>
            new(PanelWidth, Style.Get() == TargetHudStyle.Compact ? CompactPanelHeight : PanelHeight);

        protected override void OnToggled(bool state)
        {
            base.OnToggled(state);
            if (state)
            {
                CombatManager.TargetChanged += OnTargetChanged;
                _target = CombatManager.CurrentTarget;
            }
            else
            {
                CombatManager.TargetChanged -= OnTargetChanged;
                _target = null;
            }
        }

        private void OnTargetChanged(object sender, TargetChangedEventArgs eventArgs)
        {
            _target = eventArgs.Target;
        }

        public override void Tick(float dt)
        {
            M2Mover target = _target;
            PRNoel player = GameNelM2DBase.PlayerNoel;
            bool show = Enabled && player != null && TargetSelector.ShouldBeShown(target);

            if (show)
            {
                bool changed = !ReferenceEquals(_trackedTarget, target);
                bool first = _snapshot == null;
                _snapshot = CreateSnapshot(target, player);

                if (changed)
                {
                    _trackedTarget = target;
                    _contentAnim.Reset(0f);
                    _distanceAnim.Reset(_snapshot.Distance);
                }
                if (first) _healthAnim.Reset(_snapshot.HealthRatio);

                _contentAnim.TargetValue = 1f;
                _healthAnim.TargetValue = _snapshot.HealthRatio;
                _distanceAnim.TargetValue = _snapshot.Distance;
            }

            _visibilityAnim.TargetValue = show ? 1f : 0f;
            _visibilityAnim.Update(dt);
            _contentAnim.Update(dt);
            _healthAnim.Update(dt);
            _distanceAnim.Update(dt);

            if (!show && _visibilityAnim.CurrentValue <= 0.005f)
            {
                _visibilityAnim.Reset(0f);
                _contentAnim.Reset(0f);
                _healthAnim.Reset(0f);
                _distanceAnim.Reset(0f);
                _snapshot = null;
                _trackedTarget = null;
            }
        }

        public override bool HasPreview => true;

        private static readonly TargetSnapshot PreviewSnapshot = new()
        {
            Title = "Example Target",
            TypeName = "Enemy",
            HealthText = "320 / 420",
            HasHealth = true,
            HealthRatio = 0.75f,
            Distance = 3.5f
        };

        public override void Render(Rect bounds)
        {
            if (_snapshot == null) return;

            float visibility = Mathf.Clamp01(_visibilityAnim.CurrentValue);
            if (visibility <= 0.001f) return;
            EnsureStyles();
            DrawPanel(bounds, _snapshot, visibility, Mathf.Clamp01(_contentAnim.CurrentValue),
                _healthAnim.CurrentValue, _distanceAnim.CurrentValue);
        }

        /// <summary>Designer preview: fully visible panel with example target data.</summary>
        public override void RenderPreview(Rect bounds)
        {
            EnsureStyles();
            DrawPanel(bounds, PreviewSnapshot, 1f, 1f, PreviewSnapshot.HealthRatio, PreviewSnapshot.Distance);
        }

        private void DrawPanel(Rect bounds, TargetSnapshot snapshot, float visibility, float content,
            float health, float distance)
        {
            float contentAlpha = visibility * content;
            var panel = new Rect(bounds.x, bounds.y + (1f - visibility) * 14f, bounds.width, bounds.height);

            Color accent = ParseColor(AccentColor.Get(), new Color(0.49f, 0.91f, 0.53f));
            Color background = ParseColor(BackgroundColor.Get(), new Color(0.025f, 0.03f, 0.035f));
            ImGuiRenderUtil.DrawRoundedRect(new Rect(panel.x - 1f, panel.y - 1f,
                panel.width + 2f, panel.height + 2f), new Color(1f, 1f, 1f, 0.09f * visibility), 10);
            ImGuiRenderUtil.DrawRoundedRect(panel, WithAlpha(background, 0.92f * visibility), 9);
            ImGuiRenderUtil.DrawRoundedRect(new Rect(panel.x + 10f, panel.y + 10f, 3f, 17f),
                WithAlpha(accent, 0.95f * contentAlpha), 2);

            if (Style.Get() == TargetHudStyle.Compact)
            {
                RenderCompact(panel, snapshot, accent, contentAlpha, health);
                return;
            }

            DrawLabel(_eyebrowStyle, new Rect(panel.x + 19f, panel.y + 7f, 90f, 14f),
                snapshot.TypeName.ToUpperInvariant(), WithAlpha(accent, contentAlpha));
            DrawLabel(_titleStyle, new Rect(panel.x + 19f, panel.y + 20f, panel.width - 32f, 23f),
                snapshot.Title, WithAlpha(ImGuiRenderUtil.TextColor, contentAlpha));

            DrawLabel(_labelStyle, new Rect(panel.x + 12f, panel.y + 46f, 34f, 18f),
                "HP", WithAlpha(ImGuiRenderUtil.SubTextColor, contentAlpha));
            DrawLabel(_valueStyle, new Rect(panel.x + 40f, panel.y + 46f, 100f, 18f),
                snapshot.HealthText, WithAlpha(ImGuiRenderUtil.TextColor, contentAlpha));
            DrawLabel(_labelStyle, new Rect(panel.xMax - 116f, panel.y + 46f, 62f, 18f),
                "DIST", WithAlpha(ImGuiRenderUtil.SubTextColor, contentAlpha));
            DrawLabel(_valueStyle, new Rect(panel.xMax - 58f, panel.y + 46f, 46f, 18f),
                distance.ToString("0.00"), WithAlpha(ImGuiRenderUtil.TextColor, contentAlpha));

            DrawHealthBar(panel, new Rect(panel.x + 12f, panel.y + 72f, panel.width - 24f, 6f),
                snapshot, accent, contentAlpha, health);
        }

        private void RenderCompact(Rect panel, TargetSnapshot snapshot, Color accent, float contentAlpha, float health)
        {
            DrawLabel(_titleStyle, new Rect(panel.x + 19f, panel.y + 6f, panel.width - 128f, 22f),
                snapshot.Title, WithAlpha(ImGuiRenderUtil.TextColor, contentAlpha));
            DrawLabel(_valueStyle, new Rect(panel.xMax - 104f, panel.y + 8f, 92f, 18f),
                snapshot.HealthText, WithAlpha(ImGuiRenderUtil.TextColor, contentAlpha));
            DrawHealthBar(panel, new Rect(panel.x + 12f, panel.y + panel.height - 16f, panel.width - 24f, 6f),
                snapshot, accent, contentAlpha, health);
        }

        private void DrawHealthBar(Rect panel, Rect track, TargetSnapshot snapshot, Color accent, float contentAlpha, float health)
        {
            ImGuiRenderUtil.DrawRoundedRect(track, new Color(1f, 1f, 1f, 0.09f * contentAlpha), 3);
            float ratio = snapshot.HasHealth ? Mathf.Clamp01(health) : 0f;
            if (ratio > 0.001f)
            {
                var fill = new Rect(track.x, track.y, track.width * ratio, track.height);
                Color healthColor = UnityEngine.Color.Lerp(new Color(0.92f, 0.25f, 0.25f), accent, ratio);
                ImGuiRenderUtil.DrawRoundedRect(fill, WithAlpha(healthColor, contentAlpha), 3);
            }
        }

        private static TargetSnapshot CreateSnapshot(M2Mover target, PRNoel player)
        {
            float dx = target.x - player.x;
            float dy = target.y - player.y;
            bool hasHealth = TargetSelector.TryGetHealth(target, out int hp, out int maxHp);
            TargetType displayedType = TargetSelector.GetDisplayedType(target);
            return new TargetSnapshot
            {
                Title = displayedType?.DisplayName ?? target.GetType().Name,
                TypeName = displayedType == null ? "Target" : target.GetType().Name,
                HealthText = hasHealth ? $"{hp} / {maxHp}" : "Unknown",
                HasHealth = hasHealth,
                HealthRatio = hasHealth ? Mathf.Clamp01((float)hp / maxHp) : 0f,
                Distance = (float)Math.Sqrt(dx * dx + dy * dy)
            };
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null) return;
            _eyebrowStyle = MakeStyle(9, FontStyle.Bold, TextAnchor.MiddleLeft);
            _titleStyle = MakeStyle(14, FontStyle.Bold, TextAnchor.MiddleLeft);
            _labelStyle = MakeStyle(10, FontStyle.Normal, TextAnchor.MiddleLeft);
            _valueStyle = MakeStyle(11, FontStyle.Bold, TextAnchor.MiddleRight);
        }

        private static GUIStyle MakeStyle(int fontSize, FontStyle fontStyle, TextAnchor alignment)
        {
            return new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                fontStyle = fontStyle,
                alignment = alignment,
                richText = false,
                wordWrap = false
            };
        }

        private static void DrawLabel(GUIStyle style, Rect rect, string text, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(rect, text, style);
        }

        private static Color ParseColor(string hex, Color fallback) =>
            ColorUtility.TryParseHtmlString(hex, out var color) ? color : fallback;

        private static Color WithAlpha(Color color, float alpha)
        {
            return new Color(color.r, color.g, color.b, Mathf.Clamp01(alpha));
        }

        private sealed class TargetSnapshot
        {
            public string Title;
            public string TypeName;
            public string HealthText;
            public bool HasHealth;
            public float HealthRatio;
            public float Distance;
        }
    }
}
