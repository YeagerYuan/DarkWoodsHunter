using System;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEditor;
using UnityEditor.SceneManagement;
using DarkWoods;

namespace Breakwater
{
    public sealed class HarbourTour : EditorWindow
    {
        readonly struct Spot
        {
            public readonly string name;
            public readonly Vector3 feet;
            public readonly float yaw,up;
            public Spot(string label,float x,float z,float heading,float elevation=0,float y=.16f)
            { name=label;feet=HarbourGrid.Layout.Map(new Vector3(x,y,z));yaw=heading;up=elevation; }
        }
        static Spot[] Points=>new Spot[]{
            new("交通中心 · 西南角",-11.53f,-11.02f,40.24f,6.8f),
            new("九号潮闸 · 正门",32,11.4f,15.1f,10),
            new("盐庭公园 · 三环",-41,-62,7.4f,8),
            new("地下车库 · 坡道",77,-40,90,-6),
            new("地下车库 · B1",123,-41,13.5f,1,-5.24f),
            new("施工现场",-105,10.8f,-24,14),
            new("西侧断楼",2,10,-53,13),
            new("空港 · 机库",-207,190,30,2,.7f),
            new("集装箱码头",184,-365,86,13),
            new("换乘厅",47,-16,180),
            new("诊所",13,-48,90),
            new("维修间",-61,16,0),
            new("设备机房",53,-48,180),
            new("货运站",129,-20,90)
        };
        static readonly Vector3[] Targets={
            new(40,.16f,38),new(-40,.16f,-60),new(126,-5.24f,-40),new(111,-5.24f,-18),
            new(-105,.16f,10.8f),new(-280,.16f,201),new(221,.16f,-350),new(47,.16f,-22),
            new(19,.16f,-48),new(-61,.16f,24),new(53,.16f,-56),new(134,.16f,-20),
            new(40,.16f,69),new(217,.16f,154),new(-268,.16f,-284),new(232,.16f,-354.5f),
            new(197,.16f,-365),new(160,.16f,-333),new(35,.16f,65),new(45,.16f,65),
            new(218,.16f,-347),new(221,.16f,-351)
        };
        Vector2 scroll;
        string report;
        [MenuItem("工具/灰潮港/场景导览与通行检查")]
        static void ShowTour()
        {
            var w=GetWindow<HarbourTour>("灰潮港");
            w.minSize=new Vector2(275,340);
        }
        void OnGUI()
        {
            GUILayout.Space(7);
            GUILayout.Label("灰潮港    /    BREAKWATER   09",EditorStyles.boldLabel);
            if(SceneManager.GetActiveScene().path!=BreakwaterBuilder.SceneFile)
            {
                EditorGUILayout.HelpBox("请打开灰潮港场景。",MessageType.Info);
                using(new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                    if(GUILayout.Button("打开灰潮港") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                        EditorSceneManager.OpenScene(BreakwaterBuilder.SceneFile);
                return;
            }
            GUILayout.Label(Application.isPlaying?"选择地点传送试玩角色，切回游戏窗口继续。":"选择地点定位场景视图，播放时可传送角色。",EditorStyles.wordWrappedLabel);
            scroll=GUILayout.BeginScrollView(scroll);
            foreach(var p in Points)
                if(GUILayout.Button(p.name,GUILayout.Height(25)))Move(p);
            GUILayout.Space(8);
            if(GUILayout.Button("检查模型、碰撞与 22 条导航路径",GUILayout.Height(32))) report=Audit();
            if(!string.IsNullOrEmpty(report)) EditorGUILayout.HelpBox(report,MessageType.Info);
            GUILayout.EndScrollView();
        }
        static void Move(Spot spot)
        {
            if(Application.isPlaying){
                var control=FindFirstObjectByType<HarbourView>();
                if(control)control.GoToInEditor(spot.feet,spot.yaw,spot.up);
                return;
            }
            var view=SceneView.lastActiveSceneView??GetWindow<SceneView>();
            var rot=Quaternion.Euler(-spot.up,spot.yaw,0);
            view.orthographic=false;
            view.LookAt(spot.feet+Vector3.up*1.68f+rot*Vector3.forward*8,rot,4,false,true);
            view.pivot=spot.feet+Vector3.up*1.68f+rot*Vector3.forward*view.cameraDistance;
            view.Repaint();
        }
        public static string Audit()
        {
            var roots=SceneManager.GetActiveScene().GetRootGameObjects();
            var renderers=roots.SelectMany(o=>o.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
            int missing=renderers.Count(r=>!r.sharedMaterial||!r.sharedMaterial.shader||!r.sharedMaterial.shader.isSupported||!r.TryGetComponent<MeshFilter>(out var f)||!f.sharedMesh);
            int lod=roots.Sum(g=>g.GetComponentsInChildren<LODGroup>(true).Length);
            var colliders=roots.SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).ToArray();
            int bad=colliders.OfType<MeshCollider>().Count(c=>!c.sharedMesh);
            string status=$"模型异常 {missing}    LOD 组 {lod}\n碰撞体 {colliders.Length}    缺失网格 {bad}\n";
            var marker=roots.SelectMany(o=>o.GetComponentsInChildren<ArenaObject>()).FirstOrDefault(q=>q.类型==Role.出生点);
            if(!marker||!NavMesh.SamplePosition(marker.transform.position,out var source,2,NavMesh.AllAreas))
                return status+"无法在玩家入口找到导航网格。";
            int count=0;
            string issues="";
            var path=new NavMeshPath();
            foreach(var baseline in Targets)
            {
                var p=HarbourGrid.Layout.Map(baseline);
                if(NavMesh.SamplePosition(p,out var hit,3,NavMesh.AllAreas)&&NavMesh.CalculatePath(source.position,hit.position,NavMesh.AllAreas,path)&&path.status==NavMeshPathStatus.PathComplete)count++;
                else issues+="\n无法到达 "+p;
            }
            return status+$"从玩家入口可到达 {count} / {Targets.Length} 个目标。"+issues;
        }
    }
}
