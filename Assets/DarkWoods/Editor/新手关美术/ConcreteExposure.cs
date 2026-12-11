using System;
using System.Collections.Generic;
using System.Linq;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    // 记录固定巨构从上方和太阳方向看到的第一层表面。仅影响表面潮湿、苔藓和雨痕。
    public static class ConcreteExposure
    {
        const string Art = "Assets/DarkWoods/Art_新手关";
        const string Folder = Art + "/Exposure";
        const int Size = 1024;

        public static void Build(Material material, IEnumerable<MeshRenderer> concreteRenderers, Vector3 toSun)
        {
            var renderers = concreteRenderers.Where(r => r && r.enabled && r.gameObject.activeInHierarchy)
                .Where(r => r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh).ToArray();
            if (renderers.Length == 0 || toSun.sqrMagnitude < 0.5f)
                throw new InvalidOperationException("生成露天与受光分布需要场景中的混凝土和太阳。");
            toSun.Normalize();
            var sunU = Vector3.Cross(Vector3.up, toSun).normalized;
            var sunV = Vector3.Cross(toSun, sunU).normalized;
            var roof = new HeightView(renderers, Vector3.right, Vector3.forward, Vector3.up);
            var sun = new HeightView(renderers, sunU, sunV, toSun);
            foreach (var r in renderers)
            {
                Mesh mesh = r.GetComponent<MeshFilter>().sharedMesh;
                using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
                var m = data[0];
                using var vertices = new NativeArray<Vector3>(m.vertexCount, Allocator.Temp);
                m.GetVertices(vertices);
                var roofVertices = new Vector3[m.vertexCount];
                var sunVertices = new Vector3[m.vertexCount];
                Matrix4x4 transform = r.localToWorldMatrix;
                for (int i = 0; i < vertices.Length; i++)
                {
                    Vector3 world = transform.MultiplyPoint3x4(vertices[i]);
                    roofVertices[i] = roof.Project(world);
                    sunVertices[i] = sun.Project(world);
                }

                for (int sub = 0; sub < m.subMeshCount; sub++)
                {
                    var submesh = m.GetSubMesh(sub);
                    if (submesh.topology != MeshTopology.Triangles) continue;
                    using var indices = new NativeArray<int>(submesh.indexCount, Allocator.Temp);
                    m.GetIndices(indices, sub, true);
                    roof.Rasterize(roofVertices, indices);
                    sun.Rasterize(sunVertices, indices);
                }
            }

            if (!AssetDatabase.IsValidFolder(Folder))
                AssetDatabase.CreateFolder(Art, "Exposure");
            material.SetTexture("_RoofHeights", roof.Save("天空可见高度"));
            material.SetTexture("_SunDepths", sun.Save("日照可见深度"));
            material.SetVector("_RoofRect", roof.Rect);
            material.SetVector("_SunRect", sun.Rect);
            material.SetVector("_SunU", sunU);
            material.SetVector("_SunV", sunV);
            material.SetVector("_ToSun", toSun);
            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material);
        }

        sealed class HeightView
        {
            readonly Vector3 u, v, depth;
            readonly float[] values = new float[Size * Size];
            public readonly Vector4 Rect;

            public HeightView(MeshRenderer[] geometry, Vector3 u, Vector3 v, Vector3 depth)
            {
                this.u = u;
                this.v = v;
                this.depth = depth;
                var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
                var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
                foreach (var renderer in geometry)
                {
                    Bounds b = renderer.bounds;
                    var center = new Vector2(Vector3.Dot(u, b.center), Vector3.Dot(v, b.center));
                    var extent = new Vector2(Extent(u, b.extents), Extent(v, b.extents));
                    min = Vector2.Min(min, center - extent);
                    max = Vector2.Max(max, center + extent);
                }
                min -= Vector2.one;
                max += Vector2.one;
                Rect = new Vector4(min.x, min.y, 1f / (max.x-min.x), 1f / (max.y-min.y));
                Array.Fill(values, -32768f);
            }

            static float Extent(Vector3 axis, Vector3 e) =>
                Mathf.Abs(axis.x)*e.x + Mathf.Abs(axis.y)*e.y + Mathf.Abs(axis.z)*e.z;

            public Vector3 Project(Vector3 p) =>
                new Vector3((Vector3.Dot(u,p) - Rect.x) * Rect.z * Size,
                            (Vector3.Dot(v,p) - Rect.y) * Rect.w * Size, Vector3.Dot(depth,p));

            public void Rasterize(Vector3[] p, NativeArray<int> indices)
            {
                for (int i = 0; i < indices.Length; i += 3)
                {
                    Vector3 a = p[indices[i]], b = p[indices[i+1]], c = p[indices[i+2]];
                    Vector3 ab = b - a, ac = c - a;
                    float area = ab.x * ac.y - ab.y * ac.x;
                    if (Mathf.Abs(area) < 0.00001f) continue;
                    int x0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.x, Mathf.Min(b.x,c.x)) - 0.5f));
                    int x1 = Mathf.Min(Size-1, Mathf.FloorToInt(Mathf.Max(a.x, Mathf.Max(b.x,c.x)) - 0.5f));
                    int y0 = Mathf.Max(0, Mathf.CeilToInt(Mathf.Min(a.y, Mathf.Min(b.y,c.y)) - 0.5f));
                    int y1 = Mathf.Min(Size-1, Mathf.FloorToInt(Mathf.Max(a.y, Mathf.Max(b.y,c.y)) - 0.5f));
                    float invArea = 1f / area;
                    for (int y = y0; y <= y1; y++)
                    {
                        float v0 = y + 0.5f - a.y;
                        for (int x = x0; x <= x1; x++)
                        {
                            float u0 = x + 0.5f - a.x;
                            float beta = (u0*ac.y - v0*ac.x) * invArea;
                            float gamma = (ab.x*v0 - ab.y*u0) * invArea;
                            if (beta < -0.00001f || gamma < -0.00001f || beta + gamma > 1.00001f) continue;
                            int index = y * Size + x;
                            values[index] = Mathf.Max(values[index], a.z + ab.z*beta + ac.z*gamma);
                        }
                    }
                }
            }

            public Texture2D Save(string name)
            {
                string path = Folder + "/" + name + ".asset";
                var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                bool isNew = !texture;
                if (isNew) texture = new Texture2D(Size, Size, TextureFormat.RFloat, false, true);
                texture.name = name;
                texture.wrapMode = TextureWrapMode.Clamp;
                texture.filterMode = FilterMode.Point;
                texture.SetPixelData(values, 0);
                texture.Apply(false, false);
                if (isNew) AssetDatabase.CreateAsset(texture, path);
                else EditorUtility.SetDirty(texture);
                AssetDatabase.SaveAssetIfDirty(texture);
                return texture;
            }
        }
    }
}
