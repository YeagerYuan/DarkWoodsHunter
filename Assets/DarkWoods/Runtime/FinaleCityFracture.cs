using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    internal sealed partial class FinaleCity
    {
        readonly List<Renderer> originals = new();
        readonly List<Fragment> fragments = new();
        GameObject rubble;

        struct Fragment
        {
            public Transform piece;
            public Vector3 origin, velocity, axis;
            public float ignition, spin, ground;
        }

        // Partition the actual port meshes, keeping their weathering, normal map frame
        // and vertex paint. No colliders, cuts or material edits enter the source scene.
        struct Vertex
        {
            public Vector3 p, normal;
            public Vector4 tangent;
            public Vector2 uv;
            public Color color;

            public Vertex Cross(Vertex b, float aDistance, float bDistance)
            {
                float k = aDistance / (aDistance - bDistance);
                return new Vertex {
                    p = Vector3.Lerp(p, b.p, k),
                    normal = Vector3.Lerp(normal, b.normal, k).normalized,
                    tangent = Vector4.Lerp(tangent, b.tangent, k),
                    uv = Vector2.Lerp(uv, b.uv, k),
                    color = Color.Lerp(color, b.color, k)
                };
            }
        }

        static void Triangle(List<Vertex> list, Vertex a, Vertex b, Vertex c)
        {
            list.Add(a);
            list.Add(b);
            list.Add(c);
        }

        static void Split(List<Vertex> input, Plane plane, List<Vertex> front, List<Vertex> back)
        {
            var edges = new List<Vector3>();
            for (int i = 0; i < input.Count; i += 3)
            {
                var a = input[i];
                var b = input[i + 1];
                var c = input[i + 2];
                float da = plane.GetDistanceToPoint(a.p);
                float db = plane.GetDistanceToPoint(b.p);
                float dc = plane.GetDistanceToPoint(c.p);
                if ((da > 0) == (db > 0) && (db > 0) == (dc > 0))
                {
                    Triangle(da > 0 ? front : back, a, b, c);
                    continue;
                }
                // Cycle the isolated corner to A, preserving the winding of the face.
                if ((db > 0) != (dc > 0))
                {
                    if ((da > 0) == (db > 0))
                    {
                        (a,b,c) = (c,a,b);
                        (da,db,dc) = (dc,da,db);
                    }
                    else
                    {
                        (a,b,c) = (b,c,a);
                        (da,db,dc) = (db,dc,da);
                    }
                }

                var x = a.Cross(b, da, db);
                var y = a.Cross(c, da, dc);
                Triangle(da > 0 ? front : back, a, x, y);
                var quad = da > 0 ? back : front;
                Triangle(quad, x, b, c);
                Triangle(quad, x, c, y);
                edges.Add(x.p);
                edges.Add(y.p);
            }
            if (edges.Count < 6) return;
            var origin = Vector3.zero;
            foreach (var point in edges) origin += point;
            origin /= edges.Count;
            var n = plane.normal;
            var u = Vector3.Cross(n, Vector3.right).normalized;
            var v = Vector3.Cross(n, u);
            Vertex Interior(Vector3 p, Vector3 normal) => new()
            {
                p = p, normal = normal, tangent = new Vector4(u.x,u.y,u.z,1),
                uv = new Vector2(Vector3.Dot(p,u), Vector3.Dot(p,v)) * .21f,
                color = new Color(.25f,1,.8f,1)
            };
            for (int i = 0; i < edges.Count; i += 2)
            {
                Vector3 a = edges[i], b = edges[i + 1];
                if (Vector3.Dot(n, Vector3.Cross(a - origin, b - origin)) < 0) (a,b) = (b,a);
                Triangle(front, Interior(origin,-n), Interior(b,-n), Interior(a,-n));
                Triangle(back, Interior(origin,n), Interior(a,n), Interior(b,n));
            }
        }

        void BreakTower(Transform tower)
        {
            rubble = Child("塔身 · 断层");
            foreach (var filter in tower.GetComponentsInChildren<MeshFilter>())
            {
                var source = filter.sharedMesh;
                var surface = filter.GetComponent<MeshRenderer>();
                if (!source || !surface || !surface.enabled) continue;
                var pos = source.vertices;
                var normals = source.normals;
                var uv = source.uv;
                var tangent = source.tangents;
                var colors = source.colors;
                var tris = source.triangles;
                var shape = new List<Vertex>(tris.Length);
                foreach (int j in tris)
                {
                    shape.Add(new Vertex
                    {
                        p = filter.transform.TransformPoint(pos[j]),
                        normal = filter.transform.TransformDirection(normals[j]),
                        tangent = j < tangent.Length ? tangent[j] : new Vector4(1,0,0,1),
                        color = j < colors.Length ? colors[j] : Color.white,
                        uv = j < uv.Length ? uv[j] : default
                    });
                }
                originals.Add(surface);
                // Split along depth first. Slightly inclined cuts prevent the two
                // towers from reading as a stack of identically shaped floors.
                Partition(shape, surface.sharedMaterial, source.bounds.size.z > 24,
                    Mathf.Max(0, Mathf.RoundToInt(Mathf.Log(source.bounds.size.y / 10.6f, 2))));
            }
        }

        void Partition(List<Vertex> shape, Material material, bool depth, int cuts)
        {
            if (shape.Count == 0) return;
            var bounds = new Bounds(shape[0].p, Vector3.zero);
            foreach (var vertex in shape) bounds.Encapsulate(vertex.p);
            var mid = bounds.center;
            if (depth || cuts > 0)
            {
                var dir = depth ? new Vector3(Range(-.55f,.55f), Range(-.053f,.053f), 1) :
                    new Vector3(Range(-.72f,.72f), 1, Range(-.34f,.34f));
                var plane = new Plane(dir, mid + (depth ? Vector3.forward : Vector3.up) * Range(-1.7f,1.7f));
                var front = new List<Vertex>();
                var back = new List<Vertex>();
                Split(shape, plane, front, back);
                int next = depth ? cuts : cuts - 1;
                Partition(front, material, false, next);
                Partition(back, material, false, next);
                return;
            }

            var verts = new Vector3[shape.Count];
            var norms = new Vector3[shape.Count];
            var cols = new Color32[shape.Count];
            var uvs = new Vector2[shape.Count];
            var tangents = new Vector4[shape.Count];
            var indices = new int[shape.Count];
            for (int i = 0; i < shape.Count; i++)
            {
                var vertex = shape[i];
                verts[i] = vertex.p - mid;
                norms[i] = vertex.normal;
                tangents[i] = vertex.tangent;
                uvs[i] = vertex.uv;
                cols[i] = vertex.color;
                indices[i] = i;
            }
            var mesh = Own(new Mesh
            {
                name = "修普诺斯 · 塔片", vertices = verts, normals = norms, tangents = tangents,
                colors32 = cols, uv = uvs, triangles = indices
            });
            mesh.UploadMeshData(true);
            var go = new GameObject(mesh.name);
            go.transform.SetParent(rubble.transform, false);
            go.transform.position = mid;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;

            // Retain the roots of the buttresses at ground level.
            if (bounds.min.y < 0) return;
            var outwards = new Vector3(mid.x, 0, mid.z - 339).normalized;
            fragments.Add(new Fragment
            {
                piece = go.transform, origin = mid,
                velocity = outwards * Range(4,15) + new Vector3(Range(-5,5), Range(-11,3), Range(-5,5)),
                axis = new Vector3(Range(-1,1), Range(-.5f,.5f), Range(-1,1)).normalized,
                spin = Range(13,49), ground = Range(1,6),
                ignition = 2.14f + Mathf.Clamp01((mid.y - 38) / 182) + Range(0,.31f)
            });
        }

        void Collapse(float t)
        {
            if (!rubble || originals.Count == 0) return;
            bool broken = t >= 2.1f;
            if (broken != rubble.activeSelf || originals[0].enabled == broken)
            {
                foreach (var surface in originals) surface.enabled = !broken;
                rubble.SetActive(broken);
            }
            if (!broken) return;
            foreach (var f in fragments)
            {
                // Time compression at city scale. Horizontal drag, vertical free fall
                // and a single damped impact share an exact, frame-independent clock.
                float dt = Mathf.Max(0, t - f.ignition) * 1.94f;
                float y = Mathf.Max(.1f, f.origin.y - f.ground);
                float impact = (f.velocity.y + Mathf.Sqrt(f.velocity.y * f.velocity.y + 19.62f * y)) / 9.81f;
                float bounce = Mathf.Clamp(dt - impact, 0, .72f);
                float flight = Mathf.Min(impact, dt);
                float drift = (1 - Mathf.Exp(-.42f * flight)) / .42f + .13f * bounce;
                var position = f.origin + drift * f.velocity;
                position.y = f.origin.y + f.velocity.y * flight - 4.905f * flight * flight
                    + 6 * bounce * (.72f - bounce);
                var rotation = Quaternion.AngleAxis((flight + bounce * .26f) * f.spin, f.axis);
                f.piece.SetPositionAndRotation(position, rotation);
            }
        }
    }
}
