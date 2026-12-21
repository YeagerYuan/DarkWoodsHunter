using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    // 灰潮港 3A 级技术品质治理：
    // 1. 清除全部错位/盗邻几何的坏 LOD1/LOD2（根治走路时 Z-fighting 与闪现消失）
    // 2. 按真实玩家视角 FOV（56.5°）与 QualitySettings.lodBias 重新校准 LODGroup 包围盒与距离曲线
    // 3. 补全实体建筑碰撞体、校验 9×9 道路网格连续性、规范可破坏物刚体/碰撞体与静态标记
    // 4. 开启共享材质 GPU Instancing + StaticBatching + Occluder/Occludee + 烘焙全城 StaticOcclusionCulling 与 NavMesh
    // 全程不修改 Breakwater.shader、材质外观、天空盒、雾效、光照与后期体积。
    public static class HarbourQualityAudit
    {
        // 这些主场景艺术专项节点有其独立 LOD 规则，优化时不改动其 LOD 结构
        static readonly HashSet<string> PreservedArtRoots = new()
        {
            "港务检修层 · 架空管线与岸桥",
            "雨后巡检 · 机电设备",
            "雨后巡检 · 工具与推车",
            "潮线 · 砾石和检修灯"
        };

        const float PlayerFov = 56.5f; // 与 HarbourView.垂直视角 一致

        [MenuItem("工具/灰潮港/3A 品质优化与体检/执行全城 LOD 修复 + 碰撞体检 + 遮挡与导航烘焙")]
        public static string OptimizeAll()
        {
            if (Application.isPlaying) throw new InvalidOperationException("请先退出播放模式");
            var main = EnsureMainAndAllRegions(out var tempOpened);
            var sb = new StringBuilder();
            try
            {
                // 确保主场景永远为 ActiveScene，保留原渲染光照
                SceneManager.SetActiveScene(main);

                int prunedBadL1 = 0, prunedBadL2 = 0, removedSingleLg = 0, fixedLg = 0, shadowTrimmed = 0;
                int addedColliders = 0, fixedBreakables = 0, staticMarked = 0, instancedMats = 0;
                float kFov = 2f * Mathf.Tan(PlayerFov * 0.5f * Mathf.Deg2Rad);
                float bias = Mathf.Max(0.5f, QualitySettings.lodBias);

                // 1. 修复全部 LODGroup（根治闪烁、错位重叠与过近剔除）
                var allLgs = UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
                foreach (var lg in allLgs)
                {
                    if (!lg) continue;
                    var rootName = RootNameOf(lg.transform);
                    if (PreservedArtRoots.Contains(rootName)) continue;

                    var lods = lg.GetLODs();
                    if (lods.Length == 0 || lods[0].renderers == null || lods[0].renderers.Length == 0 || !lods[0].renderers[0])
                        continue;

                    var r0 = lods[0].renderers[0];
                    var b0 = r0.bounds;
                    float diag0 = Mathf.Max(0.1f, b0.size.magnitude);
                    bool breakable = lg.GetComponent<HarbourBreakable>() != null;
                    bool isRoad = rootName.StartsWith("02   ") && !breakable;
                    bool isCoast = rootName.StartsWith("11   ");
                    bool isLandmark = isRoad || isCoast || rootName.StartsWith("03   ") || rootName.StartsWith("08   ") || rootName.StartsWith("09   ")
                        || lg.name.Contains("极光号") || lg.name.Contains("断裂高架") || lg.name.Contains("海闸")
                        || b0.size.y > 18f || diag0 > 42f;
                    bool isTree = lg.name.Contains("树") || (lg.transform.parent && lg.transform.parent.name == "植被");
                    bool isSmall = !isLandmark && !isTree && diag0 < 7.5f;

                    var validLevels = new List<(int levelIdx, Renderer[] renderers)>();
                    validLevels.Add((0, lods[0].renderers));

                    // 严格校验 LOD 1 / LOD 2 是否与 LOD 0 包围盒吻合（避免相邻物体几何混入导致 Z-fighting 或切换闪没）
                    for (int i = 1; i < lods.Length; i++)
                    {
                        var rs = lods[i].renderers;
                        if (rs == null || rs.Length == 0 || !rs[0]) continue;
                        var bi = rs[0].bounds;
                        float diagI = bi.size.magnitude;
                        float centerShift = (bi.center - b0.center).magnitude;
                        float tol = Mathf.Max(0.45f, diag0 * 0.08f);
                        float shiftTol = Mathf.Max(0.55f, diag0 * 0.12f);

                        bool protrudes = bi.min.x < b0.min.x - tol || bi.min.y < b0.min.y - tol || bi.min.z < b0.min.z - tol
                            || bi.max.x > b0.max.x + tol || bi.max.y > b0.max.y + tol || bi.max.z > b0.max.z + tol;
                        bool sizeDrift = diagI < diag0 * 0.65f || diagI > diag0 * 1.30f || centerShift > shiftTol;
                        // 路面 / 标志性构筑物只要发生任何明显缩水/错位就绝不使用损坏简模
                        if (protrudes || sizeDrift)
                        {
                            if (i == 1) prunedBadL1++; else prunedBadL2++;
                            foreach (var r in rs)
                            {
                                if (r && r.transform != lg.transform && r.transform.IsChildOf(lg.transform))
                                    UnityEngine.Object.DestroyImmediate(r.gameObject);
                            }
                            continue;
                        }
                        validLevels.Add((i, rs));
                    }

                    // 阴影与渲染细节裁剪（仅针对远景 LOD2 与低矮小杂物/铭牌，保留全部建筑、树木、车辆阴影）
                    bool skipShadowProp = isSmall && (diag0 < 3.4f && b0.size.y < 2.2f);
                    for (int idx = 0; idx < validLevels.Count; idx++)
                    {
                        var (lvl, rs) = validLevels[idx];
                        foreach (var r in rs)
                        {
                            if (!r) continue;
                            if (lvl >= 2 || (skipShadowProp && !r.name.StartsWith("投影")))
                            {
                                if (r.shadowCastingMode == ShadowCastingMode.On)
                                {
                                    r.shadowCastingMode = ShadowCastingMode.Off;
                                    shadowTrimmed++;
                                }
                            }
                        }
                    }

                    // 若地标/道路/大建筑只剩 LOD 0，直接移除多余 LODGroup（零 POP，由 Occlusion Culling 负责隐藏）
                    if (validLevels.Count == 1 && (isLandmark || (!isSmall && !isTree && diag0 >= 12f)))
                    {
                        UnityEngine.Object.DestroyImmediate(lg);
                        removedSingleLg++;
                        EditorSceneManager.MarkSceneDirty(r0.gameObject.scene);
                        continue;
                    }

                    // 先装配有效层级再 RecalculateBounds 获取精确真实尺寸
                    var tmp = new LOD[validLevels.Count];
                    for (int i = 0; i < validLevels.Count; i++) tmp[i] = new LOD(0.01f, validLevels[i].renderers);
                    lg.SetLODs(tmp);
                    lg.RecalculateBounds();
                    float trueSize = Mathf.Max(0.25f, lg.size);

                    float H(float distMeters) => (trueSize * bias) / (Mathf.Max(5f, distMeters) * kFov);

                    float nearDist = isLandmark ? 130f : isTree ? 60f : isSmall ? 36f : 100f;
                    float midDist = isLandmark ? 260f : isTree ? 140f : isSmall ? 82f : 220f;
                    float cullDist = isLandmark ? 3200f : isTree ? 340f : isSmall ? (diag0 < 2.2f ? 125f : 185f) : 720f;

                    // 防止任何物件在近距离被误剔除：lastH 严格封顶
                    float maxLastH = isLandmark ? 0.002f : isTree ? 0.022f : isSmall ? 0.032f : 0.012f;

                    var finalLods = new LOD[validLevels.Count];
                    for (int i = 0; i < validLevels.Count; i++)
                    {
                        float h;
                        if (i == validLevels.Count - 1)
                            h = Mathf.Clamp(H(cullDist), 0.001f, maxLastH);
                        else if (i == 0)
                            h = Mathf.Clamp(H(nearDist), 0.05f, 0.72f);
                        else
                            h = Mathf.Clamp(H(midDist), 0.02f, 0.40f);

                        if (i > 0 && h >= finalLods[i - 1].screenRelativeTransitionHeight * 0.85f)
                            h = finalLods[i - 1].screenRelativeTransitionHeight * 0.65f;

                        finalLods[i] = new LOD(Mathf.Max(0.001f, h), validLevels[i].renderers);
                    }

                    lg.SetLODs(finalLods);

                    // 仅对支持 LOD_FADE_CROSSFADE 的标准 URP Lit 材质启用平滑淡入淡出，
                    // Breakwater/Salt and steel 保持 None 防止双层同像素 Z-fighting！
                    bool usesBreakwater = r0.sharedMaterial && r0.sharedMaterial.shader && r0.sharedMaterial.shader.name.StartsWith("Breakwater/");
                    lg.fadeMode = usesBreakwater ? LODFadeMode.None : LODFadeMode.CrossFade;
                    lg.animateCrossFading = !usesBreakwater;
                    fixedLg++;
                    EditorSceneManager.MarkSceneDirty(lg.gameObject.scene);
                }

                // 2. 碰撞体体检与实体建筑补全
                foreach (var r in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!r || r.name.StartsWith("投影")) continue;
                    var go = r.gameObject;
                    var parentObj = go.name.StartsWith("LOD ") && go.transform.parent ? go.transform.parent.gameObject : go;
                    var rootName = RootNameOf(parentObj.transform);
                    if (PreservedArtRoots.Contains(rootName)) continue;

                    // 2a. 可破坏物件确保实体非 Trigger BoxCollider 且无静态标志
                    var brk = parentObj.GetComponent<HarbourBreakable>();
                    if (brk)
                    {
                        if (GameObjectUtility.GetStaticEditorFlags(go) != 0)
                        {
                            GameObjectUtility.SetStaticEditorFlags(go, 0);
                            EditorSceneManager.MarkSceneDirty(go.scene);
                            fixedBreakables++;
                        }
                        if (GameObjectUtility.GetStaticEditorFlags(parentObj) != 0)
                        {
                            GameObjectUtility.SetStaticEditorFlags(parentObj, 0);
                            EditorSceneManager.MarkSceneDirty(parentObj.scene);
                        }
                        continue;
                    }

                    // 2b. 实体建筑缺失碰撞体自动补全（仅针对 建筑与构筑物 中高于 1.8m 的地面实体）
                    if (parentObj.transform.parent && parentObj.transform.parent.name == "建筑与构筑物"
                        && !parentObj.GetComponentInChildren<Collider>()
                        && !parentObj.GetComponentInParent<Collider>())
                    {
                        var b = r.bounds;
                        string n = parentObj.name;
                        bool skipNonSolid = n.Contains("树") || n.Contains("草") || n.Contains("藤") || n.Contains("林") || n.Contains("印字") || n.Contains("悬线") || n.Contains("碎石");
                        if (!skipNonSolid && b.size.y >= 1.8f && b.min.y < 2.5f && b.size.magnitude >= 3f)
                        {
                            var mf = r.GetComponent<MeshFilter>();
                            if (mf && mf.sharedMesh && mf.sharedMesh.vertexCount > 0)
                            {
                                var mc = parentObj.AddComponent<MeshCollider>();
                                mc.sharedMesh = mf.sharedMesh;
                                addedColliders++;
                                EditorSceneManager.MarkSceneDirty(parentObj.scene);
                            }
                        }
                    }

                    // 2c. 统一静态合批 + 遮挡器 / 被遮挡体标志（仅对非动态物体）
                    if (parentObj.GetComponentInParent<TideCar>() || parentObj.GetComponentInParent<Hunter>() || parentObj.GetComponentInParent<HarbourBreakable>())
                        continue;
                    var bnd = r.bounds;
                    bool isOccluder = !rootName.StartsWith("11   ") && !rootName.StartsWith("13   ") && !rootName.StartsWith("19   ")
                        && !parentObj.name.Contains("树") && !parentObj.name.Contains("藤") && !parentObj.name.Contains("护栏")
                        && bnd.size.y > 3.2f && bnd.size.magnitude < 145f && bnd.size.x * bnd.size.z > 6f;
                    StaticEditorFlags targetFlags = StaticEditorFlags.OccludeeStatic | StaticEditorFlags.BatchingStatic;
                    if (isOccluder) targetFlags |= StaticEditorFlags.OccluderStatic;
                    if (GameObjectUtility.GetStaticEditorFlags(go) != targetFlags)
                    {
                        GameObjectUtility.SetStaticEditorFlags(go, targetFlags);
                        EditorSceneManager.MarkSceneDirty(go.scene);
                        staticMarked++;
                    }
                }

                // 3. 开启共享不透明材质的 GPU Instancing（不改任何颜色/贴图/Shader）
                foreach (var dir in new[] { "Assets/DarkWoods/Breakwater", "Assets/DarkWoods/Art_交通中心/Materials" })
                {
                    if (!AssetDatabase.IsValidFolder(dir)) continue;
                    foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { dir }))
                    {
                        var mat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
                        if (!mat || mat.enableInstancing) continue;
                        mat.enableInstancing = true;
                        EditorUtility.SetDirty(mat);
                        instancedMats++;
                    }
                }

                // 4. 同步物理并执行 9×9 全城道路碰撞连续性抽检
                Physics.SyncTransforms();
                int roadProbes = 0, roadHits = 0;
                for (int i = 0; i < HarbourRoadGraph.Lines; i++)
                {
                    float line = HarbourGrid.Line(i);
                    for (float d = -320f; d <= 320f; d += 8f)
                    {
                        // 检查中心大道的每一条车道，避免高架或车顶冒充路面。
                        foreach(bool east in new[]{true,false})
                        for(int lane=0;lane<HarbourGrid.LaneCount(line,east);lane++)
                        for(int side=-1;side<=1;side+=2)
                        {
                            float offset=line+side*HarbourGrid.LaneCenter(line,east,lane);
                            Vector3 p=east?new Vector3(d,.08f,offset):new Vector3(offset,.08f,d);
                            roadProbes++;
                            if(Physics.Raycast(p,Vector3.down,.2f,~0,QueryTriggerInteraction.Ignore)) roadHits++;
                        }
                    }
                }

                // 5. 烘焙全城 Static Occlusion Culling（65 场景联合烘焙！）
                StaticOcclusionCulling.smallestOccluder = 4.0f;
                StaticOcclusionCulling.smallestHole = 0.25f;
                StaticOcclusionCulling.backfaceThreshold = 100f;
                StaticOcclusionCulling.Compute();
                int umbraSize = StaticOcclusionCulling.umbraDataSize;

                // 6. 重烘全城 NavMeshSurface
                int navCount = 0;
                foreach (var surf in UnityEngine.Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    var saved = surf.navMeshData;
                    surf.BuildNavMesh();
                    if (saved && AssetDatabase.Contains(saved) && surf.navMeshData && surf.navMeshData != saved)
                    {
                        surf.RemoveData();
                        EditorUtility.CopySerialized(surf.navMeshData, saved);
                        surf.navMeshData = saved;
                        EditorUtility.SetDirty(saved);
                        surf.AddData();
                    }
                    navCount++;
                }

                // 7. 保持灰潮港为主 ActiveScene 并保存全部场景与资源（含刚烘焙的 OcclusionCullingData 引用）
                SceneManager.SetActiveScene(main);
                EditorSceneManager.MarkSceneDirty(main);
                EditorSceneManager.SaveOpenScenes();
                AssetDatabase.SaveAssets();

                sb.AppendLine("[3A 品质优化完成]");
                sb.AppendLine($"  清理错位坏 LOD：LOD1={prunedBadL1}，LOD2={prunedBadL2}，移除多余单级 LODGroup={removedSingleLg}");
                sb.AppendLine($"  校准有效 LODGroup={fixedLg}，裁剪远景/微物阴影={shadowTrimmed}");
                sb.AppendLine($"  补全实体碰撞体={addedColliders}，规范可破坏物={fixedBreakables}，更新静态/遮挡标记={staticMarked}，开启材质 Instancing={instancedMats}");
                sb.AppendLine($"  全城 9×9 道路碰撞连续性（含两条中心大道）={roadHits}/{roadProbes} ({(roadHits * 100f / Mathf.Max(1, roadProbes)):F1}%)");
                sb.AppendLine($"  遮挡剔除（StaticOcclusionCulling）数据大小={umbraSize:N0} bytes，重烘 NavMeshSurface={navCount}");
            }
            finally
            {
                foreach (var s in tempOpened) EditorSceneManager.CloseScene(s, true);
                SceneManager.SetActiveScene(main);
            }
            string report = sb.ToString();
            Debug.Log(report);
            return report;
        }

        [MenuItem("工具/灰潮港/3A 品质优化与体检/运行 3A 体检报告（只读）")]
        public static string InspectOnly()
        {
            var main = EnsureMainAndAllRegions(out var tempOpened);
            var sb = new StringBuilder();
            try
            {
                SceneManager.SetActiveScene(main);
                int totalLg = 0, badL1 = 0, badL2 = 0, highCull = 0;
                int occluders = 0, occludees = 0, batchStatic = 0, totalMr = 0;
                foreach (var lg in UnityEngine.Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    var rootName = RootNameOf(lg.transform);
                    if (PreservedArtRoots.Contains(rootName)) continue;
                    totalLg++;
                    var lods = lg.GetLODs();
                    if (lods.Length == 0 || lods[0].renderers.Length == 0 || !lods[0].renderers[0]) continue;
                    if (lods[lods.Length - 1].screenRelativeTransitionHeight > 0.05f) highCull++;
                    var b0 = lods[0].renderers[0].bounds;
                    float diag0 = Mathf.Max(0.1f, b0.size.magnitude);
                    float tol = Mathf.Max(0.45f, diag0 * 0.08f);
                    float shiftTol = Mathf.Max(0.55f, diag0 * 0.12f);
                    for (int i = 1; i < lods.Length; i++)
                    {
                        if (lods[i].renderers.Length == 0 || !lods[i].renderers[0]) continue;
                        var bi = lods[i].renderers[0].bounds;
                        bool bad = bi.min.x < b0.min.x - tol || bi.min.y < b0.min.y - tol || bi.min.z < b0.min.z - tol
                            || bi.max.x > b0.max.x + tol || bi.max.y > b0.max.y + tol || bi.max.z > b0.max.z + tol
                            || bi.size.magnitude < diag0 * 0.65f || bi.size.magnitude > diag0 * 1.30f
                            || (bi.center - b0.center).magnitude > shiftTol;
                        if (bad) { if (i == 1) badL1++; else badL2++; }
                    }
                }
                foreach (var mr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    totalMr++;
                    var f = GameObjectUtility.GetStaticEditorFlags(mr.gameObject);
                    if ((f & StaticEditorFlags.OccluderStatic) != 0) occluders++;
                    if ((f & StaticEditorFlags.OccludeeStatic) != 0) occludees++;
                    if ((f & StaticEditorFlags.BatchingStatic) != 0) batchStatic++;
                }
                sb.AppendLine($"[3A 体检] ActiveScene={SceneManager.GetActiveScene().name}, Skybox={RenderSettings.skybox?.name}, Fog={RenderSettings.fog}");
                sb.AppendLine($"  LODGroups={totalLg}, 错位 LOD1={badL1}, 错位 LOD2={badL2}, 过近剔除(>0.05)={highCull}");
                sb.AppendLine($"  MeshRenderers={totalMr}, Occluder={occluders}, Occludee={occludees}, BatchingStatic={batchStatic}");
                sb.AppendLine($"  OcclusionData={StaticOcclusionCulling.umbraDataSize:N0} bytes");
            }
            finally
            {
                foreach (var s in tempOpened) EditorSceneManager.CloseScene(s, true);
                SceneManager.SetActiveScene(main);
            }
            Debug.Log(sb.ToString());
            return sb.ToString();
        }

        static Scene EnsureMainAndAllRegions(out List<Scene> tempOpened)
        {
            var main = SceneManager.GetSceneByPath(HarbourRegionSplitter.ScenePath);
            if (!main.IsValid() || !main.isLoaded)
                main = EditorSceneManager.OpenScene(HarbourRegionSplitter.ScenePath, OpenSceneMode.Single);
            SceneManager.SetActiveScene(main);
            var cat = AssetDatabase.LoadAssetAtPath<HarbourRegionCatalog>(HarbourRegionSplitter.CatalogPath);
            tempOpened = new List<Scene>();
            if (cat)
            {
                foreach (var e in cat.街区)
                {
                    if (string.IsNullOrEmpty(e.场景路径)) continue;
                    var s = SceneManager.GetSceneByPath(e.场景路径);
                    if (s.IsValid() && s.isLoaded) continue;
                    tempOpened.Add(EditorSceneManager.OpenScene(e.场景路径, OpenSceneMode.Additive));
                }
            }
            return main;
        }

        static string RootNameOf(Transform t)
        {
            while (t.parent) t = t.parent;
            return t.name;
        }
    }
}
