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
            rig.Sample(KV2Rig.Take.Poses,1);
            restGrip=support.localPosition;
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
