using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Result = DarkWoods.StudioRange.Result;

namespace DarkWoods
{
    // One dynamic mesh for the entire range. No per-round GameObjects, materials or particle emitters.
    internal sealed class RangeImpacts
    {
        enum Kind { Spark, Flare, Dust, Field, Chip, Shadow }
        struct Particle
        {
            public Vector3 origin, speed;
            public float start, life, size, spin;
            public Color color;
            public Kind kind;
        }

        const int Limit = 384;
        readonly Particle[] particles = new Particle[Limit];
        readonly List<Vector3> vertices = new(Limit * 4);
        readonly List<Vector4> uv = new(Limit * 4);
        readonly List<Color> colors = new(Limit * 4);
        readonly List<int> triangles = new(Limit * 6);
        readonly System.Random random = new(8393);
        readonly Mesh mesh;
        readonly Material material;
        readonly MeshRenderer renderer;
        readonly Transform eye;
        readonly bool inCombat;
        int cursor;
        float Between(float min, float max) => Mathf.Lerp(min, max, (float)random.NextDouble());

        internal RangeImpacts(Transform parent, Camera camera, bool inCombat = false)
        {
            this.inCombat = inCombat;
            eye = camera.transform;
            var go = new GameObject("弹着 · 火星与尘雾");
            go.transform.SetParent(parent, true);
            mesh = new Mesh { name = "摄影棚弹着" };
            mesh.MarkDynamic();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            material = new Material(Resources.Load<Shader>("RangeBurst"));
            renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = renderer.enabled = false;
        }

        internal void Clear()
        {
            System.Array.Clear(particles, 0, particles.Length);
            cursor = 0;
            renderer.enabled = false;
        }

        internal void Dispose()
        {
            if (renderer) Object.Destroy(renderer.gameObject);
            Object.Destroy(material);
            Object.Destroy(mesh);
        }

        void Emit(Kind kind, Vector3 point, Vector3 speed, Color color, float size, float life)
        {
            particles[cursor] = new Particle
            {
                origin = point, speed = speed, start = Time.time - .006f, life = life,
                color = color, kind = kind, size = size, spin = Between(-7, 7)
            };
            cursor = (cursor + 1) % Limit;
        }

        internal void Hit(Vector3 point, Vector3 normal, Vector3 incoming, Result result)
        {
            bool hard = result == Result.Destroyed || result == Result.Shattered;
            bool lens = result == Result.Lens || result == Result.Shattered;
            bool bounce = result == Result.Deflected;
            Color hot = new(2.6f, 1.09f, .29f);
            Color cold = new(.36f, 1.32f, 3.7f);
            point += normal * .035f;
            if (bounce || result == Result.Immune)
            {
                var tint = bounce ? new Color(.44f, .98f, 1.4f) : new Color(.87f, .14f, 1.18f);
                Emit(Kind.Field, point, normal * .11f, tint, .38f, .18f);
                if (!bounce) return;
                var reflected = Vector3.Reflect(incoming, normal);
                // Bias the fan tangentially; these are streaks, never new projectiles.
                var tangent = Vector3.ProjectOnPlane(reflected, normal);
                if (tangent.sqrMagnitude < .04f) tangent = eye.right;
                var direction = (normal * .3f + tangent.normalized + Vector3.up * .43f).normalized;
                for (int i = 0; i < 11; ++i)
                    Emit(Kind.Spark, point, (direction + RandomVector() * .24f) * Between(4, 13),
                        tint * Between(.4f, 1.25f), Between(.006f, .016f), Between(.055f, .16f));
                return;
            }

            Emit(Kind.Flare, point, Vector3.zero, lens ? cold : hot, hard ? .92f : lens ? .48f : .26f, hard ? .16f : .074f);
            if (hard)
                Emit(Kind.Flare, point - Vector3.up * .13f, Vector3.up * .5f, hot, .58f, .21f);
            int count = hard ? 74 : lens ? 30 : 21;
            for (int i = 0; i < count; ++i)
            {
                Vector3 dir = (RandomVector() + normal * (hard ? .12f : .55f) + Vector3.up * .19f).normalized;
                float life = Between(.083f, hard ? .48f : .26f);
                var tint = lens && i % 3 != 0 ? cold : hot;
                Emit(Kind.Spark, point, dir * Between(1.6f, hard ? 10 : 7.7f), tint * Between(.36f, 1.4f),
                    Between(.006f, hard ? .019f : .016f), life);
                if (i % 4 != 0) continue;
                Emit(Kind.Chip, point, dir * Between(1.2f, hard ? 6 : 3.8f), Color.white * Between(.12f, .84f),
                    Between(.012f, hard ? .062f : .026f), Between(.2f, hard ? .82f : .45f));
            }
            for (int i = 0; i < (hard ? 10 : 3); ++i)
            {
                var speed = Vector3.up * Between(.42f, 1.15f) + RandomVector() * (hard ? 1.14f : .57f);
                Emit(Kind.Dust, point, speed, hard ? new Color(.082f,.07f,.06f,.78f) : new Color(.29f,.26f,.23f,.37f),
                    hard ? Between(.32f, .78f) : Between(.12f,.34f), hard ? Between(.5f,1.3f) : Between(.2f,.38f));
            }
        }

        internal void Miss(Vector3 pos, Vector3 normal)
        {
            for (int i = 0; i < 9; i++)
            {
                var velocity = (normal + RandomVector()).normalized * Between(.8f, 4.3f);
                Emit(Kind.Chip, pos, velocity, Color.white * Between(.08f,.38f), Between(.009f,.032f), Between(.13f,.35f));
                if (i < 4) Emit(Kind.Dust, pos, velocity * .29f, new Color(.28f,.26f,.23f,.65f),
                    Between(.16f,.33f), Between(.23f,.53f));
            }
        }

        internal void Vent(Vector3 pos)
        {
            Emit(Kind.Dust, pos, Vector3.up * .86f + RandomVector() * .23f,
                new Color(.039f,.032f,.029f,.61f), Between(.14f,.26f), .55f);
        }

        internal void Landing(Vector3 pos)
        {
            for (int i = 0; i < 14; ++i)
            {
                Vector3 v = RandomVector();
                v.y = Mathf.Abs(v.y) * .4f;
                Emit(Kind.Spark, pos, v * Between(2, 6), new Color(1.7f,.56f,.12f), .012f, Between(.09f,.3f));
                if (i < 7) Emit(Kind.Dust, pos + v * .25f, v * 1.4f, new Color(.2f,.18f,.14f,.48f), .5f, .67f);
            }
        }

        Vector3 RandomVector()
        {
            float a = Between(0, Mathf.PI * 2), y = Between(-1,1), r = Mathf.Sqrt(1 - y*y);
            return new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
        }

        internal void Shadow(Vector3 pos, float weight, Vector3 normal = default)
        {
            if (inCombat)
            {
                var axis = Vector3.Cross(normal, Vector3.forward).normalized;
                Quad(pos, axis * .94f, Vector3.Cross(axis, normal) * .94f, Kind.Shadow, new Color(0,0,0,.39f * weight));
                return;
            }
            pos.y = .008f;
            Quad(pos, Vector3.right * .94f, Vector3.forward * .94f, Kind.Shadow, new Color(0,0,0,.39f * weight));
        }

        void Quad(Vector3 pos, Vector3 x, Vector3 y, Kind kind, Color color, float seed = 0)
        {
            int i = vertices.Count;
            vertices.Add(pos-x-y); vertices.Add(pos+x-y); vertices.Add(pos+x+y); vertices.Add(pos-x+y);
            uv.Add(new(-1,-1,(float)kind,seed)); uv.Add(new(1,-1,(float)kind,seed));
            uv.Add(new(1,1,(float)kind,seed)); uv.Add(new(-1,1,(float)kind,seed));
            colors.Add(color); colors.Add(color); colors.Add(color); colors.Add(color);
            triangles.Add(i); triangles.Add(i+1); triangles.Add(i+2);
            triangles.Add(i); triangles.Add(i+2); triangles.Add(i+3);
        }

        internal void Draw()
        {
            var right = eye.right;
            var up = eye.up;
            var forward = eye.forward;
            float now = Time.time;
            foreach (var p in particles)
            {
                float t = now - p.start;
                if (t >= p.life || p.life <= 0) continue;
                float f = t / p.life;
                float fade = 1 - f * f;
                Vector3 pos = p.origin + p.speed * t;
                var color = p.color;
                if (p.kind == Kind.Spark || p.kind == Kind.Chip)
                {
                    pos.y -= 4.905f * t*t;
                    if (!inCombat && pos.y < .01f) continue;
                }
                if (p.kind == Kind.Spark)
                {
                    Vector3 v = Vector3.ProjectOnPlane(p.speed - Vector3.up * (9.81f * t), forward);
                    var x = v * (.009f * fade);
                    var y = Vector3.Cross(forward, v).normalized * (p.size * (1 - f * .65f));
                    Quad(pos, x, y, p.kind, color * fade);
                }
                else if (p.kind == Kind.Chip || p.kind == Kind.Dust)
                {
                    bool chip = p.kind == Kind.Chip;
                    float a = p.spin * (1 + t * (chip ? 5 : .17f));
                    float size = p.size * (chip ? fade : .21f + f);
                    var x = (right * Mathf.Cos(a) + up * Mathf.Sin(a)) * size;
                    var y = Vector3.Cross(forward, x);
                    float alpha = chip ? fade : color.a * Mathf.Sin(f * Mathf.PI);
                    color *= chip ? alpha * (.23f + .65f * Mathf.Abs(Mathf.Sin(3*a))) : alpha;
                    color.a = alpha;
                    Quad(pos, x, y * (chip ? .54f : 1), p.kind, color, p.spin + t * .67f);
                }
                else
                {
                    float size = p.size * (p.kind == Kind.Field ? .16f + f : 1 + .31f * f);
                    Quad(pos, right * size, up * size, p.kind, color * ((1-f)*(1-f)));
                }
            }
            renderer.enabled = vertices.Count > 0;
            if (renderer.enabled)
            {
                mesh.Clear();
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetColors(colors);
                mesh.SetTriangles(triangles, 0);
            }
            vertices.Clear(); uv.Clear(); colors.Clear(); triangles.Clear();
        }
    }
}
