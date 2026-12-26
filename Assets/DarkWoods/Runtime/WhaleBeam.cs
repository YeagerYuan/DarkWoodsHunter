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

    // Cylindrical ribbons have real depth from every viewing angle. Only the ray test can light the impact.
    internal sealed class WhaleBeam
    {
        readonly Material[] surfaces=new Material[6];
        readonly Transform shaft,tail,returning,impact,muzzle,contact;
        readonly Light lamp;
        readonly LineRenderer[] discharge=new LineRenderer[8];
        public WhaleBeam(Transform parent)
        {
            var shader=Resources.Load<Shader>("P15/TidalFlux");
            Transform Part(int index,string title,bool ball=false)
            {
                var obj=GameObject.CreatePrimitive(ball?PrimitiveType.Sphere:PrimitiveType.Cylinder);
                obj.name=title;
                obj.transform.SetParent(parent,false);
                var collider=obj.GetComponent<Collider>();
                collider.enabled=false;
                Object.Destroy(collider);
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
            tail=Part(1,"横扫 · 激流");
            returning=Part(2,"反射 · 激流");
            impact=Part(3,"鲸盾 · 冲击扩散",true);
            muzzle=Part(4,"独眼 · 聚能",true);
            contact=Part(5,"盾面 · 汇流点",true);
            lamp=CombatVfx.Lamp(muzzle,Color.cyan,14,5);
            for(int i=0;i<discharge.Length;i++)
            {
                var arc=discharge[i]=Effects.Ring(impact,new Color(.28f,1.25f,2.2f),.055f);
                arc.name="放电枝";
                arc.loop=false;
                arc.positionCount=23;
                arc.endColor=new Color(.03f,.24f,1,.05f);
                arc.widthCurve=AnimationCurve.Linear(0,1,1,.13f);
            }
        }

        static void Segment(Transform t,Vector3 a,Vector3 b,float r)
        {
            var delta=b-a;
            if(delta.sqrMagnitude<.0001f){t.gameObject.SetActive(false);return;}
            t.gameObject.SetActive(true);
            t.SetPositionAndRotation((a+b)*.5f,Quaternion.FromToRotation(Vector3.up,delta));
            t.localScale=new Vector3(2*r,delta.magnitude*.5f,2*r);
        }

        public void Show(Vector3 eye,Vector3 first,Vector3 end,bool reflect,bool hit,float radius,float width)
        {
            Segment(shaft,eye,first,width*.62f);
            surfaces[0].SetFloat("_Return",reflect?1:0);
            tail.gameObject.SetActive(!reflect);
            returning.gameObject.SetActive(reflect);
            contact.gameObject.SetActive(reflect);
            if(reflect)
            {
                contact.position=first;
                contact.localScale=Vector3.one*(.41f+.018f*Mathf.Sin(Time.time*42));
            }
            if(reflect)Segment(returning,first,end,width*.47f);
            else Segment(tail,first,end,width*.62f);
            muzzle.gameObject.SetActive(true);
            muzzle.position=eye;
            muzzle.localScale=Vector3.one*width*(1.66f+.08f*Mathf.Sin(Time.time*31));
            lamp.intensity=8+Mathf.Sin(Time.time*37)*2;
            impact.gameObject.SetActive(hit);
            if(!hit)return;
            impact.SetPositionAndRotation(eye,Quaternion.LookRotation((end-eye).normalized));
            impact.localScale=Vector3.one*(radius*2.025f);
            // Surface discharges fan out from the hit normal; never alter the attack RNG.
            float frame=Mathf.Floor(Time.time*18);
            for(int j=0;j<discharge.Length;j++)
            {
                var line=discharge[j];
                float noise=Mathf.PerlinNoise(frame*.42f,j*3.61f);
                line.enabled=noise>.26f;
                if(!line.enabled)continue;
                float angle=j*2.4f+frame*.085f;
                line.widthMultiplier=radius*.011f*noise;
                for(int i=0;i<line.positionCount;i++)
                {
                    float u=i/(line.positionCount-1f);
                    float a=angle+.86f*(Mathf.PerlinNoise(i*.43f,frame+3*j)-.5f);
                    float r=.07f+u*(.48f+noise);
                    var dir=new Vector3(Mathf.Cos(a)*Mathf.Sin(r),Mathf.Sin(a)*Mathf.Sin(r),Mathf.Cos(r));
                    line.SetPosition(i,dir*(.504f+.027f*Mathf.Sin(i*2.7f+j+frame)));
                }
            }
        }
        public void Hide()
        {
            shaft.gameObject.SetActive(false);
            tail.gameObject.SetActive(false);
            returning.gameObject.SetActive(false);
            impact.gameObject.SetActive(false);
            muzzle.gameObject.SetActive(false);
            contact.gameObject.SetActive(false);
        }
        public void Dispose(){foreach(var m in surfaces)if(m)Object.Destroy(m);}
    }
}
