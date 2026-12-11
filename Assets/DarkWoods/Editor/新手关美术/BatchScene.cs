using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    public static partial class BatchScene
    {
        public const string Target = "Assets/DarkWoods/Game/Scenes/新手教程关_巨构版.unity";
        const string Art = "Assets/DarkWoods/Art_新手关";
        const string Materials = Art + "/Materials";
        const string VolumeFolder = Art + "/Volume";
        const string LightingFolder = Art + "/Lighting";
        const string RootName = "美术_光照与后期";
        const string Original = "Assets/DarkWoods/Game/Materials_巨构/M_粗混凝土.mat";

        static Scene RequireScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请在编辑模式执行第 1 批美术菜单。");
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Target || SceneManager.sceneCount != 1)
                throw new InvalidOperationException("请单独打开新手教程关_巨构版，保留当前修改后再执行。");
            return scene;
        }

        static T Asset<T>(string path) where T : UnityEngine.Object
        {
            var value = AssetDatabase.LoadAssetAtPath<T>(path);
            return value ? value : throw new InvalidOperationException("缺少所需资产：" + path);
        }

        static void Folder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var split = path.LastIndexOf('/');
            Folder(path.Substring(0, split));
            AssetDatabase.CreateFolder(path.Substring(0, split), path.Substring(split + 1));
        }

        static T CreateIfMissing<T>(string path, Func<T> create) where T : UnityEngine.Object
        {
            var existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing) return existing as T ?? throw new InvalidOperationException("同名资产类型不符：" + path);
            var item = create();
            AssetDatabase.CreateAsset(item, path);
            return item;
        }

        static void SaveAsset(UnityEngine.Object obj)
        {
            EditorUtility.SetDirty(obj);
            AssetDatabase.SaveAssetIfDirty(obj);
        }

        static GameObject Child(Transform parent, string name)
        {
            var node = parent.Find(name);
            if (node) return node.gameObject;
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child;
        }

        static T Component<T>(GameObject target) where T : Component =>
            target.TryGetComponent<T>(out var existing) ? existing : target.AddComponent<T>();

        static T[] Gather<T>(Scene scene) where T : Component =>
            scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<T>(true)).ToArray();

        static void SaveTarget(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene))
                throw new InvalidOperationException("保存巨构版场景失败。");
        }

        [MenuItem("工具/新手关美术/02 配置巨构版美术")]
        public static void Configure()
        {
            var scene = RequireScene();
            if (Baking || Lightmapping.isRunning)
                throw new InvalidOperationException("请等待当前烘焙完成。");
            var original = Asset<Material>(Original);
            var sun = Gather<Light>(scene).Single(l => l.type == LightType.Directional);
            var roots = scene.GetRootGameObjects().Where(go => go.name == RootName).ToArray();
            if (roots.Length > 1) throw new InvalidOperationException("场景有多个同名美术根物体。");

            Folder(Materials);
            Folder(VolumeFolder);
            Folder(LightingFolder);
            global::ConcreteTextureImport.Prepare();
            var material = CreateIfMissing(Materials + "/M_巨构混凝土.mat", () =>
                new Material(Shader.Find("DarkWoods/MegaConcreteLit") ?? throw new InvalidOperationException("新着色器尚未导入。")));
            var shader = Shader.Find("DarkWoods/MegaConcreteLit");
            if (!shader || ShaderUtil.ShaderHasError(shader)) throw new InvalidOperationException("新混凝土着色器未通过编译。");
            material.shader = shader;
            global::ConcreteTextureImport.Bind(material);
            var renderers = Gather<MeshRenderer>(scene);
            var concrete = renderers.Where(r => r.sharedMaterials.Any(m => m == original || m == material)).ToArray();
            if (concrete.Length != 315)
                throw new InvalidOperationException($"预期 315 个混凝土渲染器，当前找到 {concrete.Length} 个，请核对场景版本。");
            ConcreteExposure.Build(material, concrete, -sun.transform.forward);
            SaveAsset(material);

            var root = roots.SingleOrDefault();
            if (!root) root = new GameObject(RootName);
            foreach (var renderer in concrete)
            {
                var slots = renderer.sharedMaterials;
                if (slots.Contains(original))
                {
                    for (int i = 0; i < slots.Length; ++i)
                        if (slots[i] == original) slots[i] = material;
                    renderer.sharedMaterials = slots;
                }
                // 白盒台阶、斜坡和巨构网格承担 GI；停用的障碍物、可动机关及其子物体不参与烘焙。
                if (!renderer.gameObject.activeInHierarchy || renderer.GetComponentInParent<Rigidbody>() ||
                    renderer.GetComponentsInParent<MonoBehaviour>(true).Any(IsGameMechanism)) continue;
                var go = renderer.gameObject;
                var flags = GameObjectUtility.GetStaticEditorFlags(go);
                GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
                renderer.receiveGI = ReceiveGI.LightProbes;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            }
            if (renderers.Any(r => r.sharedMaterials.Contains(original)) ||
                renderers.Count(r => r.sharedMaterials.Contains(material)) != 315)
                throw new InvalidOperationException("混凝土替换数量校验失败。");

            sun.lightmapBakeType = LightmapBakeType.Mixed;
            sun.shadows = LightShadows.Soft;
            sun.intensity = 1.05f;
            RenderSettings.sun = sun;
            SetLamps(Child(root.transform, "实灯").transform);
            SetEnvironment();
            SetPost(root.transform);
            SetPipeline();
            SetProbeVolumes(scene, root.transform, concrete);
            SetReflections(root.transform);
            SaveTarget(scene);
            // URP 在保存回调期间创建一个隐藏的数据载体。将它也归在本批的根物体下。
            bool reparented = false;
            foreach (var data in Gather<ProbeVolumePerSceneData>(scene))
            {
                if (data.transform.parent) continue;
                data.transform.SetParent(root.transform, false);
                reparented = true;
            }
            if (reparented) SaveTarget(scene);
            SaveAsset(Asset<ProbeVolumeBakingSet>(BakingSetPath));
            Debug.Log("[新手关美术] 已配置 315 个混凝土渲染器、12 盏点光源、6 个反射探针、APV 和关卡后期。");
        }

        static bool IsGameMechanism(MonoBehaviour script)
        {
            if (!script) return true;
            var type = script.GetType();
            return type.Namespace == "DarkWoods" && type.Name != "Arena" && type.Name != "SlideSurface";
        }

        static void SetLamps(Transform root)
        {
            var lights = new (string name, Vector3 position, Color hue, float range)[] {
                ("记忆殿_光缝灯1", new Vector3(106.6f,22,121.55f), new Color(.8514f,.9207f,.99f), 22),
                ("记忆殿_光缝灯2", new Vector3(106.6f,34,121.55f), new Color(.8514f,.9207f,.99f), 24),
                ("记忆殿_光缝灯3", new Vector3(106.6f,48,121.55f), new Color(.8514f,.9207f,.99f), 24),
                ("记忆殿_地缝灯1", new Vector3(95.5f,18.5f,111.2f), new Color(.81f,.846f,.9f), 12),
                ("记忆殿_地缝灯2", new Vector3(102.5f,18.5f,111.2f), new Color(.81f,.846f,.9f), 12),
                ("方塔_光束灯1", new Vector3(201,-34,106.5f), new Color(.63f,.5985f,.5355f), 34),
                ("方塔_光束灯2", new Vector3(201,-6,106.5f), new Color(.81f,.7695f,.6885f), 36),
                ("方塔_光束灯3", new Vector3(201,20,106.5f), new Color(.99f,.9405f,.8415f), 36),
                ("方塔_光束灯4", new Vector3(201,42,106.5f), new Color(1.17f,1.1115f,.9945f), 34),
                ("筒仓_顶光", new Vector3(.5f,22,4), new Color(1.458f,1.5066f,1.5714f), 30),
                ("竞技场_深渊光1", new Vector3(108,-38,105.5f), new Color(.648f,.756f,.9f), 55),
                ("竞技场_深渊光2", new Vector3(124,-38,105.5f), new Color(.648f,.756f,.9f), 55)
            };
            foreach (var item in lights)
            {
                var light = Component<Light>(Child(root, item.name));
                light.transform.position = item.position;
                light.type = LightType.Point;
                light.lightmapBakeType = LightmapBakeType.Mixed;
                light.shadows = LightShadows.None;
                light.range = item.range;
                // 源 shader 的 RGB 是线性辐照度。把峰值挪入强度，将色度转成 Inspector 的 sRGB；
                // 以 0.3×半径处的原衰减为标定点，换算为 URP 的平方反比点光强度。
                float peak = item.hue.maxColorComponent;
                var c = item.hue / peak;
                c.a = 1f;
                light.color = c.gamma;
                bool slit = item.name.StartsWith("记忆殿_光缝灯", StringComparison.Ordinal);
                float directScale = slit ? .33f : 1f;
                light.intensity = .039f * item.range * item.range * peak * directScale;
                // 实拍中光缝灯距离东墙仅约 1.8m。降低直接光斑，用间接光保持殿内可读。
                light.bounceIntensity = slit ? 3.8f : item.name == "筒仓_顶光" ? 2.4f :
                    item.name.StartsWith("竞技场_", StringComparison.Ordinal) ? 2.8f : 1f;
            }
        }

        static void SetEnvironment()
        {
            var hdri = global::ConcreteTextureImport.EnvironmentCube;
            if (!hdri) throw new InvalidOperationException("缺少 overcast_soil 环境 Cubemap。");
            var sky = CreateIfMissing(Materials + "/M_阴天环境光.mat", () => new Material(Shader.Find("Skybox/Cubemap")));
            sky.SetTexture("_Tex", hdri);
            sky.SetFloat("_Exposure", .9f);
            SaveAsset(sky);
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Skybox;
            RenderSettings.ambientIntensity = .86f;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = hdri;
            RenderSettings.reflectionIntensity = .72f;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(.74f,.76f,.77f);
            RenderSettings.fogDensity = .0066f;
            DynamicGI.UpdateEnvironment();
        }

        static T Override<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out var value)) return value;
            value = profile.Add<T>();
            AssetDatabase.AddObjectToAsset(value, profile);
            return value;
        }

        static void SetPost(Transform root)
        {
            var profile = CreateIfMissing(VolumeFolder + "/巨构版_光照与后期.asset", ScriptableObject.CreateInstance<VolumeProfile>);
            var volume = Component<Volume>(Child(root, "关卡全局后期"));
            volume.sharedProfile = profile;
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.weight = 1f;
            var bloom = Override<Bloom>(profile);
            bloom.threshold.Override(1.1f);
            bloom.intensity.Override(.2f);
            bloom.scatter.Override(.54f);
            Override<Tonemapping>(profile).mode.Override(TonemappingMode.ACES);
            var color = Override<ColorAdjustments>(profile);
            color.saturation.Override(-10f);
            color.contrast.Override(5f);
            color.postExposure.Override(.22f);
            Override<WhiteBalance>(profile).temperature.Override(-6f);
            var split = Override<ShadowsMidtonesHighlights>(profile);
            split.shadows.Override(new Vector4(.96f,1.0f,1.06f,.035f));
            split.midtones.Override(new Vector4(1f,1f,1f,.02f));
            var liftGamma = Override<LiftGammaGain>(profile);
            liftGamma.gamma.Override(new Vector4(1f,1f,1f,.24f));
            liftGamma.lift.Override(new Vector4(1f,1f,1f,.002f));
            split.highlights.Override(new Vector4(1.045f,1.01f,.965f,0));
            Override<Vignette>(profile).intensity.Override(.15f);
            Override<ProbeVolumesOptions>(profile).leakReductionMode.Override(APVLeakReductionMode.Quality);
            foreach (var component in profile.components) EditorUtility.SetDirty(component);
            SaveAsset(profile);
        }

        // Unity 使用此表在重载后按 localFileID 还原子资产。原 PC 配置中表比功能列表短一项。
        public static void RepairRendererFeatureMap()
        {
            var data = Asset<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var renderer = new SerializedObject(data);
            var list = renderer.FindProperty("m_RendererFeatures");
            var map = renderer.FindProperty("m_RendererFeatureMap");
            long[] ids = new long[list.arraySize];
            for (int i = 0; i < ids.Length; i++)
            {
                var feature = list.GetArrayElementAtIndex(i).objectReferenceValue;
                if (!feature || !AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out ids[i]) ||
                    AssetDatabase.GetAssetPath(feature) != AssetDatabase.GetAssetPath(data))
                    throw new InvalidOperationException($"PC_Renderer 的第 {i + 1} 个功能缺少有效子资产。");
            }
            map.arraySize = list.arraySize;
            for (int i = 0; i < ids.Length; i++) map.GetArrayElementAtIndex(i).longValue = ids[i];
            if (renderer.ApplyModifiedPropertiesWithoutUndo()) SaveAsset(data);
        }

        static void SetPipeline()
        {
            var pipeline = Asset<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
            pipeline.shadowDistance = 150;
            pipeline.shadowCascadeCount = 4;
            pipeline.cascade4Split = new Vector3(.09f,.26f,.56f);
            pipeline.mainLightShadowmapResolution = 4096;
            SaveAsset(pipeline);
            var data = Asset<UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
            var feature = data.rendererFeatures.OfType<ScreenSpaceAmbientOcclusion>().SingleOrDefault();
            if (!feature)
            {
                feature = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                feature.name = "Screen Space Ambient Occlusion";
                AssetDatabase.AddObjectToAsset(feature, data);
                var renderer = new SerializedObject(data);
                var list = renderer.FindProperty("m_RendererFeatures");
                var index = list.arraySize;
                list.arraySize++;
                list.GetArrayElementAtIndex(index).objectReferenceValue = feature;
                renderer.ApplyModifiedPropertiesWithoutUndo();
            }
            RepairRendererFeatureMap();
            var ssao = new SerializedObject(feature);
            var settings = ssao.FindProperty("m_Settings");
            settings.FindPropertyRelative("Intensity").floatValue = .5f;
            settings.FindPropertyRelative("Radius").floatValue = .6f;
            settings.FindPropertyRelative("Downsample").boolValue = true;
            ssao.ApplyModifiedPropertiesWithoutUndo();
            feature.SetActive(true);
            data.SetDirty();
            EditorUtility.SetDirty(feature);
            SaveAsset(data);
        }
    }
}
