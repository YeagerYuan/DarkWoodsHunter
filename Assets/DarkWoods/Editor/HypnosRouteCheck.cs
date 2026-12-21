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
    public static class HypnosRouteCheck
    {
        const string Key="Hypnos.PlayQA",LogFile="Library/HypnosRouteCheck.txt",PathPort="Assets/DarkWoods/Game/Scenes/修普诺斯港.unity";
        static int frame,failed,passed;static double deadline;static IEnumerator script;
        static HypnosPort port;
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
        [MenuItem("黑暗森林/验证/模拟修普诺斯港战斗与往返")]
        public static void Run()
        {
            PortPlayReview.Prepare(PathPort);
            File.WriteAllText("Library/SonnyPlay.txt","");
            File.WriteAllText(LogFile,"Unity "+Application.unityVersion+"\n");
            
            
            SessionState.SetInt(Key,1);SessionState.SetInt(Key+".result",3);
            EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        static void Init(){EditorApplication.playModeStateChanged-=Mode;EditorApplication.playModeStateChanged+=Mode;}
        static void Mode(PlayModeStateChange state)
        {
            if(SessionState.GetInt(Key,0)!=1)return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                failed=0;passed=0;Time.captureDeltaTime=1f/30;Time.timeScale=1;
                deadline=EditorApplication.timeSinceStartup+230;
                frame=-1;script=Steps();Application.logMessageReceived+=Error;EditorApplication.update+=Tick;
            }
            if(state==PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseInt(Key);
                EditorApplication.update-=Tick;
                Application.logMessageReceived-=Error;
                PortPlayReview.Restore();Log("RESTORED "+scene+" dirty="+SceneManager.GetActiveScene().isDirty);
                Debug.Log("港区往返模拟已停止。检查结果见 "+LogFile);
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
            Place(pos);
            Check(room.触发区.Contains(hero.transform.position),key+" inside");
            for(int w=1;w<=g.TotalWaves;w++)
            {
                for(int i=0;i<100&&g.WavesStarted<w;i++)yield return null;
                for(int i=0;i<6;i++)yield return null;
                var alive=Object.FindObjectsByType<Monster>(FindObjectsSortMode.None).Where(m=>m.health>0).ToArray();
                var count=g.绑定的出生点.Sum(p=>p.怪物清单.Count(m=>m.所属波次==w));
                Check(g.WavesStarted==w&&alive.Length==count,key+" wave "+w+" alive "+alive.Length+" expected "+count);
                if(key=="P2W"&&w==3)CaptureFrame("P2",new Vector3(112,4,-24));
                if(key=="E1"&&w==1)CaptureFrame("E1",new Vector3(-65,1.4f,57));
                if(key=="E2"&&w==1)CaptureFrame("E2",new Vector3(-5,7.2f,42));
                if(key=="P2W")Check(port.甲板炮.Count(p=>p.enabled)==Math.Min(w,2),"ship emitters "+w);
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
            var d=port.战场.Single(v=>v.编号==key);
            Place(d.入口.中心.position-Vector3.up*.88f);
            for(int i=0;i<900&&scene!=d.场景;i++)yield return null;
            Check(scene==d.场景,key+" loaded");
            for(int i=0;i<45;i++)yield return null;
            if(key=="P1")
            {
                for(int i=0;i<210&&!hero.arena.Boss;i++)yield return null;
                Check(hero.arena.Boss,"Pillar");Companion("P1");
                CaptureFrame("P1",hero.arena.Boss.transform.position+Vector3.up*2);
                yield return null;
                Object.Destroy(hero.arena.Boss.gameObject);
            }
            else
            {
                var n=TrafficNexus.Instance;Check(n,"Nexus");
                Place(n.transform.position+new Vector3(56,.28f,4));for(int i=0;i<9;i++)yield return null;
                Place(n.transform.position+new Vector3(12,.28f,4));for(int i=0;i<36;i++)yield return null;
                Check(n.Active,"T20 triggered");Companion("P3");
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
                for(int f=0;f<900&&n.Active&&!n.Green;f++)yield return null;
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
            // HypnosTransit counts unscaled seconds. Even a fast editor must allow the victory hold to elapse.
            var returnDeadline=EditorApplication.timeSinceStartup+26;
            while(scene!=PathPort&&EditorApplication.timeSinceStartup<returnDeadline)yield return null;
            for(int i=0;i<45;i++)yield return null;
            port=Object.FindFirstObjectByType<HypnosPort>();
            Check(port&&Flag(key),key+" returned");Companion("port");
        }
        // Isolate the rig exercise on a removable stand. The port scene contains no permanent traffic hazards.
        static IEnumerable Motion()
        {
            var center=hero.transform.position;
            center.y=.025f;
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
            try{SonnyChecks.Check(stage,hero);Check(true,"Sonny "+stage);}
            catch(Exception e){failed++;Log("FAIL "+e);}
        }
        static IEnumerator Steps()
        {
            for(int i=0;i<60;i++)yield return null;
            port=Object.FindFirstObjectByType<HypnosPort>();
            Check(port&&hero&&hero.arena.UsesMonsterGates,"port boot");
            Log("freeMiB "+PortPlayReview.Available);
            Companion("start");
            var all=Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            var kit=all.Where(t=>t.GetComponent<MeshFilter>() && AssetDatabase.GetAssetPath(t.GetComponent<MeshFilter>().sharedMesh).EndsWith(".tidekit")).ToArray();
            Check(kit.Length>400,"Blender parts "+kit.Length);
            Check(kit.All(t=>t.sharedMaterials.All(m=>m&&m.shader&&m.shader.isSupported)&&t.sharedMaterials.Length==t.GetComponent<MeshFilter>().sharedMesh.subMeshCount),"mesh materials");
            var floors=all.Where(t=>t.name=="承重地坪").ToArray();
            Check(floors.Length==47&&floors.All(t=>t.enabled&&t.GetComponent<BoxCollider>()&&t.sharedMaterial.shader.name=="DarkWoods/Harbour/Tideworks"),"47 deck colliders and finishes");
            Check(port.开关.All(k=>!k.按钮.gameObject.activeSelf),"no early switches");
            foreach(var _ in Motion())yield return null;
            foreach(var _ in PierViews())yield return null;
            foreach(var _ in Boss("P1"))yield return null;
            var stones=port.一次物件.Where(o=>o&&o.GetComponent<BreakableBarrier>()).Select(o=>o.GetComponent<BreakableBarrier>()).OrderBy(o=>o.name).ToArray();
            Check(stones.Length==3,"3 stones");
            Stone(stones[0]);
            foreach(var _ in Encounter("E1",new Vector3(-66,.08f,46)))yield return null;
            foreach(var _ in Switch("B1"))yield return null;
            foreach(var _ in Encounter("E2",new Vector3(-6,6.06f,51)))yield return null;
            foreach(var _ in Switch("R1"))yield return null;
            Stone(stones[1]);
            foreach(var _ in Encounter("P2W",new Vector3(112,.05f,0)))yield return null;
            foreach(var b in port.船上核心)Stone(b);for(int j=0;j<6;j++)yield return null;
            Check(Flag("P2")&&port.甲板炮.All(g=>!g.enabled),"ship clear");
            foreach(var _ in Encounter("E3",new Vector3(52,.1f,54)))yield return null;
            foreach(var _ in Encounter("E5",new Vector3(103,.09f,70)))yield return null;
            foreach(var _ in Encounter("E4",new Vector3(52,.1f,96)))yield return null;
            foreach(var _ in Switch("B2"))yield return null;
            foreach(var _ in Boss("P3"))yield return null;
            Check(Flag("P1")&&Flag("P2")&&Flag("E5")&&Flag("B2"),"carry flags");
            foreach(var _ in Encounter("E6",new Vector3(-60,.08f,108)))yield return null;
            Stone(port.一次物件.Single(o=>o && o.activeInHierarchy && o.GetComponent<BreakableBarrier>()).GetComponent<BreakableBarrier>());
            foreach(var _ in Switch("R2"))yield return null;
            foreach(var _ in Encounter("E7",new Vector3(-57,.08f,152)))yield return null;
            foreach(var _ in Switch("B3"))yield return null;
            Place(new Vector3(2,.05f,149));
            for(int i=0;i<6;i++)yield return null;
            CaptureFrame("P4",port.塔门.position+Vector3.up*8);
            Place(port.塔门.position+Vector3.back*1.6f);
            for(int i=0;i<15;i++)yield return null;
            Check(Flag("P4"),"arrived");Companion("end");
        }
    }
}
#endif