using System;
using System.Collections;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using V=UnityEngine.Vector3;

namespace DarkWoods.EditorTools
{
    // Editor-only, opt-in road test. Uses a temporary Input System device in Play Mode.
    public static class RoadTrial
    {
        static Hunter h;
        static HarbourView view;
        static TideCar car;
        static Keyboard keyboard;
        static Mouse mouse;
        static GameObject left,right,fence;
        static IEnumerator routine;
        static int frame,pass,fail;
        static float next;
        static string logfile;
        static string Position=>car.transform.position.ToString("F2")+" speed "+car.Kph.ToString("F1")+" km/h  contact "+car.WheelsOnGround+"  yaw "+car.transform.eulerAngles.y.ToString("F1");
        static void Put(string data)=>File.AppendAllText(logfile,data+Environment.NewLine);
        static void Expect(string name,bool ok){if(ok)pass++;else fail++;Put((ok?"PASS ":"FAIL ")+name+"  "+Position);}
        static void Keys(params Key[] keys)=>InputSystem.QueueStateEvent(keyboard,new KeyboardState(keys));
        static void Photo(string label)=>ScreenCapture.CaptureScreenshot(Path.GetFullPath("Temp/Drive_"+label+".png"));
        static void Reset(float x,float z,float yaw,float y=.08f){
            Keys();car.Relocate(new V(x,y,z),Quaternion.Euler(0,yaw,0));
        }
        static GameObject Wall(int sign){
            var g=new GameObject("Test side clearance");
            g.transform.SetPositionAndRotation(car.transform.TransformPoint(sign*1.48f,1,0),car.transform.rotation);
            g.AddComponent<BoxCollider>().size=new V(.31f,2,6);
            Physics.SyncTransforms();return g;
        }
        [MenuItem("工具/灰潮港/载具通行复测（播放中）",true)]
        static bool Ready()=>Application.isPlaying && Hunter.Current && Hunter.Current.gameObject.scene.name=="灰潮港" && routine==null;
        [MenuItem("工具/灰潮港/载具通行复测（播放中）")]
        static void Invoke()=>Run();
        public static string Run(){
            if(!Ready())return "not ready";
            h=Hunter.Current;view=UnityEngine.Object.FindFirstObjectByType<HarbourView>();
            if(h.Driving || h.Frozen)return "start on foot";
            car=TideCar.Fleet.Where(o=>o&&o.gameObject.scene==h.gameObject.scene)
                .OrderBy(o=>o.transform.position.sqrMagnitude).FirstOrDefault();
            if(!car||!view)return "缺少载具或灰潮港控制器";
            keyboard=InputSystem.AddDevice<Keyboard>();
            logfile=Path.GetFullPath("Temp/DriveTrial.txt");File.WriteAllText(logfile,"TIDE 09  /  "+SystemInfo.graphicsDeviceName+"\n");
            pass=fail=0;routine=Check();frame=-1;next=0;
            EditorApplication.update+=Step;EditorApplication.playModeStateChanged+=PlayChanged;
            return "started";
        }
        static void PlayChanged(PlayModeStateChange s){if(s==PlayModeStateChange.ExitingPlayMode)Stop();}
        static void Stop(){
            EditorApplication.update-=Step;EditorApplication.playModeStateChanged-=PlayChanged;
            if(left)UnityEngine.Object.DestroyImmediate(left);
            if(right)UnityEngine.Object.DestroyImmediate(right);
            if(fence)UnityEngine.Object.DestroyImmediate(fence);
            if(mouse!=null&&mouse.added)InputSystem.RemoveDevice(mouse);
            mouse=null;
            if(keyboard!=null&&keyboard.added)InputSystem.RemoveDevice(keyboard);
            keyboard=null;routine=null;
        }
        static void Step(){
            if(!Application.isPlaying||!h){Stop();return;}
            if(frame==Time.frameCount||Time.time<next)return;
            frame=Time.frameCount;
            try{
                if(!routine.MoveNext()){
                    Put($"END {pass} passed {fail} failed");Stop();return;
                }
                next=Time.time+Convert.ToSingle(routine.Current);
            }catch(Exception ex){Put(ex.ToString());Stop();}
        }
        static IEnumerator Check(){
            yield return .41f;
            Expect("fleet",TideCar.Fleet.Count==3);
            foreach(var c in TideCar.Fleet)Put("PARK "+c.name+" "+c.transform.position+" wheels="+c.WheelsOnGround+" body="+c.Body.linearVelocity);
            Expect("parked",TideCar.Fleet.All(o=>o.WheelsOnGround==4&&o.Kph<1));
            Photo("start");yield return .26f;
            view.GoToInEditor(HarbourGrid.Layout.Car + new V(4.32f,.08f,-4.74f),317,-8);yield return .51f;
            Photo("front");yield return .2f;
            view.GoToInEditor(HarbourGrid.Layout.Car + V.right * 5.02f,270,-9);yield return .32f;
            Keys(Key.W);yield return .78f;Keys();yield return .26f;
            Expect("side prompt",h.CarAtDoor==car);
            Photo("side");yield return .22f;
            left=Wall(-1);yield return .18f;
            Expect("cannot board through wall",!h.CarAtDoor&&!h.TryBoard());
            UnityEngine.Object.DestroyImmediate(left);Physics.SyncTransforms();yield return .15f;
            Keys(Key.W);yield return .74f;Keys();yield return .15f;
            var x=car.transform.InverseTransformPoint(h.transform.position).x;
            Expect("walk into car",x< -1.10f&&x> -1.8f&&h.CarAtDoor==car);
            var health=h.health;int count=h.pack.items.Count;
            Keys(Key.F);yield return .09f;Keys();yield return 1.1f;
            Expect("F board",h.Driving&&!h.GetComponent<CharacterController>().enabled&&!car.障碍.enabled);
            if(!h.Driving&&!h.TryBoard()){Put("Cannot board");yield break;}
            Photo("chase");yield return .22f;
            fence=new GameObject("Test low chase clearance");
            fence.transform.position=car.transform.TransformPoint(0,1.6f,-2.64f);
            fence.AddComponent<BoxCollider>().size=new V(6,3.8f,.28f);
            Physics.SyncTransforms();yield return .18f;
            Expect("camera avoids wall",!car.Inside&&V.Distance(h.eye.transform.position,car.驾驶视点.position)<.1f);
            UnityEngine.Object.DestroyImmediate(fence);Physics.SyncTransforms();yield return .18f;
            Expect("camera returns",V.Distance(h.eye.transform.position,car.驾驶视点.position)>4f);
            Keys(Key.C,Key.L,Key.H);yield return .11f;Keys();yield return .33f;
            Expect("C L",car.Inside&&car.Lights&&car.近光.All(l=>l.enabled));
            yield return .7f;
            Expect("rear mirror",car.后视屏.enabled&&car.GetComponentInChildren<Camera>().targetTexture.IsCreated());
            Photo("cab");yield return .24f;
            Keys(Key.W);yield return .87f;
            Expect("cockpit speed",car.车速表[2].gameObject.activeInHierarchy&&car.Kph>5);
            Photo("cockpit");yield return .08f;
            Keys(Key.W,Key.C);yield return .11f;Keys(Key.W);yield return .64f;
            Expect("mirror off",!car.后视屏.enabled&&!car.GetComponentInChildren<Camera>().enabled);
            Expect("drive forward",car.Kph>14 && car.transform.position.z>-.1f);
            Photo("moving");yield return .16f;
            Keys(Key.W,Key.F);yield return .12f;Keys(Key.W);yield return .13f;
            Expect("reject fast exit",h.Driving);
            Keys(Key.Space);yield return .13f;
            Expect("handbrake",car.Handbrake&&car.车轮[3].brakeTorque>0);
            yield return 1.8f;
            Keys();yield return .55f;
            Put("braked "+Position);
            Expect("stop",car.Kph<3);
            Keys(Key.S);yield return 1.92f;
            Expect("reverse",car.Reverse&&car.Longitudinal<-.6f);
            mouse=InputSystem.AddDevice<Mouse>();
            InputSystem.QueueStateEvent(mouse,new MouseState().WithButton(MouseButton.Right));yield return .18f;
            Expect("look behind",car.RearView&&V.Dot(h.eye.transform.forward,car.transform.forward)<-.8f);
            Photo("rear");yield return .19f;
            InputSystem.QueueStateEvent(mouse,new MouseState());yield return .15f;
            InputSystem.RemoveDevice(mouse);mouse=null;
            Keys();yield return .16f;
            Reset(-3.1f,-5.1f,0);yield return .66f;
            Keys(Key.W,Key.D);yield return 1.8f;
            Expect("right turn",car.transform.forward.x>.25f && car.transform.position.x>-2.1f);
            Photo("turn");yield return .11f;
            Reset(-3.1f,-5.1f,0);yield return .65f;
            Keys(Key.W,Key.A);yield return 1.45f;
            Expect("left turn",car.transform.forward.x<-.2f);
            Reset(-3.1f,-5.1f,0);yield return .61f;
            left=Wall(-1);right=Wall(1);yield return .16f;
            Expect("blocked both",!h.TryLeave()&&h.Driving);
            UnityEngine.Object.DestroyImmediate(right);Physics.SyncTransforms();yield return .17f;
            Expect("right fallback",h.TryLeave()&&!h.Driving&&car.transform.InverseTransformPoint(h.transform.position).x>1.3f);
            UnityEngine.Object.DestroyImmediate(left);yield return .4f;
            Expect("restore player",h.Grounded&&h.GetComponent<CharacterController>().enabled&&h.eye.transform.localPosition.y>1.3f&&h.health==health&&h.pack.items.Count==count&&car.障碍.enabled);
            view.GoToInEditor(new V(1.2f,.04f,-23),0,0);yield return .33f;
            var before=car.transform.position;
            fence=new GameObject("Test enclosed room");
            fence.transform.position=h.transform.position+V.up;
            foreach(int s in new[]{-1,1}){
                var a=fence.AddComponent<BoxCollider>();a.center=V.right*s*1.5f;a.size=new V(.3f,2.5f,3.5f);
                var b=fence.AddComponent<BoxCollider>();b.center=V.forward*s*1.5f;b.size=new V(3.5f,2.5f,.3f);
            }
            Physics.SyncTransforms();yield return .16f;
            Expect("reject closed room",h.Grounded&&!h.SummonCar()&&V.Distance(before,car.transform.position)<.1f);
            UnityEngine.Object.DestroyImmediate(fence);Physics.SyncTransforms();yield return .96f;
            bool placed=h.SummonCar();yield return .63f;
            fence=new GameObject("Test obstacle during parking");
            fence.transform.SetPositionAndRotation(car.transform.TransformPoint(0,1,5.82f),car.transform.rotation);
            fence.AddComponent<BoxCollider>().size=new V(4,2.3f,.25f);
            Physics.SyncTransforms();yield return 2.6f;
            Expect("arrival obstruction",placed&&!car.Arriving&&car.Kph<1&&
                car.transform.InverseTransformPoint(fence.transform.position).z>2.63f&&
                car.transform.InverseTransformPoint(fence.transform.position).z<5.65f);
            UnityEngine.Object.DestroyImmediate(fence);Physics.SyncTransforms();
            Reset(-3.1f,-5.1f,0);yield return .64f;
            Keys(Key.G);yield return .15f;Keys();yield return .51f;
            var approachStart=car.transform.position;
            bool drivingIn=car.Arriving;
            float deadline=Time.time+6.5f;
            while(car.Arriving&&Time.time<deadline)yield return .12f;
            yield return .23f;
            Expect("rolling arrival",drivingIn&&V.Distance(approachStart,car.transform.position)>5&&car.Kph<1);
            Expect("summon",V.Distance(before,car.transform.position)>4 && V.Distance(car.transform.position,h.transform.position)<13 && car.CanBoard);
            Photo("summon");yield return .16f;
            view.GoToInEditor(car.transform.TransformPoint(-2.32f,.045f,0),90,-8);yield return .43f;
            if(!h.Driving&&!h.TryBoard()){Put("retry boarding");Reset(-3.1f,-5.1f,0);view.GoToInEditor(new V(-5.45f,.06f,-5.1f),90,0);yield return .47f;h.TryBoard();}
            Expect("reboard",h.Driving);if(!h.Driving)yield break;
            Reset(1.3f,-18,180);yield return .68f;
            Keys(Key.W);yield return 5.8f;
            Expect("south expressway",car.transform.position.z<-100 && car.Kph>87 && car.Kph<=car.前进限速+3);
            Photo("express");yield return .25f;
            Keys(Key.S);yield return .79f;
            Expect("foot brake",car.Braking&&!car.Reverse&&car.Kph<90);
            Keys(Key.Space);yield return 3.3f;
            Expect("stop from speed",car.Kph<3);
            Reset(76,-42.15f,90,.24f);yield return .57f;
            Photo("ramp");yield return .16f;
            Keys(Key.W);var until=Time.time+6.6f;
            bool captured=false;
            while(car.transform.position.x<122 && Time.time<until){
                if(car.transform.position.x>99&&!captured){Photo("descent");captured=true;}
                yield return .08f;
            }
            Expect("B1 descent",car.transform.position.y<-4.4f&&car.transform.position.x>=120&&car.transform.up.y>.8f);
            Keys(Key.Space);yield return 1.7f;Keys();yield return .28f;Photo("basement");yield return .16f;
            Reset(122,-42.08f,270,-5.15f);yield return .65f;
            Keys(Key.W);until=Time.time+6.8f;
            while(car.transform.position.x>81&&Time.time<until)yield return .08f;
            Expect("B1 climb",car.transform.position.x<=82&&car.transform.position.y>-.38f);
            Reset(40,8,0,.26f);yield return .7f;
            Keys(Key.W);until=Time.time+6.5f;
            while(car.transform.position.z<49&&Time.time<until)yield return .08f;
            Expect("gate underpass",car.transform.position.z>=48&&car.transform.up.y>.83f);
            Photo("passage");yield return .24f;
            Keys(Key.W);yield return 1.82f;Keys();
            Expect("solid booth impact",car.transform.position.z<63.25f&&car.transform.position.z>51 &&car.transform.up.y>.49f);
            Photo("blocked");yield return .53f;
            Reset(-3.1f,-5.1f,0);yield return .65f;
            car.transform.rotation=Quaternion.Euler(0,0,180);car.Body.position=new V(-3.1f,1.67f,-5.1f);
            car.Body.rotation=Quaternion.Euler(0,0,180);Physics.SyncTransforms();yield return .74f;
            Keys(Key.R);yield return 1.46f;Keys();yield return .49f;
            Expect("roll recovery",car.transform.up.y>.91f&&car.WheelsOnGround>=2);
            Reset(230,120,0,-11);yield return .8f;
            Expect("fall recovery",V.Distance(car.transform.position,HarbourGrid.Layout.Car)<.45f&&car.WheelsOnGround==4&&h.Vehicle==car);
            Keys(Key.F);yield return .1f;Keys();yield return .53f;
            Expect("F leave",!h.Driving&&h.Grounded&&h.GetComponent<CharacterController>().enabled);
            bool second=h.TryBoard();yield return .2f;
            car.gameObject.SetActive(false);yield return .35f;
            Expect("vehicle disabled",second&&!h.Driving&&h.GetComponent<CharacterController>().enabled&&h.Grounded&&!TideCar.Fleet.Contains(car));
            car.gameObject.SetActive(true);yield return .47f;
            Expect("vehicle restored",TideCar.Fleet.Count==3&&car.CanBoard);
            foreach(var c in TideCar.Fleet.Where(o=>o.transform.position.x>100).ToArray()){
                car=c;
                bool allowed=VehicleSpace.Exit(car,-1,out V point,out var side);
                Expect("door "+car.name,allowed);
                if(!allowed)continue;
                view.GoToInEditor(point,car.transform.eulerAngles.y-side*90,-7);yield return .62f;
                Expect("nearest "+car.name,h.MarkedCar==car&&h.CarAtDoor==car);
                Keys(Key.F);yield return .13f;Keys();yield return .76f;
                Expect("enter "+car.name,h.Vehicle==car&&car.Driver==h);
                if(!h.Driving)continue;
                Photo(car.transform.position.z<-200?"port":"b1seat");yield return .22f;
                if(car.transform.position.z<-200){
                    Keys(Key.W);yield return 1.1f;
                    Expect("drive on quay",car.transform.position.x>198.2f&&car.WheelsOnGround==4);
                    Keys(Key.S);yield return .62f;Keys(Key.Space);yield return 1.25f;Keys();
                    Expect("dock stop",car.Kph<2.5f);
                }
                Keys(Key.F);yield return .12f;Keys();yield return .58f;
                Expect("exit "+car.name,!h.Driving&&h.Grounded&&car.障碍.enabled);
            }
            view.GoToInEditor(HarbourGrid.Layout.Entry,40.24f,6.8f);
        }
    }
}
