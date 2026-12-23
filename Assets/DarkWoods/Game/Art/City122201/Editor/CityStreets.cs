using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace DarkWoods.City122201
{
    public static partial class CityAssembly
    {
        // Keep the street open to view. The concrete toe and the steel louvres
        // share one collision volume per run, outside both interception lanes.
        internal static void TrainingEdges(Transform roads)
        {
            const string label="机修站 · 折返外缘";
            if(roads.Find(label))return;
            var edges=new GameObject(label).transform;
            edges.SetParent(roads,false);
            Undo.RegisterCreatedObjectUndo(edges.gameObject,"安装机修站外缘");
            void Fence(string name,Vector3 p,float yaw,float length,int bays)
            {
                var b=new Part(edges,name,p,yaw);
                b.Barrier(new Vector3(0,1.52f,0),new Vector3(length,3.18f,.53f));
                b.Box("ash",0,.29f,0,length,.8f,.56f);
                float stride=length/bays;
                for(int i=0;i<bays;i++)
                {
                    float x=(i+.5f)*stride-length*.5f;
                    b.Box("concrete",x,.79f,0,stride-.025f,.92f,.43f);
                    b.Box("iron",x,1.25f,0,stride-.03f,.1f,.5f);
                    b.Box("black",x,3.05f,0,stride-.02f,.13f,.23f);
                    b.Box("iron",x-stride*.5f+.075f,1.96f,0,.14f,2.35f,.29f);
                    for(int j=0;j<5;j++)
                        b.Box(i%4==2?"rust":"iron",x+.05f,1.41f+j*.34f,0,stride-.16f,.13f,.09f);
                    foreach(int side in new[]{-1,1})
                    {
                        b.Box("black",x,.937f,.23f*side,stride*.51f,.18f,.035f);
                        b.Box(i%3==1?"zinc":"ochre",x,.94f,.255f*side,stride*.46f,.095f,.02f);
                    }
                }
                b.Finish("Verge_"+name);
            }
            Fence("北侧百叶",new Vector3(-38.25f,0,152.04f),0,52.5f,14);
            Fence("北闸西端",new Vector3(-12.3f,0,151.19f),90,1.42f,1);
            Fence("北闸东端",new Vector3(5.33f,0,150.72f),0,2.66f,1);
            Fence("东侧护栏",new Vector3(6.34f,0,141.73f),90,17.5f,5);
            Fence("西侧护栏",new Vector3(-64.34f,0,125.96f),90,51.65f,14);
            Fence("南侧护栏",new Vector3(-41.55f,0,100.10f),0,45.58f,12);
        }

        // The first submesh of each 28 street consists of consecutive road quads.
        // Keep the source collider, markings and gutters. UV3 only touches road vertices.
        static void Approach(Transform city,MeshFilter filter)
        {
            var source=filter.sharedMesh;
            var tr=filter.transform;
            var points=source.vertices;
            var index=source.GetTriangles(0);
            var profile=new Vector3[points.Length];
            var strip=new Part(city,"路床与侧沟 · "+tr.name,tr.position);
            float station=0;
            for(int j=0;j<index.Length;j+=6)
            {
                if(j+5>=index.Length || index[j]!=index[j+3] || index[j+2]!=index[j+4])
                    throw new InvalidOperationException("路段拓扑已更改 "+tr.name);
                int a=index[j],b=index[j+1],c=index[j+2],d=index[j+5];
                Vector3 start=(points[a]+points[d])*.5f, end=(points[b]+points[c])*.5f;
                float radius=Vector3.Distance(points[a],points[d])*.5f;
                profile[a]=new Vector3(-1,radius,station);
                profile[d]=new Vector3(1,radius,station);
                station+=Vector3.Distance(start,end);
                radius=Vector3.Distance(points[b],points[c])*.5f;
                profile[b]=new Vector3(-1,radius,station);
                profile[c]=new Vector3(1,radius,station);

                // Use the exact four asphalt vertices as the rim. The existing submesh is
                // the only top face. Continuous soffit and outside edges bear on the crossheads.
                Vector3 drop=Vector3.down*.42f;
                void Side(int from,int to) => strip.Panel("ash",points[to],points[from],
                    points[from]+drop,points[to]+drop);
                strip.Panel("ash",points[a]+drop,points[d]+drop,points[c]+drop,points[b]+drop);
                Side(a,b);
                Side(c,d);
                if(j==0) Side(d,a);
                if(j+6==index.Length) Side(b,c);

                // Segmented concrete fascia, recessed slotted inlets and chipped kerbs.
                for(int side=0;side<2;side++)
                {
                    Vector3 p=points[side==0?a:d], q=points[side==0?b:c];
                    var inward=(start+end-p-q).normalized;
                    var span=(q-p).normalized;
                    var offset=Vector3.down*.36f+inward*.28f;
                    strip.Beam("ash",p+offset,q+offset,.69f,.57f);
                    if((j/6+side)%3!=1 || (q-p).magnitude<1.54f) continue;
                    var center=(p+q)*.5f+inward*.167f+Vector3.up*.018f;
                    // Sink the pan into the road while keeping its lip beneath the iron bars.
                    var pan=center-Vector3.up*.02f;
                    strip.Beam("black",pan-span*.561f,pan+span*.561f,.243f,.061f);
                    for(int l=-6;l<=6;l++)
                    {
                        var at=center+span*(l*.083f)+Vector3.up*.014f;
                        strip.Beam("iron",at-span*.021f,at+span*.021f,.237f,.02f);
                    }
                    if(j%12==0)
                    {
                        var chip=center-span*.69f+Vector3.up*.012f-inward*.088f;
                        strip.Beam("concrete",chip,chip-span*.129f+Vector3.up*.028f,.17f,.144f);
                        strip.Beam("rust",chip+span*.04f,chip+span*.103f,.082f,.111f);
                    }
                }
                if(start.y<-.01f || end.y<-.01f)
                {
                    var mid=(start+end)*.5f;
                    float top=tr.position.y+mid.y-.28f;
                    if(top>1)
                    {
                        strip.Box("concrete",mid.x,mid.y-.45f,mid.z,7.94f,.48f,.78f);
                        foreach(int side in new[]{-1,1})
                            strip.Box("ash",mid.x+side*2.85f,mid.y-.28f-(top+.82f)*.5f,mid.z,.79f,top+.82f,.74f);
                    }
                }
            }
            strip.Finish("Edge_"+tr.name);
            if (!AssetDatabase.GetAssetPath(source).StartsWith(Generated+"/",StringComparison.Ordinal))
            {
                var copy=UnityEngine.Object.Instantiate(source);
                copy.SetUVs(3,new List<Vector3>(profile));
                Undo.RecordObject(filter,"保存弯道轮迹坐标");
                filter.sharedMesh=Persist(copy,"Road_"+tr.name);
                PrefabUtility.RecordPrefabInstancePropertyModifications(filter);
            }
        }
    }
}
