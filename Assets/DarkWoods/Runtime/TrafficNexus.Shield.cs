using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public sealed partial class TrafficNexus
    {
        public int Reflected { get; private set; }
        public int Required => Mathf.Max(1,配置.击破所需车辆);
        public bool Disabled => Active && recoveryZone>=0;
        public bool Shielded => Active && PhaseIndex>0 && !Disabled;
        int recoveryZone=-1;
        float lift, impactAt=-99;
        Transform shell;
        Material fieldMaterial;
        void OnDestroy()
        {
            if(fieldMaterial)Destroy(fieldMaterial);
            if(signalGlass)Destroy(signalGlass);
        }
        readonly List<Transform> covers=new();
        readonly List<Hazard> flying=new();
        readonly List<Approach> arrivals=new();
        struct Approach
        {
            public float release;
            public int lane,sign;
        }

        // Use the plan view. The launcher elevation must never invalidate the horizontal return.
        public bool ReturnsToShell(Vector3 point,Vector3 heading)
        {
            var back=机体.position-point;
            heading.y=back.y=0;
            return Shielded && Vector3.Dot(back.normalized,-heading.normalized)>=Mathf.Cos(配置.反弹容许夹角*Mathf.Deg2Rad);
        }

        void Bounce(int index,Hunter h)
        {
            var a=moving[index];
            moving.RemoveAt(index);
            a.box.enabled=false;
            a.takeoff=a.root.transform.position;
            a.rotation=a.root.transform.rotation;
            // Project the shield contact onto the lane. A future interception marker is never proof of a valid return.
            Vector3 contact=a.takeoff+Vector3.Project(h.transform.position-a.takeoff,a.direction);
            a.locked=ReturnsToShell(contact,a.direction);
            a.began=Time.time;
            a.duration=Mathf.Clamp(配置.弹飞时间,.18f,2);
            a.destination=a.takeoff-a.direction*13;
            if(a.mark)a.mark.SetActive(false);
            flying.Add(a);
            if(Shielded && !a.locked)h.Notice("已弹开　拦截从中枢驶出的标记车才能破盾");
        }
        void PoolFlight(int i)
        {
            var a=flying[i];flying.RemoveAt(i);
            a.root.SetActive(false);
            a.box.enabled=true;
            free[a.key].Push(a);
        }
        void FlightTick(Hunter h)
        {
            for(int i=flying.Count-1;i>=0;i--)
            {
                var a=flying[i];
                var u=Mathf.Clamp01((Time.time-a.began)/a.duration);
                var normal=Vector3.Cross(Vector3.up,a.direction);
                Vector3 dest=a.destination;
                if(a.locked)dest=机体.position+(a.takeoff-机体.position).normalized*5.4f;
                var pos=Vector3.Lerp(a.takeoff,dest,u)+Vector3.up*(4*u*(1-u)*(a.locked?3:4.3f));
                a.root.transform.SetPositionAndRotation(pos,Quaternion.AngleAxis(360*u,normal)*a.rotation);
                if(u<1)continue;
                PoolFlight(i);
                if(!a.locked||!Shielded)continue;
                Reflected++;
                impactAt=Time.time;
                h.FieldSound("Impact",1,.63f);
                if(Reflected>=Required){Overload(h);return;}
                h.Notice($"车辆撞击护罩　{Reflected} / {Required}");
            }
        }
        void Overload(Hunter h)
        {
            int near=0;
            for(int i=1;i<4;i++)
                if((h.transform.position-Corner(i)).sqrMagnitude<(h.transform.position-Corner(near)).sqrMagnitude)near=i;
            recoveryZone=(near+(Random.value<.5f?1:3))%4;
            Safe=near;
            Green=Illegal=false;
            until=Time.time+Mathf.Max(.5f,配置.瘫痪秒数);
            ClearTraffic(true);
            if(shell)shell.gameObject.SetActive(false);
            foreach(var t in covers)if(t)t.gameObject.SetActive(false);
            SetLights();MarkCorners();
            foreach(var face in 灯面)face.核心.enabled=face.灯[0].enabled=true;
            int n=h.pack.Add(Item.红弹,配置.破盾补给红弹,true);
            h.Notice("护罩破裂　任意位置射击红灯"+(n>0?$"　红弹 +{n}":""));
        }
        void ResetShell(bool resume)
        {
            if(resume)
            {
                var h=Hunter.Current;
                if(h)
                {
                    int near=0;
                    for(int i=1;i<4;i++)
                        if((h.transform.position-Corner(i)).sqrMagnitude<(h.transform.position-Corner(near)).sqrMagnitude)near=i;
                    Safe=near;
                }
                else if(Disabled)Safe=recoveryZone;
            }
            recoveryZone=-1;Reflected=0;impactAt=-99;
            foreach(var t in covers)if(t)t.gameObject.SetActive(true);
            foreach(var f in 灯面){f.核心.enabled=false;f.灯[0].enabled=true;}
            if(shell)shell.gameObject.SetActive(false);
        }
        void LiftTick()
        {
            float height=Shielded?配置.升空高度:Disabled?配置.瘫痪高度:rest.y;
            lift=Mathf.MoveTowards(lift,height,Time.deltaTime*配置.升降速度);
            机体.localPosition=new Vector3(rest.x,lift+.14f*Mathf.Sin(Time.time*1.8f),rest.z);
            if(!Shielded)return;
            if(!shell)
            {
                shell=new GameObject("反射场  /  车辆冲击护罩").transform;
                shell.SetParent(机体,false);
                var bubble=GameObject.CreatePrimitive(PrimitiveType.Sphere);
                bubble.name="过载护罩";
                bubble.transform.SetParent(shell,false);
                bubble.transform.localScale=Vector3.one*11.96f;
                var surface=bubble.GetComponent<Renderer>();
                surface.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                fieldMaterial=new Material(Resources.Load<Shader>("DarkWoodsVFX/NexusField"));
                surface.sharedMaterial=fieldMaterial;
                bubble.GetComponent<SphereCollider>().isTrigger=true;
                for(int i=-5;i<=5;i++)
                {
                    float y=i*.98f;
                    var line=Effects.Ring(shell,new Color(.19f,.86f,1,.73f),i==0?.104f:.035f);
                    line.transform.localPosition=Vector3.up*y;
                    Effects.Radius(line,Mathf.Sqrt(6*6-y*y));
                }
                for(int i=0;i<6;i++)
                {
                    var hoop=Effects.Ring(shell,new Color(.12f,.57f,.96f,.65f),.044f);
                    hoop.transform.localRotation=Quaternion.Euler(90,i*30,0);
                    Effects.Radius(hoop,6);
                }
            }
            if(!shell.gameObject.activeSelf)shell.gameObject.SetActive(true);
            fieldMaterial.SetFloat("_Power",1-(float)Reflected/Required);
            fieldMaterial.SetFloat("_Pulse",Mathf.Clamp01(1-(Time.time-impactAt)*3));
            shell.Rotate(0,Time.deltaTime*11,0);
            shell.localScale=Vector3.one*(1+.01f*Mathf.Sin(Time.time*4)+.095f*Mathf.Clamp01(1-(Time.time-impactAt)*3));
        }
        void PrepareWaves()
        {
            arrivals.Clear();
            if(!Shielded)return;
            int total=crossing.两侧车辆总数;
            int strikes=Mathf.Min(3,total);
            var section=layout.Along(!EastWest);
            int lanes=section.EachWay;
            float limit=Mathf.Tan(配置.反弹容许夹角*Mathf.Deg2Rad)*((EastWest?Z:X)+2.32f);
            int eligible=1;
            while(eligible<lanes && section.Center(eligible)<=limit)eligible++;
            int sign=EastWest?(Safe==0?1:-1):(Safe==1?1:-1);
            float lead=LeadTime;
            for(int i=0;i<strikes;i++)
                arrivals.Add(new Approach{lane=i%eligible,sign=sign,
                   release=Mathf.Max(0,crossing.绿灯秒数*(.36f+i*.17f)-lead)});
            int restCount=total-strikes;
            for(int i=0;i<restCount;i++)
            {
                int outer=eligible;
                int lane=outer==lanes?i%lanes:outer+(i/2)%(lanes-outer);
                float u=(i+.5f)/Mathf.Max(1,restCount);
                arrivals.Add(new Approach{lane=lane,sign=(outer==lanes || i%2==0?-sign:sign),
                    release=u*Mathf.Max(.02f,crossing.绿灯秒数-lead-1.2f)});
            }
            arrivals.Sort((a,b)=>a.release.CompareTo(b.release));
        }
        float LeadTime=>Mathf.Min(crossing.绿灯秒数*.34f,PhaseIndex==1?配置.二阶段预警:配置.三阶段预警);
        public string ApproachCue(Hunter h)
        {
            float soon=float.MaxValue;
            Hazard next=null;
            foreach(var a in moving)
            {
                if(!a.signal)continue;
                float eta=(Vector3.Dot(a.mark.transform.position-a.root.transform.position,a.direction)-a.box.size.z*.5f-.29f)/a.speed;
                if(eta<-.24f || eta>=soon)continue;
                soon=eta;next=a;
            }
            if(next==null)return "在双箭头处举同色盾，反弹从中枢驶出的车";
            var delta=next.mark.transform.position-h.transform.position;delta.y=0;
            string range=delta.magnitude<1.42f?"已就位":$"距拦截点 {delta.magnitude:F1}m";
            string action = next.color == 0 ? "按 1+右键举红盾" : "按 2+右键举蓝盾";
            return $"{(next.color==0?"红车":"蓝车")}  {Mathf.Max(0,soon):F1}s　{range}　{action}";
        }
        void RefreshMarker(Hazard a)
        {
            if(!a.signal)return;
            var p=a.mark.transform.position;
            float z=Vector3.Dot(p-a.root.transform.position,a.direction);
            if(z < -a.box.size.z*.5f-.4f){a.signal=false;a.mark.SetActive(false);return;}
            foreach(var prior in moving)
            {
                if(prior==a)break;
                if(prior.signal && (p-prior.mark.transform.position).sqrMagnitude<1){a.mark.SetActive(false);return;}
            }
            a.mark.SetActive(true);
        }
        void MarkReturn(Hazard a,Vector3 p)
        {
            if(!a.mark)
            {
                a.mark=new GameObject("反弹车道");
                a.mark.transform.SetParent(transform,false);
                var color=Effects.Polar(a.color);
                var ring=Effects.Ring(a.mark.transform,color,.12f);
                Effects.Radius(ring,1.15f);
                for(int i=0;i<2;i++)
                {
                    var l=Effects.Ring(a.mark.transform,color,.14f);
                    l.loop=false;l.positionCount=3;
                    float z=i*.7f;
                    l.SetPosition(0,new Vector3(-.65f,0,z-.62f));
                    l.SetPosition(1,new Vector3(0,0,z));
                    l.SetPosition(2,new Vector3(.65f,0,z-.62f));
                }
            }
            a.mark.transform.SetPositionAndRotation(p+Vector3.up*.078f,Quaternion.LookRotation(-a.direction));
            a.signal=true;
            RefreshMarker(a);
        }
    }
}
