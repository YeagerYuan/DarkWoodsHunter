using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public sealed partial class Leviathan
    {
        sealed class WhiteExit
        {
            public Transform root;
            public DeviceRig rig;
            public LineRenderer flash;
            public float start, age, delay;
        }

        readonly List<WhiteExit> departing=new();

        void RetireWhite(Collider target,bool mistake)
        {
            target.enabled=false;
            var root=target.transform;
            var exit=new WhiteExit {root=root,start=root.localPosition.y};
            departing.Add(exit);
            if(!mistake)return;

            // 浮出时也能命中。保证飞行怪及开仓信号不会出现在海面下。
            var p=root.localPosition;
            p.y=Mathf.Max(p.y,SeaLevel+C.浮标半径);
            root.localPosition=p;
            exit.start=p.y;
            exit.delay=.52f;
            exit.rig=root.GetComponentInChildren<DeviceRig>();
            if(exit.rig)exit.rig.Frame(3);
            var error=new Color(2.2f,.05f,.015f);
            exit.flash=Effects.Ring(root,error,.04f);
            exit.flash.transform.rotation=Quaternion.LookRotation(Player.eye.transform.position-root.position)*Quaternion.Euler(90,0,0);
            Effects.Radius(exit.flash,.54f);
            CombatVfx.Burst(root.position,error,14);
            Player.Sound("S_FieldOverload",1.18f);
            Player.Notice(Phase.CanSummon(C.孵化怪物) ? "误击白仓！敌人已释放" : "误击白仓！");
            Hatch(root.position);
        }

        void TickRetiringPods(float delta)
        {
            for(int i=departing.Count-1;i>=0;i--)
            {
                var pod=departing[i];
                if(!pod.root){departing.RemoveAt(i);continue;}
                pod.age+=delta;
                if(pod.age<=pod.delay+delta)
                {
                    if(pod.rig)pod.rig.Frame(Mathf.Lerp(3,30,pod.age/.34f));
                    if(pod.flash)
                    {
                        float f=Mathf.Clamp01(pod.age/pod.delay);
                        Effects.Radius(pod.flash,.54f+.45f*f);
                        pod.flash.widthMultiplier=.046f*(1-f);
                    }
                }
                if(pod.age<=pod.delay)continue;
                float t=Mathf.Clamp01((pod.age-pod.delay)/1.24f);
                var pos=pod.root.localPosition;
                pos.y=Mathf.Lerp(pod.start,SeaLevel-2*C.浮标半径-1,t*t*(2-t));
                pod.root.localPosition=pos;
                if(t<1)continue;
                Destroy(pod.root.gameObject);
                departing.RemoveAt(i);
            }
        }

        void ClearRetiringPods()
        {
            foreach(var pod in departing)if(pod.root)Destroy(pod.root.gameObject);
            departing.Clear();
        }
    }
}
