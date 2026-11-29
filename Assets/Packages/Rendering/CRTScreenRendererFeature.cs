using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public sealed class CRTScreenRendererFeature : ScriptableRendererFeature
{
    // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

    [SerializeField] private Shader shader;

    private Material material;
    private CRTScreenPass pass;

    // ===== ===== ===== ===== ===== ===== ===== ===== ===== =====

    public override void Create()
    {
        CoreUtils.Destroy(material);
        material = CoreUtils.CreateEngineMaterial(shader);
        pass = new CRTScreenPass(material);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (renderingData.cameraData.cameraType != CameraType.Game || !renderingData.cameraData.postProcessEnabled)
            return;

        var volume = VolumeManager.instance.stack.GetComponent<CRTVolumeComponent>();
        if (!volume.IsActive())
            return;

        pass.Setup(volume);
        renderer.EnqueuePass(pass);
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
        material = null;
        pass = null;
    }
}
