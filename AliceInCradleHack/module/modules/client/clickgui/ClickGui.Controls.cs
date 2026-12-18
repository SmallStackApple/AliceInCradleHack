using AliceInCradleHack.config;
using AliceInCradleHack.module.modules.client.glass;
using AliceInCradleHack.module.modules.client.island;
using AliceInCradleHack.utils.animation;
using System;
using System.Collections.Generic;
using UnityEngine;
using ValueType = AliceInCradleHack.config.ValueType;

namespace AliceInCradleHack.module.modules.client.clickgui
{
    public partial class ClickGui
    {
        private const float PopupRowHeight = 44f;
        private const float PopupPadding = 8f;
        private const float PopupFooterHeight = 32f;
        private const float MaxPopupHeight = 378f;

        private sealed class SegmentMotion
        {
            public float From;
            public float Current;
            public int Target;
            public float Elapsed;
            public float[] LabelFrom;
            public float[] LabelCurrent;
        }

        private readonly Dictionary<string, SegmentMotion> _segmentMotions = new();
        private readonly Dictionary<string, SpringAnimation> _toggleSprings = new();
        private Value _segmentDragging;
        private Value _popupValue;
        private bool _popupMulti;
        private Rect _popupRect;
        private Rect _popupAnchor;
        private readonly SpringAnimation _popupMorph = new(400f, 1f, 30.16f, 0f);
        private readonly SpringAnimation _popupCorners = new(324f, 1f, 27f, 1f);
        private bool _popupClosing;
        private float _popupAge;
        private float _popupCloseElapsed;
        private float _popupCloseFrom;
        private float _popupScroll;
        private int _popupHighlight;

        private bool PopupOpen => _popupValue != null;

        private bool IsPopupFor(Value value) => ReferenceEquals(_popupValue, value);

        private string[] PopupChoices => _popupValue == null
            ? Array.Empty<string>()
            : _popupMulti ? GetMultiChoices(_popupValue) : GetEnumChoices(_popupValue);

        private void OpenPopup(Value value, Rect localAnchor, bool multi)
        {
            string[] choices = multi ? GetMultiChoices(value) : GetEnumChoices(value);
            if (choices.Length == 0) return;

            CancelPointerCapture();
            DismissPopupNow();
            var anchor = GUIUtility.GUIToScreenRect(localAnchor);
            float width = multi ? 220f : 160f;
            var style = SubStyle;
            foreach (string choice in choices)
            {
                string display = multi ? GetMultiChoiceDisplayName(value, choice) : choice;
                width = Mathf.Max(width, style.CalcSize(new GUIContent(display)).x + 68f);
            }
            width = Mathf.Clamp(width, 160f, 280f);
            float contentHeight = PopupPadding * 2f + choices.Length * PopupRowHeight +
                (multi ? PopupFooterHeight : 0f);
            float height = Mathf.Min(MaxPopupHeight, contentHeight);
            // AnchoredPopupRoute's overAnchorEnd placement: align the trailing edges
            // and overlap the source by 8px rather than opening as a detached dropdown.
            float x = Mathf.Clamp(anchor.xMax - width, 16f, Mathf.Max(16f, Screen.width - width - 16f));
            float y = Mathf.Clamp(anchor.y - 8f, 16f, Mathf.Max(16f, Screen.height - height - 16f));

            _popupValue = value;
            _popupMulti = multi;
            _popupAnchor = anchor;
            _popupRect = new Rect(x, y, width, height);
            _popupMorph.Reset(0f);
            _popupMorph.TargetValue = 1f;
            _popupCorners.Reset(1f);
            _popupAge = 0f;
            _popupClosing = false;
            _popupScroll = 0f;
            string current = value.Type == ValueType.ModeGroup
                ? GetActiveModeName(value) ?? ""
                : value.GetValueObject()?.ToString() ?? "";
            _popupHighlight = Mathf.Max(0, Array.FindIndex(choices,
                choice => string.Equals(choice, current, StringComparison.OrdinalIgnoreCase)));
            _expandedMultiChoice = multi ? value.GetPath() : null;
        }

        private void ClosePopup(bool immediate = false)
        {
            _segmentDragging = null;
            _expandedMultiChoice = null;
            if (_popupValue == null) return;
            if (immediate)
            {
                DismissPopupNow();
                return;
            }
            if (_popupClosing) return;
            _popupClosing = true;
            _popupCloseElapsed = 0f;
            _popupCloseFrom = _popupMorph.CurrentValue;
        }

        private void DismissPopupNow()
        {
            _popupValue = null;
            _popupRect = default;
            _popupAnchor = default;
            _popupScroll = 0f;
            _popupHighlight = 0;
            _popupMulti = false;
            _popupClosing = false;
            _popupAge = 0f;
            _popupCloseElapsed = 0f;
            _expandedMultiChoice = null;
            _popupMorph.Reset(0f);
            _popupCorners.Reset(1f);
        }

        private void UpdatePopupMotion(float dt)
        {
            if (!PopupOpen) return;
            if (_popupClosing)
            {
                _popupCloseElapsed += dt;
                float t = Mathf.Clamp01(_popupCloseElapsed / 0.2f);
                _popupMorph.Reset(_popupCloseFrom * (1f - t * t * t));
                if (t >= 1f) DismissPopupNow();
                return;
            }
            float previousAge = _popupAge;
            _popupAge += dt;
            _popupMorph.Update(dt);
            _popupCorners.TargetValue = 0f;
            _popupCorners.Update(Mathf.Max(0f, _popupAge - 0.07f) -
                Mathf.Max(0f, previousAge - 0.07f));
            if (_popupAge >= 0.45f)
            {
                _popupMorph.Reset(1f);
                _popupCorners.Reset(0f);
            }
        }

        /// <summary>
        /// Handles overlay input before any underlying IMGUI control. This prevents a click in
        /// a floating menu from also toggling the setting behind it.
        /// </summary>
        private bool HandlePopupInput(Event e)
        {
            if (!PopupOpen || e == null) return false;
            string[] choices = PopupChoices;
            if (choices.Length == 0)
            {
                DismissPopupNow();
                return false;
            }
            if (_popupClosing)
            {
                if (e.type is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or
                    EventType.ScrollWheel or EventType.KeyDown)
                {
                    e.Use();
                    return true;
                }
                return false;
            }

            if (e.type == EventType.KeyDown)
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    ClosePopup();
                    e.Use();
                    return true;
                }
                if (e.keyCode == KeyCode.DownArrow || e.keyCode == KeyCode.UpArrow)
                {
                    int direction = e.keyCode == KeyCode.DownArrow ? 1 : -1;
                    _popupHighlight = Mathf.Clamp(_popupHighlight + direction, 0, choices.Length - 1);
                    EnsurePopupHighlightVisible(choices.Length);
                    e.Use();
                    return true;
                }
                if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
                {
                    ActivatePopupChoice(_popupHighlight);
                    e.Use();
                    return true;
                }
            }

            var popupRect = PopupGuiRect;
            var visual = PopupVisualRect;
            var pointer = new Vector2(
                popupRect.x + (e.mousePosition.x - visual.x) * popupRect.width / visual.width,
                popupRect.y + (e.mousePosition.y - visual.y) * popupRect.height / visual.height);
            bool inside = visual.Contains(e.mousePosition);
            if (e.type == EventType.ScrollWheel)
            {
                if (inside)
                {
                    float viewport = PopupOptionsViewportHeight;
                    float max = Mathf.Max(0f, choices.Length * PopupRowHeight - viewport);
                    _popupScroll = Mathf.Clamp(_popupScroll + e.delta.y * PopupRowHeight, 0f, max);
                }
                e.Use();
                return true;
            }

            if (e.type == EventType.MouseDrag || e.type == EventType.MouseUp)
            {
                e.Use();
                return true;
            }

            if (e.type == EventType.MouseDown)
            {
                if (!inside)
                {
                    ClosePopup();
                    e.Use();
                    return true;
                }

                if (e.button == 0)
                {
                    if (_popupMulti && PopupClearGuiRect.Contains(pointer))
                    {
                        ClearMultiChoice(_popupValue);
                        MarkDirty(_popupValue);
                    }
                    else
                    {
                        float localY = pointer.y - popupRect.y - PopupPadding + _popupScroll;
                        int index = Mathf.FloorToInt(localY / PopupRowHeight);
                        if (index >= 0 && index < choices.Length &&
                            pointer.x >= popupRect.x + PopupPadding && pointer.x < popupRect.xMax - PopupPadding &&
                            pointer.y >= popupRect.y + PopupPadding &&
                            pointer.y < popupRect.y + PopupPadding + PopupOptionsViewportHeight)
                        {
                            _popupHighlight = index;
                            ActivatePopupChoice(index);
                        }
                    }
                }
                e.Use();
                return true;
            }

            return false;
        }

        private float PopupOptionsViewportHeight => Mathf.Max(0f,
            _popupRect.height - PopupPadding * 2f - (_popupMulti ? PopupFooterHeight : 0f));

        private Rect PopupClearRect => new(_popupRect.x + PopupPadding,
            _popupRect.yMax - PopupFooterHeight - PopupPadding,
            _popupRect.width - PopupPadding * 2f, PopupFooterHeight - 4f);

        private Rect PopupClearGuiRect
        {
            get
            {
                var screen = PopupClearRect;
                var min = GUIUtility.ScreenToGUIPoint(screen.min);
                var max = GUIUtility.ScreenToGUIPoint(screen.max);
                return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
            }
        }

        private Rect PopupVisualRect
        {
            get
            {
                var anchor = ScreenRectToGui(_popupAnchor);
                var popup = PopupGuiRect;
                float morph = _popupMorph.CurrentValue;
                float startScale = Mathf.Clamp(0.41f * Mathf.Min(anchor.width, anchor.height) /
                    Mathf.Max(1f, popup.width), 0.05f, 0.5f);
                float scale = Mathf.LerpUnclamped(startScale, 1f, morph);
                var center = Vector2.LerpUnclamped(anchor.center, popup.center, morph);
                float width = Mathf.Max(1f, popup.width * scale);
                float height = Mathf.Max(1f,
                    Mathf.LerpUnclamped(popup.width, popup.height, morph) * scale);
                return new Rect(center.x - width * 0.5f, center.y - height * 0.5f, width, height);
            }
        }

        private Rect PopupGuiRect => ScreenRectToGui(_popupRect);

        private static Rect ScreenRectToGui(Rect rect)
        {
            Vector2 min = GUIUtility.ScreenToGUIPoint(rect.min);
            Vector2 max = GUIUtility.ScreenToGUIPoint(rect.max);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        private void EnsurePopupHighlightVisible(int count)
        {
            float viewport = PopupOptionsViewportHeight;
            float top = _popupHighlight * PopupRowHeight;
            float bottom = top + PopupRowHeight;
            if (top < _popupScroll) _popupScroll = top;
            if (bottom > _popupScroll + viewport) _popupScroll = bottom - viewport;
            _popupScroll = Mathf.Clamp(_popupScroll, 0f,
                Mathf.Max(0f, count * PopupRowHeight - viewport));
        }

        private void ActivatePopupChoice(int index)
        {
            var value = _popupValue;
            if (value == null) return;
            string[] choices = PopupChoices;
            if (index < 0 || index >= choices.Length) return;
            if (_popupMulti)
            {
                ToggleMultiChoice(value, choices[index], GetSelectedChoices(value));
                MarkDirty(value);
                return;
            }

            if (value.Type == ValueType.ModeGroup)
                value.GetType().GetMethod("SetActiveByName")?.Invoke(value, new object[] { choices[index] });
            else
                value.SetByString(choices[index]);
            MarkDirty(value);
            ClosePopup();
        }

        private static void ClearMultiChoice(Value value)
        {
            var selected = GetSelectedChoices(value);
            if (value is utils.combat.TargetSelectionValue)
            {
                foreach (string choice in selected) ToggleMultiChoice(value, choice, selected);
                selected.Clear();
                return;
            }
            value.SetByString("");
        }

        private void DrawActivePopup(float dt)
        {
            if (!PopupOpen) return;
            string[] choices = PopupChoices;
            if (choices.Length == 0)
            {
                DismissPopupNow();
                return;
            }

            float morph = _popupMorph.CurrentValue;
            float settled = Mathf.Clamp01(morph);
            var visual = PopupVisualRect;
            var popupRect = PopupGuiRect;
            float sx = visual.width / popupRect.width;
            float sy = visual.height / popupRect.height;
            float contentAlpha = Mathf.Clamp01((settled - 0.12f) / 0.65f);

            var previousColor = GUI.color;
            var previousClip = ImGuiRenderUtil.GlassClip;
            ImGuiRenderUtil.PopGlassClip(null);
            try
            {
                float cornerRadius = Mathf.Lerp(20f, visual.width * 0.48f,
                    Mathf.Clamp01(_popupCorners.CurrentValue));
                int cardRadius = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(cornerRadius,
                    Mathf.Min(visual.width, visual.height) * 0.5f)));
                ImGuiRenderUtil.DrawSurface(visual,
                    Color.clear,
                    cardRadius, GlassSurfaceRole.Drawer, LiquidGlassInteraction.Basic(), AccentColor);
                GUI.color = new Color(previousColor.r, previousColor.g, previousColor.b,
                    previousColor.a * contentAlpha);
                GUI.BeginGroup(visual);
                try
                {
                    var viewport = new Rect(PopupPadding * sx, PopupPadding * sy,
                        (popupRect.width - PopupPadding * 2f) * sx, PopupOptionsViewportHeight * sy);
                    GUI.BeginGroup(viewport);
                    string current = _popupValue.Type == ValueType.ModeGroup
                        ? GetActiveModeName(_popupValue) ?? ""
                        : _popupValue.GetValueObject()?.ToString() ?? "";
                    var selected = _popupMulti ? GetSelectedChoices(_popupValue) : null;
                    var e = Event.current;
                    for (int i = 0; i < choices.Length; i++)
                    {
                        string choice = choices[i];
                        string display = _popupMulti ? GetMultiChoiceDisplayName(_popupValue, choice) : choice;
                        bool isSelected = _popupMulti
                            ? selected.Contains(choice)
                            : string.Equals(choice, current, StringComparison.OrdinalIgnoreCase);
                        var option = new Rect(0f, (i * PopupRowHeight - _popupScroll) * sy,
                            viewport.width, (PopupRowHeight - 3f) * sy);
                        bool hovered = e != null && option.Contains(e.mousePosition);
                        bool highlighted = hovered || (!isSelected && i == _popupHighlight);
                        float hover = Anim(_hoverAnim, "popup:" + _popupValue.GetPath() + ":" + choice,
                            highlighted ? 1f : 0f, dt, 10f);
                        var interaction = GlassInteraction("popup:" + choice, option, hover, dt);
                        var ink = ImGuiRenderUtil.TextColor;
                        ink.a = (hover * 0.08f + interaction.Press * 0.08f) * GUI.color.a;
                        if (ink.a > 0.001f) ImGuiRenderUtil.DrawRoundedRect(option, ink, 12);

                        float textX = 12f * sx;
                        if (_popupMulti)
                        {
                            float checkSize = 18f * Mathf.Min(sx, sy);
                            var check = new Rect(10f * sx,
                                option.y + (option.height - checkSize) * 0.5f, checkSize, checkSize);
                            ImGuiRenderUtil.DrawSurface(check,
                                isSelected ? AccentColor : new Color(1f, 1f, 1f, 0.08f), 6,
                                GlassSurfaceRole.Option, LiquidGlassInteraction.Basic(hover, isSelected), AccentColor);
                            if (isSelected)
                            {
                                var checkStyle = SubStyle;
                                checkStyle.normal.textColor = GuiAppearance.IsLight ? Color.white : new Color(0.06f, 0.08f, 0.07f);
                                checkStyle.alignment = TextAnchor.MiddleCenter;
                                GUI.Label(check, "✓", checkStyle);
                                checkStyle.alignment = TextAnchor.MiddleLeft;
                            }
                            textX = 38f * sx;
                        }

                        var style = SubStyle;
                        style.normal.textColor = isSelected || highlighted
                            ? ImGuiRenderUtil.TextColor
                            : ImGuiRenderUtil.SubTextColor;
                        float reserved = (_popupMulti ? 12f : 28f) * sx;
                        GUI.Label(new Rect(option.x + textX, option.y,
                                Mathf.Max(0f, option.width - textX - reserved), option.height),
                            Ellipsis(display, style, Mathf.Max(0f, option.width - textX - reserved)), style);
                        if (!_popupMulti && isSelected)
                            GUI.Label(new Rect(option.xMax - 26f * sx, option.y, 20f * sx, option.height), "✓", style);
                    }
                    GUI.EndGroup();

                    if (_popupMulti)
                    {
                        var clear = new Rect(PopupPadding * sx,
                            (popupRect.height - PopupFooterHeight - PopupPadding) * sy,
                            (popupRect.width - PopupPadding * 2f) * sx, (PopupFooterHeight - 4f) * sy);
                        bool clearHovered = Event.current != null && clear.Contains(Event.current.mousePosition);
                        ImGuiRenderUtil.DrawSurface(clear, new Color(1f, 1f, 1f, clearHovered ? 0.10f : 0.035f),
                            9, GlassSurfaceRole.HeaderButton,
                            GlassInteraction("popup:clear", clear, clearHovered ? 1f : 0f, dt), AccentColor);
                        var clearStyle = SubStyle;
                        clearStyle.alignment = TextAnchor.MiddleCenter;
                        clearStyle.normal.textColor = clearHovered ? AccentColor : ImGuiRenderUtil.SubTextColor;
                        GUI.Label(clear, "Clear selection", clearStyle);
                        clearStyle.alignment = TextAnchor.MiddleLeft;
                    }
                }
                finally
                {
                    GUI.EndGroup();
                }
            }
            finally
            {
                ImGuiRenderUtil.PopGlassClip(previousClip);
                GUI.color = previousColor;
            }
        }

        private void DrawSegmentedChoice(Value value, string[] choices, string current,
            Rect rect, float dt)
        {
            if (choices.Length == 0) return;
            string path = value.GetPath();
            int selected = Mathf.Max(0, Array.FindIndex(choices,
                choice => string.Equals(choice, current, StringComparison.OrdinalIgnoreCase)));
            if (!_segmentMotions.TryGetValue(path, out var motion))
            {
                motion = new SegmentMotion
                {
                    From = selected,
                    Current = selected,
                    Target = selected,
                    Elapsed = 0.25f,
                    LabelFrom = new float[choices.Length],
                    LabelCurrent = new float[choices.Length]
                };
                for (int i = 0; i < choices.Length; i++)
                    motion.LabelFrom[i] = motion.LabelCurrent[i] = i == selected ? 1f : 0f;
                _segmentMotions[path] = motion;
            }
            else if (motion.LabelCurrent.Length != choices.Length)
            {
                motion.LabelFrom = new float[choices.Length];
                motion.LabelCurrent = new float[choices.Length];
                for (int i = 0; i < choices.Length; i++)
                    motion.LabelFrom[i] = motion.LabelCurrent[i] = i == selected ? 1f : 0f;
                motion.From = motion.Current = motion.Target = selected;
                motion.Elapsed = 0.25f;
            }
            if (motion.Target != selected)
            {
                motion.From = motion.Current;
                motion.Target = selected;
                motion.Elapsed = 0f;
                Array.Copy(motion.LabelCurrent, motion.LabelFrom, choices.Length);
            }
            motion.Elapsed = Mathf.Min(0.25f, motion.Elapsed + dt);
            motion.Current = Mathf.Lerp(motion.From, motion.Target, EaseOutCubic(motion.Elapsed / 0.25f));
            float position = Mathf.Clamp(motion.Current, 0f, choices.Length - 1f);
            const float inset = 3f;
            float cell = Mathf.Max(0f, rect.width - inset * 2f) / choices.Length;
            var lens = new Rect(rect.x + inset + position * cell,
                rect.y + inset, cell, rect.height - inset * 2f);

            var e = Event.current;
            bool hovered = _settingsPointerInsideViewport && e != null && rect.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, "segment:" + path, hovered ? 1f : 0f, dt, 10f);
            ImGuiRenderUtil.DrawSurface(rect, new Color(1f, 1f, 1f, 0.055f), 11,
                GlassSurfaceRole.Selector, GlassInteraction("segment:track:" + path, rect, hover, dt), AccentColor);
            var thumbColor = AccentColor;
            thumbColor.a *= GUI.color.a;
            ImGuiRenderUtil.DrawRoundedRect(lens, thumbColor);

            for (int i = 0; i < choices.Length; i++)
            {
                var item = new Rect(rect.x + inset + i * cell, rect.y, cell, rect.height);
                bool itemHovered = _settingsPointerInsideViewport && e != null && item.Contains(e.mousePosition);
                var style = SubStyle;
                style.alignment = TextAnchor.MiddleCenter;
                float labelBlend = Mathf.Lerp(motion.LabelFrom[i], i == selected ? 1f : 0f,
                    EaseOutCubic(motion.Elapsed / 0.25f));
                motion.LabelCurrent[i] = labelBlend;
                style.fontStyle = labelBlend >= 0.5f ? FontStyle.Bold : FontStyle.Normal;
                var inactiveColor = itemHovered ? ImGuiRenderUtil.TextColor : ImGuiRenderUtil.SubTextColor;
                var activeColor = GuiAppearance.IsLight ? Color.white : new Color(0.06f, 0.08f, 0.07f);
                style.normal.textColor = Color.Lerp(inactiveColor, activeColor, labelBlend);
                GUI.Label(item, Ellipsis(choices[i], style, Mathf.Max(0f, cell - 8f)), style);
                style.fontStyle = FontStyle.Normal;
                style.alignment = TextAnchor.MiddleLeft;
            }

            if (e == null) return;
            if (e.type == EventType.MouseDown && e.button == 0 && hovered)
            {
                CancelPointerCapture();
                _pointerCapture = PointerCapture.Segment;
                _segmentDragging = value;
                SelectSegment(value, choices, rect, e.mousePosition.x);
                e.Use();
            }
            else if (_segmentDragging == value && _pointerCapture == PointerCapture.Segment &&
                e.type == EventType.MouseDrag && e.button == 0)
            {
                SelectSegment(value, choices, rect, e.mousePosition.x);
                e.Use();
            }
            else if (_segmentDragging == value && e.type == EventType.MouseUp && e.button == 0)
            {
                _segmentDragging = null;
                if (_pointerCapture == PointerCapture.Segment) _pointerCapture = PointerCapture.None;
                e.Use();
            }
        }

        private float ToggleMotion(string key, bool enabled, float dt)
        {
            float target = enabled ? 1f : 0f;
            if (!_toggleSprings.TryGetValue(key, out var spring))
            {
                spring = new SpringAnimation(650f, 1f, 36f, target);
                _toggleSprings[key] = spring;
            }
            spring.TargetValue = target;
            if (Event.current == null || Event.current.type == EventType.Repaint) spring.Update(dt);
            return spring.CurrentValue;
        }

        // Flutter Curves.easeOutCubic is Cubic(0.215, 0.61, 0.355, 1), not 1-(1-t)^3.
        private static float EaseOutCubic(float t)
        {
            if (t <= 0f || t >= 1f) return Mathf.Clamp01(t);
            float low = 0f;
            float high = 1f;
            for (int i = 0; i < 14; i++)
            {
                float u = (low + high) * 0.5f;
                float v = 1f - u;
                float x = 3f * v * v * u * 0.215f + 3f * v * u * u * 0.355f + u * u * u;
                if (x < t) low = u;
                else high = u;
            }
            float parameter = (low + high) * 0.5f;
            float inverse = 1f - parameter;
            return 3f * inverse * inverse * parameter * 0.61f +
                3f * inverse * parameter * parameter + parameter * parameter * parameter;
        }

        private void SelectSegment(Value value, string[] choices, Rect rect, float mouseX)
        {
            int index = Mathf.Clamp(Mathf.FloorToInt((mouseX - rect.x - 3f) /
                (Mathf.Max(1f, rect.width - 6f) / choices.Length)),
                0, choices.Length - 1);
            string current = value.Type == ValueType.ModeGroup
                ? GetActiveModeName(value) ?? ""
                : value.GetValueObject()?.ToString() ?? "";
            if (string.Equals(current, choices[index], StringComparison.OrdinalIgnoreCase)) return;
            if (value.Type == ValueType.ModeGroup)
                value.GetType().GetMethod("SetActiveByName")?.Invoke(value, new object[] { choices[index] });
            else
                value.SetByString(choices[index]);
            MarkDirty(value);
        }
    }
}
