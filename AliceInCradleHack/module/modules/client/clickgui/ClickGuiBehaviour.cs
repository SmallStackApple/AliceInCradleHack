using AliceInCradleHack.utils.client;
using System;
using UnityEngine;

namespace AliceInCradleHack.module.modules.client.clickgui
{
    /// <summary>
    /// Hosts the ClickGUI's OnGUI rendering on a persistent hidden GameObject. Unlike
    /// <see cref="OnGuiRenderer{T}"/>, every OnGUI event type is passed through so native
    /// IMGUI controls (buttons, text fields, scroll wheel) receive mouse and keyboard input.
    /// </summary>
    public class ClickGuiBehaviour : MonoBehaviour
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
                var host = new GameObject("AliceInCradleHack.ClickGui");
                DontDestroyOnLoad(host);
                host.AddComponent<ClickGuiBehaviour>();
            }
            catch (Exception ex)
            {
                Log.Error("Failed to create ClickGUI host object", ex);
            }
        }

        private void OnGUI()
        {
            if (_renderFailed) return;
            if (!ClickGui.Instance.ShouldRender) return;
            try
            {
                ClickGui.Instance.RenderFrame();
            }
            catch (Exception ex)
            {
                _renderFailed = true;
                Log.Error("ClickGUI render failed", ex);
            }
        }
    }
}
