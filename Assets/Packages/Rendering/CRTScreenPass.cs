using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

public sealed class CRTScreenPass : ScriptableRenderPass
{
    // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

    private const string PassName = "CRT Screen";

    private static readonly int ScanlineIntensityId = Shader.PropertyToID("_ScanlineIntensity");
    private static readonly int ScanlineDensityId = Shader.PropertyToID("_ScanlineDensity");
    private static readonly int RgbShiftId = Shader.PropertyToID("_RgbShift");
    private static readonly int VignetteIntensityId = Shader.PropertyToID("_VignetteIntensity");

    private readonly Material material;
    private CRTVolumeComponent volume;

    // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

    public CRTScreenPass(Material material)
    {
        this.material = material;
        renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        requiresIntermediateTexture = true;
    }

    public void Setup(CRTVolumeComponent volume)
    {
        this.volume = volume;
    }

    private sealed class PassData
    {
        public Material material;
        public TextureHandle source;
        public TextureHandle destination;
        public float scanlineIntensity;
        public float scanlineDensity;
        public float rgbShift;
        public float vignetteIntensity;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        var resourceData = frameData.Get<UniversalResourceData>();
        var cameraData = frameData.Get<UniversalCameraData>();

        if (resourceData.isActiveTargetBackBuffer)
            return;

        var source = resourceData.activeColorTexture;
        var descriptor = cameraData.cameraTargetDescriptor;
        descriptor.depthBufferBits = 0;
        descriptor.msaaSamples = 1;

        var destination = UniversalRenderer.CreateRenderGraphTexture(
            renderGraph, descriptor, "_CRTScreenTexture", false, FilterMode.Bilinear);

        using (var builder = renderGraph.AddRasterRenderPass<PassData>(PassName, out var passData))
        {
            passData.material = material;
            passData.source = source;
            passData.destination = destination;
            passData.scanlineIntensity = volume.scanlineIntensity.value;
            passData.scanlineDensity = volume.scanlineDensity.value;
            passData.rgbShift = volume.rgbShift.value;
            passData.vignetteIntensity = volume.vignetteIntensity.value;

            builder.UseTexture(source, AccessFlags.Read);
            builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
            builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
            {
                data.material.SetFloat(ScanlineIntensityId, data.scanlineIntensity);
                data.material.SetFloat(ScanlineDensityId, data.scanlineDensity);
                data.material.SetFloat(RgbShiftId, data.rgbShift);
                data.material.SetFloat(VignetteIntensityId, data.vignetteIntensity);
                Blitter.BlitTexture(context.cmd, data.source, new Vector4(1f, 1f, 0f, 0f), data.material, 0);
            });
        }

        using (var builder = renderGraph.AddRasterRenderPass<PassData>(PassName + " Copy", out var passData))
        {
            passData.material = material;
            passData.source = destination;

            builder.UseTexture(destination, AccessFlags.Read);
            builder.SetRenderAttachment(resourceData.activeColorTexture, 0, AccessFlags.Write);
            builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                Blitter.BlitTexture(context.cmd, data.source, new Vector4(1f, 1f, 0f, 0f), data.material, 1));
        }
    }
}
