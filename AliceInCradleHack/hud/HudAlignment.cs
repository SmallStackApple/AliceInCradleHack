using AliceInCradleHack.config;
using AliceInCradleHack.config.group;
using UnityEngine;

namespace AliceInCradleHack.hud
{
    /// <summary>
    /// Screen anchor plus pixel offsets for a HUD component (LiquidBounce-style).
    /// Only the anchor and offsets are persisted - never absolute screen coordinates -
    /// so layouts stay stable across resolutions. Serialized as a nested value group
    /// inside the owning component.
    /// </summary>
    public class HudAlignment : ValueGroup
    {
        public enum AxisX
        {
            /// <summary>Offset is the distance from the left screen edge to the component's left edge.</summary>
            Left,
            /// <summary>The component's left edge is offset from the screen center.</summary>
            Center,
            /// <summary>The component's own center is offset from the screen center.</summary>
            CenterTranslated,
            /// <summary>Positive offset moves the component inward from the right screen edge.</summary>
            Right
        }

        public enum AxisY
        {
            /// <summary>Offset is the distance from the top screen edge to the component's top edge.</summary>
            Top,
            /// <summary>The component's top edge is offset from the screen center.</summary>
            Center,
            /// <summary>The component's own center is offset from the screen center.</summary>
            CenterTranslated,
            /// <summary>Positive offset moves the component inward from the bottom screen edge.</summary>
            Bottom
        }

        public readonly EnumChoiceValue<AxisX> Horizontal;
        public readonly RangedValue<float> HorizontalOffset;
        public readonly EnumChoiceValue<AxisY> Vertical;
        public readonly RangedValue<float> VerticalOffset;

        public HudAlignment(
            AxisX horizontal = AxisX.CenterTranslated, float horizontalOffset = 0f,
            AxisY vertical = AxisY.Top, float verticalOffset = 24f)
            : base("Alignment", "Screen anchor and pixel offsets. Usually edited by dragging in the HUD designer.")
        {
            Horizontal = EnumChoice("Horizontal", horizontal, "Horizontal anchor of the component.");
            HorizontalOffset = Float("HorizontalOffset", horizontalOffset, -4000f, 4000f, "px",
                "Horizontal offset from the anchor. For Right, positive moves left.");
            Vertical = EnumChoice("Vertical", vertical, "Vertical anchor of the component.");
            VerticalOffset = Float("VerticalOffset", verticalOffset, -4000f, 4000f, "px",
                "Vertical offset from the anchor. For Bottom, positive moves up.");
        }

        /// <summary>Computes the on-screen rect for content of the given (already scaled) size.</summary>
        public Rect GetBounds(float width, float height)
        {
            float x;
            switch (Horizontal.Get())
            {
                case AxisX.Left:
                    x = HorizontalOffset.Get();
                    break;
                case AxisX.Center:
                    x = Screen.width * 0.5f + HorizontalOffset.Get();
                    break;
                case AxisX.Right:
                    x = Screen.width - width - HorizontalOffset.Get();
                    break;
                default: // CenterTranslated
                    x = (Screen.width - width) * 0.5f + HorizontalOffset.Get();
                    break;
            }

            float y;
            switch (Vertical.Get())
            {
                case AxisY.Top:
                    y = VerticalOffset.Get();
                    break;
                case AxisY.Center:
                    y = Screen.height * 0.5f + VerticalOffset.Get();
                    break;
                case AxisY.Bottom:
                    y = Screen.height - height - VerticalOffset.Get();
                    break;
                default: // CenterTranslated
                    y = (Screen.height - height) * 0.5f + VerticalOffset.Get();
                    break;
            }

            return new Rect(x, y, width, height);
        }

        /// <summary>
        /// Writes the offsets so that the component's center lands on <paramref name="center"/>,
        /// keeping the current anchors. Inverse of <see cref="GetBounds"/>.
        /// </summary>
        public void SetFromCenter(Vector2 center, Vector2 size)
        {
            float x = center.x - size.x * 0.5f;
            float y = center.y - size.y * 0.5f;

            switch (Horizontal.Get())
            {
                case AxisX.Left:
                    HorizontalOffset.Set(x);
                    break;
                case AxisX.Center:
                    HorizontalOffset.Set(x - Screen.width * 0.5f);
                    break;
                case AxisX.Right:
                    HorizontalOffset.Set(Screen.width - x - size.x);
                    break;
                default:
                    HorizontalOffset.Set(center.x - Screen.width * 0.5f);
                    break;
            }

            switch (Vertical.Get())
            {
                case AxisY.Top:
                    VerticalOffset.Set(y);
                    break;
                case AxisY.Center:
                    VerticalOffset.Set(y - Screen.height * 0.5f);
                    break;
                case AxisY.Bottom:
                    VerticalOffset.Set(Screen.height - y - size.y);
                    break;
                default:
                    VerticalOffset.Set(center.y - Screen.height * 0.5f);
                    break;
            }
        }

        /// <summary>Restores the default anchor and offsets.</summary>
        public void ResetToDefault() => Restore();
    }
}
