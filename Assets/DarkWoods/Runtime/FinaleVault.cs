using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object=UnityEngine.Object;

namespace DarkWoods
{
    internal sealed class FinaleVault
    {
        public const float Duration=5.8f;
        const int RackCount=18, CellCount=30, RingVertices=48;
        const float FirstImpact=.94f, Step=.373f;
        static readonly int LightLevel=Shader.PropertyToID("_Light"), Glow=Shader.PropertyToID("_Intensity"),
            Clock=Shader.PropertyToID("_Timecode"), Onset=Shader.PropertyToID("_Onset");
        readonly MaterialPropertyBlock block=new();
        readonly Vector3[] cells=new Vector3[CellCount];
        readonly bool rupture;
        readonly Rack[] racks=new Rack[RackCount];
        readonly Material tissue,glass;
        readonly Mesh fragments;
        Renderer floor;

        sealed class Rack
        {
            public Transform root;
            public Renderer fluid,brain,lamps,shards;
            public Material oldTissue;
            public float onset;
        }

        public FinaleVault(Scene tower,bool destroy)
        {
            rupture=destroy;
            foreach(var root in tower.GetRootGameObjects())
            {
                var wall=root.transform.Find("环形封存架");
                if(!wall)continue;
                floor=root.transform.Find("同心检修环与积水地坪")?.GetComponent<Renderer>();
                for(int i=0;i<racks.Length;i++)
                {
                    var rack=wall.Find($"封存架 {i+1:00}");
                    racks[i]=new Rack
                    {
                        root=rack,
                        fluid=rack.Find("培养液").GetComponent<Renderer>(),
                        brain=rack.Find("神经组织").GetComponent<Renderer>(),
                        lamps=rack.Find("导光标与舱灯").GetComponent<Renderer>(),
                        onset=FirstImpact+Step*Mathf.Min(i,RackCount-i)
                    };
                }
                break;
            }
            if(racks[0]==null)throw new InvalidOperationException("修普诺斯塔缺少环形封存架");
            // The last 36 vertices are light cards, excluded from the cylinder centres.
            var points=racks[0].fluid.GetComponent<MeshFilter>().sharedMesh.vertices;
            for(int j=0;j<cells.Length;j++)
            {
                for(int n=0;n<RingVertices;n++)cells[j]+=points[j*RingVertices+n];
                cells[j]/=RingVertices;
            }
            var shader=Resources.Load<Shader>("DarkWoodsVFX/FinaleGlass");
            tissue=new Material(shader){name="终幕 · 脉搏",renderQueue=(int)RenderQueue.Geometry};
            tissue.SetOverrideTag("RenderType","Opaque");
            tissue.EnableKeyword("VAULT_INTACT");
            tissue.SetFloat("_WriteDepth",1);
            if(rupture)
            {
                glass=new Material(shader){name="终幕 · 崩解"};
                fragments=new Fracture().Build(cells,racks[0].brain.GetComponent<MeshFilter>().sharedMesh);
            }
            foreach(var r in racks)
            {
                r.oldTissue=r.brain.sharedMaterial;
                r.brain.sharedMaterial=tissue;
                if(!rupture)continue;
                var debris=new GameObject("封存舱碎片",typeof(MeshFilter),typeof(MeshRenderer));
                debris.transform.SetParent(r.root,false);
                debris.GetComponent<MeshFilter>().sharedMesh=fragments;
                r.shards=debris.GetComponent<MeshRenderer>();
                r.shards.sharedMaterial=glass;
                r.shards.shadowCastingMode=ShadowCastingMode.Off;
                r.shards.receiveShadows=false;
                r.shards.enabled=false;
            }
        }

        public void Sample(float time,Camera lens,Light key,Light fill,DepthOfField focus)
        {
            Compose(time,lens,key,fill,focus);
            tissue.SetVector("_KeyPosition",key.transform.position);
            tissue.SetVector("_FillPosition",fill.transform.position);
            tissue.SetColor("_KeyColor",key.color.linear*key.intensity);
            tissue.SetColor("_FillColor",fill.color.linear*fill.intensity);
            if(glass)glass.SetFloat(Clock,time);
            for(int i=0;i<racks.Length;i++)
            {
                var r=racks[i];
                float age=time-r.onset;
                bool hit=rupture && age>=0;
                r.fluid.enabled=r.brain.enabled=r.lamps.enabled=!hit;
                if(!hit)
                {
                    float pulse=.5f+.5f*Mathf.Sin(time*2.5f+i*.34f);
                    float flash=rupture ? Mathf.Exp(17*age) : 0;
                    block.Clear();
                    block.SetFloat(Glow,.56f+.12f*pulse+2.25f*flash);
                    r.fluid.SetPropertyBlock(block);
                    block.Clear();
                    block.SetFloat(LightLevel,.76f+.33f*pulse+1.83f*flash);
                    r.lamps.SetPropertyBlock(block);
                }
                if(!rupture)continue;
                r.shards.enabled=hit && age<3.4f;
                if(!r.shards.enabled)continue;
                block.Clear();
                block.SetFloat(Onset,r.onset);
                r.shards.SetPropertyBlock(block);
            }
            // The original floor reflects a pre-rendered wall of intact blue cylinders.
            if(rupture && floor)
            {
                block.Clear();
                block.SetFloat("_Reflection",1-Mathf.SmoothStep(0,1,(time-FirstImpact)/(Step*9)));
                floor.SetPropertyBlock(block);
            }
        }

        void Compose(float t,Camera lens,Light key,Light fill,DepthOfField focus)
        {
            int index=0;
            Vector3 eye,point;
            float fov,roll=0,depthBias=.18f,aperture=3.8f;
            if(!rupture)
            {
                if(t<1.8f)
                {
                    // The small parallax between glass reflections and the suspended organs sets scale.
                    float u=t/1.8f;
                    point=Vector3.Lerp(cells[8],cells[9],.25f+.39f*u)+Vector3.up*.06f;
                    eye=point+Vector3.Lerp(new(-.82f,-.3f,-3.24f),new(.19f,.01f,-2.58f),u);
                    fov=39-2*u;
                }
                else if(t<3.98f)
                {
                    float u=(t-1.8f)/2.18f;
                    point=cells[2]+new Vector3(.03f-.056f*u,.096f,0);
                    eye=point+Vector3.Lerp(new(-.72f,.29f,-1.62f),new(-.22f,.12f,-1.49f),u);
                    fov=27-1.5f*u;roll=-2.4f+1.7f*u;
                    depthBias=.238f;aperture=6.8f;
                }
                else
                {
                    float u=(t-3.98f)/(Duration-3.98f);
                    point=cells[9]+Vector3.up*.09f;
                    eye=point+Vector3.Lerp(new(1.73f,-.21f,-1.55f),new(2.37f,-.12f,-2.52f),u);
                    fov=30+3*u;aperture=3.2f;
                }
            }
            else if(t<1.98f)
            {
                float u=Mathf.SmoothStep(0,1,(t-.75f)/1.45f);
                point=cells[8]+new Vector3(.02f,.08f,0);
                eye=point+new Vector3(.45f-.36f*t,.04f+.52f*u,-1.96f+.24f*t-3.42f*u);
                fov=30+13*u;roll=-3*u;depthBias+=u;
            }
            else if(t<3.46f)
            {
                index=5;
                float u=(t-1.98f)/1.48f;
                point=new Vector3(-2.55f+6.7f*u,6.7f,22.25f);
                eye=new Vector3(-5.6f+4.7f*u,5.26f+2.1f*u,15.26f-.6f*u);
                fov=44+4*u;roll=-5+4*u;aperture=6;
            }
            else
            {
                index=9;
                float u=(t-3.46f)/(Duration-3.46f);
                point=new Vector3(0,6.23f,21.8f);
                eye=new Vector3(-3.7f+4.9f*u,9.85f-3.4f*u,3.1f-6.55f*u);
                fov=56+6*u;roll=1.5f*(1-u);aperture=8;
            }
            var rack=racks[index];
            float kick=rupture?Mathf.Exp(-Mathf.Abs(t-rack.onset)*8.3f):0;
            var target=rack.root.TransformPoint(point);
            var from=rack.root.TransformPoint(eye);
            var shake=Quaternion.Euler(kick*.58f*Mathf.Sin(53*t),kick*.39f*Mathf.Sin(39*t),roll+kick*.63f*Mathf.Sin(61*t));
            lens.transform.SetPositionAndRotation(from,Quaternion.LookRotation(target-from)*shake);
            lens.fieldOfView=fov;
            focus.focusDistance.Override(Vector3.Distance(from,target)-depthBias);
            // The preceding head shot uses a 65 mm portrait lens. Hold the front folds in focus
            // throughout the near pass and let the receding row fall away in the oblique shot.
            focus.focalLength.Override(!rupture && t>=3.98f ? 54 : 36);
            focus.aperture.Override(aperture);
            float pulse=Mathf.Sin(2.63f*t);
            key.transform.position=rack.root.TransformPoint(point+new Vector3(-.6f,.77f,-.72f));
            key.range=4.8f;key.color=new Color(1,.74f,.56f);
            key.intensity=1.16f+.11f*pulse+kick*6.7f;
            fill.transform.position=rack.root.TransformPoint(point+new Vector3(.42f,.45f,.27f));
            fill.range=4;fill.color=new Color(.29f,.8f,1);
            fill.intensity=1.15f+.21f*pulse+kick*2;
        }

        public void Dispose()
        {
            foreach(var r in racks)
            {
                if(r.shards)Object.Destroy(r.shards.gameObject);
                if(!r.brain)continue;
                r.brain.sharedMaterial=r.oldTissue;
                r.fluid.enabled=r.brain.enabled=r.lamps.enabled=true;
                r.fluid.SetPropertyBlock(null);
                r.lamps.SetPropertyBlock(null);
            }
            if(floor && rupture)floor.SetPropertyBlock(null);
            if(fragments)Object.Destroy(fragments);
            if(glass)Object.Destroy(glass);
            if(tissue)Object.Destroy(tissue);
        }

        // A single mesh is reused by all 18 racks. Each triangle carries its own rest centre and
        // velocity, so glass plates, drops and fragments of the authored cortex can tumble separately.
        sealed class Fracture
        {
            const int Sides=16,Rows=5;
            readonly System.Random random=new(19031);
            readonly List<Vector3> vertex=new(108000),normal=new(108000);
            readonly List<Vector4> pivot=new(108000),flight=new(108000);
            readonly List<Color32> color=new(108000);
            readonly Vector3[,] cylinder=new Vector3[Rows+1,Sides+1];
            float Range(float low,float high)=>Mathf.Lerp(low,high,(float)random.NextDouble());

            void Add(Vector3 p,Vector3 n,Color32 col,Vector4 centre,Vector4 speed)
            {
                vertex.Add(p);normal.Add(n);color.Add(col);pivot.Add(centre);flight.Add(speed);
            }
            void Facet(Vector3 a,Vector3 b,Vector3 c,Vector4 centre,Vector4 speed)
            {
                var n=Vector3.Cross(b-a,c-a).normalized;
                Add(a,n,new(255,0,0,255),centre,speed);
                Add(b,n,new(0,255,0,255),centre,speed);
                Add(c,n,new(0,0,255,255),centre,speed);
            }
            void Plate(Vector3 cell,Vector3 a,Vector3 b,Vector3 c)
            {
                var centre=(a+b+c)/3;
                var velocity=(centre-cell)*Range(2.8f,6.1f)+
                    new Vector3(Range(-1,1),Range(.35f,3.8f),Range(-4.55f,-1.6f));
                Facet(a,b,c,new(centre.x,centre.y,centre.z,0),new(velocity.x,velocity.y,velocity.z,Range(-19,19)));
            }
            void Shatter(Vector3 cell)
            {
                // Shared jagged seams keep the cylinder closed on the exact frame of impact.
                for(int y=0;y<=Rows;y++)
                {
                    for(int x=0;x<Sides;x++)
                    {
                        float a=(x+Range(-.21f,.21f))*2*Mathf.PI/Sides;
                        float h=(y+(y==0 || y==Rows?0:Range(-.26f,.26f)))/Rows-.5f;
                        cylinder[y,x]=cell+new Vector3(Mathf.Sin(a)*.359f,h*1.382f,Mathf.Cos(a)*.359f);
                    }
                    cylinder[y,Sides]=cylinder[y,0];
                }
                for(int y=0;y<Rows;y++)
                for(int x=0;x<Sides;x++)
                {
                    var a=cylinder[y,x];var b=cylinder[y,x+1];
                    var c=cylinder[y+1,x];var d=cylinder[y+1,x+1];
                    if(random.Next(2)==0){Plate(cell,a,b,c);Plate(cell,c,b,d);}
                    else{Plate(cell,a,b,d);Plate(cell,a,d,c);}
                }
                for(int j=0;j<38;j++)
                {
                    var o=cell+new Vector3(Range(-.24f,.24f),Range(-.58f,.58f),Range(-.3f,.2f));
                    var centre=new Vector4(o.x,o.y,o.z,1);
                    var velocity=new Vector4(Range(-2,2),Range(-.86f,4.31f),Range(-5.9f,-1.7f),Range(-6,6));
                    float r=Range(.007f,.028f);
                    var a=o+new Vector3(-r,0,r);var b=o+new Vector3(r,0,r);
                    var c=o+new Vector3(0,r*.12f,-r);var d=o+new Vector3(0,r*Range(1,4),0);
                    Facet(a,b,d,centre,velocity);Facet(b,c,d,centre,velocity);
                    Facet(c,a,d,centre,velocity);Facet(a,c,b,centre,velocity);
                }
            }
            public Mesh Build(Vector3[] cells,Mesh source)
            {
                foreach(var p in cells)Shatter(p);
                var points=source.vertices;var ns=source.normals;
                var cs=source.colors32;var tris=source.triangles;
                // Keep folds and attached fibres together within each fragment.
                var groups=new Dictionary<Vector3Int,Vector4>();
                const float size=.123f;
                for(int i=0;i<tris.Length;i+=3)
                {
                    var centre=(points[tris[i]]+points[tris[i+1]]+points[tris[i+2]])/3;
                    var chunk=Vector3Int.RoundToInt(centre/size);
                    if(!groups.TryGetValue(chunk,out var velocity))
                    {
                        velocity=new Vector4(Range(-1.56f,1.56f),Range(.15f,3.35f),Range(-3.4f,-1),Range(-11,11));
                        groups.Add(chunk,velocity);
                    }
                    var axis=new Vector4(chunk.x*size,chunk.y*size,chunk.z*size,2);
                    for(int j=0;j<3;j++)
                    {
                        int v=tris[i+j];
                        Add(points[v],ns[v],cs[v],axis,velocity);
                    }
                }
                var order=new int[vertex.Count];
                for(int i=0;i<order.Length;i++)order[i]=i;
                var mesh=new Mesh{name="终幕 · 封存架破片",indexFormat=IndexFormat.UInt32};
                mesh.SetVertices(vertex);mesh.SetNormals(normal);mesh.SetColors(color);
                mesh.SetUVs(0,pivot);mesh.SetUVs(1,flight);mesh.SetTriangles(order,0,false);
                mesh.bounds=new Bounds(new Vector3(0,7,19),new Vector3(17,17,15));
                mesh.UploadMeshData(true);
                return mesh;
            }
        }
    }
}
