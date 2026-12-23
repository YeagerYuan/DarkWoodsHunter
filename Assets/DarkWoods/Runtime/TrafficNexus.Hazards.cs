using System.Collections.Generic;
using UnityEngine;
using static DarkWoods.TrafficNexusSettings;

namespace DarkWoods
{
    public sealed partial class TrafficNexus
    {
        enum Kind { Car, Bike }
        sealed class Hazard
        {
            public GameObject root;
            public BoxCollider box;
            public NexusVehicleRig presentation;
            public GameObject mark;
            public Vector3 takeoff,destination;
            public Quaternion rotation;
            public bool locked,signal;
            public float began,duration;
            public Kind kind;
            public Vector3 direction;
            public float speed,life,damage,expires;
            public int color;
            public (Kind,int,int) key;
        }
        readonly List<Hazard> moving=new();
        readonly Dictionary<(Kind,int,int),System.Collections.Generic.Stack<Hazard>> free=new();
        int carIndex;
        GameObject defaultCar;
        public int HazardCount=>moving.Count;
        public int Released=>carIndex;
        Hazard Rent(Kind kind,int color,GameObject art,Vector3 position,Vector3 forward)
        {
            var key=(kind,color,art?art.GetInstanceID():0);
            if(!free.TryGetValue(key,out var pool))free.Add(key,pool=new());
            Hazard a;
            if(pool.Count!=0)a=pool.Pop();
            else
            {
                a=new Hazard {key=key,color=color,kind=kind,root=new GameObject(
                    kind==Kind.Bike?"逆行 / 自行车":color==0?"直行 / 红车":"直行 / 蓝车")};
                a.root.transform.SetParent(transform,false);
                var t=a.root.transform;
                {
                    a.box=a.root.AddComponent<BoxCollider>();
                    // An explicitly selected prefab always takes precedence over the stock rig.
                    bool car=kind==Kind.Car;
                    if(!art && car && !defaultCar)
                        defaultCar=Resources.Load<TrafficCarConfig>("TrafficCarConfig")?.基础车预制体;
                    if(!art && (街区战 || gameObject.scene.path==Arena.NexusScene))
                        a.presentation=NexusVehicleRig.Attach(t,car,color,color==0?红:蓝);
                    if(a.presentation)
                    {
                        if(car)CopyStockCarBox(a.box);
                    }
                    else if(!car && !art)BuildBike(t,color);
                    else BuildCarriage(t,art?art:defaultCar,color,car);
                    if(a.box.size==Vector3.one && a.box.center==Vector3.zero)
                    {
                        a.box.size=new Vector3(.84f,1.54f,1.98f);
                        a.box.center=Vector3.up*.77f;
                    }
                }
            }
            a.signal=false;a.direction=forward;
            a.root.transform.SetPositionAndRotation(position,Quaternion.LookRotation(forward));
            a.root.SetActive(true);
            if(a.presentation)a.presentation.ResetForSpawn();
            // Solid hit volume for the existing hitscan, swept contact below for the player capsule.
            if(a.box)Physics.IgnoreCollision(Hunter.Current.GetComponent<CharacterController>(),a.box,true);
            moving.Add(a);
            return a;
        }
        void Retire(int i)
        {
            var a=moving[i];moving.RemoveAt(i);
            if(a.mark)a.mark.SetActive(false);
            a.root.SetActive(false);
            free[a.key].Push(a);
        }
        void ClearTraffic(bool all)
        {
            for(int i=moving.Count-1;i>=0;i--)
                Retire(i);
            if(!all)return;
            for(int j=flying.Count-1;j>=0;j--)PoolFlight(j);
            foreach(var bolt in FindObjectsByType<EnemyBolt>(FindObjectsSortMode.None))
                if(bolt.OwnedBy(机体)){bolt.gameObject.SetActive(false);Destroy(bolt.gameObject);}
            foreach(var pool in free.Values)foreach(var a in pool){if(a.mark)Destroy(a.mark);if(a.root){a.root.SetActive(false);Destroy(a.root);}}
            free.Clear();
        }
        void LaunchWhite(Hunter h)
        {
            Vector3 origin=机体.position-Vector3.up*3.55f;
            EnemyBolt.FireFrom(机体,Shot.空中追踪,-1,origin,h.transform.position+Vector3.up,配置.追踪弹速度,配置.追踪弹伤害,120);
        }
        void GatherBikes()
        {
            if(phase.对面怪物==null)return;
            int index=0;
            Vector3 toward=(Corner(Safe)-Corner(Target)).normalized;
            Vector3 side=Vector3.Cross(Vector3.up,toward);
            foreach(var s in phase.对面怪物)
            {
                if(s==null)continue;
                for(int j=0;j<s.数量;j++,index++)
                {
                    var p=Corner(Target)+side*((index%3-1)*.86f)-toward*(index/3*2.1f-.86f);
                    var a=Rent(Kind.Bike,(int)s.种类,s.外观,p,toward);
                    a.speed=s.追击米每秒;a.life=s.生命;a.damage=s.接触伤害;
                }
            }
        }
        void ReleaseCars()
        {
            int count=crossing.两侧车辆总数;
            if(count<=0)return;
            float speed=Mathf.Max(1,crossing.车速米每秒);
            float lead=Shielded?LeadTime:Mathf.Min(2.2f,crossing.绿灯秒数*.3f,42/speed);
            float spacing=Mathf.Max(.01f,(crossing.绿灯秒数-lead-.4f)/Mathf.Max(1,count-1));
            var section=layout.Along(!EastWest);
            // Each pair approaches from opposite ends. Start at the outside lane nearest the walker.
            while(carIndex<count && Time.time-started>=(Shielded?arrivals[carIndex].release:carIndex*spacing))
            {
                int k=carIndex++;
                int sign=Shielded?arrivals[k].sign:(k%2==0?1:-1)*(EastWest?(Safe==0?-1:1):(Safe==1?1:-1));
                Vector3 dir=(EastWest?Vector3.forward:Vector3.right)*sign;
                int lane=Shielded?arrivals[k].lane:section.EachWay-1-((k/2+Round-1)%section.EachWay);
                var point=(Corner(Safe)+Corner(Target))*.5f+Vector3.Cross(Vector3.up,dir)*section.Center(lane);
                point.y=Origin.y+.06f;
                var start=point-dir*(lead*speed);
                int color=Random.value<crossing.红车概率?0:1;
                GameObject model=null;
                if(crossing.车型 is {Length:>0})model=crossing.车型[k%crossing.车型.Length];
                var a=Rent(Kind.Car,color,model,start,dir);
                if(ReturnsToShell(point,dir) || (Shielded && lane==0 && Vector3.Dot(point-Origin,dir)>0))
                    MarkReturn(a,point);
                a.speed=speed;a.life=crossing.车身生命;a.damage=crossing.撞击伤害;
                a.expires=Time.time+lead+82/speed;
            }
        }
        void MoveHazards(Hunter h)
        {
            var feet=h.transform.position;
            float dt=Time.deltaTime;
            bool damaged=false;
            for(int i=moving.Count-1;i>=0;i--)
            {
                var a=moving[i];var t=a.root.transform;
                Vector3 prev=t.position;
                if(!Green)continue;
                RefreshMarker(a);
                bool bike=a.kind==Kind.Bike;
                if(!bike && Time.time>a.expires){Retire(i);continue;}
                if(bike)
                {
                    Vector3 aim=feet-prev;aim.y=0;
                    foreach(var b in moving)
                    {
                        if(b==a || b.kind!=Kind.Bike)continue;
                        Vector3 delta=prev-b.root.transform.position;
                        float d=delta.magnitude;
                        if(d<1.15f)aim+=delta.normalized*(1.15f-d)*Mathf.Max(1,aim.magnitude);
                    }
                    aim.y=0;
                    if(aim.sqrMagnitude>.001f)t.forward=a.direction=aim.normalized;
                    prev.y=Origin.y+(Mathf.Abs(prev.x-Origin.x)>X&&Mathf.Abs(prev.z-Origin.z)>Z?.17f:.042f);
                }
                float distance=dt*a.speed;
                t.position=prev+a.direction*distance;
                var deltaLocal=Quaternion.Inverse(t.rotation)*(feet-prev)-a.box.center;
                var ext=a.box.size*.5f;
                if(Mathf.Abs(deltaLocal.x)>ext.x+.29f || deltaLocal.z< -ext.z-.29f ||
                   deltaLocal.z>distance+ext.z+.29f || deltaLocal.y>ext.y || deltaLocal.y< -ext.y-1.8f)continue;
                string failReason=null; Color failColor=Color.white;
                bool blocked=!bike && h.ParryCar(a.color,配置,out failReason,out failColor);
                if(blocked){Bounce(i,h);continue;}
                if(damaged){if(bike)t.position=prev;continue;}
                damaged=true;
                h.FieldSound("Impact",.92f,.7f);
                h.Hit(a.damage,a.color,Shot.近战,a.direction);
                if(!bike && !string.IsNullOrEmpty(failReason) && h.health>0)
                {
                    h.ShowFeedback(failReason,failColor);
                    h.Notice(failReason);
                }
                if(!bike && h.health>0)h.NexusPush(a.direction,配置.撞飞米数);
                Retire(i);
                if(h.health<=0)return;
            }
        }
        bool HitTraffic(RaycastHit hit,int color,bool blade,float damage,Hunter h)
        {
            for(int i=moving.Count-1;i>=0;i--)
            {
                var a=moving[i];
                if(a.box!=hit.collider)continue;
                if(blade && a.kind==Kind.Car){h.Notice($"近战无法击破车辆，请用{(a.color==0?"红枪":"蓝枪")}或举同色盾反弹");return true;}
                if(!blade && color!=a.color)
                {
                    string targetName = a.kind == Kind.Bike ? (a.color == 0 ? "红自行车" : "蓝自行车") : (a.color == 0 ? "红车" : "蓝车");
                    string tip = a.color == 0 ? $"{targetName}仅受红枪伤害（按 1 切换）" : $"{targetName}仅受蓝枪伤害（按 2 切换）";
                    h.RecordDeflect(hit.point, tip);
                    h.Notice(tip);
                    return true;
                }
                h.RecordNexusHit(Mathf.Min(damage,a.life),false,hit.point);
                a.life-=damage;
                if(a.life<=0)
                {
                    h.kills++;CombatVfx.Burst(a.root.transform.position+Vector3.up,Wait,28,.25f);
                    h.FieldSound("Impact",.94f,.65f);Retire(i);
                }
                return true;
            }
            return false;
        }
        bool BlastHazards(Vector3 center, float radius, float damage, Hunter h)
        {
            bool any = false;
            float sq = (radius + 1.5f) * (radius + 1.5f);
            for(int i=moving.Count-1;i>=0;i--)
            {
                var a=moving[i];
                if((a.root.transform.position - center).sqrMagnitude > sq) continue;
                any = true;
                h.RecordNexusHit(Mathf.Min(damage,a.life),false,a.root.transform.position);
                a.life -= damage;
                if(a.life <= 0)
                {
                    h.kills++;CombatVfx.Burst(a.root.transform.position+Vector3.up,Wait,28,.25f);
                    h.FieldSound("Impact",.94f,.65f);Retire(i);
                }
            }
            return any;
        }
        static GameObject Shape(Transform parent,PrimitiveType kind,Vector3 position,Vector3 size,Material paint)
        {
            var o=GameObject.CreatePrimitive(kind);o.transform.SetParent(parent,false);
            o.transform.localPosition=position;o.transform.localScale=size;
            var c=o.GetComponent<Collider>();c.enabled=false;Destroy(c);
            o.GetComponent<Renderer>().sharedMaterial=paint;
            return o;
        }
        void BuildCarriage(Transform root,GameObject source,int color,bool car)
        {
            var paint=color==0?红漆:蓝漆;
            var glow=color==0?红:蓝;
            Bounds bounds=default;
            bool found=false;
            if(source)foreach(var part in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!CarPart(part,out var m))continue;
                var local=source.transform.worldToLocalMatrix*part.transform.localToWorldMatrix;
                var child=new GameObject(part.name).transform;
                child.SetParent(root,false);child.localPosition=local.GetColumn(3);
                child.localRotation=local.rotation;child.localScale=local.lossyScale;
                child.gameObject.AddComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                var materials=m.sharedMaterials;
                for(int j=0;j<materials.Length;j++)
                {
                    string name=materials[j]?materials[j].name:"";
                    if(name.Contains("潮汐蓝") || name.Contains("Body") || name.Contains("车漆"))materials[j]=白;
                    else if(name.Contains("日行灯")||name.Contains("琥珀烤漆"))materials[j]=glow;
                }
                var renderer=child.gameObject.AddComponent<MeshRenderer>();
                renderer.sharedMaterials=materials;
                var b=renderer.bounds;
                if(!found)bounds=b;else bounds.Encapsulate(b);
                found=true;
            }
            if(!found)
            {
                if(!car){BuildBike(root,color);return;}
                Shape(root,PrimitiveType.Cube,Vector3.up*.74f,new Vector3(1.8f,1.3f,4),白);
                bounds=new Bounds(Vector3.up*.74f,new Vector3(1.8f,1.3f,4));
            }
            var box=root.GetComponent<BoxCollider>();
            box.center=bounds.center;box.size=bounds.size;
            if(!car)return;
            for(int side=-1;side<=1;side+=2)
            {
                Shape(root,PrimitiveType.Cube,bounds.center+Vector3.right*(bounds.extents.x+.012f)*side,new Vector3(.035f,.105f,bounds.size.z*.67f),paint);
                Shape(root,PrimitiveType.Cube,bounds.center+Vector3.forward*(bounds.extents.z+.017f)*side,new Vector3(bounds.size.x*.7f,.09f,.045f),glow);
            }
            Shape(root,PrimitiveType.Cube,bounds.center+Vector3.up*(bounds.extents.y+.05f),new Vector3(1.12f,.11f,.33f),glow);
        }
        void BuildBike(Transform root,int variant)
        {
            var paint=variant==0?红漆:蓝漆;
            var lamp=variant==0?红:蓝;
            void Rod(Vector3 a,Vector3 b,float width,Material mat)
            {
                var beam=Shape(root,PrimitiveType.Cylinder,(a+b)*.5f,new Vector3(width,(a-b).magnitude*.5f,width),mat);
                beam.transform.up=b-a;
            }
            var rear=new Vector3(0,.38f,-.65f);var front=new Vector3(0,.38f,.65f);
            var bar=new Vector3(0,1.32f,.42f);var seat=new Vector3(0,1.11f,-.32f);
            var hub=new Vector3(0,.44f,-.12f);
            foreach(var wheel in new[]{rear,front})
            {
                var rim=Effects.Ring(root,Color.black,.093f);
                rim.transform.localPosition=wheel;rim.transform.localRotation=Quaternion.Euler(0,0,90);Effects.Radius(rim,.331f);
                var lit=Effects.Ring(root,Effects.Polar(variant),.035f);
                lit.transform.localPosition=wheel;lit.transform.localRotation=rim.transform.localRotation;Effects.Radius(lit,.281f);
                Rod(wheel-Vector3.right*.1f,wheel+Vector3.right*.1f,.23f,黑);
                for(int j=0;j<3;j++)
                {
                    var r=Quaternion.Euler(60*j,0,0)*Vector3.up*.31f;
                    Rod(wheel-r,wheel+r,.022f,paint);
                }
            }
            Rod(rear,seat,.088f,paint);Rod(rear,hub,.073f,黑);Rod(seat,hub,.067f,黑);
            Rod(hub,bar,.14f,paint);Rod(seat,bar,.1f,paint);Rod(front,bar,.095f,黑);
            Rod(bar-Vector3.right*.37f,bar+Vector3.right*.37f,.072f,黑);
            Shape(root,PrimitiveType.Cube,seat,new Vector3(.28f,.13f,.4f),黑);
            Shape(root,PrimitiveType.Sphere,bar,new Vector3(.52f,.42f,.48f),paint);
            Shape(root,PrimitiveType.Sphere,bar+Vector3.forward*.22f,new Vector3(.32f,.16f,.15f),lamp);
        }
    }
}
