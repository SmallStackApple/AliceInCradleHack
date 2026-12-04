using AliceInCradleHack.module.modules.client.glass;
using UnityEngine;
using UnityEngine.Rendering;

namespace AliceInCradleHack.patch.patches
{
    /// <summary>Installs the glass capture pass on Unity's main/render-pipeline callback.</summary>
    public sealed class PatchUrpGrabPass : Patch
    {
        public override void Apply()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
        }

        public override void Remove()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
            LiquidGlassCapture.Uninstall();
            LiquidGlassCapture.Release();
        }

        private static void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            LiquidGlassCapture.EnsureInstalled();
        }
    }
}
