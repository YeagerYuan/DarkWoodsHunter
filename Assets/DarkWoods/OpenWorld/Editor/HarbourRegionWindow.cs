using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.ProBuilder;
using UnityEngine.ProBuilder.MeshOperations;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    // 灰潮港区域编辑器：二维 8×8 街区网格选区、单街区聚焦编辑、从此街区直接测试、
    // ProBuilder 建筑转换与统一写实材质处理、特殊区域放置与替换。
    [InitializeOnLoad]
    public sealed class HarbourRegionWindow : EditorWindow
    {
        const string MainScenePath = HarbourRegionSplitter.ScenePath;
        const string CatalogPath = HarbourRegionSplitter.CatalogPath;
        const string SaltMatPath = "Assets/DarkWoods/Breakwater/盐蚀混凝土与烤漆.mat";
        const string MapTexPath = "Assets/DarkWoods/OpenWorld/Resources/HarbourMap.png";

        static readonly string[] MaterialPresets =
        {
            "0 · 风化混凝土（墙体/主构筑）",
            "1 · 深灰钢构 / 工业骨架",
            "2 · 浅灰水泥抹灰",
            "3 · 暗红锈蚀钢板",
            "4 · 沥青 / 深色铺装",
            "6 · 警示黄甲板漆",
            "7 · 深色涂装金属"
        };
        static readonly byte[] MaterialPresetIds = { 0, 1, 2, 3, 4, 6, 7 };

        HarbourRegionCatalog catalog;
        Texture2D mapBg;
        int selCol = 3, selRow = 3; // 默认 D4
        bool testOnlySelected;
        int matPresetIdx;
        int zoneIdx;
        SpecialZoneDefinition[] zoneDefs = Array.Empty<SpecialZoneDefinition>();
        Vector2 rightScroll;
        string statusMsg = "";

        static HarbourRegionWindow()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode)
                {
                    SessionState.EraseString(HarbourWorld.TestRegionKey);
                    SessionState.EraseBool(HarbourWorld.TestOnlyKey);
                }
            };
        }

        [MenuItem("工具/灰潮港/区域编辑器")]
        public static void Open()
        {
            var win = GetWindow<HarbourRegionWindow>("灰潮港区域编辑器");
            win.minSize = new Vector2(820, 560);
            win.Show();
        }

        void OnEnable()
        {
            ReloadAssets();
        }

        void ReloadAssets()
        {
            catalog = AssetDatabase.LoadAssetAtPath<HarbourRegionCatalog>(CatalogPath);
            mapBg = AssetDatabase.LoadAssetAtPath<Texture2D>(MapTexPath);
            zoneDefs = AssetDatabase.FindAssets("t:SpecialZoneDefinition")
                .Select(g => AssetDatabase.LoadAssetAtPath<SpecialZoneDefinition>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(d => d != null)
                .OrderBy(d => d.名称)
                .ToArray();
            if (zoneIdx >= zoneDefs.Length) zoneIdx = 0;
        }

        void OnGUI()
        {
            if (!catalog) ReloadAssets();
            if (!catalog)
            {
                EditorGUILayout.HelpBox("尚未找到灰潮港区域目录（Assets/DarkWoods/OpenWorld/灰潮港区域目录.asset）。\n请先执行「工具 → 灰潮港 → 区域拆分 → 执行街区拆分」。", MessageType.Warning);
                if (GUILayout.Button("重新检测", GUILayout.Height(30))) ReloadAssets();
                return;
            }

            DrawTopBar();
            EditorGUILayout.BeginHorizontal();
            DrawGridPanel();
            DrawInspectorPanel();
            EditorGUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(statusMsg))
                EditorGUILayout.HelpBox(statusMsg, MessageType.Info);
        }

        void DrawTopBar()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("灰潮港 · 64 街区（8×8 · 80m 网格）", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("打开全部街区", EditorStyles.toolbarButton, GUILayout.Width(96))) OpenAllRegions();
            if (GUILayout.Button("仅保留主场景", EditorStyles.toolbarButton, GUILayout.Width(96))) CloseAllRegions();
            if (GUILayout.Button("保存全部场景", EditorStyles.toolbarButton, GUILayout.Width(96)))
            {
                EditorSceneManager.SaveOpenScenes();
                AssetDatabase.SaveAssets();
                statusMsg = "已保存所有已打开的场景与资源。";
            }
            if (GUILayout.Button("刷新", EditorStyles.toolbarButton, GUILayout.Width(50))) ReloadAssets();
            EditorGUILayout.EndHorizontal();
        }

        void DrawGridPanel()
        {
            float size = Mathf.Clamp(Mathf.Min(position.width - 370, position.height - 90), 320, 560);
            EditorGUILayout.BeginVertical(GUILayout.Width(size + 32));
            GUILayout.Space(8);
            var rect = GUILayoutUtility.GetRect(size + 24, size + 24, GUILayout.ExpandWidth(false));
            var gridRect = new Rect(rect.x + 22, rect.y + 4, size, size);

            if (mapBg)
            {
                // 地图覆盖 [-360..360] x [-430..360]，8x8 城区覆盖 [-320..320] x [-320..320]
                float u0 = (40f) / 720f, u1 = (680f) / 720f;
                float v0 = (110f) / 790f, v1 = (750f) / 790f;
                GUI.DrawTextureWithTexCoords(gridRect, mapBg, new Rect(u0, v0, u1 - u0, v1 - v0));
                EditorGUI.DrawRect(gridRect, new Color(0.05f, 0.07f, 0.09f, 0.35f));
            }
            else
            {
                EditorGUI.DrawRect(gridRect, new Color(0.11f, 0.13f, 0.16f, 1f));
            }

            float cell = size / 8f;
            var labelStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                normal = { textColor = Color.white }
            };
            var badgeStyle = new GUIStyle(EditorStyles.miniLabel)
            {
                alignment = TextAnchor.LowerCenter,
                fontSize = 10,
                normal = { textColor = new Color(1, 0.92f, 0.72f) }
            };

            float avenue = HarbourGrid.Layout.eastWest.Half * 2 * cell / HarbourGrid.Cell;
            float north = HarbourGrid.Layout.northSouth.Half * 2 * cell / HarbourGrid.Cell;
            var street = new Color(.91f,.77f,.45f,.22f);
            EditorGUI.DrawRect(new Rect(gridRect.x,gridRect.center.y-avenue/2,size,avenue),street);
            EditorGUI.DrawRect(new Rect(gridRect.center.x-north/2,gridRect.y,north,size),street);
            // 行标（北 8 → 南 1）与列标（西 A → 东 H）
            for (int r = 0; r < 8; r++)
            {
                int drawRow = 7 - r;
                GUI.Label(new Rect(rect.x, gridRect.y + drawRow * cell, 20, cell), (r + 1).ToString(), labelStyle);
            }
            for (int c = 0; c < 8; c++)
                GUI.Label(new Rect(gridRect.x + c * cell, gridRect.yMax + 2, cell, 18), ((char)('A' + c)).ToString(), labelStyle);

            for (int c = 0; c < 8; c++)
            {
                for (int r = 0; r < 8; r++)
                {
                    int drawRow = 7 - r;
                    var plot = HarbourGrid.Plot(c, r);
                    float ppm = cell / HarbourGrid.Cell;
                    var cr = new Rect(gridRect.x + (plot.xMin-HarbourGrid.Origin)*ppm,
                        gridRect.y + (HarbourGrid.Max-plot.yMax)*ppm, plot.width*ppm, plot.height*ppm);
                    var entry = catalog.Find(c, r);
                    bool opened = entry != null && IsSceneOpen(entry.场景路径);
                    bool selected = c == selCol && r == selRow;
                    bool blocked = entry != null && entry.禁止特殊区域;
                    bool special = entry != null && entry.特殊区域 != null;

                    Color fill = special ? new Color(0.75f, 0.16f, 0.16f, 0.65f)
                        : blocked ? new Color(0.55f, 0.36f, 0.10f, 0.55f)
                        : new Color(0.16f, 0.22f, 0.26f, 0.45f);
                    EditorGUI.DrawRect(cr, fill);

                    if (opened) DrawBorder(cr, new Color(0.22f, 0.85f, 0.72f, 0.95f), 2f);
                    if (selected) DrawBorder(cr, Color.white, 2.5f);

                    string key = HarbourGrid.Key(c, r);
                    string tip = key + (special ? $"\n特殊区域：{entry.特殊区域.名称}" : blocked ? $"\n禁止特殊区域：{entry.禁止原因}" : "\n可编辑 / 可替换特殊区域");
                    if (GUI.Button(cr, new GUIContent("", tip), GUIStyle.none))
                    {
                        selCol = c; selRow = r;
                        if (Event.current.clickCount == 2) OpenSingleRegion(c, r);
                    }

                    GUI.Label(new Rect(cr.x, cr.y + 4, cr.width, cr.height * 0.5f), key, labelStyle);
                    if (special) GUI.Label(cr, "特殊", badgeStyle);
                    else if (blocked) GUI.Label(cr, "禁", badgeStyle);
                    else if (opened) GUI.Label(cr, "已开", badgeStyle);
                }
            }

            GUILayout.Space(6);
            EditorGUILayout.BeginHorizontal();
            Legend(new Color(0.22f, 0.85f, 0.72f), "青框=已加载");
            Legend(new Color(0.75f, 0.16f, 0.16f), "红=特殊区域");
            Legend(new Color(0.55f, 0.36f, 0.10f), "琥珀=跨区禁放");
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox("提示：单击选中街区；双击立即打开并聚焦编辑该街区。", MessageType.None);
            EditorGUILayout.EndVertical();
        }

        void DrawInspectorPanel()
        {
            var entry = catalog.Find(selCol, selRow);
            string key = HarbourGrid.Key(selCol, selRow);
            var center = HarbourGrid.BlockCenter(selCol, selRow);

            rightScroll = EditorGUILayout.BeginScrollView(rightScroll, GUILayout.ExpandWidth(true));
            GUILayout.Space(8);

            // 1. 基本信息
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField($"街区 {key}", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"世界中心：({center.x:F0}, {center.z:F0})    尺寸：69m × 69m");
            if (entry != null)
            {
                EditorGUILayout.LabelField($"子场景：{entry.场景路径}", EditorStyles.miniLabel);
                EditorGUILayout.LabelField($"当前状态：{(IsSceneOpen(entry.场景路径) ? "已在编辑器打开" : "未打开")}");
            }
            EditorGUILayout.EndVertical();

            GUILayout.Space(6);

            // 2. 区域编辑与测试
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("一、单街区编辑与测试", EditorStyles.boldLabel);
            if (GUILayout.Button($"打开并聚焦编辑 街区 {key}（仅加载此街区）", GUILayout.Height(30)))
                OpenSingleRegion(selCol, selRow);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("定位 Scene 镜头到此街区", GUILayout.Height(24))) FocusSceneView(selCol, selRow);
            if (GUILayout.Button("选中街区根节点", GUILayout.Height(24))) SelectRegionRoot(selCol, selRow);
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(4);
            testOnlySelected = EditorGUILayout.ToggleLeft("测试时仅加载此街区（启动极快，周边为空）", testOnlySelected);
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if (GUILayout.Button($"从此街区测试（Play → 直接出生在 {key}）", GUILayout.Height(32)))
                    TestFromRegion(selCol, selRow, testOnlySelected);
            }
            EditorGUILayout.EndVertical();

            GUILayout.Space(6);

            // 3. ProBuilder 建筑编辑 & 写实美术处理
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("二、ProBuilder 编辑与灰潮港美术统一", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("可把任意独立建筑转为 ProBuilder 编辑，再一键套用灰潮港写实材质（绝不改变物体位置）。", EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("选中物体 → 转 ProBuilder", GUILayout.Height(28))) ConvertSelectionToProBuilder();
            if (GUILayout.Button($"在 {key} 新建白盒建筑", GUILayout.Height(28))) CreateWhiteboxBuilding(selCol, selRow);
            EditorGUILayout.EndHorizontal();

            GUILayout.Space(4);
            matPresetIdx = EditorGUILayout.Popup("写实材质档位", matPresetIdx, MaterialPresets);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("统一处理选中物体材质", GUILayout.Height(26)))
                ApplyRealisticTreatment(Selection.gameObjects, MaterialPresetIds[matPresetIdx]);
            if (GUILayout.Button($"处理 {key} 内全部 ProBuilder", GUILayout.Height(26)))
                ApplyTreatmentToRegionProBuilders(selCol, selRow, MaterialPresetIds[matPresetIdx]);
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            GUILayout.Space(6);

            // 4. 特殊区域替换
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("三、特殊区域替换（如：叹息之柱）", EditorStyles.boldLabel);
            if (entry != null && entry.禁止特殊区域)
            {
                EditorGUILayout.HelpBox($"此街区禁止放置特殊区域：\n{entry.禁止原因}", MessageType.Warning);
            }
            else if (entry != null)
            {
                if (entry.特殊区域)
                    EditorGUILayout.HelpBox($"当前已放置特殊区域：{entry.特殊区域.名称}\n目标战斗场景：{entry.特殊区域.战斗关卡场景}", MessageType.Info);

                if (zoneDefs.Length == 0)
                {
                    EditorGUILayout.HelpBox("尚未找到 SpecialZoneDefinition 配置资产。可点击「工具 → 灰潮港 → 生成默认特殊区域配置」一键生成。", MessageType.None);
                }
                else
                {
                    zoneIdx = EditorGUILayout.Popup("选择特殊区域", zoneIdx, zoneDefs.Select(d => $"{d.名称}（{d.过场副标题}）").ToArray());
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("放置 / 替换到此街区", GUILayout.Height(28)))
                    {
                        if (PlaceSpecialZone(key, zoneDefs[zoneIdx], out string msg)) statusMsg = msg;
                        else EditorUtility.DisplayDialog("无法放置特殊区域", msg, "确定");
                    }
                    using (new EditorGUI.DisabledScope(!entry.特殊区域))
                    {
                        if (GUILayout.Button("恢复原街区", GUILayout.Height(28), GUILayout.Width(100)))
                        {
                            if (RemoveSpecialZone(key, out string msg)) statusMsg = msg;
                            else EditorUtility.DisplayDialog("操作失败", msg, "确定");
                        }
                    }
                    EditorGUILayout.EndHorizontal();
                }
            }
            EditorGUILayout.EndVertical();

            EditorGUILayout.EndScrollView();
        }

        static void DrawBorder(Rect r, Color c, float t)
        {
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, t), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - t, r.width, t), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, t, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        static void Legend(Color c, string text)
        {
            var r = GUILayoutUtility.GetRect(12, 12, GUILayout.ExpandWidth(false));
            r.y += 3;
            EditorGUI.DrawRect(r, c);
            GUILayout.Label(text, EditorStyles.miniLabel, GUILayout.ExpandWidth(false));
            GUILayout.Space(8);
        }

        static bool IsSceneOpen(string path)
        {
            var s = SceneManager.GetSceneByPath(path);
            return s.IsValid() && s.isLoaded;
        }

        static bool EnsureMainSceneOpen()
        {
            var main = SceneManager.GetSceneByPath(MainScenePath);
            if (main.IsValid() && main.isLoaded) return true;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            return true;
        }

        void OpenSingleRegion(int col, int row)
        {
            var entry = catalog.Find(col, row);
            if (entry == null) return;
            if (!EnsureMainSceneOpen()) return;

            var toClose = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (sc.path != MainScenePath && sc.path != entry.场景路径) toClose.Add(sc);
            }
            if (toClose.Any(s => s.isDirty) && !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(toClose.ToArray())) return;
            foreach (var sc in toClose) EditorSceneManager.CloseScene(sc, true);

            var target = SceneManager.GetSceneByPath(entry.场景路径);
            if (!target.IsValid() || !target.isLoaded)
                target = EditorSceneManager.OpenScene(entry.场景路径, OpenSceneMode.Additive);
            // 始终保持灰潮港主场景为 ActiveScene，确保天空盒、雾效、全局光照与反射完全沿用原场景渲染！
            var main = SceneManager.GetSceneByPath(MainScenePath);
            if (main.IsValid() && main.isLoaded) SceneManager.SetActiveScene(main);
            FocusSceneView(col, row);
            SelectRegionRoot(col, row);
            statusMsg = $"已聚焦打开 街区 {entry.Key}（主场景照明保持不变，其余 63 个街区已关闭以减少干扰）。";
        }

        void OpenAllRegions()
        {
            if (!EnsureMainSceneOpen()) return;
            foreach (var e in catalog.街区)
            {
                if (string.IsNullOrEmpty(e.场景路径) || IsSceneOpen(e.场景路径)) continue;
                EditorSceneManager.OpenScene(e.场景路径, OpenSceneMode.Additive);
            }
            var main = SceneManager.GetSceneByPath(MainScenePath);
            if (main.IsValid()) SceneManager.SetActiveScene(main);
            statusMsg = "已叠加加载全部 64 个街区子场景。";
        }

        void CloseAllRegions()
        {
            var toClose = new List<Scene>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                var sc = SceneManager.GetSceneAt(i);
                if (sc.path != MainScenePath) toClose.Add(sc);
            }
            if (toClose.Any(s => s.isDirty) && !EditorSceneManager.SaveModifiedScenesIfUserWantsTo(toClose.ToArray())) return;
            foreach (var sc in toClose) EditorSceneManager.CloseScene(sc, true);
            statusMsg = "已关闭所有街区子场景，仅保留灰潮港主场景。";
        }

        static void FocusSceneView(int col, int row)
        {
            var sv = SceneView.lastActiveSceneView;
            if (!sv) return;
            var center = HarbourGrid.BlockCenter(col, row) + Vector3.up * 6f;
            sv.LookAt(center, Quaternion.Euler(42, 35, 0), 75f);
            sv.Repaint();
        }

        void SelectRegionRoot(int col, int row)
        {
            var entry = catalog.Find(col, row);
            if (entry == null) return;
            var sc = SceneManager.GetSceneByPath(entry.场景路径);
            if (!sc.IsValid() || !sc.isLoaded) return;
            var roots = sc.GetRootGameObjects();
            if (roots.Length > 0) Selection.activeGameObject = roots[0];
        }

        void TestFromRegion(int col, int row, bool onlyThis)
        {
            var entry = catalog.Find(col, row);
            if (entry == null) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (!EnsureMainSceneOpen()) return;
            // 关闭其它已开子场景，避免主场景重复加载
            CloseAllRegions();
            SessionState.SetString(HarbourWorld.TestRegionKey, entry.Key);
            SessionState.SetBool(HarbourWorld.TestOnlyKey, onlyThis);
            EditorApplication.isPlaying = true;
            statusMsg = $"正在从 街区 {entry.Key} 启动测试...";
        }

        // ---------- ProBuilder 转换与灰潮港写实美术处理 ----------
        void ConvertSelectionToProBuilder()
        {
            var targets = Selection.gameObjects;
            if (targets == null || targets.Length == 0)
            {
                statusMsg = "请先在 Hierarchy 或 Scene 中选中要转换的建筑或物体。";
                return;
            }
            int converted = 0;
            var newSel = new List<GameObject>();
            foreach (var raw in targets)
            {
                var pb = ConvertOneToProBuilder(raw);
                if (pb) { converted++; newSel.Add(pb.gameObject); }
            }
            if (newSel.Count > 0) Selection.objects = newSel.ToArray();
            statusMsg = converted > 0 ? $"已将 {converted} 个物体转为 ProBuilder 可编辑模型（保持原位置与碰撞体）。" : "选中的物体中没有可转换的网格。";
        }

        public static ProBuilderMesh ConvertOneToProBuilder(GameObject go)
        {
            if (!go) return null;
            var existing = go.GetComponent<ProBuilderMesh>();
            if (existing) return existing;

            // 若选中的是 LODGroup 父物体，提取 LOD 0 的 Mesh 与 Material
            Transform lod0 = go.transform.Find("LOD 0");
            MeshFilter mf = lod0 ? lod0.GetComponent<MeshFilter>() : go.GetComponent<MeshFilter>();
            MeshRenderer mr = lod0 ? lod0.GetComponent<MeshRenderer>() : go.GetComponent<MeshRenderer>();
            if (!mf || !mf.sharedMesh) return null;

            Mesh srcMesh = mf.sharedMesh;
            Material[] srcMats = mr ? mr.sharedMaterials : Array.Empty<Material>();
            Matrix4x4 rel = lod0 ? go.transform.worldToLocalMatrix * lod0.localToWorldMatrix : Matrix4x4.identity;

            // 拷贝一份可读且已烘焙相对矩阵的临时 Mesh，避免修改原始 .bwmesh 资源
            var copy = new Mesh { name = go.name + "_PB" };
            var verts = srcMesh.vertices;
            if (rel != Matrix4x4.identity)
                for (int i = 0; i < verts.Length; i++) verts[i] = rel.MultiplyPoint3x4(verts[i]);
            copy.vertices = verts;
            copy.normals = srcMesh.normals;
            copy.colors32 = srcMesh.colors32;
            copy.uv = srcMesh.uv;
            copy.subMeshCount = srcMesh.subMeshCount;
            for (int s = 0; s < srcMesh.subMeshCount; s++) copy.SetTriangles(srcMesh.GetTriangles(s), s);
            copy.RecalculateBounds();

            Undo.RegisterFullObjectHierarchyUndo(go, "转为 ProBuilder 编辑");
            if (lod0)
            {
                var lg = go.GetComponent<LODGroup>();
                if (lg) Undo.DestroyObjectImmediate(lg);
                var toRemove = new List<GameObject>();
                foreach (Transform ch in go.transform)
                    if (ch.name.StartsWith("LOD ")) toRemove.Add(ch.gameObject);
                foreach (var ch in toRemove) Undo.DestroyObjectImmediate(ch);
            }

            if (!go.GetComponent<MeshFilter>()) Undo.AddComponent<MeshFilter>(go);
            if (!go.GetComponent<MeshRenderer>()) Undo.AddComponent<MeshRenderer>(go);
            var pb = Undo.AddComponent<ProBuilderMesh>(go);
            var importer = new MeshImporter(copy, srcMats, pb);
            importer.Import(new MeshImportSettings { quads = true, smoothing = true, smoothingAngle = 35f });
            pb.ToMesh();
            pb.Refresh();
            DestroyImmediate(copy);

            var mc = go.GetComponent<MeshCollider>();
            if (!mc && !go.GetComponent<BoxCollider>()) mc = Undo.AddComponent<MeshCollider>(go);
            if (mc) mc.sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;

            EditorSceneManager.MarkSceneDirty(go.scene);
            return pb;
        }

        void CreateWhiteboxBuilding(int col, int row)
        {
            var entry = catalog.Find(col, row);
            if (entry == null) return;
            if (!IsSceneOpen(entry.场景路径)) OpenSingleRegion(col, row);
            var sc = SceneManager.GetSceneByPath(entry.场景路径);
            var region = sc.GetRootGameObjects().Select(g => g.GetComponent<HarbourRegion>()).FirstOrDefault(r => r != null);
            if (!region || !region.街区内容) return;

            Transform parent = region.街区内容.Find("建筑与构筑物") ?? region.街区内容;
            var pb = ShapeGenerator.GenerateCube(PivotLocation.Center, new Vector3(12f, 10f, 12f));
            pb.name = $"新建白盒建筑_{entry.Key}";
            SceneManager.MoveGameObjectToScene(pb.gameObject, sc);
            pb.transform.SetParent(parent, false);
            var pos = HarbourGrid.BlockCenter(col, row) + Vector3.up * 5.2f;
            pb.transform.position = pos;
            pb.gameObject.AddComponent<MeshCollider>().sharedMesh = pb.GetComponent<MeshFilter>().sharedMesh;
            ApplyRealisticTreatment(new[] { pb.gameObject }, MaterialPresetIds[matPresetIdx]);
            Undo.RegisterCreatedObjectUndo(pb.gameObject, "新建白盒建筑");
            Selection.activeGameObject = pb.gameObject;
            EditorSceneManager.MarkSceneDirty(sc);
            statusMsg = $"已在 街区 {entry.Key} 创建 ProBuilder 白盒建筑，可直接编辑形状与位置。";
        }

        public static int ApplyRealisticTreatment(GameObject[] targets, byte matId)
        {
            if (targets == null || targets.Length == 0) return 0;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(SaltMatPath);
            if (!mat) { Debug.LogError("未找到灰潮港共享材质：" + SaltMatPath); return 0; }

            var col32 = new Color32(168, 168, 168, (byte)(matId & 0x0F));
            var colLin = new Color(col32.r / 255f, col32.g / 255f, col32.b / 255f, col32.a / 255f);
            int count = 0;

            foreach (var root in targets)
            {
                if (!root) continue;
                var pbs = root.GetComponentsInChildren<ProBuilderMesh>(true);
                if (pbs.Length > 0)
                {
                    foreach (var pb in pbs)
                    {
                        Undo.RecordObject(pb, "灰潮港写实美术处理");
                        var mr = pb.GetComponent<MeshRenderer>();
                        if (mr)
                        {
                            Undo.RecordObject(mr, "灰潮港写实美术处理");
                            var mats = new Material[Mathf.Max(1, mr.sharedMaterials.Length)];
                            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                            mr.sharedMaterials = mats;
                            mr.shadowCastingMode = ShadowCastingMode.On;
                            mr.receiveShadows = true;
                        }
                        var colors = Enumerable.Repeat(colLin, pb.vertexCount).ToArray();
                        pb.colors = colors;
                        pb.ToMesh();
                        pb.Refresh();
                        var mc = pb.GetComponent<MeshCollider>();
                        if (mc) mc.sharedMesh = pb.GetComponent<MeshFilter>().sharedMesh;
                        if (!pb.GetComponent<HarbourBreakable>())
                            GameObjectUtility.SetStaticEditorFlags(pb.gameObject, StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic);
                        EditorSceneManager.MarkSceneDirty(pb.gameObject.scene);
                        count++;
                    }
                    continue;
                }

                // 普通 MeshRenderer 物体：仅赋材质与更新碰撞体，绝不修改 Transform
                foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
                {
                    Undo.RecordObject(mr, "灰潮港写实美术处理");
                    var mats = new Material[Mathf.Max(1, mr.sharedMaterials.Length)];
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    mr.sharedMaterials = mats;
                    EditorSceneManager.MarkSceneDirty(mr.gameObject.scene);
                    count++;
                }
            }
            return count;
        }

        void ApplyTreatmentToRegionProBuilders(int col, int row, byte matId)
        {
            var entry = catalog.Find(col, row);
            if (entry == null) return;
            var sc = SceneManager.GetSceneByPath(entry.场景路径);
            if (!sc.IsValid() || !sc.isLoaded) { statusMsg = $"请先打开 街区 {entry.Key}。"; return; }
            var pbs = sc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ProBuilderMesh>(true)).Select(p => p.gameObject).ToArray();
            int n = ApplyRealisticTreatment(pbs, matId);
            statusMsg = n > 0 ? $"已为 街区 {entry.Key} 中 {n} 个 ProBuilder 物体应用灰潮港写实材质（位置未改动）。" : $"街区 {entry.Key} 中暂无 ProBuilder 物体。";
        }

        // ---------- 特殊区域放置与恢复（供编辑器 UI 与自动化脚本共用） ----------
        public static bool PlaceSpecialZone(string key, SpecialZoneDefinition def, out string message)
        {
            var cat = AssetDatabase.LoadAssetAtPath<HarbourRegionCatalog>(CatalogPath);
            if (!cat) { message = "未找到灰潮港区域目录。"; return false; }
            var entry = cat.街区.Find(e => e.Key == key);
            if (entry == null) { message = $"未找到街区 {key}。"; return false; }
            if (entry.禁止特殊区域) { message = $"街区 {key} 禁止放置特殊区域：{entry.禁止原因}"; return false; }
            if (!def || !def.外观预制体) { message = "特殊区域配置缺少外观预制体。"; return false; }

            bool wasOpen = IsSceneOpen(entry.场景路径);
            var sc = wasOpen ? SceneManager.GetSceneByPath(entry.场景路径) : EditorSceneManager.OpenScene(entry.场景路径, OpenSceneMode.Additive);
            var region = sc.GetRootGameObjects().Select(g => g.GetComponent<HarbourRegion>()).FirstOrDefault(r => r != null);
            if (!region) { message = $"街区 {key} 缺少 HarbourRegion 组件。"; return false; }

            if (region.街区内容) region.街区内容.gameObject.SetActive(false);
            if (!region.特殊区域位)
            {
                var slot = new GameObject("特殊区域位");
                slot.transform.SetParent(region.transform, false);
                slot.transform.position = HarbourGrid.BlockCenter(entry.列, entry.行);
                region.特殊区域位 = slot.transform;
            }
            for (int i = region.特殊区域位.childCount - 1; i >= 0; i--)
                DestroyImmediate(region.特殊区域位.GetChild(i).gameObject);

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(def.外观预制体, sc);
            inst.transform.SetParent(region.特殊区域位, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;

            var entrance = inst.GetComponentInChildren<SpecialZoneEntrance>(true);
            if (entrance)
            {
                entrance.定义 = def;
                EditorUtility.SetDirty(entrance);
            }

            entry.特殊区域 = def;
            EditorUtility.SetDirty(cat);
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            if (!wasOpen) EditorSceneManager.CloseScene(sc, true);
            AssetDatabase.SaveAssets();
            message = $"已将特殊区域「{def.名称}」放置到 街区 {key}，原街区建筑已自动隐藏。";
            return true;
        }

        public static bool RemoveSpecialZone(string key, out string message)
        {
            var cat = AssetDatabase.LoadAssetAtPath<HarbourRegionCatalog>(CatalogPath);
            if (!cat) { message = "未找到灰潮港区域目录。"; return false; }
            var entry = cat.街区.Find(e => e.Key == key);
            if (entry == null) { message = $"未找到街区 {key}。"; return false; }

            bool wasOpen = IsSceneOpen(entry.场景路径);
            var sc = wasOpen ? SceneManager.GetSceneByPath(entry.场景路径) : EditorSceneManager.OpenScene(entry.场景路径, OpenSceneMode.Additive);
            var region = sc.GetRootGameObjects().Select(g => g.GetComponent<HarbourRegion>()).FirstOrDefault(r => r != null);
            if (!region) { message = $"街区 {key} 缺少 HarbourRegion 组件。"; return false; }

            if (region.特殊区域位)
                for (int i = region.特殊区域位.childCount - 1; i >= 0; i--)
                    DestroyImmediate(region.特殊区域位.GetChild(i).gameObject);
            if (region.街区内容) region.街区内容.gameObject.SetActive(true);

            entry.特殊区域 = null;
            EditorUtility.SetDirty(cat);
            EditorSceneManager.MarkSceneDirty(sc);
            EditorSceneManager.SaveScene(sc);
            if (!wasOpen) EditorSceneManager.CloseScene(sc, true);
            AssetDatabase.SaveAssets();
            message = $"已移除 街区 {key} 的特殊区域，原街区建筑已恢复显示。";
            return true;
        }
    }
}
