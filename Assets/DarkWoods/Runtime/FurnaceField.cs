using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods
{
    // The charge and the propagating front share the same centre and simulation clock.
    internal sealed class FurnaceField : MonoBehaviour
    {
        static readonly int State=Shader.PropertyToID("_Wave");
        Material material;
        Transform front,core;
        Light flash;
        readonly LineRenderer[] arcs=new LineRenderer[10];
        readonly Vector3[] points=new Vector3[13];

        internal static FurnaceField Create(Transform owner)
        {
            var root=new GameObject("巴贝奇 · 逻辑强力场");
            root.transform.SetParent(owner,false);
            var field=root.AddComponent<FurnaceField>();
            field.material=new Material(Resources.Load<Shader>("P15/LogicField"));
            field.flash=CombatVfx.Lamp(root.transform,Color.white,6f,0);
            field.front=field.Sphere("球形波面");
            field.core=field.Sphere("蓄能核心");
            for(int i=0;i<field.arcs.Length;i++)
            {
                var line=new GameObject("迸射电弧").AddComponent<LineRenderer>();
                line.transform.SetParent(root.transform,false);
                line.useWorldSpace=false;
                line.sharedMaterial=CombatVfx.Beam;
                line.shadowCastingMode=ShadowCastingMode.Off;
                line.receiveShadows=false;
                line.numCornerVertices=1;
                line.positionCount=field.points.Length;
                line.endWidth=.006f;
                field.arcs[i]=line;
            }
            return field;
        }

        Transform Sphere(string title)
        {
            var ball=GameObject.CreatePrimitive(PrimitiveType.Sphere);
            ball.name=title;
            ball.transform.SetParent(transform,false);
            var collider=ball.GetComponent<Collider>();
            collider.enabled=false;
            Destroy(collider);
            var renderer=ball.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            var block=new MaterialPropertyBlock();
            block.SetFloat("_Core",front ? 1f : 0f);
            renderer.SetPropertyBlock(block);
            return ball.transform;
        }

        internal void Begin(Vector3 point,Color tint,bool fromTop)
        {
            // 护盖前方的蓄能火花略向外移。炉顶蓄能和波面同心，电弧朝上。
            var rotation=fromTop ? Quaternion.Euler(-90,0,0) :
                Quaternion.LookRotation(Vector3.ProjectOnPlane(point-transform.parent.position,Vector3.up));
            transform.SetPositionAndRotation(point,rotation);
            core.localPosition=fromTop ? Vector3.zero : Vector3.forward*.82f;
            flash.transform.localPosition=core.localPosition;
            flash.color=tint;
            material.SetColor("_Tint",tint);
            var block=new MaterialPropertyBlock();
            var spark=tint.r>tint.b ? new Color(4f,1.9f,.33f) : new Color(.32f,2.2f,4f);
            block.SetColor("_Tint",spark);
            foreach(var line in arcs)line.SetPropertyBlock(block);
            gameObject.SetActive(true);
            Charge(0);
        }

        void Discharge(float reach,float time,float strength)
        {
            // A deterministic flicker keeps the VFX out of the attack sequence's random state.
            float tick=Mathf.Floor(time*36f);
            for(int i=0;i<arcs.Length;i++)
            {
                var line=arcs[i];
                line.enabled=strength>0;
                if(!line.enabled)continue;
                float seed=i*47.7f+tick;
                float a=i*2.4f+.2f*Mathf.Sin(seed);
                var dir=new Vector3(Mathf.Cos(a),Mathf.Sin(a),.35f+.45f*Mathf.Sin(i*7f)).normalized;
                var side=new Vector3(-dir.y,dir.x,0);
                float length=reach*(.8f+.2f*Mathf.Cos(seed));
                line.startWidth=strength*(.056f+.02f*Mathf.Sin(seed));
                for(int k=0;k<points.Length;k++)
                {
                    float t=k/(points.Length-1f);
                    float offset=.12f*Mathf.Sin(seed+2.37f*k*k)+.075f*Mathf.Sin(seed*5f+k*.53f);
                    points[k]=core.localPosition+(dir*t+side*(offset*Mathf.Sin(t*Mathf.PI)))*length;
                }
                line.SetPositions(points);
            }
        }

        internal void Charge(float progress)
        {
            float pulse=.5f+.5f*Mathf.Sin(progress*progress*45);
            core.localScale=Vector3.one*(.34f+.42f*progress+.1f*pulse);
            Discharge(.7f+progress,progress,.5f+.5f*pulse);
            front.localScale=Vector3.one*(1.05f+progress*1.55f+.16f*pulse);
            flash.intensity=2+7*progress+2*pulse;
            material.SetVector(State,new Vector4(progress,0,1,pulse));
        }

        internal void Expand(float radius,float range,bool cinematic=false)
        {
            float t=radius/range;
            core.localScale=Vector3.one*(.74f+.46f*Mathf.Exp(-8*t));
            Discharge(radius,1+2*t,1.4f*(1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(4,9,radius))));
            front.localScale=Vector3.one*(2*radius);
            flash.intensity=14f*Mathf.Exp(-5*t);
            material.SetVector(State,new Vector4(1+t,t,1-Mathf.SmoothStep(0,1,Mathf.InverseLerp(.78f,1,t)),cinematic?-1:0));
        }

        internal void Hide()=>gameObject.SetActive(false);
        void OnDestroy(){if(material)Destroy(material);}
    }
}
