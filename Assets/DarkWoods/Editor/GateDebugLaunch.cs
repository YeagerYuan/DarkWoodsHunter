using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using System.Linq;

namespace DarkWoods.EditorTools
{
    [InitializeOnLoad]
    internal static class GateDebugLaunch
    {
        const string Key="DarkWoods.GatePreview.";
        const string PortScene="Assets/DarkWoods/Game/Scenes/修普诺斯港.unity";
        const int NexusBoss=2;
        static double deadline;

        static GateDebugLaunch()
        {
            EditorApplication.playModeStateChanged+=state=>
            {
                if(state==PlayModeStateChange.EnteredPlayMode && Pending)
                {
                    RestoreStartScene();
                    WaitForPlayer();
                }
                if(state==PlayModeStateChange.EnteredEditMode || state==PlayModeStateChange.ExitingPlayMode)
                {
                    SessionState.EraseBool(DebugPlay.SessionKey);
                    Clear();
                }
            };
        }

        [MenuItem("工具/调试运行当前关卡")]
        static void PlayWithTools()
        {
            if(EditorApplication.isCompiling || Pending)return;
            DebugPlay.Enable();
            if(!EditorApplication.isPlaying)EditorApplication.EnterPlaymode();
        }

        static bool Pending=>SessionState.GetString(Key+"scene","")!="";
        static void WaitForPlayer()
        {
            deadline=EditorApplication.timeSinceStartup+45;
            EditorApplication.update-=TryLaunch;
            EditorApplication.update+=TryLaunch;
        }

        static void RestoreStartScene()
        {
            string previous=SessionState.GetString(Key+"previousStart","#");
            if(previous=="#")return;
            EditorSceneManager.playModeStartScene=string.IsNullOrEmpty(previous)
                ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(previous);
            SessionState.EraseString(Key+"previousStart");
        }

        internal static void LaunchNexus()=>LaunchPort(NexusBoss);
        internal static void TestBoss(int id,BossTestLoadout profile)
        {
            if(Pending || EditorApplication.isCompiling)return;
            SessionState.SetString(Key+"test",JsonUtility.ToJson(profile));
            LaunchPort(id);
        }
        static void LaunchPort(int boss)
        {
            if(Pending || EditorApplication.isCompiling)return;
            var port=AssetDatabase.LoadAssetAtPath<SceneAsset>(PortScene);
            if(!port){Debug.LogError("找不到修普诺斯港场景："+PortScene);return;}
            DebugPlay.Enable();
            SessionState.SetString(Key+"scene",PortScene);
            SessionState.SetInt(Key+"boss",boss);
            try
            {
                bool inPort=SceneManager.GetActiveScene().path==PortScene;
                if(EditorApplication.isPlaying)
                {
                    if((!inPort || SessionState.GetString(Key+"test","")!="") && EditorSceneManager.LoadSceneAsyncInPlayMode(PortScene,
                        new LoadSceneParameters(LoadSceneMode.Single))==null)
                    {
                        Clear();
                        Debug.LogError("无法载入修普诺斯港，未开始交通中枢战斗。");
                        return;
                    }
                    EditorApplication.isPaused=false;
                    WaitForPlayer();
                    return;
                }

                // 在港区直接试当前编辑内容。从其他场景试战只临时指定播放场景。
                var previous=EditorSceneManager.playModeStartScene;
                var start=inPort && SceneManager.sceneCount==1 ? null : port;
                if(previous!=start)
                {
                    SessionState.SetString(Key+"previousStart",previous?AssetDatabase.GetAssetPath(previous):"");
                    EditorSceneManager.playModeStartScene=start;
                }
                EditorApplication.EnterPlaymode();
            }
            catch
            {
                Clear();
                throw;
            }
        }

        internal static void NexusButton()
        {
            using(new EditorGUI.DisabledScope(Pending || EditorApplication.isCompiling ||
                EditorApplication.isPlaying!=EditorApplication.isPlayingOrWillChangePlaymode))
            {
                if(GUILayout.Button("交通中枢  ·  首领战（传送至修普诺斯港并开战）"))
                    LaunchNexus();
            }
        }
        // 进入播放后场景对象的 GlobalObjectId 可能失效。用同名兄弟中的序号区分复制的门。
        static string GatePath(MonsterGate gate)
        {
            string path="";
            for(var t=gate.transform;t;t=t.parent)
            {
                var siblings=t.parent ? t.parent.Cast<Transform>() :
                    gate.gameObject.scene.GetRootGameObjects().Select(o=>o.transform);
                int index=siblings.TakeWhile(o=>o!=t).Count(o=>o.name==t.name);
                path=$"{t.name.Length}:{t.name}[{index}]"+path;
            }
            return path;
        }
        static void Clear()
        {
            RestoreStartScene();
            if(!EditorApplication.isPlaying)SessionState.EraseBool(DebugPlay.SessionKey);
            EditorApplication.update-=TryLaunch;
            SessionState.EraseString(Key+"scene");
            SessionState.EraseString(Key+"gate");
            SessionState.EraseString(Key+"path");
            SessionState.EraseInt(Key+"boss");
            SessionState.EraseString(Key+"test");
        }
        static void TryLaunch()
        {
            if(!EditorApplication.isPlaying || !Pending){Clear();return;}
            var h=Hunter.Current;
            if(h && h.TryGetComponent<DevDebugController>(out var dev) && dev.CanTravel &&
                h.gameObject.scene.path==SessionState.GetString(Key+"scene",""))
            {
                int boss=SessionState.GetInt(Key+"boss",-1);
                var gate=boss<0 && GlobalObjectId.TryParse(SessionState.GetString(Key+"gate",""),out var id)?
                    GlobalObjectId.GlobalObjectIdentifierToObjectSlow(id) as MonsterGate:null;
                if(boss<0 && (!gate || gate.gameObject.scene!=h.gameObject.scene))
                {
                    string path=SessionState.GetString(Key+"path","");
                    gate=Object.FindObjectsByType<MonsterGate>(FindObjectsSortMode.None)
                        .FirstOrDefault(g=>g.gameObject.scene==h.gameObject.scene && GatePath(g)==path);
                }
                string test=SessionState.GetString(Key+"test","");
                if(test!="" && !h.arena.GetComponent<HypnosPort>().ReadyForTest && EditorApplication.timeSinceStartup<deadline)return;
                Clear();
                if(test!="" ? !dev.TestAtTerminal(boss,JsonUtility.FromJson<BossTestLoadout>(test)) : !(boss>=0?dev.StartBoss(boss):dev.StartGate(gate)))
                    Debug.LogWarning("未能开始战斗，请检查战区落点、主门引用和关卡规则。",gate);
            }
            else if(EditorApplication.timeSinceStartup>deadline)
            {
                Clear();
                Debug.LogWarning("等待当前场景的玩家超时，请检查 Arena、启动场景和玩家状态。");
            }
        }
        static void Launch(Component target,int boss)
        {
            var gate=target as MonsterGate;
            if(EditorApplication.isPlaying)
            {
                DebugPlay.Enable();
                if(!Hunter.Current || !Hunter.Current.TryGetComponent<DevDebugController>(out var dev) ||
                   Hunter.Current.gameObject.scene!=target.gameObject.scene ||
                   !(boss>=0?dev.StartBoss(boss):dev.StartGate(gate)))
                    Debug.LogWarning("未能开战，请检查主门、战区落点和玩家是否已就绪。",target);
                else EditorApplication.isPaused=false;
                return;
            }
            var scene=target.gameObject.scene;
            if(scene!=SceneManager.GetActiveScene() || string.IsNullOrEmpty(scene.path) ||
               (EditorSceneManager.playModeStartScene && AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene)!=scene.path))
            {
                Debug.LogWarning("请先保存并激活目标关卡，确保播放时会进入该场景。",target);
                return;
            }
            DebugPlay.Enable();
            SessionState.SetString(Key+"scene",scene.path);
            SessionState.SetInt(Key+"boss",boss);
            if(gate)
            {
                SessionState.SetString(Key+"gate",GlobalObjectId.GetGlobalObjectIdSlow(gate).ToString());
                SessionState.SetString(Key+"path",GatePath(gate));
            }
            EditorApplication.EnterPlaymode();
        }

        static bool Available(Component target)=>target && !EditorUtility.IsPersistent(target) &&
            !EditorSceneManager.IsPreviewSceneObject(target.gameObject) && !EditorApplication.isCompiling &&
            (EditorApplication.isPlaying || !EditorApplication.isPlayingOrWillChangePlaymode);
        internal static void Draw(MonsterGate gate)
        {
            var main=gate.Primary;
            using(new EditorGUI.DisabledScope(Pending || !Available(main) || !main.isActiveAndEnabled))
                if(GUILayout.Button(main==gate?"传送玩家并开始战斗":"传送玩家并开始战斗（所属主门）",GUILayout.Height(30)))
                    Launch(main,-1);
        }
        internal static void Boss(PortDistrict district,int index,string name)
        {
            using(new EditorGUI.DisabledScope(Pending || !Available(district)))
                if(GUILayout.Button("传送并开战 · "+name))Launch(district,index);
        }
    }

    [CustomEditor(typeof(PortDistrict))]
    public sealed class PortDistrictDebugEditor : Editor
    {
        public override void OnInspectorGUI()
        {
            var district=(PortDistrict)target;
            GateDebugLaunch.Boss(district,0,"巴贝奇");
            GateDebugLaunch.Boss(district,1,"利维坦");
            GateDebugLaunch.Boss(district,2,"交通中枢");
            DrawDefaultInspector();
        }
    }
}
