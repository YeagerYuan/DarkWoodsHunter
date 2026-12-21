using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using DarkWoods;

namespace Breakwater
{
    [Serializable]
    public struct AvenuePivot
    {
        public string id;
        public Vector3 origin;
    }

    // BW3 is always read from the six-lane master, including collision and every LOD.
    internal static class AvenueGeometry
    {
        static readonly string[] NS = { "P0280","P0282","P0283","P0284","P0285","P0286","P0287","P0288" };
        static readonly string[] EW = { "P0245","P0257","P0266","P0275","P0293","P0302","P0311","P0320" };
        static readonly Color32 White = new(222,222,207,71), Yellow = new(248,187,43,70);
        public static void Rebuild(Mesh mesh, string key, bool collision, bool trunk, Vector3 origin, AvenueLayout profile)
        {
            if (!profile.Valid) return;
            var v=mesh.vertices;
            // The four small rounded corner aprons have an oversized low-res collision hull.
            var center=mesh.bounds.center+origin;
            bool corner=collision && v.Length==83 && (key=="P0017"||key=="P0018") &&
                Mathf.Abs(Mathf.Abs(center.x)-9.6f)<.8f && Mathf.Abs(Mathf.Abs(center.z)-9.6f)<.8f;
            float Apron(float d)=>Mathf.Sign(d)*(9.64f+(Mathf.Abs(d)-9)*.62f);
            for (int i=0;i<v.Length;i++)
            {
                var world=v[i]+origin;
                if(corner)world=new Vector3(Apron(world.x),world.y,Apron(world.z));
                v[i]=profile.Map(world)-origin;
            }
            int index=trunk?Array.IndexOf(EW,key):-1;
            bool east=index>=0;
            if(trunk && !east) index=Array.IndexOf(NS,key);
            if (index<0 || collision)
            {
                mesh.vertices=v; mesh.RecalculateBounds();
                return;
            }
            // Each road sector has a final run of paint vertices with a reserved colour and elevation.
            // Strip that run alone. Other decals, debris, drain covers and cross-street geometry survive.
            var col=mesh.colors32;
            int cut=v.Length;
            while(cut>0 && Mathf.Abs(v[cut-1].y+origin.y-.033f)<.001f &&
                (col[cut-1].Equals(White)||col[cut-1].Equals(Yellow))) cut--;
            if (cut==v.Length) throw new InvalidOperationException("未找到六车道路面标线 "+mesh.name);
            var pos=new List<Vector3>(new ArraySegment<Vector3>(v,0,cut));
            var colors=new List<Color32>(new ArraySegment<Color32>(col,0,cut));
            var normals=new List<Vector3>(new ArraySegment<Vector3>(mesh.normals,0,cut));
            var uv=mesh.HasVertexAttribute(VertexAttribute.TexCoord0) ? new List<Vector2>(new ArraySegment<Vector2>(mesh.uv,0,cut)) : null;
            var indices=new List<int>();
            var old=mesh.triangles;
            for(int i=0;i<old.Length;i+=3)
                if(old[i]<cut && old[i+1]<cut && old[i+2]<cut)
                { indices.Add(old[i]);indices.Add(old[i+1]);indices.Add(old[i+2]); }
            int Add(Vector3 world,Color32 paint,Vector3 normal)
            {
                colors.Add(paint); normals.Add(normal); pos.Add(world-origin);
                uv?.Add(new Vector2(world.x,world.z));return pos.Count-1;
            }
            void Polygon(Vector3 a, Vector3 b, Vector3 c, Vector3? d, Color32 paint)
            {
                var n=Vector3.Cross(b-a,c-a).normalized;
                int k=Add(a,paint,n);Add(b,paint,n);Add(c,paint,n);
                indices.Add(k);indices.Add(k+1);indices.Add(k+2);
                if(d.HasValue){Add(d.Value,paint,n);indices.Add(k);indices.Add(k+2);indices.Add(k+3);}
            }
            Draw(profile,east,index,Polygon);
            var name=mesh.name;
            mesh.Clear();mesh.name=name;
            mesh.indexFormat=pos.Count>65535?IndexFormat.UInt32:IndexFormat.UInt16;
            mesh.SetVertices(pos);mesh.SetNormals(normals);mesh.SetColors(colors);
            if(uv!=null)mesh.SetUVs(0,uv);
            mesh.SetTriangles(indices,0,true);
            if(uv!=null)mesh.RecalculateTangents();
        }

        public static (float lo,float hi) Span(AvenueLayout layout,bool east,int index)
        {
            var crossing=layout.Along(!east);
            return (HarbourGrid.Line(index)+(index==4?crossing.Half:5.8f),
                    HarbourGrid.Line(index+1)-(index==3?crossing.Half:5.8f));
        }

        public delegate void Face(Vector3 a,Vector3 b,Vector3 c,Vector3? d,Color32 tint);
        public static void Draw(AvenueLayout layout,bool east,int index,Face face)
        {
            var road=layout.Along(east);
            var (lo,hi)=Span(layout,east,index);
            float h=road.Half, w=road.laneWidth, barrier=road.Island;
            Vector3 At(float u,float t,float y=.033f)=>east?new(t,y,-u):new(u,y,t);
            void Rect(float x0,float x1,float a,float b,Color32 col,float y=.033f)
            {
                face(At(x0,a,y),At(x0,b,y),At(x1,b,y),At(x1,a,y),col);
            }
            float lGap=index==4?1.52f:.64f, rGap=index==3?1.52f:.64f;
            float begin=lo+lGap+4.05f, end=hi-rGap-4.05f;
            if (road.median)
            {
                // A 1.2 m wide island, with open gaps at pedestrian crossings.
                var grey=new Color32(157,164,158,32);
                var black=new Color32(44,48,47,38);
                var a=At(-barrier,begin,0);var b=At(-barrier,end,0);
                var c=At(barrier,end,0);var d=At(barrier,begin,0);var t=Vector3.up*.34f;
                face(b,b+t,a+t,a,grey);face(c,c+t,b+t,b,grey);
                face(d,d+t,c+t,c,grey);face(a,a+t,d+t,d,grey);
                Rect(-barrier,barrier,begin,end,grey,.34f);
                foreach(float sign in new[]{-1f,1f})
                {
                    float x=sign*.51f;
                    Rect(x-.066f,x+.066f,begin,end,Yellow,.346f);
                }
                for(int i=0;i<6;i++)
                {
                    Rect(-.43f,.43f,begin+i*.38f,begin+(i+1)*.38f,i%2==0?Yellow:black,.347f);
                    Rect(-.43f,.43f,end-(i+1)*.38f,end-i*.38f,i%2==0?Yellow:black,.347f);
                }
            }
            foreach(int s in new[]{-1,1})
            {
                float stop=s>0?end:begin;
                float Approach(float d)=>stop-s*d;
                float edge=s*(h-.27f);
                Rect(edge-.08f,edge+.08f,lo+.04f,hi-.04f,White);
                float center=s*(barrier+.125f);
                Rect(center-.063f,center+.063f,begin,end,Yellow);
                int bars=Mathf.Max(3,Mathf.RoundToInt((h-.48f)/.74f));
                for(int k=0;k<bars;k++)
                {
                    float u=s*(k+.5f)*(h-.22f)/bars;
                    // Walkers cross both carriageways at either end of the sector.
                    Rect(u-.20f,u+.20f,lo+lGap,lo+lGap+2.90f,White);
                    Rect(u-.20f,u+.20f,hi-rGap-2.90f,hi-rGap,White);
                }
                float ll=s*(barrier+.22f),rr=s*(h-.31f);
                Rect(Mathf.Min(ll,rr),Mathf.Max(ll,rr),stop-.17f,stop+.17f,White);
                for(int j=0;j<road.EachWay;j++)
                {
                    float lane=road.Center(j);
                    Vector3 P(float x,float z)=>At((lane+x)*s,Approach(5.9f-z));
                    face(P(-.11f,-1.94f),P(-.11f,.67f),P(.11f,.67f),P(.11f,-1.94f),White);
                    face(P(-.53f,.67f),P(0,2.14f),P(.53f,.67f),null,White);
                    void Branch(int f)
                    {
                        var a=P(f*.11f,-.82f);var b=P(f*.11f,-.5f);
                        var c=P(f*.65f,-.04f);var d=P(f*.65f,-.36f);
                        if(f==1)face(a,b,c,d,White);else face(d,c,b,a,White);
                        var q=P(f*.23f,.09f);var r=P(f*1.1f,.2f);var t=P(f*.81f,-.61f);
                        face(f==1?q:t,r,f==1?t:q,null,White);
                    }
                    if(j==0) Branch(-1);
                    if(j==road.EachWay-1) Branch(1);
                    if(j==0)continue;
                    float u=s*(j*w+barrier);
                    float solid=Approach(9.6f);
                    Rect(u-.074f,u+.074f,Mathf.Min(stop,solid),Mathf.Max(stop,solid),White);
                    for(float a=begin+1.5f;a<end-1.5f;a+=5.8f)
                    {
                        float x0,x1;
                        // A solid approach on the incoming side; dashes across the rest of this carriageway.
                        if(s>0){x0=a;x1=Mathf.Min(a+3,solid-.8f);}
                        else {x0=Mathf.Max(a,solid+.8f);x1=Mathf.Min(a+3,end-.2f);}
                        if(x1-x0>.6f)Rect(u-.074f,u+.074f,x0,x1,White);
                    }
                }
            }
        }
    }
}
