using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    // 随种子库的美术根节点启停。不改共用 Renderer，不在相机上挂额外组件。
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class SvalbardLens : MonoBehaviour
    {
        [SerializeField] Material thaw;
        [SerializeField] Light[] windows;
        [SerializeField] MeshRenderer[] drift;

        [System.Serializable]
        struct Receiver
        {
            public Material original, receiver;
        }

        // 仅对本关原有的三张第一人称材质启用顶灯遮光和间接光。用户更换的材质不参与。
        [SerializeField] Receiver[] nearField;
        readonly List<(Renderer part, Receiver pair)> firstPerson = new();
        readonly List<Renderer> parts = new();
        Transform mount, lastItem;
        int items;

        void ReceiveLighting(Camera camera)
        {
            if (nearField == null || nearField.Length == 0) return;
            if (!mount || mount.parent != camera.transform)
                mount = camera.transform.Find("第一人称装备");
            if (!mount) return;
            int count = mount.childCount;
            var last = count > 0 ? mount.GetChild(count - 1) : null;
            if (count == items && last == lastItem) return;
            items = count;
            lastItem = last;
            for (int j = firstPerson.Count - 1; j >= 0; --j)
                if (!firstPerson[j].part) firstPerson.RemoveAt(j);
            mount.GetComponentsInChildren(true, parts);
            foreach (var r in parts)
            {
                if (!r || r.HasPropertyBlock()) continue;
                var original = r.sharedMaterial;
                foreach (var pair in nearField)
                {
                    if (!original || original != pair.original || !pair.receiver ||
                        !pair.receiver.shader.isSupported) continue;
                    r.sharedMaterial = pair.receiver;
                    firstPerson.Add((r, pair));
                    break;
                }
            }
            parts.Clear();
        }

        void ResetLighting()
        {
            foreach (var entry in firstPerson)
                if (entry.part && entry.part.sharedMaterial == entry.pair.receiver)
                    entry.part.sharedMaterial = entry.pair.original;
            firstPerson.Clear();
            mount = lastItem = null;
            items = 0;
        }
        UniversalAdditionalCameraData lens;
        AntialiasingQuality previousQuality;
        VaultPass air;
        bool started;

        void Start()
        {
            if (!Application.IsPlaying(gameObject)) return;
            started = true;
            Apply();
        }

        void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += Render;
            if (started && Application.IsPlaying(gameObject)) Apply();
        }

        bool InVault(Hunter hunter)
        {
            return hunter && hunter.Prologue && hunter.gameObject.scene == gameObject.scene && hunter.eye;
        }

        void Apply()
        {
            var hunter = Hunter.Current;
            if (Application.isMobilePlatform || !InVault(hunter) || hunter.eye.stereoEnabled) return;
            if (!hunter.eye.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                !data.renderPostProcessing || data.antialiasing != AntialiasingMode.None) return;
            lens = data;
            previousQuality = data.antialiasingQuality;
            data.antialiasingQuality = AntialiasingQuality.High;
            data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        void Render(ScriptableRenderContext _, Camera camera)
        {
            if (!thaw || !camera || camera.stereoEnabled || camera.orthographic || Application.isMobilePlatform ||
                SystemInfo.graphicsShaderLevel < 45 || !thaw.shader.isSupported ||
                !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset pipeline)) return;

            ScriptableRenderer renderer;
#if UNITY_EDITOR
            if (camera.cameraType == CameraType.SceneView && !Application.isPlaying &&
                gameObject.scene == SceneManager.GetActiveScene())
                renderer = pipeline.scriptableRenderer;
            else
#endif
            {
                if (!Application.IsPlaying(gameObject) || camera.cameraType != CameraType.Game) return;
                var hunter = Hunter.Current;
                if (!InVault(hunter) || hunter.eye != camera ||
                    !camera.TryGetComponent<UniversalAdditionalCameraData>(out var data) ||
                    data.renderType != CameraRenderType.Base) return;
                renderer = data.scriptableRenderer;
                ReceiveLighting(camera);
            }
            if (renderer == null) return;
            air ??= new VaultPass();
            air.Prepare(camera, thaw, windows, drift);
            renderer.EnqueuePass(air);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Render;
            if (air != null && drift != null)
                foreach (var motes in drift)
                    if (motes) motes.SetPropertyBlock(null);
            ResetLighting();
            air = null;
            if (lens && lens.antialiasing == AntialiasingMode.SubpixelMorphologicalAntiAliasing &&
                lens.antialiasingQuality == AntialiasingQuality.High)
            {
                lens.antialiasing = AntialiasingMode.None;
                lens.antialiasingQuality = previousQuality;
            }
            lens = null;
        }

        sealed class VaultPass : ScriptableRenderPass
        {
            // 一张图集含八张到第一层遮挡的透光图。保持下标与离线投影一致。
            const int Count = 8;
            static readonly int BeamCount = Shader.PropertyToID("_BeamCount");
            static readonly int Beams = Shader.PropertyToID("_Beams");
            readonly Plane[] planes = new Plane[6];
            readonly Vector4[] beams = new Vector4[Count * 5];
            readonly MaterialPropertyBlock settings = new();
            Material effect;

            public VaultPass()
            {
                renderPassEvent = RenderPassEvent.BeforeRenderingTransparents;
                ConfigureInput(ScriptableRenderPassInput.Depth | ScriptableRenderPassInput.Color);
            }

            public void Prepare(Camera camera, Material material, Light[] sources, MeshRenderer[] particles)
            {
                effect = material;
                int count = 0;
                GeometryUtility.CalculateFrustumPlanes(camera, planes);
                for (int i = 0; sources != null && i < Mathf.Min(Count, sources.Length); i++)
                {
                    var light = sources[i];
                    if (!light || !light.isActiveAndEnabled || !light.cookie || light.intensity <= 0) continue;
                    var t = light.transform;
                    var origin = t.position;
                    float range = light.range;
                    if ((camera.transform.position - origin).sqrMagnitude > (range + 72) * (range + 72)) continue;
                    float slope = Mathf.Tan(light.spotAngle * (Mathf.Deg2Rad * .5f));
                    var axis = t.forward;
                    var bounds = new Bounds(origin + axis * range, Vector3.one * (2 * range * slope));
                    bounds.Encapsulate(origin);
                    if (!GeometryUtility.TestPlanesAABB(planes, bounds)) continue;

                    int k = count++ * 5;
                    var x = t.right / slope;
                    var y = t.up / slope;
                    var c = light.color.linear;
                    beams[k] = new Vector4(origin.x, origin.y, origin.z, range);
                    beams[k+1] = new Vector4(x.x, x.y, x.z, (i % 4 + .5f) * .25f);
                    beams[k+2] = new Vector4(y.x, y.y, y.z, (i / 4 + .5f) * .5f);
                    beams[k+3] = new Vector4(axis.x, axis.y, axis.z, Mathf.Max(.4f, range * .047f));
                    beams[k+4] = new Vector4(c.r, c.g, c.b, light.intensity);
                }
                settings.SetFloat(BeamCount, count);
                settings.SetVectorArray(Beams, beams);
                // 九组粒子只读本区域的聚光锥。尘埃越过开孔时明灭，墙后沿用暗部亮度。
                if (particles == null) return;
                foreach (var motes in particles)
                    if (motes && motes.enabled && GeometryUtility.TestPlanesAABB(planes, motes.bounds))
                        motes.SetPropertyBlock(settings);
            }

            sealed class PassData
            {
                public Material material;
                public MaterialPropertyBlock settings;
            }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer context)
            {
                var frame = context.Get<UniversalResourceData>();
                if (frame.isActiveTargetBackBuffer || !frame.activeColorTexture.IsValid() ||
                    !frame.cameraDepthTexture.IsValid() || !frame.cameraOpaqueTexture.IsValid()) return;
                using var builder = graph.AddRasterRenderPass<PassData>("Svalbard / Meltwater and shafts", out var data);
                data.material = effect;
                data.settings = settings;
                builder.UseTexture(frame.cameraOpaqueTexture, AccessFlags.Read);
                builder.UseTexture(frame.cameraDepthTexture, AccessFlags.Read);
                builder.SetRenderAttachment(frame.activeColorTexture, 0, AccessFlags.Write);
                builder.SetRenderFunc(static (PassData pass, RasterGraphContext cmd) =>
                    cmd.cmd.DrawProcedural(Matrix4x4.identity, pass.material, 0, MeshTopology.Triangles, 3, 1, pass.settings));
            }
        }
    }
}
