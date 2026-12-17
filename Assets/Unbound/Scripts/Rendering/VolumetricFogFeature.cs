using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace Unbound.Rendering
{
    /// <summary>
    /// Unity 6 URP Render Graph ScriptableRendererFeature rendering world-space
    /// height & distance volumetric fog with directional sun scattering.
    /// </summary>
    public sealed class VolumetricFogFeature : ScriptableRendererFeature
    {
        [SerializeField] private Shader _fogShader;
        [SerializeField] private RenderPassEvent _injectionPoint = RenderPassEvent.BeforeRenderingPostProcessing;

        private Material _material;
        private VolumetricFogPass _pass;

        public Shader FogShader
        {
            get => _fogShader;
            set => _fogShader = value;
        }

        public override void Create()
        {
            if (_fogShader == null)
            {
                _fogShader = Shader.Find("Unbound/VolumetricFog");
            }

            if (_fogShader != null && _material == null)
            {
                _material = CoreUtils.CreateEngineMaterial(_fogShader);
            }

            _pass = new VolumetricFogPass(_material)
            {
                renderPassEvent = _injectionPoint
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (_material == null || _pass == null) return;
            if (renderingData.cameraData.isPreviewCamera) return;

            var volume = VolumeManager.instance.stack.GetComponent<VolumetricFogVolume>();
            if (volume == null || !volume.IsActive()) return;

            _pass.ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color);
            _pass.Setup(volume);
            renderer.EnqueuePass(_pass);
        }

        protected override void Dispose(bool disposing)
        {
            if (_material != null)
            {
                CoreUtils.Destroy(_material);
                _material = null;
            }
        }

        private sealed class VolumetricFogPass : ScriptableRenderPass
        {
            private static readonly int FogColorId = Shader.PropertyToID("_UnboundFogColor");
            private static readonly int SunColorId = Shader.PropertyToID("_UnboundSunScatterColor");
            private static readonly int FogParamsId = Shader.PropertyToID("_UnboundFogParams");
            private static readonly int ScatterParamsId = Shader.PropertyToID("_UnboundScatterParams");

            private sealed class PassData
            {
                public TextureHandle Source;
                public TextureHandle Destination;
                public Material Material;
            }

            private readonly Material _material;
            private VolumetricFogVolume _volume;

            public VolumetricFogPass(Material material)
            {
                _material = material;
            }

            public void Setup(VolumetricFogVolume volume)
            {
                _volume = volume;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (_material == null || _volume == null) return;

                UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
                UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

                TextureHandle activeColor = resourceData.activeColorTexture;
                if (!activeColor.IsValid() || resourceData.isActiveTargetBackBuffer) return;

                _material.SetColor(FogColorId, _volume.FogColor.value);
                _material.SetColor(SunColorId, _volume.SunScatterColor.value);
                _material.SetVector(FogParamsId, new Vector4(
                    _volume.Density.value,
                    _volume.BaseHeight.value,
                    _volume.HeightFalloff.value,
                    _volume.StartDistance.value
                ));
                _material.SetVector(ScatterParamsId, new Vector4(
                    _volume.MaxOpacity.value,
                    _volume.SunScatterPower.value,
                    _volume.SunScatterIntensity.value,
                    0f
                ));

                RenderTextureDescriptor desc = cameraData.cameraTargetDescriptor;
                desc.depthBufferBits = 0;
                desc.msaaSamples = 1;
                TextureHandle tempColor = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "_UnboundVolumetricFogTemp", false);

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Unbound Volumetric Fog", out var passData))
                {
                    passData.Source = activeColor;
                    passData.Destination = tempColor;
                    passData.Material = _material;

                    builder.UseTexture(passData.Source, AccessFlags.Read);
                    if (resourceData.cameraDepthTexture.IsValid())
                    {
                        builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                    }
                    builder.SetRenderAttachment(passData.Destination, 0, AccessFlags.Write);

                    builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f), data.Material, 0);
                    });
                }

                using (var builder = renderGraph.AddRasterRenderPass<PassData>("Unbound Volumetric Fog Blit Back", out var passData))
                {
                    passData.Source = tempColor;
                    passData.Destination = activeColor;

                    builder.UseTexture(passData.Source, AccessFlags.Read);
                    builder.SetRenderAttachment(passData.Destination, 0, AccessFlags.Write);

                    builder.SetRenderFunc((PassData data, RasterGraphContext ctx) =>
                    {
                        Blitter.BlitTexture(ctx.cmd, data.Source, new Vector4(1f, 1f, 0f, 0f), 0, false);
                    });
                }
            }
        }
    }
}
