using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.RenderGraphModule.Util;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    public sealed class HarbourRealismRendererFeature : ScriptableRendererFeature
    {
        [Tooltip("灰潮港写实增强着色器（Hidden/DarkWoods/HarbourRealism），显式引用可防止打包裁剪。")]
        public Shader realismShader;

        Material m_Material;
        HarbourOpaqueRealismPass m_OpaquePass;
        HarbourAtmospherePass m_AtmospherePass;

        static readonly int kBlitTextureId = Shader.PropertyToID("_BlitTexture");
        static readonly int kBlitScaleBiasId = Shader.PropertyToID("_BlitScaleBias");
        static readonly int kSunDirId = Shader.PropertyToID("_HarbourSunDir");
        static readonly int kSunColorId = Shader.PropertyToID("_HarbourSunColor");
        static readonly int kSunScreenPosId = Shader.PropertyToID("_HarbourSunScreenPos");
        static readonly int kFrameParamsId = Shader.PropertyToID("_HarbourFrameParams");

        static readonly int kContactParamsId = Shader.PropertyToID("_ContactParams");
        static readonly int kContactFadeParamsId = Shader.PropertyToID("_ContactFadeParams");
        static readonly int kContactTintId = Shader.PropertyToID("_ContactTint");

        static readonly int kSSRTextureId = Shader.PropertyToID("_HarbourSSRTexture");
        static readonly int kSSRTexelSizeId = Shader.PropertyToID("_HarbourSSRTexelSize");
        static readonly int kSSRParamsId = Shader.PropertyToID("_SSRParams");
        static readonly int kSSRSurfaceParamsId = Shader.PropertyToID("_SSRSurfaceParams");
        static readonly int kSSRZoneParamsId = Shader.PropertyToID("_SSRZoneParams");

        static readonly int kAtmosParamsId = Shader.PropertyToID("_AtmosParams");
        static readonly int kAtmosHeightParamsId = Shader.PropertyToID("_AtmosHeightParams");
        static readonly int kAtmosFogColorId = Shader.PropertyToID("_AtmosFogColor");
        static readonly int kAtmosSunScatterColorId = Shader.PropertyToID("_AtmosSunScatterColor");
        static readonly int kSunShaftParamsId = Shader.PropertyToID("_SunShaftParams");

        public override void Create()
        {
            if (realismShader == null)
                realismShader = Shader.Find("Hidden/DarkWoods/HarbourRealism");

            if (realismShader != null)
                m_Material = CoreUtils.CreateEngineMaterial(realismShader);

            m_OpaquePass = new HarbourOpaqueRealismPass
            {
                renderPassEvent = RenderPassEvent.AfterRenderingSkybox
            };
            m_AtmospherePass = new HarbourAtmospherePass
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing
            };
        }

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            var camData = renderingData.cameraData;
            if (camData.cameraType == CameraType.Reflection || camData.cameraType == CameraType.Preview)
                return;
            if (camData.camera != null && camData.camera.orthographic)
                return;
            if (!camData.postProcessEnabled)
                return;

            var volume = VolumeManager.instance.stack.GetComponent<HarbourRealismVolume>();
            if (volume == null || !volume.IsActive())
                return;

            if (m_Material == null)
            {
                if (realismShader == null)
                    realismShader = Shader.Find("Hidden/DarkWoods/HarbourRealism");
                if (realismShader == null)
                    return;
                m_Material = CoreUtils.CreateEngineMaterial(realismShader);
            }

            bool runOpaque = volume.contactShadowIntensity.value > 0.001f || volume.ssrIntensity.value > 0.001f;
            bool runAtmos = volume.atmosIntensity.value > 0.001f;

            if (runOpaque)
            {
                m_OpaquePass.Setup(m_Material, volume);
                renderer.EnqueuePass(m_OpaquePass);
            }

            if (runAtmos)
            {
                m_AtmospherePass.Setup(m_Material, volume);
                renderer.EnqueuePass(m_AtmospherePass);
            }
        }

        protected override void Dispose(bool disposing)
        {
            CoreUtils.Destroy(m_Material);
            m_Material = null;
        }

        static void PopulateSunData(UniversalCameraData cameraData, UniversalLightData lightData, out Vector4 sunDir, out Vector4 sunColor, out Vector4 sunScreen)
        {
            sunDir = new Vector4(0f, 1f, 0f, 0f);
            sunColor = new Vector4(1f, 0.95f, 0.9f, 1f);
            sunScreen = Vector4.zero;

            int idx = lightData.mainLightIndex;
            if (idx < 0 || idx >= lightData.visibleLights.Length)
                return;

            VisibleLight mainLight = lightData.visibleLights[idx];
            if (mainLight.lightType != LightType.Directional)
                return;

            Vector3 dirToSun = -mainLight.localToWorldMatrix.GetColumn(2).normalized;
            sunDir = new Vector4(dirToSun.x, dirToSun.y, dirToSun.z, 1f);
            Color fc = mainLight.finalColor;
            sunColor = new Vector4(fc.r, fc.g, fc.b, 1f);

            Camera cam = cameraData.camera;
            if (cam != null)
            {
                Vector3 farSunWorld = cam.transform.position + dirToSun * 1000f;
                Vector3 vp = cam.WorldToViewportPoint(farSunWorld);
                float facing = Mathf.Clamp01(Vector3.Dot(cam.transform.forward, dirToSun));
                float inFront = vp.z > 0f ? 1f : 0f;
                float offScreenFade = 1f - Mathf.Clamp01((Mathf.Max(Mathf.Abs(vp.x - 0.5f), Mathf.Abs(vp.y - 0.5f)) - 0.45f) * 1.25f);
                sunScreen = new Vector4(vp.x, vp.y, facing, inFront * offScreenFade);
            }
        }

        static void ApplyCommonProperties(MaterialPropertyBlock block, TextureHandle sourceColor, Vector4 sunDir, Vector4 sunColor, Vector4 sunScreen, Vector4 frameParams)
        {
            block.Clear();
            block.SetTexture(kBlitTextureId, sourceColor);
            block.SetVector(kBlitScaleBiasId, new Vector4(1f, 1f, 0f, 0f));
            block.SetVector(kSunDirId, sunDir);
            block.SetVector(kSunColorId, sunColor);
            block.SetVector(kSunScreenPosId, sunScreen);
            block.SetVector(kFrameParamsId, frameParams);
        }

        sealed class HarbourOpaqueRealismPass : ScriptableRenderPass
        {
            static readonly MaterialPropertyBlock s_Block = new MaterialPropertyBlock();
            static readonly ProfilingSampler s_ContactSampler = new ProfilingSampler("Harbour Contact Shadows");
            static readonly ProfilingSampler s_SSRTraceSampler = new ProfilingSampler("Harbour SSR Trace");
            static readonly ProfilingSampler s_SSRCompSampler = new ProfilingSampler("Harbour SSR Composite");

            Material m_Material;
            HarbourRealismVolume m_Volume;

            public HarbourOpaqueRealismPass()
            {
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Normal);
                requiresIntermediateTexture = true;
            }

            public void Setup(Material material, HarbourRealismVolume volume)
            {
                m_Material = material;
                m_Volume = volume;
            }

            class ContactPassData
            {
                public Material material;
                public TextureHandle source;
                public Vector4 sunDir, sunColor, sunScreen, frameParams;
                public Vector4 contactParams, contactFadeParams, contactTint;
            }

            class SSRTracePassData
            {
                public Material material;
                public TextureHandle source;
                public Vector4 sunDir, sunColor, sunScreen, frameParams;
                public Vector4 ssrParams, ssrSurfaceParams, ssrZoneParams;
            }

            class SSRCompPassData
            {
                public Material material;
                public TextureHandle source;
                public TextureHandle ssrTex;
                public Vector4 sunDir, sunColor, sunScreen, frameParams;
                public Vector4 ssrTexelSize, ssrParams, ssrSurfaceParams, ssrZoneParams;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (m_Material == null || m_Volume == null)
                    return;

                var resourceData = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                var lightData = frameData.Get<UniversalLightData>();

                if (resourceData.isActiveTargetBackBuffer || !resourceData.activeColorTexture.IsValid())
                    return;
                if (!resourceData.cameraDepthTexture.IsValid() || !resourceData.cameraNormalsTexture.IsValid())
                    return;

                PopulateSunData(cameraData, lightData, out var sunDir, out var sunColor, out var sunScreen);

                var colorDesc = renderGraph.GetTextureDesc(resourceData.activeColorTexture);
                colorDesc.msaaSamples = MSAASamples.None;
                colorDesc.depthBufferBits = 0;
                colorDesc.clearBuffer = false;

                var frameParams = new Vector4(Time.frameCount & 63, colorDesc.width, colorDesc.height, m_Volume.contactShadowNearExclude.value);

                bool doContact = m_Volume.contactShadowIntensity.value > 0.001f && sunDir.w > 0.5f;
                bool doSSR = m_Volume.ssrIntensity.value > 0.001f;

                TextureHandle currentColor = resourceData.activeColorTexture;

                // 1. Screen Space Contact Shadows
                if (doContact)
                {
                    var contactDesc = colorDesc;
                    contactDesc.name = "_HarbourContactColor";
                    TextureHandle contactOut = renderGraph.CreateTexture(contactDesc);

                    using (var builder = renderGraph.AddRasterRenderPass<ContactPassData>("Harbour Contact Shadows", out var passData, s_ContactSampler))
                    {
                        passData.material = m_Material;
                        passData.source = currentColor;
                        passData.sunDir = sunDir;
                        passData.sunColor = sunColor;
                        passData.sunScreen = sunScreen;
                        passData.frameParams = frameParams;
                        passData.contactParams = new Vector4(
                            m_Volume.contactShadowIntensity.value,
                            m_Volume.contactShadowLength.value,
                            m_Volume.contactShadowSteps.value,
                            m_Volume.contactShadowThickness.value);
                        passData.contactFadeParams = new Vector4(
                            m_Volume.contactShadowMaxDistance.value,
                            m_Volume.contactShadowNearExclude.value, 0f, 0f);
                        passData.contactTint = m_Volume.contactShadowTint.value;

                        builder.UseTexture(currentColor, AccessFlags.Read);
                        builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                        builder.UseTexture(resourceData.cameraNormalsTexture, AccessFlags.Read);
                        builder.SetRenderAttachment(contactOut, 0, AccessFlags.Write);

                        builder.SetRenderFunc((ContactPassData data, RasterGraphContext ctx) =>
                        {
                            ApplyCommonProperties(s_Block, data.source, data.sunDir, data.sunColor, data.sunScreen, data.frameParams);
                            s_Block.SetVector(kContactParamsId, data.contactParams);
                            s_Block.SetVector(kContactFadeParamsId, data.contactFadeParams);
                            s_Block.SetVector(kContactTintId, data.contactTint);
                            ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 0, MeshTopology.Triangles, 3, 1, s_Block);
                        });
                    }

                    currentColor = contactOut;
                }

                // 2. Screen Space Reflections (Half-res Trace -> Full-res Bilateral Composite)
                if (doSSR)
                {
                    var ssrDesc = colorDesc;
                    ssrDesc.width = Mathf.Max(1, colorDesc.width / 2);
                    ssrDesc.height = Mathf.Max(1, colorDesc.height / 2);
                    ssrDesc.colorFormat = GraphicsFormat.R16G16B16A16_SFloat;
                    ssrDesc.name = "_HarbourSSRHalf";
                    TextureHandle ssrHalf = renderGraph.CreateTexture(ssrDesc);

                    var ssrParams = new Vector4(
                        m_Volume.ssrIntensity.value,
                        m_Volume.ssrMaxDistance.value,
                        m_Volume.ssrSteps.value,
                        m_Volume.ssrThickness.value);
                    var ssrSurface = new Vector4(
                        m_Volume.ssrGroundWetness.value,
                        m_Volume.ssrWallGrazing.value,
                        m_Volume.ssrEdgeFade.value,
                        m_Volume.ssrBlurRadius.value);
                    var ssrZone = new Vector4(m_Volume.ssrSuppressNearPlanar.value, 0f, 0f, 0f);

                    using (var builder = renderGraph.AddRasterRenderPass<SSRTracePassData>("Harbour SSR Trace", out var passData, s_SSRTraceSampler))
                    {
                        passData.material = m_Material;
                        passData.source = currentColor;
                        passData.sunDir = sunDir;
                        passData.sunColor = sunColor;
                        passData.sunScreen = sunScreen;
                        passData.frameParams = frameParams;
                        passData.ssrParams = ssrParams;
                        passData.ssrSurfaceParams = ssrSurface;
                        passData.ssrZoneParams = ssrZone;

                        builder.UseTexture(currentColor, AccessFlags.Read);
                        builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                        builder.UseTexture(resourceData.cameraNormalsTexture, AccessFlags.Read);
                        builder.SetRenderAttachment(ssrHalf, 0, AccessFlags.Write);

                        builder.SetRenderFunc((SSRTracePassData data, RasterGraphContext ctx) =>
                        {
                            ApplyCommonProperties(s_Block, data.source, data.sunDir, data.sunColor, data.sunScreen, data.frameParams);
                            s_Block.SetVector(kSSRParamsId, data.ssrParams);
                            s_Block.SetVector(kSSRSurfaceParamsId, data.ssrSurfaceParams);
                            s_Block.SetVector(kSSRZoneParamsId, data.ssrZoneParams);
                            ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 1, MeshTopology.Triangles, 3, 1, s_Block);
                        });
                    }

                    var compDesc = colorDesc;
                    compDesc.name = "_HarbourSSRCompositeColor";
                    TextureHandle compOut = renderGraph.CreateTexture(compDesc);

                    using (var builder = renderGraph.AddRasterRenderPass<SSRCompPassData>("Harbour SSR Composite", out var passData, s_SSRCompSampler))
                    {
                        passData.material = m_Material;
                        passData.source = currentColor;
                        passData.ssrTex = ssrHalf;
                        passData.sunDir = sunDir;
                        passData.sunColor = sunColor;
                        passData.sunScreen = sunScreen;
                        passData.frameParams = frameParams;
                        passData.ssrTexelSize = new Vector4(1f / ssrDesc.width, 1f / ssrDesc.height, ssrDesc.width, ssrDesc.height);
                        passData.ssrParams = ssrParams;
                        passData.ssrSurfaceParams = ssrSurface;
                        passData.ssrZoneParams = ssrZone;

                        builder.UseTexture(currentColor, AccessFlags.Read);
                        builder.UseTexture(ssrHalf, AccessFlags.Read);
                        builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                        builder.UseTexture(resourceData.cameraNormalsTexture, AccessFlags.Read);
                        builder.SetRenderAttachment(compOut, 0, AccessFlags.Write);

                        builder.SetRenderFunc((SSRCompPassData data, RasterGraphContext ctx) =>
                        {
                            ApplyCommonProperties(s_Block, data.source, data.sunDir, data.sunColor, data.sunScreen, data.frameParams);
                            s_Block.SetTexture(kSSRTextureId, data.ssrTex);
                            s_Block.SetVector(kSSRTexelSizeId, data.ssrTexelSize);
                            s_Block.SetVector(kSSRParamsId, data.ssrParams);
                            s_Block.SetVector(kSSRSurfaceParamsId, data.ssrSurfaceParams);
                            s_Block.SetVector(kSSRZoneParamsId, data.ssrZoneParams);
                            ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 2, MeshTopology.Triangles, 3, 1, s_Block);
                        });
                    }

                    currentColor = compOut;
                }

                // Swap zero-copy when non-MSAA; copy back into activeColorTexture when MSAA > 1 (e.g. Edit Mode)
                if (currentColor != resourceData.activeColorTexture)
                {
                    if (cameraData.cameraTargetDescriptor.msaaSamples <= 1)
                        resourceData.cameraColor = currentColor;
                    else
                        renderGraph.AddBlitPass(currentColor, resourceData.activeColorTexture, Vector2.one, Vector2.zero, passName: "Harbour Opaque Realism CopyBack");
                }
            }
        }

        sealed class HarbourAtmospherePass : ScriptableRenderPass
        {
            static readonly MaterialPropertyBlock s_Block = new MaterialPropertyBlock();
            static readonly ProfilingSampler s_AtmosSampler = new ProfilingSampler("Harbour Atmospheric Fog & Shafts");

            Material m_Material;
            HarbourRealismVolume m_Volume;

            public HarbourAtmospherePass()
            {
                ConfigureInput(ScriptableRenderPassInput.Depth);
                requiresIntermediateTexture = true;
            }

            public void Setup(Material material, HarbourRealismVolume volume)
            {
                m_Material = material;
                m_Volume = volume;
            }

            class AtmosPassData
            {
                public Material material;
                public TextureHandle source;
                public Vector4 sunDir, sunColor, sunScreen, frameParams;
                public Vector4 atmosParams, atmosHeightParams, atmosFogColor, atmosSunScatterColor, sunShaftParams;
            }

            public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
            {
                if (m_Material == null || m_Volume == null)
                    return;

                var resourceData = frameData.Get<UniversalResourceData>();
                var cameraData = frameData.Get<UniversalCameraData>();
                var lightData = frameData.Get<UniversalLightData>();

                if (resourceData.isActiveTargetBackBuffer || !resourceData.activeColorTexture.IsValid())
                    return;
                if (!resourceData.cameraDepthTexture.IsValid())
                    return;

                PopulateSunData(cameraData, lightData, out var sunDir, out var sunColor, out var sunScreen);

                var colorDesc = renderGraph.GetTextureDesc(resourceData.activeColorTexture);
                colorDesc.msaaSamples = MSAASamples.None;
                colorDesc.depthBufferBits = 0;
                colorDesc.clearBuffer = false;
                colorDesc.name = "_HarbourAtmosColor";

                TextureHandle atmosOut = renderGraph.CreateTexture(colorDesc);
                var frameParams = new Vector4(Time.frameCount & 63, colorDesc.width, colorDesc.height, m_Volume.contactShadowNearExclude.value);

                using (var builder = renderGraph.AddRasterRenderPass<AtmosPassData>("Harbour Atmospheric Fog & Shafts", out var passData, s_AtmosSampler))
                {
                    passData.material = m_Material;
                    passData.source = resourceData.activeColorTexture;
                    passData.sunDir = sunDir;
                    passData.sunColor = sunColor;
                    passData.sunScreen = sunScreen;
                    passData.frameParams = frameParams;
                    passData.atmosParams = new Vector4(
                        m_Volume.atmosIntensity.value,
                        m_Volume.atmosDensity.value,
                        m_Volume.atmosStartDistance.value,
                        m_Volume.atmosBaseHeight.value);
                    passData.atmosHeightParams = new Vector4(
                        m_Volume.atmosHeightFalloff.value,
                        m_Volume.sunScatterIntensity.value,
                        m_Volume.sunScatterPower.value,
                        m_Volume.skyFogInfluence.value);
                    passData.atmosFogColor = m_Volume.atmosFogColor.value;
                    passData.atmosSunScatterColor = m_Volume.sunScatterColor.value;
                    passData.sunShaftParams = new Vector4(
                        m_Volume.sunShaftIntensity.value,
                        m_Volume.sunShaftSamples.value, 0f, 0f);

                    builder.UseTexture(resourceData.activeColorTexture, AccessFlags.Read);
                    builder.UseTexture(resourceData.cameraDepthTexture, AccessFlags.Read);
                    builder.SetRenderAttachment(atmosOut, 0, AccessFlags.Write);

                    builder.SetRenderFunc((AtmosPassData data, RasterGraphContext ctx) =>
                    {
                        ApplyCommonProperties(s_Block, data.source, data.sunDir, data.sunColor, data.sunScreen, data.frameParams);
                        s_Block.SetVector(kAtmosParamsId, data.atmosParams);
                        s_Block.SetVector(kAtmosHeightParamsId, data.atmosHeightParams);
                        s_Block.SetVector(kAtmosFogColorId, data.atmosFogColor);
                        s_Block.SetVector(kAtmosSunScatterColorId, data.atmosSunScatterColor);
                        s_Block.SetVector(kSunShaftParamsId, data.sunShaftParams);
                        ctx.cmd.DrawProcedural(Matrix4x4.identity, data.material, 3, MeshTopology.Triangles, 3, 1, s_Block);
                    });
                }

                if (cameraData.cameraTargetDescriptor.msaaSamples <= 1)
                    resourceData.cameraColor = atmosOut;
                else
                    renderGraph.AddBlitPass(atmosOut, resourceData.activeColorTexture, Vector2.one, Vector2.zero, passName: "Harbour Atmosphere CopyBack");
            }
        }
    }
}
