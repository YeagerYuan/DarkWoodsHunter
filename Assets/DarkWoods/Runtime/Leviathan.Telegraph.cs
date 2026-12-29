using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    public sealed partial class Leviathan
    {
        // 水圈与激光不会同时出现。整波水圈合并为一张网格，倒计时只更新一个材质参数。
        static readonly int WaveId = Shader.PropertyToID("_Wave");
        static readonly int ModeId = Shader.PropertyToID("_Mode");
        readonly List<GameObject> sitePool = new(256);
        readonly List<Vector3> waterVertices = new(1024);
        readonly List<Vector2> waterUV = new(1024);
        readonly List<int> waterIndices = new(1536);
        Material warningMaterial;
        Mesh waterSheet, warningQuad;
        MeshRenderer waterStamp;
        float warningPlane;

        MeshRenderer ProjectWarning(GameObject root, Mesh mesh)
        {
            root.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = root.AddComponent<MeshRenderer>();
            r.sharedMaterial = warningMaterial;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            return r;
        }

        void WarmTelegraphs()
        {
            if (warningMaterial) return;
            warningMaterial = new Material(Resources.Load<Shader>("LeviathanWarning"));
            warningQuad = new Mesh { name = "接光区域" };
            warningQuad.vertices = new[] { new Vector3(-1,0,-1), new Vector3(-1,0,1), new Vector3(1,0,1), new Vector3(1,0,-1) };
            warningQuad.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
            warningQuad.triangles = new[] { 0,1,2,0,2,3 };
            warningQuad.UploadMeshData(true);

            waterSheet = new Mesh { name = "本轮水柱投影" };
            waterSheet.MarkDynamic();
            var root = new GameObject("水柱预警 · 波前");
            root.transform.SetParent(transform, false);
            // 与风暴水膜共用实船甲板基准，避开钢板接缝和铆钉。引桥、掩体均不参与定高。
            WaterBounds();
            warningPlane = (waterDeck ? waterDeck.bounds.max.y - transform.position.y : 0) + .035f;
            root.transform.localPosition = Vector3.up * warningPlane;
            waterStamp = ProjectWarning(root, waterSheet);
            waterStamp.enabled = false;
        }

        // 与喷发水花共用分帧预热，在首次遇到更密集的水柱布局时补足容量。
        void EnsureSites(int count)
        {
            if (marks.Capacity < count) marks.Capacity = Mathf.Max(count, 256);
            while (sitePool.Count < count)
            {
                var anchor = new GameObject("喷发位置");
                anchor.transform.SetParent(transform, false);
                sitePool.Add(anchor);
            }
        }

        void PrepareWaterWarnings(List<Vector3> sites)
        {
            WarmTelegraphs();
            EnsureSites(sites.Count);
            var deck = WaterBounds();
            float r = WaterRadius, inv = .5f / r;
            waterVertices.Clear();
            waterUV.Clear();
            waterIndices.Clear();
            marks.Clear();
            for (int i = 0; i < sites.Count; i++)
            {
                var site = sites[i];
                site.y = DeckTop(site.x, site.z);
                var anchor = sitePool[i];
                anchor.transform.localPosition = site;
                marks.Add(anchor);

                // 水花仍取掩体顶高。涂层在平甲板，越过舷侧的部分按原圆心 UV 裁掉。
                float l = Mathf.Max(deck.xMin, site.x - r), h = Mathf.Min(deck.xMax, site.x + r);
                float b = Mathf.Max(deck.yMin, site.z - r), t = Mathf.Min(deck.yMax, site.z + r);
                int start = waterVertices.Count;
                Vertex(l,b); Vertex(l,t); Vertex(h,t); Vertex(h,b);
                waterIndices.Add(start); waterIndices.Add(start + 1); waterIndices.Add(start + 2);
                waterIndices.Add(start); waterIndices.Add(start + 2); waterIndices.Add(start + 3);

                void Vertex(float x, float z)
                {
                    waterVertices.Add(new Vector3(x, 0, z));
                    waterUV.Add(new Vector2((x - site.x) * inv + .5f, (z - site.z) * inv + .5f));
                }
            }

            waterSheet.Clear();
            waterSheet.SetVertices(waterVertices);
            waterSheet.SetUVs(0, waterUV);
            waterSheet.SetTriangles(waterIndices, 0, false);
            waterSheet.bounds = new Bounds(new Vector3(deck.center.x, 0, deck.center.y), new Vector3(deck.width, .1f, deck.height));
            warningMaterial.SetFloat(ModeId, 0);
            UpdateWaterWarnings(0);
            waterStamp.enabled = true;
        }

        void UpdateWaterWarnings(float t)
        {
            warningMaterial.SetVector(WaveId, new Vector4(t, 0, 0, t));
        }

        void HideWaterWarnings()
        {
            if (waterStamp) waterStamp.enabled = false;
        }

        void BeginBeamWarning()
        {
            WarmTelegraphs();
            if (Sweeping)
            {
                WarnSweep();
                landing.localScale = new Vector3(C.落点半径, 1, C.落点半径);
                ProjectWarning(landing.gameObject, warningQuad);
            }
            else
            {
                stripe = new GameObject("横贯甲板的预警带");
                stripe.transform.SetParent(transform, false);
                stripe.transform.localPosition = new Vector3(0, warningPlane, lane);
                stripe.transform.localScale = new Vector3(15.8f, 1, C.激光宽度 * .5f);
                ProjectWarning(stripe, warningQuad);
            }
            warningMaterial.SetFloat(ModeId, Sweeping ? 1 : 2);
            UpdateBeamWarning();
        }

        void UpdateBeamWarning()
        {
            // 上浮和预警的时长可分别设置。沿 Z 的等径圆从后方外切点扫入，开火时与落点重合。
            float t = 1 - Mathf.Clamp01(left / Mathf.Max(.001f, C.激光预警));
            float offset = Sweeping ? -2 * (1 - t) * sweepDirection : 0;
            warningMaterial.SetVector(WaveId, new Vector4(1, offset, 1 - 2 * t, t));
        }

        void DisposeTelegraphs()
        {
            if (waterSheet) Destroy(waterSheet);
            if (warningQuad) Destroy(warningQuad);
            if (warningMaterial) Destroy(warningMaterial);
        }
    }
}
