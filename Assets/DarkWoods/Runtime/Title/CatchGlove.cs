using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods.Opening
{
    // One dynamic glove on the portrait instance. Each strip follows the knuckles of one finger.
    internal sealed class CatchGlove
    {
        readonly Mesh mesh;
        readonly Material leather;
        readonly Transform space;
        const int Sides=18;
        readonly List<Vector3> points=new(1600),normals=new(1600);
        readonly List<int> faces=new(7200);
        readonly List<Color32> colors=new(1600);
        readonly Vector3[] line=new Vector3[12];
        readonly float[] radii=new float[12];
        bool first=true;
        int count;
        public CatchGlove(Transform root,Shader capture){
            space=root;
            var go=new GameObject("持枪 · 贴合手套",typeof(MeshFilter),typeof(MeshRenderer));
            go.transform.SetParent(root,false);
            mesh=new Mesh{name="兰 · 握持",hideFlags=HideFlags.HideAndDontSave};
            mesh.MarkDynamic();
            leather=new Material(capture){hideFlags=HideFlags.HideAndDontSave};
            leather.SetFloat("_Metal",2);go.GetComponent<MeshRenderer>().sharedMaterial=leather;
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
        }
        void Ring(Vector3 center,float radius){
            line[count]=center-space.position;radii[count]=radius;count++;
        }
        void Finish(byte shade,float flatten=1,bool seam=false){
            Vector3 side=Vector3.right;
            for(int k=0;k<count;k++){
                var up=(line[Mathf.Min(count-1,k+1)]-line[Mathf.Max(0,k-1)]).normalized;
                side=Vector3.ProjectOnPlane(side,up);
                if(side.sqrMagnitude<.005f)side=Vector3.ProjectOnPlane(Vector3.forward,up);
                side.Normalize();
                Vector3 depth=Vector3.Cross(side,up);
                int start=points.Count;
                for(int s=0;s<Sides;s++){
                    float a=2*Mathf.PI*s/Sides;
                    var u=side*Mathf.Cos(a);var v=depth*Mathf.Sin(a);
                    points.Add(line[k]+(u+v*flatten)*radii[k]);
                    normals.Add((u+v/flatten).normalized);
                    colors.Add(new Color32(shade,(byte)(seam?255:0),0,255));
                    if(!first || k==0)continue;
                    int i=start+s,j=start+(s+1)%Sides;
                    faces.Add(i-Sides);faces.Add(j-Sides);faces.Add(i);
                    faces.Add(j-Sides);faces.Add(j);faces.Add(i);
                }
            }
            count=0;
        }
        void Digit(Vector3 a,Vector3 b,Vector3 c,Vector3 d,float size,byte tone){
            Ring(a,.36f*size);
            Ring(Vector3.Lerp(a,b,.34f),size);
            Ring(Vector3.Lerp(a,b,.82f),.91f*size);
            Ring(.8f*b+.1f*(a+c),.99f*size);
            Ring(Vector3.Lerp(b,c,.17f),.83f*size);
            Ring(Vector3.Lerp(b,c,.78f),.81f*size);
            Ring(.8f*c+.1f*(b+d),.87f*size);
            Ring(Vector3.Lerp(c,d,.25f),.77f*size);
            Ring(Vector3.Lerp(c,d,.82f),.67f*size);
            Ring(d,.30f*size);
            Ring(d+(d-c).normalized*.001f,0);
            Finish(tone);
        }
        public void Fit(Vector3 wrist,Vector3 elbow,Vector3 hinge,Quaternion hold){
            points.Clear();normals.Clear();colors.Clear();
            Vector3 x=Vector3.left,y=Vector3.up,z=Vector3.forward;
            Vector3 axis=(wrist-elbow).normalized;
            Vector3 at=hinge+hold*new Vector3(0,-.046f,-.048f);
            Vector3 knuckle=at-.014f*x+.003f*y;
            // The forearm mesh is offset from its bone. Fit a snug, closed cuff over the fabric.
            var cuff=wrist-x*.012f+.002f*y+.039f*z;
            var seamAxis=Vector3.Lerp(new Vector3(axis.x,axis.y,axis.z*.22f),y,.36f).normalized;
            var join=Vector3.Lerp(wrist,cuff,.51f);
            Ring(join-.017f*seamAxis,0);Ring(join-.014f*seamAxis,.027f);Ring(join,.031f);
            Ring(Vector3.Lerp(join,at,.3f),.034f);Ring(Vector3.Lerp(join,at,.7f),.036f);
            Ring(at,.037f);Ring(at+.022f*y,.035f);Ring(at+.036f*y,.016f);Ring(at+.039f*y,0);
            Finish(62,.80f);
            Ring(cuff-.034f*seamAxis,0);Ring(cuff-.033f*seamAxis,.035f);
            Ring(cuff-.031f*seamAxis,.041f);Ring(cuff-.028f*seamAxis,.041f);
            Ring(cuff-.026f*seamAxis,.040f);Ring(cuff-.019f*seamAxis,.0395f);
            Ring(cuff-.016f*seamAxis,.040f);Ring(cuff-.013f*seamAxis,.0395f);
            Ring(cuff+.006f*seamAxis,.037f);Ring(cuff+.011f*seamAxis,.035f);
            Ring(cuff+.014f*seamAxis,.032f);Ring(cuff+.015f*seamAxis,0);
            Finish(99,.78f);
            Ring(cuff-.021f*seamAxis,.0404f);Ring(cuff-.019f*seamAxis,.0404f);Finish(179,.78f,true);
            Ring(cuff+.0035f*seamAxis,.0382f);Ring(cuff+.005f*seamAxis,.0382f);Finish(160,.78f);
            var root=knuckle-.006f*x+.019f*y+.004f*z;
            var guard=hinge-.006f*x+.005f*z;
            var tip=hinge-.016f*x+.036f*y+.003f*z;
            Digit(root,Vector3.Lerp(root,guard,.55f)+x*.007f+z*.012f,Vector3.Lerp(guard-.008f*x,tip,.19f)+.009f*z,tip,.0096f,132);
            for(int i=0;i<3;i++){
                float s=i*.0164f;
                var start=knuckle-.008f*x+y*(.012f-s)+.004f*z;
                var fold=at+x*(-.017f+i*.002f)+y*(.022f-s)+z*.030f;
                var mid=at+x*(.010f-.002f*i)+y*(.019f-s)+z*.036f;
                var end=at+x*(.023f-.003f*i)+y*(.004f-s)+z*.025f;
                Digit(start,fold,mid,end,.0094f-i*.0005f,(byte)(145-i*18));
            }
            var thumb=at+.026f*x-.023f*y;
            Digit(thumb,at+x*.034f-y*.008f+z*.009f,at+x*.034f+y*.014f+z*.007f,
                at+x*.025f+y*.04f+z*.008f,.0127f,103);
            mesh.SetVertices(points);mesh.SetNormals(normals);
            if(first){mesh.SetTriangles(faces,0);mesh.SetColors(colors);first=false;}
            mesh.RecalculateBounds();
        }
        public void Dispose(){StagePortrait.Free(mesh);StagePortrait.Free(leather);}
    }
}
