using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public sealed partial class Leviathan
    {
        // 甲板 X 正向为外海，Z 轴沿船长。落点和独眼使用同一个进度，行程分别可调。
        bool Sweeping => !PortDeck && C.跃起扫射;
        bool Crossing => Sweeping && C.跨船跃击;
        float whaleLane, leap, sweepDirection, routeTime;
        Vector3 DeckFocus=>transform.TransformPoint(0,.08f,lane);
        static readonly Vector3 Pupil=new(-1.124f,.039f,-.247f);
        // 破盾后从当前弧线进度继续，剩余行程占满整个核心暴露时间。
        float exposedFrom;
        float SinkProgress=>Mathf.Clamp01(1-left/C.下潜时间);
        float RiseProgress=>Mathf.Clamp01(1-left/C.上浮时间);
        float Depth=>Crossing ? 配置.核心高度+Mathf.Max(1,配置.鲸体倍率)*29+6 : diveDepth;
        Quaternion diveAngle;
        Transform landing;
        readonly List<Monster> hatchlings=new();
        readonly List<EnemyBolt> hatchShots=new();

        void PrepareRoute()
        {
            side=1;
            leap=routeTime=0;
            if(!Sweeping)
            {
                whaleLane=lane=Random.Range(-C.预警线最大纵向偏移,C.预警线最大纵向偏移);
                return;
            }
            sweepDirection=Random.value<.5f?-1:1;
            SampleSweep(0);
        }

        void SampleSweep(float t)
        {
            routeTime=t;
            float along=sweepDirection*(2*t-1);
            lane=along*C.扫射半程;
            if(Crossing)
            {
                // 起落各留一小段平滑加速，避免从竖直上浮瞬间切到横移。
                const float ramp=.12f;
                float x=t<ramp ? .5f*t*t/ramp :
                    t>1-ramp ? 1-ramp-.5f*(1-t)*(1-t)/ramp : t-ramp*.5f;
                side=sweepDirection*(1-2*x/(1-ramp));
                whaleLane=lane+C.跨船纵向偏移;
            }
            else whaleLane=along*C.鲸体游动半程;
            leap=4*t*(1-t)*C.跃起高度;
        }

        void MoveSweep(float progress)
        {
            SampleSweep(progress);
            whale.position=Head;
            if(!Crossing)
            {
                float bank=Mathf.Sin(progress*Mathf.PI)*sweepDirection;
                float pitch=Mathf.Sin(2*progress*Mathf.PI)*Mathf.Clamp(C.跃起高度*.4f,0,8);
                whale.localRotation=Quaternion.Euler(pitch,90+bank*9,bank*6);
            }
            AlignBody((1+4*progress)/6);
            // 中线为连续主甲板，避开用敌人或玩家碰撞体作为光阵支点。
            if(landing)landing.localPosition=new Vector3(0,.095f,lane);
        }

        // 02L 的光轴相对鲸头有外倾角。每次采样脊椎后按真实镜组校准，
        // 用船长轴确定绕光轴的滚转，正上方也不会发生 LookRotation 翻面。
        void OrientCrossing(Transform model)
        {
            var toDeck=DeckFocus-whale.position;
            toDeck.y=Mathf.Min(0,toDeck.y);
            var bow=Vector3.Cross(toDeck,transform.forward)*sweepDirection;
            var axis=body.Lens.TransformVector(Pupil);
            var nose=body.Lens.TransformVector(Vector3.back);
            var localView=Quaternion.Inverse(model.rotation)*Quaternion.LookRotation(axis,nose);
            whale.rotation=Quaternion.LookRotation(-toDeck,bow);
            model.rotation=Quaternion.LookRotation(toDeck,bow)*Quaternion.Inverse(localView);
        }

        void Rise()
        {
            if(left<.00001f)left=0;
            float t=RiseProgress;
            // 匹配跃起抛物线的初速度，消除水面附近的刹停。
            float exitSpeed=Sweeping ? 4*C.跃起高度/C.激光持续 : 0;
            float tangent=Mathf.Min(Depth*2,exitSpeed*C.上浮时间);
            float below=Mathf.SmoothStep(Depth,0,t)+t*t*(1-t)*tangent;
            whale.position=Head-Vector3.up*below;
            if(State==Stage.上浮 && Shield>0 && left<=C.激光预警+.00001f)Warn();
            if(left>0)return;
            AlignBody(Sweeping?1f/6:.48f);
            if(Shield<=0){ExposeCore();return;}
            nextHit=0;
            Enter(Stage.激光,C.激光持续);
            TickLaser(0);
        }

        void ExposeCore()
        {
            exposedFrom=routeTime;
            if(!PortDeck)shell.SetActive(false);
            RecallHatchlings();
            StopBeam();
            Enter(Stage.僵直,C.破盾僵直);
        }

        void Descend()
        {
            if(Crossing && left>C.下潜时间)
            {
                MoveSweep(Mathf.Clamp01(1-(left-C.下潜时间)/C.激光持续));
                return;
            }
            if(Crossing)SampleSweep(1);
            float t=SinkProgress;
            float descent=Mathf.SmoothStep(0,1,t);
            float tangent=Crossing ? Mathf.Min(Depth*2,4*C.跃起高度*C.下潜时间/C.激光持续) : 0;
            whale.position=Head-Vector3.up*((Depth+leap)*descent+t*(1-t)*(1-t)*tangent);
            if(Sweeping && !Crossing)whale.localRotation=Quaternion.Slerp(diveAngle,Quaternion.Euler(0,90,0),descent);
        }

        void WarnSweep()
        {
            stripe=new GameObject("跃起扫射 · 航迹");
            stripe.transform.SetParent(transform,false);
            landing=new GameObject("接光圆阵").transform;
            landing.SetParent(stripe.transform,false);
            landing.localPosition=new Vector3(0,.095f,lane);
            float r=C.落点半径;
            DeckPaint.Stamp(landing,DeckPaint.Pattern.Receive,Vector3.zero,r,r,Blue);
            // 箭头留在甲板上，圆阵随光束移动。
            var forward=Vector3.forward*sweepDirection;
            float step=Mathf.Clamp(C.扫射半程*.6f,.5f,2);
            int count=Mathf.Max(1,Mathf.FloorToInt(2*C.扫射半程/step));
            for(int i=1;i<=count;i++)
            {
                float distance=2*C.扫射半程*i/count;
                if(distance<r+.2f && i<count)continue;
                var tip=landing.localPosition+forward*distance;
                var tail=tip-forward*(step*.48f);
                DeckPaint.Stamp(stripe.transform,DeckPaint.Pattern.Chevron,(tip+tail)*.5f,.78f,step*.3f,Blue,sweepDirection>0?0:180,i);
            }
        }

        void Hatch(Vector3 surface)
        {
            var type=C.孵化怪物;
            if(!Phase.CanSummon(type))return;
            var spawn=surface;
            if(!type.飞行蝠鲼)
            {
                // 非飞行原型按浮标所在侧投到甲板，避免从水下坠落。
                var p=transform.InverseTransformPoint(surface);
                p.x=Mathf.Sign(p.x)*11;
                p.z=Mathf.Clamp(p.z,-21,21);
                p.y=DeckTop(p.x,p.z)+(type.种类 is Family.工蜂 or Family.射击敌人 ? .7f:.04f);
                spawn=transform.TransformPoint(p);
            }
            var unit=Player.arena.Spawn(type,spawn);
            if(!unit)return;
            var forward=Vector3.ProjectOnPlane(Player.transform.position-spawn,Vector3.up);
            if(forward.sqrMagnitude>.001f)unit.transform.rotation=Quaternion.LookRotation(forward);
            unit.hatchOwner=this;
            hatchlings.Add(unit);
            CombatVfx.Burst(surface,Blue,10);
        }

        internal void TrackHatchShot(EnemyBolt shot)
        {
            if(hatchShots.Count>=64)hatchShots.RemoveAll(b=>!b);
            hatchShots.Add(shot);
        }

        void ClearHatchlings()
        {
            foreach(var unit in hatchlings)
                if(unit){unit.gameObject.SetActive(false);Destroy(unit.gameObject);}
            hatchlings.Clear();
            ClearReturns();
            ClearHatchShots();
        }

        void ClearHatchShots()
        {
            foreach(var bolt in hatchShots)
                if(bolt){bolt.gameObject.SetActive(false);Destroy(bolt.gameObject);}
            hatchShots.Clear();
        }
    }
}
