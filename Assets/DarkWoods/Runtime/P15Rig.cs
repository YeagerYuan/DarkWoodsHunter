using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    [DisallowMultipleComponent]
    public sealed class P15Rig : MonoBehaviour
    {
        public Transform rotor {get; private set;}
        public Transform lava {get; private set;}
        public readonly GameObject[] eyes=new GameObject[4];
        readonly Transform[,] leaves=new Transform[4,2];
        readonly SphereCollider[] hit=new SphereCollider[4];
        readonly float[] aperture=new float[4];
        readonly bool[] opening=new bool[4];
        readonly Light[] lamps=new Light[4];
        readonly float[] eyePower=new float[4];
        readonly MeshRenderer[] glass=new MeshRenderer[4];
        readonly Renderer[] mouths=new Renderer[12];
        readonly float[] litUntil=new float[12];
        MaterialPropertyBlock block;
        static readonly int Glow=Shader.PropertyToID("_Glow"),Tint=Shader.PropertyToID("_BaseColor");
        MeshRenderer warning;
        Light fire;
        Material soot;
        public Material vaporCore {get; private set;}
        Monster monster;
        static Vector3 Dir(int index,float angle=90)=>Quaternion.Euler(0,index*angle,0)*Vector3.forward;

        public static P15Rig Attach(Monster boss)
        {
            var prefab=Resources.Load<GameObject>("P15/Furnace");
            if(!prefab || !prefab.transform.Find("Lens0") || !prefab.transform.Find("Crucible"))return null;
            foreach(var mesh in boss.GetComponentsInChildren<Renderer>(true))mesh.enabled=false;
            foreach(var collider in boss.GetComponentsInChildren<Collider>(true))collider.enabled=false;
            // Keep the position and facing of the authored boss. The replacement mesh is in metres.
            boss.transform.localScale=Vector3.one;
            var assembly=Instantiate(prefab,boss.transform,false);
            var rig=assembly.AddComponent<P15Rig>();
            rig.monster=boss;
            rig.Bind();
            P15Foundry.Dress(boss);
            return rig;
        }
        static Light Bulb(Transform holder,Vector3 p,Color color,float range,float value)
        {
            var bulb=new GameObject("热辐射").AddComponent<Light>();
            bulb.transform.SetParent(holder,false);
            bulb.transform.localPosition=p;
            bulb.type=LightType.Point;bulb.range=range;bulb.color=color;bulb.intensity=value;
            bulb.shadows=LightShadows.None;
            return bulb;
        }
        void Bind()
        {
            block=new MaterialPropertyBlock();
            rotor=new GameObject("内筒").transform;rotor.SetParent(transform,false);
            foreach(var mf in GetComponentsInChildren<MeshFilter>())
            {
                var t=mf.transform;var key=t.name;
                if(key!="Foundation" && key!="ArchTrusses" && key!="Bearing")t.SetParent(rotor,false);
                if(key=="Crucible")lava=t;
                if(key=="Warning"){warning=t.GetComponent<MeshRenderer>();warning.enabled=false;continue;}
                if(key.StartsWith("Lens",StringComparison.Ordinal))continue;
                if(key.StartsWith("Gate",StringComparison.Ordinal))
                {
                    // A stepped overlap behind the mating edges seals the centre seam.
                    var bounds=mf.sharedMesh.bounds;
                    var lip=t.gameObject.AddComponent<BoxCollider>();
                    lip.center=bounds.center;
                    lip.size=bounds.size+(bounds.size.x>bounds.size.z?Vector3.right:Vector3.forward)*.035f;
                    continue;
                }
                // Mesh contours keep the chimney and all four apertures truly open.
                var c=t.gameObject.AddComponent<MeshCollider>();
                c.sharedMesh=mf.sharedMesh;
            }
            for(int i=0;i<4;i++)
            {
                // FBX import reflects the authored X axis.
                int j=(4-i)%4;
                var eye=eyes[i]=new GameObject("深眼窝 "+i);
                eye.transform.SetParent(rotor,false);
                eye.transform.localPosition=Vector3.up*7.45f+Dir(i)*2.66f;
                var lens=rotor.Find("Lens"+j);
                glass[i]=lens.GetComponent<MeshRenderer>();
                lens.SetParent(eye.transform,true);
                hit[i]=eye.AddComponent<SphereCollider>();hit[i].radius=.323f;hit[i].enabled=false;
                for(int k=0;k<2;k++)leaves[i,k]=rotor.Find("Gate"+j+(k==0?"A":"B"));
                lamps[i]=Bulb(eye.transform,Dir(i)*.59f,Color.red,1.48f,0);
                Position(i,0);
                SetEye(i,false,Color.black);
            }
            var beacon=Resources.Load<Material>("P15/Beacon");
            for(int k=0;k<12;k++)
            {
                var o=GameObject.CreatePrimitive(PrimitiveType.Cube);
                o.name="出舱指示 "+(k+1);o.transform.SetParent(transform,false);
                o.GetComponent<Collider>().enabled=false;Destroy(o.GetComponent<Collider>());
                o.transform.localPosition=Dir(k,30)*6.005f+Vector3.up*.653f;
                o.transform.localRotation=Quaternion.Euler(0,k*30,0);
                o.transform.localScale=new Vector3(.92f,.044f,.027f);
                var r=mouths[k]=o.GetComponent<Renderer>();r.sharedMaterial=beacon;r.shadowCastingMode=ShadowCastingMode.Off;r.enabled=false;
            }
            fire=Bulb(rotor,Vector3.up*11.93f,new Color(1,.21f,.036f),2.6f,3);
            Chimney();
        }
        void Chimney()
        {
            var shader=Resources.Load<Shader>("P15/P15Vapor");
            if(!shader)return;
            soot=new Material(shader);
            vaporCore=new Material(shader);vaporCore.SetFloat("_Core",1);
            var o=new GameObject("炉口烟羽");o.transform.SetParent(rotor,false);
            o.transform.localPosition=Vector3.up*12.3f;
            var smoke=o.AddComponent<ParticleSystem>();smoke.Stop();
            var main=smoke.main;main.startSpeed=0;main.startLifetime=4;main.startSize=new ParticleSystem.MinMaxCurve(1.5f,2.45f);
            main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);main.maxParticles=55;main.simulationSpace=ParticleSystemSimulationSpace.World;
            var shape=smoke.shape;shape.shapeType=ParticleSystemShapeType.Sphere;shape.radius=.61f;
            var emission=smoke.emission;emission.rateOverTime=11;
            var drift=smoke.velocityOverLifetime;drift.enabled=true;drift.space=ParticleSystemSimulationSpace.World;
            drift.x=.54f;drift.y=1.64f;drift.z=-.12f;
            var size=smoke.sizeOverLifetime;size.enabled=true;size.size=new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,.49f,1,2.45f));
            var grad=new Gradient();
            grad.SetKeys(new[]{new GradientColorKey(new Color(.35f,.31f,.28f),0),new GradientColorKey(new Color(.67f,.68f,.67f),1)},new[]{new GradientAlphaKey(0,0),new GradientAlphaKey(.38f,.17f),new GradientAlphaKey(0,1)});
            var fade=smoke.colorOverLifetime;fade.enabled=true;fade.color=grad;
            var rend=o.GetComponent<ParticleSystemRenderer>();rend.sharedMaterial=soot;rend.shadowCastingMode=ShadowCastingMode.Off;
            smoke.Play();smoke.Simulate(3,true,false);smoke.Play();
        }
        void OnDestroy(){if(soot)Destroy(soot);if(vaporCore)Destroy(vaporCore);}
        void Position(int i,float u)
        {
            var offset=Vector3.Cross(Vector3.up,Dir(i))*(.774f*(1-Mathf.SmoothStep(0,1,u)));
            Vector3 anchor=Vector3.up*7.45f;
            leaves[i,0].localPosition=anchor-offset;leaves[i,1].localPosition=anchor+offset;
        }
        public void SetEye(int i,bool open,Color c)
        {
            opening[i]=open;if(!open)hit[i].enabled=false;
            bool bright=open && c.maxColorComponent>.15f;
            float power=eyePower[i]=monster.data.阶段.Length>monster.PhaseIndex
                ? Mathf.Max(.1f,monster.data.阶段[monster.PhaseIndex].亮眼强度) : 3f;
            lamps[i].color=c;lamps[i].enabled=bright;
            for(int k=0;k<5;k++)
            {
                if(k==1 || k==2)continue;
                block.Clear();
                block.SetFloat("_Optic",1);
                block.SetColor(Tint,k==0?c.linear*.28f:c.linear);
                block.SetColor(Glow,bright?power*(k==4?Color.white*.65f+c.linear*3.3f:c.linear*(k==3?1.75f:.145f)):Color.black);
                glass[i].SetPropertyBlock(block,k);
            }
        }
        public void Warn(Color color,bool on)
        {
            warning.enabled=on;
            if(!on)return;
            block.Clear();block.SetColor(Glow,color.linear*5);block.SetColor(Tint,color);warning.SetPropertyBlock(block);
        }
        public Vector3 Port(Vector3 target)
        {
            Vector3 local=transform.InverseTransformPoint(target);
            int k=(Mathf.RoundToInt(Mathf.Atan2(local.x,local.z)*Mathf.Rad2Deg/30)+12)%12;
            litUntil[k]=Time.time+.34f;
            return transform.TransformPoint(Dir(k,30)*6.04f+Vector3.up*.32f);
        }
        public static void Sweeper(Transform parent,int color)
        {
            var model=Instantiate(Resources.Load<GameObject>("P15/Sweeper"),parent,false);
            var rend=model.GetComponent<MeshRenderer>();
            var mpb=new MaterialPropertyBlock();mpb.SetColor(Tint,Effects.Polar(color));
            var mats=rend.sharedMaterials;
            for(int i=0;i<mats.Length;i++)if(mats[i].name=="Paint")rend.SetPropertyBlock(mpb,i);
        }
        void Update()
        {
            float now=Time.time;
            for(int i=0;i<4;i++)
            {
                float goal=opening[i]?1:0;
                if(aperture[i]!=goal)
                {
                    aperture[i]=Mathf.MoveTowards(aperture[i],goal,Time.deltaTime/.31f);
                    Position(i,aperture[i]);
                    hit[i].enabled=opening[i] && aperture[i]>.93f && monster.health>0 && !monster.FurnacePlaying;
                }
                if(lamps[i].enabled)lamps[i].intensity=eyePower[i]*aperture[i]*(1.03f+.16f*Mathf.Sin(now*9));
            }
            for(int i=0;i<12;i++)mouths[i].enabled=litUntil[i]>now;
            fire.intensity=(monster.P15Final?8.2f:3.4f)+Mathf.Sin(now*14)*.47f;
        }
    }
}
