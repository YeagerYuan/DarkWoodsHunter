using System.Linq;
using UnityEngine;

namespace DarkWoods
{
    public sealed partial class NyxFinale
    {
        Vector3 launch;
        Quaternion launchAngle;
        static readonly Vector3 Dock=new(0,2.254f,4.1f);
        static readonly Color Cyan=new(.30f,.79f,1f), Flame=new(1,.55f,.23f);
        MeshRenderer[][] relay;
        MaterialPropertyBlock signal;
        int charged=-1;
        Material shadow;
        MeshRenderer optics;
        int iris=-1;
        Color eyeBase,eyeLight;
        // Use the existing curved armour as a receiver. No extra collision or ground plane.
        void Landing(Vector3 center,float weight)
        {
            if(!shadow)
            {
                var plate=head.Find("Surface");
                if(!plate || !plate.TryGetComponent<MeshFilter>(out var shell))return;
                var receiver=new GameObject("Sonny · 接触阴影",typeof(MeshFilter),typeof(MeshRenderer));
                receiver.transform.SetParent(plate,false);
                receiver.GetComponent<MeshFilter>().sharedMesh=shell.sharedMesh;
                var target=receiver.GetComponent<MeshRenderer>();
                target.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                target.sharedMaterial=shadow=new Material(Resources.Load<Shader>("DarkWoodsVFX/SonnyContact"));
                optics=bird.GetComponentsInChildren<MeshRenderer>().FirstOrDefault(m=>m.name=="Head");
                if(optics)
                {
                    var materials=optics.sharedMaterials;
                    iris=System.Array.FindIndex(materials,m=>m && m.name=="Eye");
                    if(iris>=0)
                    {
                        eyeBase=materials[iris].GetColor("_BaseColor");
                        eyeLight=materials[iris].GetColor("_EmissionColor");
                    }
                }
            }
            shadow.SetVector("_Landing",new Vector4(center.x,center.y,center.z,weight));
        }

        void Shoot(Vector3 from,Vector3 at,float fov,float roll=0)
        {
            var axis=at-from;
            lens.transform.SetPositionAndRotation(head.TransformPoint(from),head.rotation*Quaternion.LookRotation(axis)*Quaternion.Euler(0,0,roll));
            lens.fieldOfView=fov;
            focus.focusDistance.Override(axis.magnitude);
        }
        void LightAt(Light lamp,Vector3 position,float intensity,Color tint,float range)
        {
            lamp.transform.position=head.TransformPoint(position);
            lamp.color=tint;lamp.intensity=intensity;lamp.range=range;
        }
        void Converse(float t,bool refusal)
        {
            float lean=Smooth(0,6,t);
            float yaw=Mathf.Sin(t*.34f);
            var point=new Vector3(2.68f+.12f*yaw,1.46f+.052f*Mathf.Sin(t*2.2f),7.88f+.08f*Mathf.Cos(t*.85f));
            float weight=refusal?Smooth(0,.67f,time):0;
            float dist=3.61f-lean*1.1f-weight*.82f;
            var eye=point+new Vector3(.48f+.16f*yaw,.21f+.12f*Mathf.Cos(t*.54f),1)*dist;
            float toSide=Smooth(0,1.3f,t-2)*.18f;
            var target=point+new Vector3(-.59f+toSide+.31f*weight,-.08f+.12f*weight,0);
            Shoot(eye,target,23f,Mathf.Cos(t*.27f)*1.1f);
            focus.focusDistance.Override((eye-point).magnitude);
            bird.SetPositionAndRotation(head.TransformPoint(point),head.rotation*Quaternion.LookRotation(eye-point)*Quaternion.Euler(0,9*yaw,4*Mathf.Sin(t*1.3f)));
            bird.localScale=Vector3.one*1.42f;
            LightAt(key,point+new Vector3(-.75f,1,.92f),3.8f,Color.Lerp(new(1,.83f,.59f),Flame,weight),5);
            LightAt(fill,point+new Vector3(.48f,.6f,-.82f),5.3f,Cyan,4.8f);
        }
        Vector3 Route(float u)
        {
            float v=1-u;
            return v*v*v*launch+3*u*v*v*new Vector3(4.12f,3.35f,7.34f)
                +3*u*u*v*new Vector3(.72f,4.71f,3.59f)+u*u*u*Dock;
        }
        void Possess(float t)
        {
            const float land=3.28f;
            float u=Smooth(.25f,land,t),v=Smooth(2.55f,land,t);
            var p=Route(u);
            var tangent=(Route(u+.003f)-Route(u)).normalized;
            var bank=Quaternion.LookRotation(tangent)*Quaternion.Euler(0,0,31*Mathf.Sin(6.28f*u));
            Quaternion orientation=Quaternion.Slerp(Quaternion.Slerp(launchAngle,bank,Smooth(0,.73f,t)),Quaternion.identity,Smooth(2.02f,land,t));
            bird.SetPositionAndRotation(head.TransformPoint(p),head.rotation*orientation);
            if(servo){servo.Tuck(v);servo.Perch=v;}
            if(v>0)Landing(p,v);
            float flare=Mathf.Exp(-Mathf.Abs(t-land-.08f)*6);
            if(t<2.65f)
            {
                Vector3 from=Vector3.Lerp(new(6.57f,1.52f,11.72f),new(5.7f,4.2f,8.6f),t/2.65f);
                Shoot(from,Vector3.Lerp(p,new(0,1.68f,4.4f),.27f),34,-4*Mathf.Sin(t));
                focus.focusDistance.Override((from-p).magnitude);
            }
            else if(t<4.13f)
            {
                var from=Dock+new Vector3(-1.36f+.28f*(t-2.65f),.48f,1.51f);
                Shoot(from,p+Vector3.up*.04f,24+4*flare);
            }
            else
            {
                float dolly=Smooth(4.13f,5.8f,t);
                Shoot(new(5.7f+3*dolly,2.45f+dolly,8.12f+2*dolly),new(.56f,1.57f,4.02f),34+dolly*6);
            }
            LightAt(key,p+new Vector3(.42f,.93f,.86f),4+25*flare,Flame,5);
            LightAt(fill,p+new Vector3(-.26f,.2f,-.94f),6+31*flare,Cyan,5);
            if(t>=land)
            {
                if(relay==null)
                {
                    hero.Sound("S_ShieldResonance",.74f);
                    signal=new MaterialPropertyBlock();
                    relay=new[]{head}.Concat(nyx.脊节).Select(g=>g.GetComponentsInChildren<MeshRenderer>()
                        .Where(m=>m.sharedMaterial && (m.sharedMaterial.name=="Eye"||m.sharedMaterial.name=="Glow")).ToArray()).ToArray();
                    bird.SetParent(head,true);
                }
                int limit=Mathf.Min(relay.Length-1,(int)((t-land)*14));
                while(charged<limit)
                {
                    foreach(var m in relay[++charged])
                    {
                        signal.SetColor("_BaseColor",Flame);
                        signal.SetColor("_EmissionColor",Flame*2.8f);
                        m.SetPropertyBlock(signal);
                    }
                }
            }
            Fade(Smooth(5.42f,5.87f,t));
            if(t<5.9f)return;
            hero.FurnaceView(false);
            Hud(true);hero.Lock(true);
            matte.enabled=grade.enabled=key.enabled=fill.enabled=false;
            Set(Beat.Battle);
            nyx.TakeOver();
            enabled=false;
        }
        void Farewell(float t)
        {
            const float cut=4.86f;
            if(t<cut)
            {
                float slump=Smooth(.34f,1.94f,t);
                var p=Dock+new Vector3(.075f,-.016f,-.03f)*slump;
                bird.SetLocalPositionAndRotation(p,Quaternion.Euler(26*slump,12*slump,64*slump));
                var from=p+new Vector3(1.47f-.24f*t,.62f+.12f*t,1.38f-.028f*t);
                Shoot(from,p+new Vector3(.12f,.048f,.082f),29f-1.12f*t,3.5f-t);
                float life=(1-Smooth(1,3,t))*(1+.21f*Mathf.Sin(t*14));
                Landing(p,1);
                if(optics && iris>=0)
                {
                    signal.Clear();
                    signal.SetColor("_BaseColor",Color.Lerp(new Color(.018f,.025f,.03f),eyeBase,life));
                    signal.SetColor("_EmissionColor",eyeLight*life);
                    optics.SetPropertyBlock(signal,iris);
                }
                LightAt(key,p+new Vector3(.64f,.43f,.3f),.19f+2.6f*life,Flame,2.2f);
                LightAt(fill,p+new Vector3(-.58f,.76f,-.22f),1.4f,Cyan,3.4f);
                Fade(1-Smooth(0,.55f,t));
                return;
            }
            vault??=new FinaleVault(gameObject.scene,false);
            vault.Sample(t-cut,lens,key,fill,focus);
            Fade(Smooth(cut+FinaleVault.Duration-.7f,cut+FinaleVault.Duration,t));
            if(t>=cut+FinaleVault.Duration)End(false);
        }
    }
}
