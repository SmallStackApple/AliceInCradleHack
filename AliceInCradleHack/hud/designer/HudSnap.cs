using System.Collections.Generic;
using UnityEngine;

namespace AliceInCradleHack.hud.designer
{
    /// <summary>
    /// Snapping math for the HUD designer: magnetic alignment against the screen center
    /// and other components' edges/centers, with a grid fallback. Pure functions, no GUI.
    /// </summary>
    public static class HudSnap
    {
        public const float GridSize = 10f;
        public const float MagnetThreshold = 6f;

        /// <summary>
        /// Snaps a component center along one axis. <paramref name="targets"/> contains
        /// candidate guide positions (screen center, other components' start/center/end).
        /// The component's own start/center/end are tested against every target; the
        /// closest match within <see cref="MagnetThreshold"/> wins. Without a magnetic
        /// match the center snaps to the grid. When <paramref name="ignoreSnap"/> is set
        /// the center is returned unchanged.
        /// </summary>
        public static float SnapCenter(float center, float size, float viewportSize,
            IReadOnlyList<float> targets, bool ignoreSnap, out float? guide)
        {
            guide = null;
            if (ignoreSnap) return center;

            float closest = MagnetThreshold;
            float? snapped = null;
            foreach (float target in targets)
            {
                for (int i = -1; i <= 1; i++)
                {
                    float draggedPoint = center + i * size * 0.5f;
                    float distance = target - draggedPoint;
                    float abs = Mathf.Abs(distance);
                    if (abs > closest) continue;

                    float newCenter = center + distance;
                    if (newCenter - size * 0.5f < 0f || newCenter + size * 0.5f > viewportSize) continue;

                    closest = abs;
                    snapped = newCenter;
                    guide = target;
                }
            }

            if (snapped.HasValue) return snapped.Value;
            return Mathf.Round(center / GridSize) * GridSize;
        }

        /// <summary>Clamps a center so the component stays fully inside the viewport.</summary>
        public static float ClampCenter(float center, float size, float viewportSize)
        {
            if (size >= viewportSize) return viewportSize * 0.5f;
            return Mathf.Clamp(center, size * 0.5f, viewportSize - size * 0.5f);
        }

        /// <summary>Collects the start/center/end guide positions of a rect along one axis.</summary>
        public static void AddRectPoints(List<float> targets, float start, float size)
        {
            targets.Add(start);
            targets.Add(start + size * 0.5f);
            targets.Add(start + size);
        }
    }
}
