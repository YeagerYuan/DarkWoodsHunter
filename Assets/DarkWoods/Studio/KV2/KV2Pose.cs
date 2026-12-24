using UnityEngine;

namespace DarkWoods.Studio
{
    // One reusable snapshot. A transition always starts from the pose the user
    // actually saw, including any partial blend that was interrupted.
    sealed class KV2Pose
    {
        readonly Vector3[] position,scale;
        readonly Quaternion[] rotation;

        public KV2Pose(KV2Rig rig)
        {
            int n=rig.nodes.Length;
            position=new Vector3[n];
            rotation=new Quaternion[n];
            scale=new Vector3[n];
            Save(rig);
        }

        public void Save(KV2Rig rig)
        {
            var nodes=rig.nodes;
            for(int i=0;i<nodes.Length;i++)
            {
                nodes[i].GetLocalPositionAndRotation(out position[i],out rotation[i]);
                scale[i]=nodes[i].localScale;
            }
        }

        public void Apply(KV2Rig rig,float amount=1f)
        {
            if(amount<=0)return;
            var nodes=rig.nodes;
            for(int i=0;i<nodes.Length;i++)
            {
                var t=nodes[i];
                if(amount>=1)
                {
                    t.SetLocalPositionAndRotation(position[i],rotation[i]);
                    t.localScale=scale[i];
                }
                else
                {
                    t.GetLocalPositionAndRotation(out var p,out var q);
                    t.SetLocalPositionAndRotation(Vector3.LerpUnclamped(p,position[i],amount),
                        Quaternion.SlerpUnclamped(q,rotation[i],amount));
                    t.localScale=Vector3.LerpUnclamped(t.localScale,scale[i],amount);
                }
            }
        }
    }
}
