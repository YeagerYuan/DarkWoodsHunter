using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    public partial class Hunter
    {
        internal bool ReflectingBeam;
        readonly Vector4[] impacts=new Vector4[3];
        int nextImpact;
        void GuardRipple(Vector3 incomingDirection)
        {
            var d=eye.transform.InverseTransformDirection(-incomingDirection.normalized);
            impacts[nextImpact]=new Vector4(d.x*1.3f,d.y*1.3f,Time.time,1);
            nextImpact=(nextImpact+1)%impacts.Length;
        }

        internal void GuardWaves(MaterialPropertyBlock props)
        {
            for(int i=0;i<impacts.Length;i++)
            {
                var v=impacts[i];
                v.z=Time.time-v.z;
                v.w*=1-Mathf.SmoothStep(0,1,v.z/1.1f);
                props.SetVector(i==0?"_PulseA":i==1?"_PulseB":"_PulseC",v);
            }
            props.SetFloat("_Reflect",ReflectingBeam && guard && slot==1 ? 1:0);
        }
    }

    internal sealed class WhaleBeam
    {
        readonly Material[] surfaces=new Material[7];
        readonly Transform shaft,returning,impact,muzzle,contact,footprint,spark;
        readonly Mesh pipe;
        readonly MeshRenderer incident,reflected;
        static readonly int Turn=Shader.PropertyToID("_Turn"),Span=Shader.PropertyToID("_Span"),
            Reflect=Shader.PropertyToID("_Return"),Fade=Shader.PropertyToID("_Fade"),
            Submerged=Shader.PropertyToID("_Submerged");
        readonly Light lamp;
        readonly LineRenderer[] discharge=new LineRenderer[8];
        readonly Vector3[] arcPoints=new Vector3[23];
        int dischargeFrame=-1;
        float dischargeRadius;
        public WhaleBeam(Transform parent)
        {
            var shader=Resources.Load<Shader>("P15/TidalFlux");
            pipe=Tube();
            Transform Part(int index,string title)
            {
                GameObject obj;
                if(index==0 || index==2)
                {
                    obj=new GameObject(title);
                    obj.AddComponent<MeshFilter>().sharedMesh=pipe;
                    obj.AddComponent<MeshRenderer>();
                }
                else
                {
                    obj=GameObject.CreatePrimitive(index==1?PrimitiveType.Quad:PrimitiveType.Sphere);
                    obj.name=title;
                    var collider=obj.GetComponent<Collider>();
                    collider.enabled=false;
                    Object.Destroy(collider);
                }
                obj.transform.SetParent(parent,false);
                var mesh=obj.GetComponent<MeshRenderer>();
                mesh.shadowCastingMode=ShadowCastingMode.Off;
                mesh.receiveShadows=false;
                surfaces[index]=new Material(shader);
                surfaces[index].SetFloat("_Kind",index);
                mesh.sharedMaterial=surfaces[index];
                obj.SetActive(false);
                return obj.transform;
            }
            shaft=Part(0,"入射 · 激流");
            footprint=Part(1,"激流 · 接触光斑");
            returning=Part(2,"反射 · 激流");
            impact=Part(3,"鲸盾 · 冲击扩散");
            muzzle=Part(4,"独眼 · 聚能");
            contact=Part(5,"盾面 · 汇流点");
            spark=Part(6,"激流 · 接触辉光");
            incident=shaft.GetComponent<MeshRenderer>();
            reflected=returning.GetComponent<MeshRenderer>();
            lamp=CombatVfx.Lamp(muzzle,Color.cyan,14,5);
            for(int i=0;i<discharge.Length;i++)
            {
                var arc=discharge[i]=Effects.Ring(impact,new Color(.28f,1.25f,2.2f),.055f);
                arc.name="放电枝";
                arc.loop=false;
                arc.positionCount=arcPoints.Length;
                arc.endColor=new Color(.03f,.24f,1,.05f);
                arc.widthCurve=AnimationCurve.Linear(0,1,1,.13f);
            }
        }

        // One open tube for both legs of the deck shot. Rings 1..9 share a quadratic
        // fillet. The vertex shader positions them from the two actual endpoints.
        static Mesh Tube()
        {
            const int sides=20,bends=8,rings=bends+3;
            var points=new Vector3[rings*sides];
            var indices=new int[(rings-1)*sides*6];
            int k=0;
            for(int j=0;j<rings;j++)
            {
                float u=j==0?-1:j==rings-1?2:(j-1)/(float)bends;
                for(int i=0;i<sides;i++)
                {
                    float a=i*Mathf.PI*2/sides;
                    int l=j*sides+i,r=j*sides+(i+1)%sides;
                    points[l]=new Vector3(Mathf.Cos(a),u,Mathf.Sin(a));
                    if(j==rings-1)continue;
                    indices[k++]=l;indices[k++]=l+sides;indices[k++]=r;
                    indices[k++]=r;indices[k++]=l+sides;indices[k++]=r+sides;
                }
            }
            var mesh=new Mesh{name="利维坦 · 连续光束",vertices=points,triangles=indices};
            mesh.UploadMeshData(true);
            return mesh;
        }

        static void RayTube(MeshRenderer renderer,Material mat,Vector3 from,Vector3 to,float radius,
            float fade,float reflection,Vector3 bend=default,float depth=0)
        {
            var axis=to-from;
            if(axis.sqrMagnitude<.0001f){renderer.gameObject.SetActive(false);return;}
            renderer.gameObject.SetActive(true);
            renderer.transform.SetPositionAndRotation(from,Quaternion.identity);
            // Keep culling anchored to the real path, not the unit parameter mesh.
            var bounds=new Bounds(Vector3.zero,Vector3.zero);
            bounds.Encapsulate(axis);
            bounds.Encapsulate(bend);
            bounds.Expand(radius*2);
            renderer.localBounds=bounds;
            float trim=Mathf.Min(radius*1.65f,.42f*Mathf.Min(bend.magnitude,(axis-bend).magnitude));
            mat.SetVector(Turn,new Vector4(bend.x,bend.y,bend.z,trim));
            mat.SetVector(Span,new Vector4(axis.x,axis.y,axis.z,radius));
            mat.SetFloat(Reflect,reflection);
            mat.SetFloat(Fade,fade);
            mat.SetFloat(Submerged,depth);
        }

        void SurfaceLight(Vector3 at,Vector3 normal,Vector3 direction,float size)
        {
            var along=Vector3.ProjectOnPlane(direction,normal);
            if(along.sqrMagnitude<.0001f)
                along=Vector3.Cross(normal,Mathf.Abs(normal.y)>.8f?Vector3.right:Vector3.up);
            float stretch=1+.8f*(1-Mathf.Abs(Vector3.Dot(direction,normal)));
            footprint.SetPositionAndRotation(at+normal*.018f,Quaternion.LookRotation(normal,along));
            footprint.localScale=new Vector3(size,size*stretch,1);
            spark.position=at+normal*(size*.024f);
            spark.localScale=Vector3.one*(size*(.7f+.044f*Mathf.Sin(Time.time*31)));
        }

        public void Show(Vector3 eye,Vector3 first,Vector3 end,bool reflect,bool hit,float radius,float width,Vector3 blockNormal=default)
        {
            bool deck=!reflect && (end-first).sqrMagnitude<.0001f;
            bool blocked=reflect && !hit && blockNormal.sqrMagnitude>.5f;
            contact.gameObject.SetActive(reflect);
            footprint.gameObject.SetActive(deck || blocked);
            spark.gameObject.SetActive(deck || blocked);
            float r=width*.62f;
            if(reflect)
            {
                contact.position=first;
                contact.localScale=Vector3.one*(.41f+.018f*Mathf.Sin(Time.time*42));
                RayTube(incident,surfaces[0],eye,first,r,.07f,1);
                float reflectedRadius=Mathf.Min(width*.47f,Vector3.Distance(first,end)*.22f);
                RayTube(reflected,surfaces[2],first,end,reflectedRadius,hit?.35f:blocked?.2f:3f,2);
                if(blocked)SurfaceLight(end,blockNormal,(end-first).normalized,Mathf.Min(1.5f,reflectedRadius*1.8f));
            }
            else
            {
                returning.gameObject.SetActive(false);
                if(deck)
                {
                    // Pass the far rim below the deck so depth clips it at the real
                    // oblique contact instead of exposing a floating cylinder cap.
                    var dir=(first-eye).normalized;
                    float depth=(r*.44f+.1f)/Mathf.Max(.22f,-dir.y);
                    RayTube(incident,surfaces[0],eye,first+dir*depth,r,r*.32f,0,depth:depth);
                    SurfaceLight(first,Vector3.up,dir,r*1.68f);
                }
                else RayTube(incident,surfaces[0],eye,end,r,r*1.38f,0,first-eye);
            }
            muzzle.gameObject.SetActive(true);
            muzzle.position=eye;
            muzzle.localScale=Vector3.one*width*(1.66f+.08f*Mathf.Sin(Time.time*31));
            lamp.intensity=8+Mathf.Sin(Time.time*37)*2;
            impact.gameObject.SetActive(hit);
            if(!hit)return;
            impact.SetPositionAndRotation(eye,Quaternion.LookRotation((end-eye).normalized));
            impact.localScale=Vector3.one*(radius*2.025f);
            // Surface discharges fan out from the hit normal; never alter the attack RNG.
            int frame=Mathf.FloorToInt(Time.time*18);
            if(frame==dischargeFrame && radius==dischargeRadius)return;
            dischargeFrame=frame;
            dischargeRadius=radius;
            for(int j=0;j<discharge.Length;j++)
            {
                var line=discharge[j];
                float noise=Mathf.PerlinNoise(frame*.42f,j*3.61f);
                line.enabled=noise>.26f;
                if(!line.enabled)continue;
                float angle=j*2.4f+frame*.085f;
                line.widthMultiplier=radius*.011f*noise;
                for(int i=0;i<arcPoints.Length;i++)
                {
                    float u=i/(arcPoints.Length-1f);
                    float a=angle+.86f*(Mathf.PerlinNoise(i*.43f,frame+3*j)-.5f);
                    float arc=.07f+u*(.48f+noise);
                    var dir=new Vector3(Mathf.Cos(a)*Mathf.Sin(arc),Mathf.Sin(a)*Mathf.Sin(arc),Mathf.Cos(arc));
                    arcPoints[i]=dir*(.504f+.027f*Mathf.Sin(i*2.7f+j+frame));
                }
                line.SetPositions(arcPoints);
            }
        }
        public void Hide()
        {
            shaft.gameObject.SetActive(false);
            footprint.gameObject.SetActive(false);
            spark.gameObject.SetActive(false);
            returning.gameObject.SetActive(false);
            impact.gameObject.SetActive(false);
            muzzle.gameObject.SetActive(false);
            contact.gameObject.SetActive(false);
        }
        public void Dispose()
        {
            if(pipe)Object.Destroy(pipe);
            foreach(var m in surfaces)if(m)Object.Destroy(m);
        }
    }
}
