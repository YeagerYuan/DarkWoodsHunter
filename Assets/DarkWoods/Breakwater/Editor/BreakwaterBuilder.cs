using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using DarkWoods;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

public static class BreakwaterBuilder
{
    public const string Root="Assets/DarkWoods/Breakwater/";
    public const string SceneFile="Assets/DarkWoods/Game/Scenes/灰潮港.unity";
    const string Props="Assets/DarkWoods/Art_交通中心/Materials/";
    const string NavFile=Root+"HarbourNav.asset";
    static readonly string[] Names={"中央路口","滨海树阵","街路骨架","九号潮闸","盐庭公园","地下停车场","建筑工地","边界空港","集装箱码头","北部城轨","城区楼群","海岬与群岛","闸体检修","风暴侵蚀","疏散口","港务配套","地勤站","淹没区","海啸防线","冲刷带","开放首层","外墙破裂"};
    [Serializable] class Row
    {
        public string key,zone,name,mat;
        public float[] origin,right,up,forward;
        public int tree;
    }
    [Serializable] class Fixture{public float[] pos,rgb;public float power;}
    [Serializable] class Registry{public Row[] objects;public Fixture[] lamps;}

    static Vector3 V(float[] a)=>new Vector3(a[0],a[1],a[2]);
    static GameObject Item(string name,Transform root=null)
    {
        var o=new GameObject(name);
        if(root)o.transform.SetParent(root,false);
        return o;
    }
    static T Require<T>(string path) where T:UnityEngine.Object
    {
        var data=AssetDatabase.LoadAssetAtPath<T>(path);
        if(!data) throw new FileNotFoundException(path);
        return data;
    }
    static Material Surface(string name,string shader,Texture texture)
    {
        string path=Root+name+".mat";
        var m=AssetDatabase.LoadAssetAtPath<Material>(path);
        if(!m){m=new Material(Require<Shader>(Root+shader+".shader"));AssetDatabase.CreateAsset(m,path);}
        m.SetTexture("_Tidal",texture);
        if(shader=="Breakwater") {m.enableInstancing=true;m.SetTexture("_Basin",AssetDatabase.LoadAssetAtPath<Cubemap>(Root+"Basin.asset"));}
        EditorUtility.SetDirty(m);
        return m;
    }
    static void Box(GameObject g,Vector3 center,Vector3 size)
    {
        var b=g.AddComponent<BoxCollider>();b.size=size;b.center=center;
    }
    static void Collision(GameObject o,Row row,Mesh hull,Bounds b)
    {
        if(hull){var mesh=o.AddComponent<MeshCollider>();mesh.sharedMesh=hull;return;}
        if(row.tree==1||row.key=="S003")
        {
            var pole=o.AddComponent<CapsuleCollider>();
            pole.radius=row.tree==1?.19f:.145f;
            pole.height=row.tree==1?3.33f:5.85f;
            pole.center=Vector3.up*pole.height*.5f;
        }
        else if(row.tree==2 && b.size.y>.1f)
        {
            if(row.key=="S004")
            {
                Box(o,new Vector3(0,2.53f,0),new Vector3(1.75f,.2f,3.9f));
                Box(o,new Vector3(-.66f,1.23f,0),new Vector3(.12f,2.46f,3.6f));
                Box(o,new Vector3(-.28f,.27f,0),new Vector3(.6f,.54f,2.5f));
            }
            else if(row.key=="S007")Box(o,b.center,new Vector3(.98f,1,2.05f));
            else Box(o,b.center,Vector3.Scale(b.size,new Vector3(.93f,.98f,.94f)));
        }
    }
    static void Assembly(Row row,Material mat,Transform district,Dictionary<string,Mesh> library)
    {
        var g=Item(row.key+"  "+row.name,district);
        var t=g.transform;
        Vector3 r=V(row.right),u=V(row.up),f=V(row.forward);
        t.SetPositionAndRotation(V(row.origin),Quaternion.LookRotation(f,u));
        t.localScale=new Vector3(Vector3.Dot(Vector3.Cross(r,u),f)<0?-r.magnitude:r.magnitude,u.magnitude,f.magnitude);
        Bounds b=library[row.key+"_0"].bounds;
        library.TryGetValue(row.key+"_3",out var hull);
        Collision(g,row,hull,b);
        var levels=new List<LOD>(3);
        bool tree=row.tree==1,prop=row.tree==2;
        bool longView=b.size.y>21||b.size.magnitude>145||row.zone=="00"||row.zone=="02"||row.zone=="05"||row.zone=="11"||b.size.x*b.size.z>1500;
        float near=tree?48:prop?19:row.zone=="03"?121:87;
        float middle=tree?118:prop?49:longView?236:172;
        float far=tree?258:prop?134:longView?3000:390;
        float factor=QualitySettings.lodBias/(2*Mathf.Tan(29.5f*Mathf.Deg2Rad));
        float size=Mathf.Min(Mathf.Max(1,b.size.magnitude),near*.88f/factor);
        for(int l=0;l<3;l++)
        {
            if(!library.TryGetValue(row.key+"_"+l,out var mesh))continue;
            var part=Item("LOD "+l,t);
            part.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=mat;
            renderer.shadowCastingMode=l==2&&(tree||prop)?ShadowCastingMode.Off:ShadowCastingMode.On;
            renderer.lightProbeUsage=LightProbeUsage.Off;
            renderer.reflectionProbeUsage=prop?ReflectionProbeUsage.Simple:ReflectionProbeUsage.Off;
            bool next=library.ContainsKey(row.key+"_"+(l+1));
            float cut=l==2?far:l==1?(next?middle:far):next?near:library.ContainsKey(row.key+"_2")?middle:far;
            var flags=StaticEditorFlags.OccludeeStatic;
            if(!tree&&!prop&&b.size.y>3.4f&&b.size.magnitude<145 && row.zone!="11" && row.zone!="19" && row.zone!="13")
                flags|=StaticEditorFlags.OccluderStatic;
            GameObjectUtility.SetStaticEditorFlags(part,flags);
            Renderer[] draw={renderer};
            // Only the colour/depth passes need the full street furniture and folded foliage.
            int shadowLod=tree ? 1 : 2;
            if((tree||prop) && l<shadowLod && library.TryGetValue(row.key+"_"+shadowLod,out var proxy)
                && proxy.GetIndexCount(0)*1.3f<mesh.GetIndexCount(0))
            {
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                var cast=Item("投影代理 "+l,t);
                cast.AddComponent<MeshFilter>().sharedMesh=proxy;
                var shadow=cast.AddComponent<MeshRenderer>();
                shadow.sharedMaterial=mat;shadow.shadowCastingMode=ShadowCastingMode.ShadowsOnly;
                shadow.lightProbeUsage=LightProbeUsage.Off;
                shadow.reflectionProbeUsage=ReflectionProbeUsage.Off;
                GameObjectUtility.SetStaticEditorFlags(cast,StaticEditorFlags.OccludeeStatic);
                draw=new Renderer[]{renderer,shadow};
            }
            levels.Add(new LOD(size*factor/cut,draw));
        }
        if(levels.Count>1||!longView)
        {
            var group=g.AddComponent<LODGroup>();
            group.SetLODs(levels.ToArray());
            group.localReferencePoint=b.center;
            group.size=size;
        }
    }
    static void Setup(Registry data,Material sky)
    {
        RenderSettings.skybox=sky;
        RenderSettings.ambientMode=AmbientMode.Trilight;
        RenderSettings.ambientSkyColor=new Color(.61f,.66f,.71f);
        RenderSettings.ambientEquatorColor=new Color(.466f,.52f,.538f);
        RenderSettings.ambientGroundColor=new Color(.363f,.338f,.31f);
        RenderSettings.reflectionIntensity=.66f;
        RenderSettings.fog=true;
        RenderSettings.fogMode=FogMode.Exponential;
        RenderSettings.fogDensity=.00069f;
        RenderSettings.fogColor=new Color(.764f,.83f,.884f);
        var stage=Item("灰潮港  /  光照与画面");
        var view=stage.AddComponent<HarbourView>();
        var sun=Item("海面日光",stage.transform).AddComponent<Light>();
        sun.type=LightType.Directional;
        sun.transform.rotation=Quaternion.LookRotation(new Vector3(-.36f,-.89f,.93f));
        sun.color=new Color(1,.952f,.898f);
        sun.intensity=1.68f;
        sun.shadows=LightShadows.Soft;sun.shadowBias=.19f;sun.shadowNormalBias=.42f;
        RenderSettings.sun=sun;
        var sources=Item("局部照明",stage.transform);
        view.区域灯=data.lamps.Select(src=>{
            var point=Item("灯带",sources.transform).AddComponent<Light>();
            point.type=LightType.Point;point.transform.position=V(src.pos)-Vector3.up*.21f;
            point.color=new Color(src.rgb[0],src.rgb[1],src.rgb[2]);
            point.range=point.transform.position.y<0?12:(src.power>480?11.5f:7.25f);
            point.intensity=src.power*(point.transform.position.y<0?.063f:.032f);
            point.shadows=LightShadows.None;
            return point;
        }).ToArray();
        var arena=Item("灰潮港  /  自由探索").AddComponent<Arena>();
        arena.library=Require<GameLibrary>(AssetDatabase.GUIDToAssetPath("9773872781d376344af215010cf0a2ec"));
        arena.balance=Require<PlayerBalance>(AssetDatabase.GUIDToAssetPath("b420ca0be8a6b674abbfcf4a3b176f89"));
        arena.mode=Arena.Mode.极性战斗;
        arena.手工波次=true;arena.自动进波=false;
        var spawn=Item("玩家入口  /  交通中心西南角",arena.transform).AddComponent<ArenaObject>();
        spawn.类型=Role.出生点;
        spawn.transform.SetPositionAndRotation(new Vector3(-11.53f,.19f,-11.02f),Quaternion.Euler(0,40.24f,0));
        var preview=Item("场景预览  /  播放时移交玩家",stage.transform).AddComponent<Camera>();
        preview.transform.SetPositionAndRotation(spawn.transform.position+Vector3.up*1.66f,Quaternion.Euler(-view.入场仰角,40.24f,0));
        preview.fieldOfView=view.垂直视角;preview.farClipPlane=2200;
        preview.GetUniversalAdditionalCameraData().renderPostProcessing=true;
        view.预览相机=preview;
    }
    static void Bake()
    {
        var surface=Item("街区步行网  /  地表与地下").AddComponent<NavMeshSurface>();
        surface.collectObjects=CollectObjects.Volume;
        surface.center=new Vector3(0,3,-24);
        surface.size=new Vector3(672,31,728);
        surface.useGeometry=NavMeshCollectGeometry.PhysicsColliders;
        surface.overrideVoxelSize=true;surface.voxelSize=.16f;
        surface.overrideTileSize=true;surface.tileSize=256;
        surface.minRegionArea=5;
        Physics.SyncTransforms();
        surface.BuildNavMesh();
        if(!surface.navMeshData)throw new InvalidOperationException("Navigation failed");
        var existing=AssetDatabase.LoadAssetAtPath<NavMeshData>(NavFile);
        if(existing){
            surface.RemoveData();
            EditorUtility.CopySerialized(surface.navMeshData,existing);
            surface.navMeshData=existing;
            EditorUtility.SetDirty(existing);
            surface.AddData();
        }
        else AssetDatabase.CreateAsset(surface.navMeshData,NavFile);
        Debug.Log("HARBOUR NavMesh "+NavMesh.CalculateTriangulation().indices.Length/3);
    }
    public static void Build()
    {
        if(!Application.isBatchMode) throw new InvalidOperationException("Batch rebuild only. Protect unsaved scene edits.");
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var data=JsonUtility.FromJson<Registry>(File.ReadAllText(Root+"Districts/Registry.json"));
        var texture=(TextureImporter)AssetImporter.GetAtPath(Root+"Tidal.png");
        if(texture.sRGBTexture||texture.textureCompression!=TextureImporterCompression.Uncompressed){
            texture.sRGBTexture=false;texture.wrapMode=TextureWrapMode.Repeat;texture.anisoLevel=8;
            texture.textureCompression=TextureImporterCompression.Uncompressed;texture.SaveAndReimport();
        }
        var salt=Require<Texture2D>(Root+"Tidal.png");
        var m=Surface("盐蚀混凝土与烤漆","Breakwater",salt);
        var sky=Surface("海上云层","Offshore",salt);
        var meshes=Directory.GetFiles(Root+"Districts","*.bwmesh")
            .SelectMany(path=>AssetDatabase.LoadAllAssetsAtPath(path.Replace('\\','/'))).OfType<Mesh>().ToDictionary(q=>q.name);
        var districts=new Dictionary<string,Transform>();
        foreach(var row in data.objects)
        {
            if(!districts.TryGetValue(row.zone,out var parent))
                districts[row.zone]=parent=Item(row.zone+"   "+Names[int.Parse(row.zone)]).transform;
            Assembly(row,string.IsNullOrEmpty(row.mat)?m:Require<Material>(Props+row.mat+".mat"),parent,meshes);
        }
        Debug.Log("HARBOUR "+data.objects.Length+" groups, "+meshes.Count+" shared meshes, "+QualitySettings.lodBias+" bias");
        Setup(data,sky);
        Bake();
        AssetDatabase.SaveAssets();
        if(!EditorSceneManager.SaveScene(scene,SceneFile))throw new IOException(SceneFile);
        var playArea=Item("视域  /  从地下到地面").AddComponent<OcclusionArea>();
        playArea.center=new Vector3(0,3,-24);playArea.size=new Vector3(684,22,730);
        EditorSceneManager.SaveScene(scene,SceneFile);
        Debug.Log("HARBOUR Visibility begin");
        StaticOcclusionCulling.Compute();
        Debug.Log("HARBOUR Visibility bytes "+StaticOcclusionCulling.umbraDataSize);
        EditorSceneManager.SaveScene(scene,SceneFile);
        AssetDatabase.SaveAssets();
        Debug.Log("HARBOUR Scene stored");
    }
}



