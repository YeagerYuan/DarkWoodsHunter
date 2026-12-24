using UnityEngine;

namespace DarkWoods.Studio
{
    // Transitions preserve the incoming velocity of the gun. Hand paths stay in gun space.
    sealed class KV2AirMotion
    {
        readonly KV2Rig rig;
        readonly KV2Pose carry;
        readonly KV2Pose[] anchor;
        float rise,carryAmount;
        public bool Carried => carryAmount>.45f;
        Response lift,impact;
        Pose last,older,entry;
        const float LeadTime=.04f;
        float step,timeIn,continuity;
        Vector3 incoming;
        Quaternion lead;

        // A damped sinusoid plus a faster decay. Each impulse starts at zero
        // displacement and zero velocity.
        struct Response
        {
            const float Drag=13, Frequency=17, Return=31;
            float cosine,sine,tail;
            public void Hit(float force)
            {
                float amplitude=2.648f*force;
                cosine-=amplitude;
                sine+=(Return-Drag)/Frequency*amplitude;
                tail+=amplitude;
            }
            public float Tick(float dt)
            {
                float c=Mathf.Cos(Frequency*dt),s=Mathf.Sin(Frequency*dt),decay=Mathf.Exp(-Drag*dt);
                float next=decay*(c*cosine+s*sine);
                sine=decay*(c*sine-s*cosine);
                cosine=next;
                tail*=Mathf.Exp(-Return*dt);
                return cosine+tail;
            }
        }
        public KV2AirMotion(KV2Rig model,KV2Pose[] poses)
        {
            rig=model;anchor=poses;
            rig.Sample(KV2Rig.Take.Run,43);
            carry=new KV2Pose(rig);
        }

        Pose Gun()
        {
            rig.nodes[KV2Rig.Gun].GetLocalPositionAndRotation(out var p,out var r);
            return new Pose(p,r);
        }
        public void Reset()
        {
            lift=impact=default;
            step=continuity=carryAmount=rise=timeIn=0;
            older=last=Gun();
        }
        public void Jump() => lift.Hit(1);
        public void Land(float weight) => impact.Hit(weight);
        public void Advance(float vertical,float jumpSpeed,float dt)
        {
            float target=Mathf.Clamp(vertical/Mathf.Max(1,jumpSpeed),-1,1);
            rise=Mathf.Lerp(rise,target,1-Mathf.Exp(-dt*12));
        }
        public void BeginFlight(bool fromCarry)
        {
            // Local X runs from 188 mm at ready to below 66 mm in a full
            // cross-body carry. Preserve partial lifts interrupted by a jump.
            carryAmount=fromCarry?Mathf.SmoothStep(0,1,Mathf.InverseLerp(.188f,.066f,last.position.x)):0;
        }
        public void Flight()
        {
            anchor[1].Apply(rig);
            anchor[(int)KV2Rig.Anchor.Flight].Apply(rig,.70f+.20f*rise);
            carry.Apply(rig,carryAmount*(.63f+.15f*rise*rise));
        }
        public void BeginArc(float seconds)
        {
            continuity=seconds;
            timeIn=0;
            if(seconds<=0)return;
            entry=last;
            float dt=Mathf.Max(step,.001f);
            incoming=Vector3.ClampMagnitude((last.position-older.position)/dt,1.20f);
            float change=Quaternion.Angle(older.rotation,last.rotation);
            float limit=change>.001f?Mathf.Min(1,260*dt/change):0;
            lead=Quaternion.SlerpUnclamped(last.rotation,older.rotation,-limit/dt*LeadTime);
        }
        public void FinishArc(float dt,Pose target)
        {
            // Blend the destination as it moves. The extra term preserves
            // incoming velocity and vanishes with zero slope at the join.
            if(continuity>0)
            {
                timeIn+=dt;
                float u=Mathf.Clamp01(timeIn/continuity);
                float lag=1-u;
                float travel=timeIn*lag*lag*lag;
                float weight=u*u*(3-2*u);
                Vector3 p=Vector3.Lerp(entry.position,target.position,weight)+incoming*travel;
                var q=Quaternion.SlerpUnclamped(entry.rotation,lead,travel/LeadTime);
                rig.nodes[KV2Rig.Gun].SetLocalPositionAndRotation(p,Quaternion.Slerp(q,target.rotation,weight));
                if(u>=1)continuity=0;
            }
            older=last;
            last=Gun();
            step=dt;
        }
        public void Inertia(float dt,ref Vector3 offset,ref Vector3 angles)
        {
            float push=lift.Tick(dt);
            float shock=impact.Tick(dt);
            offset+=new Vector3(0,-.016f*push-.020f*shock,-.011f*push-.008f*shock);
            angles+=new Vector3(push+1.1f*shock,0,-1.65f*push+.8f*shock);
        }
    }
}
