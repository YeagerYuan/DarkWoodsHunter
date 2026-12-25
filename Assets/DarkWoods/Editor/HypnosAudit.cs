using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using Object=UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    // OpenPreviewScene never replaces the artist's active scene. No Apply, SetDirty or SaveAssets.
    public static class HypnosAudit
    {
        const string PathPort="Assets/DarkWoods/Game/Scenes/修普诺斯港.unity";
        const string Library="Assets/DarkWoods/Game/Resources/PortArt/";
        const string Folder="Library/HypnosAudit/";
        static readonly string[] Codes={"Sonny01B","T20","B03","B04","C03","C04"};
        static void Require(bool value,string what)
        {
            if(!value)throw new InvalidDataException("修普诺斯港校验失败 · "+what);
        }
        static GameObject Temp(Scene s,string label)
        {
            var obj=EditorUtility.CreateGameObjectWithHideFlags(label,HideFlags.HideAndDontSave);
            SceneManager.MoveGameObjectToScene(obj,s);
            return obj;
        }
        static void Picture(Scene s,string label,Vector3 eye, Vector3 target, float fov, Color ground, bool sky=false)
        {
            if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
            var src=Temp(s,label);
            var cam=src.AddComponent<Camera>();
            cam.enabled=false;
            cam.cameraType=CameraType.Preview;
            cam.overrideSceneCullingMask=EditorSceneManager.GetSceneCullingMask(s);
            cam.clearFlags=sky?CameraClearFlags.Skybox:CameraClearFlags.SolidColor;
            cam.backgroundColor=ground;
            cam.allowHDR=true;
            cam.allowMSAA=true;
            cam.fieldOfView=fov;
            cam.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(target-eye));
            cam.nearClipPlane=.011f;cam.farClipPlane=580;
            // The studio uses a local highlight roll-off. Level shots use the regular project path.
            var prev=RenderTexture.active;
            var shoulder=AssetDatabase.LoadAssetAtPath<Shader>("Assets/DarkWoods/Editor/HypnosPreview.shader");
            Require(shoulder && shoulder.isSupported && !ShaderUtil.ShaderHasError(shoulder),"棚拍预览着色器");
            var hdr=!sky && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGBHalf);
            var roll=hdr ? new Material(shoulder){hideFlags=HideFlags.HideAndDontSave} : null;
            var rt=RenderTexture.GetTemporary(3072,1728,24,hdr?RenderTextureFormat.ARGBHalf:RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default);
            var output=RenderTexture.GetTemporary(1536,864,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default);
            var pixels=new Texture2D(output.width,output.height,TextureFormat.RGB24,false);
            try
            {
                cam.aspect=(float)rt.width/rt.height;
                cam.targetTexture=rt;
                cam.Render();
                // The first draw in a preview scene can be consumed by the editor sky.
                cam.Render();
                if(roll)Graphics.Blit(rt,output,roll,0);
                else Graphics.Blit(rt,output);
                RenderTexture.active=output;
                pixels.ReadPixels(new Rect(0,0,output.width,output.height),0,0);
                pixels.Apply(false,false);
                var raw=pixels.GetRawTextureData<byte>();
                byte lo=255,hi=0;
                for(int i=0;i<raw.Length;i+=101)
                {
                    if(raw[i]<lo)lo=raw[i];
                    if(raw[i]>hi)hi=raw[i];
                }
                Require(hi-lo>10,label+" 输出无明暗变化");
                File.WriteAllBytes(Folder+label+".png",pixels.EncodeToPNG());
            }
            finally
            {
                cam.targetTexture=null;RenderTexture.active=prev;
                if(roll)Object.DestroyImmediate(roll);
                Object.DestroyImmediate(pixels);
                RenderTexture.ReleaseTemporary(output);RenderTexture.ReleaseTemporary(rt);Object.DestroyImmediate(src);
            }
        }
        static void Fill(Scene s,Vector3 direction,Color hue,float power)
        {
            var obj=Temp(s,"棚灯");
            var lamp=obj.AddComponent<Light>();lamp.type=LightType.Directional;lamp.color=hue;lamp.intensity=power;
            obj.transform.rotation=Quaternion.LookRotation(direction);
            lamp.shadows=power>1?LightShadows.Soft:LightShadows.None;
        }
        // Round the floor into a continuous wall so both camera angles see a full backdrop.
        static Mesh Sweep(float radius)
        {
            const int sides=80, rings=15;
            int stride=sides+1;
            var mesh=new Mesh{name="检验棚 · 弧形背景",hideFlags=HideFlags.HideAndDontSave};
            var points=new Vector3[stride*rings+1];
            var normals=new Vector3[points.Length];
            var uv=new Vector2[points.Length];
            var faces=new int[sides*(1+2*(rings-1))*3];
            int idx=0;
            normals[0]=Vector3.up;
            for(int j=0;j<rings;j++)
            {
                float theta=Mathf.Min(1f,(float)j/(rings-2))*Mathf.PI*.5f;
                float r=radius*(1+.53f*Mathf.Sin(theta));
                float h=j==rings-1 ? 2.75f*radius : radius*.53f*(1-Mathf.Cos(theta));
                float arc=j==rings-1 ? 4.1f*radius : radius*(1+.53f*theta);
                for(int i=0;i<=sides;i++)
                {
                    float a=2*Mathf.PI*i/sides;
                    var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                    int t=j*stride+1+i;
                    points[t]=r*radial+h*Vector3.up;
                    normals[t]=Mathf.Cos(theta)*Vector3.up-Mathf.Sin(theta)*radial;
                    uv[t]=new Vector2(radial.x,radial.z)*arc*.52f;
                    if(i==sides)continue;
                    if(j==0){faces[idx++]=0;faces[idx++]=t+1;faces[idx++]=t;}
                    else
                    {
                        faces[idx++]=t-stride; faces[idx++]=t-stride+1; faces[idx++]=t;
                        faces[idx++]=t; faces[idx++]=t-stride+1; faces[idx++]=t+1;
                    }
                }
            }
            mesh.vertices=points;mesh.normals=normals;mesh.uv=uv;mesh.triangles=faces;
            mesh.RecalculateTangents();mesh.RecalculateBounds();
            return mesh;
        }
        static void InspectModel(string code,StringBuilder log)
        {
            var s=EditorSceneManager.NewPreviewScene();
            Material lamp=null,slab=null;
            Mesh sweep=null;
            try
            {
                var src=AssetDatabase.LoadAssetAtPath<GameObject>(Library+code+".prefab");
                Require(src,code+" 预制体");
                var model=(GameObject)PrefabUtility.InstantiatePrefab(src,s);
                var renderers=model.GetComponentsInChildren<MeshRenderer>(true);
                Require(renderers.Length>0,code+" 无渲染器");
                var bounds=renderers[0].bounds;
                int slots=0,tris=0;
                foreach(var r in renderers)
                {
                    var mesh=r.GetComponent<MeshFilter>().sharedMesh;
                    Require(mesh && mesh.subMeshCount==r.sharedMaterials.Length && r.sharedMaterials.All(m=>m && m.shader && !ShaderUtil.ShaderHasError(m.shader)),code+" / "+r.name);
                    slots+=mesh.subMeshCount;
                    for(int i=0;i<mesh.subMeshCount;i++)tris+=(int)mesh.GetIndexCount(i)/3;
                    bounds.Encapsulate(r.bounds);
                }
                log.AppendLine($"{code}  {renderers.Length} 件  {slots} 槽  {tris} 三角面  尺寸 {bounds.size:F3}");
                bool car=code[0]=='C';
                Fill(s,car?new Vector3(.88f,-1,-.32f):new Vector3(.7f,-1,-.5f),new Color(1,.89f,.77f),car?1.52f:1.68f);
                Fill(s,new Vector3(-.25f,-.25f,1),new Color(.57f,.76f,1),1.15f);
                Fill(s,new Vector3(-1,-.5f,-1),new Color(.61f,.74f,.81f),.47f);
                if(code=="T20")
                {
                    var shader=Resources.Load<Shader>("DarkWoodsVFX/NexusLens");
                    Require(shader && shader.isSupported && !ShaderUtil.ShaderHasError(shader),"红绿灯着色器");
                    lamp=new Material(shader){hideFlags=HideFlags.HideAndDontSave};
                    foreach(var r in renderers.Where(m=>m.name.StartsWith("Lamp_",StringComparison.Ordinal)))
                    {
                        int side=r.name[5]-'0';
                        char channel=r.name[7];
                        var c=channel=='R'?new Color(1,.016f,.004f,1):channel=='Y'?new Color(1,.57f,.014f,0):new Color(.01f,1,.37f,0);
                        var center=r.localBounds.center;
                        var state=new MaterialPropertyBlock();
                        r.sharedMaterial=lamp;
                        state.SetColor("_Signal",c);
                        state.SetVector("_CenterRadius",new Vector4(center.x,center.y,center.z,Mathf.Max(.01f,r.bounds.extents.y)));
                        state.SetVector("_LensNormal",Quaternion.AngleAxis(side*90,Vector3.up)*Vector3.forward);
                        r.SetPropertyBlock(state);
                    }
                }
                var aim=bounds.center;
                var direction=(code=="T20"?new Vector3(.36f,.22f,1):code[0]=='S'?new Vector3(.57f,.17f,1):new Vector3(-1,.34f,.78f)).normalized;
                var rot=Quaternion.LookRotation(-direction);
                var tan=Mathf.Tan(18*Mathf.Deg2Rad);
                float distance=0;
                foreach(var r in renderers)
                for(int i=0;i<8;i++)
                {
                    var e=r.bounds.extents;
                    var q=Quaternion.Inverse(rot)*(r.bounds.center-aim+new Vector3((i&1)==0?e.x:-e.x,(i&2)==0?e.y:-e.y,(i&4)==0?e.z:-e.z));
                    distance=Mathf.Max(distance,Mathf.Max(Mathf.Abs(q.x)*.5625f,Mathf.Abs(q.y))*1.075f/tan-q.z);
                }
                var bg=new Color(.17f,.215f,.27f);
                if(code[0]=='C'||code[0]=='B')
                {
                    var plane=Temp(s,"检验地面");
                    var mesh=plane.AddComponent<MeshFilter>();
                    mesh.sharedMesh=sweep=Sweep(car?6.4f:3.05f);
                    slab=new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/DarkWoods/Game/Art/HypnosPort/Finish/Slab.mat")){hideFlags=HideFlags.HideAndDontSave};
                    slab.SetTextureScale("_BaseMap",Vector2.one);
                    slab.SetColor("_BaseColor",new Color(.27f,.34f,.39f));
                    var surface=plane.AddComponent<MeshRenderer>();
                    surface.sharedMaterial=slab;
                    surface.shadowCastingMode=ShadowCastingMode.Off;
                    plane.transform.position=new Vector3(0,-.001f,0);
                }
                Picture(s,code,aim+direction*distance,aim,36,bg);
                var focus=code=="T20"?new Vector3(.25f,1.33f,2.35f):code[0]=='S'?new Vector3(0,.031f,.053f):aim;
                var dist=code=="T20"?6.4f:code[0]=='S'?.56f:distance*.57f;
                Picture(s,code+"_detail",focus+new Vector3(.41f,.1f,1).normalized*dist,focus,38,bg);
            }
            finally
            {
                EditorSceneManager.ClosePreviewScene(s);
                if(lamp)Object.DestroyImmediate(lamp);
                if(slab)Object.DestroyImmediate(slab);
                if(sweep)Object.DestroyImmediate(sweep);
            }
        }
        static void InspectPort(StringBuilder log)
        {
            var scene=EditorSceneManager.OpenPreviewScene(PathPort);
            try
            {
                var roots=scene.GetRootGameObjects();
                T[] Get<T>() where T:Component => roots.SelectMany(r=>r.GetComponentsInChildren<T>(true)).ToArray();
                var map=Get<HypnosPort>().Single();
                var arena=Get<Arena>().Single();
                Require(arena.library && arena.balance && map.塔门,"场景配置");
                Require(Get<Transform>().All(t=>GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0),"脚本丢失");
                Require(Get<MeshFilter>().All(f=>f.sharedMesh),"网格丢失");
                Require(Get<MeshRenderer>().All(r=>r.sharedMaterials.All(m=>m && m.shader)),"材质丢失");
                var district=Get<PortDistrict>().Single();
                Require(map.战场.Length==0 && map.提示牌.Length==0,"旧传送口或路标仍在使用");
                Require(district.工厂大门 && district.工厂大门.左扇 && district.工厂大门.右扇 && district.铸造场副本 &&
                    district.铸造场副本.炉体 && district.铸造场副本.待机外壳 && district.铸造场副本.内闸 && district.炉外存档点 && district.炉心位置,"铸造厂");
                Require(district.路口 && district.路口.街区战 && district.路口存档点 && district.接驳机 && district.着陆点,"交通中枢与停机坪");
                var faces=district.路口.灯面;
                Require(faces!=null && faces.Length==4 && faces.All(f=>f!=null && f.核心 && f.灯!=null &&
                    f.灯.Length==3 && f.灯.All(l=>l)) && faces.SelectMany(f=>f.灯).Distinct().Count()==12,
                    "交通中枢应保留四组独立的三色战斗灯和命中区");
                Require(!Get<Transform>().Any(t=>t.parent && t.parent.name.Contains("机修站") &&
                    (t.name=="交通灯" || t.name=="信号箱")), "机修站残留前置装饰信号灯");
                Require(SonnyVoiceBank.Load() && SonnyVoiceBank.Load().Current!=null,"开场声音");
                Require(map.甲板炮.Length==2 && map.甲板炮.All(x=>x && x.喷口) && map.船上核心.Length==2 && map.船上核心.All(x=>x),"舰炮与核心");
                Require(map.闸门.All(g=>g.防爆门) && map.开关.All(c=>c.按钮 && c.门 && new SerializedObject(c.门).FindProperty("移动门体").objectReferenceValue && c.门.颜色==c.按钮.颜色 && c.按钮.绑定门.Contains(c.门)),"开关与门绑定");
                var roads=Get<RoadTraining>();
                foreach(var room in map.遭遇)
                {
                    var gate=room.波次;
                    Require(room.触发区.中心 && gate && gate.IsPrimary && gate.TotalWaves>0,"遭遇与主门 "+room.编号);
                    var road=roads.SingleOrDefault(r=>r.主门==gate);
                    if(road)
                        Require(road.编号==room.编号 && gate.等待外部达成 && road.波次.Length>0,"道路训练 "+room.编号);
                    else
                        Require(gate.波次.All(w=>w.怪物清单.Any(g=>g.怪物 && g.数量>0)),"怪物波次 "+room.编号);
                }
                Require(map.记忆体.Length>0 && map.记忆体.All(m=>m && m.复活位置 && m.屏幕),"记忆体引用");
                log.AppendLine($"地物 {Get<Transform>().Length}  碰撞体 {Get<Collider>().Length}  波次 {map.遭遇.Sum(x=>x.波次.TotalWaves)}  开关 {map.开关.Length}  记忆体 {map.记忆体.Length}");
                var sky=new Color(.58f,.65f,.73f);
                Picture(scene,"01_Gate",new Vector3(0,1.61f,-27),new Vector3(0,4,4),67,sky,true);
                Picture(scene,"02_Pump",new Vector3(-29,1.65f,44),new Vector3(-9,6.2f,56),71,sky,true);
                Picture(scene,"03_Deck",new Vector3(109,1.61f,7),new Vector3(113,4,-25),61,sky,true);
                Picture(scene,"04_Vault",new Vector3(0,1.61f,290),new Vector3(0,17,321),71,sky,true);
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
        public static void Run()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)throw new InvalidOperationException("请等脚本编译完成并退出播放");
            bool asyncCompilation=ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation=false;
                RunSync();
            }
            finally { ShaderUtil.allowAsyncCompilation=asyncCompilation; }
        }
        static void RunSync()
        {
            Directory.CreateDirectory(Folder);
            var log=new StringBuilder($"{DateTime.Now:O}  Unity {Application.unityVersion}  {SystemInfo.graphicsDeviceName}\n");
            int errors=0;
            void Audit(Action work)
            {
                try{work();}catch(Exception ex){errors++;log.AppendLine(ex.ToString());Debug.LogException(ex);}
                File.WriteAllText(Folder+"audit.txt",log.ToString());
            }
            Audit(()=>InspectPort(log));
            foreach(var code in Codes)Audit(()=>InspectModel(code,log));
            Require(errors==0,"详见 "+Folder+"audit.txt");
            File.AppendAllText(Folder+"audit.txt","PASS\n");
            Debug.Log("修普诺斯港校验完成 "+Path.GetFullPath(Folder));
        }
    }
}
