using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using V = UnityEngine.Vector3;
using Object = UnityEngine.Object;

namespace DarkWoods.EditorTools
{
    public static partial class HarbourGarage
    {
        // The prefab keeps its component values, wheel references, submesh slots and file IDs.
        static bool contoursOnly;
        public static string RefreshContours()
        {
            if(EditorApplication.isPlayingOrWillChangePlaymode||EditorApplication.isCompiling)
                throw new InvalidOperationException("请退出运行模式并等待编译完成。");
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(CarPath);
            if(!prefab)throw new InvalidOperationException("缺少原始载具预制体");
            var preview=EditorSceneManager.NewPreviewScene();
            try{
                contoursOnly=true;
                MakePaints();
                var g=new GameObject("车身曲面预览");SceneManager.MoveGameObjectToScene(g,preview);
                var car=g.AddComponent<TideCar>();Shell(car);Cabin(car);Rim(g.transform,-1);Rim(g.transform,1);
                int total=0;
                foreach(var mf in prefab.GetComponentsInChildren<MeshFilter>(true)){
                    var mesh=mf.sharedMesh;
                    if(!mesh||mesh.subMeshCount!=mf.GetComponent<MeshRenderer>().sharedMaterials.Length)
                        throw new InvalidOperationException(mf.name+" 的材质槽不匹配");
                    total+=mesh.triangles.Length/3;
                    AssetDatabase.SaveAssetIfDirty(mesh);
                }
                return "已刷新外观，共 "+total+" 个三角面。";
            }finally{
                contoursOnly=false;EditorSceneManager.ClosePreviewScene(preview);
            }
        }
        sealed partial class Panel
        {
            readonly Dictionary<int,V> curvedNormals=new();
            int Vertex(V point,V normal)
            {
                int index=vertices.Count;vertices.Add(point);
                if(normal.sqrMagnitude>1e-8f)curvedNormals.Add(index,normal.normalized);
                return index;
            }
            void ApplyNormals(Mesh mesh)
            {
                if(curvedNormals.Count==0)return;
                var ns=mesh.normals;
                foreach(var pair in curvedNormals)ns[pair.Key]=pair.Value;
                mesh.normals=ns;
            }
            void Tri(int slot,int a,int b,int c)
            {
                var cross=V.Cross(vertices[b]-vertices[a],vertices[c]-vertices[a]);
                if(cross.sqrMagnitude<1e-17f)return;
                if(curvedNormals.TryGetValue(a,out V facing)&&V.Dot(cross,facing)<0)(b,c)=(c,b);
                facets[slot].Add(a);facets[slot].Add(b);facets[slot].Add(c);
            }
            void Stitch(int slot,int a,int b,int c,int d)
            {
                Tri(slot,a,b,c);Tri(slot,a,c,d);
            }
            // Round in plan independently from the vertical edge roll. The crown also
            // bends the underside, keeping the roof thin without lowering the headliner.
            public void Soft(int slot,float x,float y,float z,float width,float height,float depth,
                float corner,float roll,float crown=0,float pitch=0,float yaw=0,float bow=0,int quality=4)
            {
                float w=width*.5f,h=height*.5f,d=depth*.5f;
                float r=Mathf.Min(corner,Mathf.Min(w,d)*.956f);
                float b=Mathf.Min(roll,Mathf.Min(r,h)*.96f);
                int bevel=quality>3?3:2, straight=crown!=0||bow!=0?7:0;
                var q=Quaternion.Euler(pitch,yaw,0);
                var center=new V(x,y,z);
                var points=new List<(V core,V radial)>();
                for(int k=0;k<4;k++){
                    int sx=k==0||k==3?1:-1, sz=k<2?1:-1;
                    var core=new V(sx*(w-r),0,sz*(d-r));
                    for(int i=0;i<=quality;i++){
                        float theta=(k+(float)i/quality)*Mathf.PI*.5f;
                        points.Add((core,new V(Mathf.Cos(theta),0,Mathf.Sin(theta))));
                    }
                    if(k==0||k==2)for(int i=1;i<=straight;i++)
                        points.Add((new V(core.x*(1-2f*i/(straight+1)),0,core.z),V.forward*sz));
                }
                int count=points.Count;
                var rows=new int[2*(bevel+1),count];
                for(int j=0;j<2*(bevel+1);j++){
                    int sign=j<=bevel?-1:1;
                    float phi=sign*(sign<0?bevel-j:j-bevel-1)*Mathf.PI*.5f/bevel;
                    for(int k=0;k<count;k++){
                        var v=points[k];
                        V p=v.core+v.radial*(r-b+b*Mathf.Cos(phi))+V.up*(sign*(h-b)+b*Mathf.Sin(phi));
                        V n=v.radial*Mathf.Cos(phi)+V.up*Mathf.Sin(phi);
                        p.y+=crown*(1-p.x*p.x/(w*w));
                        n.x+=2*crown*p.x*n.y/(w*w);
                        p.z+=bow*(1-(x+p.x)*(x+p.x));
                        n.x+=2*bow*(x+p.x)*n.z;
                        rows[j,k]=Vertex(center+q*p,q*n);
                    }
                    if(j>0)for(int k=0;k<count;k++){
                        int next=(k+1)%count;
                        Stitch(slot,rows[j-1,k],rows[j,k],rows[j,next],rows[j-1,next]);
                    }
                }
                // Pair front and back vertices with the same X so the curved cap has no diagonal crease.
                int half=count/2;
                for(int side=0;side<2;side++){
                    int row=side*(2*bevel+1);
                    for(int k=0;k<half-1;k++)Stitch(slot,rows[row,k],rows[row,k+1],rows[row,count-2-k],rows[row,count-1-k]);
                }
            }
            public void Windshield()
            {
                int[,] grid=new int[6,21];
                for(int j=0;j<=5;j++)for(int k=0;k<=20;k++){
                    float h=j/5f,u=k*.1f-1;
                    float breadth=Mathf.Lerp(.934f,.773f,h);
                    float flex=1-u*u;
                    var point=new V(breadth*u,.927f+.628f*h+.028f*flex*h,1.001f-.764f*h+flex*(.125f-.047f*h));
                    var normal=new V(u*.238f,1.206f+.1f*flex,1);
                    grid[j,k]=Vertex(point,normal);
                    if(j>0&&k>0)Stitch(Glass,grid[j-1,k-1],grid[j-1,k],grid[j,k],grid[j,k-1]);
                }
            }
            static V Arch(int sign,float t)
            {
                V[] cp={
                    new(.953f,.917f,1.047f),new(.914f,1.046f,.882f),new(.807f,1.467f,.397f),
                    new(.783f,1.55f,.248f),new(.788f,1.573f,.044f),new(.793f,1.581f,-.411f),
                    new(.79f,1.555f,-.81f),new(.81f,1.489f,-1.047f),new(.915f,1.127f,-1.61f),
                    new(.939f,1.013f,-1.79f),new(.942f,.955f,-1.932f)
                };
                float p=Mathf.Clamp(t,0,1)*(cp.Length-1);
                int i=Mathf.Min(cp.Length-2,(int)p);float f=p-i;
                V a=cp[Mathf.Max(i-1,0)],b=cp[i],c=cp[i+1],d=cp[Mathf.Min(i+2,cp.Length-1)];
                V value=.5f*(2*b+(c-a)*f+(2*a-5*b+4*c-d)*f*f+(-a+3*b-3*c+d)*f*f*f);
                value.x*=sign;return value;
            }
            public void Greenhouse(int sign,Panel glazing)
            {
                // A single swept side member joins the pillars to the roof, with narrow inset pinstriping.
                const int spans=50,sides=12;
                V side=sign*V.right;
                var ring=new int[spans+1,sides];
                var light=new int[spans+1,2];var edge=new int[spans+1,2];
                for(int i=0;i<=spans;i++){
                    float t=(float)i/spans;
                    V p=Arch(sign,t);
                    V tangent=(Arch(sign,t+.002f)-Arch(sign,t-.002f)).normalized;
                    V up=V.Cross(V.right,tangent).normalized;
                    V normal=V.Cross(tangent,up)*sign;
                    float radius=.047f+.035f*Mathf.SmoothStep(0,1,Mathf.InverseLerp(.58f,.84f,t));
                    for(int j=0;j<sides;j++){
                        float angle=j*(Mathf.PI*2/sides);
                        V n=normal*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                        ring[i,j]=Vertex(p+radius*n,n);
                    }
                    if(i>0)for(int j=0;j<sides;j++){
                        int k=(j+1)%sides;
                        Stitch(Paint,ring[i-1,j],ring[i,j],ring[i,k],ring[i-1,k]);
                    }
                    if(i>=13 && i<=37){
                        for(int j=0;j<2;j++){
                            float a=.65f+.4f*j;
                            V n=normal*Mathf.Cos(a)+up*Mathf.Sin(a);
                            light[i,j]=Vertex(p+n*(radius+.002f),n);
                        }
                        if(i>13)Stitch(Gold,light[i-1,0],light[i,0],light[i,1],light[i-1,1]);
                    }
                    var owner=i<=30?glazing:this;
                    var lower=new V(.954f*sign,.937f,i<30?p.z:-.764f+(p.z+.81f)*.98f);
                    if(i>=2&&i<=48){
                        edge[i,0]=owner.Vertex(lower,side+.26f*V.up);
                        edge[i,1]=owner.Vertex(p-side*.011f,side+.32f*V.up);
                        if(i>2 && i!=31)owner.Stitch(i<=30?Glass:Paint,edge[i-1,0],edge[i,0],edge[i,1],edge[i-1,1]);
                    }
                }
            }
            public void TaperEnds()
            {
                // Bend every trim piece around the same nose and tail, keeping lamps flush.
                for(int i=0;i<vertices.Count;i++){
                    V p=vertices[i]; float f=Mathf.Clamp01((Mathf.Abs(p.z)-1.99f)/.42f);
                    if(f==0)continue;
                    float direction=Mathf.Sign(p.z);
                    float amount=direction>0?.138f:.099f;
                    float ease=f*f*(3-2*f);
                    if(curvedNormals.TryGetValue(i,out var n)){
                        n.z/=Mathf.Max(.42f,1-amount*6*f*(1-f)*p.x*p.x/.42f);
                        n.x+=n.z*direction*2*amount*ease*p.x;
                        curvedNormals[i]=n.normalized;
                    }
                    p.z-=direction*amount*ease*p.x*p.x;
                    vertices[i]=p;
                }
            }
            public void SteeringRim()
            {
                const int count=48;
                var verts=new int[count,10];
                for(int k=0;k<count;k++){
                    V radial=Quaternion.Euler(0,0,k*(360f/count))*V.up;
                    for(int j=0;j<10;j++){
                        float a=j*(2*Mathf.PI/10);
                        var n=radial*Mathf.Cos(a)+V.forward*Mathf.Sin(a);
                        verts[k,j]=Vertex(radial*.179f+n*.017f,n);
                    }
                }
                for(int k=0;k<count;k++)for(int j=0;j<10;j++)
                    Stitch(Black,verts[k,j],verts[(k+1)%count,j],verts[(k+1)%count,(j+1)%10],verts[k,(j+1)%10]);
            }
            public void Fender(int s,int end)
            {
                const int steps=32;
                var grid=new int[steps+1,10];
                float axle=end*1.465f;
                for(int i=0;i<=steps;i++){
                    float angle=i*Mathf.PI/steps;
                    float sy=Mathf.Sin(angle),dz=Mathf.Cos(angle);
                    V dir=new V(0,sy,dz),side=V.right*s,origin=new V(0,.394f,axle);
                    float edge=dz*.529f;
                    float cap=.991f-end*edge*.078f+.018f*sy;
                    int P(float x,float radius,V normal)=>Vertex(origin+dir*radius+side*x,normal);
                    grid[i,0]=P(.746f,.456f,-dir);
                    grid[i,1]=P(1.014f,.456f,-dir);
                    grid[i,2]=P(1.055f,.466f,side-dir);
                    grid[i,3]=P(1.07f,.482f,side);
                    grid[i,4]=P(1.076f,.506f,side);
                    grid[i,5]=P(1.061f,.526f,side+.5f*dir);
                    grid[i,6]=Vertex(new V(1.033f*s,Mathf.Lerp(.394f+sy*.526f,cap,.47f),axle+edge),side+.31f*V.up);
                    grid[i,7]=Vertex(new V(.994f*s,cap-.028f,axle+edge),side+.73f*V.up);
                    grid[i,8]=Vertex(new V(.944f*s,cap,axle+edge),.29f*side+V.up);
                    grid[i,9]=Vertex(new V(.748f*s,cap+.006f,axle+edge),V.up);
                    if(i==0)continue;
                    for(int j=0;j<9;j++)
                        Stitch(j<3?Black:j<5?Wheel:Paint,grid[i-1,j],grid[i,j],grid[i,j+1],grid[i-1,j+1]);
                }
            }
            public void Tire()
            {
                var radial=new[]{.247f,.31f,.35f,.372f,.385f,.389f,.389f,.385f,.372f,.35f,.31f,.247f};
                var width=new[]{-.118f,-.134f,-.132f,-.121f,-.098f,-.067f,.067f,.098f,.121f,.132f,.134f,.118f};
                const int steps=56;
                int[,] grid=new int[radial.Length,steps];
                for(int j=0;j<radial.Length;j++)for(int k=0;k<steps;k++){
                    float angle=k*(2*Mathf.PI/steps);
                    var facet=new V(0,Mathf.Cos(angle),Mathf.Sin(angle));
                    int a=Mathf.Max(0,j-1),b=Mathf.Min(j+1,radial.Length-1);
                    var normal=facet*(width[b]-width[a])-V.right*(radial[b]-radial[a]);
                    grid[j,k]=Vertex(V.right*width[j]+facet*radial[j],normal);
                }
                for(int j=1;j<radial.Length;j++)for(int k=0;k<steps;k++){
                    int next=(k+1)%steps;
                    Stitch(Tyre,grid[j-1,k],grid[j,k],grid[j,next],grid[j-1,next]);
                }
            }
        }
    }
}
