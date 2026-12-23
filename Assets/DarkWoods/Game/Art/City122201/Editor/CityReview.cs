using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DarkWoods.City122201
{
    public static class CityReview
    {
        const string Output="CityQA/";
        static void Check(bool ok,string label)
        {
            File.AppendAllText(Output+"results.txt",(ok?"PASS ":"FAIL ")+label+"\n");
            if (!ok) throw new InvalidOperationException(label);
        }

        // Explicit graphics batch entry only. Never run on the user's interactive editor.
        public static void Run()
        {
            if (!Application.isBatchMode) throw new InvalidOperationException("仅允许本地批处理测试。");
            Directory.CreateDirectory(Output);
            File.WriteAllText(Output+"results.txt",Application.unityVersion+" "+SystemInfo.graphicsDeviceName+"\n");
            var scene=EditorSceneManager.OpenScene("Assets/DarkWoods/Game/Scenes/修普诺斯港.unity");
            var root=scene.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Transform>(true))
                .Single(t=>t.name=="25  交通中枢 · 十车道路口").parent;
            Physics.SyncTransforms();
            var previous=root.Find(CityAssembly.Group);
            var baseline=root.GetComponentsInChildren<Collider>(true)
                .Where(c=>!previous || !c.transform.IsChildOf(previous))
                .ToDictionary(c=>c,c=>(c.bounds,c.enabled,c.gameObject.activeInHierarchy));
            Capture("before");
            CityAssembly.Apply();
            Capture("after");
            var before=root.Find(CityAssembly.Group);
            var barrierShapes=before.GetComponentsInChildren<Collider>(true)
                .Select(c=>(c.bounds,c.enabled,c.gameObject.activeInHierarchy)).ToArray();
            var shape=before.GetComponentsInChildren<MeshFilter>().Select(m=>m.sharedMesh.vertexCount).ToArray();
            CityAssembly.Apply();
            Physics.SyncTransforms();
            var city=root.Find(CityAssembly.Group);
            var meshes=city.GetComponentsInChildren<MeshFilter>().Select(m=>m.sharedMesh).ToArray();
            Check(root.Cast<Transform>().Count(t=>t.name==CityAssembly.Group)==1 &&
                shape.SequenceEqual(meshes.Select(m=>m.vertexCount)),"rebuild count and vertex totals");
            Check(baseline.All(k=>k.Key && k.Key.enabled==k.Value.Item2 && k.Key.bounds==k.Value.Item1 &&
                k.Key.gameObject.activeInHierarchy==k.Value.Item3),"retained colliders "+baseline.Count);
            var cols=city.GetComponentsInChildren<Collider>();
            Check(cols.Select(c=>(c.bounds,c.enabled,c.gameObject.activeInHierarchy)).SequenceEqual(barrierShapes),
                "rebuild retains city collision volumes");
            Check(cols.All(c=>Mathf.Abs(c.bounds.center.x)-c.bounds.extents.x>29 &&
                Mathf.Abs(c.bounds.center.z-210)-c.bounds.extents.z>29),"no new walkable fringe / corridor / crossing / sea colliders "+cols.Length);
            foreach(var r in city.GetComponentsInChildren<Renderer>())
                if (r.name.StartsWith("封仓"))
                {
                    var b=r.bounds;
                    var hits=baseline.Keys.Where(c=>c.enabled && c.gameObject.activeInHierarchy &&
                        !c.isTrigger && c.bounds.Intersects(b) && c.bounds.max.y>1).Select(c=>c.name).Distinct();
                    File.AppendAllText(Output+"results.txt",r.name+" broad phase "+string.Join(",",hits)+"\n");
                }
            int count=0;
            void Track(Vector3 a,Vector3 b)
            {
                int steps=Mathf.CeilToInt(Vector3.Distance(a,b)/.4f);
                for(int i=0;i<=steps;i++)
                {
                    var at=Vector3.Lerp(a,b,(float)i/steps);
                    if(!Physics.Raycast(at+Vector3.up*.65f,Vector3.down,1.04f,~0,QueryTriggerInteraction.Ignore))
                        throw new Exception("missing road support "+at);
                    count++;
                }
            }
            Track(new Vector3(-79,0,0),new Vector3(-74,0,0));
            Track(new Vector3(0,5.5f,-73),new Vector3(0,0,-59));
            Track(new Vector3(69,0,0),new Vector3(98,0,0));
            Track(new Vector3(15,0,0),new Vector3(35,0,0));
            Track(new Vector3(-56,0,210),new Vector3(0,0,210));
            for(int i=0;i<4;i++)
            {
                Vector3 Corner(int j)=>new Vector3((j==0||j==3?-1:1)*21.07f,0,210+(j<2?1:-1)*21.07f);
                Track(Corner(i),Corner((i+1)%4));
            }
            Check(count>0,"ground samples "+count);
            var roadMeshes=root.Find("28  街道接缝与城市封锁").GetComponentsInChildren<MeshFilter>()
                .Where(m=>m.sharedMesh && m.sharedMesh.name.StartsWith("City05_Road")).ToArray();
            Check(roadMeshes.Length==10,"profiled connecting streets "+roadMeshes.Length);
            File.AppendAllText(Output+"results.txt",$"modules {meshes.Length} submeshes {meshes.Sum(m=>m.subMeshCount)} tris {meshes.Sum(m=>m.triangles.Length/3)} vertices {meshes.Sum(m=>m.vertexCount)}\n");
            var shader=AssetDatabase.LoadAssetAtPath<Shader>(CityAssembly.Folder+"PortStreet.shader");
            Check(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),"shader supported");
            File.AppendAllText(Output+"results.txt","DONE\n");
        }

        static void Capture(string stage)
        {
            var cam=new GameObject("05 测试机位").AddComponent<Camera>();
            cam.fieldOfView=65; cam.nearClipPlane=.15f; cam.farClipPlane=520;
            cam.useOcclusionCulling=false;
            var rt=RenderTexture.GetTemporary(960,540,24,RenderTextureFormat.ARGB32);
            var tex=new Texture2D(960,540,TextureFormat.RGB24,false);
            var old=RenderTexture.active;
            cam.targetTexture=rt;
            try
            {
                void Shot(string name,Vector3 at,Vector3 to,Vector3 delta)
                {
                    for(int i=0;i<16;i++)
                    {
                        float f=i/15f;
                        cam.transform.position=at+f*delta;
                        cam.transform.LookAt(to+f*delta*.72f);
                        cam.Render();
                        RenderTexture.active=rt;
                        tex.ReadPixels(new Rect(0,0,960,540),0,0);
                        tex.Apply();
                        File.WriteAllBytes(Output+stage+"-"+name+"-"+i.ToString("D2")+".jpg",tex.EncodeToJPG(93));
                    }
                }
                Shot("01-road",new Vector3(18,1.61f,-.4f),new Vector3(21,0,-1.2f),new Vector3(7,0,-1));
                Shot("02-joint",new Vector3(30,1.63f,-1),new Vector3(35,0,0),new Vector3(4,0,0));
                Shot("03-rise",new Vector3(0,6.97f,-73),new Vector3(0,0,-56),new Vector3(0,-2.5f,7));
                Shot("04-ship",new Vector3(97.5f,1.78f,7),new Vector3(70,2,14),new Vector3(0,0,13));
                Shot("05-quay",new Vector3(97.5f,2.1f,-10),new Vector3(70,1,-27),new Vector3(0,0,-10));
                Shot("06-port",new Vector3(-6,14,50),new Vector3(45,4,63),new Vector3(7,1,0));
                Shot("07-gate",new Vector3(-74,1.67f,0),new Vector3(-81,1,0),new Vector3(-2,0,0));
                for(int i=0;i<4;i++)
                {
                    int x=i==0||i==3?-1:1,z=i<2?1:-1;
                    Shot("08-N"+(i+1),new Vector3(7*x,1.74f,210+8*z),new Vector3(36*x,9,210+36*z),new Vector3(6*x,0,0));
                }
                Shot("09-cross",new Vector3(-4,2,166),new Vector3(0,5,210),new Vector3(0,0,10));
            }
            finally
            {
                cam.targetTexture=null;
                RenderTexture.active=old;
                RenderTexture.ReleaseTemporary(rt);
                UnityEngine.Object.DestroyImmediate(tex);
                UnityEngine.Object.DestroyImmediate(cam.gameObject);
            }
        }
    }
}
