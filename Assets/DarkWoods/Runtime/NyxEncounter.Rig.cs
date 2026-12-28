using UnityEngine;
using System.Collections.Generic;

namespace DarkWoods
{
    public sealed partial class NyxEncounter
    {
        public const int RedLink=5, BlueLink=14;
        static readonly Color Gold=new(1,.59f,.16f);
        static readonly Color Idle=new(.25f,.75f,.83f);
        static readonly Color Dark=new(.025f,.045f,.055f);
        static readonly Vector3 Mouth=new(0,-.38f,4.4f);
        static readonly Vector3 DormantHead=new(0,1.8f,7);
        public Vector3 Throat=>头.TransformPoint(Mouth);
        readonly Transform[] zones=new Transform[5];
        readonly LineRenderer[] icons=new LineRenderer[2];
        readonly List<(Renderer r,string name,int id)> lamps=new();
        MaterialPropertyBlock paint;
        readonly Vector3[] path=new Vector3[130];
        readonly Vector3[] joints=new Vector3[25];
        Quaternion frame;
        Vector3 pivot,heading;
        float gape;
        void BuildRig()
        {
            paint=new MaterialPropertyBlock();
            void Zone(Transform root,int id,Vector3 position,float radius)
            {
                var part=new GameObject("命中区 "+id);
                part.transform.SetParent(root,false);part.transform.localPosition=position;
                var hit=part.AddComponent<SphereCollider>();hit.isTrigger=true;hit.radius=radius;
                var target=part.AddComponent<NyxTarget>();target.owner=this;target.id=id;
                zones[id]=part.transform;
            }
            void Lights(Transform t,int id)
            {
                foreach(var r in t.GetComponentsInChildren<MeshRenderer>())
                {
                    string name=r.sharedMaterial.name;
                    if(name=="Eye" || name=="Core" || name=="Glow") lamps.Add((r,name,id));
                }
            }
            Lights(头,2);
            for(int i=0;i<脊节.Length;i++)
            {
                Lights(脊节[i],i==RedLink?0:i==BlueLink?1:-1);
                var surface=脊节[i].Find("Surface");
                if(i==23 || !surface)continue;
                if(surface.TryGetComponent<Renderer>(out var renderer))
                {
                    paint.Clear();
                    if(i==RedLink || i==BlueLink)
                        paint.SetColor("_BaseColor",i==BlueLink?new Color(.15f,.82f,1):new Color(1,.55f,.45f));
                    else
                        paint.SetVector("_BaseMap_ST",new Vector4(1,1,.012f*Mathf.Sin(i*2.4f),.012f*Mathf.Cos(i*2.4f)));
                    renderer.SetPropertyBlock(paint);
                }
            }
            paint.Clear();
            Zone(脊节[RedLink],0,Vector3.zero,1.95f);
            Zone(脊节[BlueLink],1,Vector3.zero,1.95f);
            Zone(头,2,Mouth,1.2f);
            for(int i=0;i<2;i++)
            {
                Zone(头,3+i,new Vector3((i==0?-1:1)*1.88f,.81f,4.16f),.81f);
                icons[i]=Stroke("锁环指示",Effects.Polar(i),.085f,true);
            }
            BuildMarks();
        }
        void Paint()
        {
            bool off=Action==Move.沉眠;
            bool reveal=Action==Move.露核;
            bool charging=Action==Move.回声 && echo;
            foreach(var light in lamps)
            {
                bool node=light.id==0 || light.id==1;
                Color color=Idle;
                float intensity=.55f;
                if(node)
                {
                    color=locks[light.id]>0 ? Effects.Polar(light.id) : Dark;
                    intensity=locks[light.id]>0?3.5f:.15f;
                }
                else if(light.name=="Eye"){color=charging?Effects.Polar(signal):Gold;intensity=charging?4:1.8f;}
                else if(light.name=="Core"){color=reveal?Effects.Polar(signal):Dark;intensity=reveal?5:.3f;}
                else if(Action==Move.蜕甲 || Action==Move.扑咬 || Action==Move.抽尾){color=Gold;intensity=1.2f;}
                if(off){color=Dark;intensity=0;}
                paint.SetColor("_BaseColor",color);
                paint.SetColor("_EmissionColor",color*intensity);
                light.r.SetPropertyBlock(paint);
            }
            for(int i=0;i<2;i++)icons[i].enabled=locks[i]>0 && !off && Action!=Move.蜕甲;
            zones[2].gameObject.SetActive(reveal);
            zones[3].gameObject.SetActive(charging && signal==0);
            zones[4].gameObject.SetActive(charging && signal==1);
            for(int i=0;i<2;i++)zones[i].gameObject.SetActive(icons[i].enabled);
        }
        void ResetPose()
        {
            frame=Quaternion.identity;
            pivot=Phase==4 ? DormantHead : new Vector3(-2,4,8);
            heading=Vector3.back;gape=Phase==4 ? 4 : 0;
        }
        float BiteReach=>Mathf.Max(5.5f,Vector3.Distance(laneOrigin,aim)+1.35f);
        float DriveAt(float at)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(impact,impact+.55f,at));
        float BiteDrive=>DriveAt(elapsed);
#if UNITY_EDITOR
        public void Preview()
        {
            if(Application.isPlaying)return;
            ResetPose();
            PoseRig(.01f);
        }
#endif
        void PoseRig(float dt)
        {
            var player=hero ? hero.transform.position : new Vector3(0,0,-18);
            Vector3 facing=new Vector3(-player.x,0,-player.z);
            if(facing.sqrMagnitude>9 && (Action==Move.巡游 || Action==Move.霰射 || Action==Move.蜕甲))
                frame=Quaternion.RotateTowards(frame,Quaternion.LookRotation(facing),dt*28);
            float w=clock*(.63f+.07f*CombatPhase);
            float slump=Action==Move.沉眠 ? Mathf.SmoothStep(0,1,Progress) :
                Phase==4 && Action==Move.苏醒 ? 1-Mathf.SmoothStep(0,1,Progress*1.25f) : 0;
            var target=frame*new Vector3(3.5f*Mathf.Sin(w),5.8f+1.2f*Mathf.Sin(w*1.52f),8+1.3f*Mathf.Cos(w));
            float jaw=5+3*Mathf.Cos(w*3);
            if(Action==Move.露核){target=frame*new Vector3(2*Mathf.Sin(w*.6f),4.3f,4.8f);jaw=32;}
            if(Action==Move.回声){target=frame*new Vector3(0,5.7f,8);jaw=23;}
            if(Action==Move.霰射)jaw=21+6*Mathf.Sin(elapsed*16);
            if(Action==Move.蜕甲){target.y+=5*Mathf.Sin(Progress*Mathf.PI);jaw=30;}
            if(Action==Move.沉眠 || slump>0)
            {
                float rest=Action==Move.沉眠 ? 1 : slump;
                target=Vector3.Lerp(target,frame*DormantHead,rest);
                jaw=Mathf.Lerp(jaw,4,rest);
            }
            float blend=1-Mathf.Exp(-dt*4);
            Vector3 look=player+Vector3.up*1.4f;
            if(Action==Move.扑咬)
            {
                float drive=BiteDrive;
                var lunge=laneOrigin+laneDirection*((BiteReach-5)*drive);
                lunge.y=Mathf.Lerp(6.4f,2.65f,drive);
                target=Vector3.Lerp(lunge,target,Mathf.InverseLerp(impact+.67f,impact+1.5f,elapsed));
                look=lunge+laneDirection*10+Vector3.down*Mathf.Lerp(3,.3f,drive);
                jaw=elapsed<impact+.45f?29:3;
                if(elapsed>=impact && elapsed<impact+.74f)blend=1;
            }
            if(slump>=1)blend=1;
            pivot=Vector3.Lerp(pivot,target,blend);
            var dir=(look-pivot).normalized;
            if(Action==Move.沉眠 || Action==Move.蜕甲)dir=frame*Vector3.back;
            else if(slump>0)dir=Vector3.Slerp(dir,frame*Vector3.back,slump);
            dir.y=Mathf.Clamp(dir.y,-.44f,.2f);
            heading=slump>=1 ? frame*Vector3.back : Vector3.RotateTowards(heading,dir.normalized,dt*3,1);
            头.SetPositionAndRotation(pivot,Quaternion.LookRotation(heading)*Quaternion.Euler(0,0,5*Mathf.Sin(w)*(1-slump)));
            gape=slump>=1 ? jaw : Mathf.Lerp(gape,jaw,1-Mathf.Exp(-dt*9));
            下颚.localRotation=Quaternion.Euler(gape,0,0);
            // Follow a moving cubic spine by arc length, keeping the vertebral pitch constant.
            var start=Quaternion.Inverse(frame)*pivot;
            float lift=Mathf.Sin(w*1.3f)*(1-slump);
            float tail=Action==Move.抽尾 ? Mathf.Sin(Mathf.PI*Mathf.Clamp01(elapsed/impact)):0;
            var right=new Vector3(9+1.4f*lift,8+lift,8);
            var crown=new Vector3(0,11+lift,12);
            var left=new Vector3(-10.4f+lift,3.4f+tail*3,7);
            int count=0;
            void Curve(Vector3 a,Vector3 b,Vector3 c,Vector3 d)
            {
                for(int i=count==0?0:1;i<=32;i++)
                {
                    float t=i/32f,u=1-t;
                    var v=a*(u*u*u)+b*(3*t*u*u)+c*(3*t*t*u)+d*(t*t*t);
                    v.y=Mathf.Lerp(v.y,1.48f,slump);
                    path[count++]=frame*v;
                }
            }
            Curve(start,start-Quaternion.Inverse(frame)*heading*4,right+new Vector3(-1,-3,-5),right);
            Curve(right,right+new Vector3(1,3,5),crown+new Vector3(5,1,1),crown);
            Curve(crown,crown+new Vector3(-5,-1,-1),left+new Vector3(3,2.3f,5),left);
            Curve(left,left+new Vector3(-3,-2.3f,-5),new Vector3(-16,1.1f+tail*11,-13),new Vector3(10,1.2f+tail*6,-13+3*lift));
            var last=pivot;int index=1;
            for(int i=0;i<joints.Length;i++)
            {
                float pitch=i==0?1.05f:2.25f;
                while(index<count-1 && (path[index]-last).sqrMagnitude<pitch*pitch)index++;
                var v=path[index]-path[index-1];
                var rel=last-path[index-1];
                float m=Mathf.Max(.00001f,v.sqrMagnitude),d=Vector3.Dot(rel,v);
                float f=(d+Mathf.Sqrt(Mathf.Max(0,d*d-m*(rel.sqrMagnitude-pitch*pitch))))/m;
                last=joints[i]=path[index-1]+v*f;
            }
            for(int i=0;i<脊节.Length;i++)
            {
                var forward=(i==0?pivot:joints[i-1])-joints[i+1];
                var rotation=Quaternion.LookRotation(forward)*Quaternion.Euler(0,0,7*Mathf.Sin(w-i*.35f)*(1-slump));
                脊节[i].SetPositionAndRotation(joints[i],rotation);
            }
            for(int i=0;i<2;i++)
            {
                if(!icons[i] || !icons[i].enabled)continue;
                Symbol(icons[i],zones[i].position+Vector3.up*2.65f,i,locks[i]/单环耐久);
            }
        }
    }
}
