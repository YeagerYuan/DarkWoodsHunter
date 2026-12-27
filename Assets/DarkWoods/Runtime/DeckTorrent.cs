using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // 整波弧线共用一个网格。只在选定落点后生成一次，着色器控制浪头和断续水尾。
    internal sealed class DeckTorrent : MonoBehaviour
    {
        const int Steps=34, Sides=10;
        static readonly Vector2[] directions=RadialDirections();
        static Vector2[] RadialDirections()
        {
            var circle=new Vector2[Sides];
            for(int i=0;i<Sides;i++)
            {
                var a=2*Mathf.PI*i/Sides;
                circle[i]=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
            }
            return circle;
        }
        readonly List<Vector3> vertices=new(),radial=new();
        readonly List<Vector4> samples=new(),ballistics=new();
        readonly List<int> triangles=new();
        readonly List<MarineSpray> foam=new();
        readonly List<float> times=new();
        Mesh mesh;
        MeshRenderer sheet;
        Material water;
        float tail, longest;

        public static DeckTorrent Create(Transform parent)
        {
            var root=new GameObject("海面至甲板 · 抛射水流");
            root.transform.SetParent(parent,false);
            var fx=root.AddComponent<DeckTorrent>();
            fx.mesh=new Mesh{name="海浪轨迹"};
            fx.mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh=fx.mesh;
            fx.sheet=root.AddComponent<MeshRenderer>();
            fx.sheet.shadowCastingMode=ShadowCastingMode.Off;
            fx.sheet.receiveShadows=false;
            fx.sheet.sharedMaterial=fx.water=new Material(Resources.Load<Shader>("DeckTorrent"));
            fx.sheet.enabled=false;
            return fx;
        }

        public void ReserveGeometry(int count)
        {
            // Reserve both streams before the first warning, including capped airborne spray.
            int drops=Mathf.Min(count*160,9600);
            int n=count*(Steps+1)*Sides+drops*4;
            if(n<=vertices.Capacity)return;
            vertices.Capacity=radial.Capacity=samples.Capacity=ballistics.Capacity=n;
            triangles.Capacity=count*Steps*Sides*6+drops*6;
            times.Capacity=count;
        }
        public void Reserve(int count)
        {
            while(foam.Count<count)foam.Add(MarineSpray.Create(transform,false,false));
        }
        public void Prepare(List<GameObject> marks,bool port,LeviathanPhase c,float actualRadius)
        {
            Hide();
            vertices.Clear();radial.Clear();samples.Clear();ballistics.Clear();triangles.Clear();times.Clear();
            longest=0;
            tail=Mathf.Min(.56f,c.水柱持续*.92f);
            water.SetFloat("_Tail",tail);
            for(int i=0;i<marks.Count;i++)
            {
                var target=marks[i].transform.localPosition;
                float seed=Mathf.Repeat(i*.618034f+target.z*.074f,1);
                float edge=port?1:Mathf.Sign(target.x);
                float z=target.z+15*(seed-.5f);
                if(edge<0 && Mathf.Abs(z)<7)z=Mathf.Sign(z)*(7+3*seed);
                var source=new Vector3(edge*(23+10*Mathf.Repeat(seed*3.17f,1)),port?-1.54f:-2.88f,z);
                float span=Vector3.Distance(source,target);
                float peak=Mathf.Clamp(c.水柱高度*.42f+span*.18f+7*(seed-.5f),5,23);
                float flight=Mathf.Min(c.水柱预警,Mathf.Clamp(.44f+.021f*span+.57f*seed,.69f,1.72f));
                times.Add(flight);
                longest=Mathf.Max(longest,flight);
                if(foam.Count<=i)foam.Add(MarineSpray.Create(transform,false,false));
                foam[i].transform.localPosition=source;
                float radius=Mathf.Clamp(actualRadius*.25f,.19f,1.07f);
                Arc(source,target,peak,flight,seed,radius);
                Spindrift(source,target,peak,flight,seed,radius,Mathf.Min(160,9600/marks.Count));
            }
            mesh.Clear();
            var format=vertices.Count>65535 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            if(mesh.indexFormat!=format)mesh.indexFormat=format;
            mesh.SetVertices(vertices);mesh.SetNormals(radial);mesh.SetUVs(0,samples);mesh.SetUVs(1,ballistics);
            mesh.SetTriangles(triangles,0);
            mesh.bounds=new Bounds(mesh.bounds.center,mesh.bounds.size+Vector3.one*12);
        }

        void Arc(Vector3 a,Vector3 b,float height,float flight,float seed,float r)
        {
            Vector3 right=Vector3.Cross(b-a,Vector3.up).normalized;
            for(int k=0;k<=Steps;k++)
            {
                float t=k/(float)Steps;
                var centre=Vector3.Lerp(a,b,t)+Vector3.up*(4*height*t*(1-t));
                var tangent=b-a+Vector3.up*(4*height*(1-2*t));
                var up=Vector3.Cross(tangent,right).normalized;
                int row=vertices.Count;
                for(int j=0;j<Sides;j++)
                {
                    var axis=directions[j];
                    vertices.Add(centre);
                    radial.Add(right*axis.x+up*axis.y);
                    samples.Add(new Vector4(t,flight,seed,r));
                    ballistics.Add(new Vector4(tangent.x,tangent.y,tangent.z,height));
                    if(k==0)continue;
                    int p=row+j,q=row+(j+1)%Sides;
                    triangles.Add(p-Sides);triangles.Add(q-Sides);triangles.Add(p);
                    triangles.Add(q-Sides);triangles.Add(q);triangles.Add(p);
                }
            }
        }

        // 每滴飞沫独立采样弹道和延时。含落地后沿入射方向打散的二次碎浪。
        // 高覆盖率下限制飞沫总数，仍保留全部水柱的弧线和落点。
        void Spindrift(Vector3 a,Vector3 b,float height,float flight,float seed,float radius,int drops)
        {
            var d=b-a;
            for(int i=0;i<drops;i++)
            {
                float id=Mathf.Repeat(i*.618034f+seed,1);
                float size=radius*(i%4==0?.32f+id*.41f:.025f+.068f*id);
                int first=vertices.Count;
                for(int j=0;j<4;j++)
                {
                    vertices.Add(a);
                    radial.Add(new Vector3(j==0 || j==3?-1:1,j<2?-1:1,0));
                    samples.Add(new Vector4(i/(float)drops,flight,id,-size));
                    ballistics.Add(new Vector4(d.x,d.y,d.z,height));
                }
                triangles.Add(first);triangles.Add(first+2);triangles.Add(first+1);
                triangles.Add(first);triangles.Add(first+3);triangles.Add(first+2);
            }
        }

        public void Frame(float sinceImpact)
        {
            bool active=sinceImpact>=-longest && sinceImpact<tail;
            if(!active && !sheet.enabled)return;
            sheet.enabled=active;
            water.SetFloat("_Clock",sinceImpact);
            for(int i=0;i<times.Count;i++)
            {
                float t=active?(sinceImpact+times[i])/(times[i]+tail):0;
                foam[i].Frame(foam[i].transform.position,t,5.2f+times[i],10,false);
            }
        }

        public void Hide()
        {
            sheet.enabled=false;
            foreach(var f in foam)f.Frame(f.transform.position,0,0,0,false);
        }

        void OnDestroy()
        {
            if(mesh)Destroy(mesh);
            if(water)Destroy(water);
        }
    }
}
