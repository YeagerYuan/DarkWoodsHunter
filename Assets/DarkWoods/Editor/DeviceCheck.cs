using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace DarkWoods.EditorTools
{
    // Only runs in a batch session. No scene writes, no saved changes to gameplay assets.
    public static partial class DeviceCheck
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        const string Key = "DarkWoods.DeviceCheck";
        static IEnumerator steps;
        static int frame, errors;
        static double deadline;
        static Hunter Hero => Hunter.Current;

        public static void Port() => Start("修普诺斯港");
        public static void Cards()
        {
            if (!Application.isBatchMode || Application.companyName != "IsolatedTravelQA")
                throw new System.InvalidOperationException("请在隔离存档的静音副本中运行");
            SessionState.SetBool(Key+".Cards",true);
            Start("修普诺斯港");
        }
        public static void Sea() => Start("利维坦");

        public static void Storm()
        {
            if(!Application.isBatchMode)return;
            SessionState.SetBool(Key+".Storm",true);
            Start("修普诺斯港");
        }

        static void Start(string scene)
        {
            if (!Application.isBatchMode) return;
            SessionState.SetString(Key, scene);
            EditorSceneManager.playModeStartScene =
                AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/DarkWoods/Game/Scenes/" + scene + ".unity");
            DebugPlay.Enable();
            EditorApplication.delayCall += EditorApplication.EnterPlaymode;
        }

        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                string scene = SessionState.GetString(Key, "");
                if (state != PlayModeStateChange.EnteredPlayMode || scene.Length == 0) return;
                SessionState.EraseString(Key);
                Time.captureDeltaTime = 1f / 30;
                deadline = EditorApplication.timeSinceStartup + 180;
                Application.logMessageReceived += (msg, stack, type) =>
                {
                    if (type == LogType.Exception || type == LogType.Error) errors++;
                };
                steps = SessionState.GetBool(Key+".Cards", false) ? CardsTest() : scene == "利维坦" ? Pods() : SessionState.GetBool(Key+".Storm",false) ? StormCheck() : Terminals();
                SessionState.EraseBool(Key+".Storm");
                EditorApplication.update += Tick;
            };
        }

        static void Tick()
        {
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new Exception("timeout");
                if (Time.frameCount == frame || Time.frameCount < 35) return;
                frame = Time.frameCount;
                if (steps.MoveNext()) return;
                Check(errors == 0, "no runtime errors");
                Debug.Log("DEVICE COMPLETE");
                EditorApplication.Exit(0);
            }
            catch (Exception e) { Debug.LogError("DEVICE FAIL " + e); EditorApplication.Exit(1); }
        }

        static void Check(bool condition, string text)
        {
            if (!condition) throw new Exception(text);
            Debug.Log("DEVICE PASS " + text);
        }

        static void Shot(string title, Transform item, Vector3 from, Vector3 to, float fov)
        {
            var camera = new GameObject("设备观察机位").AddComponent<Camera>();
            camera.CopyFrom(Hero.eye);
            camera.enabled = false;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing =
                Hero.eye.GetUniversalAdditionalCameraData().renderPostProcessing;
            camera.nearClipPlane = .025f;
            camera.fieldOfView = fov;
            camera.transform.position = item.position + item.rotation * from;
            camera.transform.LookAt(item.position + item.rotation * to);
            LeviathanCheck.CaptureFrame(camera, "QA122603/" + title);
            Object.Destroy(camera.gameObject);
        }

        static void Move(Vector3 point)
        {
            var c = Hero.GetComponent<CharacterController>();
            c.enabled = false;
            Hero.transform.position = point;
            c.enabled = true;
            Physics.SyncTransforms();
        }

        static IEnumerator Terminals()
        {
            var dev = Hero.GetComponent<DevDebugController>();
            Check(dev.TestAtTerminal(1, new BossTestLoadout {health=42}), "arrive at ship checkpoint");
            for (int i=0; i<5; i++) yield return null;
            var t = (MemoryTerminal)typeof(MemoryTerminal).GetMethod("Nearby", BindingFlags.NonPublic|BindingFlags.Static)
                .Invoke(null,new object[]{Hero});
            Check(t && t.屏幕 && t.屏幕.name=="Phosphor", "interaction uses CRT");
            var printer = (Component)typeof(MemoryTerminal).GetProperty("Printer", Private).GetValue(t);
            var rig = printer.GetComponentInChildren<DeviceRig>(true);
            var hatch = rig.transform.Find("Hatch");
            var molecule = rig.transform.Find("Helix");
            Check(!printer.GetComponentInChildren<Collider>(true), "clear player capsule");
            Check(Object.FindObjectsByType<MemoryTerminal>(FindObjectsSortMode.None).All(
                term=>term.GetComponentsInChildren<DeviceRig>(true).Length==1), "one model per station");
            Move(printer.transform.TransformPoint(-3.4f,.15f,1.7f));
            for (int i=0; i<5; i++) yield return null;
            var pose = new Pose(t.transform.position, t.transform.rotation);
            var guide = t.transform.Find("记忆体 · 数据流");
            Check(guide && guide.GetComponent<Renderer>().enabled, "yellow stream visible before upload");
            Check(!ShaderUtil.ShaderHasError(Resources.Load<Shader>("MemorySignal")), "guide shader");
            void Compare(string state) => Shot("Signal_" + state, t.transform, new(-.65f,1.65f,5.2f),new(-2.15f,1.23f,0),39);
            Compare("before");
            var stream = guide.GetComponent<Renderer>().sharedMaterial;
            Vector3 start = stream.GetVector("_Origin");
            var saved = Hero.transform.position;
            Move(saved + t.transform.right * .7f);
            for (int j = 0; j < 3; ++j) yield return null;
            Check(guide.GetComponent<Renderer>().enabled && (Vector3)stream.GetVector("_Origin") == start &&
                Vector3.Distance(start, t.屏幕.bounds.center) > 1, "stationary guidance while moving");
            Move(saved);
            void CRT(string name) => Shot("CRT_"+name,t.transform,new(-.85f,1.24f,.97f),new(0,.68f,0),63);
            void Printer(string name) => Shot("Printer_"+name,printer.transform,new(-.71f,1.66f,4.32f),new(.16f,1.28f,0),43);
            CRT("idle");
            Printer("idle");
            Shot("Station",printer.transform,new(2.1f,2.3f,4.3f),new(-.55f,1.23f,0),43);
            Check(molecule.gameObject.activeInHierarchy && Quaternion.Angle(hatch.localRotation,Quaternion.identity)<.5f,"idle closed");
            typeof(MemoryTerminal).GetMethod("Upload",Private).Invoke(t,new object[]{Hero});
            Check(t.Uploaded && Hero.health==Hero.balance.生命上限, "upload and heal immediately");
            for (int i=0; i<16; i++) yield return null;
            CRT("scan");
            for (int i=0; i<30; i++) yield return null;
            CRT("done");
            Compare("after");
            var glow = t.屏幕.transform.parent.Find("记忆体 · 屏幕辉光");
            Check(!guide.GetComponent<Renderer>().enabled && t.GetComponentInChildren<Light>() &&
                t.屏幕.HasPropertyBlock() && glow && glow.GetComponent<MeshFilter>().sharedMesh,
                "stream closed, case and CRT lit");
            Shot("CRT_screen",t.transform,new(-.21f,1.27f,.74f),new(0,1.115f,0),46);
            Check(t.屏幕.transform.parent.Find("Write").localScale.x>.99f,"backup complete");
            Hero.Kill();
            bool seen=false;
            while(Hero.Frozen || Hero.health<=0)
            {
                float a=Quaternion.Angle(hatch.localRotation,Quaternion.identity);
                if (!seen && a>20 && a<102)
                {
                    Printer("opening");
                    seen=true;
                }
                yield return null;
            }
            Check(Hero.health>0 && !Hero.Frozen && Quaternion.Angle(hatch.localRotation,Quaternion.identity)>110,"open before control");
            Printer("open");
            LeviathanCheck.CaptureFrame(Hero.eye,"QA122603/Printer_inside");
            for (int i=0; i<38; i++) yield return null;
            Check(!molecule.gameObject.activeSelf && Quaternion.Angle(hatch.localRotation,Quaternion.identity)>110,"open while occupied");
            Move(printer.transform.TransformPoint(-2.5f,.15f,-.56f));
            for (int i=0; i<18; i++) yield return null;
            Printer("closing");
            for (int i=0; i<25; i++) yield return null;
            Printer("closed");
            Check(molecule.gameObject.activeInHierarchy && Quaternion.Angle(hatch.localRotation,Quaternion.identity)<.5f,"closed after leaving");
            Check(t.transform.position == pose.position && t.transform.rotation == pose.rotation, "console stable through death");
            foreach (var run in new[] { Placement(), Supplies(), Breaks() })
                while (run.MoveNext()) yield return run.Current;
        }

        // 普通截图会先截断 HDR 异常值。反射命中时检查泛光之前的画面。
        static void CheckWhaleHdr(Camera cam)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            const int width=960, height=540;
            var cameraData=cam.GetUniversalAdditionalCameraData();
            bool post=cameraData.renderPostProcessing;
            var previous=cam.targetTexture;
            var active=RenderTexture.active;
            var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGBFloat,RenderTextureReadWrite.Linear);
            var frameData=new Texture2D(width,height,TextureFormat.RGBAFloat,false,true);
            try
            {
                cameraData.renderPostProcessing=false;
                cam.targetTexture=target;
                cam.Render();
                RenderTexture.active=target;
                frameData.ReadPixels(new Rect(0,0,width,height),0,0,false);
                int invalid=0;
                foreach(var c in frameData.GetRawTextureData<Color>())
                    if(!float.IsFinite(c.r) || !float.IsFinite(c.g) || !float.IsFinite(c.b))invalid++;
                Check(invalid==0,$"whale reflection HDR, non-finite pixels={invalid}");
            }
            finally
            {
                cam.targetTexture=previous;
                cameraData.renderPostProcessing=post;
                RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(frameData);
            }
        }

        static IEnumerator StormCheck()
        {
            var dev=Hero.GetComponent<DevDebugController>();
            Check(dev.TestAtTerminal(1,new BossTestLoadout{health=5000,phase=3}),"port test entry");
            for(int i=0;i<12;i++)yield return null;
            var deck=Object.FindFirstObjectByType<LeviathanDeck>();
            Check(deck && deck.mainDeck && deck.mainDeck.enabled &&
                Object.FindObjectsByType<BoxCollider>(FindObjectsSortMode.None).Count(x=>x.name=="主甲板")==1,"one active synchronized deck");
            var source=deck.transform.parent.Find("实景 · 港区原件");
            Check(source && !source.gameObject.activeSelf && source.Find("主甲板").GetComponent<MeshRenderer>().sharedMaterial==
                  deck.mainDeck.GetComponent<MeshRenderer>().sharedMaterial,"port hull material preserved");
            var supplies=deck.GetComponentsInChildren<ArenaObject>();
            var template=Resources.Load<LeviathanDeck>(LeviathanDeck.ResourceName);
            // 甲板物资由独立关手动布设，空甲板也要与作者保存的配置一致。
            Check(template && supplies.Length==template.GetComponentsInChildren<ArenaObject>().Length &&
                supplies.All(x=>Hero.arena.objects.Contains(x)),"synchronized supplies registered");
            var ship=deck.transform.GetComponentsInChildren<Transform>().Single(t=>t.name=="港区运输船");
            Check(ship.Find("主甲板").GetComponent<MeshRenderer>().enabled &&
                ship.Find("主甲板").GetComponent<MeshRenderer>().sharedMaterial==source.Find("主甲板").GetComponent<MeshRenderer>().sharedMaterial &&
                !deck.mainDeck.GetComponent<MeshRenderer>().enabled,"port visuals and synchronized deck");
            var precise=ship.Find("碰撞/船体与管堆");
            var hits=ship.GetComponentsInChildren<Collider>(true);
            Check(precise && hits.Length==source.Find("碰撞/船体与管堆").GetComponentsInChildren<MeshCollider>(true).Length &&
                hits.Length>0 && hits.All(c=>c is MeshCollider m && m.sharedMesh && m.enabled && c.transform.IsChildOf(precise)) &&
                !deck.GetComponentsInChildren<BoxCollider>().Any(c=>c.name=="管堆碰撞" && c.enabled),
                "one set of fitted ship colliders, no coarse pipe proxies");
            var sky=RenderSettings.skybox;
            var fog=RenderSettings.fogColor;
            var sun=RenderSettings.sun;
            var sunAngle=sun?sun.transform.rotation:Quaternion.identity;
            var sunPower=sun?sun.intensity:0;
            bool ClearWeather()=>RenderSettings.skybox==sky && RenderSettings.fogColor==fog &&
                (!sun || (Quaternion.Angle(sunAngle,sun.transform.rotation)<.01f && Mathf.Approximately(sun.intensity,sunPower)));
            Hero.eye.farClipPlane=280;
            float range=Hero.eye.farClipPlane;
            var cam=Hero.eye;
            Check(!GameObject.Find("利维坦 · 海上风暴"),"no weather on gangway");
            Move(new Vector3(111,.13f,1));
            for(int i=0;i<10;i++)yield return null;
            var w=Object.FindFirstObjectByType<Leviathan>();
            Check(w && w.PhaseIndex==2 && w.CurrentPhase.跨船跃击 && w.配置==LeviathanEditor.Shared,"phase three direct from port test");
            // 首次登船有入场演出，等镜头归还再驱动测试阶段，以免中断异步建模和风暴过渡。
            while(w.State==Leviathan.Stage.入场)yield return null;
            Check(w.PhaseIndex==2 && w.transform.Find("独眼鲸") && w.transform.Find("利维坦 · 海上风暴"),"arrival finished on requested phase");
            Hero.enabled=false;
            Hero.GetComponent<CharacterController>().enabled=false;
            Hero.transform.position=w.transform.TransformPoint(-4,.12f,1);
            Hero.health=10000;
            Hero.guard=false;
            w.配置=Object.Instantiate(w.配置);
            object Call(string key,params object[] values)=>typeof(Leviathan).GetMethod(key,Private).Invoke(w,values);
            T Read<T>(string name)=>(T)typeof(Leviathan).GetField(name,Private).GetValue(w);
            void Set(string name,object value)=>typeof(Leviathan).GetField(name,Private).SetValue(w,value);
            Call("BeginPhase",0);
            var c=w.CurrentPhase;
            c.入场等待=90;
            c.预警线最大纵向偏移=0;
            c.激光预警=.4f;
            c.激光持续=8;
            c.上浮时间=3;
            c.蓝光数量=0;
            c.水柱覆盖率=0;
            c.激光伤害=10;
            c.反射体力门槛=60;
            for(int i=0;i<55;i++)yield return null;
            Check(RenderSettings.skybox!=sky && RenderSettings.fogColor!=fog && cam.farClipPlane>range,"storm and camera after entry");
            Call("MarkDeck");
            Check(w.State==Leviathan.Stage.浮出 && Read<List<GameObject>>("marks").Count==0,"zero skips all water waves");
            Call("Launch");
            var eye=Read<GameObject>("eye").transform;
            void View(string name,Vector3 from,Vector3 look)
            {
                cam.transform.position=w.transform.TransformPoint(from);
                cam.transform.LookAt(w.transform.TransformPoint(look));
                LeviathanCheck.CaptureFrame(cam,name,1344,756);
            }
            while(w.State==Leviathan.Stage.上浮)yield return null;
            while(Read<float>("left")>.13f)yield return null;
            View("StormTower",new(-11,1.68f,-5),new(29,7,27));
            View("StormDeck",new(-10,1.68f,-2.5f),new(32,6,4));
            View("StormCrane",new(-13.7f,1.68f,-15),new(34,6,8));
            View("StormPort",new(-13.8f,1.68f,-20),new(30,4,13));
            View("StormWake",new(-14.5f,1.68f,-5.5f),new(34,4,18));
            View("StormPier",new(-12,1.68f,0),new(34,6,-11));
            View("StormSky",new(-10,1.68f,-2.5f),new(32,23,-2));
            View("StormBow",new(-3,1.73f,13),new(34,9,-8));
            while(w.State==Leviathan.Stage.预警)yield return null;
            View("StormBeam",new(-3,1.68f,13),new(34,11,0));
            View("StormInside",new(-4,1.68f,1),new(34,11,0));
            Check(w.State==Leviathan.Stage.激光,"port laser");
            Hero.guard=true;Hero.slot=1;
            cam.transform.LookAt(eye);
            float max=Hero.balance.体力上限;
            foreach(float pct in new[]{59f,60f,61f})
            {
                Hero.stamina=max*pct/100;
                float before=Hero.health, shield=w.Shield;
                Set("nextHit",0f);
                Call("TickLaser",.12f);
                Check(pct<=60 ? Hero.health<before && w.Shield==shield : Hero.health==before && w.Shield<shield,
                    "threshold "+pct+"% hp="+Hero.health+" shield="+w.Shield);
            }
            CheckWhaleHdr(cam);
            var battle=(VisualElement)typeof(HunterHUD).GetField("battle",Private).GetValue(Hero.GetComponent<HunterHUD>());
            for(int i=0;i<6;i++)yield return null;
            var bar=battle.Q("bossShieldBar");
            Check(bar!=null && battle.Q("bossShieldWrap").resolvedStyle.display!=DisplayStyle.None && bar.style.width.value.value>0 && bar.style.width.value.value<100 &&
                bar.parent.worldBound.yMin>=battle.Q("bossLife").parent.worldBound.yMax-.5f,"separate lower shield bar");
            Hero.guard=false;
            Call("BeginPhase",2);
            c=w.CurrentPhase;
            c.激光预警=.3f;
            c.上浮时间=1;
            c.激光持续=5;
            Call("Launch");
            while(w.State==Leviathan.Stage.上浮 || w.State==Leviathan.Stage.预警)yield return null;
            while(w.State==Leviathan.Stage.激光 && Read<float>("left")>c.激光持续*.5f)yield return null;
            Check(w.State==Leviathan.Stage.激光 && Mathf.Abs(eye.parent.localPosition.x)<6,
                $"crossing in port {w.State} x={eye.parent.localPosition.x:F2} left={Read<float>("left"):F2}");
            View("StormCross",new(0,1.68f,0),eye.parent.localPosition);
            Move(w.transform.TransformPoint(-35,.15f,1));
            for(int i=0;i<3;i++)yield return null;
            Check(ClearWeather() && Mathf.Approximately(cam.farClipPlane,range),"restore outside battle area");
            Move(w.transform.TransformPoint(-2,.15f,1));
            for(int i=0;i<10;i++)yield return null;
            Check(RenderSettings.skybox!=sky && cam.farClipPlane>range,"storm on return");
            Call("BeginPhase",0);
            c=w.CurrentPhase;
            c.浮标总数=2;
            c.蓝光数量=0;
            c.浮出时间=.2f;
            Call("Surface");
            while(w.State==Leviathan.Stage.浮出)yield return null;
            var pods=Read<Dictionary<Collider,float>>("buoys");
            var west=pods.Keys.Single(p=>p.transform.localPosition.x<0);
            west.transform.localPosition=new Vector3(-27,7,9);
            cam.transform.position=w.transform.TransformPoint(-14,1.68f,9);
            cam.transform.LookAt(west.transform);
            Physics.SyncTransforms();
            var wall=GameObject.Find("首领战 · 封锁来路").GetComponent<Collider>();
            Check(wall.enabled && wall.Raycast(new Ray(cam.transform.position,cam.transform.forward),out _,20),"physical west boundary in shot path");
            Hero.slot=0;
            typeof(Hunter).GetMethod("CastWeaponRay",Private).Invoke(Hero,new object[]{false,Hero.Weapon,20f});
            Check(!west.enabled && pods.Count==1 && Read<List<Monster>>("hatchlings").Count==1,"west pod hit across closed boundary");
            Call("BeginPhase",0);
            var bounds=(Rect)Call("WaterBounds");
            Check(Mathf.Abs(bounds.yMin+26.6f)<.05f && Mathf.Abs(bounds.yMax-34.1f)<.05f,
                "open weather deck "+bounds);
            c.水柱覆盖率=100;
            c.水柱半径=.1f;
            c.水柱伤害=0;
            c.水柱预警=.5f;
            c.水柱持续=.6f;
            c.水柱波数=1;
            Call("MarkDeck");
            var rings=Read<List<GameObject>>("marks");
            Check(rings.Count>100 && rings.All(x=>x.transform.localPosition.z>=bounds.yMin-.01f),
                $"full deck {rings.Count} circles outside stern");
            while(w.State==Leviathan.Stage.水圈)yield return null;
            Check(w.State==Leviathan.Stage.喷发,"full coverage erupts");
            while(w.State==Leviathan.Stage.喷发)yield return null;
            Check(rings.Count==0,"full wave clears");
            w.gameObject.SetActive(false);
            yield return null;
            Check(ClearWeather() && Mathf.Approximately(cam.farClipPlane,range),"restore port and camera on exit");
        }

        static IEnumerator Pods()
        {
            var w = Object.FindFirstObjectByType<Leviathan>();
            Hero.enabled=false;
            Hero.GetComponent<CharacterController>().enabled=false;
            Hero.health=10000;
            Hero.transform.position=w.transform.TransformPoint(0,.12f,0);
            w.配置=Object.Instantiate(w.配置);
            var phase=w.配置.阶段[0];
            phase.浮标总数=30;
            phase.蓝光数量=6;
            phase.拦截时间=3;
            phase.浮出时间=.5f;
            UnityEngine.Random.InitState(122603);
            object Call(string key, params object[] values) => typeof(Leviathan).GetMethod(key,Private).Invoke(w,values);
            Call("BeginPhase",0);
            Call("Surface");
            while(w.State!=Leviathan.Stage.拦截)yield return null;
            var buoys=(Dictionary<Collider,float>)typeof(Leviathan).GetField("buoys",Private).GetValue(w);
            var b=buoys.Where(x=>x.Value>0).OrderByDescending(x=>x.Key.transform.position.y).Select(x=>x.Key).ToArray();
            var white=buoys.First(x=>x.Value==0).Key;
            DeviceRig Rig(Collider c)=>c.GetComponentInChildren<DeviceRig>();
            Check(b.Length==6 && buoys.Count==30 && buoys.All(x=>Rig(x.Key)), "30 pods, 6 targets");
            Check(Rig(b[0]).GetComponentInChildren<MeshFilter>().sharedMesh==Rig(white).GetComponentInChildren<MeshFilter>().sharedMesh,
                "two finishes share mesh");
            var units=(List<Monster>)typeof(Leviathan).GetField("hatchlings",Private).GetValue(w);
            var mistakes=buoys.Where(x=>x.Value==0 && x.Key!=white).Take(2).Select(x=>x.Key).ToArray();
            Check(!(bool)Call("Strike",white,2,99f) && white.enabled && !(bool)Call("Strike",b[0],0,99f),"ignore blade and wrong color");
            for(int gun=0;gun<=1;gun++)
            {
                var target=mistakes[gun];
                Call("Strike",target,gun,99f);
                Call("Strike",target,1-gun,99f);
                Check(!target.enabled && !buoys.ContainsKey(target) && units.Count==gun+1 &&
                    target.GetComponentInChildren<LineRenderer>() && units[gun].data.种类==phase.孵化怪物.种类,"one immediate penalty per white pod, gun "+gun);
            }
            void Close(string title, Collider c) => Shot(title,Rig(c).transform,new(0,1.23f,5),Vector3.zero,35);
            Close("Pod_blue",b[0]);
            Close("Pod_white",white);
            Shot("Pod_deck",w.transform,new(2,1.58f,0),new(27,6,0),48);
            Shot("Pod_line",w.transform,new(7,3.2f,-7),new(26,7,2),46);
            Check((bool)Call("Strike",b[1],1,99f),"blue gun breaks pod");
            var bank=BlastSettings.Load();
            bool Matches(DeathBlast fx, BlastSettings.Style style)
            {
                if(!fx || fx.GetComponent<MeshRenderer>().sharedMaterial!=DeathBlast.Surface(bank,style))return false;
                var audio=fx.GetComponent<AudioSource>();
                return bank.音量<=0 ? !audio : audio && audio.clip==bank.sounds[(int)style];
            }
            var pod = GameObject.Find("残骸 · Pod");
            Check(pod && pod.transform.childCount == 8 && !Object.FindFirstObjectByType<DeathBlast>(), "eight pod pieces without old blast");
            for(int i=0;i<4;i++)yield return null;
            Shot("Pod_blast",pod.transform,new(0,2,-6),Vector3.zero,48);
            for(int i=0;i<64;i++)yield return null;
            Check(!mistakes[0] && !mistakes[1],"opened whites sink");
            Close("Pod_unlock",b[0]);
            for(int i=0;i<16;i++)yield return null;
            Close("Pod_open",b[0]);
            Check(Rig(b[0]).transform.Find("Petal0").localRotation!=Quaternion.identity &&
                  Rig(white).transform.Find("Petal0").localRotation==Quaternion.identity,"only live pods open");
            float whiteHeight=white.transform.position.y;
            while(w.State==Leviathan.Stage.拦截)yield return null;
            for(int i=0;i<12;i++)yield return null;
            Check(white && !white.enabled && white.transform.position.y<whiteHeight && white.gameObject.activeInHierarchy,"untouched white sinks visibly without collider");
            for(int i=0;i<30;i++)yield return null;
            Check(!white && units.Count==7 && !Object.FindFirstObjectByType<DeathBlast>(), "hatching does not count as death");
            typeof(Monster).GetMethod("ApplyHealthDamage",Private).Invoke(units[0],new object[]{100000f,false});
            var ray = GameObject.Find("残骸 · Ray");
            Check(ray && ray.transform.childCount==4 && !Object.FindFirstObjectByType<DeathBlast>(), "hatchling loses fins without old blast");
            typeof(DeathBlast).GetMethod("Play",BindingFlags.NonPublic|BindingFlags.Static)
                .Invoke(null,new object[]{ray.transform.position,true,1f});
            var blast=Object.FindFirstObjectByType<DeathBlast>();
            Check(Matches(blast,bank.孵化仓),"missing model fallback");
            Check(bank.sounds.Length==10 && bank.sheets.Length==10 && bank.sounds.Distinct().Count()==10 &&
                bank.sheets.Distinct().Count()==10 && bank.sounds.All(c=>c && c.samples>100) && bank.sheets.All(t=>t), "10 distinct audio and visual assets");
            var block=new MaterialPropertyBlock();
            blast.enabled=false;
            var mr=blast.GetComponent<MeshRenderer>();
            for(int i=0;i<10;i++)
            {
                mr.sharedMaterial=DeathBlast.Surface(bank,(BlastSettings.Style)i);
                block.SetFloat("_Phase",.21f);
                mr.SetPropertyBlock(block);
                Shot("Blast"+(i+1).ToString("00"),blast.transform,new(0,2,-6),Vector3.zero,46);
            }
            Check(!ShaderUtil.ShaderHasError(bank.shader),"explosion shader");

            // Exercise the lethal damage branch before Start, without AI or a change to the encounter.
            DeathBlast[] ActiveBursts()=>Object.FindObjectsByType<DeathBlast>(FindObjectsSortMode.None)
                .Where(x=>x.enabled).ToArray();
            void Lethal(Family family, bool dummy=false)
            {
                var sample=new GameObject("击破测试").AddComponent<Monster>();
                sample.data=ScriptableObject.CreateInstance<MonsterData>();
                sample.data.种类=family;
                sample.health=1;
                sample.dummy=dummy;
                typeof(Monster).GetMethod("ApplyHealthDamage",Private).Invoke(sample,new object[]{2f,false});
                Object.Destroy(sample.data);
            }
            Lethal(Family.工蜂,true);
            Check(ActiveBursts().Length==0, "skip training dummy");
            Lethal(Family.蜂王);
            Lethal(Family.叹息之柱);
            Lethal(Family.叹息之塔);
            Check(ActiveBursts().Length==0, "preserve boss effects");
            Lethal(Family.叹息之石);
            var stone=ActiveBursts().Single();
            Check(Matches(stone,bank.普通怪),"lament stone counts as ordinary");
            var car=new GameObject("车辆击破测试").AddComponent<TrafficCarMonster>();
            Check(!car.Hit(1,500,Vector3.zero) && car.Hit(0,500,Vector3.zero) &&
                car.Dead && car.GetComponent<Rigidbody>() && !car.Hit(0,500,Vector3.zero) &&
                Matches(ActiveBursts().Single(x=>x!=stone),bank.普通怪),"car color, one blast and wreck");
            Object.Destroy(car.gameObject);
            yield return null;
        }
    }
}
