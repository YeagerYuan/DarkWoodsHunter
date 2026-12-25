using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine.UIElements;
using UnityEditor.SceneManagement;
using UnityEngine;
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
                deadline=EditorApplication.timeSinceStartup+160;
                Application.logMessageReceived+=(m,s,t)=>{if(t==LogType.Exception||t==LogType.Error)errors++;};
                script=Steps();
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
        static IEnumerator Steps()
        {
            for(int i=0;i<35;i++)yield return null;
            var dev=H.GetComponent<DevDebugController>();
            var port=H.arena.GetComponent<HypnosPort>();
            var district=H.arena.GetComponent<PortDistrict>();
            var item=AssetDatabase.LoadAssetAtPath<GameObject>("Assets/DarkWoods/Game/Prefabs/关卡物资/无限弹药装置.prefab");
            Require(item && item.GetComponent<ArenaObject>().LooseKind==Item.无限弹药装置 && item.transform.childCount==11,"device prefab");
            Require(port.ReadyForTest,"three stations");
            var cfg=new BossTestLoadout{health=42,phase=2,unlimited=true,kits=1,red=45,blue=66};
            cfg.guns[2]=Item.红狙;cfg.guns[4]=Item.红色步枪;
            foreach(int id in new[]{0,2,1})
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
                    Move(district.路口.Corner(0));
                    for(int i=0;i<8;i++)yield return null;
                    Require(district.路口.Active && district.路口.PhaseIndex==1,"traffic stage 2");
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
                var battle=(VisualElement)typeof(HunterHUD).GetField("battle",Private).GetValue(hud);
                double refreshDeadline=EditorApplication.timeSinceStartup+2;
                while(!battle.Q<Label>("bossTitle").text.Contains("利维坦") && EditorApplication.timeSinceStartup<refreshDeadline)yield return null;
                Require(battle.Q("bossLife")!=null && battle.Q<Label>("bossTitle").text.Contains("利维坦"),"boss health and title");
                Require(battle.Q("healTrack")==null && battle.Q("healBar")==null && battle.Q("bossCue")==null &&
                    battle.Q("hints")==null && battle.Q("bindings")==null && battle.Q("shortcuts")==null,"no center bar, boss tips or shortcuts");
                H.StartCoroutine(FatalHit());
                for(int i=0;i<5 && H.health>0;i++)yield return null;
                Require(H.health<=0,"fatal hit");
                double until=EditorApplication.timeSinceStartup+8;
                while(H.health<=0 && EditorApplication.timeSinceStartup<until)yield return null;
                yield return null;
                Debug.Log($"PORT respawn t={Time.unscaledTime} deaths={H.Deaths} health={H.health} pos={H.transform.position} target={terminal.复活位置.position} whale={whale} wall={GameObject.Find("首领战 · 封锁来路")} scale={Time.timeScale}");
                Require(H.health>0 && !whale && !GameObject.Find("首领战 · 封锁来路") && Vector3.Distance(H.transform.position,terminal.复活位置.position)<1,"death and return");
                Require(pack.Count(Item.红弹)==45 && pack.Count(Item.急救包)==1 && pack.Count(Item.跳跃型装置)==1 && H.magazine[0]==3,"consumables and permanent gear");
                Move(new Vector3(111,.12f,1));
                for(int i=0;i<10;i++)yield return null;
                whale=Object.FindFirstObjectByType<Leviathan>();
                Require(whale && whale.Alive,"retry");
                for(int i=0;i<160 && whale.State==Leviathan.Stage.潜航;i++)yield return null;
                var rings=(System.Collections.Generic.List<GameObject>)typeof(Leviathan).GetField("marks",Private).GetValue(whale);
                Require(rings.Count>0 && rings.All(r=>r.transform.position.x>95),"world space circles");
                for(int i=0;i<1300 && whale.State!=Leviathan.Stage.预警;i++)
                {
                    H.health=100;
                    yield return null;
                }
                Require(whale.State==Leviathan.Stage.预警,"port warning");
                float lane=(float)typeof(Leviathan).GetField("lane",Private).GetValue(whale);
                Move(new Vector3(123,.15f,lane));
                yield return null;
                var eye=(GameObject)typeof(Leviathan).GetField("eye",Private).GetValue(whale);
                H.slot=1;H.guard=true;
                H.eye.transform.LookAt(eye.transform);
                typeof(Leviathan).GetMethod("TickLaser",Private).Invoke(whale,new object[]{whale.Shield+.1f});
                Require(whale.State==Leviathan.Stage.僵直,"port reflection");
                H.slot=0;H.guard=false;
                typeof(Hunter).GetMethod("CastWeaponRay",Private).Invoke(H,new object[]{false,H.Weapon,2000f});
                Require(!whale.Alive,"port core defeated");
                for(int i=0;i<300 && whale;i++)yield return null;
                yield return null;
                Require(!GameObject.Find("首领战 · 封锁来路") && !whale,"bridge reopens");
            }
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
