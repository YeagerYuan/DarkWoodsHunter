using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    // The two nearest cascades cover the room at their original texel density.
    [DisallowMultipleComponent]
    public sealed class StationCamera : MonoBehaviour
    {
        Camera eye;
        UniversalAdditionalCameraData cameraData;
        CameraOverrideOption colorOption;
        UniversalRenderPipelineAsset pipeline;
        float distance, split, border;

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            RenderPipelineManager.endCameraRendering += EndCamera;
        }

        void BeginCamera(ScriptableRenderContext context, Camera camera)
        {
            var hunter = Hunter.Current;
            if (!hunter || hunter.gameObject.scene != gameObject.scene || camera != hunter.eye ||
                GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp)
                return;

            eye = camera;
            cameraData = eye.GetUniversalAdditionalCameraData();
            colorOption = cameraData.requiresColorOption;
            // Studio materials do not sample the opaque colour buffer.
            cameraData.requiresColorTexture = false;

            var ends = urp.cascade4Split;
            float reach = urp.shadowDistance * ends.y;
            if (urp.shadowCascadeCount != 4 || reach < 38f) return;
            pipeline = urp;
            distance = urp.shadowDistance;
            split = urp.cascade2Split;
            border = urp.cascadeBorder;
            urp.shadowCascadeCount = 2;
            urp.shadowDistance = reach;
            urp.cascade2Split = ends.x / ends.y;
            urp.cascadeBorder = Mathf.Min(border, .07f);
        }

        void EndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (camera == eye) Restore();
        }

        void Restore()
        {
            if (pipeline)
            {
                pipeline.shadowCascadeCount = 4;
                pipeline.shadowDistance = distance;
                pipeline.cascade2Split = split;
                pipeline.cascadeBorder = border;
                pipeline = null;
            }
            if (cameraData) cameraData.requiresColorOption = colorOption;
            cameraData = null;
            eye = null;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            RenderPipelineManager.endCameraRendering -= EndCamera;
            Restore();
        }
    }
}
