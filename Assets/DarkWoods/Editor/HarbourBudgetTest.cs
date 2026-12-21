#if UNITY_EDITOR_WIN
// Explicit Windows editor test. Playback only, without saving any level or prefab.
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Profiling;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static class HarbourBudgetTest
    {
        const string Key="Harbour.Memory.QA", Folder="Library/HarbourBudgetTest/", PathLog=Folder+"run.txt";
        const BindingFlags Private=BindingFlags.Instance | BindingFlags.NonPublic;
        static int lastFrame,failures,tests,coverage,peakDetail,peakScenes,navHits,floorHits;
        static long minHeadroom,peakPrivate,peakAllocated;
        static string stage;
        static IEnumerator steps;
        static double deadline,lowSince;
        static HarbourWorld city;
        static Hunter hunter;
        static Dictionary<string,HarbourRegion> original;
        static readonly Dictionary<string,MeshFilter[]> filters=new();
        static readonly Dictionary<string,Collider[]> colliders=new();
        static readonly List<MeshFilter[]> switchable=new();


        [StructLayout(LayoutKind.Sequential)]
        struct Memory
        {
            public uint size, load;
            public ulong total, physical, limit, commit, address, available, reserved;
        }
        [DllImport("kernel32.dll")]
        static extern bool GlobalMemoryStatusEx(ref Memory status);
        [StructLayout(LayoutKind.Sequential)]
        struct ProcessMetrics
        {
            public uint size, faults;
            public UIntPtr peakWorking, working, peakPaged, paged, peakUnpaged, unpaged, page, peakPage, privateUsage;
        }
        [DllImport("psapi.dll")] static extern bool GetProcessMemoryInfo(IntPtr h,out ProcessMetrics info,uint size);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        static long PrivateMiB()
        {
            return GetProcessMemoryInfo(GetCurrentProcess(),out var m,(uint)Marshal.SizeOf<ProcessMetrics>())?(long)(m.privateUsage.ToUInt64()>>20):-1;
        }
        static long Headroom()
        {
            var info=new Memory{size=(uint)Marshal.SizeOf<Memory>()};
            if(!GlobalMemoryStatusEx(ref info)) throw new InvalidOperationException("Memory monitor unavailable");
            return (long)Math.Min(info.commit,info.physical)>>20;
        }
        static void Log(string msg)=>File.AppendAllText(PathLog,$"{DateTime.UtcNow:O} {msg}\n");
        static void Check(bool result,string message)
        {
            tests++;
            if(!result){ failures++; Log("FAIL "+message); }
        }
        static void Need(bool result,string message)
        {
            Check(result,message);
            if(!result) throw new InvalidOperationException(message);
        }
        static void Observe(string msg,string trace,LogType kind)
        {
            if(kind==LogType.Error || kind==LogType.Assert || kind==LogType.Exception)
            { failures++; Log("ERROR "+stage+" "+msg+" "+trace); }
        }

        [MenuItem("黑暗森林/验证/模拟灰潮港整城加载与换区")]
        public static void Run()
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(PathLog,$"Unity {Application.unityVersion} GPU {SystemInfo.graphicsDeviceName} freeMiB={Headroom()}\n");
            PortPlayReview.Prepare(Arena.HarbourScene);
            SessionState.SetString(Key+".region",SessionState.GetString(HarbourWorld.TestRegionKey,""));
            SessionState.SetBool(Key+".single",SessionState.GetBool(HarbourWorld.TestOnlyKey,false));
            SessionState.EraseString(HarbourWorld.TestRegionKey);
            SessionState.EraseBool(HarbourWorld.TestOnlyKey);
            SessionState.SetBool(Key,true);
            SessionState.SetInt(Key+".rc",3);
            EditorApplication.EnterPlaymode();
        }
        [InitializeOnLoadMethod] static void Hook()
        {
            EditorApplication.playModeStateChanged-=Mode;
            EditorApplication.playModeStateChanged+=Mode;
        }
        static void Mode(PlayModeStateChange state)
        {
            if(!SessionState.GetBool(Key,false))return;
            if(state==PlayModeStateChange.EnteredPlayMode)
            {
                lastFrame=-1;minHeadroom=long.MaxValue;lowSince=-1;
                filters.Clear();colliders.Clear();switchable.Clear();original=null;
                tests=failures=coverage=peakDetail=peakScenes=navHits=floorHits=0;peakPrivate=peakAllocated=0;
                stage="initialization";
                Time.timeScale=1; Time.captureDeltaTime=1f/30f;
                Application.logMessageReceived+=Observe;
                deadline=EditorApplication.timeSinceStartup+800;
                steps=Test();
                EditorApplication.update+=Tick;
            }
            if(state==PlayModeStateChange.EnteredEditMode)
            {
                int rc=SessionState.GetInt(Key+".rc",3);
                SessionState.EraseBool(Key);SessionState.EraseInt(Key+".rc");
                var s=SceneManager.GetActiveScene();
                Log("RESTORED "+s.path+" dirty="+s.isDirty);
                EditorApplication.update-=Tick;
                Application.logMessageReceived-=Observe;
                filters.Clear();colliders.Clear();switchable.Clear();original=null;steps=null;
                PortPlayReview.Restore();
                SessionState.SetString(HarbourWorld.TestRegionKey,SessionState.GetString(Key+".region",""));
                SessionState.SetBool(HarbourWorld.TestOnlyKey,SessionState.GetBool(Key+".single",false));
                Debug.Log("灰潮港加载测试结束，返回码 "+rc+"   "+PathLog);
            }
        }
        static void Tick()
        {
            int rc=2;
            try
            {
                long free=Headroom();
                minHeadroom=Math.Min(minHeadroom,free);
                if(free>=768)lowSince=-1;
                else if(lowSince<0)lowSince=EditorApplication.timeSinceStartup;
                // The streamer pauses itself below 768 MiB and sweeps. Allow its recovery
                // to complete. Stop on a hard pressure spike or a sustained shortage.
                if(free<576 || (lowSince>=0 && EditorApplication.timeSinceStartup-lowSince>8))
                {
                    rc=125;
                    throw new InvalidOperationException("Stopped under low commit/physical headroom: "+free+" MiB");
                }
                if(EditorApplication.timeSinceStartup>deadline)throw new TimeoutException(stage);
                if(Time.frameCount==lastFrame)return;
                lastFrame=Time.frameCount;
                if(city)
                {
                    peakDetail=Math.Max(peakDetail,city.DetailCount);
                    peakScenes=Math.Max(peakScenes,SceneManager.sceneCount);
                    if(city.RegionCount==64 && HarbourRegion.All.Count!=64) throw new InvalidOperationException("Region duplication/loss");
                }
                if(lastFrame%12==0)
                {

                    peakPrivate=Math.Max(peakPrivate,PrivateMiB());
                    peakAllocated=Math.Max(peakAllocated,Profiler.GetTotalAllocatedMemoryLong()>>20);
                }
                if(steps.MoveNext())return;
                if(failures==0)rc=0;
            }
            catch(Exception ex) {failures++;Log("EXCEPTION "+stage+" "+ex);}
            EditorApplication.update-=Tick;
            Application.logMessageReceived-=Observe;

            Time.captureDeltaTime=0;Time.timeScale=1;
            Log($"SUMMARY rc={rc} tests={tests} failures={failures} visited={coverage}/64 navHits={navHits} floorHits={floorHits} peakDetail={peakDetail} peakScenes={peakScenes} peakPrivateMiB={peakPrivate} peakAllocatedMiB={peakAllocated} minHeadroomMiB={minHeadroom}");
            SessionState.SetInt(Key+".rc",rc);
            EditorApplication.ExitPlaymode();
        }

        static long Report(string tag)
        {

            long allocated=Profiler.GetTotalAllocatedMemoryLong()>>20;
            Log($"MEM {tag} frame={lastFrame} allocatedMiB={allocated} reservedMiB={Profiler.GetTotalReservedMemoryLong()>>20} privateMiB={PrivateMiB()} freeMiB={Headroom()} regions={city.RegionCount}/{HarbourRegion.All.Count} details={city.DetailCount} pinned={city.PinnedCount} scenes={SceneManager.sceneCount} evicted={city.DetailEvictions} restored={city.DetailReloads} sweeps={city.AssetSweeps} swaps={city.DetachedSlotCount} cumulativeDetachedMiB={city.MeshBytesDetached>>20}");
            return allocated;
        }
        static void Warp(Vector3 pos)
        {
            var cc=hunter.GetComponent<CharacterController>();
            cc.enabled=false;hunter.transform.position=pos;cc.enabled=true;
            typeof(Hunter).GetField("vertical",Private).SetValue(hunter,0f);
            Physics.SyncTransforms();
        }
        static void Map()
        {
            var map=HarbourMapUI.Instance;
            Need(map && typeof(HarbourMapUI).GetField("mapTex",Private).GetValue(map) as Texture2D,"map texture");
            map.SetOpen(true);
            Check(map.IsOpen && hunter.map,"map can open");
            HarbourMapUI.ForceClose();
            Check(!map.IsOpen && !hunter.map,"map closes");
        }

        static void Capture()
        {
            original=HarbourRegion.All.ToDictionary(r=>r.Key);
            int slots=0,shapes=0;
            foreach(var region in original.Values)
            {
                var mf=region.GetComponentsInChildren<MeshFilter>(true);
                var col=region.GetComponentsInChildren<Collider>(true);
                filters.Add(region.Key,mf);
                colliders.Add(region.Key,col);
                slots+=mf.Length;shapes+=col.Length;
                foreach(var group in region.GetComponentsInChildren<LODGroup>(true))
                {
                    var levels=group.GetLODs();
                    if(levels.Length<2 || levels.Any(l=>l.renderers.Length!=1 || !l.renderers[0]))continue;
                    var groupFilters=levels.Select(l=>l.renderers[0].GetComponent<MeshFilter>()).ToArray();
                    if(groupFilters.All(f=>f && f.sharedMesh))switchable.Add(groupFilters);
                }
            }
            Log($"INDEX filters={slots} colliders={shapes} lods={switchable.Count} breakables={HarbourBreakable.All.Count} tasks={HarbourTask.All.Count} cars={TideCar.Fleet.Count}");
            Need(slots==7397 && shapes==3582,"full authored mesh and collider inventory");
            Need(HarbourBreakable.All.Count>=1253 && HarbourTask.All.Count>=3,"all authored props and tasks");
            Check(city.DetailCount<=16 && city.PinnedCount<4 && city.AssetSweeps>0 && city.DetachedSlotCount>0,"detail budget and sweeps");
        }

        static void ValidateState(string id)
        {
            Check(original.Count==64 && HarbourRegion.All.Count==64 && HarbourRegion.All.All(r=>r==original[r.Key]),id+" original region identity");
            Check(city.DetailCount<=16 && SceneManager.sceneCount<=17+city.PinnedCount,id+" detail residency");
            Check(HarbourBreakable.All.Distinct().Count()==HarbourBreakable.All.Count,id+" no duplicate breakables");
            int swapped=0,near=0,far=0,empty=0;
            foreach(var region in original.Values)
            {
                bool visible=region.gameObject.activeInHierarchy && filters[region.Key].All(f=>f && f.sharedMesh) &&
                    filters[region.Key].Any(f=>f.gameObject.activeInHierarchy && f.GetComponent<MeshRenderer>().enabled);
                Check(visible && HarbourWorld.IsPart(region.gameObject.scene),id+" visible "+region.Key);
                Check(colliders[region.Key].Any(c=>c && c.enabled && c.gameObject.activeInHierarchy),id+" collider "+region.Key);
                if(city.HasDetail(region.列,region.行)) near++;else far++;
            }
            foreach(var set in switchable)
            {
                if(!set[0].sharedMesh || !set[set.Length-1].sharedMesh){empty++;continue;}
                if(set[0].sharedMesh==set[set.Length-1].sharedMesh)swapped++;
            }
            Check(near>0 && far>0 && empty==0 && swapped>0 && swapped<switchable.Count,id+" live near and far meshes");
            Log($"STATUS {id} near={near} far={far} coarse={swapped}/{switchable.Count} missing={empty}");
        }

        static IEnumerator Visit(HarbourRegionCatalog.Entry entry,bool first)
        {
            stage="visit "+entry.Key;
            Warp(entry.测试出生点);
            int start=Time.frameCount;
            for(int i=0;i<10;i++)yield return null;
            while(!city.HasDetail(entry.列,entry.行) || city.StreamBusy)
            {
                if(Time.frameCount-start>1800)throw new TimeoutException("detail load timeout "+entry.Key);
                yield return null;
            }
            var r=original[entry.Key];
            var shapes=colliders[entry.Key];
            Check(r && r.isActiveAndEnabled && r.gameObject.scene.path==entry.场景路径,entry.Key+" restored scene");
            Check(shapes.Any(c=>c && c.enabled && c.gameObject.activeInHierarchy),entry.Key+" physics");
            Check(filters[entry.Key].All(m=>m && m.sharedMesh && m.sharedMesh.vertexCount>0),entry.Key+" geometry");
            int precise=0;
            foreach(var group in r.GetComponentsInChildren<LODGroup>(true))
            {
                var l=group.GetLODs();
                if(l.Length>1 && l.All(level=>level.renderers.Length==1 && level.renderers[0]) && l[0].renderers[0].GetComponent<MeshFilter>().sharedMesh!=
                   l[l.Length-1].renderers[0].GetComponent<MeshFilter>().sharedMesh)precise++;
            }
            Check(precise>0, entry.Key+" authored distinct LOD0");
            Check(city.DetailCount<=16 && HarbourRegion.All.Count==64 && hunter.health>0,entry.Key+" playable residency");
            if(first)
            {
                bool floor=Physics.Raycast(entry.测试出生点+Vector3.up*1.5f,Vector3.down,5f,-1,QueryTriggerInteraction.Ignore);
                var road=HarbourGrid.NearestRoadPoint(entry.测试出生点);
                bool nav=NavMesh.SamplePosition(road,out _,10f,NavMesh.AllAreas);
                if(nav)navHits++;
                if(floor)floorHits++;
                var route=HarbourRoadGraph.BuildRoute(road,Vector3.forward,road.x>=0?new Vector3(-240,0,174):new Vector3(240,0,-174));
                Check(route!=null && route.Count>=2,entry.Key+" route");
                Log($"VISIT {entry.Key} lod0groups={precise} filters={filters[entry.Key].Length} colliders={shapes.Length} nav={nav} floor={floor} frames={Time.frameCount-start}");
                if(!floor)Check(false,entry.Key+" test spawn has no ground");
                coverage++;
            }
        }

        static IEnumerator Test()
        {
            int old=0;
            while(!HarbourWorld.Instance)yield return null;
            city=HarbourWorld.Instance;
            while(HarbourWorld.Loading || !Hunter.Current)
            {
                if(city.RegionCount>=old+8){old=city.RegionCount;Report("load"+old);}
                yield return null;
            }
            hunter=Hunter.Current;
            var dev=hunter.GetComponent<DevDebugController>();
            if(dev && (bool)dev.GetType().GetProperty("Popup",Private|BindingFlags.Public).GetValue(dev))
                dev.GetType().GetMethod("TogglePopup",Private|BindingFlags.Public).Invoke(dev,null);
            for(int i=0;i<32;i++)yield return null;
            Report("initial");
            Need(city.RegionCount==64 && HarbourRegion.All.Count==64,"64 districts");
            Need(hunter.arena.FreeExplore && !TrafficNexus.Instance && !TrafficCarDirector.Instance &&
                !Object.FindFirstObjectByType<Monster>() && !Object.FindFirstObjectByType<TrafficCarMonster>(),"no combat");
            Capture();
            ValidateState("initial");
            Map();
            var tasks=HarbourTask.All.ToArray();
            int previous=HarbourBreakable.All.Count;
            for(int j=0;j<8;j++)
            {
                for(int i=0;i<8;i++)
                {
                    var visit=Visit(city.目录.Find((j&1)==0?i:7-i,j),true);
                    while(visit.MoveNext())yield return null;
                }
                ValidateState("row"+(j+1));
                Report("row"+(j+1));
            }
            Check(coverage==64 && floorHits==64 && navHits>0,"all spawn points, full traversal and active NavMesh");
            Check(HarbourBreakable.All.Count==previous && tasks.All(t=>t && HarbourTask.All.Contains(t)),"prop/task persistence");
            Check(city.DetailReloads>=64-city.PinnedCount-16,"distant source scenes actually reloaded");
            stage="state continuity";
            var item=original["A1"].GetComponentsInChildren<HarbourBreakable>().First();
            var a1=city.目录.Find(0,0);
            var first=Visit(a1,false);
            while(first.MoveNext())yield return null;
            item.Shot(Vector3.forward,item.transform.position,10);
            Check(item.Knocked,"breakable reacts");
            long baseline=0;
            for(int cycle=0;cycle<3;cycle++)
            {
                foreach(var key in new[]{"H8","A8","H1","D4","A1"})
                {
                    var visit=Visit(city.目录.Find(key[0]-'A',key[1]-'1'),false);
                    while(visit.MoveNext())yield return null;
                }
                Check(item && item.Knocked && original["A1"].GetComponentsInChildren<HarbourBreakable>(true).Contains(item),"knocked prop not reset");
                ValidateState("cycle"+cycle);
                var now=Report("cycle"+cycle);
                if(cycle==0)baseline=now;
                if(cycle==2)Check(now<baseline+160,"stable repeated crossing allocated memory");
            }
            stage="pressure";
            city.SendMessage("LowMemory");
            Warp(new Vector3(-12,.32f,-12));
            for(int i=0;i<15;i++)yield return null;
            while(city.StreamBusy)yield return null;
            Check(city.DetailCount>0 && city.DetailCount<=6,"pressure budget");
            ValidateState("pressure");Report("pressure");
            Map();
            bool boarded=false,exited=false;
            stage="drive";
            // Airport and quay cars outside the road graph correctly reject StartTo.
            // Use a drivable city car for the navigation acceptance check.
            foreach(var sample in TideCar.Fleet.Where(c=>c && c.Body))
                Log($"CITY CAR {sample.name}  {sample.transform.position:F1}  inCity={HarbourGrid.InCity(sample.transform.position,28f)} canBoard={sample.CanBoard}");
            foreach(var car in TideCar.Fleet.Where(c=>c && c.Body && c.CanBoard && c.transform.position.y>-1 &&
                     c.gameObject.scene==hunter.gameObject.scene && HarbourGrid.InCity(c.transform.position,28f))
                     .OrderBy(c=>c.transform.position.sqrMagnitude).ToArray())
            {
                foreach(int side in new[]{-1,1})
                {
                    Warp(car.transform.TransformPoint(1.7f*side,.14f,0));
                    for(int i=0;i<22;i++)yield return null;
                    if(!hunter.TryBoard())continue;
                    boarded=hunter.Driving && hunter.Vehicle==car && car.Driver==hunter;
                    Map();
                    var ap=TideCarAutopilot.For(car);
                    Check(ap.StartTo(new Vector3(240,0,-120),out var msg) && ap.Active && ap.Route.Count>1 && ap.RemainingMeters>0,"navigation "+msg);
                    ap.Cancel();
                    for(int i=0;i<24;i++)yield return null;
                    exited=hunter.TryLeave() && !hunter.Driving;
                    break;
                }
                if(boarded)break;
            }
            Check(boarded && exited,"board, navigation and exit");
            while(city.StreamBusy)yield return null;
            ValidateState("final");Report("final");
        }
    }
}
#endif
