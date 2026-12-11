using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    public static partial class BatchScene
    {
        const string BakingSetPath = LightingFolder + "/巨构探针.asset";
        const string ReflectionFolder = LightingFolder + "/反射";
        static bool finishingBake;
        static DateTime previousCellWrite;
        static readonly List<Mesh> bakeInputs = new();
        static readonly HashSet<string> excludedMeshes = new();
        static int adaptedMeshCount;
        public static bool Baking => AdaptiveProbeVolumes.isRunning || finishingBake;

        static readonly (string name, Vector3 eye, Vector3 center, Vector3 size)[] ProbeRooms =
        {
            ("出生房", new Vector3(.5f,4,0), new Vector3(.6f,19,-.5f), new Vector3(19,42,28)),
            ("断桥", new Vector3(6,8,65), new Vector3(6,7,66), new Vector3(40,36,72)),
            ("记忆殿", new Vector3(99,22,121.6f), new Vector3(99.5f,38,121.6f), new Vector3(19,42,24)),
            ("地刺廊", new Vector3(84,-20,121.6f), new Vector3(85,-18,121.6f), new Vector3(41,16,12)),
            ("竞技场", new Vector3(113,-15,106), new Vector3(115,-21,106), new Vector3(43,51,32)),
            ("方塔", new Vector3(201,-5,106.5f), new Vector3(201,0,106.5f), new Vector3(32,105,32))
        };

        static void SetProbeVolumes(Scene scene, Transform root, MeshRenderer[] concrete)
        {
            var settings = CreateIfMissing(LightingFolder + "/巨构光照.lighting", () => new LightingSettings());
            settings.bakedGI = true;
            settings.mixedBakeMode = MixedLightingMode.IndirectOnly;
            settings.lightmapper = LightingSettings.Lightmapper.ProgressiveGPU;
            settings.maxBounces = 3;
            settings.directSampleCount = 64;
            settings.indirectSampleCount = 512;
            settings.environmentSampleCount = 256;
            settings.lightProbeSampleCountMultiplier = 1;
            Lightmapping.SetLightingSettingsForScene(scene, settings);
            SaveAsset(settings);

            var set = CreateIfMissing(BakingSetPath, ScriptableObject.CreateInstance<ProbeVolumeBakingSet>);
            var guid = AssetDatabase.AssetPathToGUID(Target);
            if (set.sceneGUIDs.Any(id => id != guid))
                throw new InvalidOperationException("本关的烘焙集绑定了其他场景，已停止。");
            if (!set.sceneGUIDs.Contains(guid) && !set.TryAddScene(guid))
                throw new InvalidOperationException("巨构版已绑定另一个烘焙集。");
            set.SetSceneBaking(guid, true);
            set.minDistanceBetweenProbes = 1f;
            set.simplificationLevels = 3;
            SaveAsset(set);
            var group = Child(root, "自适应光照探针").transform;
            var all = concrete.Where(r => r.enabled && r.gameObject.activeInHierarchy).ToArray();
            var bounds = all[0].bounds;
            foreach (var renderer in all.Skip(1)) bounds.Encapsulate(renderer.bounds);
            bounds.Expand(8);
            // 远景外墙和延伸到 -330m 的基座共用较疏的采样。沿路线保留 1m 的室内细节。
            DefineVolume(group, "关卡全境及深渊", bounds.center, bounds.size, 2);
            DefineVolume(group, "筒仓与断桥", new Vector3(3,14,45), new Vector3(31,78,132), 0);
            DefineVolume(group, "记忆殿至竞技场", new Vector3(107,10,117), new Vector3(95,104,39), 0);
            DefineVolume(group, "终桥与方塔入口", new Vector3(167,-11,106.5f), new Vector3(84,22,17), 0);
            DefineVolume(group, "方塔内部", new Vector3(201,3,106.5f), new Vector3(38,108,38), 0);
        }

        static void DefineVolume(Transform group, string name, Vector3 center, Vector3 size, int finest)
        {
            var volume = Component<ProbeVolume>(Child(group, name));
            volume.transform.position = center;
            volume.mode = ProbeVolume.Mode.Local;
            volume.size = size;
            volume.fillEmptySpaces = false;
            volume.overridesSubdivLevels = true;
            volume.lowestSubdivLevelOverride = finest;
            volume.highestSubdivLevelOverride = 3;
        }

        static void SetReflections(Transform root)
        {
            Folder(ReflectionFolder);
            var group = Child(root, "烘焙反射探针").transform;
            foreach (var room in ProbeRooms)
            {
                var probe = Component<ReflectionProbe>(Child(group, room.name));
                probe.transform.position = room.eye;
                probe.center = room.center - room.eye;
                probe.size = room.size;
                probe.boxProjection = true;
                probe.blendDistance = 2;
                probe.resolution = 128;
                probe.hdr = true;
                probe.mode = ReflectionProbeMode.Baked;
                probe.clearFlags = ReflectionProbeClearFlags.Skybox;
                probe.nearClipPlane = .2f;
                probe.farClipPlane = 400f;
            }
        }

        static string CellDataFile() => Directory.EnumerateFiles(LightingFolder, "*.CellData.bytes").SingleOrDefault();

        // 原合并网格按每面四个独立顶点、两个三角形存储。为每个面分配独立的烘焙 UV 图块；
        // 不调用会切分或重排顶点的 UV 展开，不改变三角形、法线、网格包围盒或碰撞体。
        static Vector2[] MakeBakeUVs(Mesh mesh)
        {
            int vertices = mesh.vertexCount;
            var indices = mesh.triangles;
            if (vertices == 0 || vertices % 4 != 0 || indices.Length != vertices / 4 * 6)
                throw new InvalidOperationException(mesh.name + " 的网格非预期的独立四边形，无法生成无损烘焙 UV。");
            int sides = Mathf.CeilToInt(Mathf.Sqrt(vertices / 4));
            var uv = new Vector2[vertices];
            for (int face = 0; face < vertices / 4; face++)
            {
                int v = face * 4, i = face * 6;
                if (indices[i] != v || indices[i+1] != v+1 || indices[i+2] != v+2 ||
                    indices[i+3] != v || indices[i+4] != v+2 || indices[i+5] != v+3)
                    throw new InvalidOperationException(mesh.name + " 的四边形索引顺序与源网格生成器不同。");
                int x = face % sides, y = face / sides;
                uv[v]   = new Vector2(x+.06f,y+.06f) / sides;
                uv[v+1] = new Vector2(x+.94f,y+.06f) / sides;
                uv[v+2] = new Vector2(x+.94f,y+.94f) / sides;
                uv[v+3] = new Vector2(x+.06f,y+.94f) / sides;
            }
            return uv;
        }

        static void CollectBakingInputWarning(string message, string stack, LogType type)
        {
            if (message.IndexOf("removed from light baking input", StringComparison.OrdinalIgnoreCase) >= 0)
                excludedMeshes.Add(message.Split(':')[0]);
        }

        static void ReleaseInputCopies()
        {
            foreach (var mesh in bakeInputs) UnityEngine.Object.DestroyImmediate(mesh);
            bakeInputs.Clear();
        }

        static bool StartAPV(Scene scene)
        {
            var restore = new List<(MeshFilter filter, Mesh original)>();
            var copies = new Dictionary<Mesh, Mesh>();
            excludedMeshes.Clear();
            adaptedMeshCount = 0;
            Application.logMessageReceived += CollectBakingInputWarning;
            try
            {
                foreach (var renderer in Gather<MeshRenderer>(scene))
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy ||
                        !GameObjectUtility.AreStaticEditorFlagsSet(renderer.gameObject, StaticEditorFlags.ContributeGI)) continue;
                    var filter = renderer.GetComponent<MeshFilter>();
                    if (!filter || !filter.sharedMesh || filter.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord0)) continue;
                    var original = filter.sharedMesh;
                    if (!copies.TryGetValue(original, out var copy))
                    {
                        var uv = MakeBakeUVs(original);
                        copy = UnityEngine.Object.Instantiate(original);
                        bakeInputs.Add(copy);
                        copy.hideFlags = HideFlags.DontSave;
                        copy.name = original.name;
                        copy.uv = uv;
                        if (!copy.HasVertexAttribute(VertexAttribute.TexCoord1)) copy.uv2 = uv;
                        copy.RecalculateTangents();
                        copies.Add(original, copy);
                    }
                    restore.Add((filter, original));
                    filter.sharedMesh = copy;
                    adaptedMeshCount++;
                }
                // URP 在此调用内部同步提取烘焙场景，并初始化加速结构；光传输积分随后异步执行。
                return AdaptiveProbeVolumes.BakeAsync();
            }
            finally
            {
                foreach (var item in restore) item.filter.sharedMesh = item.original;
                Application.logMessageReceived -= CollectBakingInputWarning;
                // 加速结构可能仍在 GPU 上使用副本。异步任务完全退出后再释放。
                if (!AdaptiveProbeVolumes.isRunning) ReleaseInputCopies();
            }
        }

        [MenuItem("工具/新手关美术/03 烘焙 APV 与反射")]
        public static void Bake()
        {
            var scene = RequireScene();
            if (Baking || Lightmapping.isRunning) throw new InvalidOperationException("已有烘焙任务在运行。");
            var set = Asset<ProbeVolumeBakingSet>(BakingSetPath);
            if (!set.sceneGUIDs.SequenceEqual(new[] {AssetDatabase.AssetPathToGUID(Target)}))
                throw new InvalidOperationException("当前烘焙集与目标场景不匹配。");
            var file = CellDataFile();
            previousCellWrite = file == null ? DateTime.MinValue : File.GetLastWriteTimeUtc(file);
            SaveTarget(scene);
            if (!StartAPV(scene))
                throw new InvalidOperationException("APV 烘焙未能启动，请检查 Lighting 与 Console。");
            finishingBake = true;
            EditorApplication.update += FinishBake;
            Debug.Log($"[新手关美术] APV 光照输入：临时补全 UV 的渲染器 {adaptedMeshCount} 个，排除网格 {excludedMeshes.Count} 个。已恢复原网格引用。");
            if (excludedMeshes.Count != 0)
            {
                AdaptiveProbeVolumes.Cancel();
                throw new InvalidOperationException("光照输入仍有网格被排除：" + string.Join("、", excludedMeshes));
            }
        }

        static void FinishBake()
        {
            if (AdaptiveProbeVolumes.isRunning) return;
            EditorApplication.update -= FinishBake;
            ReleaseInputCopies();
            try
            {
                var scene = RequireScene();
                var cell = CellDataFile();
                var set = Asset<ProbeVolumeBakingSet>(BakingSetPath);
                if (!set.HasBakedData() || cell == null || new FileInfo(cell).Length == 0 ||
                    File.GetLastWriteTimeUtc(cell) <= previousCellWrite)
                    throw new InvalidOperationException("本次 APV 烘焙未写出新的光照数据，请查看烘焙报告。");
                var group = scene.GetRootGameObjects().Single(go => go.name == RootName)
                    .transform.Find("烘焙反射探针");
                foreach (var room in ProbeRooms)
                {
                    var probe = group.Find(room.name).GetComponent<ReflectionProbe>();
                    var path = ReflectionFolder + "/" + room.name + ".exr";
                    if (!Lightmapping.BakeReflectionProbe(probe, path))
                        throw new InvalidOperationException(room.name + "反射探针烘焙失败。");
                    AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                    probe.bakedTexture = Asset<Cubemap>(path);
                }
                var data = Lightmapping.GetLightingDataAssetForScene(scene);
                if (!data || !AssetDatabase.GetAssetPath(data).StartsWith(LightingFolder + "/", StringComparison.Ordinal))
                    throw new InvalidOperationException("APV 未为当前场景生成独立 LightingData。");
                data.SetAmbientProbe(RenderSettings.ambientProbe);
                StoreBakedReflections(scene, data);
                SaveAsset(set);
                SaveTarget(scene);
                if (!ValidateBake()) throw new InvalidOperationException("烘焙数据交叉检查失败。");
                Debug.Log("[新手关美术] 第 1 批烘焙完成。APV、六张反射 cubemap 与 LightingData 已保存。");
            }
            catch (Exception error) { Debug.LogException(error); }
            finally { finishingBake = false; }
        }

        static SerializedObject LightingBindings(LightingDataAsset data)
        {
            var so = new SerializedObject(data);
            // LightingData 的场景对象标识表及局部 Cubemap 表仅在 Debug 序列化视图中公开。
            var mode = typeof(SerializedObject).GetProperty("inspectorMode",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (mode == null) throw new InvalidOperationException("当前 Unity 没有 LightingData 的 Debug 序列化视图。");
            mode.SetValue(so, InspectorMode.Debug);
            so.Update();
            return so;
        }

        static (ulong, ulong) ReadProbeId(SerializedProperty id) =>
            (id.FindPropertyRelative("targetObject").ulongValue, id.FindPropertyRelative("targetPrefab").ulongValue);

        static void StoreBakedReflections(Scene scene, LightingDataAsset data)
        {
            if (!data || !AssetDatabase.GetAssetPath(data).StartsWith(LightingFolder + "/", StringComparison.Ordinal))
                throw new InvalidOperationException("没有当前关卡的独立 LightingData，无法写入反射表。");
            var group = scene.GetRootGameObjects().Single(go => go.name == RootName).transform.Find("烘焙反射探针");
            var probes = ProbeRooms.Select(room => group.Find(room.name).GetComponent<ReflectionProbe>()).ToArray();
            var cubes = ProbeRooms.Select(room => Asset<Cubemap>(ReflectionFolder + "/" + room.name + ".exr")).ToArray();
            var ids = probes.Select(p => GlobalObjectId.GetGlobalObjectIdSlow(p)).ToArray();
            if (ids.Any(id => id.targetObjectId == 0 || id.assetGUID.ToString() != AssetDatabase.AssetPathToGUID(Target)) ||
                probes.Any(p => p.mode != ReflectionProbeMode.Baked))
                throw new InvalidOperationException("反射探针不是目标场景内已保存的 Baked 对象。");

            using var so = LightingBindings(data);
            var nativeIds = so.FindProperty("m_BakedReflectionProbes");
            var nativeCubes = so.FindProperty("m_BakedReflectionProbeCubemaps");
            // 本工程重开场景验证：Unity 以同一索引加载 probe 与 Cubemap，尾项为默认反射。
            if (nativeIds == null || nativeCubes == null ||
                (nativeCubes.arraySize != nativeIds.arraySize + 1 && !(nativeIds.arraySize == 0 && nativeCubes.arraySize == 0)))
                throw new InvalidOperationException("LightingData 的反射表结构与当前引擎不匹配。");
            var rows = new Dictionary<(ulong, ulong), int>();
            for (int i = 0; i < nativeIds.arraySize; i++)
                rows.Add(ReadProbeId(nativeIds.GetArrayElementAtIndex(i)), i);
            if (nativeCubes.arraySize == 0) nativeCubes.arraySize = 1;
            for (int i = 0; i < ids.Length; i++)
            {
                var key = (ids[i].targetObjectId, ids[i].targetPrefabId);
                if (!rows.TryGetValue(key, out int row))
                {
                    row = nativeIds.arraySize;
                    nativeIds.arraySize++;
                    nativeCubes.arraySize++;
                    var id = nativeIds.GetArrayElementAtIndex(row);
                    id.FindPropertyRelative("targetObject").ulongValue = key.targetObjectId;
                    id.FindPropertyRelative("targetPrefab").ulongValue = key.targetPrefabId;
                    rows.Add(key, row);
                }
                nativeCubes.GetArrayElementAtIndex(row).objectReferenceValue = cubes[i];
            }
            nativeCubes.GetArrayElementAtIndex(nativeIds.arraySize).objectReferenceValue = global::ConcreteTextureImport.EnvironmentCube;
            so.ApplyModifiedPropertiesWithoutUndo();
            SaveAsset(data);
            Lightmapping.SetLightingDataAssetForScene(scene, data);
            for (int i = 0; i < probes.Length; i++) probes[i].bakedTexture = cubes[i];
            if (data.GetDefaultReflectionCubemap() != global::ConcreteTextureImport.EnvironmentCube ||
                RenderSettings.customReflectionTexture != global::ConcreteTextureImport.EnvironmentCube)
                throw new InvalidOperationException("LightingData 或场景的默认反射未指向 overcast_soil。");
        }

        [MenuItem("工具/新手关美术/单独修复六处烘焙反射绑定")]
        public static void RepairBakedReflections()
        {
            var scene = RequireScene();
            if (Baking || Lightmapping.isRunning) throw new InvalidOperationException("当前正在烘焙。");
            StoreBakedReflections(scene, Lightmapping.GetLightingDataAssetForScene(scene));
            Debug.Log("[新手关美术] 六个 Baked 探针和 Cubemap 已保存到 LightingData 的原生反射表。");
        }

        public static bool ValidateBake()
        {
            var scene = RequireScene();
            var set = AssetDatabase.LoadAssetAtPath<ProbeVolumeBakingSet>(BakingSetPath);
            if (!set || !set.HasBakedData() || CellDataFile() == null) return false;
            var perScene = Gather<ProbeVolumePerSceneData>(scene);
            if (perScene.Length != 1 || perScene[0].bakingSet != set) return false;
            var data = Lightmapping.GetLightingDataAssetForScene(scene);
            if (!data || !AssetDatabase.GetAssetPath(data).StartsWith(LightingFolder + "/", StringComparison.Ordinal))
                return false;
            var group = scene.GetRootGameObjects().Single(go => go.name == RootName).transform.Find("烘焙反射探针");
            return group && ProbeRooms.All(room => {
                var probe = group.Find(room.name)?.GetComponent<ReflectionProbe>();
                return probe && probe.mode == ReflectionProbeMode.Baked && probe.bakedTexture &&
                    AssetDatabase.GetAssetPath(probe.bakedTexture) == ReflectionFolder + "/" + room.name + ".exr";
            });
        }
    }
}
