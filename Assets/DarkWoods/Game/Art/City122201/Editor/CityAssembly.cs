using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DarkWoods.City122201
{
    // Editor-only. All dimensions in world metres. The scene is never saved by this tool.
    public static partial class CityAssembly
    {
        internal const string Art = "Assets/DarkWoods/Game/Art/";
        internal const string Folder = Art + "City122201/";
        const string Generated = Folder + "Generated";
        internal const string Group = "29  旧港街区 · 城市与护岸 122201";
        static readonly string[] Roads = { "HarbourTar", "StreetAmber", "StreetChalk", "TenLanes" };

        static Material Load(string path) => AssetDatabase.LoadAssetAtPath<Material>(path + ".mat")
            ?? throw new InvalidOperationException("缺少港区材质 " + path);

        [MenuItem("工具/修普诺斯港/05 重装道路、四角与护岸")]
        public static void Apply()
        {
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || !scene.isLoaded)
                throw new InvalidOperationException("请先退出播放，激活修普诺斯港或其测试副本。");
            var map = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                .Single(t => t.name == "25  交通中枢 · 十车道路口");
            var root = map.parent;
            var joins = root.Find("28  街道接缝与城市封锁");
            if (!joins || !root.Find("26  城市地基 · 护岸与街区") ||
                Vector3.Distance(map.position,new Vector3(0,0,210)) > .01f)
                throw new InvalidOperationException("请核对 25、26、28 区与中枢原点。");
            var replacements = Roads.ToDictionary(k => Load(Art+"PortDistrict/"+k), k => Load(Folder+"City_"+k));
            var tar=replacements[Load(Art+"PortDistrict/HarbourTar")];
            if (!AssetDatabase.IsValidFolder(Generated))
                AssetDatabase.CreateFolder(Folder.TrimEnd('/'), "Generated");

            Undo.IncrementCurrentGroup();
            int undo = Undo.GetCurrentGroup();
            Undo.SetCurrentGroupName("装配修普诺斯港街区");
            try
            {
                var old = root.Find(Group);
                if (old) Undo.DestroyObjectImmediate(old.gameObject);
                var city = new GameObject(Group).transform;
                city.SetParent(root, false);
                Undo.RegisterCreatedObjectUndo(city.gameObject, "创建街区");
                foreach (int sx in new[]{-1,1})
                    foreach (int sz in new[]{-1,1}) Corner(city,sx,sz);
                Quays(city);
                Yards(city);

                // Restrict replacements to the two known sections. No prefab or project-wide search.
                int slots = 0, strips = 0;
                foreach (var section in new[]{map,joins})
                foreach (var r in section.GetComponentsInChildren<MeshRenderer>(false))
                {
                    if (!r.enabled) continue;
                    var mats = r.sharedMaterials;
                    bool changed = false;
                    for (int j=0;j<mats.Length;j++)
                        if (mats[j] && replacements.TryGetValue(mats[j], out var aged))
                        {
                            mats[j]=aged;
                            slots++;
                            changed=true;
                        }
                    if (changed)
                    {
                        Undo.RecordObject(r,"旧化港区路面");
                        r.sharedMaterials=mats;
                        PrefabUtility.RecordPrefabInstancePropertyModifications(r);
                    }
                    if (section==joins && mats.Length>0 && mats[0]==tar &&
                        r.name!="斜街 · 焦炭巷" && r.name!="断桥引道")
                    {
                        Approach(city,r.GetComponent<MeshFilter>());
                        strips++;
                    }
                }
                EditorSceneManager.MarkSceneDirty(scene);
                Debug.Log($"05 城市装配完成，连接段 {strips}，本次替换材质槽 {slots}。请检查后手动保存。");
                Undo.CollapseUndoOperations(undo);
            }
            catch
            {
                Undo.RevertAllDownToGroup(undo);
                throw;
            }
        }

        // Preserve file IDs on rebuild. Never write to a mesh outside our private cache.
        static Mesh Persist(Mesh data,string key)
        {
            data.name="City05_"+key;
            var path=Generated+"/"+data.name+".asset";
            var existing=AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (!existing)
            {
                AssetDatabase.CreateAsset(data,path);
                return data;
            }
            EditorUtility.CopySerialized(data,existing);
            Object.DestroyImmediate(data);
            AssetDatabase.SaveAssetIfDirty(existing);
            return existing;
        }

        // One mesh per spatial module, one submesh per finish. No primitive objects or hidden colliders.
        sealed class Part
        {
            readonly List<Vector3> vertices = new();
            readonly Dictionary<string,List<int>> faces = new();
            readonly Transform node;
            public Part(Transform parent,string label,Vector3 origin, float yaw=0)
            {
                node=new GameObject(label).transform;
                node.SetParent(parent,false);
                node.SetPositionAndRotation(origin,Quaternion.Euler(0,yaw,0));
            }

            public void Box(string finish,float x,float y,float z,float w,float h,float d,float roll=0,float yaw=0)
                => Block(finish,new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.Euler(0,yaw,roll));

            public void Beam(string finish,Vector3 start,Vector3 end,float width,float height)
            {
                Vector3 axis=end-start;
                Block(finish,(start+end)*.5f,new Vector3(width,height,axis.magnitude),
                    Quaternion.LookRotation(axis,Vector3.up));
            }

            void Block(string finish,Vector3 c,Vector3 size,Quaternion rotation)
            {
                var x=rotation*Vector3.right*(size.x*.5f);
                var y=rotation*Vector3.up*(size.y*.5f);
                var z=rotation*Vector3.forward*(size.z*.5f);
                Quad(finish,c+x,y,z); Quad(finish,c-x,z,y);
                Quad(finish,c+y,z,x); Quad(finish,c-y,x,z);
                Quad(finish,c+z,x,y); Quad(finish,c-z,y,x);
            }

            void Quad(string finish,Vector3 c,Vector3 a,Vector3 b)
                => Panel(finish,c-a-b,c+a-b,c+a+b,c-a+b);

            public void Panel(string finish,Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                if (!faces.TryGetValue(finish,out var indices)) faces[finish]=indices=new List<int>();
                int i=vertices.Count;
                vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
                indices.Add(i); indices.Add(i+1); indices.Add(i+2);
                indices.Add(i); indices.Add(i+2); indices.Add(i+3);
            }

            public void Barrier(Vector3 center, Vector3 size)
            {
                var box=node.gameObject.AddComponent<BoxCollider>();
                box.center=center; box.size=size;
            }

            public void Finish(string key)
            {
                var mesh=new Mesh();
                if(vertices.Count>65534) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                mesh.SetVertices(vertices);
                mesh.subMeshCount=faces.Count;
                var mats=new List<Material>();
                foreach(var pair in faces)
                {
                    mesh.SetTriangles(pair.Value,mats.Count,false);
                    mats.Add(Load(pair.Key=="tar" ? Folder+"City_HarbourTar" : Art+"Tideworks/"+pair.Key));
                }
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                node.gameObject.AddComponent<MeshFilter>().sharedMesh=Persist(mesh,key);
                node.gameObject.AddComponent<MeshRenderer>().sharedMaterials=mats.ToArray();
            }
        }
    }
}
