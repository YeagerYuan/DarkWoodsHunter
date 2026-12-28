using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
namespace DarkWoods
{
    public partial class DevDebugController : MonoBehaviour
    {
        internal bool Flying,God,Ammo,FastDraw;
        bool hideHud;
        internal bool HideHud {
            get=>hideHud;
            set {hideHud=value;foreach(var touch in Here<TouchControls>()){var canvas=touch.GetComponent<Canvas>();if(canvas)canvas.enabled=!value;}}
        }
        bool endurance,measure,performance,nav,wire;
        float speed=14,boost=2;
        static readonly float[] scales={.1f,.25f,.5f,1,2};
        internal static int ColorLock=-1;
        internal static bool FrozenAI;
        static float frozenAt,pausedTotal;
        internal static float AITime=>(FrozenAI?frozenAt:Time.time)-pausedTotal;
        Hunter h;
        DevSpawnPoint[] points;
        int selected=-1;
        DevSpawnPopupUI ui;
        internal bool Popup=>ui && ui.Open;
        readonly Dictionary<NavMeshAgent,bool> stopped=new();
        string SceneKey=>"DarkWoods.Dev."+gameObject.scene.path;
        const string Pref="DarkWoods.Dev.";
        static string Read(string key,string fallback){
#if UNITY_EDITOR
            return UnityEditor.EditorPrefs.GetString(key,fallback);
#else
            return PlayerPrefs.GetString(key,fallback);
#endif
        }
        static void Write(string key,string value){
#if UNITY_EDITOR
            UnityEditor.EditorPrefs.SetString(key,value);
#else
            PlayerPrefs.SetString(key,value);PlayerPrefs.Save();
#endif
        }
        void Awake()
        {
            h=GetComponent<Hunter>();
            if(!DebugPlay.Enabled)PreparePanel();
        }
        void Start(){
            if(!DebugPlay.Enabled)return;
            PreparePanel();
            if(Read(Pref+"remember","0")=="1"){int i=Array.FindIndex(points,p=>PointKey(p)==Read(SceneKey,""));if(i>=0)Teleport(i);}
            if(Read(Pref+"auto","0")=="1")TogglePopup();
        }
        void PreparePanel(){
            if(ui)return;
            ui=gameObject.AddComponent<DevSpawnPopupUI>();ui.Init(this);
            points=Here<DevSpawnPoint>().OrderBy(p=>p.sortOrder).ThenBy(p=>p.spawnId,StringComparer.Ordinal).ToArray();
            if(points.Length==0){
                var start=h.arena.objects.FirstOrDefault(o=>o && o.类型==Role.出生点);
                if(start){var marker=start.gameObject.AddComponent<DevSpawnPoint>();marker.spawnId="entry";marker.spawnLabel="玩家入口";points=new[]{marker};}
            }
        }
        internal T[] Here<T>() where T:Component => FindObjectsByType<T>(FindObjectsSortMode.None).Where(o=>o.gameObject.scene==gameObject.scene).ToArray();
        string PointKey(DevSpawnPoint p){if(!string.IsNullOrWhiteSpace(p.spawnId) && points.Count(x=>x.spawnId==p.spawnId)==1)return p.spawnId;string path="";for(var t=p.transform;t;t=t.parent)path="/"+t.GetSiblingIndex()+":"+t.name+path;return p.spawnId+path;}
        internal int Count=>points?.Length??0;
        internal string Label(int i)=>string.IsNullOrWhiteSpace(points[i].spawnLabel)?points[i].name:points[i].spawnLabel;
        internal void TogglePopup(){ui.SetOpen(!Popup);h.guard=false;h.Lock(!Popup && !h.tuning && !h.bag && !h.wheel && !h.map);}
        internal void Teleport(int i){
            if(i<0 || i>=Count || !points[i] || h.StoryLocked)return;
            selected=i;var p=points[i];SetFlight(false);h.DevPosition(p.transform.position,p.transform.eulerAngles.y,true);
            if(DebugPlay.Enabled && Read(Pref+"remember","0")=="1")Write(SceneKey,PointKey(p));
            HarbourMapUI.ForceClose();
            ui.SetOpen(false);h.tuning=h.bag=h.wheel=h.guard=false;h.Lock(true);
        }
        void SetFlight(bool on){if(Flying==on)return;Flying=on;h.DevFlight(on);}
        internal void Fly(Vector2 axis,bool up,bool down,bool fast){
            var cam=h.eye.transform;Vector3 dir=cam.forward*axis.y+cam.right*axis.x+Vector3.up*((up?1:0)-(down?1:0));
            transform.position+=Vector3.ClampMagnitude(dir,1)*speed*(fast?boost:1)*Time.unscaledDeltaTime;
        }
        void Land(){
            bool hadFlight=Flying;if(!hadFlight)SetFlight(true);
            if(Physics.Raycast(transform.position+Vector3.up*.1f,Vector3.down,out var hit,500,-1,QueryTriggerInteraction.Ignore)){
                SetFlight(false);h.DevPosition(hit.point+Vector3.up*.03f,0,false);
            }else {SetFlight(hadFlight);h.Notice("脚下没有可落地表面");}
        }
        void Gate(){
            var gate=Here<DevZoneGate>().Where(g=>g.区域 && (g.区域.ClosestPoint(transform.position+Vector3.up*.5f)-transform.position-Vector3.up*.5f).sqrMagnitude<.001f).OrderBy(g=>(g.transform.position-transform.position).sqrMagnitude).FirstOrDefault();
            if(gate){gate.Open();h.Notice("已触发区域开门事件");}else h.Notice("当前区域未配置验证门");
        }
        void ClearRoom(){
            h.arena.DevDiscardPending();
            foreach(var m in Here<Monster>()){m.health=0;m.gameObject.SetActive(false);Destroy(m.gameObject);}
            foreach(var bolt in Here<EnemyBolt>()){bolt.gameObject.SetActive(false);Destroy(bolt.gameObject);}
            foreach(var wave in Here<ResonanceWave>())Destroy(wave.gameObject);
        }
        void Freeze(){
            if(!FrozenAI){FrozenAI=true;frozenAt=Time.time;PauseAgents();}
            else{pausedTotal+=Time.time-frozenAt;FrozenAI=false;foreach(var entry in stopped)if(entry.Key && entry.Key.isOnNavMesh)entry.Key.isStopped=entry.Value;stopped.Clear();}
        }
        void PauseAgents(){foreach(var a in Here<NavMeshAgent>())if(a.isOnNavMesh && !stopped.ContainsKey(a)){stopped.Add(a,a.isStopped);a.isStopped=true;}}
        void Scale(float s){
            if(h && h.tuning)h.SetResumeSpeed(s);
            else Time.timeScale=s;
            Time.fixedDeltaTime=.02f*s;
        }
        void Step(int delta){int i=Array.IndexOf(scales,Time.timeScale);Scale(scales[Mathf.Clamp((i<0?3:i)+delta,0,4)]);}
        internal bool InputTick(){
            if(!DebugPlay.Enabled || !h || !ui)return false;
            if(h.tuning)return false;
            var k=Keyboard.current;if(k==null)return Popup;
            if(k.tKey.wasPressedThisFrame){if(!Popup && h.wheel){h.wheel=false;h.selectedKit=null;}TogglePopup();return true;}
            if(Popup){if(k.escapeKey.wasPressedThisFrame)TogglePopup();return true;}
            if(k.vKey.wasPressedThisFrame)SetFlight(!Flying);
            if(Count>0 && (k.leftBracketKey.wasPressedThisFrame || k.rightBracketKey.wasPressedThisFrame))
                Teleport((selected<0?(k.leftBracketKey.wasPressedThisFrame?Count-1:0):(selected+(k.leftBracketKey.wasPressedThisFrame?-1:1)+Count)%Count));
            if(k.f5Key.wasPressedThisFrame)Gate();
            if(k.f6Key.wasPressedThisFrame)God=!God;
            if(k.f7Key.wasPressedThisFrame)ClearRoom();
            if(k.f8Key.wasPressedThisFrame)Freeze();
            if(k.f9Key.wasPressedThisFrame)Scale(Mathf.Approximately(Time.timeScale,.25f)?1:.25f);
            if(k.minusKey.wasPressedThisFrame)Step(-1);if(k.equalsKey.wasPressedThisFrame)Step(1);
            if(k.f10Key.wasPressedThisFrame)HideHud=!HideHud;
            return false;
        }
        internal bool InfiniteStamina=>endurance;
        void OnDestroy(){if(FrozenAI)Freeze();pausedTotal=0;ColorLock=-1;Scale(1);ReleaseOverlay();}
        void LateUpdate(){
            if(!h)return;
            if(endurance)h.stamina=h.balance.体力上限;
            if(Time.unscaledTime>=nextRead){nextRead=Time.unscaledTime+.2f;if(FrozenAI)PauseAgents();Readout();}
        }
        float nextRead;
        internal void BuildPage(int page,VisualElement area,Action refresh){
            string Shortcut(string name,string key)=>DebugPlay.Enabled ? name+" "+key : name;
            void Button(string name,Action action)=>area.Add(new Button(()=>{action();refresh();}){text=name,focusable=false});
            void Check(string name,bool state,Action<bool> action){var t=new Toggle(name){value=state};t.RegisterValueChangedCallback(e=>action(e.newValue));area.Add(t);}
            void Slide(string name,float lo,float hi,float value,Action<float> action){var s=new Slider(name,lo,hi){value=value,showInputField=true};s.RegisterValueChangedCallback(e=>action(e.newValue));area.Add(s);}
            if(page==5)BuildEncounterPage(area);
            else if(page==1){
                area.Add(new Label("生存与动作"));Check(Shortcut("无敌","F6"),God,v=>God=v);Check("无限体力",endurance,v=>endurance=v);Check("无限装备区备弹",Ammo,v=>Ammo=v);Check("立即切枪",FastDraw,v=>FastDraw=v);
                Button("自扣 40 HP",()=>h.health=Mathf.Max(1,h.health-40));Button("回满生命和体力",()=>{h.health=h.balance.生命上限;h.stamina=h.balance.体力上限;});
                Button("填满装备区",()=>{h.pack.Add(Item.急救包,1,true,true);h.pack.Add(Item.红弹,60,true,true);h.pack.Add(Item.蓝弹,60,true,true);for(int i=0;i<h.pack.StorageStart;i++)h.pack.Add((Item)(i%2),60,true,true);});
                Button("领取无限弹药装置",()=>h.pack.Add(Item.无限弹药装置,1,true,true));
                Button("领取跳跃型装置",()=>h.Notice(h.pack.Add(Item.跳跃型装置,1,true,true)>0?"跳跃型装置已放入装备区":"装备区空间不足"));
                Button("仓储区刷急救包",()=>h.Notice(h.pack.Add(Item.急救包,1,false,true)>0?"已放入仓储区":"仓储区空间不足"));
            }else if(page==3){
                Check(Shortcut("穿墙飞行","V"),Flying,SetFlight);Slide("飞行速度 m/s",7,42,speed,v=>speed=v);Slide("Shift 加速倍率",1,6,boost,v=>boost=v);
                Button("落回地面",Land);Check("准星测距 / 高度",measure,v=>measure=v);Check("NavMesh 覆盖",nav,SetNav);Check("触发器 / 空气墙线框",wire,SetWire);Button(Shortcut("打开当前门禁","F5"),Gate);
                area.Add(new Label("出生点"));
                if(DebugPlay.Enabled)
                {
                    Check("进关自动弹出传送列表",Read(Pref+"auto","0")=="1",v=>Write(Pref+"auto",v?"1":"0"));
                    Check("记住上次出生点",Read(Pref+"remember","0")=="1",v=>Write(Pref+"remember",v?"1":"0"));
                }
                for(int i=0;i<Count;i++){int n=i;Button(Label(i),()=>Teleport(n));}
            }else if(page==4){
                var modes=new List<string>{"正常轮转","强制全红","强制全蓝","强制中间态（免疫）"};var list=new DropdownField("怪物极性",modes,ColorLock+1);list.RegisterValueChangedCallback(e=>ColorLock=modes.IndexOf(e.newValue)-1);area.Add(list);
                var boss=Here<Monster>().FirstOrDefault(m=>m.data && m.data.种类==Family.叹息之柱);
                if(boss){for(int i=0;i<boss.data.阶段.Length;i++){int p=i;Button("阶段 "+(p+1),()=>boss.DevPillar(p,-1));}
                    if(boss.P15)Button("阶段 "+(boss.data.阶段.Length+1)+" · 炉顶核心",()=>boss.DevPillar(boss.data.阶段.Length,-1));
                    string[] skills={"机械鼠","升空追踪弹","红色逻辑强力场","蓝色逻辑强力场","暴露亮眼"};for(int i=0;i<skills.Length;i++){int s=i;Button(skills[i],()=>boss.DevPillar(-1,s));}}
                else if(!BuildWhalePhases(area))area.Add(new Label("当前场上没有叹息之柱"));
                Button(Shortcut("清场","F7"),ClearRoom);Check(Shortcut("冻结 AI","F8"),FrozenAI,v=>{if(v!=FrozenAI)Freeze();});foreach(float s in scales)Button("时间 ×"+s,()=>Scale(s));
                Check("性能监控",performance,v=>performance=v);Check(Shortcut("隐藏战斗 HUD","F10"),HideHud,v=>HideHud=v);
            }
        }
    }
}
