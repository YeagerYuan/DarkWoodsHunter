using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DarkWoods.EditorTools
{
    // 一键生成默认特殊区域入口建筑预制体与 SpecialZoneDefinition 配置（如「叹息之柱」），
    // 并在灰潮港主场景中放置示例一般任务点（黄色圆圈），方便直接体验与替换。
    public static class SpecialZoneAssetBuilder
    {
        const string Folder = "Assets/DarkWoods/OpenWorld/SpecialZones";
        const string SaltMatPath = "Assets/DarkWoods/Breakwater/盐蚀混凝土与烤漆.mat";

        [MenuItem("工具/灰潮港/生成默认特殊区域配置（叹息之柱等）")]
        public static string BuildDefaults()
        {
            EnsureFolder(Folder);
            var salt = AssetDatabase.LoadAssetAtPath<Material>(SaltMatPath);

            // 1. 生成写实巨构风格的入口预制体：叹息之柱入口巨门
            string prefabPath = $"{Folder}/PFB_SpecialZone_PillarOfLament.prefab";
            var prefab = BuildEntrancePrefab(prefabPath, "叹息之柱  ·  入口巨构", salt, new Color(.92f, .16f, .12f));

            // 2. 生成 SpecialZoneDefinition 资产（叹息之柱、叹息之塔、蜂王）
            var pillar = CreateOrUpdateDef($"{Folder}/SZ_PillarOfLament.asset",
                "叹息之柱", "Assets/DarkWoods/Game/Scenes/Boss_PillarOfLament.unity", prefab,
                "叹息之柱", "PILLAR OF LAMENT",
                "首领 · 叹息之柱", "灰潮港封锁区内的巨构纪念碑入口。步入红光门廊将切入首领战，击败首领或按 P 撤出后携带当前背包返回灰潮港。");

            CreateOrUpdateDef($"{Folder}/SZ_LamentTower.asset",
                "叹息之塔", "Assets/DarkWoods/Game/Scenes/Boss_LamentTower.unity", prefab,
                "叹息之塔", "TOWER OF LAMENT",
                "首领 · 叹息之塔", "三环观测高塔首领战入口。击败首领后自动返回灰潮港。");

            CreateOrUpdateDef($"{Folder}/SZ_QueenBee.asset",
                "蜂王巢穴", "Assets/DarkWoods/Game/Scenes/Boss_QueenBee.unity", prefab,
                "蜂王巢穴", "HIVE SOVEREIGN",
                "首领 · 蜂王", "重工业蜂巢首领战入口。击败首领后自动返回灰潮港。");

            // 3. 确保关联的 Boss 战斗场景已加入 EditorBuildSettings
            EnsureBuildScene("Assets/DarkWoods/Game/Scenes/Boss_PillarOfLament.unity");
            EnsureBuildScene("Assets/DarkWoods/Game/Scenes/Boss_LamentTower.unity");
            EnsureBuildScene("Assets/DarkWoods/Game/Scenes/Boss_QueenBee.unity");

            // 4. 在一个干净的可替换街区（E4：中心街口东南侧）放置「叹息之柱」作为开箱即用示例
            HarbourRegionWindow.PlaceSpecialZone("E4", pillar, out string placeMsg);

            // 5. 在灰潮港主场景中放置 3 个黄色一般任务点（方便地图立即看到红/黄两种任务圆圈）
            InstallSampleNormalTasks();

            AssetDatabase.SaveAssets();
            string res = $"[特殊区域] 已生成默认配置与预制体。{placeMsg}";
            Debug.Log(res);
            return res;
        }

        static GameObject BuildEntrancePrefab(string path, string rootName, Material concrete, Color accent)
        {
            var root = new GameObject(rootName);

            // 写实粗粝混凝土材质（匹配灰潮港阴雨混凝土基调，避免未写顶点色导致过亮）
            string concPath = $"{Folder}/M_SpecialZoneConcrete.mat";
            var conc = AssetDatabase.LoadAssetAtPath<Material>(concPath);
            if (!conc)
            {
                conc = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(conc, concPath);
            }
            conc.SetColor("_BaseColor", new Color(.30f, .31f, .33f, 1f));
            conc.SetFloat("_Smoothness", .24f);
            conc.SetFloat("_Metallic", .08f);
            var wallBase = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/DarkWoods/Breakwater/Survey/WallBase.png")
                ?? AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/DarkWoods/Breakwater/Survey" })
                    .Select(g => AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(g)))
                    .FirstOrDefault(t => t && t.name.Contains("Base"));
            if (wallBase) { conc.SetTexture("_BaseMap", wallBase); conc.SetTextureScale("_BaseMap", new Vector2(4, 4)); }
            EditorUtility.SetDirty(conc);
            concrete = conc;

            // 发光材质（用于入口红色信标与门廊）
            string glowPath = $"{Folder}/M_SpecialZoneBeacon.mat";
            var glow = AssetDatabase.LoadAssetAtPath<Material>(glowPath);
            if (!glow)
            {
                glow = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                glow.SetColor("_BaseColor", accent);
                glow.EnableKeyword("_EMISSION");
                glow.SetColor("_EmissionColor", accent * 3.2f);
                AssetDatabase.CreateAsset(glow, glowPath);
            }

            void Box(string name, Vector3 pos, Vector3 scale, Material mat, bool collider = true)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = name;
                g.transform.SetParent(root.transform, false);
                g.transform.localPosition = pos;
                g.transform.localScale = scale;
                if (mat) g.GetComponent<MeshRenderer>().sharedMaterial = mat;
                if (!collider) Object.DestroyImmediate(g.GetComponent<Collider>());
            }

            // 底座广场（覆盖 52m × 52m，齐平街区人行道高度）
            Box("底座广场", new Vector3(0, .25f, 0), new Vector3(52, .5f, 52), concrete);
            // 纪念碑主塔（粗粝写实巨构：中轴对称双翼 + 高耸主碑）
            Box("主纪念碑体", new Vector3(0, 17f, 4f), new Vector3(14, 34f, 14), concrete);
            Box("左翼掩体墙", new Vector3(-13f, 7f, 2f), new Vector3(12, 14f, 18), concrete);
            Box("右翼掩体墙", new Vector3(13f, 7f, 2f), new Vector3(12, 14f, 18), concrete);
            // 入口门廊框架（朝南 -Z 开口，清晰可见）
            Box("门廊左柱", new Vector3(-4.8f, 4.5f, -11f), new Vector3(2.4f, 9f, 5f), concrete);
            Box("门廊右柱", new Vector3(4.8f, 4.5f, -11f), new Vector3(2.4f, 9f, 5f), concrete);
            Box("门廊横梁", new Vector3(0, 9.5f, -11f), new Vector3(13f, 2.2f, 5.4f), concrete);
            // 红色信标竖带与入口光幕（不加碰撞，玩家可直接步入触发）
            Box("塔顶红色信标带", new Vector3(0, 29f, -3.1f), new Vector3(1.1f, 14f, .25f), glow, false);
            Box("门廊红光条_左", new Vector3(-3.55f, 4.2f, -13.55f), new Vector3(.22f, 7.6f, .22f), glow, false);
            Box("门廊红光条_右", new Vector3(3.55f, 4.2f, -13.55f), new Vector3(.22f, 7.6f, .22f), glow, false);
            Box("入口触发光幕", new Vector3(0, 2.6f, -11.5f), new Vector3(7f, 5.2f, .18f), glow, false);

            var ptLight = new GameObject("入口红光照明");
            ptLight.transform.SetParent(root.transform, false);
            ptLight.transform.localPosition = new Vector3(0, 5.2f, -13f);
            var l = ptLight.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = accent;
            l.intensity = 24f;
            l.range = 24f;

            var ret = new GameObject("返回点").transform;
            ret.SetParent(root.transform, false);
            ret.localPosition = new Vector3(0, .55f, -22f);
            ret.localRotation = Quaternion.Euler(0, 180f, 0);

            var focus = new GameObject("镜头焦点").transform;
            focus.SetParent(root.transform, false);
            focus.localPosition = new Vector3(0, 14f, 2f);

            var entrance = root.AddComponent<SpecialZoneEntrance>();
            entrance.入口中心 = new Vector3(0, 2.2f, -11.5f);
            entrance.入口尺寸 = new Vector3(7.2f, 4.4f, 4.2f);
            entrance.返回点 = ret;
            entrance.镜头焦点 = focus;
            entrance.镜头半径 = 36f;
            entrance.镜头高度 = 16f;

            var saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved;
        }

        static SpecialZoneDefinition CreateOrUpdateDef(string path, string name, string scenePath, GameObject prefab, string title, string sub, string taskTitle, string taskDesc)
        {
            var def = AssetDatabase.LoadAssetAtPath<SpecialZoneDefinition>(path);
            if (!def)
            {
                def = ScriptableObject.CreateInstance<SpecialZoneDefinition>();
                AssetDatabase.CreateAsset(def, path);
            }
            def.名称 = name;
            def.战斗关卡场景 = scenePath;
            def.外观预制体 = prefab;
            def.过场标题 = title;
            def.过场副标题 = sub;
            def.任务标题 = taskTitle;
            def.任务描述 = taskDesc;
            def.过场时长 = 6f;
            EditorUtility.SetDirty(def);
            return def;
        }

        static void InstallSampleNormalTasks()
        {
            var main = SceneManager.GetSceneByPath(HarbourRegionSplitter.ScenePath);
            if (!main.IsValid() || !main.isLoaded) return;
            foreach (var old in main.GetRootGameObjects().Where(g => g.name == "灰潮港  /  地图任务点"))
                Object.DestroyImmediate(old);

            var root = new GameObject("灰潮港  /  地图任务点");
            SceneManager.MoveGameObjectToScene(root, main);

            void AddTask(string id, string title, string desc, Vector3 pos, float radius)
            {
                var go = new GameObject(title);
                go.transform.SetParent(root.transform, false);
                go.transform.position = pos;
                var t = go.AddComponent<HarbourTask>();
                t.任务ID = id;
                t.类型 = HarbourTaskKind.一般任务;
                t.标题 = title;
                t.描述 = desc;
                t.半径 = radius;
            }

            AddTask("task_north_gate", "北部城轨高架巡检", "前往北侧中心大道的断裂城轨高架下方，核查潮线列车供电与通行状态。", new Vector3(0, 0.5f, 120), 30f);
            AddTask("task_b1_garage", "B1 地下车库勘察", "进入东侧地下车库搜集遗留补给并确认车辆停放位。", new Vector3(120, 0.5f, -40), 30f);
            AddTask("task_east_quay", "东港集装箱码头核查", "沿主干道驾车或步行抵达东南集装箱码头岸桥区，核查装卸区异常信号。", new Vector3(215, 0.5f, -363), 34f);

            EditorSceneManager.MarkSceneDirty(main);
            EditorSceneManager.SaveScene(main);
        }

        static void EnsureBuildScene(string path)
        {
            if (!File.Exists(Path.Combine(Path.GetDirectoryName(Application.dataPath), path))) return;
            var list = EditorBuildSettings.scenes.ToList();
            if (list.Any(s => s.path == path)) return;
            list.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = list.ToArray();
        }

        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
