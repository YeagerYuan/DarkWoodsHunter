#if UNITY_EDITOR_WIN
using System;
using System.Linq;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
using UnityEngine.SceneManagement;
using DarkWoods.Opening;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using Object=UnityEngine.Object;
namespace DarkWoods.EditorTools
{
// Batch PlayMode regression. Forward a virtual keyboard and mouse through the Input System.
// Relocate the player only for setup and paired dodge controls. Drive the final clear from respawn.
public static class NyxPlayCheck
{
    const string Key="DarkWoods.NyxPlayCheck";
    const BindingFlags B=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
    static Hunter H=>Hunter.Current;
    static NyxEncounter N=>H.arena.Nyx;
    static IEnumerator script;
    static double deadline;
    static int frame, errors, checks;
    static bool fire,guard;
    static UnityEngine.InputSystem.Key key;
    static Keyboard keyboard;static Mouse mouse;
    static void Check(bool ok,string label)
    {
        if(!ok) throw new Exception(label);
        Debug.Log("NX PASS "+(++checks)+" "+label);
    }
    public static void Fight(){SessionState.SetBool(Key+"fight",true);Run();}
    public static void Run()
    {
        if(!Application.isBatchMode) throw new Exception("batch only");
        SessionState.SetBool(Key,true);
        EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetBool(Key+"fight",false)?NyxEncounter.ScenePath:"Assets/DarkWoods/Game/Scenes/修普诺斯港.unity");
        double start=EditorApplication.timeSinceStartup+3;
        void Enter()
        {
            if(EditorApplication.timeSinceStartup<start||EditorApplication.isUpdating||EditorApplication.isCompiling)return;
            EditorApplication.update-=Enter;EditorApplication.EnterPlaymode();
        }
        EditorApplication.update+=Enter;
    }
    [InitializeOnLoadMethod]
    static void Init()
    {
        EditorApplication.playModeStateChanged+=s=>{
            if(s!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key,false))return;
            SessionState.EraseBool(Key);Time.captureDeltaTime=1f/40;
            deadline=EditorApplication.timeSinceStartup+600;
            Application.logMessageReceived+=(m,st,t)=>{if(t==LogType.Exception||t==LogType.Error||t==LogType.Assert)errors++;};
            script=Tests();EditorApplication.update+=Step;
        };
    }
    static void Step()
    {
        try {
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("timeout in "+SceneManager.GetActiveScene().name+" frame "+Time.frameCount);
            if(frame==Time.frameCount)return;
            frame=Time.frameCount;
            if(script.MoveNext())return;
            Debug.Log("NX DONE checks="+checks+" errors="+errors);End(errors==0?0:2);
        }
        catch(Exception e){Debug.LogError("NX FAIL "+e);End(1);}
    }
    static void End(int status){EditorApplication.update-=Step;InputSystem.onAfterUpdate-=KeyUpdate;EditorApplication.Exit(status);}
    static void KeyUpdate()
    {
        if(InputState.currentUpdateType!=InputUpdateType.Dynamic)return;
        keyboard.MakeCurrent();mouse.MakeCurrent();
        InputState.Change(keyboard,key!=0?new KeyboardState(key):new KeyboardState(),InputUpdateType.Dynamic);
        InputState.Change(mouse,new MouseState().WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left,fire).WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right,guard),InputUpdateType.Dynamic);
    }
    static void Device()
    {
        var controls=(InputActionAsset)typeof(Hunter).GetField("controls",B).GetValue(H);
        if(!keyboard.added)InputSystem.AddDevice(keyboard);
        controls.devices=new InputDevice[]{keyboard,mouse};
        // 后台测试使用虚拟输入设备。只给当前角色模拟获得输入焦点，不操作系统鼠标。
        if (Application.isBatchMode) H.SendMessage("OnApplicationFocus", true);
    }
    static object Call(object obj,string name,params object[] args)=>obj.GetType().GetMethod(name,B).Invoke(obj,args);
    static T Get<T>(object obj,string name)=>(T)obj.GetType().GetField(name,B).GetValue(obj);
    static void Move(Vector3 pos,float yaw)=>Call(H,"DevPosition",pos,yaw,true);
    static void Aim(Vector3 dest)
    {
        Vector3 a=Quaternion.LookRotation(dest-H.eye.transform.position).eulerAngles;
        H.transform.rotation=Quaternion.Euler(0,a.y,0);
        typeof(Hunter).GetField("pitch",B).SetValue(H,Mathf.DeltaAngle(0,a.x));
        H.eye.transform.LookAt(dest);Physics.SyncTransforms();
    }
    // 步枪连续射击会向上偏移。模拟玩家打短点射，保留真实弹道与回正时间。
    static bool BurstReady()=>!H.IsCarbine(H.slot) || Get<int>(H,"patternIndex")<4 ||
        Time.time-Get<float>(H,"lastRound")>.32f;
    static string Tag()
    {
        var tag=Get<VisualElement>(H.GetComponent<HunterHUD>(),"lootTag");
        if(tag==null)return "null";
        return tag.style.display.value+" "+((Label)tag[0]).text+" "+((Label)tag[1]).text;
    }
    static IEnumerator Tests()
    {
        for(int i=0;i<35;i++)yield return null;
        if(EditorUtility.IsPersistent(InputSystem.settings))InputSystem.settings=Object.Instantiate(InputSystem.settings);
        InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        keyboard=InputSystem.AddDevice<Keyboard>();mouse=InputSystem.AddDevice<Mouse>();Device();InputSystem.onAfterUpdate+=KeyUpdate;
        bool direct=SessionState.GetBool(Key+"fight",false);
        if(!direct){
            var port=H.arena.GetComponent<HypnosPort>();
            var gate=Object.FindFirstObjectByType<NyxPortal>();
            Check(port&&gate,"port with P4 gateway");
            Move(port.塔门.position+Vector3.back*1.9f,0);yield return null;
            Check(!(bool)Call(gate,"InReach",H),"R2 + B3 mandatory");
            Call(port,"Finish","R2");Call(port,"Finish","B3");
            for(int i=0;i<7;i++)yield return null;
            Debug.Log("NX tag "+Tag()+" pos"+H.transform.position+" gate"+gate.transform.position);
            Check(Tag().Contains("缺少通过的信物")&&Get<bool>(H.GetComponent<HunterHUD>(),"greenPrompt"),"missing HUD green");
            var keys=new[]{Item.巴贝奇的工业核心,Item.利维坦的守卫核心,Item.赫尔墨斯的通讯核心};
            foreach(var k in keys.Take(2))H.pack.Add(k,1);
            key=UnityEngine.InputSystem.Key.F;yield return null;key=0;yield return null;
            Check(!gate.Playing && H.pack.CountStorage(keys[0])==1,"two keys rejected without consumption");
            H.pack.Add(keys[2],1,true);
            key=UnityEngine.InputSystem.Key.F;yield return null;key=0;yield return null;
            Check(gate.Playing && keys.All(k=>!H.pack.items.Any(stack=>stack.kind==k)),"F removes three keys exactly once");
            // 正式港区的门板是场景实例挂在左右闸下的独立网格，原预制体外壳已停用。
            foreach (var leaf in new[] { gate.左闸, gate.右闸 })
                Check(leaf.GetComponentsInChildren<MeshRenderer>().Any(face =>
                    face.enabled && face.sharedMaterial && face.bounds.size.y > 2f &&
                    face.TryGetComponent<MeshFilter>(out var mesh) && mesh.sharedMesh),
                    "port door panels " + leaf.name);
            var seats=gate.信物.Select(t=>t.localPosition).ToArray();
            for(int i=0;i<320 && gate && gate.Playing && gate.右闸.localPosition.x<4.7f;i++)yield return null;
            Check(gate && gate.信物.Length==3 && gate.信物.Select((t,i)=>t.gameObject.activeSelf &&
                t.localPosition==seats[i] && !t.GetComponentInChildren<Collider>()).All(v=>v) &&
                gate.左闸.localPosition.x<-4.7f && gate.右闸.localPosition.x>4.7f,
                "all sockets occupied, aperture open, no second pickups");
            for(int i=0;i<750 && (!H||!H.arena||!N);i++)yield return null;
            Check(H && H.arena && N,"enter tower");
            for(int i=0;i<6;i++)yield return null;Device();
            for(int i=0;i<12;i++)yield return null;
            Check((bool)typeof(HypnosTransit).GetMethod("TryLeave",BindingFlags.NonPublic|BindingFlags.Static).Invoke(null,null),"leave before win");
            for(int i=0;i<10000 && (!H||!H.arena||!H.arena.GetComponent<HypnosPort>());i++)yield return null;
            for(int i=0;i<12;i++)yield return null;
            port=H.arena.GetComponent<HypnosPort>();gate=Object.FindFirstObjectByType<NyxPortal>();
            Check(port && gate.Open && !(bool)Call(port,"Met","Nyx") && (bool)Call(gate,"InReach",H),"retreat to P4, no false win");
            Device();key=UnityEngine.InputSystem.Key.F;yield return null;key=0;yield return null;
            for(int i=0;i<10000 && (!H||!H.arena||!N);i++)yield return null;
            for(int i=0;i<12;i++)yield return null;
            Check(H && N && keys.All(k=>!H.pack.items.Any(stack=>stack.kind==k)),"reenter with no extra keys");
            Device();
        }
        for(int i=0;i<40;i++)yield return null;
        Check(N && N.脊节.Length==24,"24 links");
        var pos=H.transform.position;
        Debug.Log("NX player "+pos+" hp "+H.health+" gun "+H.slot+" nyx "+N.头.position);
        foreach(var s in FightTest())yield return s;
        foreach(var s in Defeat(false))yield return s;
        foreach(var s in Finale(direct))yield return s;
    }
    static IEnumerable Finale(bool direct)
    {
        var body=N;
        var hero=H;
        var bones=body.脊节.Concat(new[]{body.头,body.下颚}).ToArray();
        var rest=bones.Select(t=>new Pose(t.position,t.rotation)).ToArray();
        NyxFinale ending=null;
        double waitUntil=EditorApplication.timeSinceStartup+100;
        while(EditorApplication.timeSinceStartup<waitUntil){
            if(!ending)ending=Object.FindFirstObjectByType<NyxFinale>();
            if(ending && ending.Choosing)break;
            yield return null;
        }
        Check(ending && ending.Choosing && H.Frozen,"tower choice holds player after Nyx falls "+
            (ending?$"beat={Get<object>(ending,"beat")} t={Get<float>(ending,"time")} frozen={H.Frozen}":"missing director"));
        // Wait past the previous automatic return timer, including when the dialogue pauses combat.
        float until=Time.unscaledTime+3;
        while(Time.unscaledTime<until)yield return null;
        Check(SceneManager.GetActiveScene().path==NyxEncounter.ScenePath && body && body.Cleared &&
            ending && ending.Choosing && bones.Select((t,i)=>t && t.position==rest[i].position &&
                Quaternion.Angle(t.rotation,rest[i].rotation)<.1f).All(v=>v),"body stays still and no automatic return");
        var labels=Get<UnityEngine.UI.Text[]>(ending,"names");
        var dialogue=Get<SonnyDialogue>(ending,"dialogue");
        Check(labels.Length==2 && labels.All(l=>l.isActiveAndEnabled && !string.IsNullOrWhiteSpace(l.text)) &&
            labels[0].text==dialogue.毁灭选项 && labels[1].text==dialogue.拒绝选项,"both choices use the editable script");
        key=direct?UnityEngine.InputSystem.Key.Digit2:UnityEngine.InputSystem.Key.Digit1;
        yield return null;key=0;yield return null;
        Check(!ending || !ending.Choosing,direct?"digit 2 refuses destruction":"digit 1 confirms destruction");
        if(direct){
            foreach(var s in RetrySonny(body))yield return s;
            foreach(var s in Defeat(true))yield return s;
        }
        waitUntil=EditorApplication.timeSinceStartup+150;
        bool outside=false,inside=false,after=false;
        while(SceneManager.GetActiveScene().path!=OpeningMenu.Path && EditorApplication.timeSinceStartup<waitUntil)
        {
            var active=SceneManager.GetActiveScene();
            if(!direct && active.name=="修普诺斯港" && (!outside || (inside && !after)))
            {
                CheckBackdrop(active,hero);
                outside=true;after=inside;
            }
            if(!inside && ending && active.path==NyxEncounter.ScenePath && Get<object>(ending,"vault")!=null &&
                (direct || Get<float>(ending,"time")>=4.5f))
            {
                CheckVault(active,direct);
                inside=true;
            }
            yield return null;
        }
        Check(inside && (direct || (outside && after)),"ending passes through the expected camera locations");
        var menu=Object.FindFirstObjectByType<OpeningMenu>();
        Check(menu && SceneManager.GetActiveScene().path==OpeningMenu.Path,
            direct?"refusal reaches opening":"destruction reaches opening");
        for(int i=0;i<15;i++)yield return null;
        waitUntil=EditorApplication.timeSinceStartup+45;
        while(menu && menu.EndingPlaying && EditorApplication.timeSinceStartup<waitUntil)yield return null;
        Check(menu && menu.isActiveAndEnabled && !menu.EndingPlaying && menu.Current==OpeningMenu.Page.首页 &&
            menu.pages[0].rect.gameObject.activeInHierarchy && Time.timeScale>0 && !body,
            "opening home page active after cutscene");
    }
    static void CheckBackdrop(Scene port,Hunter hero)
    {
        var players=Object.FindObjectsByType<Hunter>(FindObjectsInactive.Include,FindObjectsSortMode.None);
        Check(players.Length==1 && players[0]==hero && H==hero && hero.gameObject.scene.path==NyxEncounter.ScenePath,
            "additive city keeps the sole tower player");
        bool Running<T>() where T:Behaviour=>Object.FindObjectsByType<T>(FindObjectsSortMode.None)
            .Any(b=>b.gameObject.scene==port && b.isActiveAndEnabled);
        Check(!Running<Arena>() && !Running<HypnosPort>() && !Running<Monster>() && !Running<MonsterGate>() &&
            !Running<TrafficNexus>() && !Running<EnemyBolt>(),"city backdrop has no second battle");
    }
    static void CheckVault(Scene tower,bool intact)
    {
        var wall=tower.GetRootGameObjects().Select(root=>root.transform.Find("环形封存架")).FirstOrDefault(t=>t);
        Check(wall && wall.childCount==18,"all eighteen vault racks are present");
        Mesh shared=null;
        int cells=0,activeShards=0;
        foreach(Transform rack in wall)
        {
            var fluid=rack.Find("培养液");
            var mesh=fluid.GetComponent<MeshFilter>().sharedMesh;
            var debris=rack.Find("封存舱碎片");
            if(mesh.vertexCount<30*48 || fluid.GetComponent<Renderer>().enabled!=intact ||
                rack.Find("神经组织").GetComponent<Renderer>().enabled!=intact ||
                rack.Find("导光标与舱灯").GetComponent<Renderer>().enabled!=intact ||
                !rack.Find("维生舱外壳").GetComponent<Renderer>().enabled ||
                !rack.Find("承重肋拱").GetComponent<Renderer>().enabled || (intact && debris) || (!intact && !debris))
                throw new Exception("incorrect chamber state on "+rack.name);
            cells+=30;
            if(!debris)continue;
            var pieces=debris.GetComponent<MeshFilter>().sharedMesh;
            if(!shared)shared=pieces;
            if(!pieces || shared!=pieces || pieces.vertexCount<30*48)
                throw new Exception("invalid shared fracture mesh on "+rack.name);
            if(debris.GetComponent<Renderer>().enabled)activeShards++;
        }
        Check(cells==540 && (intact || activeShards>0),
            intact?"540 chambers and brains intact":"540 chambers and brains shattered, metal frames remain");
    }
    static int[] Supplies()=>new[]{Item.红弹,Item.蓝弹,Item.急救包}
        .Select(k=>H.pack.Count(k)+H.pack.CountStorage(k)).Concat(H.magazine.Take(2)).ToArray();
    static IEnumerable RetrySonny(NyxEncounter body)
    {
        double waitUntil=EditorApplication.timeSinceStartup+90;
        while(body && (body.Phase!=4 || H.Frozen) && EditorApplication.timeSinceStartup<waitUntil)yield return null;
        Check(body && body==N && N.Phase==4 && !N.Cleared && !H.Frozen,"Sonny takes over the same body");
        var supplies=Supplies();
        for(int i=0;i<240 && N.Action==NyxEncounter.Move.苏醒;i++)yield return null;
        var labels=Get<System.Collections.Generic.Dictionary<string,Label>>(H.GetComponent<HunterHUD>(),"labels");
        Check(N.Action==NyxEncounter.Move.巡游 && N.Title=="Sonny" && N.Epithet=="为了你的全部幸福" && labels["bossSub"].text==N.Epithet &&
            labels["bossTitle"].text==N.Title,"phase IV HUD");
        float start=Time.time,begin=Get<float>(N,"elapsed");
        for(int i=0;i<12;i++)yield return null;
        float pace=(Get<float>(N,"elapsed")-begin)/(Time.time-start);
        Check(pace>1 && Mathf.Abs(pace-N.第四阶段节奏倍率)<.02f,"phase IV speed multiplier "+pace);
        int color=H.magazine[0]>0?0:1;
        var target=Get<Transform[]>(N,"zones")[color];
        var seals=Get<float[]>(N,"locks");
        for(int i=0;i<250 && seals[color]==N.单环耐久;i++){
            key=H.slot==color?0:color==1?UnityEngine.InputSystem.Key.Digit2:UnityEngine.InputSystem.Key.Digit1;
            if(H.slot==color && H.magazine[color]==0)key=UnityEngine.InputSystem.Key.R;
            Aim(target.position);
            fire=H.slot==color && i%3!=0 && BurstReady();yield return null;
        }
        key=0;fire=false;yield return null;
        Check(seals[color]<N.单环耐久 && H.magazine[color]!=supplies[3+color],"phase IV gun and seal depleted");
        Check(H.pack.Spend(Item.红弹,1)==1 && H.pack.Spend(Item.蓝弹,1)==1 && H.pack.Spend(Item.急救包,1)==1,
            "consume reserves and medkit before retry");
        int deaths=H.Deaths;
        H.Kill();yield return null;
        waitUntil=EditorApplication.timeSinceStartup+35;
        while(H.Frozen && EditorApplication.timeSinceStartup<waitUntil)yield return null;
        for(int i=0;i<8;i++)yield return null;
        Check(H.Deaths==deaths+1 && !H.Frozen && body==N && N.Phase==4 && N.Action==NyxEncounter.Move.苏醒 &&
            N.Life==N.每阶段核心生命 && N.Shield==1 && !Object.FindObjectsByType<NyxFinale>(FindObjectsSortMode.None).Any(f=>f.Choosing),
            "retry phase IV with full seals, echo and core, no repeated choice");
        Check(supplies.SequenceEqual(Supplies()),"restore phase IV red/blue reserves, medkits and both magazines "+
            string.Join(",",supplies)+" => "+string.Join(",",Supplies()));
    }
    static void Put(object obj,string field,object value)=>obj.GetType().GetField(field,B).SetValue(obj,value);
    static IEnumerable Probes()
    {
        var spawn=new Vector3(0,.05f,-18);
        Call(N,"ClearShots");
        foreach(var attack in new[]{NyxEncounter.Move.扑咬,NyxEncounter.Move.潮汐,NyxEncounter.Move.抽尾})
        foreach(bool move in new[]{false,true}){
            Move(spawn,0);H.health=H.balance.生命上限;H.stamina=H.balance.体力上限;
            Call(N,"Enter",NyxEncounter.Move.巡游,3f);
            for(int i=0;i<44;i++)yield return null;
            Put(N,"frame",Quaternion.identity);
            Call(N,"BeginAttack",attack);
            Put(N,"signal",1);
            float jump=0,hitAt=0;
            for(int i=0;N.Action==attack && i<320;i++)
            {
                key=0;
                if(move){
                    if((attack==NyxEncounter.Move.扑咬 || (attack==NyxEncounter.Move.潮汐 && Get<int>(N,"volley")==1))&&H.transform.position.x<5.2f)key=UnityEngine.InputSystem.Key.D;
                    if(attack==NyxEncounter.Move.抽尾 && Get<bool>(N,"resolved")&&jump==0){
                        var v=H.transform.position-Get<Vector3>(N,"source");v.y=0;
                        float rem=v.magnitude-1.8f-(Get<float>(N,"elapsed")-Get<float>(N,"impact"))*12;
                        if(rem<4.7f){key=UnityEngine.InputSystem.Key.Space;jump=rem;}
                    }
                }
                if(hitAt==0&&H.health<H.balance.生命上限)hitAt=Get<float>(N,"elapsed");
                yield return null;
            }
            key=0;
            Check((H.health==H.balance.生命上限)==move,"control "+attack+" move="+move+" pos="+H.transform.position+" hp="+H.health+" hit time="+hitAt+" jump="+jump);
        }
        H.guard=true;H.stamina=H.balance.体力上限;
        int blocks=H.blocks;
        Check(!(bool)Call(H,"ReflectNyx",1-H.slot,Vector3.back,.6f) && H.blocks==blocks,"wrong shield");
        H.stamina=H.balance.体力上限*.59f;
        Check(!(bool)Call(H,"ReflectNyx",H.slot,Vector3.back,.6f) && H.blocks==blocks,"low stamina");
        H.guard=false;H.stamina=H.balance.体力上限;
        Move(spawn,0);
        Call(N,"PhaseStart",2);
        Call(N,"BeginAttack",NyxEncounter.Move.回声);
        int c=Get<int>(N,"signal");
        var eye=Get<Transform[]>(N,"zones")[3+c];
        for(int i=0;i<102 && Get<bool>(N,"echo");i++){
            key=H.slot==c?0:c==1?UnityEngine.InputSystem.Key.Digit2:UnityEngine.InputSystem.Key.Digit1;
            Aim(eye.position);
            fire=H.slot==c && i%3!=0 && BurstReady();yield return null;
        }
        fire=false;key=0;
        Check(!Get<bool>(N,"echo")&&N.Hint.Contains("回声已碎")&&!Get<LineRenderer[]>(N,"marks").Any(l=>l.enabled),"breaking active eye clears warning before seals");
    }
    static IEnumerable FightTest()
    {
        var seen=new System.Collections.Generic.HashSet<NyxEncounter.Move>();
        for(int i=0;i<1150;i++)
        {
            seen.Add(N.Action);
            if(N.Action==NyxEncounter.Move.抽尾 && N.Progress>.7f)break;
            H.health=H.balance.生命上限;
            yield return null;
        }
        Check(seen.Contains(NyxEncounter.Move.霰射)&&seen.Contains(NyxEncounter.Move.扑咬)&&seen.Contains(NyxEncounter.Move.抽尾),"three opening attacks");
        foreach(var s in Probes())yield return s;
        H.Kill();yield return null;
        for(int i=0;i<35000 && H.Frozen;i++)yield return null;
        for(int i=0;i<8;i++)yield return null;
        Check(H.health>0 && N.Phase==1 && N.Action==NyxEncounter.Move.苏醒 && Object.FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None).Length==0,"death resets all attacks");
    }
    static IEnumerable Defeat(bool sonny)
    {
        var zones=Get<Transform[]>(N,"zones");var seals=Get<float[]>(N,"locks");
        int loops=0,deaths=H.Deaths;
        float hp=H.health,maxError=0;
        bool tried=false,wrong=false,reflected=false,interrupted=false;
        NyxEncounter.Move old=N.Action;
        while(!N.Cleared && loops++<5200)
        {
            for(int j=1;j<N.脊节.Length;j++)maxError=Mathf.Max(maxError,Mathf.Abs(Vector3.Distance(N.脊节[j].position,N.脊节[j-1].position)-2.25f));
            if(old!=N.Action){
                Debug.Log("NX "+loops+" state "+N.Phase+" "+N.Action+" seals "+seals[0]+"/"+seals[1]+" health "+N.Life+" player "+H.health+" "+H.slot+" "+H.magazine[0]+"/"+H.magazine[1]);
                old=N.Action;
            }
            int color=Get<int>(N,"signal");bool echo=Get<bool>(N,"echo");
            fire=guard=false;key=0;
            int target=seals[0]>0?0:seals[1]>0?1:-1;
            if(N.Action==NyxEncounter.Move.露核)target=2;
            if(N.Action==NyxEncounter.Move.回声 && echo){
                if(N.Phase==2){target=-1;guard=true;}else target=3+color;
            }
            if(N.Phase==2 && !echo)reflected=true;
            if(N.Phase==(sonny?4:3) && !echo)interrupted=true;
            if(target>=0 && N.Action is not (NyxEncounter.Move.沉眠 or NyxEncounter.Move.蜕甲 or NyxEncounter.Move.苏醒))
            {
                if(target<2)color=target;
                if(!sonny && !tried && target==0 && N.Action==NyxEncounter.Move.巡游){
                    color=1;
                    if(H.spent[1]>0){tried=true;wrong=seals[0]==N.单环耐久;}
                }
                Aim(zones[target].position);
                fire=H.slot==color && (loops%3!=0) && BurstReady();
            }
            else Aim(N.Throat);
            if(H.slot!=color && (guard||target>=0))key=color==0?UnityEngine.InputSystem.Key.Digit1:UnityEngine.InputSystem.Key.Digit2;
            if(H.slot<2&&H.magazine[H.slot]==0 && !guard)key=UnityEngine.InputSystem.Key.R;
            if(H.health<hp)hp=H.health;
            yield return null;
        }
        key=0;fire=guard=false;
        Check(N.Cleared && N.Phase==(sonny?4:3) && H.Deaths==deaths,
            (sonny?"phase IV":"full three phases")+" via keyboard and mouse minimum health="+hp);
        if(!sonny){
            Check(wrong,"wrong gun cannot break seal");
            Check(reflected && H.blocks>0,"phase II matched shield");
        }
        Check(interrupted,sonny?"phase IV eye interruption":"phase III eye interruption");
        Check(maxError<.01f,"joint pitch max error "+maxError);
    }
}
}
#endif
