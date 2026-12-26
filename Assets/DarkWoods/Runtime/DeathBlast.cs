using UnityEngine;
using UnityEngine.Rendering;
using Style = DarkWoods.BlastSettings.Style;

namespace DarkWoods
{
    [AddComponentMenu("")]
    public sealed class DeathBlast : MonoBehaviour
    {
        public readonly struct Effect
        {
            public readonly float seconds, size, sparks, spread, wave;
            public readonly Color tint;
            public Effect(float duration, float scale, Color color, int count, float speed, float shock)
            {
                seconds = duration;
                size = scale;
                tint = color;
                sparks = count;
                spread = speed;
                wave = shock;
            }
        }
        static readonly Effect[] effects = {
            new(.57f, 3.7f, new(1,.48f,.13f), 36, .54f, .55f),
            new(.91f, 4.9f, new(1,.31f,.06f), 45, .76f, .8f),
            new(.73f, 4.6f, new(1,.66f,.18f), 29, .94f, .6f),
            new(.49f, 3.8f, new(.42f,.83f,1), 26, .6f, 1.3f),
            new(.87f, 4.2f, new(1,.56f,.18f), 58, .67f, .29f),
            new(.82f, 4.8f, new(.09f,.6f,1), 34, .82f, 1.7f),
            new(.66f, 4.3f, new(1,.85f,.35f), 23, .7f, .75f),
            new(1.02f, 4.5f, new(1,.25f,.045f), 40, .48f, .3f),
            new(.78f, 4.2f, new(.72f,.3f,1), 28, .72f, 1.2f),
            new(1.08f, 5.3f, new(1,.39f,.09f), 56, .95f, 1.1f)
        };

        static Mesh mesh;
        static BlastSettings settings;
        static readonly Material[] materials = new Material[effects.Length];
        static float lastSound;
        public static Effect Look(Style style) => effects[(int)style];
        public static Mesh Geometry => mesh ? mesh : mesh = MakeMesh();

        // One shared mesh. The first quad faces the camera. Remaining quads are ballistic streaks.
        static Mesh MakeMesh()
        {
            const int quads = 59;
            var v = new Vector3[4 * quads];
            var uv = new Vector2[v.Length];
            var data = new Vector2[v.Length];
            var tris = new int[quads * 6];
            var random = new System.Random(122603);
            for (int i = 0; i < quads; i++)
            {
                float a = i * 2.3999632f, y = (float)random.NextDouble() * 1.58f - .58f;
                float radius = Mathf.Sqrt(1 - y*y);
                var direction = new Vector3(Mathf.Cos(a)*radius, y, Mathf.Sin(a)*radius);
                float speed = .28f + .72f * (float)random.NextDouble();
                for (int k = 0; k < 4; k++)
                {
                    int j = i*4 + k;
                    v[j] = direction;
                    uv[j] = new Vector2(k == 1 || k == 2 ? 1 : 0, k >= 2 ? 1 : 0);
                    data[j] = new Vector2(i, speed);
                }
                int t = i*6, b = i*4;
                tris[t] = tris[t+3] = b;
                tris[t+1] = b+1;
                tris[t+2] = tris[t+4] = b+2;
                tris[t+5] = b+3;
            }
            var m = new Mesh { name = "爆炸 · 烟火和破片", vertices = v, uv = uv, uv2 = data, triangles = tris };
            m.bounds = new Bounds(Vector3.zero, Vector3.one * 2.6f);
            m.UploadMeshData(true);
            return m;
        }

        public static Material Surface(BlastSettings config, Style style)
        {
            int i = (int)style;
            if (materials[i]) return materials[i];
            var effect = Look(style);
            var m = new Material(config.shader) { name = style.ToString(), hideFlags = HideFlags.HideAndDontSave };
            m.SetTexture("_Sheet", config.sheets[i]);
            m.SetColor("_Tint", effect.tint);
            m.SetVector("_Motion", new Vector4(i < 6 ? 5 : 8, effect.sparks, effect.spread, effect.wave));
            m.SetFloat("_Recolor", i == 3 || i == 5 || i == 8 ? 1 : 0);
            return materials[i] = m;
        }

        float elapsed, duration;
        MeshRenderer surface;
        MaterialPropertyBlock block;
        static readonly int Phase = Shader.PropertyToID("_Phase");

        internal static void Play(Vector3 point, bool pod, float scale = 1)
        {
            if (!settings) settings = BlastSettings.Load();
            if (!settings) return;
            Style style = pod ? settings.孵化仓 : settings.普通怪;
            var effect = Look(style);
            float size = effect.size * settings.尺寸 * scale * (pod ? 1.45f : 1);
            var go = new GameObject("击破 · " + style);
            go.transform.position = point;
            go.transform.localScale = Vector3.one * size;
            go.AddComponent<MeshFilter>().sharedMesh = Geometry;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = Surface(settings, style);
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            var fx = go.AddComponent<DeathBlast>();
            fx.surface = r;
            fx.duration = effect.seconds;
            fx.block = new MaterialPropertyBlock();
            fx.Frame(0);
            float lifetime = effect.seconds;
            var clip = settings.sounds[(int)style];
            if (clip && settings.音量 > 0)
            {
                var audio = go.AddComponent<AudioSource>();
                audio.playOnAwake = false;
                audio.dopplerLevel = 0;
                audio.spatialBlend = .89f;
                audio.rolloffMode = AudioRolloffMode.Linear;
                audio.minDistance = pod ? 18 : 5;
                audio.maxDistance = pod ? 90 : 57;
                audio.volume = settings.音量 * (Time.time - lastSound < .075f ? .34f : 1);
                audio.clip = clip;
                audio.Play();
                lastSound = Time.time;
                lifetime = Mathf.Max(lifetime, clip.length);
            }
            Destroy(go, lifetime + .04f);
        }

        void Frame(float t)
        {
            block.SetFloat(Phase, t);
            surface.SetPropertyBlock(block);
        }

        void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed < duration) Frame(elapsed / duration);
            else { surface.enabled = false; enabled = false; }
        }
    }
}
