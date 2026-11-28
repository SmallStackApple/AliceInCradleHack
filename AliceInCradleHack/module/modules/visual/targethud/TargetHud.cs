using AliceInCradleHack.utils.client;
using AliceInCradleHack.utils.combat;
using m2d;
using nel;
using System;
using UnityEngine;
using GameNelM2DBase = AliceInCradleHack.utils.game.NelM2DBase;

namespace AliceInCradleHack.module.modules.visual.targethud
{
    /// <summary>
    /// Lightweight IMGUI target panel for native and custom movers.
    /// </summary>
    public class TargetHud : OnGuiRenderer<TargetHud>
    {
        public static M2Mover Target;
        public static bool Visible;
        public static float OffsetX;
        public static float OffsetY;

        private GUIStyle _titleStyle;
        private GUIStyle _textStyle;

        public static void EnsureCreated()
        {
            EnsureCreated("AliceInCradleHack.TargetHud");
        }

        protected override void Render()
        {
            M2Mover target = Target;
            if (!Visible || !TargetSelector.IsValidTarget(target)) return;

            PRNoel player = GameNelM2DBase.PlayerNoel;
            if (player == null) return;

            float dx = target.x - player.x;
            float dy = target.y - player.y;
            float distance = (float)Math.Sqrt(dx * dx + dy * dy);
            bool hasHealth = TargetSelector.TryGetHealth(target, out int hp, out int maxHp);

            const float width = 220f;
            const float height = 72f;
            var panel = new Rect((Screen.width - width) * 0.5f + OffsetX, OffsetY, width, height);

            EnsureStyles();
            GUI.Box(panel, GUIContent.none);
            GUI.Label(new Rect(panel.x + 10f, panel.y + 5f, width - 20f, 22f), target.GetType().Name, _titleStyle);

            string health = hasHealth ? $"{hp} / {maxHp}" : "Unknown";
            GUI.Label(new Rect(panel.x + 10f, panel.y + 27f, width - 20f, 20f),
                $"HP {health}    Distance {distance:0.00}", _textStyle);

            float ratio = hasHealth ? Mathf.Clamp01((float)hp / maxHp) : 0f;
            var background = new Rect(panel.x + 10f, panel.y + 54f, width - 20f, 8f);
            var foreground = new Rect(background.x, background.y, background.width * ratio, background.height);

            Color previous = GUI.color;
            GUI.color = new Color(0.12f, 0.12f, 0.12f, 0.9f);
            GUI.DrawTexture(background, Texture2D.whiteTexture);
            if (hasHealth)
            {
                GUI.color = Color.Lerp(new Color(0.9f, 0.2f, 0.2f), new Color(0.25f, 0.9f, 0.35f), ratio);
                if (foreground.width > 0f) GUI.DrawTexture(foreground, Texture2D.whiteTexture);
            }
            GUI.color = previous;
        }

        private void EnsureStyles()
        {
            if (_titleStyle != null) return;

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter
            };
            _textStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleCenter
            };
        }
    }
}
