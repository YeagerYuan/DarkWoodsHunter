using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Breakwater;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static class HarbourAvenueBuilder
    {
        const string SettingsPath = "Assets/DarkWoods/OpenWorld/Resources/HarbourRoadSettings.asset";
        const string MedianRoot = "中心大道  /  隔离带碰撞";
        const string Art = "Assets/DarkWoods/Breakwater/";
        static bool running;
        public static HarbourRoadSettings Settings => AssetDatabase.LoadAssetAtPath<HarbourRoadSettings>(SettingsPath);
        public static string Blocker()
        {
            if(running || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode)
                return "请在编辑状态下应用道路。";
            if(SceneManager.GetActiveScene().path!=HarbourRegionSplitter.ScenePath)
                return "请打开灰潮港主场景。";
            for(int i=0;i<SceneManager.sceneCount;i++)
            {
                var s=SceneManager.GetSceneAt(i);
                if(s.isDirty)return "请先保存已有修改  ·  "+s.name;
                if(s.path!=HarbourRegionSplitter.ScenePath && !s.path.StartsWith("Assets/DarkWoods/Game/Scenes/灰潮港/街区/"))
                    return "请先关闭其他场景  ·  "+s.name;
            }
            return null;
        }

        public static string Apply(AvenueLayout next, bool rebuild=false)
        {
            string blocked=Blocker();
            if(blocked!=null)throw new InvalidOperationException(blocked);
            if(!next.Valid)throw new ArgumentException("请检查两条大道的车道数、车道宽度和人行道宽度。");
            var main=SceneManager.GetActiveScene();
            var current=HarbourGrid.Layout;
            if(!rebuild && next.Equals(current))return "道路参数未改变";
            var cat=AssetDatabase.LoadAssetAtPath<HarbourRegionCatalog>(HarbourRegionSplitter.CatalogPath);
            if(!cat||cat.街区.Count!=64)throw new InvalidOperationException("未找到完整的灰潮港街区目录。");
            var added=new List<Scene>();
            var changed=new HashSet<Scene>{main};
            var state=Settings;
            var last=state?state.Previous:default;
            var oldSetup=EditorSceneManager.GetSceneManagerSetup();
            var catalogBefore=EditorJsonUtility.ToJson(cat);
            var files=new Dictionary<string,Dictionary<string,Vector3>>();
            bool editing=false;
            running=true;
            try
            {
                Show("加载主场景和 64 个街区",.03f);
                foreach(var e in cat.街区)
                    if(!SceneManager.GetSceneByPath(e.场景路径).isLoaded)
                        added.Add(EditorSceneManager.OpenScene(e.场景路径,OpenSceneMode.Additive));
                SceneManager.SetActiveScene(main);
                Collect(files);
                if(!files.ContainsKey(Art+"Regions/R_Base.bwmesh"))throw new InvalidOperationException("缺少主干道路面。");
                if(!state)
                {
                    state=ScriptableObject.CreateInstance<HarbourRoadSettings>();
                    AssetDatabase.CreateAsset(state,SettingsPath);
                }
                editing=true;
                Show("从原始模型更新路缘、沿街立面、标线和碰撞",.15f);
                Import(files,next);
                state.Record(next,next.Equals(current)?last:current);
                PlaceStreetObjects(current,next,changed);
                UpdateMedians(main,next);
                Physics.SyncTransforms();
                PlaceEntrances(cat,current,next,changed);
                Physics.SyncTransforms();
                var result=Validate(next);
                Show("烘焙步行导航",.55f);
                var surface=Object.FindFirstObjectByType<NavMeshSurface>();
                if(!surface)throw new InvalidOperationException("场景缺少步行导航组件。");
                var saved=surface.navMeshData;
                surface.BuildNavMesh();
                if(!surface.navMeshData)throw new InvalidOperationException("步行导航烘焙失败。");
                if(saved && AssetDatabase.Contains(saved))
                {
                    surface.RemoveData();
                    EditorUtility.CopySerialized(surface.navMeshData,saved);surface.navMeshData=saved;
                    surface.AddData(); EditorUtility.SetDirty(saved);AssetDatabase.SaveAssetIfDirty(saved);
                }
                Show("更新 M 键地图与街区编辑器底图",.66f);
                HarbourMapBaker.Bake();
                Show("烘焙全城遮挡剔除",.77f);
                StaticOcclusionCulling.smallestOccluder=4;
                StaticOcclusionCulling.smallestHole=.25f;
                StaticOcclusionCulling.backfaceThreshold=100;
                StaticOcclusionCulling.Compute();
                Show("保存道路与街区",.96f);
                EditorUtility.SetDirty(cat);AssetDatabase.SaveAssetIfDirty(cat);
                EditorUtility.SetDirty(state);AssetDatabase.SaveAssetIfDirty(state);
                foreach(var s in changed)
                {
                    EditorSceneManager.MarkSceneDirty(s);
                    if(!EditorSceneManager.SaveScene(s))throw new IOException("保存失败 "+s.name);
                }
                for(int i=0;i<SceneManager.sceneCount;i++)
                {
                    var s=SceneManager.GetSceneAt(i);
                    if(s.isDirty)EditorSceneManager.SaveScene(s);
                }
                Debug.Log("[灰潮港] "+next+" | "+result+"\n"+HarbourTour.Audit());
                return next+"  已保存\n"+result;
            }
            catch
            {
                if(editing)
                {
                    Import(files,current);
                    state.Record(current,last);EditorUtility.SetDirty(state);AssetDatabase.SaveAssetIfDirty(state);
                    EditorJsonUtility.FromJsonOverwrite(catalogBefore,cat);
                    EditorUtility.SetDirty(cat);AssetDatabase.SaveAssetIfDirty(cat);
                    // No user edits were pending at entry. Discard our unsaved scene changes.
                    foreach(var s in added)if(s.isLoaded)EditorSceneManager.CloseScene(s,true);
                    added.Clear();
                    EditorSceneManager.OpenScene(main.path,OpenSceneMode.Single);
                    EditorSceneManager.RestoreSceneManagerSetup(oldSetup);
                }
                throw;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
                running=false;
                foreach(var s in added) if(s.isLoaded)EditorSceneManager.CloseScene(s,true);
                if(main.IsValid()&&main.isLoaded) SceneManager.SetActiveScene(main);
                SceneView.RepaintAll();
            }
        }

        static void Show(string step,float t)=>EditorUtility.DisplayProgressBar("灰潮港  /  城市道路编辑器",step,t);
        static bool InBand(Bounds b) => (b.max.x>-36 && b.min.x<36 && b.max.z>-326 && b.min.z<326)
                                      || (b.max.z>-36 && b.min.z<36 && b.max.x>-326 && b.min.x<326);
        static void Collect(Dictionary<string,Dictionary<string,Vector3>> files)
        {
            void Add(Mesh m,Transform t)
            {
                if(!m || !InBand(new Bounds(t.TransformPoint(m.bounds.center),m.bounds.size)))return;
                var path=AssetDatabase.GetAssetPath(m);
                if(!path.StartsWith(Art+"Regions/R_") && path!=Art+"Districts/BW00.bwmesh" && path!=Art+"Districts/BW02.bwmesh")return;
                if (!path.EndsWith(".bwmesh")||m.name.Length<3)return;
                var id=m.name.Substring(0,m.name.Length-2);
                if(!files.TryGetValue(path,out var offsets))files.Add(path,offsets=new());
                if(offsets.TryGetValue(id,out var old)&&(old-t.position).sqrMagnitude>.01f)
                    throw new InvalidOperationException("沿街合并模型有多个不同原点，无法安全修改 "+path+" "+id);
                offsets[id]=t.position;
            }
            foreach(var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None))Add(f.sharedMesh,f.transform);
            foreach(var c in Object.FindObjectsByType<MeshCollider>(FindObjectsInactive.Include,FindObjectsSortMode.None))Add(c.sharedMesh,c.transform);
        }

        static void Import(Dictionary<string,Dictionary<string,Vector3>> files,AvenueLayout layout)
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach(var pair in files)
                {
                    var imp=AssetImporter.GetAtPath(pair.Key) as BreakwaterImporter;
                    if(!imp)throw new IOException(pair.Key);
                    var entries=pair.Value.OrderBy(x=>x.Key).Select(x=>new AvenuePivot{id=x.Key,origin=x.Value}).ToArray();
                    if(!imp.SetRoads(layout,entries)) continue;
                    EditorUtility.SetDirty(imp);
                    AssetDatabase.WriteImportSettingsIfDirty(pair.Key);
                    AssetDatabase.ImportAsset(pair.Key,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
                }
            }
            finally{AssetDatabase.StopAssetEditing();}
        }

        static void PlaceStreetObjects(AvenueLayout from,AvenueLayout to,HashSet<Scene> changed)
        {
            Vector3 Warp(Vector3 v)=>to.Map(from.Map(v,true));
            var moved=new HashSet<Transform>();
            foreach(var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                if(!f.sharedMesh || !f.sharedMesh.name.EndsWith("_0"))continue;
                var t=f.transform.parent;
                if(!t || moved.Contains(t) || !AssetDatabase.GetAssetPath(f.sharedMesh).EndsWith("/BWShared.bwmesh"))continue;
                if(f.sharedMesh.name=="S000_0")
                    t.localScale*=to.BadgeScale/from.BadgeScale;
                else
                {
                    var next=Warp(t.position);
                    if((t.position-next).sqrMagnitude<1e-9f)continue;
                    t.position=next;
                }
                moved.Add(t);changed.Add(t.gameObject.scene);
            }
            foreach(var box in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var t=box.transform;
                if(moved.Contains(t) || t.root.name.Contains("载具"))continue;
                var f=t.GetComponentInChildren<MeshFilter>(true);
                if(!f||!f.sharedMesh||!AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(Art+"Regions/"))continue;
                var a=t.TransformPoint(box.center-box.size*.5f);
                var b=t.TransformPoint(box.center+box.size*.5f);
                var lo=Warp(a);var hi=Warp(b);
                if((lo-a).sqrMagnitude+(hi-b).sqrMagnitude<1e-9f)continue;
                lo=t.InverseTransformPoint(lo);hi=t.InverseTransformPoint(hi);
                box.center=(lo+hi)*.5f;box.size=hi-lo;changed.Add(box.gameObject.scene);
            }
            foreach(var lod in Object.FindObjectsByType<LODGroup>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var f=lod.GetComponentInChildren<MeshFilter>(true);
                if(!f||!f.sharedMesh||!AssetDatabase.GetAssetPath(f.sharedMesh).StartsWith(Art+"Regions/"))continue;
                if(!InBand(new Bounds(f.transform.TransformPoint(f.sharedMesh.bounds.center),f.sharedMesh.bounds.size)))continue;
                lod.RecalculateBounds();changed.Add(lod.gameObject.scene);
            }
            var car=Object.FindObjectsByType<TideCar>(FindObjectsInactive.Include,FindObjectsSortMode.None).FirstOrDefault(x=>x.name.Contains("十字路口"));
            if(car)
            {
                car.transform.position=to.Car;
                if(PrefabUtility.IsPartOfPrefabInstance(car))PrefabUtility.RecordPrefabInstancePropertyModifications(car.transform);
            }
        }

        static void PlaceEntrances(HarbourRegionCatalog cat,AvenueLayout from,AvenueLayout to,HashSet<Scene> changed)
        {
            var marker=Object.FindObjectsByType<ArenaObject>(FindObjectsSortMode.None)
                .FirstOrDefault(x=>x.类型==Role.出生点 && x.gameObject.scene.path==HarbourRegionSplitter.ScenePath);
            if(marker)marker.transform.position=to.Entry;
            foreach(var r in Object.FindObjectsByType<HarbourRegion>(FindObjectsSortMode.None))
            {
                if(!r.测试出生点)continue;
                var point=r.测试出生点.position;
                var dest=to.Map(from.Map(point,true));
                if((dest-point).sqrMagnitude<1e-8f)continue;
                r.测试出生点.position=dest;
                cat.Find(r.列,r.行).测试出生点=dest;
                changed.Add(r.gameObject.scene);
            }
        }
        static void UpdateMedians(Scene main,AvenueLayout layout)
        {
            var root=main.GetRootGameObjects().FirstOrDefault(x=>x.name==MedianRoot);
            if(root)Object.DestroyImmediate(root);
            foreach(bool east in new[]{true,false})
            {
                var road=layout.Along(east);
                if(!road.median)continue;
                if(!root) root=new GameObject(MedianRoot);
                for(int i=0;i<HarbourGrid.Blocks;i++)
                {
                    var (a,b)=AvenueGeometry.Span(layout,east,i);
                    a+=i==4?5.57f:4.69f;
                    b-=i==3?5.57f:4.69f;
                    var block=new GameObject((east?"东西":"南北")+" · "+(i+1));
                    block.transform.SetParent(root.transform);
                    block.transform.SetPositionAndRotation(east?new Vector3((a+b)/2,.17f,0):new Vector3(0,.17f,(a+b)/2),Quaternion.Euler(0,east?90:0,0));
                    block.AddComponent<BoxCollider>().size=new Vector3(road.Island*2,.34f,b-a);
                }
            }
        }
        public static string Validate(AvenueLayout layout)
        {
            int count=0,miss=0,hits=0;
            var overlaps=new Collider[12];string sample="";
            foreach(bool east in new[]{true,false})
            {
                var road=layout.Along(east);
                for(int j=0;j<road.EachWay;j++)foreach(int s in new[]{-1,1})
                for(int k=-640;k<=640;k++)
                {
                    float u=road.Center(j)*s;
                    Vector3 p=east?new Vector3(k*.5f,0,u):new Vector3(u,0,k*.5f);
                    count++;
                    if(!Physics.Raycast(p+Vector3.up*.08f,Vector3.down,.2f,~0,QueryTriggerInteraction.Ignore))miss++;
                    int n=Physics.OverlapBoxNonAlloc(p+Vector3.up*1.2f,east?new Vector3(.253f,1.06f,1.11f):new Vector3(1.11f,1.06f,.253f),overlaps,Quaternion.identity,~0,QueryTriggerInteraction.Ignore);
                    for(int i=0;i<n;i++)
                    {
                        var c=overlaps[i];if(c.GetComponentInParent<TideCar>())continue;
                        if(hits++==0)sample="  "+c.name+" "+p;
                    }
                }
            }
            return $"路面采样 {count}    缺口 {miss}    静态占道 {hits}"+sample;
        }
    }
}
