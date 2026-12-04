using AliceInCradleHack.utils.client;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace AliceInCradleHack.module.modules.client.glass
{
    /// <summary>
    /// Owns the scene capture and its shared blur pyramid. Capture is invoked from the game's
    /// URPGrabPass after its own scene copy, before IMGUI and before the temporary source is released.
    /// </summary>
    public static class LiquidGlassCapture
    {
        private static int _capturedFrame = -1;
        private static bool _captureLogged;
        private static LiquidGlassRenderFeature _feature;
        private static ScriptableRenderer _renderer;
        private static RenderTexture _scene;
        private static RenderTexture _blurA;
        private static RenderTexture _blurB;
        private static RenderTexture _hazeA;
        private static RenderTexture _hazeB;

        public static Texture Scene => _scene;
        public static Texture Blur => _blurA;
        public static Texture Haze => _hazeA;
        public static bool HasCurrentFrame => _capturedFrame == Time.frameCount && _scene != null;

        public static void EnsureInstalled()
        {
            try
            {
                var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                var renderer = pipeline == null ? null : pipeline.scriptableRenderer;
                if (renderer == null) return;
                if (_feature != null && _renderer == renderer) return;

                Uninstall();
                var featuresField = typeof(ScriptableRenderer).GetField("m_RendererFeatures",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (featuresField?.GetValue(renderer) is not List<ScriptableRendererFeature> features)
                    return;
                if (features.OfType<LiquidGlassRenderFeature>().Any()) return;

                _feature = ScriptableObject.CreateInstance<LiquidGlassRenderFeature>();
                _feature.name = "AliceInCradleHack Liquid Glass";
                _feature.hideFlags = HideFlags.HideAndDontSave;
                _feature.Create();
                features.Add(_feature);
                _feature.SetActive(true);
                _renderer = renderer;
                Log.Info("Liquid glass URP capture installed.");
            }
            catch (Exception ex)
            {
                Log.Warn($"Unable to install the liquid glass URP capture: {ex.Message}");
            }
        }

        public static void Uninstall()
        {
            if (_renderer != null)
            {
                var featuresField = typeof(ScriptableRenderer).GetField("m_RendererFeatures",
                    BindingFlags.Instance | BindingFlags.NonPublic);
                if (featuresField?.GetValue(_renderer) is List<ScriptableRendererFeature> features)
                    features.Remove(_feature);
            }
            if (_feature != null)
            {
                _feature.SetActive(false);
                UnityEngine.Object.Destroy(_feature);
            }
            _feature = null;
            _renderer = null;
        }

        public static void Capture(ScriptableRenderContext context, RTHandle source)
        {
            if (source?.rt == null || !GuiAppearance.UseLiquidGlass) return;
            var blurMaterial = LiquidGlassRenderer.BlurMaterial;
            if (blurMaterial == null) return;

            var sourceTexture = source.rt;
            EnsureTexture(ref _scene, sourceTexture.descriptor, 1);
            EnsureTexture(ref _blurA, sourceTexture.descriptor, 2);
            EnsureTexture(ref _blurB, sourceTexture.descriptor, 2);
            EnsureTexture(ref _hazeA, sourceTexture.descriptor, 4);
            EnsureTexture(ref _hazeB, sourceTexture.descriptor, 4);

            var cmd = CommandBufferPool.Get("AliceInCradleHack.LiquidGlass");
            try
            {
                cmd.Blit(source, _scene);

                // A half-resolution, soft blur for menus and the residual Vogel-disc frost.
                cmd.Blit(_scene, _blurA, blurMaterial, 0);
                BlurPass(cmd, _blurA, _blurB, 1.5f);

                // A wider quarter-resolution haze shared by pills and notifications.
                cmd.Blit(_blurA, _hazeA, blurMaterial, 0);
                BlurPass(cmd, _hazeA, _hazeB, 3f);

                context.ExecuteCommandBuffer(cmd);
                _capturedFrame = Time.frameCount;
                if (!_captureLogged)
                {
                    _captureLogged = true;
                    Log.Info($"Liquid glass scene capture active ({_scene.width}x{_scene.height}).");
                }
            }
            finally
            {
                CommandBufferPool.Release(cmd);
            }
        }

        public static void Release()
        {
            Release(ref _scene);
            Release(ref _blurA);
            Release(ref _blurB);
            Release(ref _hazeA);
            Release(ref _hazeB);
            _capturedFrame = -1;
        }

        private static void BlurPass(CommandBuffer cmd, RenderTexture source, RenderTexture temporary,
            float radius)
        {
            cmd.SetGlobalVector("_AicBlurVector", new Vector4(radius / source.width, 0f, 0f, 0f));
            cmd.Blit(source, temporary, LiquidGlassRenderer.BlurMaterial, 1);
            cmd.SetGlobalVector("_AicBlurVector", new Vector4(0f, radius / source.height, 0f, 0f));
            cmd.Blit(temporary, source, LiquidGlassRenderer.BlurMaterial, 2);
        }

        private static void EnsureTexture(ref RenderTexture texture, RenderTextureDescriptor descriptor,
            int divisor)
        {
            int width = Mathf.Max(1, descriptor.width / divisor);
            int height = Mathf.Max(1, descriptor.height / divisor);
            if (texture != null && texture.width == width && texture.height == height &&
                texture.graphicsFormat == descriptor.graphicsFormat) return;

            Release(ref texture);
            descriptor.width = width;
            descriptor.height = height;
            descriptor.depthBufferBits = 0;
            descriptor.msaaSamples = 1;
            descriptor.mipCount = 0;
            descriptor.useMipMap = false;
            descriptor.autoGenerateMips = false;
            texture = new RenderTexture(descriptor)
            {
                name = "AliceInCradleHack.LiquidGlass." + divisor + "x",
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            texture.Create();
        }

        private static void Release(ref RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            UnityEngine.Object.Destroy(texture);
            texture = null;
        }

        private sealed class LiquidGlassRenderFeature : ScriptableRendererFeature
        {
            private LiquidGlassRenderPass _pass;

            public override void Create()
            {
                _pass = new LiquidGlassRenderPass
                {
                    renderPassEvent = RenderPassEvent.AfterRenderingTransparents
                };
            }

            public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
            {
                if (_pass != null) renderer.EnqueuePass(_pass);
            }
        }

        private sealed class LiquidGlassRenderPass : ScriptableRenderPass
        {
            public override void Execute(ScriptableRenderContext context, ref RenderingData renderingData)
            {
                if (!GuiAppearance.UseLiquidGlass) return;
                Capture(context, renderingData.cameraData.renderer.cameraColorTargetHandle);
            }
        }
    }
}
