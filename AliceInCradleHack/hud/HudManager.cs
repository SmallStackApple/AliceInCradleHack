using AliceInCradleHack.config;
using AliceInCradleHack.utils.client;
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace AliceInCradleHack.hud
{
    /// <summary>
    /// Central registry and render pipeline for HUD components. Components are registered
    /// by the Hud module, ticked once per frame and drawn on the IMGUI Repaint event,
    /// ordered by <see cref="HudComponent.ZIndex"/>.
    /// </summary>
    public static class HudManager
    {
        private static readonly List<HudComponent> _components = new();

        /// <summary>Master switch driven by the Hud module. When false nothing is ticked or drawn.</summary>
        public static bool MasterEnabled { get; set; } = true;

        public static IReadOnlyList<HudComponent> Components => _components;

        public static int IndexOf(HudComponent component) => _components.IndexOf(component);

        /// <summary>
        /// Auto-registers the component's settings, attaches it to the Hud module's config
        /// and adds it to the render registry.
        /// </summary>
        public static T Register<T>(T component, Config hudConfig) where T : HudComponent
        {
            component.AutoRegisterSettings();
            hudConfig.Add(component);
            _components.Add(component);
            return component;
        }

        public static T Get<T>() where T : HudComponent
        {
            foreach (var component in _components)
                if (component is T typed) return typed;
            return null;
        }

        /// <summary>Raises the component above all others.</summary>
        public static void BringToFront(HudComponent component)
        {
            int max = 0;
            foreach (var c in _components)
                max = Math.Max(max, c.ZIndex.Get());
            component.ZIndex.Set(max + 1);
        }

        public static void Tick(float dt)
        {
            if (!MasterEnabled) return;
            foreach (var component in _components)
            {
                try { component.Tick(dt); }
                catch (Exception ex) { Log.Error($"HUD component '{component.Name}' tick failed", ex); }
            }
        }

        /// <summary>Draws all visible components, back to front. Repaint event only.</summary>
        public static void Render()
        {
            if (!MasterEnabled) return;
            foreach (var component in _components.OrderBy(c => c.ZIndex.Get()))
            {
                if (!component.Enabled || !component.RendersContent || !component.IsVisible) continue;
                try { DrawComponent(component); }
                catch (Exception ex) { Log.Error($"HUD component '{component.Name}' render failed", ex); }
            }
        }

        private static void DrawComponent(HudComponent component) => DrawScaled(component, component.Render);

        /// <summary>
        /// Draws a component's designer preview with the same scaling as live rendering.
        /// Called by the HUD designer for components without live content.
        /// </summary>
        public static void DrawPreview(HudComponent component) => DrawScaled(component, component.RenderPreview);

        private static void DrawScaled(HudComponent component, Action<Rect> draw)
        {
            float scale = component.Scale.Get();
            Vector2 size = component.Measure();
            var matrix = GUI.matrix;
            try
            {
                if (Mathf.Abs(scale - 1f) > 0.001f)
                {
                    // Scale around the (scaled) bounds center, then draw the unscaled rect.
                    var bounds = component.Alignment.GetBounds(size.x * scale, size.y * scale);
                    Vector2 pivot = bounds.center;
                    GUIUtility.ScaleAroundPivot(new Vector2(scale, scale), pivot);
                    draw(new Rect(pivot.x - size.x * 0.5f, pivot.y - size.y * 0.5f, size.x, size.y));
                }
                else
                {
                    draw(component.Alignment.GetBounds(size.x, size.y));
                }
            }
            finally
            {
                GUI.matrix = matrix;
            }
        }
    }
}
