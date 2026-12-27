using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public sealed partial class Leviathan
    {
        sealed class ReturnFlight
        {
            public Monster unit;
            public Vector3 start, end;
            public float age, seconds, arc;
            public MarineSpray splash;
        }

        readonly List<ReturnFlight> returns=new();
        void RecallHatchlings()
        {
            ClearHatchShots();
            foreach(var unit in hatchlings)
            {
                if(!unit || unit.health<=0 || !unit.isActiveAndEnabled)continue;
                unit.StopAllCoroutines();
                unit.enabled=false;
                // 退出战斗列表，不调用击杀与奖励结算。保留分节模型的扑翼动画。
                unit.health=0;
                foreach(var col in unit.GetComponentsInChildren<Collider>())col.enabled=false;
                foreach(var r in unit.GetComponentsInChildren<Renderer>())
                    if(r.name is "AttackBeacon" or "WarningStripe")r.enabled=false;

                var from=transform.InverseTransformPoint(unit.transform.position);
                float seed=Mathf.Repeat(returns.Count*.618034f+.23f,1);
                float sign=Mathf.Abs(from.x)<1 ? (seed>.5f?1:-1) : Mathf.Sign(from.x);
                float z=Mathf.Clamp(from.z+12*(seed-.5f),-28,28);
                if(sign<0 && Mathf.Abs(z)<7)z=Mathf.Sign(z)*(7+5*seed);
                var to=new Vector3(sign*Mathf.Max(24+seed*7,Mathf.Abs(from.x)+6),-5,z);
                returns.Add(new ReturnFlight {
                    unit=unit,start=from,end=to,
                    seconds=1.15f+seed*.45f+Vector3.Distance(from,to)*.027f,
                    arc=5.8f+seed*2.5f
                });
            }
            hatchlings.Clear();
        }

        void TickReturns(float dt)
        {
            for(int i=returns.Count-1;i>=0;i--)
            {
                var f=returns[i];
                f.age+=dt;
                float t=Mathf.Clamp01(f.age/f.seconds);
                // 先转身、越过栏杆再俯冲，同一批错开入水时间和位置。
                float u=t*t*(2-t);
                var p=Vector3.Lerp(f.start,f.end,u)+Vector3.up*(4*f.arc*t*(1-t));
                if(f.unit)
                {
                    var root=f.unit.transform;
                    root.position=transform.TransformPoint(p);
                    var direction=(f.end-f.start)*Mathf.Max(.6f,t*(4-3*t))+Vector3.up*(4*f.arc*(1-2*t));
                    if(!f.unit.flyingWorker)direction.y=0;
                    root.rotation=Quaternion.RotateTowards(root.rotation,
                        Quaternion.LookRotation(transform.TransformDirection(direction)),dt*290);
                    if(t>=1){Destroy(root.gameObject);f.unit=null;}
                }
                if(!f.splash && p.y<SeaLevel+.93f && t>.5f)
                {
                    f.splash=MarineSpray.Create(transform,false,false);
                    p.y=SeaLevel;
                    f.splash.transform.localPosition=p;
                }
                if(f.splash)f.splash.Frame(f.splash.transform.position,(f.age-f.seconds+.24f)/1.05f,7,6,false);
                if(f.age<f.seconds+.82f)continue;
                if(f.splash)Destroy(f.splash.gameObject);
                returns.RemoveAt(i);
            }
        }

        void ClearReturns()
        {
            foreach(var f in returns)
            {
                if(f.unit){f.unit.gameObject.SetActive(false);Destroy(f.unit.gameObject);}
                if(f.splash)Destroy(f.splash.gameObject);
            }
            returns.Clear();
        }
    }
}
