using AliceInCradleHack.utils.client;
using System;
using UnityEngine;

namespace AliceInCradleHack.hud
{
    /// <summary>
    /// Single persistent host for all HUD components: ticks them from Update and draws
    /// them on the IMGUI Repaint event. Replaces the per-module OnGuiRenderer hosts.
    /// </summary>
    public class HudRenderer : MonoBehaviour
    {
        private static bool _created;
        private bool _renderFailed;

        /// <summary>Creates the host GameObject once. Safe to call every frame.</summary>
        public static void EnsureCreated()
        {
            if (_created) return;
            _created = true;
            try
            {
                var host = new GameObject("AliceInCradleHack.Hud");
                DontDestroyOnLoad(host);
                host.AddComponent<HudRenderer>();
            }
            catch (Exception ex)
            {
                Log.Error("Failed to create HUD host object", ex);
            }
        }

        private void Update()
        {
            HudManager.Tick(Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        }

        private void OnGUI()
        {
            if (_renderFailed) return;
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            // Draw below interactive overlays (ClickGUI depth 0, HUD designer negative).
            GUI.depth = 100;
            try
            {
                HudManager.Render();
            }
            catch (Exception ex)
            {
                _renderFailed = true;
                Log.Error("HUD render failed", ex);
            }
        }
    }
}
