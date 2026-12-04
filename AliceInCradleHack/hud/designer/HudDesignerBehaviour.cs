using AliceInCradleHack.utils.client;
using System;
using UnityEngine;

namespace AliceInCradleHack.hud.designer
{
    /// <summary>
    /// Hosts the HUD designer's OnGUI pass on a persistent hidden GameObject. Like
    /// ClickGuiBehaviour, every event type is passed through so dragging, scrolling
    /// and key presses are received.
    /// </summary>
    public class HudDesignerBehaviour : MonoBehaviour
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
                var host = new GameObject("AliceInCradleHack.HudDesigner");
                DontDestroyOnLoad(host);
                host.AddComponent<HudDesignerBehaviour>();
            }
            catch (Exception ex)
            {
                Log.Error("Failed to create HUD designer host object", ex);
            }
        }

        private void OnGUI()
        {
            if (_renderFailed) return;
            if (!HudDesigner.Instance.IsOpen) return;
            // Above the HUD (depth 100) and the ClickGUI (depth 0).
            GUI.depth = -60;
            try
            {
                HudDesigner.Instance.RenderFrame();
            }
            catch (Exception ex)
            {
                _renderFailed = true;
                Log.Error("HUD designer render failed", ex);
            }
        }
    }
}
