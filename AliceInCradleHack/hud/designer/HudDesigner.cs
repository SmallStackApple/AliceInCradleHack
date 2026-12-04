using AliceInCradleHack.module;
using AliceInCradleHack.module.modules.client.clickgui;
using AliceInCradleHack.module.modules.client.glass;
using AliceInCradleHack.module.modules.client.island;
using AliceInCradleHack.utils.client;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AliceInCradleHack.hud.designer
{
    /// <summary>
    /// Visual layout editor for HUD components (LiquidBounce-style). While open, every
    /// component gets a draggable frame; invisible components show a named placeholder.
    ///
    /// Interactions:
    /// - Left-drag: move. The anchor switches to the screen third (3x3 zones) under the cursor.
    /// - Magnetic snapping to the screen center and other components' edges/centers (6 px),
    ///   grid snapping (10 px) otherwise; hold Left Shift to bypass all snapping.
    /// - Left-click: bring to front. Mouse wheel: scale. Right-click: reset position.
    /// - Escape: close. Positions are persisted on mouse-up, not during the drag.
    /// </summary>
    public class HudDesigner
    {
        public static readonly HudDesigner Instance = new();

        private const string CursorFlagKey = "AliceInCradleHack.HudDesigner";

        private static readonly Color Accent = new(0.49f, 0.91f, 0.53f);

        public bool IsOpen { get; private set; }

        private HudComponent _dragging;
        private HudComponent _selected;
        private Vector2 _grabOffset; // component center minus pointer position
        private float? _guideX;
        private float? _guideY;

        private GUIStyle _nameStyle;
        private GUIStyle _hintStyle;

        private HudDesigner() { }

        public void Open()
        {
            if (IsOpen) return;
            IsOpen = true;
            // Live preview requires the Hud module; turn it on if the user disabled it.
            if (!ModuleManager.Instance.IsModuleEnabled("Hud"))
                ModuleManager.Instance.EnableModule("Hud");
            // Avoid input conflicts: the ClickGUI would also react to drags over its panel.
            if (ClickGui.Instance.IsOpen)
                ModuleManager.Instance.DisableModule("ClickGui");
            HudDesignerBehaviour.EnsureCreated();
            GuiInputLock.Acquire(CursorFlagKey);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            _dragging = null;
            _selected = null;
            _guideX = _guideY = null;
            Save();
            GuiInputLock.Release(CursorFlagKey);
        }

        /// <summary>Called by <see cref="HudDesignerBehaviour"/> for every OnGUI event.</summary>
        public void RenderFrame()
        {
            GuiInputLock.Maintain(CursorFlagKey);
            var e = Event.current;
            if (e == null) return;

            switch (e.type)
            {
                case EventType.MouseDown:
                    HandleMouseDown(e);
                    break;
                case EventType.MouseDrag:
                    HandleMouseDrag(e);
                    break;
                case EventType.MouseUp:
                    HandleMouseUp(e);
                    break;
                case EventType.ScrollWheel:
                    HandleScroll(e);
                    break;
                case EventType.KeyDown:
                    if (e.keyCode == KeyCode.Escape)
                    {
                        ModuleManager.Instance.DisableModule("HudDesigner");
                        e.Use();
                    }
                    break;
                case EventType.Repaint:
                    DrawOverlay();
                    break;
            }
        }

        private void HandleMouseDown(Event e)
        {
            var hit = HitTest(e.mousePosition);
            if (e.button == 0)
            {
                if (hit != null)
                {
                    _selected = hit;
                    _dragging = hit;
                    HudManager.BringToFront(hit);
                    _grabOffset = hit.Bounds.center - e.mousePosition;
                }
                else
                {
                    _selected = null;
                }
                e.Use();
            }
            else if (e.button == 1)
            {
                if (hit != null)
                {
                    hit.Alignment.ResetToDefault();
                    Save();
                    Notification.ShowNotificationByDynamicIsland($"Reset position: {hit.Name}");
                }
                e.Use();
            }
        }

        private void HandleMouseDrag(Event e)
        {
            if (e.button != 0 || _dragging == null) return;

            var component = _dragging;
            Vector2 size = component.Bounds.size;
            Vector2 center = e.mousePosition + _grabOffset;

            // Anchor follows the screen third under the pointer (LiquidBounce 3x3 zones).
            component.Alignment.Horizontal.Set(GetHorizontalAnchor(e.mousePosition.x));
            component.Alignment.Vertical.Set(GetVerticalAnchor(e.mousePosition.y));

            bool ignoreSnap = Input.GetKey(KeyCode.LeftShift);
            var targetsX = new List<float> { Screen.width * 0.5f };
            var targetsY = new List<float> { Screen.height * 0.5f };
            foreach (var other in HudManager.Components)
            {
                if (other == component || !other.DesignerVisible) continue;
                var b = other.Bounds;
                HudSnap.AddRectPoints(targetsX, b.x, b.width);
                HudSnap.AddRectPoints(targetsY, b.y, b.height);
            }

            center.x = HudSnap.SnapCenter(center.x, size.x, Screen.width, targetsX, ignoreSnap, out _guideX);
            center.y = HudSnap.SnapCenter(center.y, size.y, Screen.height, targetsY, ignoreSnap, out _guideY);
            center.x = HudSnap.ClampCenter(center.x, size.x, Screen.width);
            center.y = HudSnap.ClampCenter(center.y, size.y, Screen.height);

            component.Alignment.SetFromCenter(center, size);
            e.Use();
        }

        private void HandleMouseUp(Event e)
        {
            if (e.button != 0) return;
            if (_dragging != null)
            {
                _dragging = null;
                _guideX = _guideY = null;
                Save();
            }
            e.Use();
        }

        private void HandleScroll(Event e)
        {
            var target = HitTest(e.mousePosition) ?? _selected;
            if (target == null) return;
            // IMGUI scroll deltas are positive when scrolling down; wheel up zooms in.
            float step = e.delta.y > 0f ? -0.1f : 0.1f;
            target.Scale.Set(target.Scale.Get() + step);
            Save();
            e.Use();
        }

        private static HudAlignment.AxisX GetHorizontalAnchor(float mouseX)
        {
            if (mouseX < Screen.width / 3f) return HudAlignment.AxisX.Left;
            if (mouseX > Screen.width * 2f / 3f) return HudAlignment.AxisX.Right;
            return HudAlignment.AxisX.CenterTranslated;
        }

        private static HudAlignment.AxisY GetVerticalAnchor(float mouseY)
        {
            if (mouseY < Screen.height / 3f) return HudAlignment.AxisY.Top;
            if (mouseY > Screen.height * 2f / 3f) return HudAlignment.AxisY.Bottom;
            return HudAlignment.AxisY.CenterTranslated;
        }

        private static HudComponent HitTest(Vector2 mouse)
        {
            // Topmost first: highest z-index, later-registered wins ties.
            foreach (var component in HudManager.Components
                         .Where(c => c.DesignerVisible)
                         .OrderByDescending(c => c.ZIndex.Get())
                         .ThenByDescending(c => HudManager.IndexOf(c)))
            {
                if (component.Bounds.Contains(mouse)) return component;
            }
            return null;
        }

        private static void Save()
        {
            var hud = ModuleManager.Instance.GetModuleByName("Hud");
            if (hud != null) ModuleManager.Instance.StoreModuleConfig(hud);
        }

        #region Overlay drawing (Repaint only)

        private void DrawOverlay()
        {
            EnsureStyles();

            if (_dragging != null) DrawAnchorZones();

            foreach (var component in HudManager.Components)
            {
                if (!component.DesignerVisible) continue;
                DrawComponentFrame(component);
            }

            DrawGuides();
            DrawHintBar();
        }

        private void DrawAnchorZones()
        {
            var mouse = Event.current.mousePosition;
            var zone = new Rect(
                Mathf.Floor(mouse.x / (Screen.width / 3f)) * (Screen.width / 3f),
                Mathf.Floor(mouse.y / (Screen.height / 3f)) * (Screen.height / 3f),
                Screen.width / 3f, Screen.height / 3f);
            zone.x = Mathf.Clamp(zone.x, 0f, Screen.width * 2f / 3f);
            zone.y = Mathf.Clamp(zone.y, 0f, Screen.height * 2f / 3f);
            FillRect(zone, new Color(Accent.r, Accent.g, Accent.b, 0.05f));

            var line = new Color(1f, 1f, 1f, 0.08f);
            for (int i = 1; i <= 2; i++)
            {
                FillRect(new Rect(Screen.width * i / 3f, 0f, 1f, Screen.height), line);
                FillRect(new Rect(0f, Screen.height * i / 3f, Screen.width, 1f), line);
            }
        }

        private void DrawComponentFrame(HudComponent component)
        {
            var bounds = component.Bounds;
            bool contentVisible = component.Enabled && component.RendersContent && component.IsVisible
                                  && HudManager.MasterEnabled;

            if (!contentVisible)
            {
                if (component.HasPreview)
                {
                    // Live preview with example data; dimmed and labeled while the
                    // component would not actually appear in-game.
                    try { HudManager.DrawPreview(component); }
                    catch (Exception ex) { Log.Error($"Preview of '{component.Name}' failed", ex); }
                    if (!component.Enabled || !HudManager.MasterEnabled)
                    {
                        FillRect(bounds, new Color(0f, 0f, 0f, 0.45f));
                        string previewLabel = component.Name + (component.Enabled ? "" : " (disabled)");
                        _nameStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                        GUI.Label(bounds, previewLabel, _nameStyle);
                    }
                }
                else
                {
                    // Placeholder for components without preview or visible content.
                    FillRect(bounds, new Color(0f, 0f, 0f, 0.35f));
                    string label = component.Name + (component.Enabled ? "" : " (disabled)");
                    _nameStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
                    GUI.Label(bounds, label, _nameStyle);
                }
            }

            bool selected = component == _selected || component == _dragging;
            DrawBorder(bounds, selected
                ? new Color(Accent.r, Accent.g, Accent.b, 0.95f)
                : new Color(1f, 1f, 1f, 0.35f), selected ? 2f : 1f);
        }

        private void DrawGuides()
        {
            if (_dragging == null) return;
            var color = new Color(Accent.r, Accent.g, Accent.b, 0.8f);
            if (_guideX.HasValue)
                FillRect(new Rect(_guideX.Value, 0f, 1f, Screen.height), color);
            if (_guideY.HasValue)
                FillRect(new Rect(0f, _guideY.Value, Screen.width, 1f), color);
        }

        private void DrawHintBar()
        {
            const string hint = "LMB drag: move  |  Wheel: scale  |  RMB: reset position  |  Shift: free move  |  Esc: close";
            float width = _hintStyle.CalcSize(new GUIContent(hint)).x + 28f;
            var rect = new Rect((Screen.width - width) * 0.5f, Screen.height - 40f, width, 26f);
            ImGuiRenderUtil.DrawSurface(rect, new Color(0f, 0f, 0f, 0.55f), 13,
                GlassSurfaceRole.HintBar);
            _hintStyle.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            GUI.Label(rect, hint, _hintStyle);
        }

        private static void FillRect(Rect rect, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = previous;
        }

        private static void DrawBorder(Rect rect, Color color, float thickness)
        {
            FillRect(new Rect(rect.x, rect.y, rect.width, thickness), color);
            FillRect(new Rect(rect.x, rect.yMax - thickness, rect.width, thickness), color);
            FillRect(new Rect(rect.x, rect.y, thickness, rect.height), color);
            FillRect(new Rect(rect.xMax - thickness, rect.y, thickness, rect.height), color);
        }

        private void EnsureStyles()
        {
            _nameStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                fontStyle = FontStyle.Bold,
                richText = false,
                wordWrap = false
            };
            _hintStyle ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 12,
                richText = false,
                wordWrap = false
            };
        }

        #endregion
    }
}
