using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
using Stage=DarkWoods.Leviathan.Stage;

namespace DarkWoods.EditorTools
{
    // 在独立批处理会话内验证。编辑中的地图和数值资产不参与写入。
    public static class LeviathanCheck
    {
        const string Key="LeviathanTest", Scene="Assets/DarkWoods/Game/Scenes/利维坦.unity";
        static int frames,errors;
        static Leviathan w;
        static Hunter h;
        static bool reflectedPhoto,restarting,blocked,missed;
        static float killed;
        static int deaths;
        static bool attacked,fired,immune,hatched,broken,defeated;
        static Monster unit;
        static float life;
        static Stage previous;
        static int cycles;
        static Monster[] paint;
        static int photo;
        static double deadline;
        static void Check(bool ok,string label)
        {
            if(!ok)throw new Exception(label);
            Debug.Log("LEVI PASS "+label);
        }
        public static void Run()
        {
            if(!Application.isBatchMode)return;
            foreach(var name in new[]{"horizons","catalyst","simulacra","goliath","terminus","uprising","into-the-unknown","eyes-in-the-void","monomyth-the-fury"})
            {
                var clip=AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/DarkWoods/Game/Resources/Score/"+name+".mp3");
                Check(clip && clip.length>30 && clip.loadType==AudioClipLoadType.Streaming,$"{name} {clip?.length}s streaming");
            }
            EditorSceneManager.OpenScene(Scene);
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(Scene);
            SessionState.SetBool(Key,true);
            EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.playModeStateChanged+=mode=>{
                if(!SessionState.GetBool(Key,false) || mode!=PlayModeStateChange.EnteredPlayMode)return;
                SessionState.EraseBool(Key);
                Time.captureDeltaTime=.05f;
                deadline=EditorApplication.timeSinceStartup+110;
                Application.logMessageReceived+=(msg,stack,t)=>{if(t==LogType.Error || t==LogType.Exception)errors++;};
                EditorApplication.update+=Step;
            };
        }
        static T Read<T>(string key)=>(T)typeof(Leviathan).GetField(key,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(w);
        static bool Strike(Collider c,int gun,float damage)=>(bool)typeof(Leviathan).GetMethod("Strike",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,new object[]{c,gun,damage});
        static void Capture(string name)=>CaptureFrame(h.eye,"Levi"+name);
        internal static void CaptureFrame(Camera cam,string name,int width=960,int height=540)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var target=RenderTexture.GetTemporary(width,height,24);
            var old=cam.targetTexture;
            var active=RenderTexture.active;
            var texture=new Texture2D(width,height,TextureFormat.RGB24,false);
            try
            {
                cam.targetTexture=target;
                cam.Render();
                RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,width,height),0,0);
                texture.Apply();
                string path=Path.Combine("Logs",name+".png");
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path,texture.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture=old;
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(texture);
            }
        }
        static void Step()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("timeout "+w?.State);
                if(frames==Time.frameCount || Time.frameCount<6)return;
                frames=Time.frameCount;
                if(restarting)
                {
                    if(h.health<=0 || h.Frozen)return;
                    Check(h.Deaths==deaths+1,$"single respawn {deaths} -> {h.Deaths}");
                    Check(Time.unscaledTime-killed<2,$"short death with no printer elapsed={Time.unscaledTime-killed:F2}");
                    Check(w.Alive && w.PhaseIndex==0 && w.CurrentPhase.核心生命==w.Life,"standalone death resets to phase one");
                    Check(errors==0,"no runtime errors");
                    EditorApplication.Exit(0);
                    return;
                }
                if(!h)
                {
                    h=Hunter.Current;
                    w=Object.FindFirstObjectByType<Leviathan>();
                    Check(h && w && w.Alive && h.health>0 && h.Armed,"player and live encounter");
                    Check(GameObject.Find("利维坦 · 海上风暴") && !h.cinematic && !Object.FindFirstObjectByType<LeviathanDeck>() &&
                        GameObject.Find("港区运输船") && GameObject.Find("船体与管堆"),"standalone storm with local deck and fitted hull");
                    var area=(Rect)typeof(Leviathan).GetMethod("WaterBounds",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,null);
                    Check(Mathf.Abs(area.yMin+26.6f)<.05f && Mathf.Abs(area.yMax-34.1f)<.05f,"open weather deck "+area);
                    Check(Physics.Raycast(h.transform.position+Vector3.up,Vector3.down,out var floor,2) && floor.collider.name=="主甲板","deck");
                    Check(h.arena.GetComponents<AudioSource>().Any(a=>a.clip && a.clip.name=="monomyth-the-fury"),"boss score");
                    Check(w.配置.Count>=2 && w.配置==h.arena.library.港区利维坦,"shared settings");
                    w.配置=Object.Instantiate(w.配置);
                    // 本项单测保留两轮横线反射、结算及复活。完整三阶段另由 LeviathanSweepCheck 覆盖。
                    w.配置.阶段=new[]{w.CurrentPhase};
                    w.CurrentPhase.预警线最大纵向偏移=0;
                    w.CurrentPhase.入场等待=.1f;
                    w.CurrentPhase.水柱波数=1;
                    w.CurrentPhase.激光预警=1;
                    w.CurrentPhase.水柱伤害=1;
                    w.CurrentPhase.拦截时间=1;
                    w.CurrentPhase.轮间休息=.2f;
                    unit=h.arena.Spawn(h.arena.library.Get("重装巡逻机器人"),h.transform.position+Vector3.forward*9);
                    unit.startingColor=0;
                    unit.forcedShot=Shot.直线;
                    h.enabled=false;
                    life=h.health;
                    return;
                }
                if(unit)
                {
                    if(!attacked && unit.Signal=="直线弹预警")
                    {
                        var col=unit.GetComponent<Collider>();
                        float old=unit.health;
                        unit.Hit(col,1,50,1);
                        Check(!unit.Changing && unit.polarity==0 && unit.health==old,"wrong color ignored during windup");
                        unit.Hit(col,0,12,1);
                        Check(unit.health==old-12,"same color damage");
                        attacked=true;
                        Check(unit.data.巡逻涂装==PatrolSkin.玄铁黄铜 &&
                            unit.GetComponentsInChildren<MeshRenderer>(true).Any(r=>r.name=="Armature" && r.HasPropertyBlock()),"heavy paint applied");
                    }
                    if(attacked && !fired && Object.FindFirstObjectByType<EnemyBolt>())
                    {fired=true;Check(unit.polarity==0,"shot completed");}
                    if(unit.Changing && !immune)
                    {
                        var props=new MaterialPropertyBlock();
                        unit.GetComponentInChildren<PatrolOptics>().镜组.GetPropertyBlock(props);
                        Check(props.GetColor("_BaseColor")==Color.white,"white optics");
                        immune=true;
                    }
                    if(immune && !unit.Changing){Check(unit.polarity==1,"timed swap");Object.Destroy(unit.gameObject);}
                }
                if(previous!=w.State)
                {
                    Debug.Log("LEVI STAGE "+w.State+" shield="+w.Shield);
                    previous=w.State;
                    if(w.State==Stage.喷发)life=h.health;
                    if(w.State==Stage.水圈 && cycles==0)Capture("Deck");
                    if(w.State==Stage.预警 && cycles==0)Capture("Warning");
                    if(w.State==Stage.间隔)Check(h.health<life,"jet hit");
                    if(w.State==Stage.拦截)
                    {
                        var targets=Read<Dictionary<Collider,float>>("buoys");
                        var points=targets.Keys.Select(c=>c.transform.localPosition).ToArray();
                        Check(points.Max(p=>p.y)-points.Min(p=>p.y)>.25f && points.Max(p=>p.y)<=w.CurrentPhase.浮标高度+.001f,"varied buoy heights");
                        Check(points.All(p=>p.x>0 || Mathf.Abs(p.z)>4+w.CurrentPhase.浮标半径),"clear approach");
                        var b=targets.First(p=>p.Value>0).Key;
                        Check(targets.Count==w.CurrentPhase.浮标总数 && !Strike(b,0,100) && Strike(b,1,100),"blue buoy");
                        var white=targets.First(p=>p.Value==0).Key;
                        Check(!Strike(white,1,100) && !white.enabled && !targets.ContainsKey(white),"mistake opens white pod");
                    }
                    if(w.State==Stage.上浮)
                    {
                        var units=Read<List<Monster>>("hatchlings");
                        hatched=units.Count==w.CurrentPhase.蓝光数量 && units.All(m=>m.data.飞行蝠鲼);
                        Check(hatched,"blue survivors and misfired white pod hatch");
                        foreach(var m in units)Object.Destroy(m.gameObject);
                    }
                    if(w.State==Stage.预警){h.slot=1;h.guard=true;h.stamina=62;}
                    if(w.State==Stage.激光)
                    {
                        Check(!Strike(Read<GameObject>("eye").GetComponent<Collider>(),0,99),"shield blocks gun");
                        h.slot=1;h.guard=true;h.stamina=62;
                        h.eye.transform.LookAt(Read<GameObject>("eye").transform);
                        Capture("Boss");
                        if(cycles==0)
                        {
                            var cam=h.eye.transform;
                            var rotation=cam.rotation;
                            cam.LookAt(Read<GameObject>("eye").transform.position+Vector3.down*11);
                            Capture("DeckView");
                            cam.rotation=rotation;
                            cam.LookAt(Read<GameObject>("eye").transform.position + Vector3.up*3 + cam.right*6);
                            Capture("Whale");
                            var root=Read<Transform>("whale");
                            var hull=root.Find("LV01 · 分节装甲/LV01/01");
                            var core=Read<GameObject>("eye").GetComponent<SphereCollider>();
                            var hullBounds=hull.GetComponent<Renderer>().bounds;
                            Check(hullBounds.size.z>6*w.配置.鲸体倍率 && hull.Find("02L"),"head width "+hullBounds.size.z);
                            Check(Mathf.Abs(core.bounds.extents.x-w.配置.核心半径)<.01f,"core radius "+core.bounds.extents.x);
                            Check(root.GetComponentsInChildren<MeshRenderer>().All(m=>m.bounds.max.y-Read<float>("diveDepth")<-3),"full submersion");
                            cam.LookAt(root.position + Vector3.up*9 + cam.right*29);
                            Capture("Scale");
                            cam.rotation=rotation;
                        }
                        if(cycles==0)
                        {
                            var pos=h.transform.position;
                            var method=typeof(Leviathan).GetMethod("TickLaser",BindingFlags.NonPublic|BindingFlags.Instance);
                            h.transform.position+=Vector3.forward*4;
                            float hp=h.health;
                            method.Invoke(w,new object[]{.1f});
                            Capture("Incoming");
                            Check(hp==h.health && w.Shield==w.CurrentPhase.破盾所需累计反射秒数,"outside line");
                            h.transform.position=pos;
                            h.slot=0;
                            h.health=100;
                            method.Invoke(w,new object[]{.1f});
                            Check(h.health==100-w.CurrentPhase.激光伤害,"red guard fails");
                            typeof(Leviathan).GetMethod("StopBeam",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(w,null);
                            h.health=hp;
                            h.slot=1;
                        }
                        if(cycles>0)Check(w.Shield>0 && w.Shield<w.CurrentPhase.破盾所需累计反射秒数,"partial shield retained");
                    }
                    if(w.State==Stage.下潜 && w.Alive)cycles++;
                    if(w.State==Stage.僵直)
                    {
                        Check(cycles==1 && h.stamina==62 && w.Shield==0,"aimed reflection without stamina");
                        var c=Read<GameObject>("eye").GetComponent<Collider>();
                        broken=true;
                        Check(!Strike(c,1,1000),"blue cannot harm exposed eye");
                        h.slot=0;h.guard=false;
                        var cast=typeof(Hunter).GetMethod("CastWeaponRay",BindingFlags.NonPublic|BindingFlags.Instance);
                        // 独眼在手枪衰减区，命中一次未必击破。每发都走真实射线并验证扣血。
                        for(int shot=0;shot<4 && w.Alive;shot++)
                        {
                            float before=w.Life;
                            cast.Invoke(h,new object[]{false,h.Weapon,1000f});
                            Check(w.Life<before,$"red gun ray {shot+1} on exposed eye {before} -> {w.Life}");
                        }
                        Check(!w.Alive,"red gun rays kill core");
                        defeated=true;
                    }
                    if(w.State==Stage.击破)
                    {
                        Check(attacked && fired && immune && hatched && broken && defeated && errors==0,"complete");
                        paint=new Monster[5];
                        for(int i=0;i<paint.Length;i++)
                        {
                            var data=Object.Instantiate(h.arena.library.Get("标准巡逻机器人"));
                            data.巡逻涂装=(PatrolSkin)i;
                            var m=h.arena.Spawn(data,new Vector3(1,2.5f,(2-i)*1.55f));
                            m.dummy=true;
                            m.startingColor=0;
                            m.transform.rotation=Quaternion.Euler(0,-76,0);
                            paint[i]=m;
                        }
                        photo=frames+10;
                    }
                }
                if(paint!=null && frames>=photo)
                {
                    h.eye.transform.LookAt(paint[2].transform.position+Vector3.up*.3f);
                    h.eye.fieldOfView=66;
                    foreach(var r in h.GetComponentsInChildren<Renderer>())r.enabled=false;
                    Capture("Skins");
                    Check(h.arena.GetComponents<AudioSource>().Any(a=>a.clip && a.clip.name=="horizons"),"return to exploration");
                    var score=h.arena.GetComponent<BattleScore>();
                    string Pick()=>(string)typeof(BattleScore).GetMethod("Pick",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(score,null);
                    var probe=paint[0];
                    probe.dummy=false;
                    probe.Hit(probe.GetComponent<Collider>(),0,1,1);
                    Check(Pick()=="catalyst","combat score");
                    probe.data.种类=Family.蜂王;
                    Check(Pick()=="into-the-unknown","queen score");
                    probe.data.种类=Family.叹息之塔;
                    Check(Pick()=="eyes-in-the-void","tower score");
                    probe.data.种类=Family.叹息之柱;
                    Check(Pick()=="uprising","Babbage score");
                    typeof(Monster).GetProperty("P15Final").SetValue(probe,true);
                    Check(Pick()=="goliath","Babbage finale score");
                    foreach(var bot in paint)Object.Destroy(bot.gameObject);
                    w.配置.阶段=new[]{w.CurrentPhase,new LeviathanPhase{核心生命=23}};
                    typeof(Leviathan).GetMethod("BeginPhase",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(w,new object[]{1});
                    Check(w.Life==23,"temporary standalone phase");
                    h.balance.死亡故障时长=.15f;
                    h.enabled=true;
                    restarting=true;
                    killed=Time.unscaledTime;
                    deaths=h.Deaths;
                    h.Kill();
                    Check(h.health<=0,$"death started hp={h.health}");
                    return;
                }
                if(w.State==Stage.预警)h.eye.transform.LookAt(Read<GameObject>("eye").transform);
                if(w.State==Stage.预警 && cycles==0 && Read<float>("left")<.45f && !blocked)
                {
                    float previousStamina=h.stamina;
                    h.Hit(1,1,Shot.直线,-h.eye.transform.forward);
                    Check(h.absorbed && h.stamina<previousStamina,"ordinary projectile blocked");
                    h.stamina=previousStamina;
                    blocked=true;
                }
                if(w.State==Stage.预警 && cycles==0 && blocked && Time.time-h.defenseTime is >.18f and <.25f)Capture("Block");
                if(w.State==Stage.激光 && cycles==0 && w.Shield<2 && !reflectedPhoto)
                {
                    var impact=w.transform.Find("鲸盾 · 冲击扩散");
                    Check(impact && impact.gameObject.activeInHierarchy,"impact enabled on aimed reflection");
                    Capture("Reflect");
                    var camera=h.eye.transform;
                    var oldPoint=camera.position;
                    var oldAngle=camera.rotation;
                    var pos=Read<GameObject>("eye").transform.position;
                    camera.position+=Vector3.forward*23+Vector3.up*6;
                    camera.LookAt(pos*.64f+oldPoint*.36f);
                    Capture("BeamView");
                    camera.SetPositionAndRotation(oldPoint,oldAngle);
                    reflectedPhoto=true;
                }
                if(w.State==Stage.激光 && cycles==0 && w.Shield<1.7f)
                {
                    if(!missed && h.eye.transform.forward.z>.99f)
                    {
                        Check(!w.transform.Find("鲸盾 · 冲击扩散").gameObject.activeSelf,"impact clears on miss");
                        missed=true;
                    }
                    h.eye.transform.rotation=Quaternion.LookRotation(Vector3.forward);
                }
            }
            catch(Exception ex){Debug.LogError("LEVI FAIL "+ex);EditorApplication.Exit(1);}
        }
    }
}
