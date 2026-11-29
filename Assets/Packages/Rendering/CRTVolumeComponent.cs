using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[VolumeComponentMenu("Post-processing/CRT Screen")]
[VolumeRequiresRendererFeatures(typeof(CRTScreenRendererFeature))]
[SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
public sealed class CRTVolumeComponent : VolumeComponent, IPostProcessComponent
{
    // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

    [Tooltip("Enable the CRT screen effect.")]
    public BoolParameter enabled = new BoolParameter(false, overrideState: true);

    [Tooltip("Strength of the subtle horizontal scanlines.")]
    public ClampedFloatParameter scanlineIntensity = new ClampedFloatParameter(0.12f, 0f, 0.5f);

    [Tooltip("Number of scanline cycles across the screen height.")]
    public ClampedFloatParameter scanlineDensity = new ClampedFloatParameter(540f, 100f, 1200f);

    [Tooltip("Small chromatic separation, strongest near screen edges.")]
    public ClampedFloatParameter rgbShift = new ClampedFloatParameter(0.0012f, 0f, 0.01f);

    [Tooltip("Darkening near screen corners.")]
    public ClampedFloatParameter vignetteIntensity = new ClampedFloatParameter(0.16f, 0f, 0.75f);

    // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

    public bool IsActive() => enabled.value && (scanlineIntensity.value > 0f || rgbShift.value > 0f || vignetteIntensity.value > 0f);

    public bool IsTileCompatible() => false;
}
