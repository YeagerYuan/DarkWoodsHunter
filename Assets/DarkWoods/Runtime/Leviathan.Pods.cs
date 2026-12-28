using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public sealed partial class Leviathan
    {
        // 末波预警期间主状态仍由水柱占用，孵化仓单独倒计时。
        readonly Dictionary<Collider,float> podOrigins=new();
        Stage? podStage;
        float podLeft;
        bool podsWithWater;

        void ContinueAfterWater()
        {
            if(!podStage.HasValue){Launch();return;}
            if(State!=podStage.Value)Enter(podStage.Value,podLeft);
        }

        void TickPods(float dt)
        {
            podLeft-=dt;
            if(podStage==Stage.浮出)
            {
                float t=1-Mathf.Clamp01(podLeft/Mathf.Max(.001f,C.浮出时间));
                foreach(var b in buoys.Keys)
                {
                    var p=b.transform.localPosition;
                    p.y=Mathf.SmoothStep(-6,heights[b],t);
                    b.transform.localPosition=p;
                }
                if(podLeft>0)return;
                podStage=Stage.拦截;
                podLeft=C.拦截时间;
                return;
            }
            if(C.孵化仓移动速度>0)
            {
                float distance=C.孵化仓移动速度*(C.拦截时间-Mathf.Max(0,podLeft));
                foreach(var b in buoys.Keys)
                {
                    var p=b.transform.localPosition;
                    float start=podOrigins[b];
                    // 沿船长方向运动，西舷的仓始终留在引桥原来的一侧。
                    float min=p.x<0 ? ApproachHalfWidth+C.浮标半径+1 : -26;
                    float max=Mathf.Max(26,min+2);
                    float sign=p.x<0 && start<0 ? -1 : 1;
                    p.z=sign*(min+Mathf.PingPong(start*sign-min+distance,max-min));
                    b.transform.localPosition=p;
                }
            }
            if(incubators.Count>0 && podLeft<1 && Phase.CanSummon(C.孵化怪物))
            {
                float t=1-Mathf.Clamp01(podLeft/Mathf.Clamp(C.拦截时间,.001f,1));
                foreach(var pod in incubators.Values)pod.Frame(1+29*t);
            }
            if(podLeft<=0)FinishPods();
        }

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
