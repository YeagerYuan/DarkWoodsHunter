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
        bool editingWhale;
        [MenuItem("工具/关卡编辑器")]public static void Open()=>ShowTab(0);
        [MenuItem("工具/玩家编辑器")]static void Player()=>ShowTab(2);
        [MenuItem("工具/怪物编辑器")]static void Monster()=>ShowTab(1);
        internal static void OpenNexus()=>ShowTab(1,true);
        static void ShowTab(int index,bool boss=false)
        {
            var w=GetWindow<DarkWoodsWorkshop>("关卡编辑器");
            w.tab=index;
            w.editingNexus=boss;
            w.editingWhale=false;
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
            if(!Application.isPlaying)GateDebugLaunch.NexusButton();
            using(new EditorGUILayout.HorizontalScope()){
                if(GUILayout.Button("灰潮港街区"))HarbourRegionWindow.Open();
                if(GUILayout.Button("城市道路"))HarbourAvenueWindow.Open();
            }
            if(GUILayout.Button("编辑交通中枢怪参数")){OpenNexus();GUIUtility.ExitGUI();}
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("其他关卡",EditorStyles.boldLabel);
            if(GUILayout.Button("新建空白战斗关卡")){NewLevel();GUIUtility.ExitGUI();}
            EditorGUILayout.HelpBox("普通自建关卡可在名称旁重命名或删除。内置、剧情及系统依赖场景受保护。",MessageType.None);
            foreach(var map in db.关卡)
            {
                var path=Root+"/Scenes/"+map+".unity";
                if(map=="Boss_PillarOfLament")
                {
                    if(GUILayout.Button("叹息之柱 · 查尔斯·巴贝奇（白模编辑）") &&
                       EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                    {
                        EditorSceneManager.OpenScene(path);
                        SceneView.lastActiveSceneView?.LookAt(new Vector3(0,5,0),Quaternion.Euler(24,37,0),10,false);
                        GUIUtility.ExitGUI();
                    }
                }
                else if(path!=Arena.HarbourScene && path!=Arena.NexusScene)SceneButton(ArenaNames.Display(map),path);
            }
            foreach(var path in db.自建关卡路径)
            {
                if(path==Arena.HarbourScene || path==Arena.NexusScene)continue;
                var name=Path.GetFileNameWithoutExtension(path);
                CustomLevelRow(name=="交通中心"?"交通中心  ·  旧关卡":name,path);
            }
        }
        int whaleMode;
        void MonsterWorkshop()
        {
            if(editingNexus)
            {
                if(GUILayout.Button("返回怪物列表")){editingNexus=false;scroll=Vector2.zero;GUIUtility.ExitGUI();}
                EditorGUILayout.LabelField("交通中枢怪",EditorStyles.boldLabel);
                if(!Application.isPlaying)GateDebugLaunch.NexusButton();
                if(!nexus)nexus=AssetDatabase.LoadAssetAtPath<TrafficNexusSettings>(NexusEditor.Config);
                if(nexus)EditorOf(nexus);
                else EditorGUILayout.HelpBox("未找到配置文件 "+NexusEditor.Config,MessageType.Error);
                return;
            }
            if(editingWhale)
            {
                if(GUILayout.Button("返回怪物列表")){editingWhale=false;scroll=Vector2.zero;GUIUtility.ExitGUI();}
                whaleMode=GUILayout.Toolbar(whaleMode,new[]{"独立关 · 试做","修普诺斯港"});
                if(whaleMode==0)SceneButton("打开利维坦白盒",Root+"/Scenes/利维坦.unity");
                var asset=whaleMode==0 ? AssetDatabase.LoadAssetAtPath<LeviathanSettings>(LeviathanEditor.StandalonePath) : db.港区利维坦;
                if(asset)EditorOf(asset);
                else EditorGUILayout.HelpBox("利维坦配置未找到",MessageType.Warning);
                return;
            }
            if(GUILayout.Button("利维坦  ·  浮标孵化与跃起扫射")){editingWhale=true;whaleMode=0;scroll=Vector2.zero;GUIUtility.ExitGUI();}
            if(GUILayout.Button("交通中枢怪  ·  车流、阶段与护罩")){OpenNexus();GUIUtility.ExitGUI();}
            chosen=(MonsterData)EditorGUILayout.ObjectField("怪物原型",chosen,typeof(MonsterData),false);
            foreach(var m in db.怪物)if(GUILayout.Button(m.名称))chosen=m;
            if(GUILayout.Button("新建怪物原型")){string path=EditorUtility.SaveFilePanelInProject("新建怪物","新怪物","asset","选择保存位置",Root+"/Data");if(path.Length>0){var m=chosen?Instantiate(chosen):Instantiate(db.Get("Grunt_Drone"));m.名称=Path.GetFileNameWithoutExtension(path);AssetDatabase.CreateAsset(m,path);Undo.RecordObject(db,"添加原型");db.怪物=db.怪物.Concat(new[]{m}).ToArray();EditorUtility.SetDirty(db);chosen=m;AssetDatabase.SaveAssets();}}
            if(chosen)EditorOf(chosen);
        }
        int gunChoice;
        static readonly string[] gunNames={"赤焰手枪","蓝弧手枪","壹之反转","零之顺转","沙漠之蝎（红）","沙漠之蝎（蓝）","远望（红）","远望（蓝）","红色步枪","蓝色步枪"};
        void OnEnable(){
            titleContent=new GUIContent("关卡编辑器");
            db=AssetDatabase.LoadAssetAtPath<GameLibrary>(Root+"/游戏资源.asset");
            SceneView.duringSceneGui+=DrawTutorialZones;
            Undo.undoRedoPerformed+=RefreshZones;
        }
        void OnDisable(){
            SceneView.duringSceneGui-=DrawTutorialZones;
            Undo.undoRedoPerformed-=RefreshZones;
            SceneView.RepaintAll();
            if(inspector)DestroyImmediate(inspector);
        }
        void OnGUI(){
            if(!db){db=AssetDatabase.LoadAssetAtPath<GameLibrary>(Root+"/游戏资源.asset");EditorGUILayout.HelpBox("等待移植资源导入完成。",MessageType.Info);return;}
            if(Application.isPlaying){
                if(tab==0 || (tab==1 && editingNexus))GateDebugLaunch.NexusButton();
                EditorGUILayout.HelpBox("停止播放后可永久编辑关卡和原型。",MessageType.Info);
            }
            using(new EditorGUI.DisabledScope(Application.isPlaying)){
            int nextTab=GUILayout.Toolbar(tab,new[]{"关卡与主门","怪物工坊","玩家与补给","新手引导"});
            if(tab!=nextTab){tab=nextTab;scroll=Vector2.zero;editingNexus=false;SceneView.RepaintAll();}
            if((tab!=1 || !chosen || editingNexus) && inspector is BabbageEditor babbage)babbage.StopEditing();
            scroll=EditorGUILayout.BeginScrollView(scroll);var arena=FindFirstObjectByType<Arena>();
            if(tab==0){
                if(arena && arena.gameObject.scene.path==P15Layout.ScenePath && arena.gameObject.scene==SceneManager.GetActiveScene())
                    FoundrySettings(arena);
                if(SceneManager.GetActiveScene().name==TutorialName && GUILayout.Button("新手引导  /  定位与绑定触发区"))
                    ShowTab(TutorialTab);
                TitleArtTools.Panel();
                TokenPanel();
                GateLocations();
                Levels();
                if(arena){EditorGUILayout.Space();EditorGUILayout.LabelField("摆放物体",EditorStyles.boldLabel);
                    EditorGUILayout.BeginHorizontal();if(GUILayout.Button("弹射浮台"))Place(db.浮台);if(GUILayout.Button("弹药桌"))Place(db.补给台);if(GUILayout.Button("急救包"))Place(db.回血包);EditorGUILayout.EndHorizontal();
                    EditorGUILayout.BeginHorizontal();
                    if (GUILayout.Button("放置存档电脑")) Place(AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/Prefabs/关卡物资/记忆体电脑.prefab"));
                    if (GUILayout.Button("放置散落物资")) LevelKitEditor.PlacePrefab(Root+"/Prefabs/关卡物资/散落物资.prefab");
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
                    var selected=Selection.activeGameObject?Selection.activeGameObject.GetComponentInParent<ArenaObject>():null;
                    if (selectedGate) EditorGUILayout.HelpBox("在检查器的怪物门脚本中编辑波次和怪物。",MessageType.Info);
                    else if (selection && selection.TryGetComponent<Elevator>(out var elevator)) EditorOf(elevator);
                    else if (selection && selection.TryGetComponent<MovingHammer>(out var hammer)) EditorOf(hammer);
                    else if (selection && selection.TryGetComponent<HazardTile>(out var hazard)) EditorOf(hazard);
                    else if (selection && selection.TryGetComponent<PlayerRegion>(out var region)) EditorOf(region);
                    else if (selection && selection.TryGetComponent<PassageDoor>(out var door)) EditorOf(door);
                    else if (selection && selection.TryGetComponent<SlideSurface>(out var slide)) EditorOf(slide);
                    else if(selected){EditorGUILayout.LabelField("选中物体 · "+selected.name,EditorStyles.boldLabel);EditorOf(selected);}
                    else if (Selection.activeGameObject && Selection.activeGameObject.TryGetComponent<EncounterSpawnPoint>(out var selectedPoint)) EditorOf(selectedPoint);
                    else
                    {
                        var rules=new SerializedObject(arena);
                        if(arena.gameObject.scene.path==P15Layout.ScenePath)
                        {
                            MonsterGateEditor.Fields(rules,"mode","library","balance","射击示例本地玩家数");
                            EditorGUILayout.HelpBox("铸造场只使用场景中摆放的弹药桌。删除后，开局不会自动添加。",MessageType.None);
                        }
                        else MonsterGateEditor.Fields(rules,"mode","library","balance","训练场补给","射击示例本地玩家数");
                    }
                }}
            else if(tab==TutorialTab)TutorialPanel();
            else if(tab==1)MonsterWorkshop();
            else{
                var current=arena&&arena.balance?arena.balance:db.玩家;
                EditorGUILayout.LabelField(current==db.玩家?"当前编辑全局玩家数值":"当前关卡使用　"+current.name,EditorStyles.boldLabel);
                EditorGUILayout.HelpBox("初始装备在重新进入战斗关卡时生效。巨构序章保留取枪教学，零号摄影棚使用预览装备。只想改本关时，请先创建独立玩家数值。",MessageType.Info);
                if(arena && GUILayout.Button("创建本关独立玩家数值"))
                {
                    string path=EditorUtility.SaveFilePanelInProject("本关数值",arena.gameObject.scene.name+"玩家","asset","选择保存位置",Root+"/Data");
                    if(path.Length>0)
                    {
                        var copy=Instantiate(current);
                        AssetDatabase.CreateAsset(copy,AssetDatabase.GenerateUniqueAssetPath(path));
                        Undo.RecordObject(arena,"本关玩家参数");
                        arena.balance=copy;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(arena);
                        EditorSceneManager.MarkSceneDirty(arena.gameObject.scene);
                        current=copy;
                    }
                }
                EditorOf(current);}
            EditorGUILayout.EndScrollView();if(GUILayout.Button("保存当前关卡与数值")){EditorSceneManager.SaveOpenScenes();AssetDatabase.SaveAssets();}}
        }
        void EditorOf(Object obj){if(obj!=inspected||!inspector){UnityEditor.Editor.CreateCachedEditor(obj,null,ref inspector);inspected=obj;}if(inspector)inspector.OnInspectorGUI();}
        Vector3 Position()=>LevelKitEditor.SceneCenterPosition(out _);
        void Place(GameObject prefab){if(!prefab)return;var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab);LevelKitEditor.PlaceAtSceneCenter(obj);}
        void NewLevel(){
            string path=EditorUtility.SaveFilePanelInProject("新建关卡","新战斗关","unity","选择位置",Root+"/Scenes");
            if(string.IsNullOrEmpty(path)||File.Exists(path))return;
            if(Reserved(db,Path.GetFileNameWithoutExtension(path)) || path.StartsWith(Root+"/Scenes/灰潮港/",System.StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("新建关卡","该场景名或目录受系统保护，请换一个名称或保存位置。","知道了");
                return;
            }
            if(!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
            var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);var arena=new GameObject("关卡规则").AddComponent<Arena>();arena.library=db;arena.balance=db.玩家;arena.手工波次=true;
            var floor=GameObject.CreatePrimitive(PrimitiveType.Cube);floor.name="地面";floor.transform.position=Vector3.down*.25f;floor.transform.localScale=new Vector3(32,.5f,32);
            var light=new GameObject("主光").AddComponent<Light>();light.type=LightType.Directional;light.transform.rotation=Quaternion.Euler(53,-28,0);
            var spawn=new GameObject("玩家入口").AddComponent<ArenaObject>();spawn.类型=Role.出生点;spawn.transform.position=new Vector3(0,.04f,-8);
            if(!EditorSceneManager.SaveScene(scene,path))return;
            db.自建关卡路径=db.自建关卡路径.Concat(new[]{path}).Distinct().ToArray();EditorUtility.SetDirty(db);AssetDatabase.SaveAssetIfDirty(db);EditorBuildSettings.scenes=EditorBuildSettings.scenes.Concat(new[]{new EditorBuildSettingsScene(path,true)}).ToArray();Selection.activeGameObject=arena.gameObject;}
    }
}
