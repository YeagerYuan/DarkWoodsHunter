using UnityEngine;

namespace DarkWoods.Studio
{
    // Cancellation follows the same palm and magazine samples as the reload.
    // Only those nodes are borrowed. Live recoil, the slide and the right hand
    // still respond to the shot on its original gameplay tick.
    sealed class KV5Magazine
    {
        readonly Transform[] nodes;
        readonly Pose[] poses,home;
        readonly Vector3[] scales;
        float from,to,length,elapsed;

        // Move faster through the long, straight pull than around the grip.
        // Near the release and the catch the wrist describes a much longer
        // arc in the same number of authored frames.
        const float Pull=10f/87,Seat=Pull+46f/144;
        static float TimeAt(float f)=>f<=10?f/87:f<=56?Pull+(f-10)/144:Seat+(f-56)/97;
        static float FrameAt(float t)=>t<=Pull?t*87:t<=Seat?10+(t-Pull)*144:56+(t-Seat)*97;

        public KV5Magazine(KV2Rig rig)
        {
            nodes=System.Array.FindAll(rig.nodes,t=>t==rig.nodes[KV2Rig.Magazine] ||
                t.name.EndsWith("_l",System.StringComparison.Ordinal));
            poses=new Pose[nodes.Length];
            scales=new Vector3[nodes.Length];
            home=new Pose[nodes.Length];
            for(int i=0;i<nodes.Length;i++)
                home[i]=new Pose(nodes[i].localPosition,nodes[i].localRotation);
        }
        public void Clear()=>length=0;
        public float Remaining=>Mathf.Max(0,length-elapsed);

        // The coupled track owns these nodes until it reaches a seated grip.
        // A longer body crossfade must never reveal an old half-open magazine.
        public void PrepareBlend()
        {
            if(length<=0)return;
            for(int i=0;i<nodes.Length;i++)
                nodes[i].SetLocalPositionAndRotation(home[i].position,home[i].rotation);
        }

        public void Cancel(float frame,bool empty)
        {
            // Before the off-screen handoff, guide the old magazine back up.
            // Beyond it, finish seating the replacement. Skip an unstarted rack.
            float start=empty?227:104;
            float f=frame-start;
            if(f<7 || f>=69 || empty && f>=56)return;
            from=TimeAt(f);
            to=f<29?0:TimeAt(72);
            length=Mathf.Max(.065f,Mathf.Abs(to-from));
            elapsed=0;
        }

        // Sample before the destination action overwrites the rig.
        public void Capture(KV2Rig rig,float dt)
        {
            if(length<=0)return;
            elapsed=Mathf.Min(length,elapsed+dt);
            float u=elapsed/length;
            float f=FrameAt(Mathf.Lerp(from,to,Mathf.Lerp(u,Mathf.SmoothStep(0,1,u),.16f)));
            // Both reloads share the same pull, handoff and insertion.
            rig.Sample(0,104+f);
            for(int i=0;i<nodes.Length;i++)
            {
                nodes[i].GetLocalPositionAndRotation(out var p,out var q);
                poses[i]=new Pose(p,q);
                scales[i]=nodes[i].localScale;
            }
        }
        public void Restore()
        {
            if(length<=0)return;
            for(int i=0;i<nodes.Length;i++)
            {
                nodes[i].SetLocalPositionAndRotation(poses[i].position,poses[i].rotation);
                nodes[i].localScale=scales[i];
            }
            if(elapsed>=length)Clear();
        }
    }
}
