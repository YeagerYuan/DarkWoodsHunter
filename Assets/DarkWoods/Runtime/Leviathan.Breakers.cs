using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    public sealed partial class Leviathan
    {
        // 两次触水可能重叠。复用一份浪冠和弹道飞沫网格，跟随各自的接触点与动画时钟。
        Mesh breakerMesh;
        Material breakerMaterial;
        MaterialPropertyBlock breakerProps;
        MeshRenderer bowWave, plungeWave;
        static readonly int PlumeId = Shader.PropertyToID("_Plume");
        static readonly int OriginId = Shader.PropertyToID("_Origin");

        void BuildBreakers()
        {
            const int sectors = 160, rows = 9, stride = sectors + 1;
            int drops = Application.isMobilePlatform ? 1450 : 5200;
            var vertices = new Vector3[stride * rows + 4 * drops];
            var uv = new Vector2[vertices.Length];
            var indices = new int[6 * (sectors * (rows - 1) + drops)];
            int k = 0;
            void Quad(int a, int b, int c, int d)
            {
                indices[k++] = a; indices[k++] = b; indices[k++] = c;
                indices[k++] = a; indices[k++] = c; indices[k++] = d;
            }

            // 负 Z 标记连续的浪面，其他顶点存放飞沫采样参数。
            for (int i = 0; i <= sectors; ++i)
            {
                float u = i / (float)sectors, a = u * Mathf.PI * 2;
                var radial = new Vector3(Mathf.Cos(a), Mathf.Sin(a), -1);
                for (int j = 0; j < rows; ++j)
                {
                    int n = j * stride + i;
                    vertices[n] = radial;
                    uv[n] = new Vector2(u, j / (rows - 1f));
                    if (i < sectors && j + 1 < rows) Quad(n, n + 1, n + stride + 1, n + stride);
                }
            }
            var random = new System.Random(122904);
            float Sample() => (float)random.NextDouble();
            for (int i = 0; i < drops; ++i)
            {
                int n = stride * rows + i * 4;
                var seed = new Vector3(Sample(), Sample(), Sample());
                vertices[n] = vertices[n + 1] = vertices[n + 2] = vertices[n + 3] = seed;
                uv[n] = Vector2.zero; uv[n + 1] = Vector2.right;
                uv[n + 2] = Vector2.one; uv[n + 3] = Vector2.up;
                Quad(n, n + 1, n + 2, n + 3);
            }
            breakerMesh = new Mesh { name = "鲸跃 · 浪冠与飞沫", vertices = vertices, uv = uv, triangles = indices };
            breakerMesh.bounds = new Bounds(Vector3.up * 16, new Vector3(160, 52, 160));
            breakerMesh.UploadMeshData(true);
            breakerMaterial = new Material(Resources.Load<Shader>("DarkWoodsVFX/LeviathanStormBreakers"));
            breakerProps = new MaterialPropertyBlock();
            MeshRenderer Mount(Transform anchor, string label)
            {
                var o = new GameObject(label);
                o.transform.SetParent(anchor, false);
                o.AddComponent<MeshFilter>().sharedMesh = breakerMesh;
                var r = o.AddComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                r.sharedMaterial = breakerMaterial;
                r.enabled = false;
                return r;
            }
            bowWave = Mount(breach.transform, "鲸跃 · 破浪");
            plungeWave = Mount(impact.transform, "鲸落 · 冲击浪");
        }

        void ShowSplash(MarineSpray spray, Vector3 point, float age, float width, float height)
        {
            bool falling = spray == impact;
            var crest = falling ? plungeWave : bowWave;
            spray.Frame(point, age, width, height, false);
            crest.enabled = age > 0 && age < 1;
            if (!crest.enabled) return;
            float scale = Mathf.Max(1, 配置.鲸体倍率) / 7f;
            bool wide = State == Stage.入场;
            var p = spray.transform.localPosition;
            crest.transform.localScale = Vector3.one * scale;
            breakerProps.SetVector(OriginId, new Vector4(p.x, p.z, PortDeck ? 1 : 0, scale));
            breakerProps.SetVector(PlumeId, new Vector4(age, falling ? 1.28f : 1, wide ? 1 : .7f, falling ? 2.48f : 0));
            crest.SetPropertyBlock(breakerProps);
        }

        void ClearSplashes()
        {
            if (bowWave) bowWave.enabled = false;
            if (plungeWave) plungeWave.enabled = false;
            if (breach) breach.Frame(Vector3.zero, 0, 0, 0, false);
            if (impact) impact.Frame(Vector3.zero, 0, 0, 0, false);
        }
    }
}
