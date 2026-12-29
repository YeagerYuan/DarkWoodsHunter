using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // 一条光带只用一个网格，方点在顶点着色器中沿曲线移动。
    internal sealed class MemorySignal : MonoBehaviour
    {
        MemoryTerminal terminal;
        DeviceRig crt;
        MeshRenderer stream;
        Material signal, bezel;
        Mesh mesh;
        bool lit;
        float uploadedAt;
        Light lamp;
        static readonly int Origin = Shader.PropertyToID("_Origin");
        static readonly int End = Shader.PropertyToID("_End");
        static readonly int Toward = Shader.PropertyToID("_Toward");
        static readonly int Fade = Shader.PropertyToID("_Fade");

        internal void Bind(MemoryTerminal owner, DeviceRig model)
        {
            terminal = owner;
            crt = model;
        }

        void Illuminate()
        {
            lit = true;
            uploadedAt = Time.time;
            var block = new MaterialPropertyBlock();
            foreach (var part in crt.GetComponentsInChildren<MeshRenderer>(true))
            {
                part.GetPropertyBlock(block);
                bool casing = part.name == "Console";
                block.SetColor("_EmissionColor", new Color(1f, .79f, .32f) * (casing ? 17 : 10));
                if (part == terminal.屏幕)
                {
                    // 提亮底色，保留扫描线和完成标记的对比。
                    block.SetTexture("_EmissionMap", Texture2D.whiteTexture);
                    block.SetFloat("_Smoothness", .25f);
                    block.SetColor("_EmissionColor", new Color(.34f, .22f, .035f));
                }
                part.SetPropertyBlock(block);
            }
            lamp = CombatVfx.Lamp(crt.transform, new Color(1, .81f, .38f), 2.6f, 3.6f);
            lamp.name = "记忆体 · 上传完成";
            lamp.transform.localPosition = new Vector3(0, .96f, .59f);
            // 发光边缘贴在玻璃前，中心保留可读的上传进度。
            var glow = new GameObject("记忆体 · 屏幕辉光");
            glow.transform.SetParent(crt.transform, false);
            glow.transform.localPosition = new Vector3(0, 1.153f, .216f);
            glow.transform.localScale = new Vector3(.55f, .44f, 1);
            glow.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            var rim = glow.AddComponent<MeshRenderer>();
            rim.shadowCastingMode = ShadowCastingMode.Off;
            rim.receiveShadows = false;
            bezel = new Material(Resources.Load<Shader>("MemorySignal"));
            bezel.SetFloat("_Bezel", 1);
            rim.sharedMaterial = bezel;
        }

        void CreateStream()
        {
            const int count = 1250;
            var points = new Vector3[count * 4];
            var uv = new Vector2[points.Length];
            var index = new int[count * 6];
            var rng = new System.Random(431);
            for (int i = 0; i < count; ++i)
            {
                int v = i * 4, t = i * 6;
                var seed = new Vector3((float)rng.NextDouble(), (float)rng.NextDouble(), (float)rng.NextDouble());
                for (int j = 0; j < 4; ++j)
                {
                    points[v + j] = seed;
                    uv[v + j] = new Vector2(j is 0 or 3 ? -1 : 1, j < 2 ? -1 : 1);
                }
                index[t] = index[t + 3] = v;
                index[t + 1] = v + 1;
                index[t + 2] = index[t + 4] = v + 2;
                index[t + 5] = v + 3;
            }
            mesh = new Mesh { name = "记忆体 · 数据流", vertices = points, uv = uv, triangles = index,
                bounds = new Bounds(Vector3.up, Vector3.one * 34) };
            var go = new GameObject(mesh.name);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            stream = go.AddComponent<MeshRenderer>();
            stream.shadowCastingMode = ShadowCastingMode.Off;
            stream.receiveShadows = false;
            stream.sharedMaterial = signal = new Material(Resources.Load<Shader>("MemorySignal"));
        }

        void LateUpdate()
        {
            if (!terminal || !crt || !terminal.屏幕) return;
            if (terminal.Uploaded && !lit) Illuminate();
            float collapse = lit ? Mathf.Clamp01((Time.time - uploadedAt) / .55f) : 0;
            if (lamp) lamp.intensity = 2.3f + 2.8f * (1 - collapse);
            var h = Hunter.Current;
            if (!terminal.isActiveAndEnabled || collapse >= 1 || !h || !HarbourWorld.SameWorld(gameObject, h.gameObject))
            {
                if (stream) stream.enabled = false;
                return;
            }

            Vector3 screen = terminal.屏幕.bounds.center + crt.transform.forward * .034f;
            Vector3 from = h.transform.position + Vector3.up * 1.03f;
            var distance = Vector3.Distance(from, screen);
            float fade = Mathf.InverseLerp(14, 10, distance) * Mathf.InverseLerp(.6f, 1.85f, distance);
            if (fade <= 0 || Physics.Linecast(from, screen, out var hit, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(transform) && !hit.transform.IsChildOf(h.transform))
            {
                if (stream) stream.enabled = false;
                return;
            }
            if (!stream) CreateStream();
            stream.enabled = true;
            var side = Vector3.Cross(Vector3.up, screen - from).normalized;
            signal.SetVector(Origin, from + side * .53f);
            signal.SetVector(End, screen);
            signal.SetVector(Toward, crt.transform.forward);
            signal.SetVector(Fade, new Vector4(fade, collapse, distance, Time.time));
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (signal) Destroy(signal);
            if (bezel) Destroy(bezel);
        }
    }
}
