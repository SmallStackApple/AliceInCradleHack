using AliceInCradleHack.config;
using AliceInCradleHack.config.group;
using AliceInCradleHack.module;
using System.Reflection;
using UnityEngine;

namespace AliceInCradleHack.hud
{
    /// <summary>
    /// Base class for HUD components hosted by the Hud module. A component is a
    /// <see cref="ToggleableValueGroup"/>, so it has its own Enabled switch and its whole
    /// settings tree (position, scale, colors, styles, ...) is persisted automatically.
    ///
    /// Components only measure and draw their content; positioning, scaling, z-ordering
    /// and dragging are handled centrally by <see cref="HudManager"/> and the HUD designer.
    ///
    /// Custom settings are declared as fields, exactly like module settings:
    /// they are auto-registered on registration and support the usual Setting* attributes.
    /// </summary>
    public abstract class HudComponent : ToggleableValueGroup
    {
        /// <summary>Screen anchor and offsets. Edited by dragging in the HUD designer.</summary>
        public HudAlignment Alignment { get; }

        /// <summary>Uniform content scale, applied by the render pipeline around the component center.</summary>
        public RangedValue<float> Scale { get; }

        /// <summary>Draw order. Managed by the HUD designer (click brings to front); hidden from settings UIs.</summary>
        public RangedValue<int> ZIndex { get; }

        protected HudComponent(string name, bool enabled, HudAlignment alignment, string description = null)
            : base(name, enabled, description)
        {
            Alignment = Tree(alignment);
            Scale = Float("Scale", 1f, 0.25f, 4f, "x", "Uniform scale of this component.");
            ZIndex = Int("ZIndex", 0, 0, int.MaxValue, "", "Draw order, managed by the HUD designer.");
            ZIndex.DoNotInclude = true;
        }

        /// <summary>Unscaled content size in pixels. Used for bounds, snapping and placeholders.</summary>
        public abstract Vector2 Measure();

        /// <summary>
        /// Draws the content into <paramref name="bounds"/> (screen coordinates, unscaled size;
        /// the pipeline has already applied <see cref="Scale"/> around the component center).
        /// Called on the IMGUI Repaint event only.
        /// </summary>
        public abstract void Render(Rect bounds);

        /// <summary>Whether the component currently has content to show (e.g. a target exists).</summary>
        public virtual bool IsVisible => true;

        /// <summary>
        /// Whether the component can draw example content in the HUD designer when it has
        /// no live content (e.g. no target, no ongoing battle).
        /// </summary>
        public virtual bool HasPreview => false;

        /// <summary>
        /// Draws example content (fake data) for the designer, so styles and colors can be
        /// edited visually. Same contract as <see cref="Render"/>; only called when
        /// <see cref="HasPreview"/> is true and there is no live content on screen.
        /// </summary>
        public virtual void RenderPreview(Rect bounds) { }

        /// <summary>False for components that only carry settings (e.g. the ClickGUI window anchor).</summary>
        public virtual bool RendersContent => true;

        /// <summary>Whether the component appears in the HUD designer at all.</summary>
        public virtual bool DesignerVisible => true;

        /// <summary>Current on-screen rect, including <see cref="Scale"/>.</summary>
        public Rect Bounds
        {
            get
            {
                Vector2 size = Measure() * Scale.Get();
                return Alignment.GetBounds(size.x, size.y);
            }
        }

        /// <summary>Per-frame update (animations, timers). Driven by the shared HUD host.</summary>
        public virtual void Tick(float dt) { }

        /// <summary>
        /// Scans instance fields for config values and attaches them to this component,
        /// mirroring <see cref="Module.AutoRegisterSettings"/>. Values that already belong
        /// to a group (base class settings, nested groups) are skipped.
        /// </summary>
        internal void AutoRegisterSettings()
        {
            var fields = GetType().GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            foreach (var field in fields)
            {
                if (!typeof(Value).IsAssignableFrom(field.FieldType)) continue;
                if (field.GetValue(this) is not Value value) continue;
                if (value.Parent != null) continue;

                var nameAttr = field.GetCustomAttribute<SettingNameAttribute>();
                if (nameAttr != null)
                    value.Name = nameAttr.Name;
                else if (string.IsNullOrEmpty(value.Name))
                    value.Name = field.Name;

                var descAttr = field.GetCustomAttribute<SettingDescriptionAttribute>();
                if (descAttr != null)
                    value.Description = descAttr.Description;

                var aliasAttr = field.GetCustomAttribute<SettingAliasAttribute>();
                if (aliasAttr != null)
                    value.Aliases.AddRange(aliasAttr.Aliases);

                var groupAttr = field.GetCustomAttribute<SettingGroupAttribute>();
                if (groupAttr == null)
                    Add(value);
                else
                    GetOrCreateGroup(groupAttr.GroupName, groupAttr.Description).Add(value);
            }
        }

        private ValueGroup GetOrCreateGroup(string name, string description)
        {
            foreach (var child in Children)
                if (child is ValueGroup g && g.MatchesName(name)) return g;
            var created = new ValueGroup(name, description);
            Add(created);
            return created;
        }
    }
}
