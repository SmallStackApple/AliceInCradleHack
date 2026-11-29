using AliceInCradleHack.config;
using AliceInCradleHack.config.group;
using AliceInCradleHack.features.global;
using AliceInCradleHack.module.modules.client.island;
using AliceInCradleHack.utils.animation;
using AliceInCradleHack.utils.combat;
using AliceInCradleHack.utils.client;
using Newtonsoft.Json.Linq;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using UnityEngine;
using ValueType = AliceInCradleHack.config.ValueType;

namespace AliceInCradleHack.module.modules.client.clickgui
{
    /// <summary>
    /// Island-style ClickGUI core: holds open state, layout measurement (percentage of the
    /// screen size), rendering and cursor management. The interactive content is drawn by
    /// <see cref="ClickGuiBehaviour"/> (which receives all OnGUI event types); when attached,
    /// <see cref="DynamicIsland"/> animates the panel rect itself.
    /// </summary>
    public class ClickGui
    {
        public static readonly ClickGui Instance = new();

        private const string CursorFlagKey = "AliceInCradleHack.ClickGui";

        private const float HeaderHeight = 38f;
        private const float FooterHeight = 24f;
        private const float RowHeight = 34f;
        private const float RowSpacing = 8f;
        private const float ListPadding = 12f;
        private const float SettingsRowHeight = 32f;
        private const float SettingsControlRowHeight = 56f;
        private const float SettingsLabelHeight = 20f;
        private const float GroupHeaderHeight = 26f;
        private const float DrawerPadding = 10f;
        private const float ScrollbarReserve = 9f;

        private static readonly string[] CategoryOrder = { "Client", "Combat", "Movement", "Player", "Visual", "Misc" };

        // Settings pushed by ModuleClickGui / ModuleDynamicIsland (percentages of the screen).
        public bool AttachToIsland { get; set; } = true;
        public float OffsetYPercent { get; set; } = 6f;
        public float ListWidthPercent { get; set; } = 42f;
        public float SettingsWidthPercent { get; set; } = 32f;
        public float MaxHeightPercent { get; set; } = 60f;

        public bool IsOpen { get; private set; }

        /// <summary>True while the close animation is still playing (content fading, island shrinking back).</summary>
        public bool IsClosing => _closing;

        /// <summary>1 = full panel; shrinks toward the island's resting pill shape while closing.</summary>
        public float IslandMorph => _closing ? Mathf.Clamp01(_openAnim.CurrentValue) : 1f;

        private bool _closing;
        private Module _settingsModule;
        private Config _settingsConfig;
        private Config _drawerConfig;
        private Module _hoveredModule;
        private string _selectedCategory;
        private float _categoryScroll;
        private float _listScroll;
        private float _settingsScroll;
        private bool _categoryScrollbarDragging;
        private bool _listScrollbarDragging;
        private bool _settingsScrollbarDragging;
        private float _categoryScrollbarGrabOffset;
        private float _listScrollbarGrabOffset;
        private float _settingsScrollbarGrabOffset;
        private bool _listInputBlocked;

        private readonly Dictionary<string, float> _hoverAnim = new();
        private readonly Dictionary<string, float> _toggleAnim = new();
        private readonly Dictionary<string, string> _textBuffers = new();
        private readonly Dictionary<Type, string[]> _enumChoices = new();
        private readonly HashSet<string> _collapsedGroups = new();
        private string _expandedMultiChoice;

        private Value _activeSlider;
        private Value<string> _bindCapture;

        // Standalone (non-attached) open/close animation.
        private readonly SpringAnimation _widthAnim = new(300f, 1.2f, 20f, 200f);
        private readonly SpringAnimation _heightAnim = new(300f, 1.2f, 20f, 32f);
        private readonly SpringAnimation _openAnim = new(250f, 1.0f, 22f, 0f);
        private readonly SpringAnimation _settingsAnim = new(320f, 1.0f, 26f, 0f);
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private long _lastFrameMs;

        // Cursor state.
        private bool _cursorFlagAdded;
        private bool _forcedOsCursor;
        private bool _prevCursorVisible = true;
        private CursorLockMode _prevLockState = CursorLockMode.None;
        private bool _lockStateSaved;

        // Config persistence (throttled).
        private readonly HashSet<Config> _dirtyConfigs = new();
        private long _lastChangeMs;

        private GUIStyle _titleStyle;
        private GUIStyle _rowStyle;
        private GUIStyle _subStyle;
        private GUIStyle _categoryStyle;
        private GUIStyle _inputStyle;
        private GUIStyle _hintStyle;

        private ClickGui() { }

        #region Open / Close / Cursor

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            _closing = false;
            ClickGuiBehaviour.EnsureCreated();
            AcquireCursor();
            _lastFrameMs = 0L;
            if (!EffectiveAttached)
            {
                // Standalone mode: start from a small pill and expand.
                var size = Measure();
                _widthAnim.Reset(Mathf.Min(200f, size.Width));
                _heightAnim.Reset(32f);
                _openAnim.Reset(0f);
            }
            _openAnim.TargetValue = 1f;
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _closing = true;
            _settingsModule = null;
            _settingsConfig = null;
            _drawerConfig = null;
            _expandedMultiChoice = null;
            _settingsAnim.Reset(0f);
            _categoryScrollbarDragging = false;
            _listScrollbarDragging = false;
            _settingsScrollbarDragging = false;
            _activeSlider = null;
            _bindCapture = null;
            _openAnim.TargetValue = 0f;
            ReleaseCursor();
            FlushDirty();
        }

        /// <summary>Whether the ClickGUI behaviour needs to keep drawing this frame.</summary>
        public bool ShouldRender => IsOpen || _closing || (!EffectiveAttached && _openAnim.CurrentValue > 0.01f);

        private bool EffectiveAttached => AttachToIsland && DynamicIsland.Instance.Enabled;

        private void AcquireCursor()
        {
            _cursorFlagAdded = false;
            _forcedOsCursor = false;
            _lockStateSaved = false;
            try
            {
                _prevLockState = Cursor.lockState;
                _lockStateSaved = true;
                Cursor.lockState = CursorLockMode.None;
                // Prefer the game's own cursor (refcounted flagger; keeps the original look).
                if (XX.CURS.Active != null)
                {
                    XX.CURS.Active.Add(CursorFlagKey);
                    _cursorFlagAdded = true;
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"Failed to activate game cursor, falling back to OS cursor: {ex.Message}");
                ForceOsCursor();
            }
        }

        /// <summary>
        /// Called every rendered frame while open: the game cursor flag can take a frame to
        /// apply or drop mid-session, so fall back to (or restore from) the OS cursor here.
        /// </summary>
        private void MaintainCursor()
        {
            if (!IsOpen) return;
            bool gameCursorActive = false;
            if (_cursorFlagAdded)
            {
                try { gameCursorActive = XX.CURS.isActive(); } catch { }
            }
            if (!gameCursorActive)
            {
                ForceOsCursor();
            }
            else if (_forcedOsCursor)
            {
                try { Cursor.visible = _prevCursorVisible; } catch { }
                _forcedOsCursor = false;
            }
        }

        private void ForceOsCursor()
        {
            if (_forcedOsCursor) return;
            try
            {
                _prevCursorVisible = Cursor.visible;
                Cursor.visible = true;
                _forcedOsCursor = true;
            }
            catch { }
        }

        private void ReleaseCursor()
        {
            if (_cursorFlagAdded)
            {
                try { XX.CURS.Active?.Rem(CursorFlagKey); } catch { }
                _cursorFlagAdded = false;
            }
            if (_forcedOsCursor)
            {
                try { Cursor.visible = _prevCursorVisible; } catch { }
                _forcedOsCursor = false;
            }
            if (_lockStateSaved)
            {
                try { Cursor.lockState = _prevLockState; } catch { }
                _lockStateSaved = false;
            }
        }

        #endregion

        #region Layout / Measure

        private float ListWidth => Mathf.Max(620f, Screen.width * ListWidthPercent / 100f);
        private float MaxPanelHeight => Mathf.Max(240f, Screen.height * MaxHeightPercent / 100f);

        private float DrawerWidth(float panelWidth)
        {
            return panelWidth * Mathf.Clamp(SettingsWidthPercent, 0f, 33.333f) / 100f;
        }

        private List<(string Category, List<Module> Modules)> BuildGroups()
        {
            var map = new Dictionary<string, List<Module>>(StringComparer.OrdinalIgnoreCase);
            var order = new List<string>();
            foreach (var module in ModuleManager.Instance.GetAllModules())
            {
                if (!map.TryGetValue(module.Category, out var list))
                {
                    list = new List<Module>();
                    map[module.Category] = list;
                    order.Add(module.Category);
                }
                list.Add(module);
            }
            order.Sort((a, b) =>
            {
                int ia = Array.FindIndex(CategoryOrder, c => string.Equals(c, a, StringComparison.OrdinalIgnoreCase));
                int ib = Array.FindIndex(CategoryOrder, c => string.Equals(c, b, StringComparison.OrdinalIgnoreCase));
                if (ia < 0) ia = CategoryOrder.Length;
                if (ib < 0) ib = CategoryOrder.Length;
                return ia != ib ? ia.CompareTo(ib) : string.CompareOrdinal(a, b);
            });
            foreach (var list in map.Values)
                list.Sort((x, y) => string.CompareOrdinal(x.Name, y.Name));
            return order.Select(c => (c, map[c])).ToList();
        }

        private static float MeasureRowsHeight(int rowCount)
        {
            return rowCount > 0 ? rowCount * RowHeight + (rowCount - 1) * RowSpacing : 0f;
        }

        /// <summary>Current panel content size (without island padding), in pixels.</summary>
        public IHudElement.Size Measure()
        {
            // Use the fullest category so switching categories never resizes the panel.
            var groups = BuildGroups();
            float rowsHeight = MeasureRowsHeight(groups.Count);
            foreach (var group in groups)
                rowsHeight = Mathf.Max(rowsHeight, MeasureRowsHeight(group.Modules.Count));

            // The settings drawer overlays the panel, so opening it never changes the GUI size.
            float contentHeight = HeaderHeight + rowsHeight + FooterHeight + ListPadding;
            return new IHudElement.Size(ListWidth, Mathf.Min(contentHeight, MaxPanelHeight));
        }

        #endregion

        #region Render entry

        /// <summary>Called by <see cref="ClickGuiBehaviour"/> for every OnGUI event.</summary>
        public void RenderFrame()
        {
            long now = _clock.ElapsedMilliseconds;
            float dt = _lastFrameMs == 0L ? 0.016f : Math.Min((now - _lastFrameMs) / 1000f, 0.05f);
            _lastFrameMs = now;

            FlushDirtyThrottled();
            MaintainCursor();

            var e = Event.current;
            if (e != null)
            {
                HandleBindCapture(e);
                HandleEscape(e);
                // While closing, the panel is non-interactive: swallow mouse input.
                if (_closing && e.type is EventType.MouseDown or EventType.MouseUp or EventType.MouseDrag or EventType.ScrollWheel)
                    e.Use();
            }

            bool attached = (IsOpen || _closing) && EffectiveAttached;
            var size = Measure();
            Rect panel;
            float alpha;
            _openAnim.Update(dt);
            _settingsAnim.Update(dt);
            if (_settingsAnim.TargetValue <= 0f && _settingsAnim.CurrentValue <= 0.01f)
            {
                _settingsAnim.Reset(0f);
                _drawerConfig = null;
            }
            if (attached)
            {
                panel = DynamicIsland.Instance.CurrentIslandRect;
                // Quadratic fade: content disappears early in the shrink so it never clips.
                float open = Mathf.Clamp01(_openAnim.CurrentValue);
                alpha = Mathf.Clamp01(DynamicIsland.Instance.TransitionProgress) * open * open;
            }
            else
            {
                _widthAnim.TargetValue = size.Width;
                _heightAnim.TargetValue = size.Height;
                _widthAnim.Update(dt);
                _heightAnim.Update(dt);
                float w = Mathf.Max(1f, _widthAnim.CurrentValue);
                float h = Mathf.Max(1f, _heightAnim.CurrentValue);
                float x = (Screen.width - w) / 2f;
                float y = DynamicIsland.Instance.TopMargin + Screen.height * OffsetYPercent / 100f;
                panel = new Rect(x, y, w, h);
                alpha = Mathf.Clamp01(_openAnim.CurrentValue);
            }

            if (_closing && _openAnim.CurrentValue <= 0.01f)
            {
                // Close animation finished: hide the HUD element so the island resumes.
                _closing = false;
                return;
            }

            Render(panel, dt, alpha);
        }

        private void Render(Rect panel, float dt, float alpha)
        {
            var previousColor = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha);
            try
            {
                // Panel background (on top of the island's own translucent background when attached).
                var bg = ImGuiRenderUtil.BackgroundColor;
                float panelOpacity = Mathf.Clamp01(ImGuiRenderUtil.BackgroundOpacity * 3f);
                int radius = Mathf.Max(1, Mathf.RoundToInt(Mathf.Min(18f, panel.height / 2f)));
                ImGuiRenderUtil.DrawRoundedRect(panel, new Color(bg.r, bg.g, bg.b, bg.a * panelOpacity * alpha), radius);

                GUI.BeginGroup(panel);
                try
                {
                    _hoveredModule = null;
                    DrawHeader(panel.width);
                    float innerY = HeaderHeight;
                    float innerH = Mathf.Max(0f, panel.height - HeaderHeight - FooterHeight - ListPadding);
                    var listRect = new Rect(ListPadding, innerY, panel.width - ListPadding * 2f, innerH);

                    float drawerWidth = DrawerWidth(panel.width);
                    float drawerProgress = Mathf.Clamp01(_settingsAnim.CurrentValue);
                    var drawerRect = new Rect(
                        panel.width - drawerWidth * drawerProgress,
                        DrawerPadding,
                        drawerWidth,
                        Mathf.Max(0f, panel.height - DrawerPadding * 2f));
                    var e = Event.current;
                    _listInputBlocked = _drawerConfig != null && drawerProgress > 0.01f &&
                        e != null && drawerRect.Contains(e.mousePosition);

                    DrawModuleList(listRect, dt);
                    DrawFooter(panel.width, panel.height);
                    if (_drawerConfig != null && drawerProgress > 0.001f)
                    {
                        DrawSettingsDrawer(drawerRect, dt, drawerProgress);
                    }
                }
                finally
                {
                    GUI.EndGroup();
                }
            }
            finally
            {
                GUI.color = previousColor;
            }
        }

        private void DrawHeader(float panelWidth)
        {
            var rect = new Rect(ListPadding + 2f, 0f, panelWidth - ListPadding * 2f - 4f, HeaderHeight);
            var titleRect = new Rect(rect.x, rect.y, Mathf.Max(0f, rect.width - 118f), rect.height);
            var titleStyle = TitleStyle;
            if (_bindCapture != null)
            {
                titleStyle.normal.textColor = AccentColor;
                GUI.Label(titleRect, "Press a key to bind...  (Esc to cancel)", titleStyle);
            }
            else
            {
                titleStyle.normal.textColor = ImGuiRenderUtil.TextColor;
                GUI.Label(titleRect, $"<color={WatermarkHudElement.ClientNameColorHex}><b>{Client.ClientName}</b></color> ClickGUI", titleStyle);
            }

            var e = Event.current;
            var settingsRect = new Rect(rect.xMax - 102f, rect.y + 7f, 58f, 24f);
            bool settingsHovered = e != null && settingsRect.Contains(e.mousePosition);
            ImGuiRenderUtil.DrawRoundedRect(settingsRect,
                new Color(1f, 1f, 1f, settingsHovered ? 0.13f : 0.06f), 6);
            var hintStyle = HintStyle;
            hintStyle.normal.textColor = settingsHovered ? AccentColor : ImGuiRenderUtil.SubTextColor;
            hintStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(settingsRect, "Settings", hintStyle);
            if (e != null && e.type == EventType.MouseDown && e.button == 0 && settingsHovered)
            {
                OpenGlobalSettings();
                e.Use();
            }

            hintStyle.normal.textColor = ImGuiRenderUtil.SubTextColor;
            GUI.Label(new Rect(rect.xMax - 38f, rect.y, 38f, rect.height), "RShift", hintStyle);
            hintStyle.alignment = TextAnchor.MiddleLeft;
        }

        private void DrawFooter(float panelWidth, float panelHeight)
        {
            string text = _settingsModule != null
                ? $"{_settingsModule.Name} - {_settingsModule.Description}"
                : _settingsConfig != null
                    ? $"{_settingsConfig.Name} - {_settingsConfig.Description}"
                    : _hoveredModule?.Description;
            if (string.IsNullOrEmpty(text)) return;
            var style = SubStyle;
            style.normal.textColor = ImGuiRenderUtil.SubTextColor;
            GUI.Label(new Rect(ListPadding + 2f, panelHeight - FooterHeight, panelWidth - ListPadding * 2f - 4f, FooterHeight), text, style);
        }

        #endregion

        #region Module list

        private void DrawModuleList(Rect viewport, float dt)
        {
            var groups = BuildGroups();
            if (groups.Count == 0) return;

            int selectedIndex = groups.FindIndex(g =>
                string.Equals(g.Category, _selectedCategory, StringComparison.OrdinalIgnoreCase));
            if (selectedIndex < 0)
            {
                selectedIndex = 0;
                _selectedCategory = groups[0].Category;
                _listScroll = 0f;
            }

            float categoryWidth = Mathf.Clamp(viewport.width * 0.19f, 96f, 132f);
            const float columnSpacing = 12f;
            var categoryViewport = new Rect(viewport.x, viewport.y, categoryWidth, viewport.height);
            var moduleViewport = new Rect(viewport.x + categoryWidth + columnSpacing, viewport.y,
                Mathf.Max(0f, viewport.width - categoryWidth - columnSpacing), viewport.height);

            DrawCategoryList(categoryViewport, groups, dt);
            DrawSelectedCategoryModules(moduleViewport, groups[selectedIndex].Modules, dt);
        }

        private void DrawCategoryList(Rect viewport,
            List<(string Category, List<Module> Modules)> groups, float dt)
        {
            float contentHeight = MeasureRowsHeight(groups.Count);
            HandleWheel(viewport, contentHeight, ref _categoryScroll, !_listInputBlocked);
            float contentWidth = Mathf.Max(0f, viewport.width - ScrollbarReserve);

            GUI.BeginGroup(viewport);
            GUI.BeginGroup(new Rect(0f, -_categoryScroll, contentWidth,
                Mathf.Max(viewport.height, contentHeight)));
            float y = 0f;
            foreach (var group in groups)
            {
                DrawCategoryRow(new Rect(0f, y, contentWidth, RowHeight), group.Category, dt);
                y += RowHeight + RowSpacing;
            }
            GUI.EndGroup();
            GUI.EndGroup();
            DrawScrollbar(viewport, contentHeight, ref _categoryScroll,
                ref _categoryScrollbarDragging, ref _categoryScrollbarGrabOffset, !_listInputBlocked);
        }

        private void DrawCategoryRow(Rect rect, string category, float dt)
        {
            var e = Event.current;
            bool selected = string.Equals(category, _selectedCategory, StringComparison.OrdinalIgnoreCase);
            bool hovered = !_listInputBlocked && e != null && rect.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, "category:" + category, hovered ? 1f : 0f, dt, 7f);
            ImGuiRenderUtil.DrawRoundedRect(rect,
                new Color(1f, 1f, 1f, (selected ? 0.12f : 0.025f) + hover * 0.06f), 6);

            var style = CategoryStyle;
            style.normal.textColor = selected
                ? AccentColor
                : (hovered ? ImGuiRenderUtil.TextColor : ImGuiRenderUtil.SubTextColor);
            string label = category.ToUpperInvariant();
            GUI.Label(new Rect(rect.x + 10f, rect.y, Mathf.Max(0f, rect.width - 16f), rect.height),
                Ellipsis(label, style, Mathf.Max(0f, rect.width - 16f)), style);

            if (e != null && e.type == EventType.MouseDown && e.button == 0 && hovered)
            {
                SelectCategory(category);
                e.Use();
            }
        }

        private void SelectCategory(string category)
        {
            if (string.Equals(_selectedCategory, category, StringComparison.OrdinalIgnoreCase)) return;
            _selectedCategory = category;
            _listScroll = 0f;
            _listScrollbarDragging = false;
            CloseSettings();
        }

        private void DrawSelectedCategoryModules(Rect viewport, List<Module> modules, float dt)
        {
            float contentHeight = MeasureRowsHeight(modules.Count);
            HandleWheel(viewport, contentHeight, ref _listScroll, !_listInputBlocked);
            float contentWidth = Mathf.Max(0f, viewport.width - ScrollbarReserve);

            GUI.BeginGroup(viewport);
            GUI.BeginGroup(new Rect(0f, -_listScroll, contentWidth,
                Mathf.Max(viewport.height, contentHeight)));
            float y = 0f;
            foreach (var module in modules)
            {
                DrawModuleRow(new Rect(0f, y, contentWidth, RowHeight), module, dt);
                y += RowHeight + RowSpacing;
            }
            GUI.EndGroup();
            GUI.EndGroup();
            DrawScrollbar(viewport, contentHeight, ref _listScroll,
                ref _listScrollbarDragging, ref _listScrollbarGrabOffset, !_listInputBlocked);
        }

        private void DrawModuleRow(Rect rect, Module module, float dt)
        {
            var e = Event.current;
            bool hovered = !_listInputBlocked && e != null && rect.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, "m:" + module.Name, hovered ? 1f : 0f, dt, 6f);
            if (hovered) _hoveredModule = module;

            bool settingsOpen = _settingsModule == module;
            float baseAlpha = settingsOpen ? 0.10f : 0.035f;
            ImGuiRenderUtil.DrawRoundedRect(rect,
                new Color(1f, 1f, 1f, baseAlpha + hover * 0.065f), 6);

            var accent = AccentColor;
            var style = RowStyle;
            style.normal.textColor = module.IsEnabled
                ? ImGuiRenderUtil.TextColor
                : (hovered ? ImGuiRenderUtil.TextColor : ImGuiRenderUtil.SubTextColor);
            style.fontStyle = module.IsEnabled ? FontStyle.Bold : FontStyle.Normal;
            float labelWidth = Mathf.Max(0f, rect.width - 62f);
            GUI.Label(new Rect(rect.x + 11f, rect.y, labelWidth, rect.height),
                Ellipsis(module.Name, style, labelWidth), style);

            var capsule = new Rect(rect.xMax - 45f, rect.y + (rect.height - 16f) / 2f, 34f, 16f);
            float toggle = Anim(_toggleAnim, "module:" + module.Name, module.IsEnabled ? 1f : 0f, dt, 10f);
            ImGuiRenderUtil.DrawToggle(capsule, toggle, accent);

            if (e != null && e.type == EventType.MouseDown && hovered)
            {
                if (e.button == 0)
                {
                    ModuleManager.Instance.ToggleModule(module.Name);
                    e.Use();
                }
                else if (e.button == 1)
                {
                    if (settingsOpen) CloseSettings();
                    else OpenSettings(module);
                    e.Use();
                }
            }
        }

        private void OpenSettings(Module module)
        {
            OpenSettings(module.Settings, module);
        }

        private void OpenGlobalSettings()
        {
            OpenSettings(GlobalManager.Instance.Settings, null);
        }

        private void OpenSettings(Config config, Module module)
        {
            _settingsModule = module;
            _settingsConfig = config;
            _drawerConfig = config;
            _settingsScroll = 0f;
            _settingsScrollbarDragging = false;
            _activeSlider = null;
            _bindCapture = null;
            _expandedMultiChoice = null;
            if (_settingsAnim.CurrentValue <= 0.01f) _settingsAnim.Reset(0f);
            _settingsAnim.TargetValue = 1f;
        }

        private void CloseSettings()
        {
            _settingsModule = null;
            _settingsConfig = null;
            _expandedMultiChoice = null;
            _settingsAnim.TargetValue = 0f;
            _settingsScrollbarDragging = false;
            _activeSlider = null;
            _bindCapture = null;
        }

        #endregion

        #region Settings drawer

        private void DrawSettingsDrawer(Rect rect, float dt, float progress)
        {
            var previousColor = GUI.color;
            GUI.color = new Color(previousColor.r, previousColor.g, previousColor.b,
                previousColor.a * Mathf.Clamp01(progress * 1.5f));
            try
            {
                var bg = ImGuiRenderUtil.BackgroundColor;
                ImGuiRenderUtil.DrawRoundedRect(rect, new Color(bg.r, bg.g, bg.b, 0.96f * previousColor.a), 12);
                DrawSettingsColumn(new Rect(rect.x + 8f, rect.y + 6f,
                    Mathf.Max(0f, rect.width - 16f), Mathf.Max(0f, rect.height - 12f)), dt);
            }
            finally
            {
                GUI.color = previousColor;
            }
        }

        private void DrawSettingsColumn(Rect rect, float dt)
        {
            var config = _drawerConfig;
            if (config == null) return;
            // Header: config name + close button.
            var titleStyle = RowStyle;
            titleStyle.normal.textColor = AccentColor;
            titleStyle.fontStyle = FontStyle.Bold;
            float titleWidth = Mathf.Max(0f, rect.width - 28f);
            GUI.Label(new Rect(rect.x + 4f, rect.y, titleWidth, SettingsRowHeight),
                Ellipsis(config.Name, titleStyle, titleWidth), titleStyle);

            var closeRect = new Rect(rect.xMax - 22f, rect.y + 3f, 18f, 18f);
            var e = Event.current;
            bool closeHovered = e != null && closeRect.Contains(e.mousePosition);
            float closeHover = Anim(_hoverAnim, "close", closeHovered ? 1f : 0f, dt, 8f);
            ImGuiRenderUtil.DrawRoundedRect(closeRect, new Color(1f, 1f, 1f, 0.06f + closeHover * 0.1f));
            var subStyle = SubStyle;
            subStyle.normal.textColor = ImGuiRenderUtil.SubTextColor;
            subStyle.alignment = TextAnchor.MiddleCenter;
            GUI.Label(closeRect, "x", subStyle);
            subStyle.alignment = TextAnchor.MiddleLeft;
            if (e != null && e.type == EventType.MouseDown && closeHovered)
            {
                CloseSettings();
                e.Use();
                return;
            }

            float y = rect.y + SettingsRowHeight + 4f;
            var viewport = new Rect(rect.x, y, rect.width, Mathf.Max(0f, rect.height - SettingsRowHeight - 4f));
            float contentWidth = Mathf.Max(0f, viewport.width - ScrollbarReserve);
            float contentHeight = MeasureSettingsHeight(config, contentWidth, 0);
            HandleWheel(viewport, contentHeight, ref _settingsScroll);

            GUI.BeginGroup(viewport);
            GUI.BeginGroup(new Rect(0f, -_settingsScroll, contentWidth, Mathf.Max(viewport.height, contentHeight)));
            float cy = 0f;
            foreach (var value in config.Children)
            {
                cy += DrawValue(value, null, 0f, cy, contentWidth, dt, 0);
            }
            GUI.EndGroup();
            GUI.EndGroup();
            DrawScrollbar(viewport, contentHeight, ref _settingsScroll,
                ref _settingsScrollbarDragging, ref _settingsScrollbarGrabOffset);
        }

        private static void DrawScrollbar(Rect viewport, float contentHeight, ref float scroll,
            ref bool dragging, ref float grabOffset, bool allowInput = true)
        {
            float maxScroll = Mathf.Max(0f, contentHeight - viewport.height);
            scroll = Mathf.Clamp(scroll, 0f, maxScroll);
            if (maxScroll <= 0.01f || viewport.height <= 4f)
            {
                dragging = false;
                return;
            }

            var track = new Rect(viewport.xMax - 3f, viewport.y + 2f, 3f, viewport.height - 4f);
            float thumbHeight = Mathf.Max(24f, track.height * viewport.height / contentHeight);
            thumbHeight = Mathf.Min(track.height, thumbHeight);
            float thumbTravel = Mathf.Max(0f, track.height - thumbHeight);
            float thumbY = track.y + thumbTravel * (scroll / maxScroll);
            var thumb = new Rect(track.x - 2f, thumbY, track.width + 4f, thumbHeight);
            var e = Event.current;

            if (allowInput && e != null && e.type == EventType.MouseDown && e.button == 0 && thumb.Contains(e.mousePosition))
            {
                dragging = true;
                grabOffset = e.mousePosition.y - thumb.y;
                e.Use();
            }
            else if (dragging && e != null && e.type == EventType.MouseDrag)
            {
                float newThumbY = Mathf.Clamp(e.mousePosition.y - grabOffset,
                    track.y, track.y + thumbTravel);
                scroll = thumbTravel > 0f ? (newThumbY - track.y) / thumbTravel * maxScroll : 0f;
                e.Use();
            }
            else if (dragging && e != null && e.type == EventType.MouseUp && e.button == 0)
            {
                dragging = false;
                e.Use();
            }

            ImGuiRenderUtil.DrawRoundedRect(track, new Color(1f, 1f, 1f, 0.045f), 1);
            ImGuiRenderUtil.DrawRoundedRect(thumb,
                new Color(1f, 1f, 1f, dragging ? 0.42f : 0.22f), 2);
        }

        private float MeasureSettingsHeight(Config config, float width, int indent)
        {
            // Heights are constant per row type, so measuring == drawing heights.
            float h = 0f;
            foreach (var value in config.Children)
                h += MeasureValueHeight(value, width, indent);
            return h;
        }

        private float MeasureValueHeight(Value value, float width, int indent)
        {
            if (value.DoNotInclude) return 0f;
            switch (value.Type)
            {
                case ValueType.Group:
                case ValueType.ToggleableGroup:
                case ValueType.ModeGroup:
                    return MeasureGroupHeight(value, width, indent);
                default:
                    float height = ValueRowHeight(value) + RowSpacing;
                    if (value.Type == ValueType.MultiChoice &&
                        string.Equals(_expandedMultiChoice, value.GetPath(), StringComparison.Ordinal))
                        height += MultiChoiceOptionsHeight(value);
                    return height;
            }
        }

        private float MultiChoiceOptionsHeight(Value value)
        {
            int count = GetMultiChoices(value).Length;
            return count == 0 ? 0f : 6f + count * 30f;
        }

        private static float ValueRowHeight(Value value)
        {
            switch (value.Type)
            {
                case ValueType.Text:
                case ValueType.Color:
                case ValueType.EnumChoice:
                case ValueType.MultiChoice:
                    return SettingsControlRowHeight;
                case ValueType.Int:
                case ValueType.Float:
                case ValueType.Double:
                    return value is IRangedValue ? SettingsControlRowHeight : SettingsRowHeight;
                default:
                    return SettingsRowHeight;
            }
        }

        private float MeasureGroupHeight(Value value, float width, int indent)
        {
            float h = GroupHeaderHeight + RowSpacing;
            if (_collapsedGroups.Contains(value.GetPath())) return h;
            foreach (var child in GroupChildren(value))
                h += MeasureValueHeight(child, width, indent + 1);
            return h;
        }

        private float DrawValue(Value value, Module module, float x, float y, float width, float dt, int indent)
        {
            if (value.DoNotInclude) return 0f;
            switch (value.Type)
            {
                case ValueType.Boolean:
                    DrawBoolRow(value, module, x, y, width, dt);
                    return ValueRowHeight(value) + RowSpacing;
                case ValueType.Int:
                case ValueType.Float:
                case ValueType.Double:
                    if (value is IRangedValue) { DrawSliderRow(value, module, x, y, width, dt); return ValueRowHeight(value) + RowSpacing; }
                    DrawReadOnlyRow(value, x, y, width);
                    return ValueRowHeight(value) + RowSpacing;
                case ValueType.Text:
                    if (value is Value<string> sv && string.Equals(value.Name, nameof(Module.Keybind), StringComparison.OrdinalIgnoreCase))
                        DrawBindRow(sv, module, x, y, width, dt);
                    else
                        DrawTextRow(value, module, x, y, width, dt, commitAlways: true);
                    return ValueRowHeight(value) + RowSpacing;
                case ValueType.Color:
                    DrawColorRow(value, module, x, y, width, dt);
                    return ValueRowHeight(value) + RowSpacing;
                case ValueType.EnumChoice:
                    DrawEnumChoiceRow(value, module, x, y, width, dt);
                    return ValueRowHeight(value) + RowSpacing;
                case ValueType.MultiChoice:
                    return DrawMultiChoiceRow(value, x, y, width, dt);
                case ValueType.Group:
                case ValueType.ToggleableGroup:
                case ValueType.ModeGroup:
                    return DrawGroup(value, module, x, y, width, dt, indent);
                default:
                    DrawReadOnlyRow(value, x, y, width);
                    return ValueRowHeight(value) + RowSpacing;
            }
        }

        private void DrawRowLabel(Rect rect, string name)
        {
            var style = SubStyle;
            style.normal.textColor = ImGuiRenderUtil.TextColor;
            GUI.Label(new Rect(rect.x + 2f, rect.y, rect.width, rect.height),
                Ellipsis(name, style, rect.width), style);
        }

        private void DrawBoolRow(Value value, Module module, float x, float y, float width, float dt)
        {
            var rect = new Rect(x, y, width, SettingsRowHeight);
            var e = Event.current;
            bool hovered = e != null && rect.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, "s:" + value.GetPath(), hovered ? 1f : 0f, dt, 6f);
            ImGuiRenderUtil.DrawRoundedRect(rect, new Color(1f, 1f, 1f, 0.03f + hover * 0.06f), 6);
            DrawRowLabel(new Rect(rect.x, rect.y, Mathf.Max(0f, rect.width - 48f), rect.height), value.Name);

            bool on = value is Value<bool> b && b.Get();
            float knob = Anim(_toggleAnim, value.GetPath(), on ? 1f : 0f, dt, 8f);
            var capsule = new Rect(rect.xMax - 40f, rect.y + (rect.height - 16f) / 2f, 34f, 16f);
            ImGuiRenderUtil.DrawToggle(capsule, knob, AccentColor);

            if (e != null && e.type == EventType.MouseDown && e.button == 0 && hovered)
            {
                value.SetValueObject(!on);
                MarkDirty(value);
                e.Use();
            }
        }

        private void DrawSliderRow(Value value, Module module, float x, float y, float width, float dt)
        {
            var rect = new Rect(x, y, width, SettingsControlRowHeight);
            var rv = (IRangedValue)value;
            float min = Convert.ToSingle(rv.MinObject);
            float max = Convert.ToSingle(rv.MaxObject);
            float current = Convert.ToSingle(value.GetValueObject());
            float t = max > min ? Mathf.InverseLerp(min, max, current) : 0f;

            const float valueW = 60f;
            var track = new Rect(rect.x + 8f, rect.yMax - 12f,
                Mathf.Max(1f, rect.width - 16f), 4f);
            var hit = new Rect(rect.x, rect.y + SettingsLabelHeight,
                rect.width, rect.height - SettingsLabelHeight);

            var e = Event.current;
            bool hovered = e != null && rect.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, "s:" + value.GetPath(), hovered ? 1f : 0f, dt, 6f);
            ImGuiRenderUtil.DrawRoundedRect(rect, new Color(1f, 1f, 1f, 0.03f + hover * 0.06f), 6);
            DrawRowLabel(new Rect(rect.x, rect.y, Mathf.Max(0f, rect.width - valueW - 6f),
                SettingsLabelHeight), value.Name);

            var accent = AccentColor;
            ImGuiRenderUtil.DrawRoundedRect(track, new Color(1f, 1f, 1f, 0.12f));
            if (t > 0f)
                ImGuiRenderUtil.DrawRoundedRect(new Rect(track.x, track.y, track.width * t, track.height),
                    new Color(accent.r, accent.g, accent.b, 0.85f));
            float knobX = track.x + track.width * t;
            bool active = _activeSlider == value;
            ImGuiRenderUtil.DrawRoundedRect(new Rect(knobX - 5f, track.y + track.height / 2f - 5f, 10f, 10f),
                active || hovered ? accent : new Color(accent.r, accent.g, accent.b, 0.9f));

            var valueStyle = SubStyle;
            valueStyle.normal.textColor = ImGuiRenderUtil.SubTextColor;
            valueStyle.alignment = TextAnchor.MiddleRight;
            string valueText = FormatNumber(value, current) + rv.Suffix;
            GUI.Label(new Rect(rect.xMax - valueW - 2f, rect.y, valueW, SettingsLabelHeight),
                Ellipsis(valueText, valueStyle, valueW), valueStyle);
            valueStyle.alignment = TextAnchor.MiddleLeft;

            if (e == null) return;
            if (e.type == EventType.MouseDown && e.button == 0 && hit.Contains(e.mousePosition))
            {
                _activeSlider = value;
                ApplySlider(value, track, min, max, e.mousePosition.x);
                MarkDirty(value);
                e.Use();
            }
            else if (active && e.type == EventType.MouseDrag)
            {
                ApplySlider(value, track, min, max, e.mousePosition.x);
                MarkDirty(value);
                e.Use();
            }
            else if (active && e.type == EventType.MouseUp)
            {
                _activeSlider = null;
                e.Use();
            }
        }

        private static void ApplySlider(Value value, Rect track, float min, float max, float mouseX)
        {
            float t = Mathf.Clamp01((mouseX - track.x) / track.width);
            float val = min + t * (max - min);
            switch (value.Type)
            {
                case ValueType.Int: value.SetValueObject(Mathf.RoundToInt(val)); break;
                case ValueType.Double: value.SetValueObject((double)val); break;
                default: value.SetValueObject(val); break;
            }
        }

        private static string FormatNumber(Value value, float current)
        {
            return value.Type == ValueType.Int
                ? Mathf.RoundToInt(current).ToString()
                : current.ToString("0.##");
        }

        private void DrawTextRow(Value value, Module module, float x, float y, float width, float dt, bool commitAlways)
        {
            var rect = new Rect(x, y, width, SettingsControlRowHeight);
            DrawRowLabel(new Rect(rect.x, rect.y, rect.width, SettingsLabelHeight), value.Name);

            string path = value.GetPath();
            string control = "cg:" + path;
            string current = value.GetValueObject()?.ToString() ?? "";
            bool focused = GUI.GetNameOfFocusedControl() == control;
            if (!focused) _textBuffers.Remove(path);
            string shown = focused && _textBuffers.TryGetValue(path, out var buf) ? buf : current;

            var inputRect = new Rect(rect.x + 2f, rect.y + SettingsLabelHeight + 4f,
                Mathf.Max(0f, rect.width - 4f), rect.height - SettingsLabelHeight - 8f);
            var style = InputStyle;
            style.normal.textColor = ImGuiRenderUtil.TextColor;
            GUI.SetNextControlName(control);
            var previousBackground = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.35f);
            string edited = GUI.TextField(inputRect, shown, style);
            GUI.backgroundColor = previousBackground;
            if (edited != shown)
            {
                _textBuffers[path] = edited;
                if (commitAlways)
                {
                    value.SetValueObject(edited);
                    MarkDirty(value);
                }
            }
        }

        private void DrawColorRow(Value value, Module module, float x, float y, float width, float dt)
        {
            var rect = new Rect(x, y, width, SettingsControlRowHeight);
            DrawRowLabel(new Rect(rect.x, rect.y, rect.width, SettingsLabelHeight), value.Name);

            string path = value.GetPath();
            string control = "cg:" + path;
            string current = value.GetValueObject()?.ToString() ?? "";
            bool focused = GUI.GetNameOfFocusedControl() == control;
            if (!focused) _textBuffers.Remove(path);
            string shown = focused && _textBuffers.TryGetValue(path, out var buf) ? buf : current;

            // Color swatch preview.
            var swatch = new Rect(rect.xMax - 22f, rect.y + SettingsLabelHeight + 10f, 16f, 16f);
            if (ColorUtility.TryParseHtmlString(current, out var color))
                ImGuiRenderUtil.DrawRoundedRect(swatch, color, 4);

            var inputRect = new Rect(rect.x + 2f, rect.y + SettingsLabelHeight + 4f,
                Mathf.Max(0f, rect.width - 34f), rect.height - SettingsLabelHeight - 8f);
            var style = InputStyle;
            style.normal.textColor = ImGuiRenderUtil.TextColor;
            GUI.SetNextControlName(control);
            var previousBackground = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0f, 0f, 0f, 0.35f);
            string edited = GUI.TextField(inputRect, shown, style);
            GUI.backgroundColor = previousBackground;
            if (edited != shown)
            {
                _textBuffers[path] = edited;
                if (IsHexColor(edited))
                {
                    value.SetValueObject(edited);
                    MarkDirty(value);
                }
            }
        }

        private static bool IsHexColor(string text)
        {
            if (string.IsNullOrEmpty(text) || text[0] != '#') return false;
            if (text.Length != 7 && text.Length != 9) return false;
            for (int i = 1; i < text.Length; i++)
            {
                char c = text[i];
                bool hex = c is >= '0' and <= '9' or >= 'a' and <= 'f' or >= 'A' and <= 'F';
                if (!hex) return false;
            }
            return true;
        }

        private void DrawEnumChoiceRow(Value value, Module module, float x, float y, float width, float dt)
        {
            var rect = new Rect(x, y, width, SettingsControlRowHeight);
            DrawRowLabel(new Rect(rect.x, rect.y, rect.width, SettingsLabelHeight), value.Name);

            string current = value.GetValueObject()?.ToString() ?? "";
            var capsule = new Rect(rect.x + 2f, rect.y + SettingsLabelHeight + 4f,
                Mathf.Max(0f, rect.width - 4f), rect.height - SettingsLabelHeight - 8f);
            var e = Event.current;
            bool hovered = e != null && capsule.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, "s:" + value.GetPath(), hovered ? 1f : 0f, dt, 6f);
            ImGuiRenderUtil.DrawRoundedRect(capsule, new Color(1f, 1f, 1f, 0.08f + hover * 0.08f), 6);
            var style = SubStyle;
            style.normal.textColor = AccentColor;
            style.alignment = TextAnchor.MiddleCenter;
            GUI.Label(capsule, Ellipsis(current, style, Mathf.Max(0f, capsule.width - 8f)), style);
            style.alignment = TextAnchor.MiddleLeft;

            if (e != null && e.type == EventType.MouseDown && e.button == 0 && hovered)
            {
                var choices = GetEnumChoices(value);
                if (choices.Length > 0)
                {
                    int index = Array.IndexOf(choices, current);
                    value.SetByString(choices[(index + 1) % choices.Length]);
                    MarkDirty(value);
                }
                e.Use();
            }
        }

        private float DrawMultiChoiceRow(Value value, float x, float y, float width, float dt)
        {
            string path = value.GetPath();
            bool expanded = string.Equals(_expandedMultiChoice, path, StringComparison.Ordinal);
            var rect = new Rect(x, y, width, SettingsControlRowHeight);
            DrawRowLabel(new Rect(rect.x, rect.y, rect.width, SettingsLabelHeight), value.Name);

            string[] choices = GetMultiChoices(value);
            var selected = GetSelectedChoices(value);
            string summary = selected.Count == 0
                ? "None"
                : string.Join(", ", selected.Select(choice => GetMultiChoiceDisplayName(value, choice)));
            var capsule = new Rect(rect.x + 2f, rect.y + SettingsLabelHeight + 4f,
                Mathf.Max(0f, rect.width - 4f), rect.height - SettingsLabelHeight - 8f);
            var e = Event.current;
            bool hovered = e != null && capsule.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, "s:" + path, hovered ? 1f : 0f, dt, 6f);
            ImGuiRenderUtil.DrawRoundedRect(capsule, new Color(1f, 1f, 1f, 0.08f + hover * 0.08f), 6);
            var style = SubStyle;
            style.normal.textColor = expanded ? ImGuiRenderUtil.TextColor : AccentColor;
            style.alignment = TextAnchor.MiddleCenter;
            GUI.Label(capsule, Ellipsis(summary + (expanded ? "  ^" : "  v"), style,
                Mathf.Max(0f, capsule.width - 8f)), style);
            style.alignment = TextAnchor.MiddleLeft;

            float optionsHeight = expanded ? MultiChoiceOptionsHeight(value) : 0f;
            var allRect = new Rect(x, y, width, rect.height + optionsHeight);
            if (e != null && e.type == EventType.MouseDown && e.button == 0)
            {
                if (hovered)
                {
                    _expandedMultiChoice = expanded ? null : path;
                    e.Use();
                }
                else if (expanded && !allRect.Contains(e.mousePosition))
                {
                    _expandedMultiChoice = null;
                }
            }

            if (!expanded) return SettingsControlRowHeight + RowSpacing;

            float optionY = y + rect.height + 2f;
            foreach (string choice in choices)
            {
                bool selectedChoice = selected.Contains(choice);
                var optionRect = new Rect(x + 6f, optionY, Mathf.Max(0f, width - 12f), 26f);
                bool optionHovered = e != null && optionRect.Contains(e.mousePosition);
                float optionHover = Anim(_hoverAnim, "mc:" + path + ":" + choice, optionHovered ? 1f : 0f, dt, 8f);
                ImGuiRenderUtil.DrawRoundedRect(optionRect,
                    new Color(1f, 1f, 1f, 0.035f + optionHover * 0.07f), 5);

                var toggleRect = new Rect(optionRect.x + 5f, optionRect.y + 5f, 30f, 16f);
                float toggle = Anim(_toggleAnim, "mc:" + path + ":" + choice, selectedChoice ? 1f : 0f, dt, 10f);
                ImGuiRenderUtil.DrawToggle(toggleRect, toggle, AccentColor);
                style.normal.textColor = selectedChoice ? ImGuiRenderUtil.TextColor : ImGuiRenderUtil.SubTextColor;
                GUI.Label(new Rect(optionRect.x + 42f, optionRect.y, optionRect.width - 47f, optionRect.height),
                    Ellipsis(GetMultiChoiceDisplayName(value, choice), style, optionRect.width - 47f), style);

                if (e != null && e.type == EventType.MouseDown && e.button == 0 && optionHovered)
                {
                    ToggleMultiChoice(value, choice, selected);
                    MarkDirty(value);
                    e.Use();
                }
                optionY += 30f;
            }

            return SettingsControlRowHeight + RowSpacing + optionsHeight;
        }

        private string[] GetMultiChoices(Value value)
        {
            if (value is TargetSelectionValue targets) return targets.Choices.ToArray();
            return GetEnumChoices(value);
        }

        private static HashSet<string> GetSelectedChoices(Value value)
        {
            var selected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (value.ToJToken()?["value"] is JArray array)
                    foreach (var item in array) selected.Add(item.ToString());
            }
            catch { }
            return selected;
        }

        private static string GetMultiChoiceDisplayName(Value value, string choice)
        {
            return value is TargetSelectionValue targets ? targets.GetChoiceDisplayName(choice) : choice;
        }

        private static void ToggleMultiChoice(Value value, string choice, HashSet<string> selected)
        {
            if (value is TargetSelectionValue targets)
            {
                targets.Toggle(choice);
                return;
            }

            var updated = new HashSet<string>(selected, StringComparer.OrdinalIgnoreCase);
            if (!updated.Add(choice)) updated.Remove(choice);
            value.SetByString(string.Join(",", updated));
        }

        private string[] GetEnumChoices(Value value)
        {
            var type = value.GetType();
            if (_enumChoices.TryGetValue(type, out var cached)) return cached;
            var names = Array.Empty<string>();
            try
            {
                if (type.GetProperty("Choices")?.GetValue(value) is IEnumerable choices)
                {
                    var list = new List<string>();
                    foreach (var choice in choices) list.Add(choice.ToString());
                    names = list.ToArray();
                }
            }
            catch (Exception ex)
            {
                Log.Warn($"Failed to read enum choices of '{value.GetPath()}': {ex.Message}");
            }
            _enumChoices[type] = names;
            return names;
        }

        private void DrawBindRow(Value<string> value, Module module, float x, float y, float width, float dt)
        {
            var rect = new Rect(x, y, width, SettingsControlRowHeight);
            DrawRowLabel(new Rect(rect.x, rect.y, rect.width, SettingsLabelHeight), value.Name);

            bool capturing = _bindCapture == value;
            var capsule = new Rect(rect.x + 2f, rect.y + SettingsLabelHeight + 4f,
                Mathf.Max(0f, rect.width - 4f), rect.height - SettingsLabelHeight - 8f);
            var e = Event.current;
            bool hovered = e != null && capsule.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, "s:" + value.GetPath(), hovered ? 1f : 0f, dt, 6f);
            var accent = AccentColor;
            ImGuiRenderUtil.DrawRoundedRect(capsule, capturing
                ? new Color(accent.r, accent.g, accent.b, 0.35f)
                : new Color(1f, 1f, 1f, 0.08f + hover * 0.08f), 6);
            var style = SubStyle;
            style.normal.textColor = capturing ? ImGuiRenderUtil.TextColor : accent;
            style.alignment = TextAnchor.MiddleCenter;
            string current = value.Get();
            string text = capturing ? "..." : (string.IsNullOrEmpty(current) ? "None" : current);
            GUI.Label(capsule, Ellipsis(text, style, Mathf.Max(0f, capsule.width - 8f)), style);
            style.alignment = TextAnchor.MiddleLeft;

            if (e != null && e.type == EventType.MouseDown && hovered)
            {
                if (e.button == 0)
                {
                    _bindCapture = capturing ? null : value;
                }
                else if (e.button == 1)
                {
                    value.Set("");
                    MarkDirty(value);
                    _bindCapture = null;
                }
                e.Use();
            }
        }

        private void DrawReadOnlyRow(Value value, float x, float y, float width)
        {
            var rect = new Rect(x, y, width, SettingsRowHeight);
            DrawRowLabel(new Rect(rect.x, rect.y, width * 0.42f, rect.height), value.Name);
            string text = "";
            try
            {
                var token = value.ToJToken()?["value"];
                text = token is JArray array ? string.Join(", ", array.Select(t => t.ToString())) : token?.ToString() ?? "";
            }
            catch { }
            var style = SubStyle;
            style.normal.textColor = ImGuiRenderUtil.SubTextColor;
            float textWidth = Mathf.Max(0f, width * 0.58f - 8f);
            GUI.Label(new Rect(rect.x + width * 0.42f + 6f, rect.y, textWidth, rect.height),
                Ellipsis(text, style, textWidth), style);
        }

        private float DrawGroup(Value value, Module module, float x, float y, float width, float dt, int indent)
        {
            string path = value.GetPath();
            bool collapsed = _collapsedGroups.Contains(path);
            var header = new Rect(x, y, width, GroupHeaderHeight);
            var e = Event.current;
            bool hovered = e != null && header.Contains(e.mousePosition);
            float hover = Anim(_hoverAnim, "g:" + path, hovered ? 1f : 0f, dt, 6f);
            ImGuiRenderUtil.DrawRoundedRect(header, new Color(1f, 1f, 1f, 0.02f + hover * 0.05f), 6);

            var style = SubStyle;
            style.normal.textColor = ImGuiRenderUtil.SubTextColor;
            float labelWidth = Mathf.Max(0f, width - 12f);

            // Toggleable groups get a capsule switch; mode groups get a cycle capsule.
            if (value is ToggleableValueGroup toggleable)
            {
                float capsuleW = 34f;
                labelWidth = Mathf.Max(0f, labelWidth - capsuleW - 6f);
                bool on = toggleable.Enabled;
                float knob = Anim(_toggleAnim, path, on ? 1f : 0f, dt, 8f);
                var capsule = new Rect(header.xMax - capsuleW - 4f, y + (GroupHeaderHeight - 16f) / 2f, capsuleW, 16f);
                ImGuiRenderUtil.DrawToggle(capsule, knob, AccentColor);
            }
            else if (value.Type == ValueType.ModeGroup)
            {
                string modeName = GetActiveModeName(value);
                if (modeName != null)
                {
                    float capsuleW = Mathf.Min(90f, Mathf.Max(36f, width * 0.45f));
                    labelWidth = Mathf.Max(0f, labelWidth - capsuleW - 6f);
                    var capsule = new Rect(header.xMax - capsuleW - 4f, y + 3f, capsuleW, GroupHeaderHeight - 6f);
                    ImGuiRenderUtil.DrawRoundedRect(capsule, new Color(1f, 1f, 1f, 0.08f), 6);
                    var modeStyle = SubStyle;
                    modeStyle.normal.textColor = AccentColor;
                    modeStyle.alignment = TextAnchor.MiddleCenter;
                    GUI.Label(capsule, Ellipsis(modeName, modeStyle, Mathf.Max(0f, capsule.width - 8f)), modeStyle);
                    modeStyle.alignment = TextAnchor.MiddleLeft;
                    if (e != null && e.type == EventType.MouseDown && e.button == 0 && capsule.Contains(e.mousePosition))
                    {
                        CycleMode(value);
                        MarkDirty(value);
                        e.Use();
                    }
                }
            }

            style.normal.textColor = ImGuiRenderUtil.SubTextColor;
            string groupLabel = (collapsed ? "> " : "v ") + value.Name;
            GUI.Label(new Rect(x + 2f, y, labelWidth, GroupHeaderHeight),
                Ellipsis(groupLabel, style, labelWidth), style);

            if (e != null && e.type == EventType.MouseDown && hovered && e.button == 0)
            {
                // Clicking the capsule area of toggleable groups toggles instead of collapsing.
                if (value is ToggleableValueGroup tg && e.mousePosition.x >= header.xMax - 44f)
                {
                    tg.Enabled = !tg.Enabled;
                    MarkDirty(value);
                }
                else if (value.Type != ValueType.ModeGroup || e.mousePosition.x < header.xMax - 100f)
                {
                    if (collapsed) _collapsedGroups.Remove(path);
                    else _collapsedGroups.Add(path);
                }
                e.Use();
            }

            float consumed = GroupHeaderHeight + RowSpacing;
            if (collapsed) return consumed;
            foreach (var child in GroupChildren(value))
                consumed += DrawValue(child, module, x + 10f, y + consumed, width - 10f, dt, indent + 1);
            return consumed;
        }

        private static IEnumerable<Value> GroupChildren(Value value)
        {
            IEnumerable<Value> children = null;
            if (value is ToggleableValueGroup toggleable)
            {
                children = toggleable.Children.Where(c => !ReferenceEquals(c, toggleable.EnabledValue));
            }
            else if (value is ValueGroup group)
            {
                children = group.Children;
            }
            if (value.Type == ValueType.ModeGroup)
            {
                var active = GetActiveMode(value);
                if (active != null) children = active.Children;
            }
            return children ?? Enumerable.Empty<Value>();
        }

        private static ValueGroup GetActiveMode(Value value)
        {
            try
            {
                return value.GetType().GetProperty("ActiveMode")?.GetValue(value) as ValueGroup;
            }
            catch { return null; }
        }

        private static string GetActiveModeName(Value value) => GetActiveMode(value)?.Name;

        private static void CycleMode(Value value)
        {
            try
            {
                var type = value.GetType();
                if (type.GetProperty("Modes")?.GetValue(value) is not IEnumerable modes) return;
                var names = (from object mode in modes select ((Value)mode).Name).ToList();
                if (names.Count == 0) return;
                string current = GetActiveModeName(value);
                int index = names.IndexOf(current);
                type.GetMethod("SetActiveByName")?.Invoke(value, new object[] { names[(index + 1) % names.Count] });
            }
            catch (Exception ex)
            {
                Log.Warn($"Failed to cycle mode of '{value.GetPath()}': {ex.Message}");
            }
        }

        #endregion

        #region Input / helpers

        private void HandleBindCapture(Event e)
        {
            if (_bindCapture == null || e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.Escape)
            {
                _bindCapture = null;
            }
            else if (e.keyCode != KeyCode.None)
            {
                _bindCapture.Set(e.keyCode.ToString());
                MarkDirty(_bindCapture);
                _bindCapture = null;
            }
            e.Use();
        }

        private void HandleEscape(Event e)
        {
            if (e.type != EventType.KeyDown || e.keyCode != KeyCode.Escape) return;
            ModuleManager.Instance.ToggleModule("ClickGui");
            e.Use();
        }

        private static void HandleWheel(Rect viewport, float contentHeight, ref float scroll, bool allowInput = true)
        {
            var e = Event.current;
            float maxScroll = Mathf.Max(0f, contentHeight - viewport.height);
            scroll = Mathf.Clamp(scroll, 0f, maxScroll);
            if (allowInput && e != null && e.type == EventType.ScrollWheel && viewport.Contains(e.mousePosition))
            {
                scroll = Mathf.Clamp(scroll + e.delta.y * 18f, 0f, maxScroll);
                e.Use();
            }
        }

        private static string Ellipsis(string text, GUIStyle style, float maxWidth)
        {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0f) return "";
            var content = new GUIContent(text);
            if (style.CalcSize(content).x <= maxWidth) return text;

            const string suffix = "...";
            content.text = suffix;
            if (style.CalcSize(content).x > maxWidth) return "";

            int low = 0;
            int high = text.Length;
            while (low < high)
            {
                int mid = (low + high + 1) / 2;
                content.text = text.Substring(0, mid) + suffix;
                if (style.CalcSize(content).x <= maxWidth) low = mid;
                else high = mid - 1;
            }
            return text.Substring(0, low).TrimEnd() + suffix;
        }

        private static float Anim(Dictionary<string, float> map, string key, float target, float dt, float speed)
        {
            map.TryGetValue(key, out float current);
            current = Mathf.MoveTowards(current, target, dt * speed);
            map[key] = current;
            return current;
        }

        private Color AccentColor =>
            ColorUtility.TryParseHtmlString(WatermarkHudElement.ClientNameColorHex, out var color)
                ? color
                : new Color(0.49f, 0.91f, 0.53f);

        private void MarkDirty(Value value)
        {
            Value current = value;
            while (current?.Parent != null) current = current.Parent;
            if (current is Config config) _dirtyConfigs.Add(config);
            _lastChangeMs = _clock.ElapsedMilliseconds;
        }

        private void FlushDirtyThrottled()
        {
            if (_dirtyConfigs.Count == 0 || _activeSlider != null) return;
            if (_clock.ElapsedMilliseconds - _lastChangeMs < 600) return;
            FlushDirty();
        }

        private void FlushDirty()
        {
            foreach (var config in _dirtyConfigs)
            {
                try { ConfigSystem.Store(config); }
                catch (Exception ex) { Log.Error($"Failed to store config of '{config.Name}'", ex); }
            }
            _dirtyConfigs.Clear();
        }

        #endregion

        #region Styles

        private GUIStyle TitleStyle => _titleStyle ??= new GUIStyle
        {
            alignment = TextAnchor.MiddleLeft,
            richText = true,
            fontStyle = FontStyle.Bold,
            fontSize = Mathf.Max(8, Mathf.RoundToInt(ImGuiRenderUtil.FontSize + 1f))
        };

        private GUIStyle RowStyle => _rowStyle ??= new GUIStyle
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = Mathf.Max(8, Mathf.RoundToInt(ImGuiRenderUtil.FontSize))
        };

        private GUIStyle SubStyle => _subStyle ??= new GUIStyle
        {
            alignment = TextAnchor.MiddleLeft,
            fontSize = Mathf.Max(6, Mathf.RoundToInt(ImGuiRenderUtil.SubFontSize))
        };

        private GUIStyle CategoryStyle => _categoryStyle ??= new GUIStyle
        {
            alignment = TextAnchor.MiddleLeft,
            fontStyle = FontStyle.Bold,
            fontSize = Mathf.Max(6, Mathf.RoundToInt(ImGuiRenderUtil.SubFontSize - 1f))
        };

        private GUIStyle HintStyle => _hintStyle ??= new GUIStyle
        {
            alignment = TextAnchor.MiddleRight,
            fontSize = Mathf.Max(6, Mathf.RoundToInt(ImGuiRenderUtil.SubFontSize))
        };

        private GUIStyle InputStyle
        {
            get
            {
                if (_inputStyle == null)
                {
                    // Clone the shared rounded style so the text field gets a rounded background.
                    _inputStyle = new GUIStyle(ImGuiRenderUtil.GetRoundedStyle(6))
                    {
                        alignment = TextAnchor.MiddleLeft,
                        fontSize = Mathf.Max(6, Mathf.RoundToInt(ImGuiRenderUtil.SubFontSize)),
                        padding = new RectOffset(6, 6, 0, 0)
                    };
                    _inputStyle.focused.background = _inputStyle.normal.background;
                    _inputStyle.focused.textColor = ImGuiRenderUtil.TextColor;
                    _inputStyle.hover.background = _inputStyle.normal.background;
                }
                return _inputStyle;
            }
        }

        #endregion
    }
}
