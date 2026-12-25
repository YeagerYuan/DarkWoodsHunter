using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    // 位于运输船甲板中心，船长为 Z 轴。所有时间只在玩家存活时推进。
    public sealed class Leviathan : MonoBehaviour
    {
        public LeviathanSettings 配置;
        public Material 白模材质;
        public enum Stage { 潜航, 水圈, 喷发, 间隔, 浮出, 拦截, 上浮, 预警, 激光, 僵直, 下潜, 击破 }
        public Stage State { get; private set; }
        public float Life { get; private set; }
        public float Shield { get; private set; }
        public bool Alive => Life>0;
        public string Cue => State switch {
            Stage.水圈 or Stage.喷发 or Stage.间隔 => "避开甲板水柱",
            Stage.浮出 or Stage.拦截 => "蓝枪击碎蓝色浮标",
            Stage.预警 or Stage.激光 => "进入蓝线举蓝盾，瞄准独眼",
            Stage.僵直 => "红枪攻击独眼",
            Stage.击破 => "已击破",
            _ => "潜航"
        };

        static readonly Color Blue=new(.025f,.38f,1);
        static readonly Color Steel=new(.23f,.32f,.38f);
        static readonly Color Ceramic=new(.68f,.76f,.79f);
        Transform whale;
        GameObject shell, stripe, eye;
        LineRenderer incoming, reflected;
        readonly List<GameObject> marks=new(), jets=new();
        readonly Dictionary<Collider,float> buoys=new();
        readonly List<EnemyBolt> missiles=new();
        float left, duration, lane, nextHit, side;
        int wave;
        bool sprayed;
        Hunter Player=>Hunter.Current;
        LeviathanSettings C=>配置;
        float diveDepth;
        internal bool PortDeck;
        Vector3 Head=>transform.TransformPoint(side*C.鲸首离中线,C.核心高度,lane);
        float Progress=>1-Mathf.Clamp01(left/Mathf.Max(.001f,duration));
        GameObject Shape(string label,PrimitiveType type,Transform parent,Vector3 pos,Vector3 size,Color color,bool solid=false)
        {
            var o=Effects.Shape(label,type,parent,pos,size,color,solid);
            var r=o.GetComponent<Renderer>();
            r.sharedMaterial=白模材质;
            Effects.Tint(r,color);
            return o;
        }
        void Start()
        {
            if(!配置 || !白模材质){enabled=false;return;}
            if(!PortDeck)Player.eye.backgroundColor=RenderSettings.fogColor;
            Life=C.核心生命;
            Shield=C.破盾所需累计反射秒数;
            BuildWhale();
            incoming=Beam("入射光");
            reflected=Beam("反射光");
            Enter(Stage.潜航,C.入场等待);
        }
        void BuildWhale()
        {
            whale=new GameObject("独眼鲸").transform;
            whale.SetParent(transform,false);
            // 独眼和反射判定保持世界米制。鲸躯在独立子节点上扩展，避免把触发体放到甲板上。
            var hull=new GameObject("鲸躯").transform;
            hull.SetParent(whale,false);
            float scale=Mathf.Max(1,C.鲸体倍率);
            hull.localScale=new Vector3(scale,scale,Mathf.Lerp(1,scale,.62f));
            // 远端鲸尾需要在甲板视角留下轮廓，雾仍覆盖远海。
            RenderSettings.fogEndDistance=Mathf.Max(RenderSettings.fogEndDistance,scale*72);
            Player.eye.farClipPlane=Mathf.Max(Player.eye.farClipPlane,scale*70);
            var frame=hull;
            void Plate(string n,Vector3 p,Vector3 size,Color c,float roll=0)
            {
                var o=Shape(n,PrimitiveType.Sphere,frame,p,size,c);
                o.transform.localRotation=Quaternion.Euler(0,roll,0);
            }
            // 弯身露出脊背和尾鳍，正对甲板的独眼保持在反射靶心。
            void Armor(string label,Vector3 pos,Vector3 size,Color tint,float pitch,float yaw,float bank)
            {
                var o=Shape(label,PrimitiveType.Sphere,frame,pos,size,tint);
                o.transform.localRotation=Quaternion.Euler(pitch,yaw,bank);
            }
            Plate("头舱",new(0,0,9),new(24,16,17),Steel);
            Plate("额甲",new(0,4,8),new(22,10,15),Ceramic);
            Plate("下颌",new(0,-5,6),new(21,4,13),Ceramic);
            for(int i=-1;i<=1;i+=2)
            {
                Armor("胸鳍",new(i*14,-2,9),new(19,1.8f,6),Steel,0,-i*18,i*19);
                Armor("胸鳍前缘",new(i*15,-1.5f,7.6f),new(18,.7f,2),Ceramic,0,-i*18,i*19);
                for(int k=0;k<4;k++)
                {
                    var rib=Shape("颊部散热栅",PrimitiveType.Cube,hull,new(i*(4.6f+k*1.45f),.2f,1.5f+k*.96f),new(.62f,5.2f-k*.5f,1.3f),Ceramic);
                    rib.transform.localRotation=Quaternion.Euler(0,-i*23,-i*15);
                }
            }
            // 让尾段绕向远海，避免长尾在玩家正视核心时完全跑到侧后方。
            frame=new GameObject("弧形脊背").transform;
            frame.SetParent(hull,false);
            var joint=new Vector3(5,0,13);
            frame.localRotation=Quaternion.Euler(0,-36,0);
            frame.localPosition=joint-frame.localRotation*joint;
            for(int i=0;i<10;i++)
            {
                float k=1-i*.085f;
                Plate("脊柱",new(4+i*3.3f,1.2f-.85f*i+.15f*i*i,14+Mathf.Sin(i*.38f)*7),new(12*k+2,16*k+2,16*k),i%2==0?Ceramic:Steel);
            }
            Armor("背鳍",new(17,7,20),new(4,13,2),Steel,0,0,-29);
            Armor("尾柄",new(34,9.5f,12),new(5,14,4),Steel,0,0,-22);
            for(int i=-1;i<=1;i+=2)
            {
                Armor("鲸尾",new(36+i*6,15+i*1.4f,12),new(17,3.5f,7),Ceramic,0,15*i,14+i*17);
                Armor("鲸尾外翼",new(36+i*12,18+i*2.8f,11),new(10,1.4f,4),Steel,0,15*i,14+i*32);
            }
            // 眼眶分层，外圈装甲和成排的检修灯作为远距离尺寸参照。
            float rim=Mathf.Max(3.25f*scale,ShellRadius+1);
            void Disk(string label,float radius,float depth,float z,Color color)
            {
                var disk=Shape(label,PrimitiveType.Cylinder,whale,new(0,0,z),
                    new(radius*2,depth*.5f,radius*2),color);
                disk.transform.localRotation=Quaternion.Euler(90,0,0);
            }
            Disk("承力壳",rim,scale*1.2f,scale*.55f,new Color(.065f,.095f,.12f));
            Disk("眼眶",rim*.8f,scale*.5f,0,Steel);
            Disk("光井",rim*.64f,scale*.25f,-.2f*scale,new Color(.015f,.026f,.04f));
            eye=Shape("红色核心",PrimitiveType.Sphere,whale,Vector3.zero,Vector3.one*C.核心半径*2,Color.red,true);
            CombatVfx.Emission(eye.GetComponent<Renderer>(),Color.red,5);
            for(int i=0;i<32;i++)
            {
                float angle=i*360f/32;
                Vector3 radial=Quaternion.Euler(0,0,angle)*Vector3.right;
                void Segment(string label,float radius,float z,Vector3 size,Color tint)
                {
                    var part=Shape(label,PrimitiveType.Cube,whale,radial*radius+Vector3.forward*z,size,tint);
                    part.transform.localRotation=Quaternion.Euler(0,0,angle);
                }
                Segment("装甲锁片",rim*.93f,-scale*.17f,new Vector3(.25f,.165f,.12f)*rim,i%4==0?Ceramic:Steel);
                Segment("光圈叶片",rim*.72f,-scale*.32f,new Vector3(.13f,.113f,.065f)*rim,new Color(.44f,.52f,.55f));
                Segment("检修灯",rim*.91f,-scale*.5f,new Vector3(.024f,.065f,.015f)*rim,
                    i%4==0?new Color(1,.52f,.08f):new Color(.7f,.87f,1));
            }
            shell=new GameObject("蓝色护盾");
            shell.transform.SetParent(whale,false);
            float r=ShellRadius;
            for(int i=0;i<9;i++)
            {
                var ring=Effects.Ring(shell.transform,Blue,.03f*r);
                ring.transform.localRotation=Quaternion.Euler(90,0,0);
                float z=i/9f;
                ring.transform.localPosition=Vector3.back*r*z;
                Effects.Radius(ring,r*Mathf.Sqrt(1-z*z));
            }
            // 鲸体朝向只绕竖轴旋转，按最高点计算潜深，保证鲸尾完全没入海面。
            float top=r;
            foreach(var part in whale.GetComponentsInChildren<MeshRenderer>())
                top=Mathf.Max(top,part.bounds.max.y-whale.position.y);
            diveDepth=C.核心高度+top+5;
            whale.gameObject.SetActive(false);
        }
        float ShellRadius=>Mathf.Max(C.核心半径+.15f,C.护盾半径);
        LineRenderer Beam(string label)
        {
            var l=Effects.Ring(transform,Blue,.3f);
            l.name=label;l.loop=false;l.positionCount=2;l.useWorldSpace=true;l.enabled=false;
            return l;
        }
        static void Connect(LineRenderer l,Vector3 from,Vector3 to,float width)
        {
            l.enabled=true;l.widthMultiplier=width;l.SetPosition(0,from);l.SetPosition(1,to);
        }
        void Enter(Stage stage,float seconds){State=stage;duration=left=seconds;}
        void MarkDeck()
        {
            wave++;
            sprayed=false;
            for(int i=0;i<C.水柱数量;i++)
            {
                Vector3 p=i==0 && C.首圈锁定玩家 ? transform.InverseTransformPoint(Player.transform.position) :
                    new Vector3(Random.Range(-13f,13f),0,Random.Range(-22f,24f));
                p.y=DeckTop(p.x,p.z);
                var ring=Effects.Ring(transform,Blue,.18f);
                ring.transform.localPosition=p;
                Effects.Radius(ring,C.水柱半径);
                marks.Add(ring.gameObject);
            }
            Enter(Stage.水圈,C.水柱预警);
        }
        float DeckTop(float x,float z)
        {
            float y=0;
            foreach(var hit in Physics.RaycastAll(transform.TransformPoint(x,7,z),Vector3.down,8,-1,QueryTriggerInteraction.Ignore))
                if(!hit.collider.GetComponentInParent<Hunter>())y=Mathf.Max(y,hit.point.y-transform.position.y);
            return y+.07f;
        }
        void Spray()
        {
            foreach(var ring in marks)
                jets.Add(Shape("高压水柱",PrimitiveType.Cylinder,transform,ring.transform.localPosition,Vector3.one,Blue));
            Enter(Stage.喷发,C.水柱持续);
        }
        void TickSpray()
        {
            float height=C.水柱高度*Mathf.Clamp01((1-Progress)*6)*Mathf.Clamp01(Progress*9+.05f);
            for(int i=0;i<jets.Count;i++)
            {
                var p=marks[i].transform.position;
                jets[i].transform.position=p+Vector3.up*(height*.5f);
                jets[i].transform.localScale=new Vector3(2*C.水柱半径,height*.5f,2*C.水柱半径);
                var d=Player.transform.position-p;
                if(!sprayed && d.y<height && d.x*d.x+d.z*d.z<=C.水柱半径*C.水柱半径)
                {
                    Player.Hit(C.水柱伤害,1,Shot.近战,Vector3.up);
                    sprayed=true;
                }
            }
        }
        void Surface()
        {
            int blue=Mathf.Min(C.蓝光数量,C.浮标总数);
            for(int i=0;i<C.浮标总数;i++)
            {
                bool live=Random.Range(0,C.浮标总数-i)<blue;
                if(live)blue--;
                int edge=PortDeck || i%2==0?1:-1;
                float z=PortDeck?Mathf.Lerp(-26,26,(i+.5f)/C.浮标总数):Mathf.Lerp(-23,23,(i/2+.5f)/Mathf.Ceil(C.浮标总数*.5f));
                var o=Shape(live?"蓝光浮标":"白色浮标",PrimitiveType.Sphere,transform,
                    new Vector3(edge*(C.浮标离中线+Random.Range(0f,4f)),-6,z),Vector3.one*(C.浮标半径*2),live?Blue:Color.white,true);
                if(live)CombatVfx.Emission(o.GetComponent<Renderer>(),Blue,4);
                buoys.Add(o.GetComponent<Collider>(),live?C.蓝标生命:0);
            }
            Enter(Stage.浮出,C.浮出时间);
        }
        void Launch()
        {
            missiles.RemoveAll(b=>!b);
            foreach(var b in buoys)
            {
                var p=b.Key.transform.position;
                if(b.Value>0)missiles.Add(EnemyBolt.Fire(null,Shot.空中追踪,-1,p,Player.transform.position+Vector3.up,C.追踪弹速度,C.追踪弹伤害,C.追踪弹转速));
                b.Key.gameObject.SetActive(false);
                Destroy(b.Key.gameObject);
            }
            buoys.Clear();
            lane=Random.Range(-C.预警线最大纵向偏移,C.预警线最大纵向偏移);
            side=!PortDeck && Random.value<.5f?-1:1;
            whale.rotation=Quaternion.LookRotation(Vector3.right*side);
            whale.position=Head-Vector3.up*diveDepth;
            whale.gameObject.SetActive(true);
            shell.SetActive(Shield>0);
            Enter(Stage.上浮,C.上浮时间);
        }
        void Warn()
        {
            if(Shield<=0){Enter(Stage.僵直,C.破盾僵直);return;}
            stripe=new GameObject("横贯甲板的预警带");
            stripe.transform.SetParent(transform,false);
            for(int i=-15;i<=15;i++)
            {
                float y=DeckTop(i,lane);
                var line=Shape("蓝线",PrimitiveType.Cube,stripe.transform,new(i,y,lane),new(1,.052f,.3f),Blue);
                CombatVfx.Emission(line.GetComponent<Renderer>(),Blue,3);
                foreach(int sign in new[]{-1,1})
                {
                    float z=lane+sign*C.激光宽度*.5f;
                    Shape("边界",PrimitiveType.Cube,stripe.transform,new(i,DeckTop(i,z),z),new(1,.04f,.08f),Blue);
                }
            }
            Enter(Stage.预警,C.激光预警);
        }
        void StopBeam()
        {
            incoming.enabled=reflected.enabled=false;
            if(stripe)Destroy(stripe);
        }
        void TickLaser(float dt)
        {
            Vector3 p=transform.InverseTransformPoint(Player.transform.position);
            bool inside=Mathf.Abs(p.z-lane)<=C.激光宽度*.5f && Mathf.Abs(p.x)<=15.8f && p.y>=-.5f && p.y<=5f;
            bool reflect=inside && Player.guard && Player.slot==1;
            reflected.enabled=false;
            var camera=Player.eye.transform;
            var contact=camera.position+camera.forward*.7f;
            incoming.positionCount=reflect?2:3;
            Connect(incoming,Head,reflect?contact:transform.TransformPoint(side*16,1.1f,lane),.65f);
            if(!reflect)incoming.SetPosition(2,transform.TransformPoint(-side*19,1.1f,lane));
            if(reflect)
            {
                Ray ray=new(camera.position,camera.forward);
                float t=Vector3.Dot(Head-ray.origin,ray.direction);
                float sq=(ray.GetPoint(t)-Head).sqrMagnitude;
                bool hit=t>0 && sq<=ShellRadius*ShellRadius;
                float distance=hit?t-Mathf.Sqrt(ShellRadius*ShellRadius-sq):100;
                if(Physics.Raycast(ray,out var block,distance,-1,QueryTriggerInteraction.Ignore))
                {
                    distance=block.distance;hit=false;
                }
                Connect(reflected,contact,ray.GetPoint(distance),.28f);
                if(hit)
                {
                    Shield=Mathf.Max(0,Shield-dt);
                    if(Shield<.0001f)Shield=0;
                }
                if(Shield<=0){StopBeam();Enter(Stage.僵直,C.破盾僵直);}
            }
            else if(inside && Time.time>=nextHit)
            {
                Player.Hit(C.激光伤害,1,Shot.近战,Vector3.left*side);
                nextHit=Time.time+C.激光伤害间隔;
            }
        }
        internal bool Strike(Collider target,int gun,float damage)
        {
            if(!Alive)return false;
            if(target.gameObject==eye && State==Stage.僵直 && gun==0)
            {
                Life=Mathf.Max(0,Life-damage*C.核心伤害倍率);
                if(!Alive)
                {
                    Player.kills++;
                    foreach(var bolt in missiles)if(bolt)Destroy(bolt.gameObject);
                    CombatVfx.Burst(Head,Color.red,80);
                    Dive();
                }
                return true;
            }
            if(gun!=1 || !buoys.TryGetValue(target,out float hp) || hp<=0)return false;
            if(hp>damage)buoys[target]=hp-damage;
            else
            {
                buoys.Remove(target);
                target.enabled=false;
                CombatVfx.Burst(target.transform.position,Blue,14);
                Destroy(target.gameObject);
            }
            return true;
        }
        void OnDestroy()
        {
            foreach(var bolt in missiles)if(bolt)Destroy(bolt.gameObject);
        }
        void Dive()
        {
            StopBeam();
            Enter(Stage.下潜,C.下潜时间);
        }
        void Update()
        {
            if(!Player || Player.health<=0 || Time.deltaTime<=0 || State==Stage.击破)return;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if(DevDebugController.FrozenAI)return;
#endif
            if(Player.transform.position.y < -2) { Player.Hit(99999,-1,Shot.近战,Vector3.up); return; }
            float dt=Time.deltaTime;
            left-=dt;
            switch(State)
            {
                case Stage.潜航: if(left<=0){wave=0;MarkDeck();}break;
                case Stage.水圈: if(left<=0)Spray();break;
                case Stage.喷发:
                    TickSpray();
                    if(left<=0)
                    {
                        foreach(var o in marks)Destroy(o);
                        foreach(var o in jets)Destroy(o);
                        marks.Clear();jets.Clear();
                        Enter(Stage.间隔,C.水柱间隔);
                    }
                    break;
                case Stage.间隔: if(left<=0){if(wave<C.水柱波数)MarkDeck();else Surface();}break;
                case Stage.浮出:
                    foreach(var b in buoys.Keys)
                    {
                        var p=b.transform.localPosition;
                        p.y=Mathf.SmoothStep(-6,C.浮标高度,Progress);
                        b.transform.localPosition=p;
                    }
                    if(left<=0)Enter(Stage.拦截,C.拦截时间);
                    break;
                case Stage.拦截: if(left<=0)Launch();break;
                case Stage.上浮:
                    whale.position=Head-Vector3.up*Mathf.SmoothStep(diveDepth,0,Progress);
                    if(left<=0)Warn();
                    break;
                case Stage.预警: if(left<=0){nextHit=0;Enter(Stage.激光,C.激光持续);}break;
                case Stage.激光:
                    TickLaser(Mathf.Min(dt,left+dt));
                    if(State==Stage.激光 && left<=0)Dive();
                    break;
                case Stage.僵直:
                    if(left<=0){Shield=C.破盾所需累计反射秒数*C.僵直结束重建比例;Dive();}
                    break;
                case Stage.下潜:
                    whale.position=Head-Vector3.up*Mathf.SmoothStep(0,diveDepth,Progress);
                    if(left<=0){whale.gameObject.SetActive(false);Enter(Alive?Stage.潜航:Stage.击破,C.轮间休息);}
                    break;
            }
        }
    }
}
