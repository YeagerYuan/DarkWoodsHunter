using DarkWoods.Studio;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    // The world renderer excludes the first-person layer from its velocity pass.
    // On temporal cameras, draw just the grip and injector into the existing
    // motion buffers so the fast stroke does not leave a duplicate hand behind.
    internal sealed class AidMotionVectors : ScriptableRenderPass
    {
        // Preserve the authored light layers. This additional bit is local to the
        // runtime grip renderers and is filtered together with FirstPersonOverlay.
        const uint GripMask = 1u << 24;
        readonly Material material;
        readonly int pass;
        Transform trackedArm;

        internal AidMotionVectors(MedicalInjector injector)
        {
            renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
            ConfigureInput(ScriptableRenderPassInput.Motion);
            var source = injector.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            material = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            material.SetShaderPassEnabled("MotionVectors", true);
            pass = material.FindPass("MotionVectors");
            if (pass >= 0) Track(injector.transform);
        }

        static void Track(Transform root)
        {
            foreach (var part in root.GetComponentsInChildren<Renderer>(true))
            {
                part.renderingLayerMask |= GripMask;
                part.motionVectorGenerationMode = MotionVectorGenerationMode.Object;
                if (part is SkinnedMeshRenderer skin) skin.skinnedMotionVectors = true;
            }
        }

        internal void Enqueue(ScriptableRenderer renderer, Transform arm)
        {
            if (pass < 0 || !arm) return;
            if (trackedArm != arm)
            {
                Track(arm);
                trackedArm = arm;
            }
            renderer.EnqueuePass(this);
        }

        internal void Dispose() => Object.Destroy(material);

        sealed class PassData
        {
            internal RendererListHandle renderers;
        }

        public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
        {
            var targets = frame.Get<UniversalResourceData>();
            if (!targets.motionVectorColor.IsValid() || !targets.motionVectorDepth.IsValid()) return;
            var camera = frame.Get<UniversalCameraData>().camera;
            var sorting = new SortingSettings(camera) { criteria = SortingCriteria.CommonOpaque };
            // The skinned hand and URP Lit cartridge use different colour passes.
            // Both need the previous bone and object matrices for the velocity pass.
            var draw = new DrawingSettings(new ShaderTagId("UniversalForwardOnly"), sorting)
            {
                perObjectData = PerObjectData.MotionVectors,
                enableInstancing = true,
                overrideMaterial = material,
                overrideMaterialPassIndex = pass
            };
            draw.SetShaderPassName(1, new ShaderTagId("UniversalForward"));
            draw.SetShaderPassName(2, new ShaderTagId("UniversalGBuffer"));
            var filter = new FilteringSettings(RenderQueueRange.opaque, KV2Rig.Mask, GripMask);
            var cull = frame.Get<UniversalRenderingData>().cullResults;
            using var builder = graph.AddRasterRenderPass<PassData>("First person aid motion", out var data);
            data.renderers = graph.CreateRendererList(new RendererListParams(cull, draw, filter));
            builder.UseRendererList(data.renderers);
            builder.SetRenderAttachment(targets.motionVectorColor, 0, AccessFlags.ReadWrite);
            builder.SetRenderAttachmentDepth(targets.motionVectorDepth, AccessFlags.ReadWrite);
            builder.SetRenderFunc(static (PassData p, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(p.renderers));
        }
    }
}
