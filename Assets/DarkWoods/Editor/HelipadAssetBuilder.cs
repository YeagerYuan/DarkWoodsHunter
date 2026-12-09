using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    [InitializeOnLoad]
    public static class HelipadAssetBuilder
    {
        const string TargetPrefabDir = "Assets/DarkWoods/prefab";
        const string MeshDir = "Assets/DarkWoods/Game/Meshes/HelipadKit";
        const string MatDir = "Assets/DarkWoods/Game/Materials/Toon/HelipadKit";
        const string BuildingPrefabPath = TargetPrefabDir + "/停机坪大厦.prefab";
        const string HelicopterPrefabPath = TargetPrefabDir + "/直升机.prefab";
        const string ElevatorPrefabPath = TargetPrefabDir + "/升降梯.prefab";
        const string BuildVersionKey = "DarkWoods.HelipadKit.Version";
        const int CurrentBuildVersion = 2; // v2: 贯穿电梯井 + 大厦一楼外门 + 升降梯预制体

        static HelipadAssetBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                bool missing = !File.Exists(BuildingPrefabPath) || !File.Exists(HelicopterPrefabPath) || !File.Exists(ElevatorPrefabPath);
                bool outdated = EditorPrefs.GetInt(BuildVersionKey, 0) < CurrentBuildVersion;
                if (missing || outdated)
                {
                    BuildAll();
                    EditorPrefs.SetInt(BuildVersionKey, CurrentBuildVersion);
                }
            };
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        static Material MakeMat(string fileName, Color baseColor, float metallic = 0.2f, float smoothness = 0.45f,
            Color? emission = null, Color? rim = null, float rimStrength = 0.30f)
        {
            EnsureFolder(MatDir);
            string path = $"{MatDir}/{fileName}.mat";
            var shader = Shader.Find("DarkWoods/Toon Surface") ?? Shader.Find("Universal Render Pipeline/Lit");
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!mat)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", baseColor);
            mat.SetColor("_ShadowTint", new Color(0.45f, 0.49f, 0.64f, 1f));
            mat.SetFloat("_ShadowStep", 0.42f);
            mat.SetFloat("_ShadowFeather", 0.04f);
            mat.SetFloat("_MidBand", 0.35f);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            mat.SetColor("_SpecColor", Color.white);
            mat.SetFloat("_SpecStep", 0.86f);
            mat.SetColor("_RimColor", rim ?? new Color(0.76f, 0.88f, 1f, 1f));
            mat.SetFloat("_RimPower", 3.2f);
            mat.SetFloat("_RimStrength", rimStrength);
            mat.SetColor("_EmissionColor", emission ?? Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Mesh SaveMesh(Mesh mesh, string assetName)
        {
            EnsureFolder(MeshDir);
            string path = $"{MeshDir}/{assetName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        // Flat-shaded prism/loft builder with automatic outward-facing winding (Unity left-handed CW front face)
        static Mesh BuildFlatLoftMesh(string name, Vector3[] backRing, Vector3[] frontRing, bool capBack = true, bool capFront = true)
        {
            int n = backRing.Length;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            Vector3 centroid = Vector3.zero;
            for (int i = 0; i < n; i++) centroid += backRing[i] + frontRing[i];
            centroid /= Mathf.Max(1, n * 2);

            void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 triCenter = (a + b + c) / 3f;
                Vector3 normal = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(normal, triCenter - centroid) < 0f)
                {
                    (b, c) = (c, b);
                }
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0.5f, 1));
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                AddTri(a, b, c);
                AddTri(a, c, d);
            }

            for (int i = 0; i < n; i++)
            {
                int next = (i + 1) % n;
                AddQuad(backRing[i], backRing[next], frontRing[next], frontRing[i]);
            }

            if (capBack && n >= 3)
            {
                Vector3 center = Vector3.zero;
                for (int i = 0; i < n; i++) center += backRing[i];
                center /= n;
                for (int i = 0; i < n; i++)
                    AddTri(center, backRing[(i + 1) % n], backRing[i]);
            }
            if (capFront && n >= 3)
            {
                Vector3 center = Vector3.zero;
                for (int i = 0; i < n; i++) center += frontRing[i];
                center /= n;
                for (int i = 0; i < n; i++)
                    AddTri(center, frontRing[i], frontRing[(i + 1) % n]);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMesh(mesh, name);
        }

        static Mesh CreateOctagonPadMesh(float halfSize, float chamfer, float height)
        {
            float s = halfSize;
            float c = halfSize - chamfer;
            Vector3[] bottom =
            {
                new(-c, 0, -s), new(c, 0, -s), new(s, 0, -c), new(s, 0, c),
                new(c, 0, s), new(-c, 0, s), new(-s, 0, c), new(-s, 0, -c)
            };
            Vector3[] top = new Vector3[8];
            for (int i = 0; i < 8; i++) top[i] = bottom[i] + Vector3.up * height;
            return BuildFlatLoftMesh("HelipadOctagonDeck", bottom, top, true, true);
        }

        static Mesh CreateRingMesh(string name, float innerRadius, float outerRadius, float thickness, int segments = 36)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                int idx = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
                uvs.Add(Vector2.zero); uvs.Add(Vector2.right); uvs.Add(Vector2.one); uvs.Add(Vector2.up);
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
                tris.Add(idx); tris.Add(idx + 2); tris.Add(idx + 3);
            }

            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments;
                float a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 in0 = new(Mathf.Cos(a0) * innerRadius, thickness, Mathf.Sin(a0) * innerRadius);
                Vector3 out0 = new(Mathf.Cos(a0) * outerRadius, thickness, Mathf.Sin(a0) * outerRadius);
                Vector3 in1 = new(Mathf.Cos(a1) * innerRadius, thickness, Mathf.Sin(a1) * innerRadius);
                Vector3 out1 = new(Mathf.Cos(a1) * outerRadius, thickness, Mathf.Sin(a1) * outerRadius);
                AddQuad(in0, in1, out1, out0);
            }

            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return SaveMesh(mesh, name);
        }

        static Mesh CreateHeliNoseMesh()
        {
            Vector3[] back =
            {
                new(-0.98f, -0.58f, 0f),
                new( 0.98f, -0.58f, 0f),
                new( 1.08f, -0.10f, 0f),
                new( 0.92f,  0.55f, 0f),
                new( 0.56f,  0.84f, 0f),
                new(-0.56f,  0.84f, 0f),
                new(-0.92f,  0.55f, 0f),
                new(-1.08f, -0.10f, 0f),
            };
            Vector3[] front =
            {
                new(-0.46f, -0.44f, 1.85f),
                new( 0.46f, -0.44f, 1.85f),
                new( 0.55f, -0.14f, 1.95f),
                new( 0.42f,  0.08f, 1.72f),
                new( 0.24f,  0.16f, 1.48f),
                new(-0.24f,  0.16f, 1.48f),
                new(-0.42f,  0.08f, 1.72f),
                new(-0.55f, -0.14f, 1.95f),
            };
            return BuildFlatLoftMesh("HeliNoseCone", back, front, true, true);
        }

        static Mesh CreateHeliWindshieldMesh()
        {
            Vector3[] back =
            {
                new( 0.92f,  0.56f, 0.02f),
                new( 0.56f,  0.85f, 0.02f),
                new(-0.56f,  0.85f, 0.02f),
                new(-0.92f,  0.56f, 0.02f),
                new(-1.04f,  0.04f, 0.02f),
                new( 1.04f,  0.04f, 0.02f),
            };
            Vector3[] front =
            {
                new( 0.50f,  0.10f, 1.56f),
                new( 0.28f,  0.18f, 1.42f),
                new(-0.28f,  0.18f, 1.42f),
                new(-0.50f,  0.10f, 1.56f),
                new(-0.62f, -0.06f, 1.66f),
                new( 0.62f, -0.06f, 1.66f),
            };
            return BuildFlatLoftMesh("HeliWindshield", back, front, false, true);
        }

        static Mesh CreateHeliTailBoomMesh()
        {
            Vector3[] front =
            {
                new(-0.68f, -0.35f, 0f),
                new( 0.68f, -0.35f, 0f),
                new( 0.60f,  0.55f, 0f),
                new(-0.60f,  0.55f, 0f),
            };
            Vector3[] rear =
            {
                new(-0.18f,  0.14f, -4.65f),
                new( 0.18f,  0.14f, -4.65f),
                new( 0.16f,  0.52f, -4.65f),
                new(-0.16f,  0.52f, -4.65f),
            };
            return BuildFlatLoftMesh("HeliTailBoom", rear, front, true, true);
        }

        static Mesh CreateHeliTailFinMesh()
        {
            Vector3[] left =
            {
                new(-0.09f, -0.15f,  0.42f),
                new(-0.09f, -0.15f, -0.35f),
                new(-0.05f,  1.45f, -0.95f),
                new(-0.05f,  1.45f, -0.25f),
            };
            Vector3[] right = new Vector3[4];
            for (int i = 0; i < 4; i++) right[i] = new Vector3(-left[i].x, left[i].y, left[i].z);
            return BuildFlatLoftMesh("HeliTailFin", left, right, true, true);
        }

        static GameObject AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        // Helper: create a solid box defined by exact min/max bounds (zero overlap, exact cutout math)
        static GameObject AddBoundsBox(Transform parent, string name, Vector3 min, Vector3 max, Material mat, bool collider = true)
        {
            Vector3 size = max - min;
            Vector3 center = (min + max) * 0.5f;
            return AddBox(parent, name, center, size, Vector3.zero, mat, collider);
        }

        static GameObject AddCyl(Transform parent, string name, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool collider = false)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static GameObject AddMeshObj(Transform parent, string name, Mesh mesh, Vector3 pos, Vector3 euler, Vector3 scale, Material mat, bool addMeshCollider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (addMeshCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        static void BuildHelipadBuilding(
            Material concreteDark, Material concreteLight, Material glassDark, Material steelDark,
            Material padDeckMat, Material markYellow, Material markWhite, Material railMat,
            Material lampGreen, Material lampRed, Material lampCyan, Material ventMat)
        {
            EnsureFolder(TargetPrefabDir);
            var root = new GameObject("停机坪大厦");

            const float buildingH = 36.0f;
            const float roofSurfaceY = 36.04f;
            const float halfW = 11.0f;     // 大厦主体 [-11, +11]
            const float roofHalf = 12.2f;  // 天台外挑 [-12.2, +12.2]

            // 竖直贯穿电梯井净空：x ∈ [-9.6, -5.4], z ∈ [-9.6, -5.4]（4.2m × 4.2m，中心 (-7.5, -7.5)）
            const float shaftMinX = -9.6f;
            const float shaftMaxX = -5.4f;
            const float shaftMinZ = -9.6f;
            const float shaftMaxZ = -5.4f;
            const float shaftCenterX = -7.5f;
            const float shaftCenterZ = -7.5f;
            const float doorHeight = 3.4f;
            const float doorMinX = -9.3f;
            const float doorMaxX = -5.7f;

            // === 1. 大厦主体（精准留空竖直贯穿电梯井 + 一楼南侧入井门洞） ===
            var body = new GameObject("大厦主体");
            body.transform.SetParent(root.transform, false);

            // 东侧主楼块
            AddBoundsBox(body.transform, "主体_东侧", new Vector3(shaftMaxX, 0f, -halfW), new Vector3(halfW, buildingH, halfW), concreteDark, true);
            // 北侧主楼块
            AddBoundsBox(body.transform, "主体_北侧", new Vector3(-halfW, 0f, shaftMaxZ), new Vector3(shaftMaxX, buildingH, halfW), concreteDark, true);
            // 西侧井道外墙
            AddBoundsBox(body.transform, "主体_井道西墙", new Vector3(-halfW, 0f, -halfW), new Vector3(shaftMinX, buildingH, shaftMaxZ), concreteDark, true);
            // 南侧井道外墙（一楼门洞 y ∈ [0, 3.4], x ∈ [-9.3, -5.7] 完全打通）
            AddBoundsBox(body.transform, "主体_井道南墙上方", new Vector3(shaftMinX, doorHeight, -halfW), new Vector3(shaftMaxX, buildingH, shaftMinZ), concreteDark, true);
            AddBoundsBox(body.transform, "主体_门洞左柱", new Vector3(shaftMinX, 0f, -halfW), new Vector3(doorMinX, doorHeight, shaftMinZ), concreteLight, true);
            AddBoundsBox(body.transform, "主体_门洞右柱", new Vector3(doorMaxX, 0f, -halfW), new Vector3(shaftMaxX, doorHeight, shaftMinZ), concreteLight, true);

            // 井道底部平整地坪（仅在 y = -0.15..0，不抬高地面）
            AddBoundsBox(body.transform, "电梯井底地坪", new Vector3(shaftMinX, -0.20f, -halfW - 1.2f), new Vector3(shaftMaxX, 0f, shaftMaxZ), steelDark, true);

            // 外立面 7 层玻璃幕墙与楼层腰线（仅贴在四面外部，绝不穿过竖直井道）
            for (int f = 1; f <= 7; f++)
            {
                float fy = f * 4.5f;
                float gy = fy - 1.6f;
                // 东立面 (+X) & 西立面 (-X)
                AddBox(body.transform, $"玻璃幕墙东_{f}", new Vector3(halfW + 0.08f, gy, 0f), new Vector3(0.16f, 2.8f, halfW * 2f), Vector3.zero, glassDark);
                AddBox(body.transform, $"玻璃幕墙西_{f}", new Vector3(-halfW - 0.08f, gy, 0f), new Vector3(0.16f, 2.8f, halfW * 2f), Vector3.zero, glassDark);
                // 北立面 (+Z)
                AddBox(body.transform, $"玻璃幕墙北_{f}", new Vector3(0f, gy, halfW + 0.08f), new Vector3(halfW * 2f, 2.8f, 0.16f), Vector3.zero, glassDark);
                // 南立面 (-Z)：第 1 层避开一楼电梯大门门洞
                if (f == 1)
                {
                    AddBox(body.transform, "玻璃幕墙南_1东", new Vector3(2.8f, gy, -halfW - 0.08f), new Vector3(16.4f, 2.8f, 0.16f), Vector3.zero, glassDark);
                }
                else
                {
                    AddBox(body.transform, $"玻璃幕墙南_{f}", new Vector3(0f, gy, -halfW - 0.08f), new Vector3(halfW * 2f, 2.8f, 0.16f), Vector3.zero, glassDark);
                }

                // 四面楼层腰线
                AddBox(body.transform, $"腰线东_{f}", new Vector3(halfW + 0.22f, fy, 0f), new Vector3(0.44f, 0.42f, halfW * 2f + 0.5f), Vector3.zero, concreteLight);
                AddBox(body.transform, $"腰线西_{f}", new Vector3(-halfW - 0.22f, fy, 0f), new Vector3(0.44f, 0.42f, halfW * 2f + 0.5f), Vector3.zero, concreteLight);
                AddBox(body.transform, $"腰线北_{f}", new Vector3(0f, fy, halfW + 0.22f), new Vector3(halfW * 2f + 0.5f, 0.42f, 0.44f), Vector3.zero, concreteLight);
                AddBox(body.transform, $"腰线南_{f}", new Vector3(0f, fy, -halfW - 0.22f), new Vector3(halfW * 2f + 0.5f, 0.42f, 0.44f), Vector3.zero, concreteLight);
            }

            // 四角通天立柱
            foreach (int sx in new[] { -1, 1 })
                foreach (int sz in new[] { -1, 1 })
                    AddBox(body.transform, $"角柱_{sx}_{sz}", new Vector3(sx * halfW, buildingH * 0.5f, sz * halfW),
                        new Vector3(1.55f, buildingH + 0.2f, 1.55f), Vector3.zero, concreteLight);

            // 底部基座裙边（避开南面一楼电梯入口门洞）
            AddBoundsBox(body.transform, "基座_东", new Vector3(halfW, 0f, -halfW - 0.8f), new Vector3(halfW + 0.9f, 2.8f, halfW + 0.9f), steelDark, true);
            AddBoundsBox(body.transform, "基座_北", new Vector3(-halfW - 0.9f, 0f, halfW), new Vector3(halfW + 0.9f, 2.8f, halfW + 0.9f), steelDark, true);
            AddBoundsBox(body.transform, "基座_西", new Vector3(-halfW - 0.9f, 0f, -halfW - 0.9f), new Vector3(-halfW, 2.8f, halfW), steelDark, true);
            AddBoundsBox(body.transform, "基座_南东段", new Vector3(shaftMaxX, 0f, -halfW - 0.9f), new Vector3(halfW, 2.8f, -halfW), steelDark, true);
            AddBoundsBox(body.transform, "基座_南西段", new Vector3(-halfW, 0f, -halfW - 0.9f), new Vector3(shaftMinX, 2.8f, -halfW), steelDark, true);

            // === 2. 贯穿竖直电梯井内部导轨与分层高度灯带 ===
            var shaft = new GameObject("竖直电梯井道");
            shaft.transform.SetParent(root.transform, false);

            // 导轨紧贴井道西壁与北壁（不侵占 3.6m×3.6m 轿厢净空）
            AddBox(shaft.transform, "井道导轨西A", new Vector3(shaftMinX + 0.08f, buildingH * 0.5f, shaftCenterZ - 1.1f), new Vector3(0.14f, buildingH, 0.16f), Vector3.zero, steelDark);
            AddBox(shaft.transform, "井道导轨西B", new Vector3(shaftMinX + 0.08f, buildingH * 0.5f, shaftCenterZ + 1.1f), new Vector3(0.14f, buildingH, 0.16f), Vector3.zero, steelDark);
            AddBox(shaft.transform, "井道导轨北A", new Vector3(shaftCenterX - 1.1f, buildingH * 0.5f, shaftMaxZ - 0.08f), new Vector3(0.16f, buildingH, 0.14f), Vector3.zero, steelDark);
            AddBox(shaft.transform, "井道导轨北B", new Vector3(shaftCenterX + 1.1f, buildingH * 0.5f, shaftMaxZ - 0.08f), new Vector3(0.16f, buildingH, 0.14f), Vector3.zero, steelDark);

            // 每隔 6 米一圈科幻青蓝井道指示灯条（上升速度感）
            for (float ly = 6f; ly <= 32f; ly += 6f)
            {
                AddBox(shaft.transform, $"井道灯带西_{ly}", new Vector3(shaftMinX + 0.04f, ly, shaftCenterZ), new Vector3(0.06f, 0.14f, 3.6f), Vector3.zero, lampCyan);
                AddBox(shaft.transform, $"井道灯带北_{ly}", new Vector3(shaftCenterX, ly, shaftMaxZ - 0.04f), new Vector3(3.6f, 0.14f, 0.06f), Vector3.zero, lampCyan);
                AddBox(shaft.transform, $"井道灯带东_{ly}", new Vector3(shaftMaxX - 0.04f, ly, shaftCenterZ), new Vector3(0.06f, 0.14f, 3.6f), Vector3.zero, lampCyan);
                AddBox(shaft.transform, $"井道灯带南_{ly}", new Vector3(shaftCenterX, ly, shaftMinZ + 0.04f), new Vector3(3.6f, 0.14f, 0.06f), Vector3.zero, lampCyan);
            }

            // 标记升降梯对齐安装点（将 升降梯.prefab 拖入此处局部坐标归零即可严丝合缝）
            var mountMarker = new GameObject("升降梯安装位");
            mountMarker.transform.SetParent(shaft.transform, false);
            mountMarker.transform.localPosition = new Vector3(shaftCenterX, 0f, shaftCenterZ);

            // === 3. 大厦外部一楼电梯通道入口大门（直接连通竖直通道，配可开关双扇门） ===
            var exteriorDoor = new GameObject("大厦一楼电梯外门");
            exteriorDoor.transform.SetParent(root.transform, false);
            exteriorDoor.transform.localPosition = new Vector3(shaftCenterX, 0f, -halfW - 0.25f);
            // 门厅外框与防雨顶棚
            AddBox(exteriorDoor.transform, "门厅左框", new Vector3(-1.95f, 1.8f, -0.35f), new Vector3(0.42f, 3.6f, 1.2f), Vector3.zero, concreteLight, true);
            AddBox(exteriorDoor.transform, "门厅右框", new Vector3( 1.95f, 1.8f, -0.35f), new Vector3(0.42f, 3.6f, 1.2f), Vector3.zero, concreteLight, true);
            AddBox(exteriorDoor.transform, "门厅顶棚", new Vector3(0f, 3.65f, -0.65f), new Vector3(4.6f, 0.34f, 2.0f), Vector3.zero, steelDark, true);
            AddBox(exteriorDoor.transform, "入口指示灯条", new Vector3(0f, 3.42f, -1.58f), new Vector3(2.8f, 0.16f, 0.12f), Vector3.zero, lampGreen);
            // 内置可按 F 交互的普通双扇门（需要更换为颜色门/怪物门时直接删掉此子物体即可）
            var doorUnit = new GameObject("入口双扇门");
            doorUnit.transform.SetParent(exteriorDoor.transform, false);
            doorUnit.transform.localPosition = new Vector3(0f, 0f, -0.15f);
            var passage = doorUnit.AddComponent<PassageDoor>();
            var leftLeaf = AddBox(doorUnit.transform, "左门扇", new Vector3(-0.88f, 1.55f, 0f), new Vector3(1.74f, 3.1f, 0.22f), Vector3.zero, steelDark, true);
            var rightLeaf = AddBox(doorUnit.transform, "右门扇", new Vector3( 0.88f, 1.55f, 0f), new Vector3(1.74f, 3.1f, 0.22f), Vector3.zero, steelDark, true);
            AddBox(leftLeaf.transform, "左门警示纹", new Vector3(0.32f, 0f, -0.52f), new Vector3(0.12f, 0.72f, 0.08f), Vector3.zero, markYellow);
            AddBox(rightLeaf.transform, "右门警示纹", new Vector3(-0.32f, 0f, -0.52f), new Vector3(0.12f, 0.72f, 0.08f), Vector3.zero, markYellow);
            passage.左扇 = leftLeaf.transform;
            passage.右扇 = rightLeaf.transform;
            passage.单扇行程 = 1.68f;

            // === 4. 大厦天台地板（精准镂空竖直井道，零封顶挡路） ===
            var roof = new GameObject("大厦天台");
            roof.transform.SetParent(root.transform, false);

            // 天台顶板 (y ∈ [35.34, 36.04]) 4 块实体完美避开井道
            AddBoundsBox(roof.transform, "天台地板_东", new Vector3(shaftMaxX, 35.34f, -roofHalf), new Vector3(roofHalf, roofSurfaceY, roofHalf), concreteDark, true);
            AddBoundsBox(roof.transform, "天台地板_北", new Vector3(-roofHalf, 35.34f, shaftMaxZ), new Vector3(shaftMaxX, roofSurfaceY, roofHalf), concreteDark, true);
            AddBoundsBox(roof.transform, "天台地板_西", new Vector3(-roofHalf, 35.34f, -roofHalf), new Vector3(shaftMinX, roofSurfaceY, shaftMaxZ), concreteDark, true);
            AddBoundsBox(roof.transform, "天台地板_南", new Vector3(shaftMinX, 35.34f, -roofHalf), new Vector3(shaftMaxX, roofSurfaceY, shaftMinZ), concreteDark, true);

            // 外挑檐口浅色装饰边框
            AddBox(roof.transform, "檐口边_北", new Vector3(0f, 35.68f, roofHalf + 0.06f), new Vector3(roofHalf * 2f + 0.2f, 0.72f, 0.24f), Vector3.zero, concreteLight);
            AddBox(roof.transform, "檐口边_南", new Vector3(0f, 35.68f, -roofHalf - 0.06f), new Vector3(roofHalf * 2f + 0.2f, 0.72f, 0.24f), Vector3.zero, concreteLight);
            AddBox(roof.transform, "檐口边_东", new Vector3(roofHalf + 0.06f, 35.68f, 0f), new Vector3(0.24f, 0.72f, roofHalf * 2f + 0.2f), Vector3.zero, concreteLight);
            AddBox(roof.transform, "檐口边_西", new Vector3(-roofHalf - 0.06f, 35.68f, 0f), new Vector3(0.24f, 0.72f, roofHalf * 2f + 0.2f), Vector3.zero, concreteLight);

            // 天台四周低矮女儿墙 + 工业防坠金属护栏
            void BuildRailingSegment(string segName, Vector3 a, Vector3 b)
            {
                Vector3 mid = (a + b) * 0.5f;
                Vector3 diff = b - a;
                float len = diff.magnitude;
                float yaw = Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg;
                var seg = new GameObject(segName);
                seg.transform.SetParent(roof.transform, false);
                seg.transform.localPosition = mid;
                seg.transform.localEulerAngles = new Vector3(0, yaw, 0);

                AddBox(seg.transform, "女儿墙基座", new Vector3(0, 0.22f, 0), new Vector3(0.32f, 0.44f, len), Vector3.zero, concreteLight, true);
                AddBox(seg.transform, "顶栏杆", new Vector3(0, 1.15f, 0), new Vector3(0.09f, 0.08f, len), Vector3.zero, railMat, true);
                AddBox(seg.transform, "中栏杆", new Vector3(0, 0.78f, 0), new Vector3(0.06f, 0.06f, len), Vector3.zero, railMat);
                int posts = Mathf.Max(2, Mathf.RoundToInt(len / 2.6f) + 1);
                for (int i = 0; i < posts; i++)
                {
                    float z = Mathf.Lerp(-len * 0.5f + 0.12f, len * 0.5f - 0.12f, i / (float)(posts - 1));
                    AddBox(seg.transform, $"立柱_{i}", new Vector3(0, 0.78f, z), new Vector3(0.08f, 0.76f, 0.08f), Vector3.zero, railMat);
                }
            }

            float e = 11.85f;
            BuildRailingSegment("北侧护栏", new Vector3(-e, roofSurfaceY, e), new Vector3(e, roofSurfaceY, e));
            BuildRailingSegment("东侧护栏", new Vector3(e, roofSurfaceY, -e), new Vector3(e, roofSurfaceY, e));
            BuildRailingSegment("西侧护栏", new Vector3(-e, roofSurfaceY, -e), new Vector3(-e, roofSurfaceY, e));
            BuildRailingSegment("南侧护栏左", new Vector3(-e, roofSurfaceY, -e), new Vector3(-2.6f, roofSurfaceY, -e));
            BuildRailingSegment("南侧护栏右", new Vector3(2.6f, roofSurfaceY, -e), new Vector3(e, roofSurfaceY, -e));

            // === 5. 核心建模：抬升式楼顶停机坪 ===
            var pad = new GameObject("楼顶停机坪");
            pad.transform.SetParent(roof.transform, false);
            pad.transform.localPosition = new Vector3(1.1f, roofSurfaceY, 1.4f);

            const float padHalf = 7.2f;
            const float padHeight = 0.36f;
            var octMesh = CreateOctagonPadMesh(padHalf, 2.1f, padHeight);
            AddMeshObj(pad.transform, "停机坪八角甲板", octMesh, Vector3.zero, Vector3.zero, Vector3.one, padDeckMat, true);

            AddBox(pad.transform, "甲板钢梁X", new Vector3(0, padHeight * 0.45f, 0), new Vector3(padHalf * 1.82f, padHeight * 0.9f, 0.55f), Vector3.zero, steelDark);
            AddBox(pad.transform, "甲板钢梁Z", new Vector3(0, padHeight * 0.45f, 0), new Vector3(0.55f, padHeight * 0.9f, padHalf * 1.82f), Vector3.zero, steelDark);

            // 南侧与西侧登坪缓坡斜道（西侧正对电梯顶楼出口！）
            AddBox(pad.transform, "南侧登坪斜坡", new Vector3(0, padHeight * 0.42f, -padHalf - 0.85f), new Vector3(4.2f, 0.16f, 1.9f), new Vector3(-11.5f, 0, 0), steelDark, true);
            AddBox(pad.transform, "西侧登坪斜坡", new Vector3(-padHalf - 0.85f, padHeight * 0.42f, 0), new Vector3(1.9f, 0.16f, 3.8f), new Vector3(0, 0, 11.5f), steelDark, true);

            float markY = padHeight + 0.015f;
            var outerRing = CreateRingMesh("HelipadOuterRing", 5.05f, 5.55f, 0.02f, 36);
            var innerRing = CreateRingMesh("HelipadInnerRing", 4.48f, 4.65f, 0.02f, 36);
            AddMeshObj(pad.transform, "黄色警示外环", outerRing, new Vector3(0, markY, 0), Vector3.zero, Vector3.one, markYellow);
            AddMeshObj(pad.transform, "白色辅助内环", innerRing, new Vector3(0, markY, 0), Vector3.zero, Vector3.one, markWhite);

            AddBox(pad.transform, "H标志左竖", new Vector3(-1.42f, markY + 0.01f, 0), new Vector3(0.70f, 0.025f, 4.65f), Vector3.zero, markYellow);
            AddBox(pad.transform, "H标志右竖", new Vector3( 1.42f, markY + 0.01f, 0), new Vector3(0.70f, 0.025f, 4.65f), Vector3.zero, markYellow);
            AddBox(pad.transform, "H标志横梁", new Vector3( 0.00f, markY + 0.01f, 0), new Vector3(2.55f, 0.025f, 0.70f), Vector3.zero, markYellow);

            float lightDist = padHalf - 0.45f;
            for (int i = 0; i < 8; i++)
            {
                float ang = (i * 45f + 22.5f) * Mathf.Deg2Rad;
                Vector3 lp = new(Mathf.Cos(ang) * lightDist, padHeight, Mathf.Sin(ang) * lightDist);
                AddCyl(pad.transform, $"助航灯座_{i}", lp + Vector3.up * 0.08f, new Vector3(0.32f, 0.08f, 0.32f), Vector3.zero, steelDark);
                AddCyl(pad.transform, $"助航灯_{i}", lp + Vector3.up * 0.21f, new Vector3(0.18f, 0.08f, 0.18f), Vector3.zero, lampGreen);
            }

            foreach (int side in new[] { -1, 1 })
            {
                AddBox(pad.transform, $"坪边警示墩N_{side}", new Vector3(side * 2.7f, padHeight + 0.14f, padHalf - 0.15f), new Vector3(2.1f, 0.24f, 0.22f), Vector3.zero, markYellow);
                AddBox(pad.transform, $"坪边警示墩E_{side}", new Vector3(padHalf - 0.15f, padHeight + 0.14f, side * 2.7f), new Vector3(0.22f, 0.24f, 2.1f), Vector3.zero, markYellow);
            }

            // === 6. 顶楼电梯井出口小屋（底部与井道完全打通，东面敞开直面停机坪） ===
            var props = new GameObject("天台设施与掩体");
            props.transform.SetParent(roof.transform, false);

            var penthouse = new GameObject("天台电梯井出口");
            penthouse.transform.SetParent(props.transform, false);
            penthouse.transform.localPosition = new Vector3(shaftCenterX, roofSurfaceY, shaftCenterZ);
            const float phH = 3.7f;
            // 西墙、南墙、北墙（紧贴井道外缘 ±2.1m 外侧，完全不侵入井道净空）
            AddBoundsBox(penthouse.transform, "出口_西墙", new Vector3(-2.45f, 0f, -2.45f), new Vector3(-2.10f, phH, 2.45f), concreteLight, true);
            AddBoundsBox(penthouse.transform, "出口_南墙", new Vector3(-2.10f, 0f, -2.45f), new Vector3( 2.45f, phH, -2.10f), concreteLight, true);
            AddBoundsBox(penthouse.transform, "出口_北墙", new Vector3(-2.10f, 0f,  2.10f), new Vector3( 2.45f, phH,  2.45f), concreteLight, true);
            // 东墙上方门楣（下方 3.05m 高度 × 3.8m 宽度完全敞开直通停机坪！）
            AddBoundsBox(penthouse.transform, "出口_东门楣", new Vector3(2.10f, 3.05f, -2.10f), new Vector3(2.45f, phH, 2.10f), concreteLight, true);
            AddBoundsBox(penthouse.transform, "出口_顶棚", new Vector3(-2.65f, phH, -2.65f), new Vector3(2.85f, phH + 0.30f, 2.65f), steelDark, true);
            // 东出口雨棚与高亮绿色出口灯
            AddBox(penthouse.transform, "出口雨棚", new Vector3(2.95f, 3.12f, 0f), new Vector3(1.1f, 0.14f, 4.2f), Vector3.zero, railMat);
            AddBox(penthouse.transform, "出口指示灯", new Vector3(2.50f, 3.28f, 0f), new Vector3(0.12f, 0.16f, 2.4f), Vector3.zero, lampGreen);

            // 通讯信号塔（东北角）
            var antenna = new GameObject("通讯信号塔");
            antenna.transform.SetParent(props.transform, false);
            antenna.transform.localPosition = new Vector3(9.9f, roofSurfaceY, 9.9f);
            AddBox(antenna.transform, "塔基", new Vector3(0, 0.4f, 0), new Vector3(1.5f, 0.8f, 1.5f), Vector3.zero, steelDark, true);
            AddCyl(antenna.transform, "主塔杆", new Vector3(0, 3.8f, 0), new Vector3(0.24f, 3.2f, 0.24f), Vector3.zero, railMat, true);
            AddCyl(antenna.transform, "避雷针", new Vector3(0, 7.6f, 0), new Vector3(0.08f, 1.2f, 0.08f), Vector3.zero, railMat);
            AddBox(antenna.transform, "微波横臂", new Vector3(0, 5.4f, 0), new Vector3(2.2f, 0.14f, 0.14f), Vector3.zero, railMat);
            AddCyl(antenna.transform, "雷达接收盘", new Vector3(-0.95f, 5.4f, -0.25f), new Vector3(0.85f, 0.08f, 0.85f), new Vector3(72, 20, 0), concreteLight);
            AddBox(antenna.transform, "航空障碍红灯", new Vector3(0, 8.85f, 0), new Vector3(0.26f, 0.26f, 0.26f), Vector3.zero, lampRed);

            // 空调冷却机组掩体（东南角）
            var hvac = new GameObject("屋顶冷却机组");
            hvac.transform.SetParent(props.transform, false);
            hvac.transform.localPosition = new Vector3(8.2f, roofSurfaceY, -8.5f);
            AddBox(hvac.transform, "主机A", new Vector3(0, 0.85f, 0), new Vector3(3.2f, 1.7f, 1.9f), Vector3.zero, ventMat, true);
            AddBox(hvac.transform, "主机B", new Vector3(-3.8f, 0.72f, 0.2f), new Vector3(2.4f, 1.44f, 1.6f), Vector3.zero, ventMat, true);
            AddCyl(hvac.transform, "散热风扇A1", new Vector3(-0.75f, 1.74f, 0), new Vector3(1.1f, 0.06f, 1.1f), Vector3.zero, steelDark);
            AddCyl(hvac.transform, "散热风扇A2", new Vector3( 0.75f, 1.74f, 0), new Vector3(1.1f, 0.06f, 1.1f), Vector3.zero, steelDark);
            AddBox(hvac.transform, "排风管道", new Vector3(-1.9f, 0.65f, 0.1f), new Vector3(1.8f, 0.48f, 0.48f), Vector3.zero, railMat);

            // 风向标杆（西北角）
            var wind = new GameObject("停机坪风向标");
            wind.transform.SetParent(props.transform, false);
            wind.transform.localPosition = new Vector3(-9.9f, roofSurfaceY, 9.6f);
            AddCyl(wind.transform, "风标杆", new Vector3(0, 1.8f, 0), new Vector3(0.11f, 1.8f, 0.11f), Vector3.zero, railMat, true);
            AddCyl(wind.transform, "风向袋", new Vector3(0.65f, 3.35f, 0), new Vector3(0.38f, 0.65f, 0.38f), new Vector3(0, 0, 78), markYellow);

            PrefabUtility.SaveAsPrefabAsset(root, BuildingPrefabPath);
            Object.DestroyImmediate(root);
        }

        static void BuildElevator(Material deckMat, Material steelDark, Material railMat, Material markYellow, Material lampGreen)
        {
            EnsureFolder(TargetPrefabDir);
            var root = new GameObject("升降梯");
            var elev = root.AddComponent<Elevator>();
            // 平台厚 0.34m：一楼平地 y=0 可直接迈上，上升 35.70m 后顶面恰好 36.04m 与大厦天台齐平
            elev.上升高度 = 35.70f;
            elev.上升速度 = 6.5f;
            elev.下降速度 = 6.5f;
            elev.踏上自动上升 = true;
            elev.平台尺寸 = new Vector3(3.6f, 0.34f, 3.6f);

            var platform = new GameObject("移动平台");
            platform.transform.SetParent(root.transform, false);
            elev.移动平台 = platform.transform;

            // 主承载底板（顶面在 local y = 0.34m，底面在 y = 0）
            AddBox(platform.transform, "载人钢板", new Vector3(0f, 0.17f, 0f), new Vector3(3.6f, 0.34f, 3.6f), Vector3.zero, deckMat, true);
            // 平台边缘四条黄色防踩警示条
            AddBox(platform.transform, "警示边_北", new Vector3(0f, 0.345f,  1.68f), new Vector3(3.52f, 0.02f, 0.18f), Vector3.zero, markYellow);
            AddBox(platform.transform, "警示边_南", new Vector3(0f, 0.345f, -1.68f), new Vector3(3.52f, 0.02f, 0.18f), Vector3.zero, markYellow);
            AddBox(platform.transform, "警示边_东", new Vector3( 1.68f, 0.345f, 0f), new Vector3(0.18f, 0.02f, 3.18f), Vector3.zero, markYellow);
            AddBox(platform.transform, "警示边_西", new Vector3(-1.68f, 0.345f, 0f), new Vector3(0.18f, 0.02f, 3.18f), Vector3.zero, markYellow);

            // 双向敞开设计：-Z（南侧一楼进门）与 +X（东侧顶楼停机坪出口）完全敞开，-X（西）与 +Z（北）安装护栏与状态灯柱
            // 西侧护栏
            AddBox(platform.transform, "西护栏顶杆", new Vector3(-1.72f, 1.24f, 0f), new Vector3(0.08f, 0.08f, 3.52f), Vector3.zero, railMat, true);
            AddBox(platform.transform, "西护栏中杆", new Vector3(-1.72f, 0.82f, 0f), new Vector3(0.06f, 0.06f, 3.52f), Vector3.zero, railMat);
            // 北侧护栏
            AddBox(platform.transform, "北护栏顶杆", new Vector3(0f, 1.24f, 1.72f), new Vector3(3.52f, 0.08f, 0.08f), Vector3.zero, railMat, true);
            AddBox(platform.transform, "北护栏中杆", new Vector3(0f, 0.82f, 1.72f), new Vector3(3.52f, 0.06f, 0.06f), Vector3.zero, railMat);
            // 立柱与导靴
            Vector3[] posts = { new(-1.72f, 0.82f, -1.72f), new(-1.72f, 0.82f, 0f), new(-1.72f, 0.82f, 1.72f), new(0f, 0.82f, 1.72f), new(1.72f, 0.82f, 1.72f) };
            for (int i = 0; i < posts.Length; i++)
                AddBox(platform.transform, $"护栏立柱_{i}", posts[i], new Vector3(0.10f, 0.96f, 0.10f), Vector3.zero, steelDark);

            // 西北角竖立机械立柱 + 运行状态灯（绿=待命，黄=运行中）
            AddBox(platform.transform, "状态灯立柱", new Vector3(-1.66f, 1.35f, 1.66f), new Vector3(0.24f, 2.05f, 0.24f), Vector3.zero, steelDark);
            var lamp = AddBox(platform.transform, "升降梯状态灯", new Vector3(-1.66f, 2.48f, 1.66f), new Vector3(0.28f, 0.22f, 0.28f), Vector3.zero, lampGreen);
            elev.状态灯 = lamp.GetComponent<Renderer>();

            PrefabUtility.SaveAsPrefabAsset(root, ElevatorPrefabPath);
            Object.DestroyImmediate(root);
        }

        static void BuildHelicopter(
            Material hullDark, Material hullAccent, Material glassMat, Material steelDark,
            Material bladeMat, Material bladeTipYellow, Material lampRed, Material lampGreen, Material headlightMat)
        {
            EnsureFolder(TargetPrefabDir);
            var root = new GameObject("直升机");
            var rotorCtrl = root.AddComponent<HelicopterRotor>();
            rotorCtrl.启动旋翼 = false;

            var fuselage = new GameObject("机身主体");
            fuselage.transform.SetParent(root.transform, false);
            fuselage.transform.localPosition = new Vector3(0f, 1.48f, 0.35f);

            AddBox(fuselage.transform, "中段机舱", new Vector3(0f, 0.12f, -0.35f), new Vector3(2.14f, 1.44f, 3.15f), Vector3.zero, hullDark, true);
            foreach (int s in new[] { -1, 1 })
            {
                AddBox(fuselage.transform, $"机身警示带_{s}", new Vector3(s * 1.08f, -0.22f, -0.35f), new Vector3(0.05f, 0.22f, 3.12f), Vector3.zero, hullAccent);
                AddBox(fuselage.transform, $"侧舱门框_{s}", new Vector3(s * 1.07f, 0.14f, -0.45f), new Vector3(0.06f, 1.15f, 1.45f), Vector3.zero, steelDark);
                AddBox(fuselage.transform, $"侧舱玻璃_{s}", new Vector3(s * 1.09f, 0.34f, -0.45f), new Vector3(0.04f, 0.56f, 1.12f), Vector3.zero, glassMat);
                AddBox(fuselage.transform, $"登机踏板_{s}", new Vector3(s * 1.16f, -0.58f, -0.45f), new Vector3(0.28f, 0.06f, 1.35f), Vector3.zero, steelDark, true);
                AddBox(fuselage.transform, s < 0 ? "左侧红航行灯" : "右侧绿航行灯",
                    new Vector3(s * 1.12f, -0.08f, 0.95f), new Vector3(0.10f, 0.10f, 0.18f), Vector3.zero, s < 0 ? lampRed : lampGreen);
            }

            var noseMesh = CreateHeliNoseMesh();
            var windMesh = CreateHeliWindshieldMesh();
            AddMeshObj(fuselage.transform, "流线机头", noseMesh, new Vector3(0, 0.0f, 1.22f), Vector3.zero, Vector3.one, hullDark, true);
            AddMeshObj(fuselage.transform, "座舱风挡玻璃", windMesh, new Vector3(0, 0.03f, 1.24f), Vector3.zero, Vector3.one, glassMat);
            AddBox(fuselage.transform, "机头警示鼻锥", new Vector3(0, -0.22f, 3.14f), new Vector3(0.84f, 0.20f, 0.18f), Vector3.zero, hullAccent);
            AddCyl(fuselage.transform, "机头探照灯", new Vector3(0, -0.42f, 2.95f), new Vector3(0.26f, 0.08f, 0.26f), new Vector3(82, 0, 0), headlightMat);

            AddBox(fuselage.transform, "顶部引擎舱", new Vector3(0, 1.02f, -0.45f), new Vector3(1.38f, 0.54f, 2.55f), Vector3.zero, steelDark, true);
            AddBox(fuselage.transform, "引擎橘色装饰条", new Vector3(0, 1.04f, -0.45f), new Vector3(1.42f, 0.12f, 2.2f), Vector3.zero, hullAccent);
            foreach (int s in new[] { -1, 1 })
            {
                AddCyl(fuselage.transform, $"进气口_{s}", new Vector3(s * 0.45f, 1.05f, 0.85f), new Vector3(0.34f, 0.22f, 0.34f), new Vector3(90, 0, 0), hullDark);
                AddCyl(fuselage.transform, $"排气管_{s}", new Vector3(s * 0.44f, 1.02f, -1.85f), new Vector3(0.26f, 0.34f, 0.26f), new Vector3(90, s * 14f, 0), steelDark);
            }

            var boomMesh = CreateHeliTailBoomMesh();
            var finMesh = CreateHeliTailFinMesh();
            AddMeshObj(fuselage.transform, "锥形尾梁", boomMesh, new Vector3(0, 0.18f, -1.90f), Vector3.zero, Vector3.one, hullDark, true);
            AddBox(fuselage.transform, "尾梁警示环", new Vector3(0, 0.46f, -5.2f), new Vector3(0.56f, 0.46f, 0.35f), Vector3.zero, hullAccent);
            AddBox(fuselage.transform, "水平尾翼", new Vector3(0, 0.48f, -5.35f), new Vector3(2.35f, 0.08f, 0.52f), Vector3.zero, hullDark);
            foreach (int s in new[] { -1, 1 })
                AddBox(fuselage.transform, $"水平翼端板_{s}", new Vector3(s * 1.18f, 0.48f, -5.35f), new Vector3(0.06f, 0.42f, 0.56f), Vector3.zero, hullAccent);
            AddMeshObj(fuselage.transform, "垂直尾鳍", finMesh, new Vector3(0, 0.44f, -6.35f), Vector3.zero, Vector3.one, hullDark);
            var topBeacon = AddBox(fuselage.transform, "尾鳍防撞灯", new Vector3(0, 1.96f, -6.95f), new Vector3(0.16f, 0.16f, 0.20f), Vector3.zero, lampRed);
            rotorCtrl.顶部防撞灯 = topBeacon.GetComponent<Renderer>();

            var skids = new GameObject("滑橇起落架");
            skids.transform.SetParent(root.transform, false);
            foreach (int s in new[] { -1, 1 })
            {
                float sx = s * 1.22f;
                AddCyl(skids.transform, $"主滑橇_{s}", new Vector3(sx, 0.09f, 0.25f), new Vector3(0.16f, 2.35f, 0.16f), new Vector3(90, 0, 0), steelDark, true);
                AddCyl(skids.transform, $"滑橇翘头_{s}", new Vector3(sx, 0.24f, 2.75f), new Vector3(0.15f, 0.38f, 0.15f), new Vector3(60, 0, 0), steelDark);
                AddCyl(skids.transform, $"前支柱_{s}", new Vector3(s * 0.98f, 0.54f, 1.15f), new Vector3(0.11f, 0.56f, 0.11f), new Vector3(0, 0, s * 26f), steelDark);
                AddCyl(skids.transform, $"后支柱_{s}", new Vector3(s * 0.98f, 0.54f, -0.75f), new Vector3(0.11f, 0.56f, 0.11f), new Vector3(0, 0, s * 26f), steelDark);
            }

            var mainRotor = new GameObject("MainRotor");
            mainRotor.transform.SetParent(root.transform, false);
            mainRotor.transform.localPosition = new Vector3(0f, 3.04f, 0.05f);
            AddCyl(mainRotor.transform, "主旋翼轴", new Vector3(0, -0.18f, 0), new Vector3(0.24f, 0.22f, 0.24f), Vector3.zero, steelDark);
            AddCyl(mainRotor.transform, "桨毂盖帽", new Vector3(0, 0.06f, 0), new Vector3(0.56f, 0.14f, 0.56f), Vector3.zero, hullAccent);
            for (int i = 0; i < 4; i++)
            {
                var holder = new GameObject($"主桨叶组_{i}");
                holder.transform.SetParent(mainRotor.transform, false);
                holder.transform.localEulerAngles = new Vector3(0, i * 90f, 0);
                AddBox(holder.transform, "桨叶柄", new Vector3(0, 0.03f, 0.55f), new Vector3(0.14f, 0.07f, 0.65f), Vector3.zero, steelDark);
                AddBox(holder.transform, "主桨叶", new Vector3(0, 0.03f, 2.55f), new Vector3(0.32f, 0.035f, 3.85f), new Vector3(0, 0, 4f), bladeMat);
                AddBox(holder.transform, "桨尖警示条", new Vector3(0, 0.035f, 4.42f), new Vector3(0.33f, 0.04f, 0.38f), new Vector3(0, 0, 4f), bladeTipYellow);
            }
            rotorCtrl.主旋翼 = mainRotor.transform;

            var tailRotor = new GameObject("TailRotor");
            tailRotor.transform.SetParent(root.transform, false);
            tailRotor.transform.localPosition = new Vector3(-0.24f, 2.38f, -6.28f);
            AddCyl(tailRotor.transform, "尾桨轴", new Vector3(0.10f, 0, 0), new Vector3(0.16f, 0.12f, 0.16f), new Vector3(0, 0, 90), steelDark);
            AddBox(tailRotor.transform, "尾桨叶A", Vector3.zero, new Vector3(0.03f, 1.72f, 0.14f), Vector3.zero, bladeMat);
            AddBox(tailRotor.transform, "尾桨叶B", Vector3.zero, new Vector3(0.03f, 0.14f, 1.72f), Vector3.zero, bladeMat);
            AddBox(tailRotor.transform, "尾桨毂", Vector3.zero, new Vector3(0.10f, 0.24f, 0.24f), Vector3.zero, hullAccent);
            rotorCtrl.尾桨 = tailRotor.transform;

            PrefabUtility.SaveAsPrefabAsset(root, HelicopterPrefabPath);
            Object.DestroyImmediate(root);
        }

        [MenuItem("工具/关卡资产/生成停机坪大厦、直升机与升降梯预制体", false, 53)]
        public static void BuildAll()
        {
            var concreteDark = MakeMat("M_ToonBuildingDark", new Color(0.20f, 0.23f, 0.28f), 0.15f, 0.30f);
            var concreteLight = MakeMat("M_ToonBuildingLight", new Color(0.46f, 0.50f, 0.57f), 0.12f, 0.32f);
            var glassDark = MakeMat("M_ToonBuildingGlass", new Color(0.12f, 0.22f, 0.34f), 0.72f, 0.88f,
                rim: new Color(0.65f, 0.88f, 1f, 1f), rimStrength: 0.55f);
            var steelDark = MakeMat("M_ToonHeliSteel", new Color(0.15f, 0.17f, 0.21f), 0.58f, 0.58f);
            var padDeckMat = MakeMat("M_ToonHelipadDeck", new Color(0.24f, 0.27f, 0.31f), 0.22f, 0.38f);
            var markYellow = MakeMat("M_ToonHelipadYellow", new Color(0.96f, 0.74f, 0.12f), 0.12f, 0.45f,
                emission: new Color(0.28f, 0.20f, 0.02f));
            var markWhite = MakeMat("M_ToonHelipadWhite", new Color(0.90f, 0.93f, 0.96f), 0.08f, 0.42f);
            var railMat = MakeMat("M_ToonHelipadRail", new Color(0.56f, 0.61f, 0.68f), 0.65f, 0.68f);
            var ventMat = MakeMat("M_ToonRoofVent", new Color(0.36f, 0.40f, 0.46f), 0.35f, 0.48f);

            var lampGreen = MakeMat("M_ToonNavGreen", new Color(0.15f, 0.96f, 0.45f), 0.1f, 0.8f,
                emission: new Color(0.35f, 2.2f, 0.95f));
            var lampRed = MakeMat("M_ToonNavRed", new Color(1.0f, 0.14f, 0.08f), 0.1f, 0.8f,
                emission: new Color(2.4f, 0.24f, 0.12f));
            var lampCyan = MakeMat("M_ToonShaftCyan", new Color(0.14f, 0.78f, 1.0f), 0.1f, 0.8f,
                emission: new Color(0.28f, 1.65f, 2.3f));
            var headlightMat = MakeMat("M_ToonHeliSearchlight", Color.white, 0.1f, 0.9f,
                emission: new Color(2.6f, 2.5f, 2.1f));

            var heliHull = MakeMat("M_ToonHeliHull", new Color(0.23f, 0.27f, 0.33f), 0.42f, 0.58f);
            var heliAccent = MakeMat("M_ToonHeliAccent", new Color(0.92f, 0.36f, 0.10f), 0.25f, 0.55f);
            var heliGlass = MakeMat("M_ToonHeliGlass", new Color(0.08f, 0.24f, 0.38f), 0.78f, 0.92f,
                rim: new Color(0.75f, 0.94f, 1f, 1f), rimStrength: 0.68f);
            var heliBlade = MakeMat("M_ToonHeliBlade", new Color(0.10f, 0.11f, 0.14f), 0.38f, 0.52f);

            BuildHelipadBuilding(concreteDark, concreteLight, glassDark, steelDark,
                padDeckMat, markYellow, markWhite, railMat, lampGreen, lampRed, lampCyan, ventMat);
            BuildElevator(padDeckMat, steelDark, railMat, markYellow, lampGreen);
            BuildHelicopter(heliHull, heliAccent, heliGlass, steelDark,
                heliBlade, markYellow, lampRed, lampGreen, headlightMat);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("DARKWOODS_HELIPAD_HELI_ELEVATOR_OK");
        }
    }
}
