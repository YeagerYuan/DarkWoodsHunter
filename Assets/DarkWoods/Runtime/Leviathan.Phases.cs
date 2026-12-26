using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public sealed partial class Leviathan
    {
        internal int startPhase;
        LeviathanSettings portInstance;
        internal void BindPort(LeviathanSettings source)
        {
            PortDeck=true;
            配置=source;
            if(!source || source.Count<=1)return;
            portInstance=Instantiate(source);
            portInstance.阶段=new[]{portInstance.阶段[0]};
            配置=portInstance;
        }
        bool changingPhase;
        internal bool HasNext=>PhaseIndex+1<配置.Count;
        readonly List<Monster> guards=new();
        readonly Dictionary<Collider,float> heights=new();
        const float ApproachHalfWidth=4;

        void BuildApproach()
        {
            // Same west approach and clear corridor as the port, in deck coordinates.
            Shape("登船引桥",PrimitiveType.Cube,transform,new(-27,-.19f,0),new(26,.38f,ApproachHalfWidth*2),Steel,true);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Shape("引桥安全边",PrimitiveType.Cube,transform,new(-27,.1f,sign*3.94f),new(26,.21f,.14f),Ceramic,true);
                Shape("引桥识别带",PrimitiveType.Cube,transform,new(-27,.01f,sign*3.55f),new(26,.02f,.11f),new Color(.95f,.59f,.08f));
            }
        }

        Vector3 BuoySite(int edge)
        {
            // Best clearance of a bounded set of candidates, including the whole sphere over the bridge.
            Vector3 best=default;
            float clearance=-1;
            float gap=ApproachHalfWidth+C.浮标半径+1;
            for(int i=0;i<40;i++)
            {
                float z=Random.Range(-26f,26f);
                if(edge<0 && Mathf.Abs(z)<gap)z=(z<0?-1:1)*Random.Range(gap,Mathf.Max(26,gap+2));
                var p=new Vector3(edge*(C.浮标离中线+Random.Range(0f,11f)),0,z);
                float nearest=float.PositiveInfinity;
                foreach(var b in buoys.Keys)
                {
                    var d=b.transform.localPosition-p;
                    nearest=Mathf.Min(nearest,d.x*d.x+d.z*d.z);
                }
                if(nearest>clearance){clearance=nearest;best=p;}
                if(nearest>Mathf.Pow(2*C.浮标半径+1.2f,2))break;
            }
            best.y=Random.Range(Mathf.Min(C.浮标最低高度,C.浮标高度),C.浮标高度);
            return best;
        }

        void ClearMissiles()
        {
            foreach(var bolt in missiles)if(bolt)Destroy(bolt.gameObject);
            missiles.Clear();
        }
        void ClearGuards()
        {
            foreach(var g in guards)if(g){g.gameObject.SetActive(false);Destroy(g.gameObject);}
            guards.Clear();
        }
        internal void ResetAttacks()
        {
            StopBeam();
            if(torrents)torrents.Hide();
            ClearMissiles();
            ClearGuards();
            ClearHatchlings();
            foreach(var b in buoys.Keys)if(b)Destroy(b.gameObject);
            foreach(var o in marks)if(o)Destroy(o);
            foreach(var o in jets)if(o)Destroy(o.gameObject);
            sprayAge=impactAge=-1;
            if(breach)breach.Frame(Vector3.zero,0,0,0,false);
            if(impact)impact.Frame(Vector3.zero,0,0,0,false);
            marks.Clear();jets.Clear();buoys.Clear();heights.Clear();incubators.Clear();
            if(whale)whale.gameObject.SetActive(false);
        }

        internal void BeginPhase(int index)
        {
            ResetAttacks();
            changingPhase=false;
            PhaseIndex=Mathf.Clamp(index,0,配置.Count-1);
            Life=Mathf.Max(1,C.核心生命);
            Shield=C.破盾所需累计反射秒数;
            int n=0;
            var points=C.召唤点;
            if(C.开场召唤!=null)foreach(var group in C.开场召唤)
            {
                if(group==null || !Phase.CanSummon(group.怪物))continue;
                for(int i=0;i<group.数量;i++,n++)
                {
                    bool custom=points!=null && points.Length>0;
                    Vector3 p=custom ? points[n%points.Length] : new Vector3(n%2==0?-7:7,0,(n/2%6-2.5f)*5);
                    int extra=n/(custom?points.Length:12);
                    if(extra>0)p+=Quaternion.Euler(0,extra*137.5f,0)*Vector3.forward*(1.6f*Mathf.Sqrt(extra));
                    p.x=Mathf.Clamp(p.x,-13,13);p.z=Mathf.Clamp(p.z,-20,20);
                    p.y=Mathf.Max(p.y,DeckTop(p.x,p.z))+(group.怪物.种类 is Family.工蜂 or Family.射击敌人 ? .7f:.04f);
                    var unit=Player.arena.Spawn(group.怪物,transform.TransformPoint(p));
                    if(!unit)continue;
                    var dir=Vector3.ProjectOnPlane(Player.transform.position-unit.transform.position,Vector3.up);
                    if(dir.sqrMagnitude>.001f)unit.transform.rotation=Quaternion.LookRotation(dir);
                    guards.Add(unit);
                }
            }
            Enter(guards.Count>0 ? Stage.护卫 : Stage.潜航,C.入场等待);
        }
    }
}
