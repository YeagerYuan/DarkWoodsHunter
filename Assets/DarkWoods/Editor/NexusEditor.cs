using System;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static class NexusEditor
    {
        internal const string Config="Assets/DarkWoods/Game/Data/交通中枢怪.asset";
        const string Model="Assets/DarkWoods/Game/Prefabs/交通中枢怪.prefab";
        const string Materials="Assets/DarkWoods/Game/Prefabs/交通中枢材质";
        [MenuItem("工具/灰潮港/交通中枢怪参数",false,2)]
        public static void SelectConfig()
        {
            DarkWoodsWorkshop.OpenNexus();
        }
        static Material Surface(string id,Color color,float metal=0,float brightness=0)
        {
            string path=Materials+"/"+id+".mat";
            var m=AssetDatabase.LoadAssetAtPath<Material>(path);
            if(m)return m;
            m=new Material(Shader.Find("Universal Render Pipeline/Lit")) {name=id};
            m.SetColor("_BaseColor",color);
            m.SetFloat("_Metallic",metal);m.SetFloat("_Smoothness",.39f);
            if(brightness>0)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor",color.linear*brightness);
                m.globalIlluminationFlags=MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            AssetDatabase.CreateAsset(m,path);return m;
        }
        static GameObject Part(Transform parent,string id,Vector3 p,Vector3 size,Material m,PrimitiveType form=PrimitiveType.Cube,bool hit=false)
        {
            var part=GameObject.CreatePrimitive(form);part.name=id;
            part.transform.SetParent(parent,false);part.transform.localPosition=p;part.transform.localScale=size;
            part.GetComponent<MeshRenderer>().sharedMaterial=m;
            if(!hit)Object.DestroyImmediate(part.GetComponent<Collider>());
            return part;
        }
        static Transform Anchor(Transform parent,string id,float yaw=0)
        {
            var t=new GameObject(id).transform;t.SetParent(parent,false);
            t.localRotation=Quaternion.Euler(0,yaw,0);return t;
        }
        static void Assemble(TrafficNexus n)
        {
            if(!AssetDatabase.IsValidFolder(Materials))AssetDatabase.CreateFolder("Assets/DarkWoods/Game/Prefabs","交通中枢材质");
            n.黑=Surface("石墨钢",new Color(.12f,.15f,.17f),.68f);
            var steel=Surface("冷铸铁",new Color(.37f,.42f,.44f),.71f);
            var orange=Surface("工程黄",new Color(.91f,.58f,.056f),.4f);
            n.暗灯=Surface("熄灯",new Color(.043f,.07f,.09f),.18f);
            n.红=Surface("禁行",new Color(1,.045f,.02f),.08f,4.2f);
            n.绿=Surface("通行",new Color(.04f,1,.48f),.08f,3.2f);
            n.黄=Surface("准备",new Color(1,.62f,.018f),.08f,3.35f);
            n.蓝=Surface("蓝色识别灯",new Color(.02f,.39f,1),.08f,3.25f);
            n.白=Surface("追踪白光",new Color(.87f,.96f,1),.06f,3.5f);
            n.红漆=Surface("朱红车漆",new Color(.91f,.067f,.024f),.24f,.23f);
            n.蓝漆=Surface("钴蓝车漆",new Color(.04f,.31f,.98f),.24f,.23f);
            var body=n.机体=Anchor(n.transform,"悬浮信号塔");
            body.localPosition=new Vector3(0,7.65f,0);
            Part(body,"装甲塔芯",Vector3.zero,new(3.64f,6.34f,3.64f),n.黑,PrimitiveType.Cube,true);
            var rotor=n.转子=Anchor(body,"悬浮转子");
            for(int i=-1;i<=1;i+=2)
            {
                Part(body,"法兰",new(0,3.17f*i,0),new(4.31f,.23f,4.31f),steel);
                Part(body,"警戒框",new(0,3.32f*i,0),new(4.25f,.095f,4.25f),orange);
                Part(body,"磁轴",new(0,3.46f*i,0),new(3.64f,.14f,3.64f),n.黑,PrimitiveType.Cylinder);
                Part(body,"电弧",new(0,3.61f*i,0),new(2.75f,.04f,2.75f),n.黄,PrimitiveType.Cylinder);
                Part(body,"轴帽",new(0,3.73f*i,0),new(2.36f,.095f,2.36f),n.黑,PrimitiveType.Cylinder);
            }
            for(int i=0;i<12;i++)
            {
                var ring=Anchor(rotor,"转子叶片",30*i);
                Part(ring,"弧段",new(0,-3.52f,2.42f),new(1.14f,.28f,.38f),i%3==0?orange:n.黑);
                Part(ring,"指示",new(0,-3.53f,2.62f),new(.66f,.052f,.05f),n.黄);
            }
            n.灯面=new TrafficNexus.Face[4];
            for(int i=0;i<4;i++)
            {
                var group=Anchor(body,new[]{"北","东","南","西"}[i]+"面信号",i*90);
                var face=n.灯面[i]=new TrafficNexus.Face {灯=new MeshRenderer[3]};
                Part(group,"灯座",new(0,0,1.94f),new(2.6f,6.11f,.3f),n.黑);
                Part(group,"侧柱",new(1.84f,0,1.84f),new(.46f,6.17f,.46f),steel).transform.localRotation=Quaternion.Euler(0,45,0);
                foreach(int side in new[]{-1,1})
                {
                    Part(group,"导轨",new(1.37f*side,0,1.96f),new(.13f,6.12f,.2f),orange);
                    for(int j=0;j<5;j++)
                        Part(group,"锁扣",new(1.56f*side,1.38f*(j-2),1.91f),new(.23f,.32f,.18f),n.黑);
                }
                for(int k=0;k<3;k++)
                {
                    float y=(1-k)*1.95f;
                    var bezel=Part(group,"灯圈",new(0,y,2.16f),new(1.86f,.102f,1.86f),steel,PrimitiveType.Cylinder);
                    bezel.transform.localRotation=Quaternion.Euler(90,0,0);
                    var socket=Part(group,"胶圈",new(0,y,2.25f),new(1.74f,.085f,1.74f),n.暗灯,PrimitiveType.Cylinder);
                    socket.transform.localRotation=bezel.transform.localRotation;
                    var lamp=Part(group,new[]{"红灯核心","黄灯","绿灯"}[k],new(0,y,2.34f),new(1.55f,1.55f,.59f),k==1?n.黄:n.暗灯,PrimitiveType.Sphere);
                    face.灯[k]=lamp.GetComponent<MeshRenderer>();
                    var col=lamp.AddComponent<BoxCollider>();col.size=new Vector3(.94f,.94f,1);
                    if(k==0)face.核心=col;
                    Part(group,"遮光罩",new(0,y+.94f,2.47f),new(1.96f,.082f,.85f),n.黑);
                }
            }
        }
        public static string Install()
        {
            Scene scene=SceneManager.GetActiveScene();
            if(Application.isPlaying||scene.path!=Arena.NexusScene||scene.isDirty||SceneManager.sceneCount!=1)
                throw new InvalidOperationException("请先保存并单独打开交通中枢。");
            if(Object.FindFirstObjectByType<TrafficNexus>())return "场景已放置";
            var settings=AssetDatabase.LoadAssetAtPath<TrafficNexusSettings>(Config);
            if(!settings){settings=ScriptableObject.CreateInstance<TrafficNexusSettings>();AssetDatabase.CreateAsset(settings,Config);}
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Model);
            if(!prefab)
            {
                var go=new GameObject("交通中枢怪");
                try{
                    var n=go.AddComponent<TrafficNexus>();n.配置=settings;
                    Assemble(n);
                    prefab=PrefabUtility.SaveAsPrefabAsset(go,Model);
                }finally{Object.DestroyImmediate(go);}
            }
            var obj=(GameObject)PrefabUtility.InstantiatePrefab(prefab,scene);
            EditorSceneManager.MarkSceneDirty(scene);
            if(!EditorSceneManager.SaveScene(scene))throw new InvalidOperationException("保存场景失败");
            AssetDatabase.SaveAssetIfDirty(settings);
            return obj.name+" @ "+obj.transform.position+"，阶段 "+settings.阶段.Length;
        }
    }
}
