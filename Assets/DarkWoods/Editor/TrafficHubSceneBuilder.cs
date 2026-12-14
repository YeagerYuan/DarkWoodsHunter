using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    [InitializeOnLoad]
    public static class TrafficHubSceneBuilder
    {
        const string RootDir = "Assets/DarkWoods/Art_交通中心";
        const string TexDir = RootDir + "/Textures";
        const string MatDir = RootDir + "/Materials";
        const string PrefabDir = RootDir + "/Prefabs";
        const string FbxPath = RootDir + "/Models/Intersection_Scene.fbx";
        const string MatManifestPath = RootDir + "/material_manifest.json";
        const string ObjMatsPath = RootDir + "/object_materials.json";
        const string PrefabPath = PrefabDir + "/PFB_TrafficHub_Intersection.prefab";
        const string TargetScenePath = "Assets/DarkWoods/Game/Scenes/交通中心.unity";
        const string SceneInstanceName = "交通中心_十字路口场景";

        const string BuildVersionKey = "DarkWoods.TrafficHubIntersection.Version";
        const int CurrentBuildVersion = 1;

        [Serializable]
        class MaterialManifestWrapper
        {
            public MaterialEntry[] materials;
        }

        [Serializable]
        class MaterialEntry
        {
            public string name;
            public string baseColorTex;
            public string normalTex;
            public string metallicGlossTex;
            public string occlusionTex;
            public float r, g, b, a;
            public float metallic;
            public float smoothness;
            public bool transparent;
            public float tilingX;
            public float tilingY;
        }

        [Serializable]
        class ObjectMaterialsWrapper
        {
            public ObjectMaterialEntry[] objects;
        }

        [Serializable]
        class ObjectMaterialEntry
        {
            public string name;
            public string[] materials;
        }

        static TrafficHubSceneBuilder()
        {
            EditorApplication.delayCall += () =>
            {
                if (Application.isPlaying || EditorApplication.isUpdating || EditorApplication.isCompiling) return;
                if (!File.Exists(FbxPath) || !File.Exists(MatManifestPath)) return;

                // A domain reload in another level must never create an FBX root in that level.
                var active = SceneManager.GetActiveScene();
                if (active.path != TargetScenePath || active.isDirty) return;
                if (Array.Exists(active.GetRootGameObjects(), g => g.name == "PFB_TrafficHub_Intersection")) return;

                bool missingPrefab = !File.Exists(PrefabPath);
                bool outdated = EditorPrefs.GetInt(BuildVersionKey, 0) < CurrentBuildVersion;
                if (missingPrefab || outdated)
                {
                    BuildAndAssembleScene();
                    EditorPrefs.SetInt(BuildVersionKey, CurrentBuildVersion);
                }
            };
        }

        public static void BuildFromCommandLine()
        {
            BuildAndAssembleScene();
            EditorPrefs.SetInt(BuildVersionKey, CurrentBuildVersion);
        }

        [MenuItem("工具/场景资产/导入并装配「交通中心」路口场景")]
        public static void BuildAndAssembleScene()
        {
            if (!File.Exists(FbxPath))
            {
                Debug.LogError($"[TrafficHubSceneBuilder] 未找到 FBX 模型：{FbxPath}");
                return;
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureFolder(MatDir);
            EnsureFolder(PrefabDir);

            // 1. Parse manifests
            var matManifest = JsonUtility.FromJson<MaterialManifestWrapper>(File.ReadAllText(MatManifestPath));
            var objMatsWrap = File.Exists(ObjMatsPath)
                ? JsonUtility.FromJson<ObjectMaterialsWrapper>(File.ReadAllText(ObjMatsPath))
                : new ObjectMaterialsWrapper { objects = Array.Empty<ObjectMaterialEntry>() };

            var objMatLookup = new Dictionary<string, string[]>();
            if (objMatsWrap?.objects != null)
            {
                foreach (var entry in objMatsWrap.objects)
                {
                    if (!string.IsNullOrEmpty(entry.name))
                        objMatLookup[entry.name] = entry.materials;
                }
            }

            // 2. Configure textures & build URP Lit materials
            var matMap = BuildMaterials(matManifest);
            AssetDatabase.SaveAssets();

            // 3. Configure FBX importer and remap all material slots
            ConfigureFbxImporter(matMap);

            // 4. Build Prefab with verified materials, colliders, and static flags
            var prefab = BuildPrefab(matMap, objMatLookup);
            if (!prefab)
            {
                Debug.LogError("[TrafficHubSceneBuilder] 预制体创建失败。");
                return;
            }

            // 5. Integrate into Assets/DarkWoods/Game/Scenes/交通中心.unity
            IntegrateIntoTargetScene(prefab);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[TrafficHubSceneBuilder] 已成功将十字路口场景导入并装配至「交通中心」关卡！");
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path)?.Replace("\\", "/");
            string leaf = Path.GetFileName(path);
            if (!string.IsNullOrEmpty(parent) && !AssetDatabase.IsValidFolder(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, leaf);
        }

        static Texture2D ConfigureAndLoadTexture(string fileName, bool isNormal, bool isLinearData, bool clampWrap, bool alphaTransparency)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            string path = $"{TexDir}/{fileName}";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                bool dirty = false;
                var targetType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                if (importer.textureType != targetType) { importer.textureType = targetType; dirty = true; }

                bool targetSrgb = !isNormal && !isLinearData;
                if (importer.sRGBTexture != targetSrgb) { importer.sRGBTexture = targetSrgb; dirty = true; }

                var targetWrap = clampWrap ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (importer.wrapMode != targetWrap) { importer.wrapMode = targetWrap; dirty = true; }

                if (importer.alphaIsTransparency != alphaTransparency) { importer.alphaIsTransparency = alphaTransparency; dirty = true; }
                if (importer.anisoLevel < 8) { importer.anisoLevel = 8; dirty = true; }
                if (importer.maxTextureSize < 2048) { importer.maxTextureSize = 2048; dirty = true; }

                if (dirty) importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Dictionary<string, Material> BuildMaterials(MaterialManifestWrapper manifest)
        {
            var result = new Dictionary<string, Material>();
            var urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            if (manifest?.materials == null) return result;

            foreach (var m in manifest.materials)
            {
                string safeName = SanitizeFileName(m.name);
                string matPath = $"{MatDir}/{safeName}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (!mat)
                {
                    mat = new Material(urpLit);
                    AssetDatabase.CreateAsset(mat, matPath);
                }
                else
                {
                    mat.shader = urpLit;
                }

                bool isDecal = m.name == "Mat_Diagonal_WAIT" || m.name == "Mat_Yellow_Hatch_Box";
                var baseTex = ConfigureAndLoadTexture(m.baseColorTex, false, false, isDecal, m.transparent);
                var normalTex = ConfigureAndLoadTexture(m.normalTex, true, true, false, false);
                var msTex = ConfigureAndLoadTexture(m.metallicGlossTex, false, true, false, false);
                var aoTex = ConfigureAndLoadTexture(m.occlusionTex, false, true, false, false);

                mat.SetColor("_BaseColor", new Color(m.r, m.g, m.b, m.a));
                if (baseTex)
                {
                    mat.SetTexture("_BaseMap", baseTex);
                    mat.SetTextureScale("_BaseMap", new Vector2(m.tilingX, m.tilingY));
                }

                if (normalTex)
                {
                    mat.SetTexture("_BumpMap", normalTex);
                    mat.SetTextureScale("_BumpMap", new Vector2(m.tilingX, m.tilingY));
                    mat.SetFloat("_BumpScale", 1.0f);
                    mat.EnableKeyword("_NORMALMAP");
                }
                else
                {
                    mat.SetTexture("_BumpMap", null);
                    mat.DisableKeyword("_NORMALMAP");
                }

                if (msTex)
                {
                    mat.SetTexture("_MetallicGlossMap", msTex);
                    mat.SetFloat("_Metallic", 1.0f);
                    mat.SetFloat("_Smoothness", 1.0f);
                    mat.SetFloat("_SmoothnessTextureChannel", 0f); // Metallic Alpha
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                }
                else
                {
                    mat.SetTexture("_MetallicGlossMap", null);
                    mat.SetFloat("_Metallic", m.metallic);
                    mat.SetFloat("_Smoothness", m.smoothness);
                    mat.DisableKeyword("_METALLICSPECGLOSSMAP");
                }

                if (aoTex)
                {
                    mat.SetTexture("_OcclusionMap", aoTex);
                    mat.SetFloat("_OcclusionStrength", 1.0f);
                    mat.EnableKeyword("_OCCLUSIONMAP");
                }
                else
                {
                    mat.SetTexture("_OcclusionMap", null);
                    mat.DisableKeyword("_OCCLUSIONMAP");
                }

                if (m.transparent)
                {
                    mat.SetFloat("_Surface", 1f); // Transparent
                    mat.SetFloat("_Blend", 0f);   // Alpha
                    mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    mat.SetFloat("_ZWrite", 0f);
                    mat.SetOverrideTag("RenderType", "Transparent");
                    mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = (int)RenderQueue.Transparent;
                }
                else
                {
                    mat.SetFloat("_Surface", 0f); // Opaque
                    mat.SetFloat("_SrcBlend", (float)BlendMode.One);
                    mat.SetFloat("_DstBlend", (float)BlendMode.Zero);
                    mat.SetFloat("_ZWrite", 1f);
                    mat.SetOverrideTag("RenderType", "Opaque");
                    mat.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    mat.renderQueue = -1;
                }

                EditorUtility.SetDirty(mat);
                result[m.name] = mat;
            }
            return result;
        }

        static void ConfigureFbxImporter(Dictionary<string, Material> matMap)
        {
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (!importer) return;

            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.generateSecondaryUV = true;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;

            foreach (var kv in matMap)
            {
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            }
            importer.SaveAndReimport();
        }

        static GameObject BuildPrefab(Dictionary<string, Material> matMap, Dictionary<string, string[]> objMatLookup)
        {
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (!fbxAsset) return null;

            var tempRoot = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset);
            tempRoot.name = "PFB_TrafficHub_Intersection";
            tempRoot.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            tempRoot.transform.localScale = Vector3.one;

            // Unpack so we can cleanly add colliders & guarantee materials inside our standalone Prefab
            PrefabUtility.UnpackPrefabInstance(tempRoot, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            var staticFlags = StaticEditorFlags.ContributeGI
                | StaticEditorFlags.OccluderStatic
                | StaticEditorFlags.OccludeeStatic
                | StaticEditorFlags.BatchingStatic
                | StaticEditorFlags.ReflectionProbeStatic;

            int verifiedRenderers = 0;
            int collidersAdded = 0;

            foreach (var t in tempRoot.GetComponentsInChildren<Transform>(true))
            {
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, staticFlags);

                var mr = t.GetComponent<MeshRenderer>();
                var mf = t.GetComponent<MeshFilter>();
                if (!mr || !mf || !mf.sharedMesh) continue;

                // 1. Guarantee exact material assignment on every mesh renderer (handles Blender linked-mesh FBX duplicates)
                if (objMatLookup.TryGetValue(t.name, out var matNames) && matNames != null && matNames.Length > 0)
                {
                    var mats = new Material[matNames.Length];
                    for (int i = 0; i < matNames.Length; i++)
                    {
                        if (!string.IsNullOrEmpty(matNames[i]) && matMap.TryGetValue(matNames[i], out var foundMat))
                            mats[i] = foundMat;
                        else if (i < mr.sharedMaterials.Length)
                            mats[i] = mr.sharedMaterials[i];
                    }
                    mr.sharedMaterials = mats;
                    verifiedRenderers++;
                }

                // 2. Add appropriate gameplay colliders
                string n = t.name;
                bool isDecalOrMarking = n.StartsWith("Decal_")
                    || n == "Road_Markings_And_Medians"
                    || n == "Sidewalk_Curbs_And_Lines"
                    || n.StartsWith("Mod_Triangular_Grate");

                if (isDecalOrMarking) continue;

                bool needsMeshCollider = n == "Road_Asphalt_Surface"
                    || n == "Sidewalk_Aprons"
                    || n == "Plaza_Tiled_Zones"
                    || n == "Horizon_Ground"
                    || n == "Road_Center_Drain_Grates"
                    || n.StartsWith("Mod_Concrete_Steps")
                    || n.StartsWith("Mod_Corner_Bumper")
                    || n.StartsWith("Mod_Wide_Drain_Grate")
                    || n.StartsWith("Tripo_Center_Medallion")
                    || n.StartsWith("Tripo_Round_Manhole")
                    || n.StartsWith("Tripo_Square_Hatch");

                if (needsMeshCollider)
                {
                    if (!t.TryGetComponent<MeshCollider>(out var mc)) mc = t.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    collidersAdded++;
                }
                else if (n.StartsWith("Tripo_Street_Lamp"))
                {
                    // Slim pole collider only so the overhanging lamp arm doesn't block player movement over the road
                    if (!t.TryGetComponent<BoxCollider>(out var bc)) bc = t.gameObject.AddComponent<BoxCollider>();
                    var b = mf.sharedMesh.bounds;
                    if (b.size.z > b.size.y)
                    {
                        // Local Z-up mesh (Blender FBX with -90 X transform rotation)
                        bc.center = new Vector3(0f, 0f, b.center.z);
                        bc.size = new Vector3(0.42f, 0.42f, Mathf.Max(0.5f, b.size.z));
                    }
                    else
                    {
                        bc.center = new Vector3(0f, b.center.y, 0f);
                        bc.size = new Vector3(0.42f, Mathf.Max(0.5f, b.size.y), 0.42f);
                    }
                    collidersAdded++;
                }
                else
                {
                    // Solid BoxCollider tightly fitted to local mesh bounds for shelters, benches, planters, bins, bollards, guardrails, cabinets
                    if (!t.TryGetComponent<BoxCollider>(out var bc)) bc = t.gameObject.AddComponent<BoxCollider>();
                    var b = mf.sharedMesh.bounds;
                    bc.center = b.center;
                    bc.size = b.size;
                    collidersAdded++;
                }
            }

            var savedPrefab = PrefabUtility.SaveAsPrefabAsset(tempRoot, PrefabPath);
            UnityEngine.Object.DestroyImmediate(tempRoot);

            Debug.Log($"[TrafficHubSceneBuilder] Prefab 构建完成：{PrefabPath}（已校验 {verifiedRenderers} 个材质渲染器，配置 {collidersAdded} 个碰撞体）");
            return savedPrefab;
        }

        static void IntegrateIntoTargetScene(GameObject prefab)
        {
            if (!File.Exists(TargetScenePath))
            {
                Debug.LogError($"[TrafficHubSceneBuilder] 未找到目标关卡场景：{TargetScenePath}");
                return;
            }

            // Use Additive mode if another scene (e.g. 新手教程关_巨构版) is currently open so unsaved edits are never lost!
            var scene = SceneManager.GetSceneByPath(TargetScenePath);
            bool openedAdditively = false;
            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(TargetScenePath, OpenSceneMode.Additive);
                openedAdditively = true;
            }

            // Preserve existing gameplay roots (关卡规则, 玩家入口, 主光); disable placeholder greybox 地面 to prevent Z-fighting at Y=0
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name == "地面")
                {
                    root.SetActive(false);
                }
                else if (root.name == SceneInstanceName)
                {
                    UnityEngine.Object.DestroyImmediate(root);
                }
                else if (root.name == "主光")
                {
                    var light = root.GetComponent<Light>();
                    if (light && light.type == LightType.Directional)
                    {
                        light.shadows = LightShadows.Soft;
                        light.shadowStrength = 0.85f;
                        light.intensity = 1.65f;
                        light.color = new Color(1.0f, 0.96f, 0.91f);
                        root.transform.rotation = Quaternion.Euler(48f, -142f, 0f);
                    }
                }
            }

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            inst.name = SceneInstanceName;
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            if (openedAdditively)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        static string SanitizeFileName(string name)
        {
            foreach (char c in Path.GetInvalidFileNameChars())
                name = name.Replace(c, '_');
            return name;
        }
    }
}
