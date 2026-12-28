using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object=UnityEngine.Object;
using Stage=DarkWoods.Leviathan.Stage;

namespace DarkWoods.EditorTools
{
    // 独立关 PlayMode 回归。只缩短前置招式，保留二、三阶段扫射的真实时间和距离。
    public static class LeviathanSweepCheck
    {
        const string Key="DarkWoods.LeviathanSweepCheck";
        const BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
        static Leviathan w;
        static Hunter h;
        static int frame,errors;
        static IEnumerator steps;
        static double deadline;
        static T Read<T>(string key)=>(T)typeof(Leviathan).GetField(key,Private).GetValue(w);
        static object Call(string key,params object[] args)=>typeof(Leviathan).GetMethod(key,Private).Invoke(w,args);
        static void Check(bool ok,string text)
        {
            if(!ok)throw new Exception(text);
            Debug.Log("SWEEP PASS "+text);
        }
        public static void Run()
        {
            if(!Application.isBatchMode)return;
            EditorSceneManager.playModeStartScene=AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/DarkWoods/Game/Scenes/利维坦.unity");
            SessionState.SetBool(Key,true);
            DebugPlay.Enable();
            EditorApplication.delayCall+=()=>EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod]
        static void Init()
        {
            EditorApplication.playModeStateChanged+=state=>{
                if(state!=PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool(Key,false))return;
                SessionState.EraseBool(Key);
                Time.captureDeltaTime=.05f;
                deadline=EditorApplication.timeSinceStartup+100;
                Application.logMessageReceived+=(msg,stack,t)=>{if(t==LogType.Error || t==LogType.Exception)errors++;};
                steps=Steps();
                EditorApplication.update+=Tick;
            };
        }
        static void Tick()
        {
            try
            {
                if(EditorApplication.timeSinceStartup>deadline)throw new Exception("timeout "+w?.State);
                if(Time.frameCount==frame || Time.frameCount<8)return;
                frame=Time.frameCount;
                if(!steps.MoveNext()){EditorApplication.update-=Tick;EditorApplication.Exit(0);}
            }
            catch(Exception e){Debug.LogError("SWEEP FAIL "+e);EditorApplication.Exit(1);}
        }
        static void Photo(string name,Vector3 from,Vector3 to,float fov)
        {
            var cam=new GameObject("观察机位").AddComponent<Camera>();
            cam.enabled=false;
            cam.CopyFrom(h.eye);
            cam.enabled=false;
            cam.fieldOfView=fov;
            cam.transform.position=from;
            cam.transform.LookAt(to);
            LeviathanCheck.CaptureFrame(cam,"Sweep"+name);
            Object.Destroy(cam.gameObject);
        }
        static IEnumerable ExposedTravel(Transform eye)
        {
            var c=w.CurrentPhase;
            float start=Time.time, from=Read<float>("routeTime"), previous=from;
            float direction=Read<float>("sweepDirection");
            float hp=w.Life;
            string tag="phase "+(w.PhaseIndex+1);
            var lens=Read<Transform>("whale").Find("LV01 · 分节装甲/LV01/01/02L");
            var pupil=new Vector3(-1.124f,.039f,-.247f);
            bool hit=false;
            h.guard=false;h.slot=0;
            while(w.State==Stage.僵直)
            {
                float fraction=(Time.time-start)/c.破盾僵直;
                float t=Read<float>("routeTime");
                var pos=w.transform.InverseTransformPoint(eye.position);
                if(t<previous || Mathf.Abs(t-Mathf.Lerp(from,1,fraction))>.001f ||
                    Mathf.Abs(pos.y-w.配置.核心高度-4*t*(1-t)*c.跃起高度)>.002f ||
                    Vector3.Distance(eye.position,lens.TransformPoint(pupil))>.001f ||
                    w.transform.Find("入射 · 激流").gameObject.activeSelf || Read<Transform>("landing"))
                    throw new Exception(tag+" invalid exposed flight "+pos+" at "+t);
                if(!hit && fraction>.55f)
                {
                    h.eye.transform.LookAt(eye);
                    Physics.SyncTransforms();
                    Check(Physics.Raycast(h.eye.transform.position,h.eye.transform.forward,out var ray,150) &&
                        ray.transform==eye && !(bool)Call("Strike",ray.collider,1,1f) &&
                        (bool)Call("Strike",ray.collider,0,1f) && w.Life<hp,tag+" moving core takes red only");
                    LeviathanCheck.CaptureFrame(h.eye,"Exposed"+(w.PhaseIndex+1));
                    hit=true;
                }
                previous=t;
                yield return null;
            }
            var end=w.transform.InverseTransformPoint(eye.position);
            float elapsed=Time.time-start;
            Check(hit && previous>from && w.State==Stage.下潜 && Mathf.Abs(elapsed-c.破盾僵直)<.06f &&
                Mathf.Abs(end.y-w.配置.核心高度)<.002f && (c.跨船跃击 ?
                Mathf.Abs(end.x+direction*c.鲸首离中线)<.002f : Mathf.Abs(end.z-direction*c.鲸体游动半程)<.002f) &&
                Mathf.Approximately(w.Shield,c.破盾所需累计反射秒数*c.僵直结束重建比例),
                $"{tag} completes remaining arc in {elapsed:F2}s, rebuilds shield at dive");
        }
        static void CheckSpeedControl()
        {
            var copy=Object.Instantiate(w.配置);
            try
            {
                using var serialized=new SerializedObject(copy);
                var phases=serialized.FindProperty("阶段");
                var phase=phases.GetArrayElementAtIndex(1);
                var half=phase.FindPropertyRelative("扫射半程");
                var duration=phase.FindPropertyRelative("激光持续");
                half.floatValue=5;
                duration.floatValue=8;
                Check(Mathf.Approximately(LeviathanEditor.SweepSpeed(phase),1.25f),"old sweep time gives speed");
                LeviathanEditor.SetSweepSpeed(phase,1.5f);
                float speed=LeviathanEditor.SweepSpeed(phase);
                half.floatValue=6;
                LeviathanEditor.SetSweepSpeed(phase,speed);
                LeviathanEditor.SetSweepSpeed(phase,0);
                serialized.ApplyModifiedPropertiesWithoutUndo();
                Check(Mathf.Approximately(speed,1.5f) && Mathf.Approximately(copy.阶段[1].激光持续,8) &&
                    copy.阶段[0].激光持续==w.配置.阶段[0].激光持续 && copy.阶段[2].激光持续==w.配置.阶段[2].激光持续,
                    "sweep length keeps requested speed, rejects zero and isolates phases");
            }
            finally { Object.Destroy(copy); }
        }
        static void CheckTravel(LeviathanPhase phase,float startZ,float startTime,float currentZ)
        {
            float speed=2*phase.扫射半程/phase.激光持续;
            float expected=(Time.time-startTime)*speed;
            if(Mathf.Abs(Mathf.Abs(currentZ-startZ)-expected)>.002f)
                throw new Exception($"sweep speed {speed:F3} m/s, expected travel {expected:F3}, got {currentZ-startZ:F3}");
        }
        static IEnumerator Steps()
        {
            h=Hunter.Current;
            w=Object.FindFirstObjectByType<Leviathan>();
            Check(w && w.配置.Count==3 && w.配置==h.arena.library.港区利维坦,"three synchronized phases");
            w.配置=Object.Instantiate(w.配置);
            h.enabled=false;
            h.health=10000;
            h.GetComponent<CharacterController>().enabled=false;
            foreach(var step in SonnyChecks.WhaleDialogue(h,w,Check))yield return step;
            UnityEngine.Random.InitState(122504);
            var p1=w.配置.阶段[0];
            var p2=w.配置.阶段[1];
            var p3=w.配置.阶段[2];
            CheckSpeedControl();
            Check(!p2.跨船跃击 && p3.跨船跃击 && p3.跃起扫射 && p3.孵化怪物==p1.孵化怪物,"crossing only in phase three");
            Check(!p1.跃起扫射 && p2.跃起扫射 && p1.孵化怪物.飞行蝠鲼 && p2.孵化怪物==p1.孵化怪物,"line then sweep, manta in both");
            foreach(var c in w.配置.阶段)
            {
                c.入场等待=c.轮间休息=c.水柱间隔=.1f;
                c.水柱波数=1;c.水柱覆盖率=.65f;
                c.水柱预警=c.水柱持续=c.浮出时间=.15f;
                c.水柱伤害=0;
                c.激光预警=.65f;
                c.拦截时间=.3f;
                // 跨船末段命中后，返航动画和剩余飞行都必须在真实下潜时间内收束。
                if(!c.跨船跃击)c.下潜时间=.3f;
                c.上浮时间=.5f;
                c.浮标总数=5;c.蓝光数量=3;
            }
            p1.预警线最大纵向偏移=0;
            p1.上浮时间=5;
            p3.上浮时间=1.5f;p3.激光预警=2;
            var eye=Read<GameObject>("eye").transform;
            var units=Read<List<Monster>>("hatchlings");
            var shots=Read<List<EnemyBolt>>("hatchShots");
            var buoys=Read<Dictionary<Collider,float>>("buoys");
            void Aim(float x,float z)
            {
                h.transform.position=w.transform.TransformPoint(x,.12f,z);
                h.eye.transform.LookAt(eye);
                Physics.SyncTransforms();
            }
            void KillCore()
            {
                h.guard=false;h.slot=0;
                Check((bool)Call("Strike",eye.GetComponent<Collider>(),0,10000f),"red core vulnerable");
                Check(units.Count==0 && shots.Count==0,"phase cleans minions and shots");
            }
            Call("BeginPhase",0);
            Aim(0,0);
            while(w.State!=Stage.水圈)yield return null;
            var streams=w.transform.Find("海面至甲板 · 抛射水流");
            var v=streams.GetComponent<MeshFilter>().sharedMesh.vertices;
            var destination=Read<List<GameObject>>("marks")[0].transform.localPosition;
            Check(Mathf.Abs(v[0].x)>15 && v[0].y<0 && v.Any(x=>x.y>3) &&
                v.Any(x=>Vector3.Distance(x,destination)<.01f),"sea arc terminates on physical mark");
            while(w.State!=Stage.拦截)yield return null;
            Check(!streams.GetComponent<Renderer>().enabled,"stream hidden after impact");
            var blue=buoys.First(b=>b.Value>0).Key;
            Check(!(bool)Call("Strike",blue,0,2f) && (bool)Call("Strike",blue,1,2f),"only blue destroys buoy");
            while(w.State!=Stage.上浮)yield return null;
            Check(units.Count==2,"two survivors hatch");
            yield return null;
            var m=units[0];
            var wing=m.transform.Find("MR02 · 分节装甲/MR02/Port0");
            Check(wing && wing.GetComponent<MeshRenderer>().enabled && !m.transform.Find("BladeWingL").GetComponent<Renderer>().enabled,"animated manta replaces proxy");
            var initial=m.transform.position;
            var rest=wing.localRotation;
            var core=m.transform.Find("头部弱点").GetComponent<Collider>();
            float hp=m.health;
            m.Hit(core,1-m.polarity,3,2);
            Check(m.flyingWorker && m.health==hp && m.Hit(core,m.polarity,3,2) && m.health==hp-6,"manta core and polarity");
            foreach(var bot in units)
            {
                bot.forcedShot=Shot.机械鼠;
                bot.data.弹种[2].权重=100000;
            }
            yield return null;
            Check(Quaternion.Angle(rest,wing.localRotation)>.01f,"moving wing");
            bool sawFire=false;
            while(w.State!=Stage.预警)
            {
                if(shots.Any(b=>b && b.kind==Shot.机械鼠))throw new Exception("manta fired mouse");
                sawFire|=shots.Any(b=>b && b.kind is Shot.直线 or Shot.空中追踪);
                yield return null;
            }
            Check(Vector3.Distance(m.transform.position,initial)>2 && m.transform.position.y>1,"flight from buoy");
            Check(sawFire,"live patrol fire excludes mouse");
            Photo("Manta",m.transform.TransformPoint(1.1f,1.5f,3.2f),m.transform.position,42);
            Check(Read<GameObject>("stripe").name=="横贯甲板的预警带" && eye.position.x>0,"fixed broadside");
            while(w.State!=Stage.激光)yield return null;
            h.slot=1;h.guard=true;
            Aim(0,0);
            Call("TickLaser",w.Shield+.1f);
            Check(w.State==Stage.僵直 && units.Count==0 && shots.Count==0 && m && !m.enabled &&
                !core.enabled && m.health==0,"breaking shield disarms living hatchlings");
            float end=Time.time+3.8f;
            bool dipped=false;
            while(Time.time<end)
            {
                if(m && m.transform.position.y<-2.8f && Mathf.Abs(m.transform.position.x)>16)dipped=true;
                yield return null;
            }
            Check(dipped && !m,"manta returns below sea away from deck");
            KillCore();
            while(w.PhaseIndex==0)yield return null;
            Check(!m && w.Life==p2.核心生命 && w.Shield==p2.破盾所需累计反射秒数,"fresh phase two");
            var random=UnityEngine.Random.state;
            UnityEngine.Random.InitState(122504);
            var directions=new HashSet<float>();
            for(int i=0;i<24;i++){Call("PrepareRoute");directions.Add(Read<float>("sweepDirection"));}
            UnityEngine.Random.state=random;
            Check(directions.SetEquals(new[]{-1f,1f}),"both directions available");
            while(w.State!=Stage.预警)yield return null;
            Check(units.Count==3,"all three surviving blue buoys hatch in phase two");
            // 隔离弹幕对体力、准星的干扰，核对本轮结束时撤回与清弹。
            void Hold()
            {
                foreach(var unit in units){unit.dummy=true;unit.transform.position=Vector3.left*28;}
            }
            Hold();
            var mark=Read<Transform>("landing");
            var track=Read<GameObject>("stripe");
            float start=mark.localPosition.z;
            Check(Mathf.Abs(start)==p2.扫射半程 && track.transform.childCount>2 &&
                track.transform.GetChild(1).localPosition.z*start<start*start &&
                track.transform.GetChild(1).forward.z*start<0,"opening circle and arrow direction");
            Photo("Warning",new(-9,10,-1),Vector3.zero,65);
            while(w.State!=Stage.激光)yield return null;
            float fired=Time.time;
            float full=w.Shield;
            h.guard=true;h.slot=1;h.stamina=65;
            Aim(p2.落点半径+.5f,start);
            yield return null;
            Check(w.Shield==full,"outside circle cannot reflect");
            Aim(0,start);
            h.eye.transform.forward=Vector3.back;
            yield return null;
            Check(w.Shield==full,"misdirected reflection does not break shield");
            h.slot=0;
            float life=h.health;
            yield return null;
            Check(h.health<life && w.Shield==full,"red shield takes damage");
            h.slot=1;h.stamina=65;
            // 站在甲板中心只跟瞄，不跟随落点。整轮汇总扣盾量与直径/速度核对。
            float apex=0;
            bool photo=false,reflectedPhoto=false;
            while(w.State==Stage.激光)
            {
                Aim(0,0);
                var pos=eye.position;
                float z=mark.localPosition.z;
                CheckTravel(p2,start,fired,z);
                if(pos.x<=0 || Mathf.Abs(z/p2.扫射半程-pos.z/p2.鲸体游动半程)>.001f)
                    throw new Exception("whale/point desync "+pos+" z="+z);
                apex=Mathf.Max(apex,pos.y);
                if(!photo && Mathf.Abs(z)<p2.扫射半程*.66f)
                {
                    Photo("Flight",new(-29,12,34),new(16,16,0),67);
                    photo=true;
                }
                if(!reflectedPhoto && z*start<=0)
                {
                    LeviathanCheck.CaptureFrame(h.eye,"SweepReflect");
                    reflectedPhoto=true;
                }
                yield return null;
            }
            float partial=w.Shield;
            float stationary=p2.落点半径*p2.激光持续/p2.扫射半程;
            Check(partial>0 && Mathf.Abs(full-partial-stationary)<.16f && h.stamina==65,
                $"standing still reflected {full-partial:F2}s without stamina loss");
            Check(w.State==Stage.下潜 && Mathf.Abs(apex-w.配置.核心高度-p2.跃起高度)<.1f,"same side leap and dive");
            Check(units.Count==0 && shots.Count==0,"timeout recalls whole wave");
            while(w.State!=Stage.预警)yield return null;
            Check(!mark && units.Count==3 && w.Shield==partial,"next round keeps shield damage, only new hatchlings");
            Hold();
            mark=Read<Transform>("landing");
            while(w.State!=Stage.激光)yield return null;
            while(w.State==Stage.激光)
            {
                Aim(0,mark.localPosition.z);
                yield return null;
            }
            Check(w.State==Stage.僵直 && !Read<GameObject>("shell").activeSelf,"tracking breaks shield");
            foreach(var step in ExposedTravel(eye))yield return step;
            Check(!mark && h.stamina==65,"exposure clears warning without stamina loss");
            while(w.State!=Stage.预警)yield return null;
            Hold();
            while(w.State!=Stage.激光)yield return null;
            h.slot=1;h.guard=true;
            Aim(0,Read<Transform>("landing").localPosition.z);
            Call("TickLaser",w.Shield+.1f);
            KillCore();
            while(w.PhaseIndex==1)yield return null;
            Check(w.Alive && w.PhaseIndex==2 && w.Life==p3.核心生命,"fresh phase three");
            var pupil=new Vector3(-1.124f,.039f,-.247f);
            var lens=Read<Transform>("whale").Find("LV01 · 分节装甲/LV01/01/02L");
            float axisError=0,centreError=0,prevHeight=0;
            int samples=0;
            var crossDirs=new HashSet<float>();
            for(int i=0;i<24;i++){Call("PrepareRoute");crossDirs.Add(Read<float>("side"));}
            Check(crossDirs.SetEquals(new[]{-1f,1f}),"crossing launches from either sea");
            for(int round=0;round<3;round++)
            {
                h.guard=false;h.slot=1;
                Aim(9,0);
                while(w.State!=Stage.预警)yield return null;
                Check(!w.transform.Find("入射 · 激流").gameObject.activeSelf,"no beam before launch");
                Hold();
                mark=Read<Transform>("landing");
                float signal=Time.time;
                int movingFrames=0;
                while(w.State==Stage.预警)
                {
                    if(eye.position.y>prevHeight && eye.position.y>0)movingFrames++;
                    prevHeight=eye.position.y;
                    yield return null;
                }
                float elapsed=Time.time-signal;
                Check(Mathf.Abs(elapsed-p3.激光预警)<.065f && movingFrames>0 && prevHeight<w.配置.核心高度 &&
                    Mathf.Abs(eye.position.y-w.配置.核心高度)<.001f && w.State==Stage.激光 &&
                    w.transform.Find("入射 · 激流").gameObject.activeSelf,$"warning {elapsed:F2}s and fire on surfacing frame");
                float startX=eye.position.x;
                float lastX=startX;
                float initialZ=mark.localPosition.z, initialShield=w.Shield;
                fired=Time.time;
                h.guard=round!=0;
                while(w.State==Stage.激光)
                {
                    float z=mark.localPosition.z;
                    CheckTravel(p3,initialZ,fired,z);
                    var focus=w.transform.TransformPoint(0,.08f,z);
                    var axis=lens.TransformVector(pupil).normalized;
                    var to=(focus-eye.position).normalized;
                    axisError=Mathf.Max(axisError,Vector3.Angle(axis,to));
                    centreError=Mathf.Max(centreError,Vector3.Distance(eye.position,lens.TransformPoint(pupil)));
                    if(Vector3.Dot(axis,to)<.99999f || (lastX-eye.position.x)*startX<-.001f || eye.position.y<18.99f)
                        throw new Exception("bad cross pose "+eye.position+" axis="+axis+" deck="+to);
                    if(round==0 && lastX*startX>0 && eye.position.x*startX<=0)
                        Photo("Overhead",new(0,30,162),new(0,32,12),44);
                    lastX=eye.position.x;
                    samples++;
                    if(round!=0)Aim(0,z);
                    yield return null;
                }
                Check(units.Count==0 && shots.Count==0,"crossing recalls all on beam end");
                if(round==0)
                {
                    Check(w.State==Stage.下潜 && eye.position.x*startX<0 && Mathf.Abs(eye.position.x+startX)<.02f,"cross deck to opposite sea");
                    p3.激光预警=.25f;
                    continue;
                }
                // 破盾取决于累计反射秒数，调整圆阵速度后不一定正好飞到船顶。
                Check(w.State==Stage.僵直 && Mathf.Abs(Time.time-fired-initialShield)<.06f &&
                    Mathf.Abs(Read<float>("routeTime")*p3.激光持续-initialShield)<.06f,
                    $"crossing shield breaks after {Time.time-fired:F2}s of aimed reflection");
                if(round==1)
                {
                    foreach(var step in ExposedTravel(eye))yield return step;
                    continue;
                }
                var over=eye.position;
                for(int k=0;k<5;k++)yield return null;
                Check((over.x-eye.position.x)*startX>0,"crossing continues before early kill");
                var returning=Read<IList>("returns");
                KillCore();
                Check(returning.Count==3,"fast core kill preserves active return flights");
                while(w.State==Stage.下潜)
                {
                    if(Mathf.Abs(eye.position.x)<16 && eye.position.y<18)throw new Exception("fell into deck");
                    yield return null;
                }
                Check(returning.Count==0,"return flights finish during interrupted dive");
                Check(eye.position.x*startX<0 && eye.position.y<-3 && w.State==Stage.击破,"finish interrupted flight before sinking");
            }
            Check(centreError<.001f && axisError<.05f,$"lens samples {samples}, max error {axisError:F4} deg / {centreError:F6} m");
            Check(!w.Alive,"victory");
            Call("BeginPhase",1);
            p2.孵化怪物=h.arena.library.Get("标准巡逻机器人");
            Call("Hatch",new Vector3(30,7,6));
            Check(units.Count==1 && !units[0].data.飞行蝠鲼 && units[0].transform.position.x<15,"alternate type spawns on deck");
            yield return null;
            Call("RecallHatchlings");
            Call("Enter",Stage.击破,0f);
            Check(Read<IList>("returns").Count==1,"alternate return still active on short dive");
            for(int i=0;i<80;i++)yield return null;
            Check(Read<IList>("returns").Count==0,"return cleanup after short final dive");
            Call("ResetAttacks");
            Check(units.Count==0 && shots.Count==0 && errors==0,"reset with no errors");
            p2.孵化怪物=p1.孵化怪物;
            p2.蓝光数量=10;p2.浮标总数=30;
            Call("BeginPhase",1);
            while(w.State!=Stage.激光)yield return null;
            yield return null;
            var marker=Read<GameObject>("stripe");
            Check(marker && units.Count==10,"ten live hatchlings during sweep");
            h.balance.死亡故障时长=.15f;
            h.GetComponent<CharacterController>().enabled=true;
            h.enabled=true;
            h.Kill();
            Check(h.health<=0 && units.Count==0 && shots.Count==0 && !marker.activeSelf,"death interrupts sweep and cleans hatchlings");
            while(h.Frozen)yield return null;
            Check(!marker && w.Alive && w.PhaseIndex==0 && w.Life==p1.核心生命 && errors==0,"death restarts phase one without residuals");
        }
    }
}
