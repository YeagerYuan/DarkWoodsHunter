using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.EditorTools
{
    public static class December08AssetBuilder
    {
        const string GameRoot = "Assets/DarkWoods/Game";
        const string ToonMatDir = GameRoot + "/Materials/Toon";
        const string TrapDir = GameRoot + "/Prefabs/陷阱机关";
        const string LootDir = GameRoot + "/Prefabs/关卡物资";
        const string DataDir = GameRoot + "/Data";
        const string MeshDir = GameRoot + "/Meshes";

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        static Material MakeToonMat(string fileName, Color baseColor, float metallic = 0.1f, float smoothness = 0.45f,
            float outline = 0.005f, Color? emission = null, Color? rim = null, float rimStrength = 0.36f)
        {
            EnsureFolder(ToonMatDir);
            string path = $"{ToonMatDir}/{fileName}.mat";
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
            mat.SetFloat("_SpecStep", 0.85f);
            mat.SetColor("_RimColor", rim ?? new Color(0.78f, 0.90f, 1f, 1f));
            mat.SetFloat("_RimPower", 3.0f);
            mat.SetFloat("_RimStrength", rimStrength);
            mat.SetColor("_OutlineColor", new Color(0.04f, 0.05f, 0.08f, 1f));
            mat.SetFloat("_OutlineWidth", outline);
            mat.SetColor("_EmissionColor", emission ?? Color.black);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Material MakeLavaMat()
        {
            EnsureFolder(ToonMatDir);
            string path = $"{ToonMatDir}/M_ToonLava.mat";
            var shader = Shader.Find("DarkWoods/Toon Lava") ?? Shader.Find("DarkWoods/Toon Surface");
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
            mat.SetColor("_CrustColor", new Color(0.14f, 0.035f, 0.025f, 1f));
            mat.SetColor("_MidColor", new Color(1.0f, 0.28f, 0.03f, 1f));
            mat.SetColor("_HotColor", new Color(2.5f, 1.45f, 0.22f, 1f));
            mat.SetVector("_FlowSpeed", new Vector4(0.32f, 0.18f, -0.22f, 0.27f));
            mat.SetFloat("_Scale", 1.15f);
            mat.SetFloat("_WaveHeight", 0.025f);
            mat.SetFloat("_WaveSpeed", 2.4f);
            mat.SetFloat("_EdgeWidth", 0.09f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Mesh CreateSpikeMesh()
        {
            EnsureFolder(MeshDir);
            string path = $"{MeshDir}/SpikeCone.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh) return mesh;

            mesh = new Mesh { name = "SpikeCone" };
            int sides = 6;
            float radius = 0.14f;
            float height = 0.62f;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            // Sharp faceted faces for crisp cel-shading bands
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                Vector3 p1 = new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                Vector3 tip = new Vector3(0f, height, 0f);
                int idx = verts.Count;
                verts.Add(p0); verts.Add(tip); verts.Add(p1);
                uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(0.5f, 1)); uvs.Add(new Vector2(1, 0));
                tris.Add(idx); tris.Add(idx + 1); tris.Add(idx + 2);
            }
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static GameObject PrimitiveChild(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Vector3 euler, Material mat, bool keepCollider = false)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localEulerAngles = euler;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider) Object.DestroyImmediate(go.GetComponent<Collider>());
            return go;
        }

        static void BuildLavaPrefab(Material lavaMat, Material rimMat)
        {
            EnsureFolder(TrapDir);
            var root = new GameObject("岩浆地块");
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.14f, 0f);
            col.size = new Vector3(3.0f, 0.28f, 3.0f);
            var hazard = root.AddComponent<HazardTile>();
            hazard.类型 = HazardKind.岩浆;
            hazard.判定余量 = new Vector3(0.05f, 0.25f, 0.05f);

            PrimitiveChild(root.transform, "岩浆池体", PrimitiveType.Cube, new Vector3(0f, 0.13f, 0f), new Vector3(2.84f, 0.26f, 2.84f), Vector3.zero, lavaMat);
            // Dark volcanic stone curb frames
            PrimitiveChild(root.transform, "边框前", PrimitiveType.Cube, new Vector3(0f, 0.15f, 1.46f), new Vector3(3.04f, 0.30f, 0.12f), Vector3.zero, rimMat);
            PrimitiveChild(root.transform, "边框后", PrimitiveType.Cube, new Vector3(0f, 0.15f, -1.46f), new Vector3(3.04f, 0.30f, 0.12f), Vector3.zero, rimMat);
            PrimitiveChild(root.transform, "边框左", PrimitiveType.Cube, new Vector3(-1.46f, 0.15f, 0f), new Vector3(0.12f, 0.30f, 2.84f), Vector3.zero, rimMat);
            PrimitiveChild(root.transform, "边框右", PrimitiveType.Cube, new Vector3(1.46f, 0.15f, 0f), new Vector3(0.12f, 0.30f, 2.84f), Vector3.zero, rimMat);

            PrefabUtility.SaveAsPrefabAsset(root, $"{TrapDir}/岩浆地块.prefab");
            Object.DestroyImmediate(root);
        }

        static void BuildSpikePrefab(Material baseMat, Material steelMat, Material collarMat, Mesh spikeMesh)
        {
            EnsureFolder(TrapDir);
            var root = new GameObject("地刺地块");
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.36f, 0f);
            col.size = new Vector3(2.4f, 0.72f, 2.4f);
            var hazard = root.AddComponent<HazardTile>();
            hazard.类型 = HazardKind.地刺;
            hazard.判定余量 = new Vector3(0.06f, 0.18f, 0.06f);

            PrimitiveChild(root.transform, "钢板底座", PrimitiveType.Cube, new Vector3(0f, 0.08f, 0f), new Vector3(2.42f, 0.16f, 2.42f), Vector3.zero, baseMat);

            int grid = 4;
            float span = 1.85f;
            for (int ix = 0; ix < grid; ix++)
            {
                for (int iz = 0; iz < grid; iz++)
                {
                    float x = (ix / (float)(grid - 1) - 0.5f) * span;
                    float z = (iz / (float)(grid - 1) - 0.5f) * span;
                    PrimitiveChild(root.transform, $"刺座_{ix}_{iz}", PrimitiveType.Cylinder,
                        new Vector3(x, 0.17f, z), new Vector3(0.32f, 0.03f, 0.32f), Vector3.zero, collarMat);

                    var spike = new GameObject($"尖刺_{ix}_{iz}");
                    spike.transform.SetParent(root.transform, false);
                    spike.transform.localPosition = new Vector3(x, 0.16f, z);
                    spike.transform.localRotation = Quaternion.Euler(0, ((ix + iz) % 2) * 30f, 0);
                    float heightVar = ((ix + iz) % 2 == 0) ? 1.05f : 0.92f;
                    spike.transform.localScale = new Vector3(1f, heightVar, 1f);
                    spike.AddComponent<MeshFilter>().sharedMesh = spikeMesh;
                    spike.AddComponent<MeshRenderer>().sharedMaterial = steelMat;
                }
            }

            PrefabUtility.SaveAsPrefabAsset(root, $"{TrapDir}/地刺地块.prefab");
            Object.DestroyImmediate(root);
        }

        static void BuildHammerPrefab(Material railMat, Material headMat, Material stripeMat, Material lampMat)
        {
            EnsureFolder(TrapDir);
            var root = new GameObject("移动锤");
            var hammer = root.AddComponent<MovingHammer>();
            hammer.一击必杀 = true;

            var rail = PrimitiveChild(root.transform, "轨道梁", PrimitiveType.Cube, new Vector3(0, 0, 3f), new Vector3(0.28f, 0.28f, 6.6f), Vector3.zero, railMat);
            PrimitiveChild(root.transform, "起点基座", PrimitiveType.Cube, new Vector3(0, 0, -0.35f), new Vector3(0.75f, 0.75f, 0.35f), Vector3.zero, railMat);

            var head = new GameObject("锤头");
            head.transform.SetParent(root.transform, false);
            var headCol = head.AddComponent<BoxCollider>();
            headCol.size = hammer.锤头尺寸;

            var body = PrimitiveChild(head.transform, "锤体", PrimitiveType.Cube, Vector3.zero, hammer.锤头尺寸, Vector3.zero, headMat);
            PrimitiveChild(body.transform, "撞击面板", PrimitiveType.Cube, new Vector3(0, 0, 0.51f), new Vector3(0.94f, 0.94f, 0.08f), Vector3.zero, stripeMat);
            PrimitiveChild(body.transform, "警示带顶", PrimitiveType.Cube, new Vector3(0, 0.505f, 0.12f), new Vector3(0.96f, 0.04f, 0.28f), Vector3.zero, stripeMat);
            PrimitiveChild(body.transform, "警示带底", PrimitiveType.Cube, new Vector3(0, -0.505f, 0.12f), new Vector3(0.96f, 0.04f, 0.28f), Vector3.zero, stripeMat);
            var lamp = PrimitiveChild(body.transform, "预警灯", PrimitiveType.Cube, new Vector3(0, 0, 0.56f), new Vector3(0.45f, 0.45f, 0.06f), Vector3.zero, lampMat);

            hammer.轨道梁 = rail.transform;
            hammer.锤头 = head.transform;
            hammer.预警灯 = lamp.GetComponent<Renderer>();

            PrefabUtility.SaveAsPrefabAsset(root, $"{TrapDir}/移动锤.prefab");
            Object.DestroyImmediate(root);
        }

        static GameObject BuildSharedBikePrefab(Material frameMat, Material tireMat, Material steelMat, Material basketMat, Material seatMat, Material lampMat)
        {
            var root = new GameObject("SharedBike");
            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.62f, 0f);
            col.size = new Vector3(0.64f, 1.22f, 1.66f);

            void MakeWheel(string name, Vector3 pos)
            {
                var wheel = new GameObject(name);
                wheel.transform.SetParent(root.transform, false);
                wheel.transform.localPosition = pos;
                // Outer tire
                PrimitiveChild(wheel.transform, "轮胎", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.68f, 0.045f, 0.68f), new Vector3(0, 0, 90), tireMat);
                // Inner steel rim
                PrimitiveChild(wheel.transform, "轮圈", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.50f, 0.052f, 0.50f), new Vector3(0, 0, 90), steelMat);
                // Polarity hub
                PrimitiveChild(wheel.transform, "BikeFrame", PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.18f, 0.085f, 0.18f), new Vector3(0, 0, 90), frameMat);
                // Spokes for visible rotation
                PrimitiveChild(wheel.transform, "辐条A", PrimitiveType.Cube, Vector3.zero, new Vector3(0.03f, 0.54f, 0.035f), Vector3.zero, tireMat);
                PrimitiveChild(wheel.transform, "辐条B", PrimitiveType.Cube, Vector3.zero, new Vector3(0.03f, 0.035f, 0.54f), Vector3.zero, tireMat);
            }

            MakeWheel("WheelFront", new Vector3(0, 0.34f, 0.56f));
            MakeWheel("WheelRear", new Vector3(0, 0.34f, -0.56f));

            // Frame tubes (named BikeFrame so Monster.SetColor() tints them red/blue automatically)
            PrimitiveChild(root.transform, "BikeFrame", PrimitiveType.Cylinder, new Vector3(0, 0.72f, 0.04f), new Vector3(0.065f, 0.44f, 0.065f), new Vector3(84, 0, 0), frameMat); // Top tube
            PrimitiveChild(root.transform, "BikeFrame", PrimitiveType.Cylinder, new Vector3(0, 0.56f, 0.14f), new Vector3(0.075f, 0.44f, 0.075f), new Vector3(48, 0, 0), frameMat); // Down tube
            PrimitiveChild(root.transform, "BikeFrame", PrimitiveType.Cylinder, new Vector3(0, 0.62f, -0.22f), new Vector3(0.065f, 0.34f, 0.065f), new Vector3(-16, 0, 0), frameMat); // Seat tube
            PrimitiveChild(root.transform, "BikeFrame", PrimitiveType.Cylinder, new Vector3(0, 0.64f, 0.48f), new Vector3(0.075f, 0.36f, 0.075f), new Vector3(-18, 0, 0), frameMat); // Head tube / fork
            PrimitiveChild(root.transform, "BikeFrame", PrimitiveType.Cube, new Vector3(0, 0.44f, -0.38f), new Vector3(0.16f, 0.05f, 0.46f), new Vector3(-24, 0, 0), frameMat); // Chainstay
            PrimitiveChild(root.transform, "BikeFrame", PrimitiveType.Cube, new Vector3(0, 0.58f, -0.40f), new Vector3(0.15f, 0.05f, 0.44f), new Vector3(38, 0, 0), frameMat); // Seatstay
            // Fenders over wheels (signature shared bike look)
            PrimitiveChild(root.transform, "BikeFrame", PrimitiveType.Cube, new Vector3(0, 0.70f, -0.56f), new Vector3(0.14f, 0.06f, 0.48f), Vector3.zero, frameMat);
            PrimitiveChild(root.transform, "BikeFrame", PrimitiveType.Cube, new Vector3(0, 0.70f, 0.56f), new Vector3(0.14f, 0.06f, 0.42f), Vector3.zero, frameMat);

            // Seat & Handlebars
            PrimitiveChild(root.transform, "车座", PrimitiveType.Cube, new Vector3(0, 0.96f, -0.27f), new Vector3(0.22f, 0.08f, 0.32f), Vector3.zero, seatMat);
            PrimitiveChild(root.transform, "立把杆", PrimitiveType.Cylinder, new Vector3(0, 0.96f, 0.38f), new Vector3(0.05f, 0.14f, 0.05f), new Vector3(-12, 0, 0), steelMat);
            PrimitiveChild(root.transform, "车把横杆", PrimitiveType.Cylinder, new Vector3(0, 1.07f, 0.36f), new Vector3(0.045f, 0.34f, 0.045f), new Vector3(0, 0, 90), steelMat);
            PrimitiveChild(root.transform, "左把套", PrimitiveType.Cylinder, new Vector3(-0.30f, 1.07f, 0.36f), new Vector3(0.062f, 0.09f, 0.062f), new Vector3(0, 0, 90), seatMat);
            PrimitiveChild(root.transform, "右把套", PrimitiveType.Cylinder, new Vector3(0.30f, 1.07f, 0.36f), new Vector3(0.062f, 0.09f, 0.062f), new Vector3(0, 0, 90), seatMat);

            // Front shared-bike basket
            PrimitiveChild(root.transform, "前车筐", PrimitiveType.Cube, new Vector3(0, 0.92f, 0.62f), new Vector3(0.36f, 0.24f, 0.28f), Vector3.zero, basketMat);

            // Glowing headlight weakpoint ("头部弱点" for headshot multiplier)
            var headlight = PrimitiveChild(root.transform, "头部弱点", PrimitiveType.Sphere, new Vector3(0, 1.06f, 0.78f), Vector3.one * 0.28f, Vector3.zero, lampMat, true);
            headlight.GetComponent<Collider>().enabled = true;

            string prefabPath = $"{GameRoot}/Prefabs/SharedBike.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        static void BuildScorpionLootPrefab(int color, Material darkMat, Material midMat, Material gripMat, Material bodyMat, Material glowMat)
        {
            EnsureFolder(LootDir);
            string label = color == 0 ? "沙漠之蝎（红）" : "沙漠之蝎（蓝）";
            var root = new GameObject(label);
            var ao = root.AddComponent<ArenaObject>();
            ao.类型 = Role.散落物资;
            ao.散落类型 = color == 0 ? Item.沙漠之蝎红 : Item.沙漠之蝎蓝;
            ao.散落数量 = 1;

            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.46f, 0.14f, 0.56f);
            col.center = new Vector3(0f, 0.07f, 0f);

            // Pure weapon geometry lying flat on ground (no hands)
            var model = new GameObject("SM_DesertScorpion");
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = new Vector3(0f, 0.06f, -0.05f);
            model.transform.localEulerAngles = new Vector3(0f, 0f, 90f);
            model.transform.localScale = Vector3.one * 1.35f;

            PrimitiveChild(model.transform, "上机匣", PrimitiveType.Cube, new Vector3(0, 0.025f, 0.02f), new Vector3(0.044f, 0.046f, 0.21f), Vector3.zero, bodyMat);
            PrimitiveChild(model.transform, "下机匣", PrimitiveType.Cube, new Vector3(0, -0.012f, 0.005f), new Vector3(0.038f, 0.034f, 0.18f), Vector3.zero, darkMat);
            PrimitiveChild(model.transform, "抛壳口盖", PrimitiveType.Cube, new Vector3(0, 0.049f, 0.01f), new Vector3(0.032f, 0.008f, 0.085f), Vector3.zero, midMat);
            PrimitiveChild(model.transform, "枪管", PrimitiveType.Cylinder, new Vector3(0, 0.028f, 0.185f), new Vector3(0.018f, 0.085f, 0.018f), new Vector3(90, 0, 0), midMat);
            PrimitiveChild(model.transform, "枪口制退器", PrimitiveType.Cylinder, new Vector3(0, 0.028f, 0.275f), new Vector3(0.024f, 0.022f, 0.024f), new Vector3(90, 0, 0), darkMat);
            PrimitiveChild(model.transform, "弹匣井", PrimitiveType.Cube, new Vector3(0, -0.028f, 0.078f), new Vector3(0.032f, 0.036f, 0.042f), Vector3.zero, darkMat);
            PrimitiveChild(model.transform, "前弹匣上段", PrimitiveType.Cube, new Vector3(0, -0.076f, 0.084f), new Vector3(0.024f, 0.075f, 0.034f), new Vector3(-8f, 0, 0), midMat);
            PrimitiveChild(model.transform, "前弹匣下段", PrimitiveType.Cube, new Vector3(0, -0.145f, 0.104f), new Vector3(0.023f, 0.078f, 0.032f), new Vector3(-22f, 0, 0), bodyMat);
            PrimitiveChild(model.transform, "后握把", PrimitiveType.Cube, new Vector3(0, -0.068f, -0.066f), new Vector3(0.032f, 0.105f, 0.042f), new Vector3(17f, 0, 0), gripMat);
            PrimitiveChild(model.transform, "扳机护圈", PrimitiveType.Cube, new Vector3(0, -0.044f, -0.004f), new Vector3(0.014f, 0.010f, 0.068f), Vector3.zero, darkMat);
            PrimitiveChild(model.transform, "折叠托左杆", PrimitiveType.Cylinder, new Vector3(-0.027f, 0.044f, 0.015f), new Vector3(0.007f, 0.115f, 0.007f), new Vector3(90, 0, 0), midMat);
            PrimitiveChild(model.transform, "折叠托右杆", PrimitiveType.Cylinder, new Vector3(0.027f, 0.044f, 0.015f), new Vector3(0.007f, 0.115f, 0.007f), new Vector3(90, 0, 0), midMat);
            PrimitiveChild(model.transform, "折叠托前端", PrimitiveType.Cube, new Vector3(0, 0.044f, 0.132f), new Vector3(0.060f, 0.012f, 0.014f), Vector3.zero, midMat);
            PrimitiveChild(model.transform, "极性光条左", PrimitiveType.Cube, new Vector3(-0.023f, 0.024f, 0.035f), new Vector3(0.004f, 0.010f, 0.155f), Vector3.zero, glowMat);
            PrimitiveChild(model.transform, "极性光条右", PrimitiveType.Cube, new Vector3(0.023f, 0.024f, 0.035f), new Vector3(0.004f, 0.010f, 0.155f), Vector3.zero, glowMat);

            PrefabUtility.SaveAsPrefabAsset(root, $"{LootDir}/{label}.prefab");
            Object.DestroyImmediate(root);
        }

        static MonsterData CreateOrUpdateBikeData(string assetName, string displayName, int polarity, GameObject prefab)
        {
            string path = $"{DataDir}/{assetName}.asset";
            var data = AssetDatabase.LoadAssetAtPath<MonsterData>(path);
            if (!data)
            {
                data = ScriptableObject.CreateInstance<MonsterData>();
                AssetDatabase.CreateAsset(data, path);
            }
            data.名称 = displayName;
            data.种类 = Family.共享单车;
            data.外观 = prefab;
            data.力场位移 = FieldResponse.可以位移;
            data.出生僵直时间 = 1.0f;
            data.固定极性 = polarity;
            data.生命 = 95f;
            data.移速 = 6.2f;
            data.伤害 = 26f;
            data.换色间隔 = 0f;
            data.近战攻击距离 = 1.75f;
            data.近战攻击冷却 = 1.15f;
            data.近战击退力度 = 7.5f;
            data.核心挂点 = new[] { new Vector3(0, 1.06f, 0.78f) };
            EditorUtility.SetDirty(data);
            return data;
        }

        [MenuItem("工具/渲染风格/生成1208新资产并应用三渲二", false, 52)]
        public static void BuildAll()
        {
            // 1. Create Toon Materials
            var lavaMat = MakeLavaMat();
            var lavaRimMat = MakeToonMat("M_ToonLavaRim", new Color(0.11f, 0.09f, 0.10f), 0.15f, 0.25f, 0.004f);
            var spikeBaseMat = MakeToonMat("M_ToonSpikeBase", new Color(0.14f, 0.16f, 0.20f), 0.35f, 0.45f, 0.004f);
            var spikeSteelMat = MakeToonMat("M_ToonSpikeSteel", new Color(0.76f, 0.80f, 0.86f), 0.75f, 0.82f, 0.0055f,
                rim: new Color(1f, 0.96f, 0.92f), rimStrength: 0.6f);
            var spikeCollarMat = MakeToonMat("M_ToonSpikeCollar", new Color(0.24f, 0.12f, 0.12f), 0.4f, 0.5f, 0.004f);

            var hammerRailMat = MakeToonMat("M_ToonHammerRail", new Color(0.20f, 0.23f, 0.28f), 0.5f, 0.55f, 0.004f);
            var hammerHeadMat = MakeToonMat("M_ToonHammerHead", new Color(0.16f, 0.18f, 0.23f), 0.65f, 0.62f, 0.006f);
            var hammerStripeMat = MakeToonMat("M_ToonHammerStripe", new Color(0.95f, 0.66f, 0.10f), 0.2f, 0.55f, 0.005f);
            var hammerLampMat = MakeToonMat("M_ToonHammerLamp", new Color(1f, 0.28f, 0.06f), 0.1f, 0.6f, 0.004f,
                emission: new Color(1.6f, 0.35f, 0.08f));

            var bikeFrameMat = MakeToonMat("M_ToonBikeFrame", new Color(0.85f, 0.2f, 0.2f), 0.3f, 0.6f, 0.0055f);
            var bikeTireMat = MakeToonMat("M_ToonBikeTire", new Color(0.09f, 0.10f, 0.12f), 0.05f, 0.25f, 0.005f);
            var bikeSteelMat = MakeToonMat("M_ToonBikeSteel", new Color(0.72f, 0.76f, 0.82f), 0.7f, 0.75f, 0.004f);
            var bikeBasketMat = MakeToonMat("M_ToonBikeBasket", new Color(0.22f, 0.25f, 0.30f), 0.4f, 0.45f, 0.004f);
            var bikeSeatMat = MakeToonMat("M_ToonBikeSeat", new Color(0.12f, 0.12f, 0.14f), 0.08f, 0.35f, 0.004f);
            var bikeLampMat = MakeToonMat("M_ToonBikeLamp", Color.white, 0.1f, 0.8f, 0.004f, emission: Color.white * 1.4f);

            var gunDarkMat = MakeToonMat("M_ToonGunDark", new Color(0.14f, 0.16f, 0.20f), 0.55f, 0.55f, 0.003f);
            var gunMidMat = MakeToonMat("M_ToonGunMid", new Color(0.28f, 0.31f, 0.36f), 0.65f, 0.65f, 0.003f);
            var gunGripMat = MakeToonMat("M_ToonGunGrip", new Color(0.34f, 0.22f, 0.14f), 0.1f, 0.35f, 0.003f);
            var gunRedMat = MakeToonMat("M_ToonGunRed", new Color(0.55f, 0.12f, 0.11f), 0.45f, 0.62f, 0.003f);
            var gunBlueMat = MakeToonMat("M_ToonGunBlue", new Color(0.11f, 0.27f, 0.58f), 0.45f, 0.62f, 0.003f);
            var glowRedMat = MakeToonMat("M_ToonGlowRed", new Color(1f, 0.1f, 0.05f), 0.1f, 0.8f, 0.002f, emission: new Color(2.4f, 0.22f, 0.1f));
            var glowBlueMat = MakeToonMat("M_ToonGlowBlue", new Color(0.06f, 0.48f, 1f), 0.1f, 0.8f, 0.002f, emission: new Color(0.12f, 1.1f, 2.4f));

            // 2. Build Spike Mesh & Trap Prefabs
            var spikeMesh = CreateSpikeMesh();
            BuildLavaPrefab(lavaMat, lavaRimMat);
            BuildSpikePrefab(spikeBaseMat, spikeSteelMat, spikeCollarMat, spikeMesh);
            BuildHammerPrefab(hammerRailMat, hammerHeadMat, hammerStripeMat, hammerLampMat);

            // 3. Build Shared Bike Prefab & Red/Blue MonsterData
            var bikePrefab = BuildSharedBikePrefab(bikeFrameMat, bikeTireMat, bikeSteelMat, bikeBasketMat, bikeSeatMat, bikeLampMat);
            var bikeRed = CreateOrUpdateBikeData("Grunt_Bike_Red", "共享单车（红）", 0, bikePrefab);
            var bikeBlue = CreateOrUpdateBikeData("Grunt_Bike_Blue", "共享单车（蓝）", 1, bikePrefab);

            // 4. Build Desert Scorpion Ground Weapon Prefabs (pure gun, no hands)
            BuildScorpionLootPrefab(0, gunDarkMat, gunMidMat, gunGripMat, gunRedMat, glowRedMat);
            BuildScorpionLootPrefab(1, gunDarkMat, gunMidMat, gunGripMat, gunBlueMat, glowBlueMat);

            // 5. Unify spawn stun = 1.0s on all MonsterData assets & register bikes in GameLibrary
            foreach (string guid in AssetDatabase.FindAssets("t:MonsterData", new[] { DataDir }))
            {
                var md = AssetDatabase.LoadAssetAtPath<MonsterData>(AssetDatabase.GUIDToAssetPath(guid));
                if (!md) continue;
                md.出生僵直时间 = 1.0f;
                EditorUtility.SetDirty(md);
            }

            var db = AssetDatabase.LoadAssetAtPath<GameLibrary>(GameRoot + "/游戏资源.asset");
            if (db)
            {
                var list = db.怪物 != null ? db.怪物.Where(m => m).ToList() : new List<MonsterData>();
                if (!list.Contains(bikeRed)) list.Add(bikeRed);
                if (!list.Contains(bikeBlue)) list.Add(bikeBlue);
                db.怪物 = list.ToArray();
                EditorUtility.SetDirty(db);
            }

            // 6. Initialize Desert Scorpion defaults in global PlayerBalance without touching user's existing pistol values
            var balance = AssetDatabase.LoadAssetAtPath<PlayerBalance>(DataDir + "/玩家全局数值.asset");
            if (balance)
            {
                balance.沙漠之蝎红 = new WeaponSettings
                {
                    damage = 6, headshot = 2.2f, rpm = 900, fullAuto = true, magCapacity = 30, recoil = 0.025f,
                    dropStart = 12, dropEnd = 26, minDamage = 0.45f, draw = 0.65f, reload = 1.05f, emptyReload = 1.35f
                };
                balance.沙漠之蝎蓝 = new WeaponSettings
                {
                    damage = 6, headshot = 2.2f, rpm = 900, fullAuto = true, magCapacity = 30, recoil = 0.025f,
                    dropStart = 12, dropEnd = 26, minDamage = 0.45f, draw = 0.65f, reload = 1.05f, emptyReload = 1.35f
                };
                EditorUtility.SetDirty(balance);
            }

            // 7. Apply global cel-shading style across all project materials
            ToonStyleTool.ApplyProjectToonStyle();

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("DARKWOODS_1208_ASSETS_OK");
        }
    }
}
