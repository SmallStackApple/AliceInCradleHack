using AliceInCradleHack.hud;
using AliceInCradleHack.module.modules.client.glass;
using AliceInCradleHack.module.modules.client.island;
using AliceInCradleHack.utils.animation;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AliceInCradleHack.module.modules.client.clickgui
{
    /// <summary>
    /// LiquidGlass has its own information architecture: an app bar, a horizontal navigation
    /// dock and adaptive cards. The Classic renderer above remains the legacy sidebar layout.
    /// </summary>
    public partial class ClickGui
    {
        private const float LiquidAppBarHeight = 68f;
        private const float LiquidDockHeight = 52f;
        private const float LiquidFooterHeight = 34f;
        private const float LiquidPadding = 22f;
        private const float LiquidCardHeight = 84f;
        private const float LiquidCardSpacing = 12f;

        // NavigationDock's independent motion channels (prism_ui/navigation_dock.dart).
        private readonly SpringAnimation _dockX = new(246.74f, 1f, 26.70f, 0f);
        private readonly SpringAnimation _dockLift = new(631.65f, 1f, 50.27f, 0f);
        private readonly SpringAnimation _dockSwell = new(311f, 1f, 20.9f, 0f);
        private readonly SpringAnimation _dockJelly = new(100f, 1f, 8f, 0f);
        private readonly SpringAnimation _dockHover = new(584f, 1f, 39.63f, 0f);
        private readonly List<SpringAnimation> _dockParallax = new();
        private readonly Dictionary<string, SpringAnimation> _liquidCardHoverSprings = new();
        private bool _dockInitialized;
        private bool _dockDragging;
        private bool _dockDropLift;
        private int _dockPressedIndex = -1;
        private float _dockPressX;
        private float _dockHoverShow;
        private float _dockGlow;
        private float _dockGlowSpread;
        private Vector2 _dockGlowAt;
        private float _categoryTransition = 1f;
        private string _searchText = "";
        private GUIStyle _searchInputStyle;

        private void ResetLiquidLayout()
        {
            _dockInitialized = false;
            _dockDragging = false;
            _dockDropLift = false;
            _dockPressedIndex = -1;
            _pointerCapture = PointerCapture.None;
            _dockHoverShow = 0f;
            _dockGlow = 0f;
            _dockGlowSpread = 0f;
            _dockLift.Reset(0f);
            _dockSwell.Reset(0f);
            _dockJelly.Reset(0f);
            _dockParallax.Clear();
            _categoryTransition = 0f;
            _listScroll = 0f;
            ClosePopup(true);
        }

        private static int LiquidModuleColumns(float width) => width >= 1020f ? 3 : width >= 540f ? 2 : 1;

        private static float LiquidRowsHeight(int rows) => rows <= 0
            ? 0f
            : rows * LiquidCardHeight + (rows - 1) * LiquidCardSpacing;

        private IHudElement.Size MeasureLiquid()
        {
            var groups = BuildGroups();
            if (groups.Count == 0) return new IHudElement.Size(ListWidth, Mathf.Min(380f, MaxPanelHeight));
            float contentWidth = Mathf.Max(0f, ListWidth - LiquidPadding * 2f - ScrollbarReserve);
            int columns = LiquidModuleColumns(contentWidth);
            string query = (_searchText ?? "").Trim();
            int moduleCount;
            if (query.Length > 0)
            {
                moduleCount = groups.SelectMany(group => group.Modules).Count(module =>
                    module.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    module.Category.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (module.Description ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            else
            {
                int selected = groups.FindIndex(group => string.Equals(group.Category,
                    _selectedCategory, StringComparison.OrdinalIgnoreCase));
                moduleCount = groups[selected < 0 ? 0 : selected].Modules.Count;
            }
            int rows = Mathf.Max(2, Mathf.CeilToInt(moduleCount / (float)columns));
            float contentHeight = LiquidRowsHeight(rows);
            float desired = LiquidAppBarHeight + LiquidDockHeight + contentHeight +
                LiquidFooterHeight + LiquidPadding;
            float height = Mathf.Min(MaxPanelHeight, Mathf.Max(Mathf.Min(380f, MaxPanelHeight), desired));
            return new IHudElement.Size(ListWidth, height);
        }

        private void RenderLiquid(Rect panel, float dt, float alpha)
        {
            var previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha));
            _hoveredModule = null;
            _listInputBlocked = !MainPanelInputAllowed;
            try
            {
                var background = ImGuiRenderUtil.BackgroundColor;
                ImGuiRenderUtil.DrawSurface(panel,
                    Color.clear,
                    28, GlassSurfaceRole.Panel, LiquidGlassInteraction.Basic(), AccentColor);

                GUI.BeginGroup(panel);
                try
                {
                    DrawLiquidAppBar(new Rect(0f, 0f, panel.width, LiquidAppBarHeight), dt);
                    var dock = new Rect(LiquidPadding, LiquidAppBarHeight,
                        Mathf.Max(0f, panel.width - LiquidPadding * 2f), LiquidDockHeight);
                    DrawLiquidDock(dock, dt);
                    var content = new Rect(LiquidPadding, dock.yMax + 8f,
                        dock.width, Mathf.Max(0f, panel.height - dock.yMax - LiquidFooterHeight - 14f));
                    DrawLiquidModules(content, dt);
                    DrawLiquidFooter(panel.width, panel.height);
                }
                finally
                {
                    GUI.EndGroup();
                }

                float drawerProgress = Mathf.Clamp01(_settingsAnim.CurrentValue);
                if (_drawerConfig != null)
                {
                    var sheet = GetSettingsDrawerRect(panel, out _);
                    DrawSettingsDrawer(sheet, dt, drawerProgress);
                }

                DrawActivePopup(dt);
            }
            finally
            {
                GUI.color = previousColor;
            }
        }

        private void DrawLiquidAppBar(Rect rect, float dt)
        {
            var titleStyle = TitleStyle;
            titleStyle.normal.textColor = ImGuiRenderUtil.TextColor;
            string plainTitle = _bindCapture != null ? "Press a key to bind..." : Client.ClientName;
            string title = _bindCapture != null
                ? plainTitle
                : $"<color={WatermarkHudElement.ClientNameColorHex}>{plainTitle}</color>";
            float titleWidth = Mathf.Clamp(titleStyle.CalcSize(new GUIContent(plainTitle)).x + 6f,
                178f, 250f);
            GUI.Label(new Rect(LiquidPadding, 10f, titleWidth, 28f), title, titleStyle);
            var subtitle = SubStyle;
            subtitle.normal.textColor = _bindCapture != null ? AccentColor : ImGuiRenderUtil.SubTextColor;
            GUI.Label(new Rect(LiquidPadding, 37f, titleWidth, 18f),
                _bindCapture != null ? "Esc to cancel" : "MODULE WORKSPACE", subtitle);

            var close = new Rect(rect.xMax - LiquidPadding - 32f, 18f, 32f, 32f);
            var settings = new Rect(close.x - 86f, 18f, 76f, 32f);
            float searchX = LiquidPadding + titleWidth + 20f;
            var search = new Rect(searchX, 16f,
                Mathf.Max(80f, settings.x - searchX - 12f), 36f);
            DrawLiquidSearch(search, dt);
            DrawLiquidHeaderButton(settings, "Settings", "liquid:settings", dt, false);
            DrawLiquidHeaderButton(close, "x", "liquid:close", dt, true);

            var lineColor = GuiAppearance.IsLight
                ? new Color(0f, 0f, 0f, 0.07f)
                : new Color(1f, 1f, 1f, 0.07f);
            ImGuiRenderUtil.DrawRoundedRect(new Rect(LiquidPadding, rect.yMax - 1f,
                rect.width - LiquidPadding * 2f, 1f), lineColor, 1);
        }

        private void DrawLiquidSearch(Rect rect, float dt)
        {
            const string control = "cg:liquid-module-search";
            bool focused = GUI.GetNameOfFocusedControl() == control;
            var e = Event.current;
            bool hovered = MainPanelInputAllowed && e != null && rect.Contains(e.mousePosition);
            var interaction = GlassInteraction("liquid:search", rect, hovered ? 1f : 0f, dt, focused: focused);
            ImGuiRenderUtil.DrawSurface(rect, Color.clear, 12, GlassSurfaceRole.Input, interaction, AccentColor);

            var style = _searchInputStyle ??= new GUIStyle(InputStyle);
            style.normal.textColor = ImGuiRenderUtil.TextColor;
            style.focused.textColor = ImGuiRenderUtil.TextColor;
            style.padding = new RectOffset(14, string.IsNullOrEmpty(_searchText) ? 12 : 36, 0, 0);
            var clear = new Rect(rect.xMax - 30f, rect.y + 4f, 26f, rect.height - 8f);
            if (!string.IsNullOrEmpty(_searchText) && MainPanelInputAllowed && e != null &&
                e.type == EventType.MouseDown && e.button == 0 && clear.Contains(e.mousePosition))
            {
                _searchText = "";
                _listScroll = 0f;
                GUI.FocusControl(control);
                e.Use();
            }

            GUI.SetNextControlName(control);
            var previousBackground = GUI.backgroundColor;
            bool previousEnabled = GUI.enabled;
            GUI.backgroundColor = Color.clear;
            GUI.enabled = previousEnabled && MainPanelInputAllowed;
            string edited = GUI.TextField(rect, _searchText ?? "", style);
            GUI.enabled = previousEnabled;
            GUI.backgroundColor = previousBackground;
            if (edited != _searchText)
            {
                _searchText = edited;
                _listScroll = 0f;
                _categoryTransition = 0f;
            }

            if (string.IsNullOrEmpty(_searchText) && !focused)
            {
                var hint = SubStyle;
                hint.normal.textColor = ImGuiRenderUtil.SubTextColor;
                GUI.Label(new Rect(rect.x + 14f, rect.y, rect.width - 28f, rect.height),
                    "Search modules...", hint);
            }
            else if (!string.IsNullOrEmpty(_searchText))
            {
                var clearStyle = SubStyle;
                clearStyle.alignment = TextAnchor.MiddleCenter;
                clearStyle.normal.textColor = MainPanelInputAllowed &&
                    clear.Contains(e?.mousePosition ?? Vector2.zero)
                        ? AccentColor
                        : ImGuiRenderUtil.SubTextColor;
                GUI.Label(clear, "x", clearStyle);
                clearStyle.alignment = TextAnchor.MiddleLeft;
            }
        }

        private void DrawLiquidHeaderButton(Rect rect, string text, string key, float dt, bool close)
        {
            var e = Event.current;
            bool hovered = MainPanelInputAllowed && e != null && rect.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, key, hovered ? 1f : 0f, dt, 9f);
            ImGuiRenderUtil.DrawSurface(rect, new Color(1f, 1f, 1f, 0.045f + hover * 0.07f),
                11, close ? GlassSurfaceRole.CloseButton : GlassSurfaceRole.HeaderButton,
                GlassInteraction(key, rect, hover, dt), AccentColor);
            var style = SubStyle;
            style.alignment = TextAnchor.MiddleCenter;
            style.normal.textColor = hovered ? AccentColor : ImGuiRenderUtil.TextColor;
            GUI.Label(rect, text, style);
            style.alignment = TextAnchor.MiddleLeft;
            if (e == null || e.type != EventType.MouseDown || e.button != 0 || !hovered) return;
            if (close) ModuleManager.Instance.ToggleModule("ClickGui");
            else OpenGlobalSettings();
            e.Use();
        }

        private void DrawLiquidDock(Rect rect, float dt)
        {
            var groups = BuildGroups();
            if (groups.Count == 0 || rect.width <= 0f) return;
            int selected = groups.FindIndex(group => string.Equals(group.Category,
                _selectedCategory, StringComparison.OrdinalIgnoreCase));
            if (selected < 0)
            {
                selected = 0;
                _selectedCategory = groups[0].Category;
            }

            float cell = rect.width / groups.Count;
            int last = groups.Count - 1;
            var e = Event.current;
            bool cursorInside = MainPanelInputAllowed && e != null && rect.Contains(e.mousePosition);
            float pointerPosition = cursorInside
                ? (e.mousePosition.x - rect.x) / cell - 0.5f
                : selected;
            int pointerIndex = Mathf.Clamp(Mathf.RoundToInt(pointerPosition), 0, last);
            float lensPosition = selected;
            if (_dockPressedIndex >= 0)
            {
                lensPosition = _dockDragging ? pointerPosition : _dockPressedIndex;
                if (_dockDragging && e != null)
                {
                    float raw = (e.mousePosition.x - rect.x) / cell - 0.5f;
                    lensPosition = raw < 0f ? raw * 0.35f : raw > last ? last + (raw - last) * 0.35f : raw;
                }
            }
            else if (cursorInside && pointerIndex == selected)
            {
                // UIKit/FlClash hover magnet: only the selected lens leans, by 20%.
                lensPosition += (pointerPosition - selected) * 0.2f;
            }

            float targetCenter = rect.x + (lensPosition + 0.5f) * cell;
            float hoverPosition = pointerIndex + (pointerPosition - pointerIndex) * 0.2f;
            float hoverCenter = rect.x + (hoverPosition + 0.5f) * cell;
            if (!_dockInitialized)
            {
                _dockX.Reset(targetCenter);
                _dockHover.Reset(hoverCenter);
                _dockInitialized = true;
            }

            bool magnet = _dockPressedIndex < 0 && !_dockDropLift && cursorInside && pointerIndex == selected;
            _dockX.Configure(_dockDragging ? 1024f : magnet ? 584f : 246.74f,
                _dockDragging ? 57.6f : magnet ? 39.63f : 26.70f);
            _dockX.TargetValue = targetCenter;
            _dockHover.TargetValue = hoverCenter;
            if (_dockDropLift && Mathf.Abs(_dockX.CurrentValue - targetCenter) <= cell * 0.04f)
                _dockDropLift = false;
            _dockLift.TargetValue = _dockPressedIndex >= 0 || _dockDropLift ? 1f : 0f;
            _dockSwell.TargetValue = _dockPressedIndex >= 0 ? 1f : cursorInside ? 0.4f : 0f;
            _dockHoverShow = Mathf.MoveTowards(_dockHoverShow,
                cursorInside && _dockPressedIndex < 0 ? 1f : 0f, dt * 5f);
            _dockGlow = Mathf.MoveTowards(_dockGlow, _dockPressedIndex >= 0 ? 1f : 0f,
                dt * (_dockPressedIndex >= 0 ? 10f : 2f));
            _dockGlowSpread = Mathf.MoveTowards(_dockGlowSpread,
                _dockPressedIndex >= 0 ? 0f : 1f, dt * 2f);

            float velocity = _dockX.Velocity / cell;
            float acceleration = _dockX.Acceleration / cell;
            float braking = Mathf.Max(0f, -acceleration * Mathf.Sign(velocity));
            _dockJelly.TargetValue = 0.2f * DockSaturate(Mathf.Abs(velocity) / 3f) -
                0.15f * DockSaturate(braking / 25f);
            _dockX.Update(dt);
            _dockHover.Update(dt);
            _dockLift.Update(dt);
            _dockSwell.Update(dt);
            _dockJelly.Update(dt);

            float swell = Mathf.Max(0f, _dockSwell.CurrentValue);
            float barScale = 1f + Mathf.Min(0.25f, 16f / rect.width) * swell;
            var barRect = ScaleRect(rect, barScale, barScale);
            var barInteraction = LiquidGlassInteraction.Basic(cursorInside ? 1f : 0f);
            barInteraction.GlowCenter = _dockGlowAt + rect.position - barRect.position;
            barInteraction.Glow = _dockGlow;
            barInteraction.GlowSpread = _dockGlowSpread;
            barInteraction.GlowReach = 28f;
            ImGuiRenderUtil.DrawSurface(barRect, new Color(1f, 1f, 1f, 0.035f), 22,
                GlassSurfaceRole.Island, barInteraction, AccentColor);

            if (_dockHoverShow > 0.001f)
            {
                float hoverWidth = cell - 6f;
                var hoverRect = new Rect(_dockHover.CurrentValue - hoverWidth * 0.5f,
                    rect.y + 4f, hoverWidth, rect.height - 8f);
                var color = ImGuiRenderUtil.TextColor;
                color.a = 0.025f * Mathf.Clamp01(_dockHoverShow);
                ImGuiRenderUtil.DrawRoundedRect(hoverRect, color);
            }

            float lift = Mathf.Clamp01(_dockLift.CurrentValue);
            float stretch = Mathf.Clamp(_dockJelly.CurrentValue, -0.12f, 0.2f);
            float growth = 16f * lift;
            float lensWidth = (cell - 6f + growth) * (1f + stretch);
            float lensHeight = Mathf.Max(1f,
                (rect.height - 8f + growth) * (1f - stretch * 1.4f));
            var lens = new Rect(_dockX.CurrentValue - lensWidth * 0.5f,
                rect.center.y - lensHeight * 0.5f, lensWidth, lensHeight);
            var platter = Color.Lerp(ImGuiRenderUtil.BackgroundColor, AccentColor,
                GuiAppearance.IsLight ? 0.16f : 0.24f);
            // Keep the stationary selected chip as tinted glass; the lifted pressed state
            // is rendered by the lens shader, so this backing should not read as a white tile.
            platter.a = 0f;
            if (platter.a > 0.001f) ImGuiRenderUtil.DrawRoundedRect(lens, platter);
            if (lift > 0.001f)
            {
                LiquidGlassRenderer.DrawShadow(lens, Mathf.RoundToInt(lensHeight * 0.5f), lift * 0.12f);
                LiquidGlassRenderer.Draw(lens, Mathf.RoundToInt(lensHeight * 0.5f),
                    LiquidGlassStyle.Lens.Scale(lift).Themed(GuiAppearance.IsLight),
                    LiquidGlassInteraction.Basic(cursorInside ? 1f : 0f), clipRect: ImGuiRenderUtil.GlassClip);
            }

            while (_dockParallax.Count < groups.Count)
                _dockParallax.Add(new SpringAnimation(584f, 1f, 39.63f, 0f));
            int liftedIndex = Mathf.Clamp(Mathf.RoundToInt((_dockX.CurrentValue - rect.x) / cell - 0.5f),
                0, last);
            for (int i = 0; i < groups.Count; i++)
            {
                float offset = cursorInside ? pointerPosition - i : 0f;
                _dockParallax[i].TargetValue = Mathf.Abs(offset) > 0.5f ? 0f : offset * 0.1f;
                _dockParallax[i].Update(dt);
                float parallax = _dockParallax[i].CurrentValue;
                bool isSelected = i == selected;
                float itemLift = i == liftedIndex ? lift : 0f;
                var item = new Rect(rect.x + (i + parallax) * cell,
                    rect.y - itemLift, cell, rect.height);
                var style = CategoryStyle;
                style.alignment = TextAnchor.MiddleCenter;
                int baseSize = Mathf.Max(6, Mathf.RoundToInt(ImGuiRenderUtil.SubFontSize));
                style.fontSize = Mathf.RoundToInt(baseSize * (1f + itemLift * 0.16f));
                style.normal.textColor = isSelected
                    ? AccentColor
                    : cursorInside && i == pointerIndex ? ImGuiRenderUtil.TextColor : ImGuiRenderUtil.SubTextColor;
                GUI.Label(item, Ellipsis(groups[i].Category, style, Mathf.Max(0f, cell - 12f)), style);
                style.fontSize = baseSize;
                style.alignment = TextAnchor.MiddleLeft;
            }

            HandleDockInput(groups, rect, cell);
        }

        private void HandleDockInput(IReadOnlyList<(string Category, List<Module> Modules)> groups,
            Rect rect, float cell)
        {
            var e = Event.current;
            if (e == null) return;
            if (e.type == EventType.MouseDown && e.button == 0 &&
                MainPanelInputAllowed && rect.Contains(e.mousePosition))
            {
                CancelPointerCapture();
                _pointerCapture = PointerCapture.Dock;
                _dockPressedIndex = Mathf.Clamp(Mathf.FloorToInt((e.mousePosition.x - rect.x) / cell),
                    0, groups.Count - 1);
                _dockPressX = e.mousePosition.x;
                _dockDragging = false;
                _dockDropLift = false;
                _dockGlowAt = e.mousePosition - rect.position;
                _dockGlowSpread = 0f;
                e.Use();
            }
            else if (_dockPressedIndex >= 0 && _pointerCapture == PointerCapture.Dock &&
                e.type == EventType.MouseDrag && e.button == 0)
            {
                if (Mathf.Abs(e.mousePosition.x - _dockPressX) >= 6f) _dockDragging = true;
                _dockGlowAt = e.mousePosition - rect.position;
                e.Use();
            }
            else if (_dockPressedIndex >= 0 && e.type == EventType.MouseUp && e.button == 0)
            {
                int index = _dockDragging
                    ? Mathf.Clamp(Mathf.RoundToInt((e.mousePosition.x - rect.x) / cell - 0.5f),
                        0, groups.Count - 1)
                    : _dockPressedIndex;
                _dockPressedIndex = -1;
                _dockDragging = false;
                if (_pointerCapture == PointerCapture.Dock) _pointerCapture = PointerCapture.None;
                _dockGlowAt = e.mousePosition - rect.position;
                SelectCategory(groups[index].Category);
                _dockDropLift = true;
                e.Use();
            }
        }

        private static float DockSaturate(float value) =>
            1f - 2f / ((float)Math.Exp(2f * value) + 1f);

        private static Rect ScaleRect(Rect rect, float x, float y)
        {
            float width = rect.width * x;
            float height = rect.height * y;
            return new Rect(rect.center.x - width * 0.5f, rect.center.y - height * 0.5f, width, height);
        }

        private void DrawLiquidModules(Rect viewport, float dt)
        {
            var groups = BuildGroups();
            if (groups.Count == 0) return;
            int selected = groups.FindIndex(group => string.Equals(group.Category,
                _selectedCategory, StringComparison.OrdinalIgnoreCase));
            if (selected < 0) selected = 0;
            string query = (_searchText ?? "").Trim();
            List<Module> modules = query.Length == 0
                ? groups[selected].Modules
                : groups.SelectMany(group => group.Modules).Where(module =>
                    module.Name.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    module.Category.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 ||
                    (module.Description ?? "").IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0)
                    .OrderBy(module => module.Name, StringComparer.Ordinal).ToList();

            _categoryTransition = Mathf.MoveTowards(_categoryTransition, 1f, dt * 4.55f);
            float transition = Mathf.Clamp01(_categoryTransition);
            var previousColor = GUI.color;
            GUI.color = new Color(previousColor.r, previousColor.g, previousColor.b,
                previousColor.a * transition);
            var animatedViewport = new Rect(viewport.x, viewport.y + (1f - transition) * 7f,
                viewport.width, viewport.height);
            try
            {
                float contentWidth = Mathf.Max(0f, viewport.width - ScrollbarReserve);
                int columns = LiquidModuleColumns(contentWidth);
                int rows = Mathf.CeilToInt(modules.Count / (float)columns);
                float contentHeight = LiquidRowsHeight(rows);
                HandleWheel(viewport, contentHeight, ref _listScroll, !_listInputBlocked);
                bool pointerInsideViewport = MainPanelInputAllowed && Event.current != null &&
                    viewport.Contains(Event.current.mousePosition);
                var previousClip = ImGuiRenderUtil.PushGlassClip(viewport);
                try
                {
                    GUI.BeginGroup(animatedViewport);
                    GUI.BeginGroup(new Rect(0f, -_listScroll, contentWidth,
                        Mathf.Max(viewport.height, contentHeight)));
                    float cardWidth = columns > 1
                        ? (contentWidth - LiquidCardSpacing * (columns - 1)) / columns
                        : contentWidth;
                    var cardHover = new float[modules.Count];
                    var cardRects = new Rect[modules.Count];
                    for (int i = 0; i < modules.Count; i++)
                    {
                        int column = i % columns;
                        int row = i / columns;
                        var baseRect = new Rect(column * (cardWidth + LiquidCardSpacing),
                            row * (LiquidCardHeight + LiquidCardSpacing), cardWidth, LiquidCardHeight);
                        cardRects[i] = baseRect;
                        var e = Event.current;
                        bool hovered = pointerInsideViewport && e != null && baseRect.Contains(e.mousePosition);
                        string key = modules[i].Name;
                        if (!_liquidCardHoverSprings.TryGetValue(key, out var spring))
                        {
                            spring = new SpringAnimation(420f, 1f, 24f, 0f);
                            _liquidCardHoverSprings[key] = spring;
                        }
                        spring.TargetValue = hovered ? 1f : 0f;
                        if (e != null && e.type == EventType.Repaint) spring.Update(dt);
                        cardHover[i] = spring.CurrentValue;
                    }
                    for (int i = 0; i < modules.Count; i++)
                    {
                        int column = i % columns;
                        int row = i / columns;
                        float pushX = 0f;
                        float pushY = 0f;
                        for (int j = 0; j < modules.Count; j++)
                        {
                            if (i == j || cardHover[j] <= 0.001f) continue;
                            int otherColumn = j % columns;
                            int otherRow = j / columns;
                            if (otherRow == row && otherColumn != column)
                                pushX += Mathf.Sign(column - otherColumn) * 5f * cardHover[j];
                            if (otherColumn == column && otherRow != row)
                                pushY += Mathf.Sign(row - otherRow) * 5f * cardHover[j];
                        }
                        var shifted = cardRects[i];
                        shifted.x += pushX;
                        shifted.y += pushY;
                        DrawLiquidModuleCard(shifted, cardRects[i], modules[i], query.Length > 0,
                            pointerInsideViewport, dt, cardHover[i]);
                    }
                    GUI.EndGroup();
                    if (modules.Count == 0)
                    {
                        var empty = SubStyle;
                        empty.alignment = TextAnchor.MiddleCenter;
                        empty.normal.textColor = ImGuiRenderUtil.SubTextColor;
                        GUI.Label(new Rect(0f, 0f, contentWidth, viewport.height),
                            "No modules match your search.", empty);
                        empty.alignment = TextAnchor.MiddleLeft;
                    }
                    GUI.EndGroup();
                    DrawScrollbar(viewport, contentHeight, ref _listScroll,
                        ref _listScrollbarDragging, ref _listScrollbarGrabOffset,
                        PointerCapture.ListScrollbar, !_listInputBlocked, dt);
                }
                finally
                {
                    ImGuiRenderUtil.PopGlassClip(previousClip);
                }
            }
            finally
            {
                GUI.color = previousColor;
            }
        }

        private void DrawLiquidModuleCard(Rect rect, Rect hitRect, Module module, bool searching,
            bool pointerInsideViewport, float dt, float hover)
        {
            var e = Event.current;
            bool hovered = pointerInsideViewport && e != null && hitRect.Contains(e.mousePosition);
            if (hovered) _hoveredModule = module;
            float scale = 1f + Mathf.Clamp(hover, 0f, 1.15f) * 0.045f;
            float width = rect.width * scale;
            float height = rect.height * scale;
            var card = new Rect(rect.center.x - width * 0.5f, rect.center.y - height * 0.5f, width, height);
            bool settingsOpen = _settingsModule == module;
            var interaction = GlassInteraction("liquid:module:" + module.Name, card, Mathf.Clamp01(hover), dt,
                settingsOpen, module.IsEnabled);
            ImGuiRenderUtil.DrawSurface(card,
                new Color(1f, 1f, 1f, (settingsOpen ? 0.16f : 0.08f) + hover * 0.05f),
                16, GlassSurfaceRole.Module, interaction, AccentColor);

            if (module.IsEnabled)
                ImGuiRenderUtil.DrawRoundedRect(new Rect(card.x + 14f, card.y + 12f, 3f, 20f), AccentColor, 2);
            var title = RowStyle;
            title.normal.textColor = module.IsEnabled || hovered
                ? ImGuiRenderUtil.TextColor
                : ImGuiRenderUtil.SubTextColor;
            title.fontStyle = module.IsEnabled ? FontStyle.Bold : FontStyle.Normal;
            float titleWidth = Mathf.Max(0f, card.width - 100f);
            GUI.Label(new Rect(card.x + 24f, card.y + 6f, titleWidth, 30f),
                Ellipsis(module.Name, title, titleWidth), title);

            var capsule = new Rect(card.xMax - 66f, card.y + 10f, 52f, 32f);
            float toggle = ToggleMotion("module:" + module.Name, module.IsEnabled, dt);
            var toggleInteraction = GlassInteraction("liquid:toggle:" + module.Name, capsule,
                hovered ? 1f : 0f, dt, enabled: module.IsEnabled);
            ImGuiRenderUtil.DrawToggle(capsule, toggle, AccentColor, toggleInteraction);

            var description = SubStyle;
            description.normal.textColor = ImGuiRenderUtil.SubTextColor;
            float textWidth = Mathf.Max(0f, card.width - 38f);
            string secondary = searching ? module.Category + "  ·  " + module.Description : module.Description;
            GUI.Label(new Rect(card.x + 18f, card.y + 42f, textWidth, 28f),
                Ellipsis(secondary, description, textWidth), description);

            if (e == null) return;
            if (!hovered || e.type != EventType.MouseDown) return;
            if (e.button == 0) ModuleManager.Instance.ToggleModule(module.Name);
            else if (e.button == 1)
            {
                if (settingsOpen) CloseSettings();
                else OpenSettings(module);
            }
            else return;
            e.Use();
        }

        private void DrawLiquidFooter(float panelWidth, float panelHeight)
        {
            int enabled = ModuleManager.Instance.GetAllModules().Count(module => module.IsEnabled);
            var style = HintStyle;
            style.alignment = TextAnchor.MiddleLeft;
            style.normal.textColor = ImGuiRenderUtil.SubTextColor;
            GUI.Label(new Rect(LiquidPadding, panelHeight - LiquidFooterHeight,
                panelWidth * 0.45f, LiquidFooterHeight), $"{enabled} modules enabled", style);
            style.alignment = TextAnchor.MiddleRight;
            GUI.Label(new Rect(panelWidth * 0.45f, panelHeight - LiquidFooterHeight,
                panelWidth * 0.55f - LiquidPadding, LiquidFooterHeight),
                string.IsNullOrEmpty(_searchText)
                    ? "Left-click: toggle   ·   Right-click: settings   ·   RShift: close"
                    : "Searching all categories   ·   Esc: close", style);
        }
    }
}
