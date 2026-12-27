using UnityEngine;

namespace DarkWoods.Studio
{
    // The index must pass around the outside of the trigger guard. The three
    // joints are in gun space, so the grip stays fixed while moving.
    sealed class KV2Contact
    {
        struct Joint
        {
            public Vector3 position;
            public Quaternion rotation;
            public Joint(Transform t)=>t.GetLocalPositionAndRotation(out position,out rotation);
            public static Joint Lerp(Joint a,Joint b,float t)=>new Joint
            {
                position=Vector3.Lerp(a.position,b.position,t),
                rotation=Quaternion.Slerp(a.rotation,b.rotation,t)
            };
        }
        // Imported bones share the gun as their parent. Re-link the finger joints during
        // crossfades so a rotating palm cannot shrink halfway to the new pose.
        readonly struct Link
        {
            readonly Transform parent,child;
            readonly Vector3 offset;
            public Link(Transform a,Transform b)
            {
                parent=a;child=b;
                offset=Quaternion.Inverse(a.localRotation)*(b.localPosition-a.localPosition);
            }
            public void Align()=>child.localPosition=parent.localPosition+parent.localRotation*offset;
        }
        readonly Link[] supportDigits=new Link[19];
        public void AlignSupport()
        {
            foreach(var link in supportDigits)link.Align();
        }

        // The free hand needs to go under the fore-end even when the weapon is
        // already firing or reloading. Cache only the left arm from the guard take.
        readonly Transform[] left;
        readonly Joint[] returning;
        public void SampleReturn(KV2Rig rig,float frame)
        {
            rig.Sample(KV2Rig.Take.Guard,frame);
            for(int i=0;i<left.Length;i++)returning[i]=new Joint(left[i]);
        }

        public void BlendReturn(float weight)
        {
            for(int i=0;i<left.Length;i++)
            {
                Joint joint=Joint.Lerp(new Joint(left[i]),returning[i],weight);
                left[i].SetLocalPositionAndRotation(joint.position,joint.rotation);
            }
        }

        const int Steps=30;
        readonly Joint[,] path=new Joint[Steps+2,4];
        readonly Transform[] finger,upper;
        readonly Transform elbow,support;
        readonly Vector3 restGrip;
        public bool SupportReleased => (support.localPosition-restGrip).sqrMagnitude>.012f*.012f;
        float curl;

        public KV2Contact(KV2Rig rig)
        {
            var gun=rig.nodes[KV2Rig.Gun];
            elbow=gun.Find("lowerarm_r");
            support=gun.Find("hand_l");
            left=System.Array.FindAll(rig.nodes,t=>t.name.EndsWith("_l",System.StringComparison.Ordinal));
            returning=new Joint[left.Length];
            rig.Sample(KV2Rig.Take.Poses,1);
            restGrip=support.localPosition;
            int link=0;
            foreach(var digit in new[]{"thumb","index","middle","ring","pinky"})
            {
                var parent=support;
                for(int j=digit=="thumb"?1:0;j<=3;j++)
                {
                    var child=gun.Find(digit+(j==0?"_metacarpal_l":"_0"+j+"_l"));
                    supportDigits[link++]=new Link(parent,child);
                    parent=child;
                }
            }
            upper=new[]{gun.Find("upperarm_r"),gun.Find("upperarm_twist_01_r"),
                        gun.Find("upperarm_twist_02_r"),gun.Find("upperarm_twist_03_r")};
            finger=new[]{gun.Find("index_01_r"),gun.Find("index_02_r"),gun.Find("index_03_r"),rig.nodes[KV2Rig.Trigger]};
            for(int i=0;i<=Steps+1;i++)
            {
                if (i > Steps) rig.Sample(KV2Rig.Take.Poses,(int)KV2Rig.Anchor.Kick);
                for (int j=0;j<finger.Length;j++)
                {
                    int k=i*4+j;
                    path[i,j]=i>Steps ? new Joint(finger[j]) :
                        new Joint {position=rig.fingerPositions[k],rotation=rig.fingerRotations[k]};
                }
            }
        }

        public void Reset()=>curl=0;
        public void Trigger(float dt,float goal,float recoil)
        {
            curl=Mathf.MoveTowards(curl,goal,dt/(goal>curl?.04f:.095f));
            float frame=curl*Steps;
            int a=Mathf.Min(Steps-1,Mathf.FloorToInt(frame));
            for(int i=0;i<finger.Length;i++)
            {
                var joint=Joint.Lerp(path[a,i],path[a+1,i],frame-a);
                if(recoil>0 && curl>.99f)joint=Joint.Lerp(joint,path[Steps+1,i],recoil);
                finger[i].SetLocalPositionAndRotation(joint.position,joint.rotation);
            }
        }

        // An interrupted yaw can take a straight interpolation through the
        // buttplate. Push only the upper-arm helpers back along the stock,
        // keeping the wrist, forearm and trigger hand fixed.
        public void ClearStock()
        {
            Vector3 shoulder=upper[0].localPosition;
            float shift=0;
            const float radius=.044f;
            for(int i=0;i<=9;i++)
            {
                float u=i*.08f;
                var p=Vector3.Lerp(shoulder,elbow.localPosition,u);
                float y=p.y-Mathf.Clamp(p.y,-.006f,.078f);
                float z=Mathf.Max(0,Mathf.Abs(p.z)-.018f);
                float d=radius*radius-y*y-z*z;
                if(d<=0)continue;
                float need=.3275f+Mathf.Sqrt(d)-p.x;
                shift=Mathf.Max(shift,need);
            }
            if(shift>0)
                foreach(var t in upper)t.localPosition+=Vector3.right*Mathf.Min(.048f,shift);
        }
    }
}
