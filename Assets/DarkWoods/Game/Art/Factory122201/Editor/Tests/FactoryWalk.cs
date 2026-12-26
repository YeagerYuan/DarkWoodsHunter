using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.LowLevel;
using UnityEditor;
using UnityEditor.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkWoods
{
    // 仅供独立工作树 -batchmode -executeMethod DarkWoods.FactoryWalk.Run，勿加 -quit。
    public static class FactoryWalk
    {
        const string KeyName="FactoryWalk.active", Output="Library/FactoryWalk/",
            Copy=Factory122201.Folder+"Editor/Tests/FactoryWalk.unity";
        static Hunter H=>Hunter.Current;
        static Vector3 Pos=>H.transform.position;
        static Keyboard keyboard;
        static InputSettings.EditorInputBehaviorInPlayMode oldFocus;
        static InputSettings.UpdateMode oldMode;
        static InputSettings.BackgroundBehavior oldBackground;
        static PlayerLoopSystem previous;
        // Input in an EditorApplication callback can land in the editor device state buffer.
        // Pump the virtual keyboard from the player loop, immediately before the game's Update.
        static void InstallPlayerTick()
        {
            previous=PlayerLoop.GetCurrentPlayerLoop();
            var loop=PlayerLoop.GetCurrentPlayerLoop();
            int i=Array.FindIndex(loop.subSystemList,part=>part.type==typeof(UnityEngine.PlayerLoop.Update));
            if(i<0)throw new InvalidOperationException("找不到玩家更新阶段");
            var update=loop.subSystemList[i];
            var list=update.subSystemList.ToList();
            list.Insert(0,new PlayerLoopSystem{type=typeof(FactoryWalk),updateDelegate=Tick});
            update.subSystemList=list.ToArray();
            loop.subSystemList[i]=update;
            PlayerLoop.SetPlayerLoop(loop);
        }
        static IEnumerator steps;
        static double timeout;
        static int last, faults;
        static void Log(string msg)=>File.AppendAllText(Output+"walk.txt",msg+"\n");
        static void Check(bool ok,string msg)
        {
            if(!ok){Log("FAIL "+msg+" @ "+Pos);faults++;return;}
            Log("PASS "+msg);
        }

        public static void Run()
        {
            SessionState.SetInt(KeyName+".code",1);
            if(!Application.isBatchMode || File.Exists(Copy))throw new Exception("仅限独立测试，测试副本不可已存在");
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output+"walk.txt","FactoryWalk\n");
            if(!AssetDatabase.CopyAsset("Assets/DarkWoods/Game/Scenes/修普诺斯港.unity",Copy))
                throw new Exception("未能复制测试场景");
            var scene=EditorSceneManager.OpenScene(Copy);
            var port=Object.FindFirstObjectByType<HypnosPort>();
            foreach(var t in port.transform.root.GetComponentsInChildren<Transform>(true))
            {
                string n=t.name;
                var p=t.position;
                if(n.StartsWith("02a ") || n.Contains("斜街 · 焦炭巷") ||
                   n=="沿街楼壳 · 85" || n=="沿街楼壳 · 87" ||
                   (p.x< -16 && p.x> -50 && Mathf.Abs(p.z)<13 &&
                    (n.StartsWith("坍落楼板") || n.StartsWith("路边补给"))) ||
                   (p.x< -49 && p.x> -55 && Mathf.Abs(p.z)<16 &&
                    (n=="E · 挡墙" || n=="抗震支座" || n=="分区漆线" || n.StartsWith("海堤 ·") ||
                    n.StartsWith("检修吊灯") || n.StartsWith("承托座"))) ||
                   (n.StartsWith("检修缝") && (p.x==-50 || p.x==-16) && p.z==0))
                    t.gameObject.SetActive(false);
            }
            Factory122201.Place(port,false);
            Factory122201.Place(port,false);
            if(port.遭遇.Count(r=>Factory122201.Keys.Contains(r.编号))!=3)throw new Exception("重复接入");
            if(scene.path!=Copy || !EditorSceneManager.SaveScene(scene,Copy))throw new Exception("测试副本保存失败");
            SessionState.SetBool(KeyName,true);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Init()=>EditorApplication.playModeStateChanged+=OnState;
        static void OnState(PlayModeStateChange state)
        {
            if(!SessionState.GetBool(KeyName,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                oldFocus=InputSystem.settings.editorInputBehaviorInPlayMode;
                InputSystem.settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard=InputSystem.AddDevice<Keyboard>();
                oldBackground=InputSystem.settings.backgroundBehavior;
                InputSystem.settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
                oldMode=InputSystem.settings.updateMode;
                InputSystem.settings.updateMode=InputSettings.UpdateMode.ProcessEventsManually;
                InputSystem.EnableDevice(keyboard);
                keyboard.MakeCurrent();
                Time.captureDeltaTime=1f/20;
                timeout=EditorApplication.timeSinceStartup+420;
                steps=Walk();last=-1;
                InstallPlayerTick();
            }
            if(state==PlayModeStateChange.EnteredEditMode)
            {
                SessionState.EraseBool(KeyName);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
                AssetDatabase.DeleteAsset(Copy);
                EditorApplication.Exit(SessionState.GetInt(KeyName+".code",1));
            }
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>timeout)throw new Exception("timeout");
                if(last==Time.frameCount)return;
                last=Time.frameCount;
                if(H)
                {
                    H.health=H.balance.生命上限;
                    var dev=H.GetComponent<DevDebugController>();
                    var flags=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
                    if(dev && (bool)dev.GetType().GetProperty("Popup",flags).GetValue(dev))
                        dev.GetType().GetMethod("TogglePopup",flags).Invoke(dev,null);
                }
                if(steps.MoveNext())return;
                if(faults>0)throw new Exception("failures="+faults);
                Log("OK");
                SessionState.SetInt(KeyName+".code",0);
            }
            catch(Exception e){Log("FAIL "+e);SessionState.SetInt(KeyName+".code",1);}
            PlayerLoop.SetPlayerLoop(previous);
            InputSystem.settings.updateMode=oldMode;
            InputSystem.settings.backgroundBehavior=oldBackground;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.settings.editorInputBehaviorInPlayMode=oldFocus;
            Time.captureDeltaTime=0;
            EditorApplication.ExitPlaymode();
        }

        static void Press(params Key[] keys)
        {
            InputSystem.Update();
            InputState.Change(keyboard,new KeyboardState(keys),InputUpdateType.Manual);
            if(keys.Length>0 && !keyboard[keys[0]].isPressed)throw new Exception("virtual keyboard did not receive "+keys[0]);
        }
        static IEnumerable Go(float x,float z,bool run=false,bool strafe=false)
        {
            for(int frame=0;frame<260;frame++)
            {
                var dir=new Vector3(x-Pos.x,0,z-Pos.z);
                if(dir.magnitude<.32f){Press();yield return null;Log("walk "+Pos);yield break;}
                H.transform.rotation=Quaternion.LookRotation(dir)*Quaternion.Euler(0,strafe?-90:0,0);
                if(frame==15 || frame==100)
                {
                    var actions=(InputActionAsset)typeof(Hunter).GetField("controls",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(H);
                    var hits=Physics.OverlapCapsule(Pos+Vector3.up*.46f,Pos+Vector3.up*1.42f,.47f);
                    Log($"input {Pos} axis={actions["Player/Move"].ReadValue<Vector2>()} fwd={H.transform.forward} action={actions["Player/Move"].phase} enabled={keyboard.enabled} W={keyboard.wKey.isPressed} mode={InputSystem.settings.updateMode} contacts="+string.Join(",",hits.Select(c=>c.name)));
                }
                if(strafe)Press(Key.D);
                else if(run)Press(Key.W,Key.LeftShift);
                else Press(Key.W);
                yield return null;
            }
            throw new Exception($"blocked {Pos} -> {x},{z} frozen={H.Frozen}");
        }
        static void Capture(string key,Vector3 target)
        {
            if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return;
            var cam=H.eye;
            var active=RenderTexture.active;
            var old=cam.targetTexture;
            var rot=cam.transform.rotation;
            var rt=RenderTexture.GetTemporary(1440,810,24,RenderTextureFormat.ARGB32);
            var pixels=new Texture2D(1440,810,TextureFormat.RGB24,false);
            try
            {
                cam.transform.rotation=Quaternion.LookRotation(target-cam.transform.position);
                cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
                pixels.ReadPixels(new Rect(0,0,1440,810),0,0);pixels.Apply();
                File.WriteAllBytes(Output+key+".png",pixels.EncodeToPNG());
            }
            finally
            {
                cam.transform.rotation=rot;cam.targetTexture=old;RenderTexture.active=active;
                RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(pixels);
            }
        }
        static Monster[] Alive()=>Object.FindObjectsByType<Monster>(FindObjectsSortMode.None)
            .Where(m=>m && m.health>0 && m.data && m.data.name.StartsWith("DA_Drone_")).ToArray();

        // 扫过关闭状态的整面出料墙和两侧外墙，包括高位路线的头顶空间。
        static void Scan(Transform room)
        {
            var area=room.Find("战斗触发区").GetComponent<PlayerRegion>();
            var c=area.transform.position;
            float low=c.z-area.区域大小.z/2, high=c.z+area.区域大小.z/2;
            float exit=room.Find("主门").position.x;
            int gaps=0;
            for(float y=.45f;y<area.区域大小.y-1;y+=.5f)
            {
                for(float z=low+.125f;z<high;z+=.25f)
                    if(!Physics.Linecast(new Vector3(exit+1,y,z),new Vector3(exit-1,y,z),-1,QueryTriggerInteraction.Ignore))gaps++;
                for(float x=room.position.x-.125f;x>exit;x-=.25f)
                    foreach(float z in new[]{low,high})
                        if(!Physics.Linecast(new Vector3(x,y,z-1),new Vector3(x,y,z+1),-1,QueryTriggerInteraction.Ignore))gaps++;
            }
            Check(gaps==0,room.name+" boundary gaps="+gaps);
        }

        static IEnumerator Walk()
        {
            for(int j=0;j<35;j++)yield return null;
            var port=Object.FindFirstObjectByType<HypnosPort>();
            var factory=port.GetComponent<PortDistrict>().工厂大门;
            bool integrated=typeof(MonsterGate).Assembly.GetType("DarkWoods.EncounterReward")!=null;
            Log("01="+integrated);
            var input=(InputActionAsset)typeof(Hunter).GetField("controls",BindingFlags.NonPublic|BindingFlags.Instance).GetValue(H);
            input.Disable();
            input.devices=new InputDevice[]{keyboard};
            input.Enable();
            Log($"enabled={input["Player/Move"].enabled} binds={string.Join(",",input["Player/Move"].controls.Select(c=>c.path))}");
            var cc=H.GetComponent<CharacterController>();
            cc.enabled=false;
            H.transform.position=new Vector3(-13,.15f,0);
            cc.enabled=true;Physics.SyncTransforms();
            for(int j=0;j<8;j++)yield return null;
            Check(Mathf.Abs(cc.radius-.34f)<.01f && !H.Frozen,"Hunter ready");
            foreach(var key in Factory122201.Keys)
            {
                var gate=port.遭遇.Single(r=>r.编号==key).波次;
                var root=gate.transform.parent;
                Scan(root);
                foreach(var point in gate.波次.SelectMany(w=>w.怪物清单).Where(g=>g.怪物 && g.出生位置).Select(g=>g.出生位置).Distinct())
                {
                    var p=point.transform.position;
                    var hits=Physics.OverlapCapsule(p+Vector3.up*.11f,p+Vector3.up*.33f,.42f,-1,QueryTriggerInteraction.Ignore);
                    Check(hits.Length==0,key+" spawn "+p+" "+string.Join(",",hits.Select(c=>c.name)));
                }
                foreach(float z in new[]{0,6.8f})
                    Check(Physics.Linecast(new Vector3(gate.transform.position.x+1,1,z),new Vector3(gate.transform.position.x-1,1,z)),key+" sealed "+z);
                var chest=root.Find("中心宝箱").position;
                var clutter=Physics.OverlapBox(chest+Vector3.up*.5f,new Vector3(.65f,.47f,.5f),Quaternion.identity,-1,QueryTriggerInteraction.Ignore);
                Check(clutter.Length==0,key+" reward space "+string.Join(",",clutter.Select(c=>c.name)));
            }
            Check(Physics.Linecast(new Vector3(-25,1.6f,-4),new Vector3(-28,1.6f,-4)),"broken wall cover");
            Check(!Physics.Linecast(new Vector3(-19,1.6f,1),new Vector3(-28,1.6f,1)),"sorting crossfire");
            Check(Physics.Linecast(new Vector3(-59,1.6f,1),new Vector3(-68,1.6f,1)),"coolant tank cover");
            foreach(var a in Go(-18,1))yield return a;
            for(int j=0;j<8;j++)yield return null;
            Check(Alive().Length==2,"first entry");
            H.transform.rotation=Quaternion.Euler(0,-90,0);
            Press(Key.Space);
            float peak=Pos.y;
            for(int j=0;j<20;j++){yield return null;Press();peak=Mathf.Max(peak,Pos.y);}
            Check(peak>.55f && peak<4 && Pos.y<.3f,"jump "+peak);
            foreach(var a in Go(-.5f,0,true))yield return a;
            Check(Alive().Length==0,"retreat resets");
            foreach(var a in Go(-18,1,true))yield return a;

            foreach(var key in Factory122201.Keys)
            {
                var gate=port.遭遇.Single(r=>r.编号==key).波次;
                var door=gate.GetComponent<PassageDoor>();
                float x=gate.transform.position.x;
                if(key=="FAC02")foreach(var a in Go(-37,0))yield return a;
                if(key=="FAC03")foreach(var a in Go(-59,-1.45f))yield return a;
                for(int j=0;j<6;j++)yield return null;
                Capture(key,new Vector3(x,key=="FAC02"?3.4f:2,key=="FAC02"?4:0));
                Check(!gate.Unlocked && door.Locked && !factory.Opening,key+" before clear");
                for(int wave=1;wave<=2;wave++)
                {
                    for(int j=0;j<240&&gate.HasPendingSpawns;j++)yield return null;
                    var enemies=Alive();
                    Check(gate.WavesStarted==wave && enemies.Length==gate.波次[wave-1].怪物清单.Where(g=>g.怪物).Sum(g=>g.数量),key+" wave "+wave);
                    foreach(var m in enemies)
                        typeof(Monster).GetMethod("KillByHazard",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(m,null);
                    for(int j=0;j<6;j++)yield return null;
                }
                Check(gate.Unlocked,key+" cleared");
                if(key=="FAC01")
                {
                    foreach(var a in Go(-29,1,true))yield return a;
                }
                if(key=="FAC02")
                {
                    foreach(var a in Go(-36.5f,9,false,true))yield return a;
                    foreach(var a in Go(-46,9))yield return a;
                    Check(Pos.y>3,"bridge reached");
                    Capture("FAC02-bridge",new Vector3(-49,2,-3));
                    foreach(var a in Go(-55.3f,9))yield return a;
                    foreach(var a in Go(-55.3f,0,false,true))yield return a;
                }
                if(key=="FAC03")
                    foreach(var a in Go(-65,-1.55f))yield return a;
                foreach(var a in Go(x+1.45f,0))yield return a;
                if(!integrated)Check(door.TryOpen(H),key+" baseline open");
                for(int j=0;j<32;j++)yield return null;
                Check(door.FullyOpen,key+" slide");
                if(integrated)
                {
                    var side=gate.transform.parent.Find("次门").GetComponent<PassageDoor>();
                    Check(side.FullyOpen,key+" secondary");
                    var reward=gate.GetComponent("EncounterReward");
                    var chest=(LootContainer)reward.GetType().GetProperty("Chest").GetValue(reward);
                    chest.BeginSearch();
                    Check(chest.Inventory!=null,key+" loot");
                }
            }
            foreach(var a in Go(-79.5f,0))yield return a;
            Check(!factory.Opening && PassageDoor.Nearby(H)==factory,"at F door");
            Press(Key.F);yield return null;Press();
            for(int j=0;j<40;j++)yield return null;
            Check(factory.FullyOpen && !H.arena.Boss,"F open dormant");
            foreach(var a in Go(-99,0))yield return a;
            for(int j=0;j<14;j++)yield return null;
            Check(H.cinematic && !H.arena.Boss,"P1 entrance before combat");
            for(int j=0;j<400 && H.cinematic;j++)yield return null;
            Check(!H.cinematic && H.arena.Boss,"P1 awake");
            Check(port.GetComponent<PortDistrict>().Retreat(H),"P1 retreat");
            for(int j=0;j<10;j++)yield return null;
            foreach(var a in Go(-70,0,true))yield return a;
            foreach(var a in Go(-67,-1.6f))yield return a;
            foreach(var a in Go(-59,-1.6f))yield return a;
            foreach(var a in Go(-53,1.15f))yield return a;
            foreach(var a in Go(-34,1.15f,true))yield return a;
            foreach(var a in Go(-13,1.15f,true))yield return a;
            Check(Pos.x> -15,"return");
        }
    }
}
