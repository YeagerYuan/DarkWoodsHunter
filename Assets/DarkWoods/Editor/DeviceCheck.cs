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

namespace DarkWoods.EditorTools
{
    // Only runs in a batch session. No scene writes, no saved changes to gameplay assets.
    public static class DeviceCheck
    {
        const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        const string Key = "DarkWoods.DeviceCheck";
        static IEnumerator steps;
        static int frame, errors;
        static double deadline;
        static Hunter Hero => Hunter.Current;

        public static void Port() => Start("修普诺斯港");
        public static void Sea() => Start("利维坦");

        static void Start(string scene)
        {
            if (!Application.isBatchMode) return;
            SessionState.SetString(Key, scene);
            EditorSceneManager.playModeStartScene =
                AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/DarkWoods/Game/Scenes/" + scene + ".unity");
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
                steps = scene == "利维坦" ? Pods() : Terminals();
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
            Move(printer.transform.TransformPoint(-2.5f,.15f,-.56f));
            for (int i=0; i<5; i++) yield return null;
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
            Check(!(bool)Call("Strike",white,1,99f) && !(bool)Call("Strike",b[0],0,99f),"ignore decoy and wrong color");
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
            var blast=Object.FindFirstObjectByType<DeathBlast>();
            Check(Matches(blast,bank.孵化仓),"pod blast selection");
            for(int i=0;i<4;i++)yield return null;
            Shot("Pod_blast",blast.transform,new(0,2,-9),Vector3.zero,48);
            for(int i=0;i<64;i++)yield return null;
            Close("Pod_unlock",b[0]);
            for(int i=0;i<16;i++)yield return null;
            Close("Pod_open",b[0]);
            Check(Rig(b[0]).transform.Find("Petal0").localRotation!=Quaternion.identity &&
                  Rig(white).transform.Find("Petal0").localRotation==Quaternion.identity,"only live pods open");
            while(w.State==Leviathan.Stage.拦截)yield return null;
            yield return null;
            var units=(List<Monster>)typeof(Leviathan).GetField("hatchlings",Private).GetValue(w);
            Check(units.Count==5 && !Object.FindFirstObjectByType<DeathBlast>(), "hatching does not count as death");
            typeof(Monster).GetMethod("ApplyHealthDamage",Private).Invoke(units[0],new object[]{100000f});
            blast=Object.FindFirstObjectByType<DeathBlast>();
            Check(Matches(blast,bank.普通怪),"ordinary enemy blast selection");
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
                typeof(Monster).GetMethod("ApplyHealthDamage",Private).Invoke(sample,new object[]{2f});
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
