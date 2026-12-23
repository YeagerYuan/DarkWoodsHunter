using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace DarkWoods.EditorTools
{
    public partial class DarkWoodsWorkshop : EditorWindow
    {
        const string Root="Assets/DarkWoods/Game";
        GameLibrary db; Vector2 scroll; int tab; MonsterData chosen; UnityEditor.Editor inspector;Object inspected; ArenaObject a,b;
        [SerializeField] bool editingNexus;
        TrafficNexusSettings nexus;
        [MenuItem("工具/极性关卡编辑器")]public static void Open()=>ShowTab(0);
        [MenuItem("工具/极性玩家编辑器")]static void Player()=>ShowTab(2);
        [MenuItem("工具/极性怪物编辑器")]static void Monster()=>ShowTab(1);
        internal static void OpenNexus()=>ShowTab(1,true);
        static void ShowTab(int index,bool boss=false)
        {
            var w=GetWindow<DarkWoodsWorkshop>("极性关卡编辑器");
            w.tab=index;
            w.editingNexus=boss;
            w.scroll=Vector2.zero;
            w.Repaint();
        }
        static void SceneButton(string label,string path)
        {
            if(!GUILayout.Button(label) || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            EditorSceneManager.OpenScene(path);
            GUIUtility.ExitGUI();
        }
        void Levels()
        {
            EditorGUILayout.LabelField("港区关卡",EditorStyles.boldLabel);
            SceneButton("灰潮港  ·  自由探索",Arena.HarbourScene);
            SceneButton("交通中枢  ·  首领战",Arena.NexusScene);
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Button("灰潮港街区"))HarbourRegionWindow.Open();
                if(GUILayout.Button("城市道路"))HarbourAvenueWindow.Open();
            }
            if(GUILayout.Button("编辑交通中枢怪参数")){OpenNexus();GUIUtility.ExitGUI();}
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("其他关卡",EditorStyles.boldLabel);
            if(GUILayout.Button("新建空白战斗关卡")){NewLevel();GUIUtility.ExitGUI();}
            foreach(var map in db.关卡)
            {
                var path=Root+"/Scenes/"+map+".unity";
                if(path!=Arena.HarbourScene && path!=Arena.NexusScene)SceneButton(ArenaNames.Display(map),path);
            }
            foreach(var path in db.自建关卡路径)
            {
                if(path==Arena.HarbourScene || path==Arena.NexusScene)continue;
                var name=Path.GetFileNameWithoutExtension(path);
                SceneButton(name=="交通中心"?"交通中心  ·  旧关卡":name,path);
            }
        }
        void MonsterWorkshop()
        {
            if(editingNexus)
            {
                if(GUILayout.Button("返回怪物列表")){editingNexus=false;scroll=Vector2.zero;GUIUtility.ExitGUI();}
                EditorGUILayout.LabelField("交通中枢怪",EditorStyles.boldLabel);
                SceneButton("打开交通中枢战斗关",Arena.NexusScene);
                if(!nexus)nexus=AssetDatabase.LoadAssetAtPath<TrafficNexusSettings>(NexusEditor.Config);
                if(nexus)EditorOf(nexus);
                else EditorGUILayout.HelpBox("未找到配置文件 "+NexusEditor.Config,MessageType.Error);
                return;
            }
            if(GUILayout.Button("交通中枢怪  ·  车流、阶段与护罩")){OpenNexus();GUIUtility.ExitGUI();}
            chosen=(MonsterData)EditorGUILayout.ObjectField("怪物原型",chosen,typeof(MonsterData),false);
            foreach(var m in db.怪物)if(GUILayout.Button(m.名称))chosen=m;
            if(GUILayout.Button("新建怪物原型")){string path=EditorUtility.SaveFilePanelInProject("新建怪物","新怪物","asset","选择保存位置",Root+"/Data");if(path.Length>0){var m=chosen?Instantiate(chosen):Instantiate(db.Get("Grunt_Drone"));m.名称=Path.GetFileNameWithoutExtension(path);AssetDatabase.CreateAsset(m,path);Undo.RecordObject(db,"添加原型");db.怪物=db.怪物.Concat(new[]{m}).ToArray();EditorUtility.SetDirty(db);chosen=m;AssetDatabase.SaveAssets();}}
            if(chosen)EditorOf(chosen);
        }
        int gunChoice;
        static readonly string[] gunNames={"赤焰手枪","蓝弧手枪","壹之反转","零之顺转","沙漠之蝎（红）","沙漠之蝎（蓝）","远望（红）","远望（蓝）","红色步枪","蓝色步枪"};
        void OnEnable(){db=AssetDatabase.LoadAssetAtPath<GameLibrary>(Root+"/游戏资源.asset");}
        void OnDisable(){if(inspector)DestroyImmediate(inspector);}
        void OnGUI(){
            if(!db){OnEnable();EditorGUILayout.HelpBox("等待移植资源导入完成。",MessageType.Info);return;}
            if(Application.isPlaying)EditorGUILayout.HelpBox("停止播放后可永久编辑关卡和原型。",MessageType.Info);
            using(new EditorGUI.DisabledScope(Application.isPlaying)){
            int nextTab=GUILayout.Toolbar(tab,new[]{"关卡与波次","怪物工坊","玩家与补给"});
            if(tab!=nextTab){tab=nextTab;scroll=Vector2.zero;editingNexus=false;}
            scroll=EditorGUILayout.BeginScrollView(scroll);var arena=FindFirstObjectByType<Arena>();
            if(tab==0){
                var port=FindFirstObjectByType<HypnosPort>();
                if(port)PortPanel(port);
                Levels();
                if(arena){EditorGUILayout.Space();EditorGUILayout.LabelField("摆放物体",EditorStyles.boldLabel);
                    EditorGUILayout.BeginHorizontal();if(GUILayout.Button("弹射浮台"))Place(db.浮台);if(GUILayout.Button("弹药桌"))Place(db.补给台);if(GUILayout.Button("急救包"))Place(db.回血包);EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("放置存档电脑")) Place(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/关卡物资/记忆体电脑.prefab"));
                    if (GUILayout.Button("放置散落物资")) PlaceLoot(false);
                    if (GUILayout.Button("放置宝箱")) Place(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/关卡物资/宝箱.prefab"));
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    gunChoice=EditorGUILayout.Popup("地面枪械",gunChoice,new[]{"置壹算子","归零算子","壹之反转","零之顺转","沙漠之蝎（红）","沙漠之蝎（蓝）","远望（红）","远望（蓝）","红色步枪","蓝色步枪"});
                    if(GUILayout.Button("放置枪械")) Place(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/关卡物资/"+gunNames[gunChoice]+".prefab"));
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    foreach (string mechanism in new[]{"红色门","蓝色门","红色按钮","蓝色按钮"})
                        if (GUILayout.Button(mechanism)) Place(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/颜色机关/"+mechanism+".prefab"));
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    foreach (string barrier in new[]{"黑色障碍物","红色障碍物","蓝色障碍物"})
                        if (GUILayout.Button(barrier)) Place(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/可破坏障碍物/"+barrier+".prefab"));
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("岩浆地块")) LevelKitEditor.LavaTile();
                    if (GUILayout.Button("地刺地块")) LevelKitEditor.SpikeTile();
                    if (GUILayout.Button("移动锤")) LevelKitEditor.Hammer();
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("停机坪大厦")) LevelKitEditor.HelipadBuilding();
                    if (GUILayout.Button("直升机")) LevelKitEditor.Helicopter();
                    if (GUILayout.Button("升降梯")) LevelKitEditor.Elevator();
                    EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    if(GUILayout.Button("喷射装置"))Place(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/颜色机关/喷射装置.prefab"));
                    if(GUILayout.Button("普通双扇门"))LevelKitEditor.Door();
                    if(GUILayout.Button("怪物门"))LevelKitEditor.MonsterDoor();
                    if(GUILayout.Button("位置触发点"))LevelKitEditor.Region();
                    EditorGUILayout.EndHorizontal();
                    using(new EditorGUI.DisabledScope(!Selection.activeGameObject || EditorUtility.IsPersistent(Selection.activeGameObject)))
                        if(GUILayout.Button("将选中物体设为滑铲表面"))LevelKitEditor.Surface();
                    var selection = Selection.activeGameObject;
                    var selectedGate = selection ? selection.GetComponentInParent<MonsterGate>() : null;
                    if (selectedGate && GUILayout.Button("为选中的怪物门添加波次"))
                    {
                        Undo.RecordObject(selectedGate, "添加怪物门波次");
                        selectedGate.波次.Add(new GateWave { 名称 = "第 " + (selectedGate.波次.Count + 1) + " 波" });
                        EditorUtility.SetDirty(selectedGate);
                    }
                    if (!FindObjectsByType<MonsterGate>(FindObjectsInactive.Include, FindObjectsSortMode.None).Any(g => g.gameObject.scene == arena.gameObject.scene))
                    {
                    if(GUILayout.Button("添加波次刷怪位置"))Point(Role.工蜂出生点,null);if(GUILayout.Button("添加波次")){Undo.RecordObject(arena,"添加波次");arena.手工波次=true;arena.波次.Add(new Wave{名称="第 "+(arena.波次.Count+1)+" 波"});EditorUtility.SetDirty(arena);}
                    }
                    EditorGUILayout.LabelField("放置普通怪物与首领",EditorStyles.boldLabel);chosen=(MonsterData)EditorGUILayout.ObjectField("怪物原型",chosen,typeof(MonsterData),false);
                    if (GUILayout.Button("添加可配置怪物出生点"))
                    {
                        var obj = new GameObject("怪物出生点");
                        UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(obj, arena.gameObject.scene);
                        var point = obj.AddComponent<EncounterSpawnPoint>();
                        point.怪物清单[0].怪物类型 = chosen ? chosen : db.Get("DA_Drone_Standard");
                        LevelKitEditor.PlaceAtSceneCenter(obj);
                    }
                    foreach(var mob in db.怪物)if(GUILayout.Button("放置 "+mob.名称)){chosen=mob;Point(Role.怪物布设,mob);}
                    if(chosen&&GUILayout.Button("放置所选原型"))Point(Role.怪物布设,chosen);
                    var selected=Selection.activeGameObject?Selection.activeGameObject.GetComponentInParent<ArenaObject>():null;
                    if (selectedGate) EditorOf(selectedGate);
                    else if (selection && selection.TryGetComponent<Elevator>(out var elevator)) EditorOf(elevator);
                    else if (selection && selection.TryGetComponent<MovingHammer>(out var hammer)) EditorOf(hammer);
                    else if (selection && selection.TryGetComponent<HazardTile>(out var hazard)) EditorOf(hazard);
                    else if (selection && selection.TryGetComponent<PlayerRegion>(out var region)) EditorOf(region);
                    else if (selection && selection.TryGetComponent<PassageDoor>(out var door)) EditorOf(door);
                    else if (selection && selection.TryGetComponent<SlideSurface>(out var slide)) EditorOf(slide);
                    else if(selected){EditorGUILayout.LabelField("选中物体 · "+selected.name,EditorStyles.boldLabel);EditorOf(selected);}
                    else if (Selection.activeGameObject && Selection.activeGameObject.TryGetComponent<EncounterSpawnPoint>(out var selectedPoint)) EditorOf(selectedPoint);
                    else EditorOf(arena);
                }}
            else if(tab==1)MonsterWorkshop();
            else{
                if(arena && GUILayout.Button("创建本关独立玩家数值")){string path=EditorUtility.SaveFilePanelInProject("本关数值",arena.gameObject.scene.name+"玩家","asset","选择保存位置",Root+"/Data");if(path.Length>0){var c=Instantiate(arena.balance?arena.balance:db.玩家);AssetDatabase.CreateAsset(c,path);Undo.RecordObject(arena,"本关玩家参数");arena.balance=c;EditorUtility.SetDirty(arena);}}
                EditorOf(arena&&arena.balance?arena.balance:db.玩家);}
            EditorGUILayout.EndScrollView();if(GUILayout.Button("保存当前关卡与数值")){EditorSceneManager.SaveOpenScenes();AssetDatabase.SaveAssets();}}
        }
        void EditorOf(Object obj){if(obj!=inspected||!inspector){UnityEditor.Editor.CreateCachedEditor(obj,null,ref inspector);inspected=obj;}if(inspector)inspector.OnInspectorGUI();}
        Vector3 Position()=>LevelKitEditor.SceneCenterPosition(out _);
        void PlaceLoot(bool box)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);
            obj.name=box?"物资箱":"散落物资";
            obj.transform.localScale=box?new Vector3(1.1f,.68f,.72f):new Vector3(.36f,.14f,.24f);
            obj.AddComponent<ArenaObject>().类型=box?Role.搜索容器:Role.散落物资;
            if(box)obj.AddComponent<LootContainer>();
            LevelKitEditor.PlaceAtSceneCenter(obj);
        }
        void Place(GameObject prefab){if(!prefab)return;var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab);LevelKitEditor.PlaceAtSceneCenter(obj);}
        void Point(Role role,MonsterData m){var obj=new GameObject(m?m.名称+" 出生点":"通用怪物出生点");var p=obj.AddComponent<ArenaObject>();p.类型=role;p.怪物=m;LevelKitEditor.PlaceAtSceneCenter(obj);}
        void NewLevel(){
            string path=EditorUtility.SaveFilePanelInProject("新建关卡","新战斗关","unity","选择位置",Root+"/Scenes");if(string.IsNullOrEmpty(path)||File.Exists(path)||!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var arena=new GameObject("关卡规则").AddComponent<Arena>();arena.library=db;arena.balance=db.玩家;arena.手工波次=true;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="地面";floor.transform.position=Vector3.down*.25f;floor.transform.localScale=new Vector3(32,.5f,32);
            var light=new GameObject("主光").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(53,-28,0);
            var spawn=new GameObject("玩家入口").AddComponent<ArenaObject>();spawn.类型=Role.出生点;spawn.transform.position=new Vector3(0,.04f,-8);
            EditorSceneManager.SaveScene(scene,path);db.自建关卡路径=db.自建关卡路径.Concat(new[]{path}).Distinct().ToArray();EditorUtility.SetDirty(db);AssetDatabase.SaveAssets();EditorBuildSettings.scenes=EditorBuildSettings.scenes.Concat(new[]{new EditorBuildSettingsScene(path,true)}).ToArray();Selection.activeGameObject=arena.gameObject;}
    }
}
