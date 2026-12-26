using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace AbujaRush.Rendering
{
    public class AbujaVolumetricFogFeature : ScriptableRendererFeature
    {
        [SerializeField] private Material fogMaterial;
        [SerializeField] private RenderPassEvent injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;

        private Material runtimeMaterial;
        private AbujaVolumetricFogPass fogPass;

        public override void Create()
        {
            EnsureMaterial();
            fogPass = new AbujaVolumetricFogPass(GetActiveMaterial())
            {
                renderPassEvent = injectionPoint
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            EnsureMaterial();
            Material mat = GetActiveMaterial();
            if (mat == null || fogPass == null)
                return;

            if (AbujaRenderingManager.VolumetricFogGlobalStrength <= 0.001f)
                return;

            Camera cam = renderingData.cameraData.camera;
            if (cam == null)
                return;
            if (cam.name.StartsWith("AbujaPlanarReflection"))
                return;
            CameraType ct = renderingData.cameraData.cameraType;
            if (ct != CameraType.Game && ct != CameraType.SceneView)
                return;

            fogPass.SetMaterial(mat);
            fogPass.renderPassEvent = injectionPoint;
            renderer.EnqueuePass(fogPass);
        }

        protected override void Dispose(bool disposing)
        {
            if (runtimeMaterial != null)
            {
                if (Application.isPlaying)
                    Destroy(runtimeMaterial);
                else
                    DestroyImmediate(runtimeMaterial);
                runtimeMaterial = null;
            }
            base.Dispose(disposing);
        }

        private Material GetActiveMaterial() => fogMaterial != null ? fogMaterial : runtimeMaterial;

        private void EnsureMaterial()
        {
            if (fogMaterial != null || runtimeMaterial != null)
                return;

            Shader s = Shader.Find("Abuja/VolumetricFog");
            if (s != null && s.isSupported)
            {
                runtimeMaterial = new Material(s)
                {
                    name = "Abuja_VolumetricFog_RuntimeMat",
                    hideFlags = HideFlags.HideAndDontSave
                };
            }
        }

        public void SetMaterialAsset(Material mat)
        {
            fogMaterial = mat;
        }

        private sealed class AbujaVolumetricFogPass : ScriptableRenderPass
        {
            private Material material;
            private static readonly Vector4 ScaleBias = new Vector4(1f, 1f, 0f, 0f);

            public AbujaVolumetricFogPass(Material mat)
            {
                material = mat;
                profilingSampler = new ProfilingSampler("AbujaVolumetricFog");
                ConfigureInput(ScriptableRenderPassInput.Depth);
            }

            public void SetMaterial(Material mat) => material = mat;

            private sealed class PassData
            {
                internal TextureHandle sourceColor;
                internal TextureHandle depthTexture;
                internal Material material;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (material == null)
                    return;

                UniversalResourceData resourcesData = frameData.Get<UniversalResourceData>();
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

                if (resourcesData.isActiveTargetBackBuffer)
                    return;
                if (!resourcesData.activeColorTexture.IsValid() || !resourcesData.cameraDepthTexture.IsValid())
                    return;
                if (cameraData.cameraType != CameraType.Game && cameraData.cameraType != CameraType.SceneView)
                    return;
                if (cameraData.camera != null && cameraData.camera.name.StartsWith("AbujaPlanarReflection"))
                    return;

                TextureDesc copyDesc = renderGraph.GetTextureDesc(resourcesData.activeColorTexture);
                copyDesc.name = "_AbujaVolumetricFogSource";
                copyDesc.clearBuffer = false;
                copyDesc.depthBufferBits = DepthBits.None;
                TextureHandle copiedColor = renderGraph.CreateTexture(copyDesc);

                renderGraph.AddBlitPass(resourcesData.activeColorTexture, copiedColor, Vector2.one, Vector2.zero, passName: "AbujaVolFog_CopyColor");

                using (IRasterRenderGraphBuilder builder = renderGraph.AddRasterRenderPass<PassData>("AbujaVolumetricFog", out PassData passData, profilingSampler))
                {
                    passData.sourceColor = copiedColor;
                    passData.depthTexture = resourcesData.cameraDepthTexture;
                    passData.material = material;

                    builder.UseTexture(passData.sourceColor, AccessFlags.Read);
                    builder.UseTexture(passData.depthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(resourcesData.activeColorTexture, 0, AccessFlags.Write);

                    builder.SetRenderFunc(static (PassData data, RasterGraphContext rgContext) =>
                    {
                        Blitter.BlitTexture(rgContext.cmd, data.sourceColor, ScaleBias, data.material, 0);
                    });
                }
            }
        }
    }
}
