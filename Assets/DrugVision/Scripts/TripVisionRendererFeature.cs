using UnityEngine;
using UnityEngine.Rendering.Universal;

// Keep URP's full-screen blit, but only enqueue it for the opted-in driving camera.
public sealed class TripVisionRendererFeature : FullScreenPassRendererFeature
{
    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        Camera camera = renderingData.cameraData.camera;
        if (camera.cameraType != CameraType.Game ||
            !camera.TryGetComponent(out TripVisionController controller))
            return;

        Material instance = controller.ActiveMaterial;
        if (instance == null)
            return;

        // URP captures the material in SetupMembers when the pass is enqueued.
        Material original = passMaterial;
        try
        {
            passMaterial = instance;
            base.AddRenderPasses(renderer, ref renderingData);
        }
        finally
        {
            passMaterial = original;
        }
    }
}
