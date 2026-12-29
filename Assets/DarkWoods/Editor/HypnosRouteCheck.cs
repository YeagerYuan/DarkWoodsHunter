#if UNITY_EDITOR_WIN
using System;
using System.Collections;
using System.Linq;
using System.IO;
using System.Reflection;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;
namespace DarkWoods.EditorTools
{
    // Explicit simulation in a temporary Play Mode session. Drives real switch, stone and MonsterGate APIs. Teleports between encounters.
    public static partial class HypnosRouteCheck
    {
        const string Key="Hypnos.PlayQA",LogFile="Library/HypnosRouteCheck.txt",PathPort="Assets/DarkWoods/Game/Scenes/修普诺斯港.unity";
        static int frame,failed,passed;static double deadline;static IEnumerator script;
        static HypnosPort port;
        static readonly System.Collections.Generic.List<MonsterGate> walkedGates=new();
        static Hunter hero=>Hunter.Current;
        static string scene=>SceneManager.GetActiveScene().path;
        static void Log(string t)=>File.AppendAllText(LogFile,t+"\n");
        static void Error(string m,string trace,LogType k)
        {
            if(k==LogType.Error||k==LogType.Exception||k==LogType.Assert){failed++;Log("FAIL "+m+" "+trace);}
        }
        static void Check(bool ok,string t)
        {
            if(!ok)throw new Exception(t);
            Log("PASS "+t);passed++;
        }
        public static void Run()
        {
            if(Application.isBatchMode)
            {
                EditorSceneManager.OpenScene(PathPort);
                EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>(PathPort);
            }
            else PortPlayReview.Prepare(PathPort);
            File.WriteAllText("Library/SonnyPlay.txt","");
            File.WriteAllText(LogFile,"Unity "+Application.unityVersion+"\n");
            
            
            SessionState.SetInt(Key,1);SessionState.SetInt(Key+".result",3);
            // The editor search database and package registration both queue first-update work.
            // Let these run before a batch test reloads the domain and enters play mode.
            if(!Application.isBatchMode){EditorApplication.EnterPlaymode();return;}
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
        static void Init(){EditorApplication.playModeStateChanged-=Mode;EditorApplication.playModeStateChanged+=Mode;}
        static void Mode(PlayModeStateChange state)
        {
            if(SessionState.GetInt(Key,0)!=1)return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                failed=0;passed=0;Time.captureDeltaTime=1f/30;Time.timeScale=1;
                deadline=EditorApplication.timeSinceStartup+420;
                frame=-1;
                script=SessionState.GetBool(Key+".Salt",false)?SaltRoute():Steps();
                SessionState.EraseBool(Key+".Salt");
                Application.logMessageReceived+=Error;EditorApplication.update+=Tick;
            }
            if(state==PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseInt(Key);
                EditorApplication.update-=Tick;
                Application.logMessageReceived-=Error;
                if(Application.isBatchMode)
                {
                    EditorApplication.Exit(SessionState.GetInt(Key+".result",3));
                    return;
                }
                PortPlayReview.Restore();Log("RESTORED "+scene+" dirty="+SceneManager.GetActiveScene().isDirty);
                Debug.Log("港区通行模拟已停止。检查结果见 "+LogFile);
            }
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("timeout "+scene);
                if(frame==Time.frameCount)return;frame=Time.frameCount;
                if(Time.frameCount%6==0 && PortPlayReview.Available<690)throw new Exception("内存偏低，停止模拟");
                if(hero)
                {
                    hero.health=hero.balance.生命上限;
                    var dev=hero.GetComponent<DevDebugController>();
                    var flags=BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.Public;
                    if(dev && (bool)dev.GetType().GetProperty("Popup",flags).GetValue(dev))
                        dev.GetType().GetMethod("TogglePopup",flags).Invoke(dev,null);
                }
                if(script.MoveNext())return;
            }catch(Exception e){failed++;Log(e.ToString());}
            Application.logMessageReceived-=Error;
            Log("RESULT "+passed+" failed="+failed);EditorApplication.update-=Tick;
            SessionState.SetInt(Key+".result",failed==0?0:1);Time.captureDeltaTime=0;Time.timeScale=1;EditorApplication.ExitPlaymode();
        }
        // Record the active URP camera before simulating each result. No gameplay HUD overlay.
        static void CaptureFrame(string key,Vector3 target)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var cam=hero.eye;
            var prev=RenderTexture.active;var old=cam.targetTexture;
            var rot=cam.transform.rotation;
            bool pier=key.EndsWith("_pier",StringComparison.Ordinal);
            int scale=pier && PortPlayReview.Available>1536 && SystemInfo.maxTextureSize>=3200 ? 2 : 1;
            int w=1600*scale,h=900*scale;
            var rt=RenderTexture.GetTemporary(w,h,24,RenderTextureFormat.ARGB32);
            var pixels=new Texture2D(w,h,TextureFormat.RGB24,false);
            try
            {
                cam.transform.rotation=Quaternion.LookRotation(target-cam.transform.position);
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,w,h),0,0);pixels.Apply();
                Directory.CreateDirectory("Library/HypnosFPS");
                File.WriteAllBytes("Library/HypnosFPS/"+key+".png",pixels.EncodeToPNG());
            }
            finally
            {
                cam.transform.rotation=rot;
                cam.targetTexture=old;RenderTexture.active=prev;
                RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(pixels);
            }
        }
        static void Place(Vector3 pos)
        {
            var cc=hero.GetComponent<CharacterController>();
            cc.enabled=false;hero.transform.position=pos;cc.enabled=true;Physics.SyncTransforms();
        }
        static bool Flag(string id)=>((System.Collections.Generic.HashSet<string>)typeof(HypnosPort).GetField("done",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(port)).Contains(id);
        static void Stone(BreakableBarrier b)
        {
            var c=b.颜色==BarrierColor.红色?GateColor.红色:GateColor.蓝色;
            int left=b.Remaining;
            Check(!b.Strike(null)&&!b.Strike((GateColor)(1-(int)c))&&b.Remaining==left,"stone rejects "+b.name);
            string label=b.name;
            for(int j=0;j<left;j++)Check(b.Strike(c),label+" "+j);
        }
        static IEnumerable Encounter(string key,Vector3 pos)
        {
            var room=port.遭遇.Single(e=>e.编号==key);
            var g=room.波次;
            walkedGates.Add(g);
            Place(pos);
            Check(room.触发区.Contains(hero.transform.position),key+" inside");
            for(int w=1;w<=g.TotalWaves;w++)
            {
                for(int i=0;i<100&&g.WavesStarted<w;i++)yield return null;
                for(int i=0;i<360&&g.HasPendingSpawns;i++)yield return null;
                for(int i=0;i<6;i++)yield return null;
                var alive=Object.FindObjectsByType<Monster>(FindObjectsSortMode.None).Where(m=>m.health>0).ToArray();
                var count=g.波次[w-1].怪物清单.Where(m=>m.怪物).Sum(m=>m.数量);
                Check(g.WavesStarted==w&&!g.HasPendingSpawns&&alive.Length==count,key+" wave "+w+" alive "+alive.Length+" expected "+count);
                if(w==1 && key.StartsWith("FAC",StringComparison.Ordinal))CaptureFrame(key,pos+new Vector3(-10,2,1));
                if(key=="E1"&&w==1)CaptureFrame("E1",new Vector3(-65,1.4f,57));
                if(key=="E2"&&w==1)CaptureFrame("E2",new Vector3(-5,7.2f,42));

                foreach(var e in alive){e.health=0;e.gameObject.SetActive(false);Object.Destroy(e.gameObject);}
                yield return null;
            }
            for(int i=0;i<120&&!Flag(key);i++)yield return null;
            Check(Flag(key)&&g.Unlocked,key+" clear");
        }
        static IEnumerable Switch(string key)
        {
            var item=port.开关.Single(c=>c.编号==key);
            var n=(int)item.按钮.颜色;
            Check(item.按钮.isActiveAndEnabled&&!item.按钮.Shoot(1-n)&&item.按钮.Shoot(n),key+" signal");
            for(int i=0;i<75&&!Flag(key);i++)yield return null;
            Check(Flag(key)&&item.门.HasOpened&&!item.按钮.gameObject.activeSelf,key+" latched");
        }
        static IEnumerable Boss(string key)
        {
            var district=port.GetComponent<PortDistrict>();
            var body=hero;
            Check(district && scene==PathPort,"resident encounter");
            if(key=="P1")
            {
                var door=district.工厂大门;
                Place(door.transform.position+door.transform.forward*2f+Vector3.up*.1f);
                Check(!Object.FindFirstObjectByType<PortFoundry>(),"P1 not loaded before interaction");
                Check(PassageDoor.Nearby(hero)==door && door.TryOpen(hero),"factory interaction");
                for(int i=0;i<240&&!door.FullyOpen;i++)yield return null;
                var room=Object.FindFirstObjectByType<PortFoundry>();
                Check(room && door.FullyOpen && !room.待机外壳.activeSelf && !room.炉体.gameObject.activeSelf && !hero.arena.Boss,"P1 dormant");
                var shared=room.Shared;
                Check(shared && !shared.platforms.gameObject.activeInHierarchy,"P1 shared scene and hidden route");
                var walls=shared.transform.Cast<Transform>().Where(t=>t.name.StartsWith("井壁 ") && t.gameObject.activeSelf).ToArray();
                var covers=shared.transform.Cast<Transform>().Where(t=>t.name.StartsWith("导弹截击掩体") && t.gameObject.activeSelf).ToArray();
                Check(walls.Length==11 && covers.Length==shared.dimensions.count,"P1 shared walls, open entrance and covers");
                Check(!room.transform.Find("炉门门套").gameObject.activeInHierarchy,"P1 old upper wall removed");
                Physics.SyncTransforms();
                foreach(var dir in new[]{Vector3.left,Vector3.forward,Vector3.back})
                {
                    var hits=Physics.RaycastAll(shared.transform.position+Vector3.up*1.35f,dir,shared.dimensions.Radius+2,-1,QueryTriggerInteraction.Ignore)
                        .Where(hit=>!hit.transform.IsChildOf(hero.transform)).OrderBy(hit=>hit.distance).ToArray();
                    Log("Pit collisions "+dir+" "+string.Join(", ",hits.Select(hit=>hit.collider.name+" "+hit.distance)));
                    Check(hits.Length>0 && Mathf.Abs(hits[0].distance-shared.dimensions.Radius)<.05f,"P1 radius "+dir);
                }
                CaptureFrame("Factory",shared.transform.position+Vector3.up*3);
                PathTest("P1",V(-79,0),V(-99,0));
                Place(district.炉心位置.TransformPoint(13.1f,.09f,0));
                for(int i=0;i<4;i++)yield return null;
                Check(!room.待机外壳.activeInHierarchy && !room.炉体.gameObject.activeInHierarchy && !hero.arena.Boss,"P1 empty floor at threshold");
                CaptureFrame("P1Empty",shared.transform.position+Vector3.up*3);
                Place(district.炉心位置.TransformPoint(10,.09f,0));
                for(int i=0;i<10;i++)yield return null;
                Check(hero.cinematic && !hero.arena.Boss && room.炉体.P15,"P1 intro before combat registration");
                for(int i=0;i<35;i++)yield return null;
                for(int i=0;i<400 && hero.cinematic;i++)yield return null;
                Check(!hero.cinematic,"P1 entrance returns control");
                Check(hero.arena.Boss && room.内闸.activeSelf,"Pillar");Companion("P1");
                CaptureFrame("P1",hero.arena.Boss.transform.position+Vector3.up*3);
                CaptureFrame("P1Gate",room.内闸.transform.position);
                Check(district.Retreat(hero),"P1 retreat");
                for(int i=0;i<10;i++)yield return null;
                Check(!Flag(key) && !hero.arena.Boss,"P1 can retry");
                Place(district.炉心位置.TransformPoint(10,.09f,.7f));
                for(int i=0;i<20;i++)yield return null;
                for(int i=0;i<400 && hero.cinematic;i++)yield return null;
                var boss=hero.arena.Boss;
                Check(boss && boss.P15,"P1 model");
                const BindingFlags flags=BindingFlags.Instance|BindingFlags.NonPublic;
                var uiRoot=(UnityEngine.UIElements.VisualElement)typeof(HunterHUD).GetField("battle",flags).GetValue(hero.GetComponent<HunterHUD>());
                bool FurnaceTitle(string subtitle) =>
                    UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(uiRoot,"bossTitle").text=="查尔斯·巴贝奇" &&
                    UnityEngine.UIElements.UQueryExtensions.Q<UnityEngine.UIElements.Label>(uiRoot,"bossSub").text==subtitle;
                for(int i=0;i<8;i++)yield return null;
                Check(FurnaceTitle("自动化工厂的管理者"),"P1 manager title");
                room=boss.GetComponentInParent<PortFoundry>();
                // Exercise the real field and shutter sequence on the retried furnace.
                typeof(Monster).GetMethod("DevPillar",flags).Invoke(boss,new object[]{-1,3});
                for(int i=0;i<10 && !boss.Pulsing;i++)yield return null;
                yield return null;
                var origin=(Vector3)typeof(Monster).GetProperty("FurnaceOrigin",flags).GetValue(boss);
                Check(boss.Pulsing && boss.warningColor==1 && !boss.Vulnerable &&
                    boss.P15.eyes.Any(e=>Vector3.Distance(e.transform.position,origin)<.01f),"P1 blue field starts on a closed eye");
                Companion("P1Field");
                float warning=boss.data.阶段.Length>0 ? boss.data.阶段[boss.PhaseIndex].预警 : 2.5f;
                int limit=Mathf.CeilToInt((Mathf.Max(0,warning)+4f)/Time.captureDeltaTime);
                for(int i=0;i<limit && !boss.Vulnerable;i++)yield return null;
                var eye=boss.P15.eyes.SingleOrDefault(e=>e.GetComponentInChildren<Light>().enabled);
                Check(eye && !boss.Pulsing && boss.Vulnerable && boss.polarity==1 &&
                    Vector3.Distance(eye.transform.position,origin)<.01f,"P1 only the source eye opens as the blue weak point");
                float before=boss.health;
                Check(!boss.Hit(eye.GetComponent<SphereCollider>(),0,1,1) && boss.health==before,"P1 wrong colour rejected");
                typeof(Monster).GetProperty("PhaseIndex").SetValue(boss,boss.data.阶段.Length-1);
                Check(boss.Hit(eye.GetComponent<SphereCollider>(),1,999999,1) && boss.StageHP==0 && !hero.cinematic,"P1 last hit drains bar before film");
                float overload=Time.time;
                while(Time.time-overload<.78f)yield return null;
                Check(!eye.GetComponentInChildren<Light>().enabled && !hero.cinematic,"P1 dim last eye");
                while(Time.time-overload<1.14f)yield return null;
                Check(eye.GetComponentInChildren<Light>().enabled && !hero.cinematic,"P1 last eye flares before camera");
                CaptureFrame("P1Flare",eye.transform.position);
                for(int i=0;i<40 && !hero.cinematic;i++)yield return null;
                Check(hero.cinematic && boss.P15Final,"P1 collapse follows flare");
                // 连续流程中第三阶段结束时的实测站位。第一组低平台会在这里凝固。
                var trapped=boss.transform.position+new Vector3(-1.18f,.08f,8.26f);
                Place(trapped);
                for(int i=0;i<400 && hero.cinematic;i++)yield return null;
                for(int i=0;i<8;i++)yield return null;
                var capsule=hero.GetComponent<CharacterController>();
                bool InsideSlab(Vector3 feet)
                {
                    var middle=feet+capsule.center;
                    var half=Vector3.up*Mathf.Max(0,capsule.height*.5f-capsule.radius);
                    return Physics.OverlapCapsule(middle-half,middle+half,capsule.radius-.03f,-1,QueryTriggerInteraction.Ignore)
                        .Any(c=>c.transform.IsChildOf(room.Shared.platforms));
                }
                Log("P1 collapse "+trapped+" overlaps="+InsideSlab(trapped)+" actual="+hero.transform.position+
                    " overlaps="+InsideSlab(hero.transform.position));
                Check(InsideSlab(trapped) && !InsideSlab(hero.transform.position),"P1 collapse clears the player's capsule");
                Check(FurnaceTitle("崩坏的热炉核心"),"P1 core title");
                Check(!boss.P15Lift && room.Shared.platforms.gameObject.activeInHierarchy,"P1 same fourth-stage route");
                var platforms=room.Shared.platforms.GetComponentsInChildren<Collider>().Where(c=>c.enabled).OrderByDescending(c=>c.bounds.max.y).ToArray();
                Check(platforms.Length>0 && platforms[0].bounds.max.y>12.4f,"P1 platforms "+platforms.Length);
                CaptureFrame("P1Route",boss.transform.position+Vector3.up*7);
                var landing=platforms[0].bounds.center;
                landing.y=platforms[0].bounds.max.y+.06f;
                Place(landing);
                yield return null;
                Check((bool)typeof(Monster).GetMethod("FinishFurnace",flags).Invoke(boss,
                    new object[]{boss.P15.lava.GetComponentInChildren<Collider>(),0}),"red shot from shared route");
                for(int i=0;i<400 && hero.cinematic;i++)yield return null;
                for(int i=0;i<220;i++)yield return null;
                Check(!hero.arena.Boss && hero.transform.position.y<1,"P1 return to ground");
            }
            else
            {
                var n=TrafficNexus.Instance;Check(n,"Nexus");
                Place(n.transform.position+new Vector3(0,.28f,-42));for(int i=0;i<9;i++)yield return null;
                Place(n.transform.position+new Vector3(-14,.28f,-19));for(int i=0;i<36;i++)yield return null;
                Check(n.Active && n.Safe==3 && n.Target==0,"T20 triggered, 4 to 1");Companion("P3");
                CaptureFrame("CornerSW",new Vector3(-43,5,166));
                CaptureFrame("CornerSE",new Vector3(45,5,167));
                var t20=n.机体.GetComponentsInChildren<Transform>(true).Single(t=>t.name=="T20");
                var lights=t20.GetComponentsInChildren<Transform>(true).Where(t=>t.name.StartsWith("Lamp_",StringComparison.Ordinal)).ToArray();
                Check(lights.Length==12 && lights.All(t=>t.GetComponentInChildren<MeshRenderer>(true).enabled),"T20 four lamp groups");
                for(int i=0;i<65;i++)yield return null;
                CaptureFrame("P3_Angle",n.机体.position);
                var spill=t20.GetComponentsInChildren<Light>(true).Where(l=>l.name.StartsWith("灯罩反射",StringComparison.Ordinal)).ToArray();
                Check(spill.Length==4&&spill.All(l=>l.enabled && l.shadows==LightShadows.None),"four local signal reflections");
                var states=spill.Select(l=>l.transform.localPosition).ToArray();
                for(int side=0;side<4;side++)
                {
                    var dir=n.机体.TransformDirection(Quaternion.AngleAxis(side*90,Vector3.up)*Vector3.forward);
                    dir=Vector3.ProjectOnPlane(dir,Vector3.up).normalized;
                    var xz=n.transform.position+dir*17.7f+Vector3.Cross(Vector3.up,dir)*2.7f;
                    Place(new Vector3(xz.x,.28f,xz.z));
                    for(int f=0;f<5;f++)yield return null;
                    var lens=n.灯面[side].灯[1].bounds.center;
                    CaptureFrame("P3_"+side,lens);
                }
                Place(n.Corner(3));
                for(int f=0;f<1200&&n.Active&&!n.Green;f++)yield return null;
                Check(n.Active&&n.Green&&spill.Select((l,i)=>Vector3.Distance(l.transform.localPosition,states[i])).All(d=>d>.2f),"T20 warning changes to crossing signals");
                var road=Vector3.Lerp(n.Corner(n.Safe),n.Corner(n.Target),.42f);
                var index=Enumerable.Range(0,4).Where(n.LitRed).OrderBy(i=>(n.灯面[i].灯[0].bounds.center-road).sqrMagnitude).First();
                var flank=Vector3.Cross(Vector3.up,(road-n.transform.position).normalized).normalized;
                Place(new Vector3(road.x,.28f,road.z));
                for(int f=0;f<5;f++)yield return null;
                Check(n.OnCrossing(hero.transform.position)&&n.灯面[index].核心.enabled,"T20 live crossing and red hitbox");
                CaptureFrame("P3",n.灯面[index].灯[1].bounds.center-flank*1.4f);
                n.End(true);
            }
            for(int i=0;i<12;i++)yield return null;
            Check(scene==PathPort && body==hero && port && Flag(key),key+" local exit");Companion("port");
        }
        // Isolate the rig exercise on a removable stand. The port scene contains no permanent traffic hazards.
        static IEnumerable Motion()
        {
            var center=hero.transform.position;
            center.y=hero.transform.position.y+.025f;
            var stand=new GameObject("临时装配测试 · Sonny").transform;
            stand.SetPositionAndRotation(hero.eye.transform.position+new Vector3(-.31f,.135f,.94f),Quaternion.Euler(0,164,0));
            SonnyFlightVisual.Attach(stand);
            var nodes=stand.GetComponentsInChildren<Transform>(true).ToDictionary(t=>t.name);
            var pendant=nodes["Pendant"];
            Check(nodes["Vial"].IsChildOf(pendant)&&nodes["Orchid"].IsChildOf(pendant),"Sonny flower and bottle follow pendant");
            var sample=new[]{"Wing_L","Wing_R","Tip_L","Tip_R","Pendant"}.Select(id=>nodes[id]).ToArray();
            var rest=sample.Select(t=>t.localRotation).ToArray();
            var peak=new float[sample.Length];
            var start=stand.position;
            for(int i=0;i<48;i++)
            {
                stand.position=start+new Vector3(.24f*Mathf.Sin(i*.18f),.037f*Mathf.Cos(i*.14f),.034f*Mathf.Sin(i*.08f));
                yield return null;
                for(int j=0;j<sample.Length;j++)peak[j]=Mathf.Max(peak[j],Quaternion.Angle(rest[j],sample[j].localRotation));
                if(i==19)CaptureFrame("Sonny01B",stand.position+new Vector3(.21f,-.035f,0));
            }
            for(int j=0;j<peak.Length;j++)Check(peak[j]>1,"Sonny "+sample[j].name+" motion "+peak[j].ToString("F1"));
            Object.Destroy(stand.gameObject);yield return null;
            var attach=typeof(NexusVehicleRig).GetMethod("Attach",BindingFlags.Static|BindingFlags.NonPublic);
            foreach(var code in new[]{"B03","B04","C03","C04"})
            {
                bool car=code[0]=='C',blue=code[2]=='4';
                stand=new GameObject("临时装配测试 · "+code).transform;
                stand.SetPositionAndRotation(center+new Vector3(-3.43f,0,car?4.86f:3.03f),Quaternion.Euler(0,115,0));
                var rig=car ? NexusVehicleRig.CreateDoorPreview(stand,blue) :
                    (NexusVehicleRig)attach.Invoke(null,new object[]{stand,false,blue?1:0,null});
                Check(rig&&rig.name==code,code+" visual rig");
                // Match TrafficNexus' spawn sequence. Initial travel starts here, not at world origin.
                if(!car)typeof(NexusVehicleRig).GetMethod("ResetForSpawn",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(rig,null);
                var parts=stand.GetComponentsInChildren<Transform>(true).ToDictionary(t=>t.name);
                var lamps=parts.Where(a=>a.Key.StartsWith("Light_",StringComparison.Ordinal)).Select(a=>a.Value.GetComponentInChildren<MeshRenderer>()).ToArray();
                var wheels=parts.Where(a=>a.Key.StartsWith("Wheel_",StringComparison.Ordinal)).Select(a=>a.Value).ToArray();
                var baseAngles=wheels.Select(x=>x.localRotation).ToArray();
                var extras=(car?new[]{"Door_L","Door_R"}:new[]{"Fork","Crank"}).Select(k=>parts[k]).ToArray();
                var stops=extras.Select(t=>t.localRotation).ToArray();
                var rolled=new float[wheels.Length];
                for(int i=0;i<15;i++)
                {
                    stand.position+=stand.forward*.054f;
                    stand.Rotate(0,.61f,0);
                    yield return null;
                    for(int j=0;j<wheels.Length;j++)
                    {
                        rolled[j]+=Quaternion.Angle(baseAngles[j],wheels[j].localRotation);
                        baseAngles[j]=wheels[j].localRotation;
                    }
                }
                Log(code+" wheel travel "+string.Join(", ",rolled.Select(v=>v.ToString("F1")))+" scale "+Time.timeScale);
                Check(wheels.Length==(car?4:2)&&rolled.All(v=>v>60&&v<320),code+" wheels roll");
                Check(lamps.Length==(car?4:2)&&lamps.All(l=>l && l.HasPropertyBlock()),code+" light state");
                var aim=stand.position+Vector3.up*(car?.79f:.65f);
                aim+=Vector3.Cross(Vector3.up,(aim-hero.eye.transform.position).normalized)*(car?1.4f:.84f);
                CaptureFrame(code,aim);
                if(car)
                {
                    Check(extras.Select((t,i)=>Quaternion.Angle(stops[i],t.localRotation)).All(v=>v<.1f),code+" doors latched in motion");
                    rig.PlayDoorPreview();
                    for(int i=0;i<24;i++)yield return null;
                    Check(extras.Select((t,i)=>Quaternion.Angle(stops[i],t.localRotation)).All(v=>v>62),code+" independent door preview open");
                    CaptureFrame(code+"_open",aim);
                    for(int i=0;i<42;i++)yield return null;
                    Check(extras.Select((t,i)=>Quaternion.Angle(stops[i],t.localRotation)).All(v=>v<.1f),code+" doors closed");
                }
                else Check(extras.Select((t,i)=>Quaternion.Angle(stops[i],t.localRotation)).All(v=>v>1),code+" fork and crank");
                Object.Destroy(stand.gameObject);yield return null;
            }
        }
        // A second real-camera view away from the bright checkpoint screen.
        // No preview lights, material overrides, change to FOV or game resolution.
        static IEnumerable PierViews()
        {
            Place(new Vector3(0,.16f,-31.2f));
            for(int i=0;i<6;i++)yield return null;
            var ground=hero.transform.position;
            ground.y=.006f;
            foreach(var code in new[]{"Sonny01B","B03","B04","C03","C04"})
            {
                bool bird=code[0]=='S', car=code[0]=='C',blue=code.EndsWith("4",StringComparison.Ordinal);
                var stand=new GameObject("栈桥视角 · "+code).transform;
                NexusVehicleRig rig=null;
                if(bird)
                {
                    stand.SetPositionAndRotation(hero.eye.transform.position+new Vector3(-.21f,.09f,.69f),Quaternion.Euler(0,171,0));
                    SonnyFlightVisual.Attach(stand);
                }
                else
                {
                    stand.SetPositionAndRotation(ground+new Vector3(car?-.91f:-.6f,0,car?3.83f:2.24f),Quaternion.Euler(0,car?128:117,0));
                    rig=car?NexusVehicleRig.CreateDoorPreview(stand,blue):
                        (NexusVehicleRig)typeof(NexusVehicleRig).GetMethod("Attach",BindingFlags.Static|BindingFlags.NonPublic)
                            .Invoke(null,new object[]{stand,false,blue?1:0,null});
                    if(!car)typeof(NexusVehicleRig).GetMethod("ResetForSpawn",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(rig,null);
                }
                for(int f=0;f<6;f++)yield return null;
                var aim=stand.position+new Vector3(bird?.13f:car?1.27f:.67f,bird?-.027f:car?.85f:.67f,0);
                CaptureFrame(code+"_pier",aim);
                if(car)
                {
                    rig.PlayDoorPreview();
                    for(int f=0;f<21;f++)yield return null;
                    CaptureFrame(code+"_open_pier",aim);
                }
                Object.Destroy(stand.gameObject);yield return null;
            }
        }
        static void Companion(string stage) {
            var ui=hero.GetComponent<HunterHUD>();
            const BindingFlags info=BindingFlags.Instance|BindingFlags.NonPublic;
            Log($"Sonny {stage} · hp={hero.health} frozen={hero.Frozen} cinematic={hero.cinematic} deaths={hero.Deaths} phase={typeof(HunterHUD).GetField("spokenPhase",info).GetValue(ui)} speech={typeof(HunterHUD).GetField("spokenText",info).GetValue(ui)}");
            try{SonnyChecks.Check(stage,hero);Check(true,"Sonny "+stage);}
            catch(Exception e){failed++;Log("FAIL "+e);}
        }
        static void TestBoundaries(){
            Check(Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).All(b=>!b.enabled || !b.name.StartsWith("26  城市地基")),"background has no terrain collision");
            var all=Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None).Where(o=>o.类型==Role.弹药桌).ToList();
            Check(all.Count>=15,"补给桌数量 "+all.Count);
            Check(all.All(t=>!t.transform.Find("RedAmmo").GetComponent<Renderer>().enabled),"全部补给桌已升级");
            var table=all.OrderBy(o=>Vector3.Distance(o.transform.position,new Vector3(-35.5f,.2f,7.5f))).First();
            var back=hero.transform.position;
            var cam=hero.eye.transform;
            var rot=cam.rotation;
            Place(table.transform.position+new Vector3(0,.03f,-1.6f));
            cam.LookAt(table.Focus+Vector3.up*1.2f);
            Physics.SyncTransforms();
            Check(hero.arena.Nearby(hero)==table,"interact without exact aim");
            var stone=port.一次物件.Where(o=>o && o.GetComponent<BreakableBarrier>()).First();
            var target=stone.GetComponentInChildren<Collider>().bounds.center;
            var hold=hero.GetComponent<HunterHUD>();
            var flags=BindingFlags.Instance|BindingFlags.NonPublic;
            var scan=typeof(HunterHUD).GetMethod("CheckStone",flags);
            var heard=(System.Collections.Generic.HashSet<string>)typeof(HunterHUD).GetField("heard",flags).GetValue(hold);
            int start=heard.Count;
            var block=new GameObject("Test obstacle").AddComponent<BoxCollider>();
            var ext=stone.GetComponentInChildren<Collider>().bounds.extents;
            var approach=ext.x>ext.z?Vector3.back:Vector3.left;
            Place(target+approach*5-Vector3.up*1.4f);cam.LookAt(target);
            block.transform.position=(target+cam.position)*.5f;block.size=Vector3.one*1.2f;
            Physics.SyncTransforms();
            scan.Invoke(hold,null);Check(heard.Count==start,"occluded stone silent");
            block.enabled=false;Object.Destroy(block.gameObject);
            Physics.SyncTransforms();scan.Invoke(hold,null);scan.Invoke(hold,null);
            Check(heard.Count==start+1 && heard.Contains("stone"),"visible stone only once");
            cam.rotation=rot;Place(back);
        }
    static void PathTest(string name, params Vector3[] ps){
        var cc=hero.GetComponent<CharacterController>();
        Place(ps.First()+Vector3.up*.64f);
        cc.Move(Vector3.down*1.04f);
        int block=0;
        foreach(var target in ps.Skip(1)){
            int i=0;
            for(;i<320;i++){
                Vector3 dir=target-hero.transform.position;dir.y=0;
                if(dir.sqrMagnitude<.054f)break;
                var prev=hero.transform.position;
                cc.Move(dir.normalized*.208f);
                cc.Move(Vector3.down*.268f);
                if(Vector3.Distance(hero.transform.position,prev)<.01f||hero.transform.position.y< -1.5f)break;
            }
            Vector3 miss=target-hero.transform.position;miss.y=0;
            if(miss.magnitude>.5f || hero.transform.position.y< -.25f){
                Log("BLOCK "+name+" at "+hero.transform.position+" aiming "+target+" "+string.Join(",",Physics.OverlapSphere(hero.transform.position+Vector3.up*.84f,1).Where(c=>!c.isTrigger).Select(c=>c.name+" of "+c.transform.parent?.name)));
                block++; Place(target+Vector3.up*.45f);cc.Move(Vector3.down*.8f);
            }
        }
        Log("Walk "+name+" "+block);if(block==0)Check(true,"walk "+name);else{failed++;Log("FAIL walk "+name);}
    }
    static Vector3 V(float x,float z)=>new Vector3(x,0,z);

        static void StreetReview(){
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var back=hero.transform.position;
            for(int i=0;i<3;i++){
                Place(new Vector3(-22-i*.8f,.13f,1+i*.33f));
                CaptureFrame("Lane"+i,new Vector3(-42,1.6f,3.5f));
                Place(new Vector3(.65f*i,.1f,169+i*.8f));
                CaptureFrame("Road"+i,new Vector3(0,6,210));
                Place(new Vector3(15+i,.1f,194));
                CaptureFrame("Corner"+i,new Vector3(37,6,177));
            }
            Place(new Vector3(-35.48f,.22f,5.9f));
            CaptureFrame("Supplies",new Vector3(-35.48f,1.1f,7.6f));
            Place(back);
        }
        static void Chest(EncounterReward reward,string id)
        {
            Check(reward && reward.Chest && reward.Granted && reward.Chest.Inventory.items.Count>0 && !reward.TryGrant(),id+" 宝箱有物资且不重复");
        }
        static IEnumerable Training(RoadTraining rd)
        {
            walkedGates.Add(rd.主门);
            var hunter=hero;
            int slot=hunter.slot;
            int before=hunter.blocks;
            var center=rd.触发区.中心.position;
            hunter.enabled=false;
            try
            {
                Place(new Vector3(center.x,.2f,center.z));
                for(int i=0;i<120 && !rd.Running;i++)yield return null;
                Check(rd.Running && !rd.主门.Unlocked,rd.编号+" 等待训练");
                CaptureFrame(rd.编号,center+rd.触发区.中心.forward*16);
                for(int n=0;n<Mathf.Max(1200,350*rd.波次.Length) && !Flag(rd.编号);n++)
                {
                    CheckNexus();
                    if(rd.WaveIndex<rd.波次.Length)
                    {
                        var wave=rd.波次[rd.WaveIndex];
                        if(wave.汽车?.拦截)
                        {
                            hunter.guard=true;
                            hunter.slot=wave.蓝车?1:0;
                            hunter.stamina=100;
                            Place(wave.汽车.拦截.position);
                        }
                    }
                    foreach(var bike in rd.Bikes)
                        if(bike && bike.health>0){bike.health=0;bike.gameObject.SetActive(false);Object.Destroy(bike.gameObject);}
                    yield return null;
                }
                Check(Flag(rd.编号)&&rd.主门.Unlocked && hunter.blocks-before==rd.波次.Count(w=>w.汽车?.来车),rd.编号+" 训练清场与反弹次数");
                for(int i=0;i<45;i++)yield return null;
                var gates=rd.transform.parent.GetComponentsInChildren<PassageDoor>();
                Check(rd.Completed && !rd.Incoming && !rd.Running,rd.编号+" 已完成且无来车");
                Check(gates.Length==2 && gates.All(d=>d.FullyOpen && d.左扇.position.y< -2.7f && d.右扇.position.y< -2.7f),rd.编号+" 道路两组闸门完全下沉");
                Chest(rd.主门.Reward,rd.编号);
            }
            finally{hunter.guard=false;hunter.slot=slot;hunter.enabled=true;}
        }
        static void CheckNexus()
        {
            if(TrafficNexus.Instance.Active)throw new Exception("训练期间提前开启首领战");
        }
        static IEnumerator Steps()
        {
            for(int i=0;i<60;i++)yield return null;
            port=Object.FindFirstObjectByType<HypnosPort>();
            Check(port&&hero&&hero.arena.UsesMonsterGates,"port boot");
            var drops=new[]{port.工业核心掉落点,port.守卫核心掉落点,port.通讯核心掉落点};
            var items=new[]{Item.巴贝奇的工业核心,Item.利维坦的守卫核心,Item.赫尔墨斯的通讯核心};
            void VerifyDrops(int completed)
            {
                Check(drops.Select((drop,i)=>drop && drop.类型==Role.散落物资 && drop.LooseKind==items[i] &&
                    drop.gameObject.activeInHierarchy==(i<completed)).All(ok=>ok),$"首领信物按结算顺序出现 {completed}/3");
            }
            VerifyDrops(0);
            walkedGates.Clear();
            var listedGates=DarkWoodsWorkshop.GateLocationsIn(port.gameObject.scene)
                .Where(entry=>entry.room!=null).Select(entry=>entry.gate).ToArray();
            Log("freeMiB "+PortPlayReview.Available);
            Companion("start");
            var all=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            // 正式港区由分区实景和独立碰撞组成，旧版的铸造场网格数量已不适用。
            var scenery=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
                .Where(t=>t.name=="实景").ToArray();
            var ruins=all.Where(r=>r.enabled && r.gameObject.activeInHierarchy &&
                r.TryGetComponent<MeshFilter>(out var filter) && filter.sharedMesh &&
                AssetDatabase.GetAssetPath(filter.sharedMesh).StartsWith("Assets/DarkWoods/Game/Art/HypnosRuins/",StringComparison.Ordinal)).ToArray();
            Check(scenery.Length>0 && ruins.Length>0,"reconstructed districts "+scenery.Length+" meshes "+ruins.Length);
            Check(ruins.All(r=>r.sharedMaterials.Length>0 && r.sharedMaterials.All(m=>m && m.shader &&
                (SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null || m.shader.isSupported))),"reconstructed materials");
            Check(scenery.Any(t=>t.GetComponentsInChildren<Collider>().Any(c=>c.enabled&&!c.isTrigger)),"district collision");
            // 记忆体数组还保留已移除补给站的配色槽。实际电脑也可由关卡编辑器单独放置。
            var terminals = Object.FindObjectsByType<MemoryTerminal>(FindObjectsSortMode.None)
                .Where(t => t.gameObject.scene == port.gameObject.scene).ToArray();
            Check(port.记忆体.Any(m => m && m.复活位置 && terminals.Contains(m)) &&
                terminals.All(m => m.屏幕 && m.屏幕.enabled && (!m.复活位置 || m.复活位置.gameObject.activeInHierarchy)),
                "memory terminals " + terminals.Length + " respawns " + terminals.Count(m => m.复活位置));
            var district=port.GetComponent<PortDistrict>();
            Check(district && Vector3.Distance(hero.transform.position,district.着陆点.position)<1.1f,"helipad");
            if(SystemInfo.graphicsDeviceType!=UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                var skyline=district.着陆点.position+Vector3.forward*410+Vector3.up*64;
                CaptureFrame("Arrival_First",skyline);
                for(int i=0;i<20;i++)yield return null;
                CaptureFrame("Arrival",skyline);
            }
            Check(port.开关.All(k=>!k.按钮.gameObject.activeSelf),"no early switches");
            if(!Application.isBatchMode)
            {
                foreach(var _ in Motion())yield return null;
                foreach(var _ in PierViews())yield return null;
                StreetReview();TestBoundaries();
            }
            var factory=district.工厂大门;
            Place(factory.transform.position+factory.transform.forward*2+Vector3.up*.1f);
            Check(!factory.TryOpen(hero),"工厂大门拒绝提前进入");
            foreach(var key in new[]{"FAC01","FAC02","FAC03"})
            {
                var room=port.遭遇.Single(r=>r.编号==key);
                var xz=room.触发区.中心.position;
                foreach(var _ in Encounter(key,new Vector3(xz.x,.17f,xz.z)))yield return null;
                var door=room.波次.GetComponent<PassageDoor>();
                Check(door.Opening&&!door.FullyOpen,key+" 滑动中");
                for(int i=0;i<55;i++)yield return null;
                var side=Object.FindObjectsByType<MonsterGate>(FindObjectsSortMode.None).Single(s=>!s.IsPrimary && s.主门==room.波次);
                Check(door.FullyOpen && side.GetComponent<PassageDoor>().FullyOpen,key+" 主次门");
                Chest(room.波次.Reward,key);
            }
            foreach(var _ in Boss("P1"))yield return null;
            VerifyDrops(1);
            for(int i=0;i<50;i++)yield return null;
            var shutter=Object.FindFirstObjectByType<PortFoundry>().内闸;
            Check(shutter.activeSelf && shutter.GetComponent<PassageDoor>().FullyOpen && shutter.transform.localPosition.y>4.8f,"P1 战时闸上滑");
            Chest(district.铸造场奖励,"P1");
            var stones=port.一次物件.Where(o=>o&&o.GetComponent<BreakableBarrier>()).Select(o=>o.GetComponent<BreakableBarrier>()).OrderBy(o=>o.name).ToArray();
            Check(stones.Length==3,"3 stones");
            Stone(stones[0]);
            foreach(var _ in Encounter("E1",new Vector3(-66,.08f,46)))yield return null;
            foreach(var _ in Switch("B1"))yield return null;
            foreach(var _ in Encounter("E2",new Vector3(-6,6.06f,51)))yield return null;
            foreach(var _ in Switch("R1"))yield return null;
            Stone(stones[1]);
            walkedGates.Add(port.遭遇.Single(e=>e.编号=="P2W").波次);
            Place(new Vector3(112,.05f,0));
            for(int i=0;i<12;i++)yield return null;
            var whale=Object.FindFirstObjectByType<Leviathan>();
            Check(whale && whale.Alive && port.甲板炮.All(g=>!g.enabled) &&
                port.船上核心.All(c=>!c.gameObject.activeSelf),"Leviathan replaces escorts");
            typeof(HypnosPort).GetMethod("DevShipAdvance",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(port,new object[]{true});
            for(int j=0;j<6;j++)yield return null;
            Check(Flag("P2W") && Flag("P2") && !whale,"Leviathan route clear");
            VerifyDrops(2);
            foreach(var _ in Encounter("E3",new Vector3(52,.1f,54)))yield return null;
            foreach(var _ in Encounter("E5",new Vector3(103,.09f,70)))yield return null;
            foreach(var _ in Encounter("E4",new Vector3(52,.1f,96)))yield return null;
            foreach(var _ in Switch("B2"))yield return null;
            Check(!district.路口.Active && !Flag("RD03"),"训练前中枢待机");
            foreach(var rd in Object.FindObjectsByType<RoadTraining>(FindObjectsSortMode.None).OrderBy(r=>r.编号))
                foreach(var _ in Training(rd))yield return null;
            Check(Flag("RD01")&&Flag("RD02")&&Flag("RD03"),"三段训练达成");
            foreach(var _ in Boss("P3"))yield return null;
            VerifyDrops(3);
            Chest(district.中枢奖励,"P3");
            Check(Flag("P1")&&Flag("P2")&&Flag("E5")&&Flag("B2"),"carry flags");
            foreach(var _ in Encounter("E6",new Vector3(-104,.08f,210)))yield return null;
            Stone(port.一次物件.Single(o=>o && o.activeInHierarchy && o.GetComponent<BreakableBarrier>()).GetComponent<BreakableBarrier>());
            foreach(var _ in Switch("R2"))yield return null;
            foreach(var _ in Encounter("E7",new Vector3(-101,.08f,254)))yield return null;
            foreach(var _ in Switch("B3"))yield return null;
            Place(new Vector3(2,.05f,290));
            for(int i=0;i<6;i++)yield return null;
            CaptureFrame("P4",port.塔门.position+Vector3.up*8);
            Place(port.塔门.position+Vector3.back*1.6f);
            for(int i=0;i<15;i++)yield return null;
            Check(Flag("P4"),"arrived");
            Check(walkedGates.SequenceEqual(listedGates),"主门定位顺序与实际通行路线一致（含外堤支线）");
            var hud=hero.GetComponent<HunterHUD>();
            var heard=(System.Collections.Generic.HashSet<string>)typeof(HunterHUD).GetField("heard",BindingFlags.Instance|BindingFlags.NonPublic).GetValue(hud);
            Check(new[]{"P1","P2","P3"}.All(key=>heard.Contains(key)),"Sonny first encounter keys");
            Check(port.开关.All(c=>heard.Contains("gate/"+c.编号)),"Sonny opens only");
            for(int i=0;i<660;i++)yield return null;
            Companion("end");
            foreach(var r in port.遭遇)if(r.编号!="P2W" && r.波次.Reward)Chest(r.波次.Reward,r.编号+" 回查");
            // 此处保留三个掉落点供逐段核对。自动上滑但需要信物的闸门仍须玩家亲自提交。
            foreach (var seal in port.闸门.Where(s => Flag(s.解除条件)))
            {
                var door = seal.防爆门.GetComponent<PassageDoor>();
                if (!door.NeedsTokens) continue;
                var box = door.GetComponent<BoxCollider>();
                var side = box.bounds.size.z < box.bounds.size.x ? Vector3.back : Vector3.left;
                var approach = box.bounds.center + side * (Vector3.Scale(box.bounds.extents, side).magnitude + 1f);
                approach.y = box.bounds.min.y + .05f;
                Place(approach);
                Check(!door.FullyOpen && !door.TryOpen(hero), "未拾取核心时防爆闸保持上锁");
                hero.pack.Add(Item.巴贝奇的工业核心, 1);
                Check(door.TryOpen(hero) && hero.pack.CountStorage(Item.巴贝奇的工业核心) == 1,
                    "提交工业核心后开启防爆闸并保留核心");
                for (int i = 0; i < 600 && !door.FullyOpen; i++) yield return null;
            }
            Check(port.闸门.Where(s=>Flag(s.解除条件)).All(s=>s.防爆门.activeSelf && s.防爆门.GetComponent<PassageDoor>().FullyOpen),"已解锁防爆闸保持激活且到位");
            PathTest("B",V(52,67),V(52,72),V(55,80),V(52,89),V(50.5f,105),V(50.5f,108),V(35,108),V(27,106),V(18,108),V(0,108),
                V(-14,108),V(-27,108),V(-43,108),V(-56,108),V(-56,131),V(-55,142),V(-44,142),V(-14,142),V(-1,142),V(-1,155),V(0,167),V(0,194));
            PathTest("A",district.着陆点.position,new(0,5.5f,-74),V(0,-64),V(0,-49),V(0,-34),V(2,-25),V(0,-15),V(0,0),V(-17,1.15f),V(-22,.2f),V(-25.5f,-.65f),V(-29,1.15f),V(-43,0),V(-49,0),V(-53,1.15f),V(-59,-1.6f),V(-67,-1.6f),V(-70,0),V(-79.65f,0));
            PathTest("north factory",V(-66,12),V(-66,36),V(-66,41));
            PathTest("waterfront",V(1,0),V(20,-1),V(33,0),V(43,0),V(46,5),V(59,5),V(65,0),V(82,0),V(100,0));
            PathTest("backstreet",V(52,14),V(52,19),V(49,26),V(52,36),V(52,47));
            PathTest("branch",V(60,52),V(76,52),V(99,52),V(104.5f,52),V(104.5f,66));
            PathTest("branch return",V(104.65f,92),V(104.65f,97),V(104.65f,108),V(96,108),V(63,108));

            PathTest("spillway",V(-104,222),V(-104,230),V(-104,242),V(-104,250));
            PathTest("C",V(0,210),V(-38,210),V(-56,210),V(-65,210),V(-75,205.5f),V(-85,209),V(-104,210));
            // 档案坡道两侧都有栏墙。上坡到 B3 台面前，再原路下坡从东侧通往引桥。
            PathTest("D",V(-104,262),V(-101,252),V(-93.5f,250),V(-93.5f,270.7f),V(-94.7f,270.7f),V(-93.5f,270.7f),V(-93.5f,250),V(-89.8f,250),V(-90,259),V(-85,262),V(-81,262),V(-71,266),V(-66,278),V(-69,290),V(-67,296),V(-60,300),V(-49,301),V(-31,301),V(-17,301),V(-10,295),V(0,294));
            PathTest("E",V(0,210),V(0,260),V(0,277),V(0,298),V(0,310));
        }
    }
}
#endif
