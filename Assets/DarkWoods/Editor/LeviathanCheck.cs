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
        static bool attacked,fired,immune,shots,broken,defeated;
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
        static void Capture(string name)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var cam=h.eye;
            var target=RenderTexture.GetTemporary(960,540,24);
            var old=cam.targetTexture;
            var active=RenderTexture.active;
            var texture=new Texture2D(960,540,TextureFormat.RGB24,false);
            try
            {
                cam.targetTexture=target;
                cam.Render();
                RenderTexture.active=target;
                texture.ReadPixels(new Rect(0,0,960,540),0,0);
                texture.Apply();
                File.WriteAllBytes("Logs/Levi"+name+".png",texture.EncodeToPNG());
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
                if(!h)
                {
                    h=Hunter.Current;
                    w=Object.FindFirstObjectByType<Leviathan>();
                    Check(h && w && w.Alive && h.health>0 && h.Armed,"player and live encounter");
                    Check(Physics.Raycast(h.transform.position+Vector3.up,Vector3.down,out var floor,2) && floor.collider.name=="主甲板","deck");
                    Check(h.arena.GetComponents<AudioSource>().Any(a=>a.clip && a.clip.name=="monomyth-the-fury"),"boss score");
                    w.配置=Object.Instantiate(w.配置);
                    w.配置.预警线最大纵向偏移=0;
                    w.配置.入场等待=.1f;
                    w.配置.水柱波数=1;
                    w.配置.激光预警=1;
                    w.配置.水柱伤害=1;
                    w.配置.拦截时间=1;
                    w.配置.轮间休息=.2f;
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
                    if(w.State==Stage.激光 && cycles==0)Capture("Warning");
                    if(w.State==Stage.间隔)Check(h.health<life,"jet hit");
                    if(w.State==Stage.拦截)
                    {
                        var targets=Read<Dictionary<Collider,float>>("buoys");
                        var b=targets.First(p=>p.Value>0).Key;
                        Check(targets.Count==w.配置.浮标总数 && !Strike(b,0,100) && Strike(b,1,100),"blue buoy");
                        Check(!Strike(targets.First(p=>p.Value==0).Key,1,100),"white decoy");
                    }
                    if(w.State==Stage.上浮)
                    {
                        shots=Read<List<EnemyBolt>>("missiles").Count==w.配置.蓝光数量-1;
                        Check(shots,"surviving buoys fire");
                        foreach(var b in Read<List<EnemyBolt>>("missiles"))if(b)Object.Destroy(b.gameObject);
                    }
                    if(w.State==Stage.预警)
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
                            var hull=root.Find("鲸躯");
                            var core=Read<GameObject>("eye").GetComponent<SphereCollider>();
                            var hullBounds=hull.Find("头舱").GetComponent<Renderer>().bounds;
                            Check(Mathf.Abs(hullBounds.size.z-24*w.配置.鲸体倍率)<.1f,"head width "+hullBounds.size.z);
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
                            Check(hp==h.health && w.Shield==w.配置.破盾所需累计反射秒数,"outside line");
                            h.transform.position=pos;
                            h.slot=0;
                            h.health=100;
                            method.Invoke(w,new object[]{.1f});
                            Check(h.health==100-w.配置.激光伤害,"red guard fails");
                            h.health=hp;
                            h.slot=1;
                        }
                        if(cycles>0)Check(w.Shield>0 && w.Shield<w.配置.破盾所需累计反射秒数,"partial shield retained");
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
                        cast.Invoke(h,new object[]{false,h.Weapon,1000f});
                        Check(!w.Alive,"red gun ray kills core");
                        defeated=true;
                    }
                    if(w.State==Stage.击破)
                    {
                        Check(attacked && fired && immune && shots && broken && defeated && errors==0,"complete");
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
                    Check(errors==0,"no runtime errors");
                    EditorApplication.Exit(0);
                    return;
                }
                if(w.State==Stage.激光 && cycles==0 && w.Shield<1.7f)
                    h.eye.transform.rotation=Quaternion.LookRotation(Vector3.forward);
            }
            catch(Exception ex){Debug.LogError("LEVI FAIL "+ex);EditorApplication.Exit(1);}
        }
    }
}
