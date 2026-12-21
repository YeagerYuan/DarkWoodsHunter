using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Breakwater;

namespace DarkWoods.EditorTools
{
    public sealed class HarbourAvenueWindow : EditorWindow
    {
        [SerializeField] AvenueLayout draft;
        [SerializeField] bool linked;
        [SerializeField] bool preview;
        Vector2 scroll;
        string message;
        static readonly int[] Counts={2,4,6,8,10};
        static readonly string[] Labels={"双向 2 车道","双向 4 车道","双向 6 车道","双向 8 车道","双向 10 车道"};

        [MenuItem("工具/灰潮港/城市道路编辑器",false,1)]
        public static void Open()
        {
            var window=GetWindow<HarbourAvenueWindow>("城市道路编辑器");
            window.minSize=new(390,535);
            window.Show();
        }
        void OnEnable()
        {
            if(!draft.Valid)draft=HarbourGrid.Layout;
            SceneView.duringSceneGui+=Preview;
        }
        void OnDisable(){SceneView.duringSceneGui-=Preview;SceneView.RepaintAll();}
        void OnGUI()
        {
            scroll=EditorGUILayout.BeginScrollView(scroll);
            GUILayout.Space(10);
            GUILayout.Label("灰潮港    /    中心大道",EditorStyles.boldLabel);
            GUILayout.Label("已保存    "+HarbourGrid.Layout,EditorStyles.miniLabel);
            EditorGUI.BeginChangeCheck();
            linked=EditorGUILayout.ToggleLeft("同步两条大道的设置（以东西向为准）",linked);
            Section("东西大道    沿 X 轴",ref draft.eastWest);
            if(linked)draft.northSouth=draft.eastWest;
            using(new EditorGUI.DisabledScope(linked))Section("南北大道    沿 Z 轴",ref draft.northSouth);
            if(EditorGUI.EndChangeCheck()){message=null;SceneView.RepaintAll();}
            var reason=HarbourAvenueBuilder.Blocker();
            if(reason!=null)EditorGUILayout.HelpBox(reason,MessageType.Info);
            if(!EditorApplication.isPlaying && UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!=HarbourRegionSplitter.ScenePath &&
                GUILayout.Button("打开灰潮港") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(HarbourRegionSplitter.ScenePath);
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button(preview?"结束预览":"预览修改",GUILayout.Height(32)))
                {
                    preview=!preview;
                    if(preview)
                    {
                        var view=SceneView.lastActiveSceneView??GetWindow<SceneView>();
                        view.LookAt(Vector3.zero,Quaternion.Euler(90,0,0),58,true,true);
                    }
                    SceneView.RepaintAll();
                }
                using(new EditorGUI.DisabledScope(reason!=null||draft.Equals(HarbourGrid.Layout)))
                    if(GUILayout.Button("应用并保存",GUILayout.Height(32)))Commit(draft);
            }
            using(new EditorGUILayout.HorizontalScope())
            {
                if(GUILayout.Button("恢复默认（六车道）")){draft=AvenueLayout.Standard;message="已恢复默认草稿，点击应用并保存后生效。";SceneView.RepaintAll();}
                if(GUILayout.Button("放弃草稿")){draft=HarbourGrid.Layout;linked=false;preview=false;message=null;SceneView.RepaintAll();}
                var settings=HarbourAvenueBuilder.Settings;
                using(new EditorGUI.DisabledScope(!settings||!settings.Previous.Valid||reason!=null))
                    if(GUILayout.Button("撤销上次应用"))Commit(settings.Previous);
            }
            EditorGUILayout.HelpBox(message??"预览只叠加道路和人行道范围。应用会保存沿街模型和碰撞，刷新地图、步行导航及遮挡。隔离带宽 1.2 米，路口留出人行横道。", MessageType.Info);
            EditorGUILayout.EndScrollView();
        }
        void Commit(AvenueLayout next)
        {
            preview=false;
            try{message=HarbourAvenueBuilder.Apply(next);linked=false;draft=HarbourGrid.Layout;}
            catch(System.Exception e){message="操作失败  "+e.Message;Debug.LogException(e);}
            SceneView.RepaintAll();
        }
        static void Section(string name,ref AvenueSection r)
        {
            using(new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                GUILayout.Label(name,EditorStyles.boldLabel);
                r.lanes=EditorGUILayout.IntPopup("车道总数",r.lanes,Labels,Counts);
                r.laneWidth=Mathf.Round(EditorGUILayout.Slider("单车道宽度（米）",r.laneWidth,3,3.75f)*20)/20;
                r.pavement=Mathf.Round(EditorGUILayout.Slider("每侧人行道（米）",r.pavement,2.4f,5)*10)/10;
                r.median=EditorGUILayout.Toggle("中央隔离带",r.median);
                GUILayout.Label($"每向 {r.EachWay} 条    路面 {2*r.Half:0.##} m    含人行道 {2*(r.Half+r.pavement):0.##} m");
                var box=GUILayoutUtility.GetRect(10,30,GUILayout.ExpandWidth(true));
                float k=box.width/(2*(r.Half+r.pavement));
                EditorGUI.DrawRect(box,new Color(.47f,.55f,.55f));
                EditorGUI.DrawRect(new Rect(box.center.x-r.Half*k,box.y,2*r.Half*k,box.height),new Color(.12f,.18f,.23f));
                var center=Mathf.Max(2,r.Island*2*k);
                EditorGUI.DrawRect(new Rect(box.center.x-center/2,box.y,center,box.height),new Color(1,.72f,.19f));
                for(int i=0;i<r.EachWay;i++)foreach(int s in new[]{-1,1})
                {
                    var lane=new Rect(box.center.x+(s*r.Center(i)-r.laneWidth*.5f)*k,box.y,r.laneWidth*k,box.height);
                    EditorGUI.DrawRect(new Rect(s>0?lane.xMax-1:lane.x,box.y,1,box.height),Color.white);
                    GUI.Label(lane,s>0?"↑":"↓",EditorStyles.centeredGreyMiniLabel);
                }
            }
        }
        void Preview(SceneView view)
        {
            if(!preview||Application.isPlaying||Event.current.type!=EventType.Repaint||
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().path!=HarbourRegionSplitter.ScenePath)return;
            using var scope=new Handles.DrawingScope();
            var old=Handles.zTest;
            try
            {
                Handles.zTest=UnityEngine.Rendering.CompareFunction.Always;
                foreach(var east in new[]{true,false})
                {
                    var section=draft.Along(east);
                    Vector3 P(float u,float t)=>east?new(t,.5f,-u):new(u,.5f,t);
                    void Strip(float half,float a,float b,Color color)
                    {
                        Handles.color=color;
                        Handles.DrawAAConvexPolygon(P(-half,a),P(-half,b),P(half,b),P(half,a));
                    }
                    for(int i=0;i<8;i++)
                    {
                        var (a,b)=AvenueGeometry.Span(draft,east,i);
                        Strip(section.Half+section.pavement,a,b,new Color(.18f,.85f,.8f,.56f));
                        Strip(section.Half,a,b,new Color(.06f,.12f,.17f,.91f));
                        AvenueGeometry.Draw(draft,east,i,(v0,v1,v2,v3,c)=>{
                            Handles.color=new Color(c.r/255f,c.g/255f,c.b/255f,.96f);
                            if(v3.HasValue)Handles.DrawAAConvexPolygon(v0,v1,v2,v3.Value);
                            else Handles.DrawAAConvexPolygon(v0,v1,v2);
                        });
                    }
                }
                Handles.Label(Vector3.up,"道路预览    "+draft,EditorStyles.whiteBoldLabel);
            }
            finally{Handles.zTest=old;}
        }
    }
}
