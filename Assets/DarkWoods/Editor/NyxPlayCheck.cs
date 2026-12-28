#if UNITY_EDITOR_WIN
using System;
using System.Linq;
using System.Collections;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;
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
            deadline=EditorApplication.timeSinceStartup+200;
            Application.logMessageReceived+=(m,st,t)=>{if(t==LogType.Exception||t==LogType.Error||t==LogType.Assert)errors++;};
            script=Tests();EditorApplication.update+=Step;
        };
    }
    static void Step()
    {
        try {
            if(EditorApplication.timeSinceStartup>deadline)throw new Exception("timeout");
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
            // 正式港的黑色双闸和升降梁由场景实例覆盖，检查实际渲染网格。
            bool GateMesh(Transform parent,string mesh) => parent.GetComponentsInChildren<MeshFilter>()
                .Any(m => m.sharedMesh && m.sharedMesh.name == mesh &&
                    m.TryGetComponent<MeshRenderer>(out var renderer) && renderer.enabled);
            Check(GateMesh(gate.左闸,"Gate_Left") && GateMesh(gate.右闸,"Gate_Right") &&
                GateMesh(gate.锁盘,"Gate_Rack"),"black tower door leaves and core rack");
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
        if(!direct){
            for(int i=0;i<40000 && (!H||!H.arena||!H.arena.GetComponent<HypnosPort>());i++)yield return null;
            for(int i=0;i<12;i++)yield return null;
            Check(H && H.arena.GetComponent<HypnosPort>() && Object.FindFirstObjectByType<NyxPortal>().Open,"return and gate open");
            Check((bool)Call(H.arena.GetComponent<HypnosPort>(),"Met","Nyx"),"victory persists");
        }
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
        var zones=Get<Transform[]>(N,"zones");var seals=Get<float[]>(N,"locks");
        var seen=new System.Collections.Generic.HashSet<NyxEncounter.Move>();
        int loops=0;float maxError=0;bool reflected=false,interrupted=false;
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
        float hp=H.health;
        bool tried=false,wrong=false;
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
            if(N.Phase==3 && !echo)interrupted=true;
            if(target>=0 && N.Action is not (NyxEncounter.Move.沉眠 or NyxEncounter.Move.蜕甲 or NyxEncounter.Move.苏醒))
            {
                if(target<2)color=target;
                if(!tried && target==0 && N.Action==NyxEncounter.Move.巡游){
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
        Check(N.Cleared,"full three phases via keyboard and mouse minimum health="+hp);
        Check(wrong,"wrong gun cannot break seal");
        Check(reflected && H.blocks>0,"phase II matched shield");
        Check(interrupted,"phase III eye interruption");
        Check(maxError<.01f,"joint pitch max error "+maxError);
    }
}
}
#endif
