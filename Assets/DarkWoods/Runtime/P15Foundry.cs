using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    // One battle-scoped visual layer. Original level geometry still owns all contacts.
    public sealed class P15Foundry : MonoBehaviour
    {
        const string Stage = "港口铸造场 · P15";
        readonly List<Object> owned = new();
        readonly Dictionary<Material, Batch> batches = new();
        readonly System.Random rng = new(191215);
        static readonly Vector3 Y = Vector3.up;
        Material iron, concrete, black, ash, ochre, oxide, pool, warm, cloud, red, blue;
        float Range(float min, float max) => min+(float)rng.NextDouble()*(max-min);
        static Vector3 Out(float degrees) => Quaternion.Euler(0, degrees, 0)*Vector3.forward;
        static Quaternion Spin(float degrees) => Quaternion.Euler(0, degrees, 0);

        public static void Dress(Monster boss)
        {
            if(!boss || !Application.isPlaying)return;
            var room=boss.GetComponentInParent<PortFoundry>();
            if(room){room.Dress();return;}
            var scene=boss.gameObject.scene;
            if(scene.name!="Boss_PillarOfLament" || scene!=SceneManager.GetActiveScene())return;
            var roots=scene.GetRootGameObjects();
            foreach(var root in roots)if(root.name==Stage)return;
            var stage=new GameObject(Stage).AddComponent<P15Foundry>();
            stage.SetUp(roots);
        }

        bool embedded;
        P15Layout layout;
        P15RoomTemplate shared;
        bool LegacyInterior=>embedded && !shared;
        internal void Interior(GameObject[] parts)
        {
            embedded=true;
            shared=GetComponent<P15RoomTemplate>();
            SetUp(parts);
        }
        internal static void DressSupplies(Transform parent, IEnumerable<ArenaObject> tables)
        {
            P15Foundry batch=null;
            foreach(var table in tables)
            {
                if(!table || table.类型!=Role.弹药桌 || !table.gameObject.activeInHierarchy ||
                    table.GetComponentInParent<PortFoundry>() || !table.transform.Find("Worktop") ||
                    table.transform.Find(SupplyMesh))continue;
                if(!batch)batch=CreateSupplyBatch(parent);
                if(!batch)return;
                batch.Supply(table.gameObject);
            }
            if(batch)batch.Flush("P15 物资箱与支撑件",true);
        }

        const string SupplyMesh="P15 铸造场补给台";
        static P15Foundry CreateSupplyBatch(Transform parent)
        {
            var steel=Resources.Load<Material>("P15/Steel");
            var trim=Resources.Load<Material>("P15/Trim");
            var concrete=Resources.Load<Material>("P15/Concrete");
            if(!steel||!trim||!concrete)return null;
            var batch=new GameObject("补给台 · 铸造场精修套件").AddComponent<P15Foundry>();
            batch.transform.SetParent(parent,false);
            batch.iron=steel;
            batch.black=trim;
            batch.warm=batch.Own(new Material(CombatVfx.Beam){name="补给台工作灯"});
            batch.warm.SetColor("_Tint",new Color(4,2.07f,.75f,1));
            batch.ochre=batch.Tint(concrete,"警戒黄",new Color(1.24f,.86f,.30f));
            return batch;
        }

        void SetUp(GameObject[] roots)
        {
            concrete=Resources.Load<Material>("P15/Concrete");
            iron=Resources.Load<Material>("P15/Steel");
            black=Resources.Load<Material>("P15/Trim");
            cloud=Resources.Load<Material>("P15/P15Sky");
            if(!iron || !concrete || !black){ Debug.LogWarning("P15 缺少铸造场材质");return; }
            ash=Tint(concrete,"积灰混凝土",new Color(.59f,.63f,.65f));
            oxide=Tint(iron,"氧化漆面",new Color(.88f,.48f,.28f));
            ochre=Tint(concrete,"警戒黄",new Color(1.24f,.86f,.30f));
            warm=Own(new Material(CombatVfx.Beam){name="低压钠灯"});
            warm.SetColor("_Tint",new Color(4f,2.07f,.75f,1));
            var water=Resources.Load<Shader>("P15/P15Runoff");
            if(water){
                pool=Own(new Material(water){name="炉底积水"});
                if(cloud && cloud.HasProperty("_Banks"))pool.SetTexture("_Banks",cloud.GetTexture("_Banks"));
            }
            var walls=LegacyInterior ? null : new List<Transform>();
            var covers=LegacyInterior ? null : new List<Transform>();
            foreach(var o in roots)
            {
                if(!LegacyInterior && !o.activeInHierarchy)continue;
                if(!embedded && o.TryGetComponent<P15Layout>(out var settings))layout=settings;
                string id=o.name;
                if(id is "入口补给站" or "对侧补给站"){ Supply(o);continue; }
                if(id=="天井主光" && o.TryGetComponent<Light>(out var sun))
                {
                    sun.transform.rotation=Quaternion.LookRotation(new Vector3(-.92f,-1.22f,-.51f));
                    sun.color=new Color(1,.916f,.788f);sun.intensity=1.92f;
                    sun.shadows=LightShadows.Soft;sun.shadowStrength=.86f;
                    sun.shadowBias=.17f;sun.shadowNormalBias=.28f;
                    RenderSettings.sun=sun;
                }
                if(o.TryGetComponent<Arena>(out var _) && o.TryGetComponent<Volume>(out var v))
                {
                    if(v.profile.TryGet<Bloom>(out var b)){
                        b.intensity.Override(.27f);b.scatter.Override(.59f);b.threshold.Override(1.02f);
                    }
                    if(v.profile.TryGet<ColorAdjustments>(out var tone)){
                        tone.contrast.Override(12);tone.saturation.Override(-9);
                    }
                    if(!v.profile.TryGet<Vignette>(out var edge))edge=v.profile.Add<Vignette>();
                    edge.intensity.Override(.243f);edge.smoothness.Override(.35f);
                }
                // Replace old solid-colour tapes by segmented metal inlays, never touch their colliders.
                if(id is "径向刻度" or "地面环带" or "井壁安全线" or "掩体识别带")
                {
                    foreach(var mr in o.GetComponentsInChildren<MeshRenderer>())mr.enabled=false;
                    continue;
                }
                Material replacement=null;
                if(id is "铸造井底板" or "港区入口 · 井壁侧段")replacement=ash;
                if(id.StartsWith("井壁 ")){replacement=concrete;walls?.Add(o.transform);}
                if(id.StartsWith("导弹截击掩体")){replacement=concrete;covers?.Add(o.transform);}
                if(id is "上沿钢梁" or "掩体端帽")replacement=black;
                if(id=="铸钢立筋")replacement=iron;
                if(replacement)
                    foreach(var mr in o.GetComponentsInChildren<MeshRenderer>())
                    {
                        mr.sharedMaterial=replacement;
                        // The original kit scales metre cubes, whereas P15 projections use local metres.
                        // Restore texture density without modifying scene transforms or colliders.
                        var sc=mr.transform.lossyScale;
                        float longest=Mathf.Max(Mathf.Abs(sc.x),Mathf.Max(Mathf.Abs(sc.z),Mathf.Abs(sc.y)));
                        if(longest>1.5f)
                        {
                            var block=new MaterialPropertyBlock();
                            mr.GetPropertyBlock(block);
                            block.SetFloat("_Scale",longest*.25f);
                            mr.SetPropertyBlock(block);
                        }
                    }
            }
            if(LegacyInterior)
            {
                // Derive the trim from the actual port prefab, keeping the separate boss arena unchanged.
                var wall=transform.Find("井壁 00");
                var cover=transform.Find("导弹截击掩体 1");
                float wallOffset=wall ? wall.localPosition.z-13.85f : 0;
                float coverRadius=cover ? Vector3.ProjectOnPlane(cover.localPosition,Y).magnitude : 9.56f;
                CastingPit(wallOffset,coverRadius);
                Flush("炉区",true);
                return;
            }
            if(!embedded)ConfigureSky();
            CastingPit(walls:walls,covers:covers);
            Flush("炉区",true);
            if(embedded)return;
            // Keep the distant trusses and silos outside the playable pit on larger maps.
            if(layout && layout.dimensions.Radius>21)
            {
                float k=layout.dimensions.Radius/21;
                section=Matrix4x4.Scale(new Vector3(k,1,k));
            }
            Port();
            section=null;
            Flush("港岸",false);
        }

        void ConfigureSky()
        {
            if(cloud)RenderSettings.skybox=cloud;
            RenderSettings.ambientMode=AmbientMode.Trilight;
            RenderSettings.ambientSkyColor=new Color(.64f,.71f,.82f);
            RenderSettings.ambientEquatorColor=new Color(.545f,.61f,.677f);
            RenderSettings.ambientGroundColor=new Color(.368f,.351f,.332f);
            RenderSettings.reflectionIntensity=.58f;
            RenderSettings.fog=true;RenderSettings.fogMode=FogMode.ExponentialSquared;
            RenderSettings.fogDensity=.0155f;RenderSettings.fogColor=new Color(.652f,.727f,.791f);
            var camera=Camera.main;
            if(camera && camera.gameObject.scene==gameObject.scene)
            {
                if(cloud)camera.clearFlags=CameraClearFlags.Skybox;
                var data=camera.GetUniversalAdditionalCameraData();
                data.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                data.antialiasingQuality=AntialiasingQuality.High;
            }
        }

        T Own<T>(T obj) where T:Object {owned.Add(obj);return obj;}
        Material Tint(Material src,string title,Color color)
        {
            var mat=Own(new Material(src){name=title});
            if(mat.HasProperty("_BaseColor"))mat.SetColor("_BaseColor",mat.GetColor("_BaseColor")*color);
            return mat;
        }
        void OnDestroy()
        {
            foreach(var o in owned)if(o)Destroy(o);
        }

        // Standalone trim is drawn in the local frame of each editable whitebox section.
        // Bake that placement into the existing material batches, without extra physics bodies.
        Matrix4x4? section;
        sealed class Batch
        {
            public Matrix4x4? placement;
            readonly List<Vector3> p=new(), n=new();
            readonly List<int> t=new();
            public void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                if(placement is Matrix4x4 m)
                {
                    a=m.MultiplyPoint3x4(a);b=m.MultiplyPoint3x4(b);
                    c=m.MultiplyPoint3x4(c);d=m.MultiplyPoint3x4(d);
                }
                int start=p.Count;
                p.Add(a);p.Add(b);p.Add(c);p.Add(d);
                var normal=Vector3.Cross(b-a,c-a).normalized;
                n.Add(normal);n.Add(normal);n.Add(normal);n.Add(normal);
                t.Add(start);t.Add(start+1);t.Add(start+2);t.Add(start);t.Add(start+2);t.Add(start+3);
            }
            public Mesh Bake(string title)
            {
                var m=new Mesh{name=title};
                if(p.Count>65534)m.indexFormat=IndexFormat.UInt32;
                m.SetVertices(p);m.SetNormals(n);m.SetTriangles(t,0);
                m.UploadMeshData(true);
                return m;
            }
        }
        Batch Surface(Material m)
        {
            if(!batches.TryGetValue(m,out var b))batches[m]=b=new Batch();
            b.placement=section;
            return b;
        }
        void Flush(string title,bool cast)
        {
            foreach(var pair in batches)
            {
                var mat=pair.Key;
                var g=new GameObject(title+" · "+mat.name);
                g.transform.SetParent(transform,false);
                g.AddComponent<MeshFilter>().sharedMesh=Own(pair.Value.Bake(g.name));
                var mr=g.AddComponent<MeshRenderer>();
                mr.sharedMaterial=mat;
                if(!cast || mat==warm || mat==pool)mr.shadowCastingMode=ShadowCastingMode.Off;
            }
            batches.Clear();
        }

        void Box(Material mat,Vector3 pos,float width,float height,float depth,Quaternion q)
        {
            var x=q*Vector3.right*(width*.5f);var y=q*Y*(height*.5f);var z=q*Vector3.forward*(depth*.5f);
            var b=Surface(mat);
            b.Quad(pos+x-y-z,pos+x+y-z,pos+x+y+z,pos+x-y+z);
            b.Quad(pos-x-y+z,pos-x+y+z,pos-x+y-z,pos-x-y-z);
            b.Quad(pos-x+y+z,pos+x+y+z,pos+x+y-z,pos-x+y-z);
            b.Quad(pos+x-y+z,pos-x-y+z,pos-x-y-z,pos+x-y-z);
            b.Quad(pos-x-y+z,pos+x-y+z,pos+x+y+z,pos-x+y+z);
            b.Quad(pos+x-y-z,pos-x-y-z,pos-x+y-z,pos+x+y-z);
        }
        void Beam(Material mat,Vector3 a, Vector3 b,float size)
        {
            var v=b-a;
            var q=Quaternion.LookRotation(v,Mathf.Abs(Vector3.Dot(v.normalized,Y))>.99f?Vector3.forward:Y);
            Box(mat,(a+b)*.5f,size,size,v.magnitude,q);
        }
        void Pipe(Material mat,Vector3 a,Vector3 b,float radius,int sides=12)
        {
            var axis=(b-a).normalized;
            var side=Vector3.Cross(axis,Mathf.Abs(axis.y)>.98f?Vector3.forward:Y).normalized*radius;
            var up=Vector3.Cross(axis,side);
            var p=side;var mesh=Surface(mat);
            for(int i=1;i<=sides;i++)
            {
                float phi=i*2*Mathf.PI/sides;
                Vector3 q=side*Mathf.Cos(phi)+up*Mathf.Sin(phi);
                mesh.Quad(a+p,a+q,b+q,b+p);
                p=q;
            }
        }
        void Cable(Material mat,Vector3 a,Vector3 b,float sag,float width)
        {
            var prev=a;
            for(int n=1;n<=12;n++)
            {
                float t=n/12f;
                var next=Vector3.Lerp(a,b,t)-Y*(4*t*(1-t)*sag);
                Beam(mat,prev,next,width);prev=next;
            }
        }
        void Inlay(Material mat,float a,float span,float r,float width,float y)
        {
            Vector3 s=Out(a-span/2),e=Out(a+span/2);
            var off=Y*y;Surface(mat).Quad(off+s*r,off+s*(r+width),off+e*(r+width),off+e*r);
        }

        void CastingPit(float wallOffset=0, float coverRadius=9.56f,
            List<Transform> walls=null,List<Transform> covers=null)
        {
            // Eleven regular wall bays and a fixed east entrance in the port variant.
            float halfExtra=wallOffset*Mathf.Tan(15*Mathf.Deg2Rad);
            float coverOffset=coverRadius-9.56f;
            float radius=shared ? shared.dimensions.Radius : layout ? layout.dimensions.Radius : P15Layout.OriginalRadius+wallOffset;
            float outer=shared ? shared.dimensions.ringRadius : layout ? layout.dimensions.ringRadius : 11.82f+wallOffset;
            if(pool)
            {
                const float h=.0015f;
                float edge=radius+.41f;
                pool.SetVector("_PitShape",new Vector4(radius,coverRadius,edge*edge,shared?2:embedded?1:0));
                if(!LegacyInterior)
                {
                    // Actual footprints include hand-edited offsets and rotations, including zero covers.
                    int count=Mathf.Min(covers.Count,P15Layout.MaxCovers);
                    var pose=new Vector4[P15Layout.MaxCovers];
                    var size=new Vector4[P15Layout.MaxCovers];
                    for(int i=0;i<count;i++)
                    {
                        var t=covers[i];
                        var pos=transform.InverseTransformPoint(t.position);
                        var right=transform.InverseTransformDirection(t.right);
                        pose[i]=new Vector4(pos.x,pos.z,right.x,right.z);
                        size[i]=new Vector4(Mathf.Abs(t.lossyScale.x)*.5f,Mathf.Abs(t.lossyScale.z)*.5f,0,0);
                    }
                    pool.SetVector("_Layout",new Vector4(count,shared ? shared.dimensions.height : layout ? layout.dimensions.height : 6,0,0));
                    pool.SetVectorArray("_CoverPose",pose);
                    pool.SetVectorArray("_CoverSize",size);
                }
                Surface(pool).Quad(new(-edge,h,-edge),new(-edge,h,edge),new(edge,h,edge),new(edge,h,-edge));
            }
            for(int i=0;i<144;i++)
            {
                var angle=i*2.5f;
                Inlay(black,angle,2.49f,outer-.14f,.28f,.005f);
                Inlay(black,angle,2.49f,6.24f,.1f,.005f);
                Inlay(ochre,angle,2.27f,6.44f,.05f,.005f);
                for(int j=0;j<4;j++)Inlay(iron,angle+(j-1.5f)*.625f,.35f,outer-.13f,.26f,.009f);
                if(i%4==0)Inlay(ochre,angle,.35f,6.55f,i%12==0?.29f:.12f,.005f);
            }
            // The original drawings below use metres, with one wall and one cover facing +Z.
            var wallFrame=Matrix4x4.TRS(new Vector3(0,3,13.85f),Quaternion.identity,new Vector3(7.61f,6,.52f)).inverse;
            for(int i=0;i<(walls?.Count??12);i++)
            {
                if(LegacyInterior && i==3)continue; // 同步让出东侧厂门
                var q=LegacyInterior ? Spin(30*i) : Quaternion.identity;
                bool doorway=i%3==0;
                if(walls!=null)
                {
                    var wall=walls[i];
                    section=transform.worldToLocalMatrix*wall.localToWorldMatrix*wallFrame;
                    // Keep the authored doorway variant stable if the wall moves or is duplicated.
                    var label=wall.name.Substring("井壁 ".Length).Split(' ')[0];
                    doorway=int.TryParse(label,out var number) && number%3==0;
                }
                Vector3 P(float x,float y,float z)=>q*new Vector3(x,y,z+wallOffset);
                void Block(Material m,float x,float y,float z,float w,float h,float d)=>Box(m,P(x,y,z),w,h,d,q);
                Block(black,0,.21f,13.50f,7.21f+2*halfExtra,.31f,.165f);
                Block(iron,0,5.24f,13.53f,7.23f+2*halfExtra,.27f,.13f);
                Block(black,0,6.03f,13.86f,7.55f+2*halfExtra,.12f,.82f);
                Block(iron,0,6.54f,13.55f,7.35f+2*halfExtra,.035f,.035f);
                Block(oxide,0,7.01f,13.55f,7.33f+2*halfExtra,.047f,.047f);
                for(int j=-2;j<=2;j++)
                    Block(black,j*(1.80f+halfExtra*.5f),6.55f,13.55f,.044f,.93f,.044f);
                foreach(int d in new[]{-1,1})
                {
                    Block(black,d*3.14f,2.76f,13.51f,.28f,4.88f,.18f);
                    Block(iron,d*3.14f,2.76f,13.39f,.12f,4.88f,.06f);
                    for(int j=0;j<5;j++)Block(black,d*3.14f,.71f+j*.96f,13.338f,.23f,.09f,.07f);
                    Block(black,d*2.54f,2.36f,13.558f,.035f,4.74f,.08f);
                    Block(iron,d*3.07f,1.46f,13.31f,.48f,1.57f,.15f);
                    Block(ochre,d*3.07f,1.94f,13.217f,.45f,.12f,.044f);
                    Block(black,d*2f,4.64f,13.34f,1.06f,.24f,.44f);
                    Block(warm,d*2f,4.57f,13.101f,.8f,.055f,.05f);
                }
                if(doorway)
                {
                    Block(black,0,2.13f,13.47f,4.7f,4.26f,.19f);
                    for(int k=0;k<2;k++)
                    {
                        int sign=2*k-1;
                        Block(iron,sign*1.034f,1.95f,13.35f,2.01f,3.81f,.14f);
                        Block(ochre,sign*.09f,1.52f,13.25f,.11f,1.07f,.075f);
                        Block(black,sign*1.16f,3.21f,13.259f,1.25f,.38f,.074f);
                        for(int j=0;j<8;j++)Block(iron,sign*1.16f,3.06f+.042f*j,13.21f,1.22f,.014f,.032f);
                        Block(iron,sign*2.16f,1.96f,13.24f,.18f,3.95f,.3f);
                    }
                    Block(iron,0,4.12f,13.17f,4.87f,.31f,.52f);
                    Block(black,0,4.08f,12.89f,3.81f,.16f,.05f);
                    for(int j=0;j<25;j++)Box(ochre,P(-1.8f+j*.15f,4.08f,12.843f),.077f,.153f,.016f,q*Quaternion.Euler(0,0,-23));
                }
                else
                {
                    // Continuous return-water headers. Keep the east gantry envelope free.
                    for(int j=0;j<3;j++)
                    {
                        // Keep the dock's enlarged pit clear at standing eye height.
                        float y=(wallOffset>1 ? 3.30f : 2.67f)-j*.53f, r=.22f-j*.043f;
                        float halfPipe=3.5f+halfExtra;
                        Pipe(j==1?oxide:iron,P(-halfPipe,y,13.17f),P(halfPipe,y,13.17f),r);
                        for(int k=-3;k<=3;k++)
                            Pipe(black,P(k-.04f,y,13.17f),P(k+.04f,y,13.17f),r+.038f);
                    }
                    for(int j=-1;j<=1;j++)Block(black,j*2.47f,wallOffset>1 ? 1.97f : 1.28f,13.18f,.13f,.17f,.84f);
                    Block(black,0,3.87f,13.48f,4.21f,.89f,.18f);
                    for(int j=0;j<8;j++)Block(iron,0,3.5f+j*.108f,13.33f,4.15f,.04f,.16f);
                    for(int j=-2;j<=2;j++)Block(black,j*1.02f,3.88f,13.25f,.04f,.92f,.09f);
                }
            }
            // Protect the four flanking silhouettes. Only thin corner plates sit on top of the old covers.
            var coverFrame=Matrix4x4.TRS(new Vector3(0,1.58f,9.56f),Quaternion.identity,new Vector3(2.55f,3.16f,1.4f)).inverse;
            for(int i=0;i<(covers?.Count??4);i++)
            {
                if(covers!=null)section=transform.worldToLocalMatrix*covers[i].localToWorldMatrix*coverFrame;
                var q=LegacyInterior ? Spin(45+i*90) : Quaternion.identity;
                for(int k=-1;k<=1;k+=2)
                {
                    foreach(float z in new[]{8.82f+coverOffset,10.3f+coverOffset})
                    {
                        Box(iron,q*new Vector3(k*1.138f,1.58f,z),.236f,3.02f,.077f,q);
                        for(int j=0;j<4;j++)
                            Box(black,q*new Vector3(k*1.138f,.34f+.81f*j,z),.28f,.062f,.11f,q);
                    }
                    for(int j=-5;j<=5;j++)
                        Box(ochre,q*new Vector3(j*.182f,2.73f,9.565f+coverOffset+k*.745f),.11f,.207f,.041f,q*Quaternion.Euler(0,0,25));
                }
            }
            section=null;
        }

        void Supply(GameObject original)
        {
            // 新预制体已包含铸造场网格。港区少数实例另有 AmmoTable 覆盖，保留各自的材质。
            if(original.transform.Find(SupplyMesh))return;
            // Keep the authored loot component and precise worktop/feet colliders in place.
            var t=original.transform;
            Vector3 P(float x,float y,float z)=>transform.InverseTransformPoint(t.TransformPoint(x,y,z));
            void B(Material m,float x,float y,float z,float w,float h,float d)=>Box(m,P(x,y,z),w,h,d,t.rotation);
            foreach(var r in original.GetComponentsInChildren<MeshRenderer>())
            {
                if(r.name is "RedAmmo" or "BlueAmmo")r.enabled=false;
                else r.sharedMaterial=r.name=="Worktop"?black:iron;
            }
            red??=Tint(iron,"赤色漆",new Color(2.3f,.67f,.5f));
            blue??=Tint(iron,"蓝色漆",new Color(.37f,1.45f,2.45f));
            red.SetColor("_Glow",new Color(.39f,.008f,.002f,1));
            blue.SetColor("_Glow",new Color(.004f,.14f,.48f,1));
            B(iron,0,.895f,0,.61f,.019f,.98f);
            B(black,0,.735f,0,.57f,.14f,.95f);
            for(int side=-1;side<=1;side+=2)
            {
                B(iron,0,.846f,side*.53f,.65f,.045f,.027f);
                B(iron,side*.335f,.868f,0,.024f,.037f,1.026f);
                B(iron,side*.292f,.736f,0,.034f,.124f,.79f);
                B(black,side*.311f,.754f,0,.025f,.041f,.27f);
                B(ochre,side*.329f,.748f,0,.021f,.012f,.24f);
                B(black,0,.727f,side*.498f,.42f,.102f,.074f);
                B(warm,0,.751f,side*.538f,.19f,.017f,.012f);
                B(iron,side*.261f,.114f,0,.048f,.037f,.82f);
                for(int leg=-1;leg<=1;leg+=2)
                {
                    B(black,.26f*side,.052f,leg*.43f,.112f,.104f,.112f);
                    B(black,.26f*side,.561f,leg*.43f,.109f,.196f,.109f);
                    B(ochre,.26f*side,.546f,leg*.43f,.111f,.035f,.111f);
                }
                var mark=side<0?red:blue;float x=.153f*side;
                B(black,x,.996f,0,.265f,.184f,.593f);
                B(mark,x,1.005f,0,.266f,.053f,.6f);
                B(iron,x,1.097f,0,.28f,.04f,.609f);
                B(mark,x,1.122f,0,.095f,.012f,.597f);
                for(int end=-1;end<=1;end+=2)
                {
                    B(black,x,1.088f,end*.22f,.289f,.079f,.046f);
                    B(black,x,.969f,end*.22f,.278f,.119f,.047f);
                    B(black,x,1.064f,end*.312f,.076f,.086f,.026f);
                    B(ochre,x,1.06f,end*.328f,.036f,.043f,.01f);
                    for(int stripe=0;stripe<3;stripe++)
                        B(iron,x-.054f+.054f*stripe,1.135f,end*.083f,.036f,.022f,.062f);
                }
                B(iron,x,.94f,-.414f,.23f,.075f,.135f);
                for(int k=0;k<5;k++)
                {
                    Vector3 pos=P(x-.076f+k*.038f,.983f,-.414f);
                    Pipe(ochre,pos-Y*.023f,pos+Y*.023f,.015f,7);
                    B(mark,x-.076f+k*.038f,1.006f,-.414f,.018f,.012f,.018f);
                }
            }
        }

        void Port()
        {
            // Local tiles keep vertex fog depth correct when viewed from the lift.
            for(int x=-9;x<=9;x++)for(int z=-9;z<=9;z++)
            {
                var u=new Vector3(x*14,-1.65f,z*14);
                var a=Vector3.right*7;var b=Vector3.forward*7;
                Surface(ash).Quad(u-a+b,u+a+b,u+a-b,u-a-b);
            }
            // Receding dockside workshops. Keep the entry skyline behind the chimney quiet.
            for(int i=0;i<32;i++)
            {
                float angle=i*11.25f+4;
                var q=Spin(angle);
                float z=Range(35,64),w=Range(9,17),h=Range(8,20),d=Range(6,14);
                if(Mathf.Abs(angle-180)<19)h=8;
                var p=q*new Vector3(0,0,z);
                Box(i%4==1?concrete:ash,p+Y*(h*.5f-1),w,h+2,d,q);
                Box(black,p+Y*h,w+.36f,.51f,d+.41f,q);
                Box(iron,p+Y*(h+1.45f),w*.51f,2.68f,d*.83f,q);
                Box(black,p+Y*(h+2.85f),w*.55f,.25f,d*.87f,q);
                var front=p-q*Vector3.forward*(d*.5f);
                foreach(int sign in new[]{-1,1})
                {
                    Box(iron,front+q*new Vector3(sign*w*.458f,h*.5f-1,-.21f),.38f,h+2,.45f,q);
                    Box(black,p+q*new Vector3(sign*w*.269f,h*.5f-1,0),.4f,h+2,d+.38f,q);
                }
                // Roof ducts, inset machine rooms and signal towers break up the fog silhouettes.
                if(i%3!=0)
                {
                    var roof=p+q*new Vector3(w*.14f,h+3,0);
                    Pipe(black,roof,roof+Y*4.5f,.33f,9);
                    Pipe(oxide,roof+Y*4.4f,roof+Y*4.81f,.46f,9);
                    Box(black,roof+q*new Vector3(-2.31f,.46f,-1),2.25f,1.18f,d*.49f,q);
                    Beam(iron,roof-q*Vector3.right*4.2f-Y*3,roof-q*Vector3.right*4.2f+Y*4.67f,.091f);
                }
                Box(iron,front+q*new Vector3(0,1.51f,-.26f),w*.79f,6.31f,.58f,q);
                Box(black,front+q*new Vector3(0,4.82f,-.56f),w*.87f,.47f,1.3f,q);
                for(int j=0;j<3;j++)
                {
                    var face=p+q*new Vector3(0,h-1.65f-2.12f*j,-d*.5f-.08f);
                    Box(black,face,w*.92f,1.15f,.21f,q);
                    Box(iron,face+q*new Vector3(0,-.62f,-.06f),w*.96f,.11f,.37f,q);
                    for(int k=-3;k<=3;k++)Box(iron,face+q*new Vector3(w*.124f*k,0,-.14f),.155f,1.2f,.11f,q);
                }
            }
            for(int i=0;i<16;i++)
            {
                float angle=i*22.5f;
                if(angle==180)continue;
                var p=Out(angle)*Range(56,95);
                float h=Range(22,54),r=Range(1.8f,3.25f);
                Pipe(i%2==1?concrete:ash,p-Y*2,p+Y*h,r,20);
                for(int j=1;j<=3;j++)
                {
                    var y=h*(1-j*.086f);
                    Pipe(oxide,p+Y*y,p+Y*(y+h*.035f),r+.055f,20);
                }
                Pipe(black,p+Y*(h-.76f),p+Y*h,r+.23f,20);
                Pipe(black,p+Y*(h*.68f),p+Y*(h*.68f+.46f),r+.66f,20);
                Box(warm,p+Y*h+Out(angle)*r,.2f,.29f,.2f,Quaternion.identity);
            }
            // Refrigerant tanks and pipe racks visible from the high platform.
            for(int i=0;i<12;i++)
            {
                float angle=i*30+14;var orientation=Spin(angle);
                var p=Out(angle)*30;
                float h=8.2f+(i%4)*1.25f;
                Pipe(i%3==1?black:iron,p-Y*1.9f,p+Y*h,3.8f,22);
                Pipe(ash,p+Y*(h-.98f),p+Y*(h-.46f),3.82f,22);
                Pipe(black,p+Y*(h-.1f),p+Y*(h+.11f),3.94f,22);
                for(int j=0;j<22;j++)
                {
                    var a=Out(j*360/22f)*3.8f;
                    var b=Out((j+1)*360/22f)*3.8f;
                    var roof=p+Y*h;
                    Surface(iron).Quad(roof+a,roof+b,roof+b*.02f,roof+a*.02f);
                }
                Box(oxide,p+Y*(h+.27f),1.7f,.66f,1.8f,orientation);
                Box(black,p+Y*(h+.62f),1.92f,.14f,2.02f,orientation);
                var c=p-Out(angle)*4f;
                for(int j=-1;j<=1;j++)
                {
                    var low=c+orientation*Vector3.right*(.5f*j);
                    Pipe(oxide,low-Y*1.97f,low+Y*(h-.29f),.18f,8);
                    Pipe(iron,low+Y*(h-.39f),low+Y*(h-.17f),.23f,8);
                }
            }
            // Twin truss carriers and overhead process pipes behind the rim.
            for(int k=0;k<8;k++)
            {
                float a=k*45+22.5f,h=9.45f;
                var start=Out(a-22.5f)*25f;
                var end=Out(a+22.5f)*25f;
                var u=Out(a);
                var q=Spin(a);
                Box(iron,start+Y*(h*.5f-1),.79f,h+2,.8f,q);
                Beam(black,start+Y*h,end+Y*h,.22f);
                Beam(black,start+Y*(h-1.1f),end+Y*(h-1.1f),.24f);
                for(int j=0;j<18;j++)
                {
                    var p=Vector3.Lerp(start,end,j/18f);
                    var p2=Vector3.Lerp(start,end,(j+1)/18f);
                    Beam(iron,p+Y*(h-j%2*1.1f),p2+Y*(h-(j+1)%2*1.1f),.13f);
                }
                Pipe(oxide,start+Y*(h+.55f),end+Y*(h+.55f),.41f);
                for(int m=0;m<6;m++)
                {
                    var port=Vector3.Lerp(start,end,m/6f)+Y*(h+.55f);
                    var axis=q*Vector3.right*.11f;
                    Pipe(black,port-axis,port+axis,.483f);
                }
                Box(black,start+Y*(h+.32f),1.6f,1.4f,2.3f,q);
                Box(oxide,start+Y*(h+1.08f),1.68f,.15f,2.34f,q);
                Pipe(iron,start+Y*(h+.32f)+u*.79f,end+Y*(h+.32f)+u*.79f,.24f);
                Cable(black,start+Y*(h-1.2f),end+Y*(h-1.2f),Range(.78f,1.8f),.054f);
                Cable(black,start+Y*(h-1.5f),end+Y*(h-1.5f),Range(.86f,1.9f),.031f);
            }
            Crane(-138,43,19);
            Crane(126,62,26);
            Crane(38,49,23);
            Crane(-48,36,18);
        }

        void Crane(float angle,float distance,float level)
        {
            var pt=Out(angle)*distance;
            var rot=Spin(angle+15);
            Vector3 P(float x,float y,float z)=>pt+rot*new Vector3(x,y+level,z);
            void Girder(float a,float b,float c,float d,float e,float f,float w)=>Beam(iron,P(a,b,c),P(d,e,f),w);
            foreach(int k in new[]{-1,1})
            {
                Girder(-6,-level-2,k*3,-2,0,k*2,.79f);
                Girder(6,-level-2,k*3,2,0,k*2,.79f);
                Girder(2,0,k*2,-1,13,k*.83f,.49f);
                Girder(-6,0,k*2,-1,13,k*.83f,.49f);
                Girder(-8,.5f,k*2,17,.5f,k*2,.35f);
                Girder(-8,2,k*2,17,2,k*2,.33f);
                for(int i=0;i<20;i++)
                    Girder(-8+i*1.25f,.5f+(i%2)*1.5f,k*2,-8+(i+1)*1.25f,2-(i%2)*1.5f,k*2,.15f);
                Girder(-1,13,k*.83f,16.83f,2,k*2,.089f);
                Girder(-1,13,k*.83f,8,2,k*2,.084f);
                Girder(12,.5f,k*1.2f,12,-6,k*.86f,.067f);
            }
            Box(oxide,P(-9,1.5f,0),5.6f,4.2f,5,rot);
            Box(black,P(-1,13,0),1.2f,1.27f,2.41f,rot);
            Box(warm,P(-1,13.8f,0),.3f,.35f,.3f,rot);
            Box(black,P(4,-1,0),2.51f,2.89f,4.3f,rot);
            Box(ochre,P(12,-6,0),2.79f,.67f,2.31f,rot);
            Box(iron,P(4,-1.98f,0),2.69f,.91f,4.55f,rot);
            Box(black,P(0,0,0),24,.42f,4.4f,rot);
            for(int k=-1;k<=1;k+=2)
            {
                Girder(-4,2.82f,k*1.7f,17,2.82f,k*1.7f,.065f);
                for(int j=0;j<=10;j++)
                    Girder(-4+j*2.1f,1.98f,k*1.7f,-4+j*2.1f,2.82f,k*1.7f,.061f);
                for(int j=0;j<5;j++)
                    Box(black,P(-11+j,1.8f,k*2.52f),.51f,2.52f,.08f,rot);
            }
            Box(black,P(12,-6.75f,0),.31f,1.11f,.72f,rot);
        }
    }
}
