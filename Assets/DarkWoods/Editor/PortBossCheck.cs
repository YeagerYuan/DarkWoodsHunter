using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine.UIElements;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static class PortBossCheck
    {
        const string Pending="DarkWoods.PortBossCheck";
        const BindingFlags Private=BindingFlags.NonPublic|BindingFlags.Instance;
        static IEnumerator script;
        static int frame,errors;
        static double deadline;
        static Hunter H=>Hunter.Current;
        static void Require(bool ok,string name)
        {
            if(!ok)throw new Exception(name);
            Debug.Log("PORT PASS "+name);
        }
        public static void RunWhale()
        {
            SessionState.SetBool(Pending+".WhaleOnly",true);
            Run();
        }
        public static void RunNexus()
        {
            if(!Application.isBatchMode)throw new Exception("仅在隔离批处理工程运行");
            SessionState.SetBool(Pending,true);
            SessionState.SetBool(Pending+".Nexus",true);
            EditorApplication.delayCall+=()=>GateDebugLaunch.TestBoss(2,new BossTestLoadout{health=5000,phase=3});
        }
        public static void Run()
        {
            if(!Application.isBatchMode)throw new Exception("仅在隔离批处理工程运行");
            SessionState.SetBool(Pending,true);
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/DarkWoods/Game/Scenes/修普诺斯港.unity");
            // Let package registration and search indexing finish before the play-mode domain reload.
            double earliest=EditorApplication.timeSinceStartup+4;
            void StartWhenReady()
            {
                if(EditorApplication.timeSinceStartup<earliest || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
                EditorApplication.update-=StartWhenReady;
                DebugPlay.Enable();
                EditorApplication.EnterPlaymode();
            }
            EditorApplication.update+=StartWhenReady;
        }
        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.playModeStateChanged+=state=>{
                if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Pending,false))return;
                SessionState.EraseBool(Pending);
                Time.captureDeltaTime=1f/30;
                deadline=EditorApplication.timeSinceStartup+300;
                Application.logMessageReceived+=(m,s,t)=>{if(t==LogType.Exception||t==LogType.Error)errors++;};
                script=SessionState.GetBool(Pending+".Nexus",false)?NexusFromTerminal():Steps();
                SessionState.EraseBool(Pending+".Nexus");
                EditorApplication.update+=Step;
            };
        }
        static void Step()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("timeout");
                if(Time.frameCount==frame)return;
                frame=Time.frameCount;
                if(!script.MoveNext()){EditorApplication.update-=Step;EditorApplication.Exit(0);}
            }
            catch(Exception e){Debug.LogError("PORT FAIL "+e);EditorApplication.Exit(1);}
        }
        static void Move(Vector3 point)
        {
            var c=H.GetComponent<CharacterController>();
            c.enabled=false;H.transform.position=point;c.enabled=true;Physics.SyncTransforms();
        }
        static IEnumerator FatalHit()
        {
            yield return null;
            H.Kill();
            Debug.Log($"PORT killed at {Time.unscaledTime}");
        }
        static IEnumerable WalkToNexus(TrafficNexus nexus,int stage)
        {
            var start=H.transform.position;
            Require(nexus && !nexus.Active && !nexus.InJunction(start),"south terminal outside battle");
            var controls=(InputActionAsset)typeof(Hunter).GetField("controls",Private).GetValue(H);
            var devices=controls.devices;
            var settings=InputSystem.settings;
            var focus=settings.editorInputBehaviorInPlayMode;
            var background=settings.backgroundBehavior;
            if(EditorUtility.IsPersistent(settings))InputSystem.settings=Object.Instantiate(settings);
            InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            var keys=InputSystem.AddDevice<Keyboard>();
            var move=controls["Player/Move"];
            float axis=0;
            void Forward()
            {
                if(InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
                keys.MakeCurrent();
                InputState.Change(keys,new KeyboardState(Key.W),InputUpdateType.Dynamic);
                axis=move.ReadValue<Vector2>().y;
            }
            try
            {
                controls.devices=new InputDevice[]{keys};
                InputSystem.onAfterUpdate+=Forward;
                for(int i=0;i<10 && axis<.9f;i++)yield return null;
                Require(axis>.9f && !H.Frozen,$"W reaches live movement controls axis={axis} enabled={move.enabled} frozen={H.Frozen}");
                var beforeEntry=H.transform.position;
                for(int i=0;i<300 && !nexus.Active && Vector3.Distance(start,H.transform.position)<36;i++)
                {
                    beforeEntry=H.transform.position;
                    yield return null;
                }
                var entry=H.transform.position;
                float speed=Mathf.Max(2f,H.balance.持枪走跑蹲.x);
                float preparation=Mathf.Max(.5f,nexus.配置.首次准备秒数)+Vector3.Distance(entry,nexus.Corner(3))/speed;
                Require(nexus.Active && !nexus.Green && nexus.Safe==3 && nexus.Target==0 &&
                    Vector3.Distance(entry,beforeEntry)<speed*Time.maximumDeltaTime+.5f &&
                    Mathf.Abs(nexus.Remaining-preparation)<.5f,
                    $"street starts in place, 4 to 1, preparation {nexus.Remaining:F2}/{preparation:F2}s");
            }
            finally
            {
                InputSystem.onAfterUpdate-=Forward;
                controls.devices=devices;
                InputSystem.RemoveDevice(keys);
                if(InputSystem.settings!=settings)InputSystem.settings=settings;
                else
                {
                    settings.backgroundBehavior=background;
                    settings.editorInputBehaviorInPlayMode=focus;
                }
            }
            yield return null;
            var end=H.transform.position;
            Require(Vector3.Distance(start,end)>5 && nexus.Active && nexus.PhaseIndex==stage-1,
                $"walk forward from {start} to {end}, active={nexus.Active} phase={nexus.PhaseIndex+1} expected={stage}");
        }

        static IEnumerator NexusFromTerminal()
        {
            for(int i=0;i<35;i++)yield return null;
            var district=H.arena.GetComponent<PortDistrict>();
            var terminal=(MemoryTerminal)typeof(MemoryTerminal).GetMethod("Nearby",Private|BindingFlags.Static).Invoke(null,new object[]{H});
            Require(terminal && terminal.name=="战前记忆体 · 交通中枢","player test launched at traffic terminal");
            var nexus=Object.FindFirstObjectByType<TrafficNexus>();
            Debug.Log($"PORT terminal HP {H.health}/{H.balance.生命上限}, linked={district.路口==nexus}, nexus={nexus.transform.position}");
            LeviathanCheck.CaptureFrame(H.eye,"TerminalStart");
            float initial=H.health;
            H.health=2500;
            for(int i=0;i<5;i++)yield return null;
            var battle=(VisualElement)typeof(HunterHUD).GetField("battle",Private).GetValue(H.GetComponent<HunterHUD>());
            float bar=battle.Q("lifeBar").style.width.value.value;
            typeof(MemoryTerminal).GetMethod("Upload",Private).Invoke(terminal,new object[]{H});
            float restored=H.health;
            foreach(var step in WalkToNexus(nexus,3))yield return step;
            Require(district.路口==nexus && district.中枢奖励.战区中心==nexus.transform,"district and P3 reward point at the same boss");
            // UI Toolkit 的样式在布局更新后才可读，冷启动时等待实际就绪。
            var heading=battle.Q<Label>("bossTitle");
            var shield=battle.Q("bossShieldWrap");
            for(int i=0;i<60 && (i<6 || heading.text!="赫尔墨斯" ||
                shield.resolvedStyle.display!=DisplayStyle.None);i++)yield return null;
            var title=heading.text;
            Require(title=="赫尔墨斯" && battle.Q<Label>("bossSub").text=="神使" &&
                battle.Q<Label>("bossAction").text.Contains("区") &&
                shield.resolvedStyle.display==DisplayStyle.None && !GameObject.Find("利维坦 · 海上风暴"),
                $"traffic boss keeps its own HUD and weather (title={title}, shield={shield.resolvedStyle.display})");
            Require(initial==5000 && H.balance.生命上限==5000 && restored==5000 && Mathf.Approximately(bar,50),
                $"test HP {initial}, half bar {bar}%, upload restores {restored}");
            LeviathanCheck.CaptureFrame(H.eye,"TerminalActive");
            H.Kill();
            while(H.health<=0 || H.Frozen)yield return null;
            Require(H.health==5000 && !nexus.Active,"respawn at test maximum before junction");
            foreach(var step in WalkToNexus(nexus,3))yield return step;
            var dev=H.GetComponent<DevDebugController>();
            Require(dev.TestAtTerminal(2,new BossTestLoadout{health=42,phase=1}),"change test profile");
            var source=H.arena.balance?H.arena.balance:H.arena.library.玩家;
            Require(H.health==42 && H.balance.生命上限==source.生命上限 && source.生命上限<5000,"ordinary profile restores original cap");
            for(int i=0;i<5;i++)yield return null;
            foreach(var step in WalkToNexus(nexus,1))yield return step;
            Require(errors==0,"no errors in terminal launch and retry");
        }
        static IEnumerator Steps()
        {
            bool whaleOnly=SessionState.GetBool(Pending+".WhaleOnly",false);
            SessionState.EraseBool(Pending+".WhaleOnly");
            for(int i=0;i<35;i++)yield return null;
            var dev=H.GetComponent<DevDebugController>();
            var port=H.arena.GetComponent<HypnosPort>();
            var district=H.arena.GetComponent<PortDistrict>();
            var item=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/关卡物资/无限弹药装置.prefab");
            Require(item && item.GetComponent<ArenaObject>().LooseKind==Item.无限弹药装置 && item.transform.childCount==11,"device prefab");
            Require(port.ReadyForTest,"three stations");
            var cfg=new BossTestLoadout{health=42,phase=2,unlimited=true,kits=1,red=45,blue=66};
            cfg.guns[2]=Item.红狙;cfg.guns[4]=Item.红色步枪;
            foreach(int id in whaleOnly ? new[]{1} : new[]{0,2,1})
            {
                Require(dev.TestAtTerminal(id,cfg),"spawn "+id);
                for(int i=0;i<5;i++)yield return null;
                var terminal=(MemoryTerminal)typeof(MemoryTerminal).GetMethod("Nearby",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,new object[]{H});
                Debug.Log("PORT location "+H.transform.position+" terminal "+terminal);
                Require(terminal && terminal.name.Contains("战前记忆体") && H.health==42,"usable station "+id);
                if(id==0)
                {
                    var door=district.工厂大门;
                    Move(door.transform.position+door.transform.forward*2f+Vector3.up*.1f);
                    Require(door.TryOpen(H),"Babbage entrance");
                    for(int i=0;i<240 && !door.FullyOpen;i++)yield return null;
                    Move(district.炉心位置.TransformPoint(10,.09f,0));
                    for(int i=0;i<35;i++)yield return null;
                    for(int i=0;i<400 && H.cinematic;i++)yield return null;
                    Require(H.arena.Boss && H.arena.Boss.PhaseIndex==1 && GameObject.Find("首领战 · 封锁来路"),"Babbage stage 2 and wall");
                }
                if(id==2)
                {
                    foreach(var step in WalkToNexus(district.路口,2))yield return step;
                    var limit=typeof(TrafficNexus).GetMethod("LimitPlayer",Private);
                    var delta=(Vector3)limit.Invoke(district.路口,new object[]{H.transform.position,Vector3.back*120});
                    Require(delta.z> -100,"traffic boundary");
                }
                if(id!=1)continue;
                var hud=H.GetComponent<HunterHUD>();
                H.transform.LookAt(new Vector3(terminal.transform.position.x,H.transform.position.y,terminal.transform.position.z));
                for(int i=0;i<4;i++)yield return null;
                var tag=(VisualElement)typeof(HunterHUD).GetField("lootTag",Private).GetValue(hud);
                Require(tag!=null && tag.style.display.value!=DisplayStyle.None && ((Label)tag[0]).text=="F" && ((Label)tag[1]).text=="上传记忆体","floating terminal key");
                var pack=H.pack;
                Require(pack.Cycle(0,-1) && pack.Equipped(0).kind==Item.红色步枪 && pack.Cycle(0) && pack.Equipped(0).kind==Item.红枪 && !pack.Cycle(1),"wheel wrap");
                Require((bool)typeof(Hunter).GetProperty("UnlimitedReserve",Private).GetValue(H),"unlimited");
                var device=pack.items.Find(s=>s.kind==Item.无限弹药装置);
                int cell=device.cell;
                Require(pack.Move(device,pack.StorageStart) && !(bool)typeof(Hunter).GetProperty("UnlimitedReserve",Private).GetValue(H) && pack.Move(device,cell),"storage disables unlimited");
                H.magazine[0]=3;
                typeof(MemoryTerminal).GetMethod("Upload",Private).Invoke(terminal,new object[]{H});
                Require(H.health==H.balance.生命上限,"heal");
                H.Reload();
                Require(H.magazine[0]==3,"must reload");
                for(int i=0;i<240 && H.magazine[0]==3;i++)yield return null;
                Require(H.magazine[0]>3 && pack.Count(Item.红弹)==45,"free reserve after reload");
                pack.Spend(Item.红弹,28);pack.items.RemoveAll(s=>s.kind==Item.急救包);pack.Add(Item.跳跃型装置,1,true);
                H.magazine[0]=0;
                Move(new Vector3(111,.12f,1));
                for(int i=0;i<10;i++)yield return null;
                var whale=Object.FindFirstObjectByType<Leviathan>();
                Require(whale && whale.Alive && port.甲板炮.All(g=>!g.enabled) && port.船上核心.All(c=>!c.gameObject.activeSelf),"port whale only");
                Require(GameObject.Find("首领战 · 封锁来路"),"closed bridge");
                Require(whale.State==Leviathan.Stage.入场 && H.cinematic,"boarding starts whale breach");
                var clock=typeof(Leviathan).GetProperty("ArrivalTime",Private);
                float[] beats={.9f,1.65f,2.42f,3.54f,4.5f,5.25f,5.9f,6.74f,7.99f,8.9f};
                int beat=0;
                float healthOnBoard=H.health;
                while(whale && whale.State==Leviathan.Stage.入场)
                {
                    float t=(float)clock.GetValue(whale);
                    if(beat<beats.Length && t>=beats[beat])
                    {
                        var sky=RenderSettings.skybox;
                        float rain=sky && sky.HasProperty("_Squall") ? sky.GetFloat("_Squall") : -1;
                        if(!H.cinematic || H.health!=healthOnBoard || t<5.35f && rain>0 || t>=7.65f && rain<.99f)
                            throw new Exception($"arrival at {t} rain={rain} camera={H.cinematic} hp={H.health}");
                        Debug.Log($"LV FRAME {beat} t={t} rain={rain}");
                        LeviathanCheck.CaptureFrame(H.eye,"LVArrival"+beat++,1440,810);
                    }
                    yield return null;
                }
                Require(beat==beats.Length && whale && !H.cinematic && RenderSettings.skybox.GetFloat("_Squall")>.99f,
                    "breach, plunge, storm, return control");
                for(int i=0;i<5;i++)yield return null;
                var battle=(VisualElement)typeof(HunterHUD).GetField("battle",Private).GetValue(hud);
                double refreshDeadline=EditorApplication.timeSinceStartup+2;
                while(!battle.Q<Label>("bossTitle").text.Contains("利维坦") && EditorApplication.timeSinceStartup<refreshDeadline)yield return null;
                Require(battle.Q("bossLife")!=null && battle.Q<Label>("bossTitle").text=="利维坦" &&
                    battle.Q<Label>("bossSub").text=="这片海域的支配者" &&
                    !battle.Q<Label>("bossTitle").text.Contains("/") && !battle.Q<Label>("bossTitle").text.Contains("%"),"no numeric boss health");
                Require(battle.Q("bossShieldWrap").resolvedStyle.display!=DisplayStyle.None && battle.Q("bossShieldBar").style.width.value.value>99,"blue shield visible");
                Require(battle.Q("healTrack")==null && battle.Q("healBar")==null && battle.Q("bossCue")==null &&
                    battle.Q("hints")==null && battle.Q("bindings")==null && battle.Q("shortcuts")==null,"no center bar, boss tips or shortcuts");
                LeviathanCheck.CaptureFrame(H.eye,"BeforeDeath");
                var printer=(Component)typeof(MemoryTerminal).GetProperty("Printer",Private).GetValue(terminal);
                var hatch=printer.GetComponentInChildren<DeviceRig>(true).transform.Find("Hatch");
                float DoorAngle()=>Quaternion.Angle(hatch.localRotation,Quaternion.identity);
                H.StartCoroutine(FatalHit());
                for(int i=0;i<5 && H.health>0;i++)yield return null;
                Require(H.health<=0,"fatal hit");
                double until=EditorApplication.timeSinceStartup+90;
                float fatal=Time.unscaledTime;
                bool glitch=false,closed=false,opening=false;
                while((H.health<=0 || H.Frozen) && EditorApplication.timeSinceStartup<until)
                {
                    float dt=Time.unscaledTime-fatal;
                    if(!glitch && dt>.25f){LeviathanCheck.CaptureFrame(H.eye,"Glitch");glitch=true;}
                    if(H.health>0 && !closed && DoorAngle()<1)
                    {
                        Require(dt>=H.balance.死亡故障时长,"death interval");
                        // 同步读回屏幕可能跳过整段开门动画，直接检查真实门轴。
                        closed=true;
                    }
                    if(closed && !opening && DoorAngle()>5 && DoorAngle()<110)
                    {
                        opening=true;
                    }
                    yield return null;
                }
                Require(glitch && closed && opening && !H.Frozen && DoorAngle()>110,$"recovery timeline glitch={glitch} closed={closed} opening={opening} frozen={H.Frozen} elapsed={Time.unscaledTime-fatal} hp={H.health}");
                LeviathanCheck.CaptureFrame(H.eye,"Open");
                Require((string)typeof(HunterHUD).GetField("spokenText",Private).GetValue(hud)==BossSpeech.Load().出舱.台词,"Sonny after door opens");
                yield return null;
                Debug.Log($"PORT respawn t={Time.unscaledTime} deaths={H.Deaths} health={H.health} pos={H.transform.position} target={terminal.复活位置.position} whale={whale} wall={GameObject.Find("首领战 · 封锁来路")} scale={Time.timeScale}");
                Require(H.health>0 && !whale && !GameObject.Find("首领战 · 封锁来路") && Vector3.Distance(H.transform.position,terminal.复活位置.position)<1,"death and return");
                Require(pack.Count(Item.红弹)==45 && pack.Count(Item.急救包)==1 && pack.Count(Item.跳跃型装置)==1 && H.magazine[0]==3,"consumables and permanent gear");
                var speaker=typeof(HunterHUD).GetField("sonny",Private).GetValue(hud);
                var bot=(Transform)speaker.GetType().GetField("bot",Private).GetValue(speaker);
                var paper=(RectTransform)speaker.GetType().GetField("paper",Private).GetValue(speaker);
                for(int i=0;i<14;i++)yield return null;
                Require(bot.gameObject.activeInHierarchy && paper.gameObject.activeInHierarchy,"Sonny joins port revival speech");
                LeviathanCheck.CaptureFrame(H.eye,"PortSonnyTalk");
                for(int i=0;i<420 && bot.gameObject.activeSelf;i++)yield return null;
                Require(!bot.gameObject.activeSelf && !paper.gameObject.activeInHierarchy,"Sonny hidden when port goes quiet");
                LeviathanCheck.CaptureFrame(H.eye,"PortSonnyIdle");
                Move(new Vector3(111,.12f,1));
                for(int i=0;i<10;i++)yield return null;
                whale=Object.FindFirstObjectByType<Leviathan>();
                Require(whale && whale.Alive && whale.PhaseIndex==0,"retry from first phase");
                Require(whale.State!=Leviathan.Stage.入场 && !H.cinematic,"retry skips arrival");
                var authored=H.arena.library.港区利维坦;
                Require(whale.配置==authored && authored.Count>=3 && whale.Life==authored.阶段[0].核心生命 &&
                    JsonUtility.ToJson(whale.CurrentPhase)==JsonUtility.ToJson(authored.阶段[0]),"port uses all independent phases");
                H.tuning=true;
                yield return null;
                var options=battle.panel.visualTree.Q<ScrollView>("options");
                Require(options!=null && !options.Query<Button>().ToList().Any(b=>b.name?.StartsWith("leviathan-phase-")==true),
                    "no standalone stage buttons at the port");
                H.tuning=false;
                for(int i=0;i<160 && whale.State==Leviathan.Stage.潜航;i++)yield return null;
                var rings=(System.Collections.Generic.List<GameObject>)typeof(Leviathan).GetField("marks",Private).GetValue(whale);
                Require(rings.Count>0 && rings.All(r=>r.transform.position.x>95),"world space circles");
                bool checkedBuoys=false;
                for(int i=0;i<1300 && whale.State!=Leviathan.Stage.预警;i++)
                {
                    if(!checkedBuoys && whale.State==Leviathan.Stage.上浮)
                    {
                        var hatchlings=(System.Collections.IList)typeof(Leviathan).GetField("hatchlings",Private).GetValue(whale);
                        Require(hatchlings.Count==whale.CurrentPhase.蓝光数量,"port hatches surviving pods");
                        checkedBuoys=true;
                    }
                    H.health=100;
                    yield return null;
                }
                Require(checkedBuoys && whale.State==Leviathan.Stage.预警 && !whale.transform.Find("跃起扫射 · 航迹"),"port line warning");
                float lane=(float)typeof(Leviathan).GetField("lane",Private).GetValue(whale);
                for(int i=0;i<240 && whale.State==Leviathan.Stage.预警;i++)
                {
                    H.health=200;
                    yield return null;
                }
                Require(whale.State==Leviathan.Stage.激光,$"port beam at emergence {whale.State} health={H.health}");
                Move(new Vector3(123,.15f,lane));
                yield return null;
                var eye=(GameObject)typeof(Leviathan).GetField("eye",Private).GetValue(whale);
                H.slot=1;H.guard=true;H.stamina=H.balance.体力上限;
                H.eye.transform.LookAt(eye.transform);
                typeof(Leviathan).GetMethod("TickLaser",Private).Invoke(whale,new object[]{whale.Shield+.1f});
                Require(whale.State==Leviathan.Stage.僵直,"port reflection");
                // Use a short second phase with two test guards in the transient clone.
                whale.配置=Object.Instantiate(whale.配置);
                var openingStage=whale.CurrentPhase;
                whale.配置.阶段=new[]{openingStage,new LeviathanPhase{
                    核心生命=81,入场等待=.12f,阶段名="测试",水柱覆盖率=2,破盾所需累计反射秒数=4,
                    开场召唤=new[]{new Group{怪物=H.arena.library.Get("标准巡逻机器人"),数量=2}},
                    召唤点=new[]{new Vector3(7,0,8),new Vector3(-7,0,8)}}};
                H.slot=0;H.guard=false;
                typeof(Hunter).GetMethod("CastWeaponRay",Private).Invoke(H,new object[]{false,H.Weapon,2000f});
                Require(whale.Alive && whale.State==Leviathan.Stage.下潜,"phase one health gate");
                for(int i=0;i<300 && whale.PhaseIndex==0;i++)yield return null;
                var units=(System.Collections.Generic.List<Monster>)typeof(Leviathan).GetField("guards",Private).GetValue(whale);
                Require(whale.PhaseIndex==1 && whale.Shield==4 && whale.Life==81 && units.Count==2,"two summoned guards and phase stats");
                Object.Destroy(units[0].gameObject);
                for(int i=0;i<15;i++)yield return null;
                Require(units.Count==1 && whale.State==Leviathan.Stage.护卫,"wait for last guard");
                Object.Destroy(units[0].gameObject);
                for(int i=0;i<40 && whale.State!=Leviathan.Stage.水圈;i++)yield return null;
                Require(whale.State==Leviathan.Stage.水圈 && rings.Count>0 && whale.CurrentPhase.水柱覆盖率==2,"phase two attacks after guards");
                whale.CurrentPhase.水柱伤害=0;
                whale.CurrentPhase.蓝光数量=0;
                whale.CurrentPhase.预警线最大纵向偏移=0;
                for(int i=0;i<1400 && whale.State!=Leviathan.Stage.预警;i++)yield return null;
                Require(whale.State==Leviathan.Stage.预警,"phase two warning");
                float secondLane=(float)typeof(Leviathan).GetField("lane",Private).GetValue(whale);
                for(int i=0;i<240 && whale.State==Leviathan.Stage.预警;i++)
                {
                    H.health=200;
                    yield return null;
                }
                Require(whale.State==Leviathan.Stage.激光,"second beam at emergence");
                Move(new Vector3(123,.15f,secondLane));
                yield return null;
                H.slot=1;H.guard=true;H.stamina=H.balance.体力上限;H.eye.transform.LookAt(eye.transform);
                typeof(Leviathan).GetMethod("TickLaser",Private).Invoke(whale,new object[]{whale.Shield+.1f});
                H.slot=0;H.guard=false;
                typeof(Hunter).GetMethod("CastWeaponRay",Private).Invoke(H,new object[]{false,H.Weapon,2000f});
                Require(!whale.Alive,"port core defeated");
                for(int i=0;i<300 && whale;i++)yield return null;
                yield return null;
                Require(!GameObject.Find("首领战 · 封锁来路") && !whale,"bridge reopens");
            }
            if(whaleOnly){Require(errors==0,"no whale errors");yield break;}
            Move(new Vector3(111,.08f,1));
            for(int n=0;n<2;n++)
            {
                var data=H.arena.library.Get((n==0?"红":"蓝")+"色追踪巡逻机器人");
                Require(data && data.近战追踪,"chaser asset "+n);
                var bot=H.arena.Spawn(data,H.transform.position+new Vector3(0,1.4f,3));
                bot.startingColor=1-n;
                yield return null;
                H.eye.transform.LookAt(bot.transform.position+Vector3.up*.9f);
                var hud=H.GetComponent<HunterHUD>();
                var bars=(System.Collections.Generic.List<VisualElement>)typeof(HunterHUD).GetField("enemies",Private).GetValue(hud);
                void Refresh()=>typeof(HunterHUD).GetMethod("UpdateEnemyLabels",Private).Invoke(hud,null);
                var collider=bot.GetComponent<Collider>();
                float before=bot.health;
                bot.Hit(collider,1-n,10,1);
                Refresh();
                Require(bot.health==before && bars.All(b=>b.style.display.value==DisplayStyle.None),"no bar for immune hit "+n);
                bot.Hit(collider,n,10,1);
                Refresh();
                Require(bot.health<before && bars.Any(b=>b.style.display.value!=DisplayStyle.None && b.childCount==2 && b[0].style.width.value.value>b[1].style.width.value.value),"damage trail "+n);
                for(int i=0;i<65;i++)yield return null;
                Require(bot.flyingWorker && bot.polarity==n && !bot.Changing && Vector3.Distance(bot.transform.position,H.transform.position)<2.6f,"hover pursuit "+n);
                Object.Destroy(bot.gameObject);
            }
            Require(errors==0,"no errors");
        }
    }
}
