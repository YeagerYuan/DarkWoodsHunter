using System;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using UnityEngine.ProBuilder;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static partial class TransmissionBuild
    {
        const string Key="Hypnos.QA";
        const string TestLog="Library/HypnosQA.txt";
        const BindingFlags Flags=BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance;
        static int step;
        static double wait,timeout;
        static void Record(string message)=>File.AppendAllText(TestLog,message+Environment.NewLine);
        static void Assert(bool valid,string name)
        {
            Record((valid?"PASS ":"FAIL ")+name);
            if(!valid)throw new InvalidOperationException(name);
        }
        static object Read(object target,string name)=>target.GetType().GetField(name,Flags).GetValue(target);
        static void Write(object target,string name,object value)=>target.GetType().GetField(name,Flags).SetValue(target,value);
        static object Call(object target,string name,params object[] args)=>target.GetType().GetMethod(name,Flags).Invoke(target,args);
        [InitializeOnLoadMethod]
        static void Bind()
        {
            EditorApplication.playModeStateChanged-=Mode;
            EditorApplication.playModeStateChanged+=Mode;
        }
        static void Mode(PlayModeStateChange state)
        {
            if(!SessionState.GetBool(Key,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                step=0;wait=0;timeout=EditorApplication.timeSinceStartup+200;
                EditorApplication.update+=Tick;
            }
            if(state==PlayModeStateChange.EnteredEditMode)
            {
                EditorApplication.update-=Tick;SessionState.EraseBool(Key);
                Record("RESTORED  "+SceneManager.GetActiveScene().name+" dirty="+SceneManager.GetActiveScene().isDirty);
            }
        }
        // No scene saved. The tutorial is loaded only in the play session. No archive writes.
        public static void Verify()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode || EditorSceneManager.playModeStartScene || SceneManager.GetActiveScene().name!="灰潮港")return;
            File.WriteAllText(TestLog,"START  "+DateTime.Now+Environment.NewLine);
            SessionState.SetBool(Key,true);EditorApplication.EnterPlaymode();
        }
        static void EndTest(string result)
        {
            Record(result);EditorApplication.update-=Tick;EditorApplication.ExitPlaymode();
        }
        static MemoryTerminal CallStaticTerminal(Hunter h) =>
            (MemoryTerminal)typeof(MemoryTerminal).GetMethod("Nearby",BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public).Invoke(null,new object[]{h});
        static void Tick()
        {
            if(!EditorApplication.isPlaying)return;
            double now=EditorApplication.timeSinceStartup;
            if(now>timeout){EndTest("TIMEOUT "+step);return;}
            if(now<wait)return;
            try
            {
                Hunter h=Hunter.Current;
                if(!h || h.pack==null || HarbourWorld.Loading)return;
                var hud=h.GetComponent<HunterHUD>();
                if(!hud)return;
                var root=(VisualElement)Read(hud,"root");
                if(root==null)return;
                if(step==0)
                {
                    if(Time.timeSinceLevelLoad<1)return;
                    var tower=Object.FindObjectsByType<ProBuilderMesh>(FindObjectsSortMode.None).Where(x=>x.name.StartsWith("检修段")).ToArray();
                    Assert(tower.Length>0,"港区路线 "+tower.Length);
                    Assert(tower.All(x=>x.GetComponent<MeshFilter>().sharedMesh && x.GetComponent<MeshFilter>().sharedMesh.vertexCount>0),"ProBuilder 可见网格");
                    int walk=0;
                    foreach(var col in tower.SelectMany(x=>x.GetComponents<BoxCollider>()))
                    {
                        var p=col.bounds.center;
                        if(col.Raycast(new Ray(p+Vector3.up,Vector3.down),out var deck,2) && deck.normal.y>.99f)walk++;
                    }
                    Assert(walk==tower.Sum(x=>x.GetComponents<BoxCollider>().Length),"全部台面碰撞 "+walk);
                    int hits=0;
                    foreach(var seg in tower)
                    {
                        var col=seg.GetComponent<BoxCollider>();
                        if(col && col.Raycast(new Ray(col.bounds.center+Vector3.up,Vector3.down),out var touch,2) && touch.normal.y>.99f)hits++;
                    }
                    Assert(hits==tower.Length,"平台碰撞 "+hits);
                    Write(h,"falling",true);Write(h,"peak",h.transform.position.y+20);
                    Call(h,"CheckFall",true);Assert(h.health==1,"港区重摔一血");
                    Assert(!TrafficNexus.Instance && !TrafficCarDirector.Instance &&
                        Object.FindObjectsByType<Monster>(FindObjectsSortMode.None).Length==0 &&
                        Object.FindObjectsByType<TrafficCarMonster>(FindObjectsSortMode.None).Length==0,"灰潮港自由探索");
                    step=-1;
                    EditorSceneManager.LoadSceneAsyncInPlayMode(Arena.NexusScene,new LoadSceneParameters(LoadSceneMode.Single));return;
                }
                if(step==-1)
                {
                    if(h.gameObject.scene.path!=Arena.NexusScene || Time.timeSinceLevelLoad<1)return;
                    var n=Object.FindFirstObjectByType<TrafficNexus>();
                    Assert(n && n.配置.最大生命>0 && n.配置.SelectPhase(n.配置.Remaining(1))==1,"交通首领阶段");
                    Call(n,"Begin",h);
                    Assert(n.Safe==3 && n.Target==0 && n.At(h.transform.position,3) &&
                        Vector3.Dot(h.transform.forward,(n.Corner(0)-n.Corner(3)).normalized)>.99f,"西南 4 区开场，面向 1 区");
                    var point=(n.Corner(3)+n.Corner(0))*.5f;
                    Assert(!n.OnCrossing(point),"开场黄灯不可攻击");
                    Call(n,"StartLeg");
                    Assert(!n.OnCrossing(n.Corner(3))&&!n.OnCrossing(n.Corner(0)),"两端不可攻击");
                    Assert(n.OnCrossing(point) && !n.OnCrossing((n.Corner(0)+n.Corner(1))*.5f),"第一趟仅西侧斑马线可攻击");
                    var cc=h.GetComponent<CharacterController>();
                    cc.enabled=false;h.transform.position=point;cc.enabled=true;
                    Call(n,"Update");
                    Assert(n.灯面.Any(f=>f.核心.enabled && f.灯[0].enabled),"道路显露红灯");
                    cc.enabled=false;h.transform.position=n.Corner(0);cc.enabled=true;
                    Call(n,"Update");
                    Assert(n.灯面.All(f=>!f.核心.enabled),"到岸核心不可攻击");
                    Call(n,"FinishLeg");
                    Assert(!n.Green && n.Safe==0 && n.Target==1,"抵达 1 区后下一趟前往 2 区");
                    Call(n,"LaunchWhite",h);
                    Assert(Object.FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None).Any(b=>b.kind==Shot.空中追踪&&b.polarity<0&&b.OwnedBy(n.机体)),"中枢复用白弹");
                    n.End(false);
                    step=1;
                    EditorSceneManager.LoadSceneAsyncInPlayMode(Root+"Scenes/新手教程关_巨构版.unity",new LoadSceneParameters(LoadSceneMode.Single));return;
                }
                if(!h.Prologue || Time.timeSinceLevelLoad<.8f)return;
                if(step==1)
                {
                    Assert(h.slot==2 && h.pack.items.Count==1 && !h.guard && h.Armed,"仅携刀");
                    Assert(Object.FindObjectsByType<MemoryTerminal>(FindObjectsSortMode.None).Length==2,"双终端");
                    var sig=Read(hud,"signals");
                    foreach(string f in new[]{"first","second","door","last","gate"})
                    {
                        var obj=Read(sig,f) as Component;
                        Assert(obj,f+" "+(obj?obj.transform.position.ToString():"-"));
                    }
                    var kit=Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None).First(o=>o.name.Contains("医疗补给"));
                    Record("KIT "+kit.transform.position);
                    var sprayer=Object.FindFirstObjectByType<ProjectileEmitter>();
                    Assert(sprayer,"机关存在");
                    foreach(var tint in new[]{(GateColor)0,(GateColor)1})
                    {
                        var old=Object.FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None);
                        Call(sprayer,"Emit",0f,tint,ProjectileEmitter.ProjectileKind.直线弹,10f,1f,120f);
                        var white=Object.FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None).Except(old).Single();
                        Assert(white.polarity==-1 && white.kind==Shot.直线,"机关白弹 "+tint);Object.Destroy(white.gameObject);
                    }
                    var first=(MemoryTerminal)Read(sig,"first");
                    Vector3 pos=h.transform.position;
                    var ctrl=h.GetComponent<CharacterController>();ctrl.enabled=false;
                    h.transform.position=first.transform.position+first.transform.forward*1.33f;
                    Physics.SyncTransforms();
                    var available=CallStaticTerminal(h);
                    h.transform.position=pos;ctrl.enabled=true;
                    Assert(available==first,"入口终端可交互");
                    var text=Resources.Load<SonnyChapter>("Sonny").对话.text.Split('\n');
                    Assert(text.Count(l=>l.StartsWith("?"))==15 && text.Count(l=>l.StartsWith("@"))==14,"剧本操作与选项");
                    Write(hud,"lastText",text[3].Replace("“","").Trim());
                    Assert(((AudioSource)Read(hud,"voice")).clip,"Sonny 音频");
                    Assert(h.PickupBinding.ToLowerInvariant().Contains("f"),"交互键 "+h.PickupBinding);
                    Write(hud,"line",4);Write(hud,"untilSpeech",0f);step++;wait=now+.9;return;
                }
                if(step==2)
                {
                    var choices=GameObject.Find("Sonny/悬浮对白");
                    Assert(h.StoryLocked && Time.timeScale==0 && choices &&
                        choices.GetComponent<Canvas>().renderMode==RenderMode.WorldSpace &&
                        Enumerable.Range(1,3).All(i=>choices.transform.Find("回应 "+i).gameObject.activeInHierarchy),
                        "空间三选一暂停");
                    ScreenCapture.CaptureScreenshot("Library/HypnosChoice.png");
                    step++;wait=now+.5;return;
                }
                if(step==3)
                {
                    var d=Resources.Load<SonnyChapter>("Sonny");Assert(d.档案.Length==8,"八张档案");
                    Call(hud,"Present",d.档案[1],false);
                    step++;wait=now+.8;return;
                }
                if(step==4)
                {
                    ScreenCapture.CaptureScreenshot("Library/HypnosCard.png");
                    step++;wait=now+.5;return;
                }
                if(step==5)
                {
                    Call(hud,"Resume");Write(hud,"line",999);step++;wait=now+.4;return;
                }
                if(step==6)
                {
                    Assert(!h.StoryLocked && Time.timeScale>0,"解锁操作");
                    foreach(var p in Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None))
                        if(p.类型==Role.散落物资 && (p.散落类型==Item.红枪||p.散落类型==Item.蓝枪))p.Use(h);
                    Assert(h.pack.Equipped(0)!=null&&h.pack.Equipped(1)!=null,"桌面两枪装备");
                    foreach(var kind in new[]{Item.红狙,Item.蓝狙,Item.沙漠之蝎红,Item.沙漠之蝎蓝})
                    {
                        Assert(h.pack.StoreGroup(kind,1) && h.pack.Move(h.pack.items.First(x=>x.kind==kind),h.pack.GearStart+(kind is Item.红狙 or Item.蓝狙?3:5)+kind.Slot()),"装备 "+kind);
                    }
                    h.Select(0);h.stamina=34;h.CycleGun();
                    Assert(h.IsMarksman(0)&&h.stamina==34&&h.magazine[0]==5,"Q 与狙击弹匣");
                    Write(h,"equipEnd",0f);Call(h,"CycleScope");Assert(h.Magnification==2.5f && !h.guard,"低倍");Call(h,"CycleScope");Assert(h.Magnification==5f,"高倍");Call(h,"CycleScope");Assert(h.Scope==0,"收镜");h.Fire();h.CycleGun();h.CycleGun();h.CycleGun();
                    Assert(h.magazine[0]==4,"狙击弹匣独立与单发消耗");
                    h.Select(1);Assert(h.stamina==h.balance.体力上限,"红蓝切换回体");
                    h.Select(2);h.stamina=17;h.Select(1);Assert(h.stamina==17,"切刀返回不回体");
                    h.bag=true;step++;wait=now+.8;return;
                }
                if(step==7)
                {
                    Record("BAG "+root.Q("grids").worldBound);
                    ScreenCapture.CaptureScreenshot("Library/HypnosBag.png");step++;wait=now+.45;return;
                }
                if(step==8)
                {
                    h.bag=false;
                    foreach(var color in new[]{1,0})
                    {
                        h.Select(color);if(h.IsMarksman(color))h.CycleGun();
                        foreach(var shot in new[]{Shot.直线,Shot.空中追踪})
                        {
                            var bolt=EnemyBolt.FireFrom(null,shot,1-color,h.transform.position+Vector3.up+5*h.transform.forward,h.transform.position,8,10,120);
                            Assert(bolt.polarity==-1 && !bolt.Intercept(color),"白弹不可击落 "+shot);
                            float hp=h.health;h.guard=true;h.stamina=100;
                            h.Hit(10,bolt.polarity,shot,-h.transform.forward);
                            Assert(h.health==hp && h.absorbed && h.stamina<100,"格挡 "+color+" / "+shot);
                            Object.Destroy(bolt.gameObject);
                        }
                    }
                    float old=h.health;h.guard=true;
                    h.Hit(5,0,Shot.机械鼠,-h.transform.forward);Assert(h.health==old-5,"实体穿盾");
                    h.guard=true;h.stamina=100;
                    h.Hit(5,1,Shot.领域,-h.transform.forward);Assert(h.health==old-10 && h.stamina==0 && h.Broken,"异色领域过载");
                    var temp=new GameObject("stage-test");temp.SetActive(false);
                    var boss=temp.AddComponent<Monster>();boss.data=AssetDatabase.LoadAssetAtPath<MonsterData>(Root+"Data/Boss_PillarOfLament.asset");
                    Write(boss,"<MaxLife>k__BackingField",2400f);boss.health=2400;
                    Call(boss,"ApplyHealthDamage",5000f);Assert(boss.PhaseIndex==1 && Mathf.Approximately(boss.StageHP,960),"阶段伤害截断");
                    Object.Destroy(temp);
                    h.Kill();step++;wait=now+.5;return;
                }
                if(step==9)
                {
                    if(h.Deaths<1 || h.health<=0)return;
                    Assert(GameObject.Find("Sonny/悬浮对白/话音") && ((string)Read(hud,"spokenText")).Contains("还是兰"),"复活提示");
                    h.Kill();step++;wait=now+.5;return;
                }
                if(step==10)
                {
                    if(h.Deaths<2 || h.health<=0)return;
                    Assert(GameObject.Find("Sonny/悬浮对白/话音") && ((string)Read(hud,"spokenText")).Contains("还是兰"),"再次复活提示");
                    h.Select(0);h.SetSlotWeapon(0,Item.红狙);Write(h,"equipEnd",0f);
                    Call(h,"CycleScope");step++;wait=now+.35;return;
                }
                if(step==11)
                {
                    Assert(h.Scope==1&&h.eye.fieldOfView<45,"瞄准视场");
                    ScreenCapture.CaptureScreenshot("Library/HypnosScope.png");step++;wait=now+.4;return;
                }
                if(step==12)
                {
                    h.SetSlotWeapon(0,Item.红枪);
                    Assert(h.Scope==0,"退出瞄准");
                    Write(hud,"guardAmount",1f);
                    h.health=1;step++;wait=now+.25;return;
                }
                if(step==13)
                {
                    Write(hud,"guardAmount",1f);
                    ScreenCapture.CaptureScreenshot("Library/HypnosField.png");step++;wait=now+.4;return;
                }
                if(step==14)
                {
                    EndTest("PASS ALL");
                }
            }
            catch(Exception ex){EndTest("FAIL "+step+" "+ex);}
        }
    }
}
