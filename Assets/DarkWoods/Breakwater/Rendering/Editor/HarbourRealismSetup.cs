using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    public static class HarbourRealismSetup
    {
        const string RootFolder = "Assets/DarkWoods/Breakwater/Rendering";
        const string SourceRpPath = "Assets/Settings/PC_RPAsset.asset";
        const string SourceRendererPath = "Assets/Settings/PC_Renderer.asset";
        const string HarbourRendererPath = RootFolder + "/Harbour_Renderer.asset";
        const string HarbourRpPath = RootFolder + "/Harbour_RPAsset.asset";
        const string HarbourVolumePath = RootFolder + "/Harbour_RealismVolume.asset";
        const string ShaderPath = RootFolder + "/HarbourRealism.shader";
        const string HarbourScenePath = "Assets/DarkWoods/Game/Scenes/灰潮港.unity";
        const string VolumeGoName = "灰潮港 · 写实光影后期";

        [MenuItem("工具/灰潮港/重建并应用灰潮港写实管线与后期")]
        public static void SetupAll()
        {
            Directory.CreateDirectory(RootFolder);

            var renderer = BuildHarbourRenderer();
            var rpAsset = BuildHarbourPipelineAsset(renderer);
            RegisterHarbourRendererOnPcPipeline(renderer);
            var volumeProfile = BuildHarbourVolumeProfile();
            WireActiveHarbourScene(rpAsset, volumeProfile);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[灰潮港写实增强] 已完成 Harbour_Renderer、Harbour_RPAsset、Harbour_RealismVolume 与灰潮港场景接入。");
        }

        static UniversalRendererData BuildHarbourRenderer()
        {
            if (AssetDatabase.LoadAssetAtPath<UniversalRendererData>(HarbourRendererPath) == null)
            {
                AssetDatabase.CopyAsset(SourceRendererPath, HarbourRendererPath);
                AssetDatabase.ImportAsset(HarbourRendererPath, ImportAssetOptions.ForceUpdate);
            }

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(HarbourRendererPath);
            if (renderer == null)
                throw new IOException("无法创建或加载 " + HarbourRendererPath);

            // 1. Upgrade SSAO on Harbour_Renderer only (Full-res, High samples, Bilateral blur, richer contact grounding)
            foreach (var feature in renderer.rendererFeatures)
            {
                if (feature == null) continue;
                var typeName = feature.GetType().Name;
                if (typeName == "ScreenSpaceAmbientOcclusion")
                {
                    feature.SetActive(true);
                    var so = new SerializedObject(feature);
                    var settings = so.FindProperty("m_Settings");
                    if (settings != null)
                    {
                        SetPropBool(settings, "Downsample", false);
                        SetPropBool(settings, "AfterOpaque", false);
                        SetPropInt(settings, "Source", 1); // DepthNormals
                        SetPropInt(settings, "NormalSamples", 2); // High
                        SetPropInt(settings, "Samples", 0); // High (12 samples)
                        SetPropInt(settings, "BlurQuality", 0); // High (Bilateral)
                        SetPropInt(settings, "AOMethod", 0); // BlueNoise
                        SetPropFloat(settings, "Intensity", 0.64f);
                        SetPropFloat(settings, "DirectLightingStrength", 0.28f);
                        SetPropFloat(settings, "Radius", 0.68f);
                        SetPropFloat(settings, "Falloff", 120f);
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(feature);
                }
                else if (feature.name == "DarkWoodsToonOutline")
                {
                    feature.SetActive(false);
                    EditorUtility.SetDirty(feature);
                }
            }

            // 2. Ensure HarbourRealismRendererFeature exists as sub-asset on Harbour_Renderer
            HarbourRealismRendererFeature realismFeature = null;
            foreach (var feature in renderer.rendererFeatures)
            {
                if (feature is HarbourRealismRendererFeature existing)
                {
                    realismFeature = existing;
                    break;
                }
            }

            var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
            if (realismFeature == null)
            {
                realismFeature = ScriptableObject.CreateInstance<HarbourRealismRendererFeature>();
                realismFeature.name = "HarbourRealismRendererFeature";
                realismFeature.realismShader = shader;
                realismFeature.SetActive(true);
                AssetDatabase.AddObjectToAsset(realismFeature, renderer);
                AssetDatabase.SaveAssets();
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(realismFeature, out _, out long localId);

                var rso = new SerializedObject(renderer);
                var listProp = rso.FindProperty("m_RendererFeatures");
                var mapProp = rso.FindProperty("m_RendererFeatureMap");
                int newIdx = listProp.arraySize;
                listProp.InsertArrayElementAtIndex(newIdx);
                listProp.GetArrayElementAtIndex(newIdx).objectReferenceValue = realismFeature;
                if (mapProp != null)
                {
                    mapProp.arraySize = listProp.arraySize;
                    mapProp.GetArrayElementAtIndex(newIdx).longValue = localId;
                }
                rso.ApplyModifiedPropertiesWithoutUndo();
            }
            else
            {
                realismFeature.realismShader = shader;
                realismFeature.SetActive(true);
                EditorUtility.SetDirty(realismFeature);
            }

            renderer.SetDirty();
            EditorUtility.SetDirty(renderer);
            return renderer;
        }

        static UniversalRenderPipelineAsset BuildHarbourPipelineAsset(UniversalRendererData harbourRenderer)
        {
            if (AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HarbourRpPath) == null)
            {
                AssetDatabase.CopyAsset(SourceRpPath, HarbourRpPath);
                AssetDatabase.ImportAsset(HarbourRpPath, ImportAssetOptions.ForceUpdate);
            }

            var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(HarbourRpPath);
            if (rp == null)
                throw new IOException("无法创建或加载 " + HarbourRpPath);

            var so = new SerializedObject(rp);
            var list = so.FindProperty("m_RendererDataList");
            if (list != null)
            {
                // Populate indices 0 and 1 with Harbour_Renderer so both player camera (0)
                // and Harbour's Edit-mode preview camera (index 1 on PC_RPAsset) resolve with zero warnings.
                list.arraySize = 2;
                list.GetArrayElementAtIndex(0).objectReferenceValue = harbourRenderer;
                list.GetArrayElementAtIndex(1).objectReferenceValue = harbourRenderer;
            }
            SetPropInt(so, "m_DefaultRendererIndex", 0);
            SetPropBool(so, "m_SupportsHDR", true);
            SetPropInt(so, "m_HDRColorBufferPrecision", 1); // 64-bit R16G16B16A16f
            SetPropInt(so, "m_ColorGradingMode", 1);        // HighDynamicRange
            SetPropInt(so, "m_ColorGradingLutSize", 64);    // 64 LUT
            SetPropInt(so, "m_MSAA", 1);                    // Disabled (required for STP / TAA)
            SetPropFloat(so, "m_RenderScale", 1.0f);        // Native resolution STP
            SetPropInt(so, "m_UpscalingFilter", 4);         // UpscalingFilterSelection.STP
            SetPropInt(so, "m_MainLightShadowmapResolution", 4096);
            SetPropInt(so, "m_SoftShadowQuality", 3);       // High
            SetPropFloat(so, "m_ShadowDistance", 160f);
            var c4 = so.FindProperty("m_Cascade4Split");
            if (c4 != null) c4.vector3Value = new Vector3(0.07f, 0.22f, 0.52f);
            SetPropFloat(so, "m_CascadeBorder", 0.18f);
            SetPropBool(so, "m_RequireDepthTexture", true);
            SetPropBool(so, "m_RequireOpaqueTexture", true);

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rp);
            return rp;
        }

        static void RegisterHarbourRendererOnPcPipeline(UniversalRendererData harbourRenderer)
        {
            var pcRp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SourceRpPath);
            if (pcRp == null) return;

            var so = new SerializedObject(pcRp);
            var list = so.FindProperty("m_RendererDataList");
            if (list == null) return;

            // Keep index 0 strictly as PC_Renderer so NO other scene is affected.
            // Add Harbour_Renderer as index 1 ONLY for Harbour's Edit-mode preview camera.
            bool alreadyPresent = false;
            for (int i = 0; i < list.arraySize; i++)
            {
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == harbourRenderer)
                {
                    alreadyPresent = true;
                    break;
                }
            }
            if (!alreadyPresent)
            {
                int idx = list.arraySize;
                list.InsertArrayElementAtIndex(idx);
                list.GetArrayElementAtIndex(idx).objectReferenceValue = harbourRenderer;
                so.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(pcRp);
            }
        }

        static VolumeProfile BuildHarbourVolumeProfile()
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(HarbourVolumePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, HarbourVolumePath);
            }

            T GetOrAdd<T>() where T : VolumeComponent
            {
                if (!profile.TryGet<T>(out var comp))
                {
                    comp = profile.Add<T>(true);
                    AssetDatabase.AddObjectToAsset(comp, profile);
                }
                comp.active = true;
                return comp;
            }

            // 1. Filmic ACES Tonemapping
            var tone = GetOrAdd<Tonemapping>();
            tone.mode.Override(TonemappingMode.ACES);

            // 2. High-Quality Soft Bloom (tames overblown yellow lights while glowing nicely on wet reflections)
            var bloom = GetOrAdd<Bloom>();
            bloom.threshold.Override(1.02f);
            bloom.intensity.Override(0.22f);
            bloom.scatter.Override(0.68f);
            bloom.highQualityFiltering.Override(true);
            bloom.tint.Override(new Color(1.0f, 0.965f, 0.92f, 1f));

            // 3. Cinematic Contrast & Exposure (cool overcast coastal look with readable shadow grit & warm highlights)
            var colorAdj = GetOrAdd<ColorAdjustments>();
            colorAdj.postExposure.Override(0.24f);
            colorAdj.contrast.Override(7.0f);
            colorAdj.saturation.Override(-6.0f);
            colorAdj.colorFilter.Override(Color.white);

            // 4. Cool coastal white balance
            var wb = GetOrAdd<WhiteBalance>();
            wb.temperature.Override(-3.5f);
            wb.tint.Override(0.8f);

            // 5. Cold sea-mist shadows (lifted for detail) vs warm sun/lamp highlights
            var smh = GetOrAdd<ShadowsMidtonesHighlights>();
            smh.shadows.Override(new Vector4(0.955f, 0.995f, 1.045f, 0.045f));
            smh.midtones.Override(new Vector4(1.00f, 1.00f, 1.012f, 0.025f));
            smh.highlights.Override(new Vector4(1.065f, 1.015f, 0.94f, 0.01f));

            // 5b. Filmic shadow floor & midtone clarity
            var lgg = GetOrAdd<LiftGammaGain>();
            lgg.lift.Override(new Vector4(0.99f, 1.00f, 1.02f, 0.012f));
            lgg.gamma.Override(new Vector4(1.00f, 1.00f, 1.00f, 0.03f));
            lgg.gain.Override(new Vector4(1.00f, 1.00f, 1.00f, 0.0f));

            // 6. Subtle natural vignette
            var vig = GetOrAdd<Vignette>();
            vig.intensity.Override(0.14f);
            vig.smoothness.Override(0.42f);
            vig.rounded.Override(false);

            // 7. Micro photographic film grain (eliminates residual 8-bit fog banding)
            var grain = GetOrAdd<FilmGrain>();
            grain.type.Override(FilmGrainLookup.Thin1);
            grain.intensity.Override(0.05f);
            grain.response.Override(0.75f);

            // 8. Custom Harbour Realism (Contact Shadows + SSR + Atmospheric Height Fog & Sun Scattering)
            var realism = GetOrAdd<HarbourRealismVolume>();
            realism.enableRealism.Override(true);
            realism.contactShadowIntensity.Override(0.52f);
            realism.contactShadowLength.Override(0.45f);
            realism.contactShadowSteps.Override(14);
            realism.contactShadowThickness.Override(0.09f);
            realism.contactShadowMaxDistance.Override(52f);
            realism.contactShadowNearExclude.Override(0.75f);
            realism.contactShadowTint.Override(new Color(0.76f, 0.84f, 0.94f, 1f));

            realism.ssrIntensity.Override(0.58f);
            realism.ssrMaxDistance.Override(52f);
            realism.ssrSteps.Override(44);
            realism.ssrThickness.Override(0.52f);
            realism.ssrGroundWetness.Override(0.76f);
            realism.ssrWallGrazing.Override(0.24f);
            realism.ssrEdgeFade.Override(0.15f);
            realism.ssrBlurRadius.Override(2.1f);
            realism.ssrSuppressNearPlanar.Override(0.78f);

            realism.atmosIntensity.Override(0.46f);
            realism.atmosFogColor.Override(new Color(0.56f, 0.65f, 0.74f, 1f));
            realism.atmosDensity.Override(0.0017f);
            realism.atmosStartDistance.Override(18f);
            realism.atmosBaseHeight.Override(-3.5f);
            realism.atmosHeightFalloff.Override(0.036f);
            realism.sunScatterColor.Override(new Color(1.0f, 0.84f, 0.63f, 1f));
            realism.sunScatterIntensity.Override(0.58f);
            realism.sunScatterPower.Override(4.5f);
            realism.sunShaftIntensity.Override(0.30f);
            realism.sunShaftSamples.Override(18);
            realism.skyFogInfluence.Override(0.28f);

            EditorUtility.SetDirty(profile);
            return profile;
        }

        static void WireActiveHarbourScene(UniversalRenderPipelineAsset harbourRp, VolumeProfile volumeProfile)
        {
            var scene = SceneManager.GetActiveScene();
            if (scene.path != HarbourScenePath)
            {
                Debug.LogWarning("[灰潮港写实增强] 当前激活场景不是灰潮港，跳过场景绑定。");
                return;
            }

            // Create or reuse dedicated Global Volume in 灰潮港.unity
            GameObject volGo = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == VolumeGoName)
                {
                    volGo = root;
                    break;
                }
            }
            if (volGo == null)
            {
                volGo = new GameObject(VolumeGoName);
                SceneManager.MoveGameObjectToScene(volGo, scene);
            }

            var vol = volGo.GetComponent<Volume>();
            if (vol == null) vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 20f;
            vol.weight = 1f;
            vol.sharedProfile = volumeProfile;
            EditorUtility.SetDirty(vol);

            // Wire HarbourView
            var views = Object.FindObjectsByType<HarbourView>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var hv in views)
            {
                if (hv.gameObject.scene != scene) continue;
                hv.启用写实增强 = true;
                hv.写实管线资产 = harbourRp;
                hv.写实后期体积 = vol;
                EditorUtility.SetDirty(hv);

                // Point Edit-mode preview camera to PC_RPAsset's Renderer index 1 (Harbour_Renderer)
                if (hv.预览相机 != null)
                {
                    hv.预览相机.allowHDR = true;
                    var uacd = hv.预览相机.GetUniversalAdditionalCameraData();
                    if (uacd != null)
                    {
                        uacd.renderPostProcessing = true;
                        uacd.dithering = true;
                        uacd.SetRenderer(1);
                        EditorUtility.SetDirty(uacd);
                    }
                    EditorUtility.SetDirty(hv.预览相机);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        static void SetPropBool(SerializedObject so, string name, bool v) { var p = so.FindProperty(name); if (p != null) p.boolValue = v; }
        static void SetPropBool(SerializedProperty root, string name, bool v) { var p = root.FindPropertyRelative(name); if (p != null) p.boolValue = v; }
        static void SetPropInt(SerializedObject so, string name, int v) { var p = so.FindProperty(name); if (p != null) p.intValue = v; }
        static void SetPropInt(SerializedProperty root, string name, int v) { var p = root.FindPropertyRelative(name); if (p != null) p.intValue = v; }
        static void SetPropFloat(SerializedObject so, string name, float v) { var p = so.FindProperty(name); if (p != null) p.floatValue = v; }
        static void SetPropFloat(SerializedProperty root, string name, float v) { var p = root.FindPropertyRelative(name); if (p != null) p.floatValue = v; }
    }
}
