using System;
using UnityEngine;

namespace DarkWoods.Studio
{
    // In the source, all bones are children of Gun. Preserve this space for a
    // closed grip, but interpolate an independent support arm in camera space.
    // This avoids swinging the loose hand through the barrel on interruptions.
    sealed class KV5Blend
    {
        readonly Transform gun,palm;
        readonly FingerPath index;
        readonly SupportPath support;
        readonly KV2Pose previous;
        readonly Transform[] left;
        readonly int hand;
        readonly Pose[] start,finish;
        readonly Link[] fingers;
        readonly Vector3 grip;
        Pose last,older;
        Vector3 velocity;
        Quaternion lead,startRotation;
        bool released,rebound;
        float lastDt,length;
        const float Horizon=.038f;
        readonly struct Link
        {
            readonly Transform a,b;
            readonly Vector3 offset;
            public Link(Transform a,Transform b)
            {
                this.a=a;
                this.b=b;
                offset=Quaternion.Inverse(a.localRotation)*(b.localPosition-a.localPosition);
            }
            public void Restore()=>b.localPosition=a.localPosition+a.localRotation*offset;
        }

        // A straight crossfade takes the fingertip through the trigger guard.
        // Follow the authored extraction path in both directions, but leave a
        // fully seated fingertip alone so it follows the live trigger.
        sealed class FingerPath
        {
            const int Last=8;
            readonly Transform[] joints=new Transform[3];
            readonly Quaternion[,] path=new Quaternion[Last+1,3];
            readonly float[] phase=new float[Last+1];
            float from,to;

            public FingerPath(KV2Rig rig,Transform gun)
            {
                for(int j=0;j<3;j++)joints[j]=gun.Find("index_0"+(1+j)+"_r");
                for(int k=0;k<=Last;k++)
                {
                    rig.Sample(0,343+k);
                    for(int j=0;j<3;j++)path[k,j]=joints[j].localRotation;
                }
                for(int k=0;k<=Last;k++)phase[k]=Progress(path[k,0],path[k,2]);
                rig.Sample(0,1);
            }

            float Progress(Quaternion first,Quaternion tip)
            {
                float a=Quaternion.Angle(first,path[0,0])+Quaternion.Angle(tip,path[0,2]);
                float b=Quaternion.Angle(first,path[Last,0])+Quaternion.Angle(tip,path[Last,2]);
                return a/Mathf.Max(.001f,a+b);
            }
            float Progress()=>Progress(joints[0].localRotation,joints[2].localRotation);
            public void Begin()=>from=Progress();
            public void Target()=>to=Progress();
            public void Apply(float t)
            {
                if(Mathf.Abs(to-from)<.022f || Mathf.Max(to,from)<.055f)return;
                float x=Mathf.Lerp(from,to,t);
                int k=1;
                while(k<Last && x>phase[k])k++;
                float u=Mathf.InverseLerp(phase[k-1],phase[k],x);
                for(int j=0;j<3;j++)joints[j].localRotation=Quaternion.Slerp(path[k-1,j],path[k,j],u);
            }
        }

        // Re-enter the grip from the front of the knuckles, not through
        // the magazine. The remap uses the actual wrist's distance from home,
        // so it still works if an ongoing blend is interrupted again.
        sealed class SupportPath
        {
            const int Last=10;
            readonly Transform[] hand;
            readonly Pose[,] path=new Pose[Last+1,20];
            readonly float[] distance=new float[Last+1];

            public SupportPath(KV2Rig rig,Transform palm)
            {
                hand=new Transform[20];
                System.Array.Copy(rig.nodes,System.Array.IndexOf(rig.nodes,palm),hand,0,hand.Length);
                for(int k=0;k<=Last;k++)
                {
                    rig.Sample(2,127-k);
                    for(int j=0;j<hand.Length;j++)path[k,j]=Read(hand[j]);
                    distance[k]=Vector3.Distance(path[k,0].position,path[0,0].position);
                }
                rig.Sample(0,1);
            }

            public void Guide()
            {
                float d=Vector3.Distance(hand[0].localPosition,path[0,0].position);
                if(d>=.147f)return;
                int k=1;
                while(k<Last && d>distance[k])k++;
                float u=Mathf.InverseLerp(distance[k-1],distance[k],d);
                float weight=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.147f,.074f,d));
                for(int j=0;j<hand.Length;j++)
                {
                    var a=path[k-1,j];
                    var b=path[k,j];
                    var joint=hand[j];
                    var q=Quaternion.Slerp(a.rotation,b.rotation,u);
                    joint.localRotation=Quaternion.Slerp(joint.localRotation,q,weight);
                    if(j==0)joint.localPosition=Vector3.Lerp(joint.localPosition,
                        Vector3.Lerp(a.position,b.position,u),weight);
                }
            }
        }

        public KV5Blend(KV2Rig rig)
        {
            gun=rig.nodes[0];
            palm=gun.Find("hand_l");
            grip=palm.localPosition;
            previous=new KV2Pose(rig);
            index=new FingerPath(rig,gun);
            support=new SupportPath(rig,palm);
            left=Array.FindAll(rig.nodes,t=>t.name.EndsWith("_l",StringComparison.Ordinal));
            hand=Array.IndexOf(left,palm);
            start=new Pose[left.Length];
            finish=new Pose[left.Length];
            fingers=new Link[38];
            int f=0;
            foreach(var side in new[]{"_l","_r"})
            foreach(var digit in new[]{"thumb","index","middle","ring","pinky"})
            {
                var parent=gun.Find("hand"+side);
                for(int i=digit=="thumb"?1:0;i<=3;i++)
                {
                    var child=gun.Find(digit+(i==0?"_metacarpal":"_0"+i)+side);
                    fingers[f++]=new Link(parent,child);
                    parent=child;
                }
            }
        }

        static Pose Read(Transform t)
        {
            t.GetLocalPositionAndRotation(out var p,out var q);
            return new Pose(p,q);
        }
        public bool InProgress(float elapsed)=>elapsed<length;
        public bool Loose=>(palm.localPosition-grip).sqrMagnitude>.009f*.009f;
        void Capture(Pose[] poses)
        {
            var root=Read(gun);
            for(int i=0;i<left.Length;i++)poses[i]=Read(left[i]).GetTransformedBy(root);
        }
        public void Reset()
        {
            older=last=Read(gun);
            lastDt=length=0;
        }

        public bool Rebounding(float elapsed)=>rebound && InProgress(elapsed);

        public void Begin(KV2Rig rig,float seconds,bool changeDirection)
        {
            rebound=changeDirection;
            previous.Save(rig);
            index.Begin();
            Capture(start);
            released=Loose;
            length=seconds;
            var from=Read(gun);
            velocity=Vector3.zero;
            lead=startRotation=from.rotation;
            if(lastDt<.0001f)return;
            velocity=Vector3.ClampMagnitude((last.position-older.position)/lastDt,1.2f);
            var delta=last.rotation*Quaternion.Inverse(older.rotation);
            lead=Quaternion.RotateTowards(from.rotation,
                Quaternion.SlerpUnclamped(Quaternion.identity,delta,Horizon/lastDt)*from.rotation,16);
        }

        public void Apply(KV2Rig rig,float seconds)
        {
            if(length<=0 || seconds>=length)return;
            bool free=released || Loose;
            if(free)Capture(finish);
            float u=seconds/length;
            float amount=u*u*(3-2*u);
            index.Target();
            previous.Apply(rig,1-amount);
            float coast=seconds*(1-u)*(1-u)*(1-u);
            // Reverse a partial step from its current velocity. Allow the grip
            // to travel a little further before changing direction.
            if(rebound)coast*=1+1.7f*u;
            var root=Read(gun);
            root.position+=velocity*coast;
            root.rotation=Quaternion.SlerpUnclamped(Quaternion.identity,lead*Quaternion.Inverse(startRotation),coast/Horizon)*root.rotation;
            gun.SetLocalPositionAndRotation(root.position,root.rotation);
            if(free)
            {
                var inv=Quaternion.Inverse(root.rotation);
                // The left hand passes below and outside the grip. Endpoints
                // stay on the authored keys even if the jump is very short.
                float reach=Mathf.Clamp01(Vector3.Distance(start[hand].position,finish[hand].position)/.24f);
                float contact=4*reach*amount*(1-amount);
                // Let the fingers clear the near side before the palm closes.
                var arc=(new Vector3(-.022f,-.01f,0)+root.rotation*new Vector3(-.034f,-.004f,.03f))*contact;
                for(int i=0;i<left.Length;i++)
                {
                    var p=Vector3.Lerp(start[i].position,finish[i].position,amount)+arc;
                    var q=Quaternion.Slerp(start[i].rotation,finish[i].rotation,amount);
                    left[i].SetLocalPositionAndRotation(inv*(p-root.position),inv*q);
                }
            }
            if(free && released)support.Guide();
            index.Apply(amount);
            foreach(var link in fingers)link.Restore();
        }

        public void Record(float dt)
        {
            if(dt<=0)return;
            older=last;
            last=Read(gun);
            lastDt=dt;
        }
    }
}
