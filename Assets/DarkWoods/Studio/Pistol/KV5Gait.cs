using System;
using System.IO;
using UnityEngine;
using static DarkWoods.Studio.KV5Motion;
using Motion = DarkWoods.Studio.KV5Motion.Motion;

namespace DarkWoods.Studio
{
    // Only the studio KV5 creates this layer. The desktop tool writes a private
    // per-user file. Hunter, the aim ray and all gameplay timings are unchanged.
    sealed class KV5Gait
    {
        const int Carry=0, Upright=1, Walk=2, Rush=3, Crouch=4;
        static readonly string[] Names={"carry","upright","walk","rush","crouch"};
        static readonly float[] Limit={175,150,185,65,78,110};
        static readonly float[] BeatLimit={65,60,65,28,32,44};

        [Serializable]
        sealed class Track
        {
            public string id=null;
            public float[] pose=null, beats=null;
            public float move=100,angle=100,tempo=100;

            static bool Inside(float x,float min,float max)=>x>=min && x<=max;
            public bool Valid(int index)
            {
                if(id!=Names[index] || pose?.Length!=6 || beats?.Length!=24 ||
                   !Inside(move,0,180) || !Inside(angle,0,180) || !Inside(tempo,50,160))return false;
                for(int j=0;j<6;j++)if(!Inside(pose[j],-Limit[j],Limit[j]))return false;
                for(int j=0;j<24;j++)if(!Inside(beats[j],-BeatLimit[j%6],BeatLimit[j%6]))return false;
                return true;
            }
            // Periodic Catmull-Rom interpolation, matching the four handles on the timeline.
            public float Channel(float phase,int j)
            {
                float f=phase*4;
                int k=(int)f;
                float u=f-k;
                float a=beats[((k+3)&3)*6+j], b=beats[(k&3)*6+j];
                float c=beats[((k+1)&3)*6+j], d=beats[((k+2)&3)*6+j];
                return Mathf.Clamp(pose[j]+.5f*(2*b+u*(c-a+u*(2*a-5*b+4*c-d+u*(3*(b-c)+d-a)))),-Limit[j],Limit[j]);
            }
        }

        [Serializable]
        sealed class Profile
        {
            public string format=null,name=null;
            public Track[] tracks=null;

            // V1's "恢复摄影棚默认步态" writes a named, all-zero preset rather
            // than deleting the file. Explicit zero-valued edits keep working.
            public bool StudioReset=>name=="原始步态" && Array.TrueForAll(tracks,t=>
                t.move==100 && t.angle==100 && t.tempo==100 &&
                Array.TrueForAll(t.pose,x=>x==0) && Array.TrueForAll(t.beats,x=>x==0));
            public bool Valid()
            {
                if(format!="DWH.KV5.Gait.1" || tracks?.Length!=Names.Length)return false;
                for(int j=0;j<tracks.Length;j++)if(tracks[j]==null || !tracks[j].Valid(j))return false;
                return true;
            }
        }

        static string Home=>Environment.GetFolderPath(Environment.SpecialFolder.Personal);
        static string App=>Path.Combine(Home,"Applications","KV5 步态调节器.app");
        internal static bool Installed=>Application.platform is RuntimePlatform.OSXEditor or RuntimePlatform.OSXPlayer
            && Directory.Exists(App);
        internal static void Launch()
        {
            if(Installed)Application.OpenURL(new Uri(App).AbsoluteUri);
        }

        readonly Transform gun;
        readonly Transform[] left;
        readonly Pose[] means=new Pose[5],first=new Pose[5];
        readonly string file;
        Profile current,previous;
        DateTime stamp;
        float untilCheck,transition;
        const int FadeSwing=14; // last full oscillation in the authored release
        readonly Pose[] original=new Pose[Period];
        readonly Quaternion baked;

        internal KV5Gait(KV2Rig rig,KV2Pose rest,string path=null)
        {
            file=path ?? Path.Combine(Home,"Library","Application Support","KV5GaitEditor","摄影棚.json");
            gun=rig.nodes[KV2Rig.Gun];
            left=Array.FindAll(rig.nodes,t=>t.name.EndsWith("_l",StringComparison.Ordinal));
            // Measure the centre from these clips. There are no copied anchor
            // coordinates to update after re-importing the pistol.
            Measure(Carry,0,354,Period);
            Measure(Upright,1,125,30);
            Measure(Walk,1,46,48);
            Measure(Crouch,1,46,48);
            means[Rush]=means[Carry];
            first[Rush]=first[Carry];
            // The editor saves absolute offsets on the original 36 beats. Read
            // the baked rotation from the new clip instead of adding it twice.
            for(int i=0;i<original.Length;i++)
            {
                rig.Sample(0,354+i);
                original[i]=new Pose(gun.localPosition,gun.localRotation);
            }
            rig.Sample(1,StrideLoop);
            baked=gun.localRotation*Quaternion.Inverse(first[Carry].rotation);
            rest.Apply(rig);
            Read();
            transition=1;
            void Measure(int index,int clip,int frame,int count)
            {
                Vector3 sum=Vector3.zero;
                Vector4 rotations=Vector4.zero;
                for(int j=0;j<4;j++)
                {
                    rig.Sample(clip,frame+j*count*.25f);
                    if(index==Crouch)rest.Apply(rig,.41f);
                    gun.GetLocalPositionAndRotation(out var p,out var q);
                    if(j==0)first[index]=new Pose(p,q);
                    sum+=p;
                    rotations+=new Vector4(q.x,q.y,q.z,q.w)*Mathf.Sign(Quaternion.Dot(first[index].rotation,q));
                }
                var r=rotations.normalized;
                means[index]=new Pose(sum*.25f,new Quaternion(r.x,r.y,r.z,r.w));
            }
        }

        void Read()
        {
            try
            {
                var info=new FileInfo(file);
                bool present=info.Exists;
                var date=present?info.LastWriteTimeUtc:default;
                if(date==stamp)return;
                Profile next=null;
                if(present)
                {
                    if(info.Length>65536)return;
                    next=JsonUtility.FromJson<Profile>(File.ReadAllText(file));
                    if(next==null || !next.Valid())return;
                    if(next.StudioReset)next=null;
                }
                stamp=date;
                previous=current;
                current=next;
                transition=0;
            }
            catch(Exception e) when(e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // An interrupted write must leave the last good profile active.
            }
        }

        static float Ease(float x)=>Mathf.SmoothStep(0,1,Mathf.Clamp01(x));
        static float Speed(Profile profile,int id)=>profile==null ? 1 : profile.tracks[id].tempo*.01f;
        float Rate(int id)=>Mathf.Lerp(Speed(previous,id),Speed(current,id),Ease(transition));
        public float Advance(float dt,Motion state,float frame,float crouch)
        {
            untilCheck-=dt;
            if(untilCheck<=0){untilCheck=.55f;Read();}
            transition=Mathf.Min(1,transition+dt/.22f);
            if(transition>=1)previous=null;
            if(current==null && previous==null)return 1;
            return state switch
            {
                Motion.Step=>Mathf.Lerp(Rate(Walk),Rate(Crouch),crouch),
                Motion.Stride when frame>=StrideLoop=>Rate(Carry),
                Motion.Run when frame>=354=>Rate(Rush),
                Motion.Sprint when frame>=125=>Rate(Upright),
                _=>1
            };
        }

        static Pose Mix(Pose a,Pose b,float t)=>new Pose(Vector3.Lerp(a.position,b.position,t),
            Quaternion.Slerp(a.rotation,b.rotation,t));

        Pose Offset(Profile profile,int id,float phase,Pose sample)
        {
            if(profile==null)return id==Carry?new Pose(Vector3.zero,baked):Pose.identity;
            var a=profile.tracks[id];
            var center=means[id];
            var move=new Vector3(a.Channel(phase,0),a.Channel(phase,1),a.Channel(phase,2))*.001f;
            var turn=Quaternion.Euler(-a.Channel(phase,3),a.Channel(phase,4),-a.Channel(phase,5));
            move+=(sample.position-center.position)*(a.move*.01f-1);
            var swing=sample.rotation*Quaternion.Inverse(center.rotation);
            turn*=Quaternion.SlerpUnclamped(Quaternion.identity,swing,a.angle*.01f-1);
            return new Pose(move,turn);
        }

        Pose Beat(float phase)
        {
            float f=Mathf.Repeat(phase,Period);
            int k=(int)f;
            return Mix(original[k%Period],original[(k+1)%Period],f-k);
        }

        public float AngleToStride(Quaternion from,float beat)
        {
            var source=Beat(beat);
            var turn=Offset(current,Carry,beat/Period,source).rotation;
            return Quaternion.Angle(from,turn*source.rotation);
        }

        void Stride(float frame,float stopPhase,bool stopping)
        {
            if(!stopping && current==null && previous==null)return;
            float f=frame-StepOut;
            float beat=stopping?stopPhase:Mathf.Max(0,frame-StrideLoop);
            var source=Beat(beat);
            gun.GetLocalPositionAndRotation(out var p,out var q);
            if(stopping && f<FadeSwing)
            {
                // The authored release is from beat zero. Carry the difference
                // to the actual footfall until the second half of the release.
                var reference=Beat(f*StrideRate);
                float t=1-Ease(f/FadeSwing);
                p+=(source.position-reference.position)*t;
                var turn=baked*source.rotation*Quaternion.Inverse(baked*reference.rotation);
                q=Quaternion.Slerp(Quaternion.identity,turn,t)*q;
            }
            if(current!=null || previous!=null)
            {
                float phase=Mathf.Repeat(beat,Period)/Period;
                float weight=stopping ? 1-Ease(f/(Settled-StepOut)) : Ease((frame-StepIn)/(StrideLoop-StepIn));
                var delta=Offset(current,Carry,phase,source);
                if(transition<1)delta=Mix(Offset(previous,Carry,phase,source),delta,Ease(transition));
                p+=delta.position*weight;
                q=Quaternion.Slerp(Quaternion.identity,delta.rotation*Quaternion.Inverse(baked),weight)*q;
            }
            gun.SetLocalPositionAndRotation(p,q);
        }

        // Apply before the existing interruption blend captures the target.
        // Only closed loops change cadence. Their lead-in and release keep
        // the authored timings and carry the same correction at their seam.
        public void Apply(Motion state,float frame,bool sprint,float crouch,float stopPhase)
        {
            if(state==Motion.Stride || state==Motion.Settle)
            {
                Stride(frame,stopPhase,state==Motion.Settle);
                return;
            }
            if(current==null && previous==null && state!=Motion.SlideToRun)return;
            int id;
            float phase=0,weight=1;
            switch(state)
            {
                case Motion.Step:id=Walk;phase=(frame-46)/48;break;
                case Motion.Run:
                    id=Rush;phase=Mathf.Max(0,(frame-354)/36);weight=Ease((frame-343)/11);break;
                case Motion.SlideToRun:id=sprint?Rush:Carry;weight=Ease((frame-239)/18);break;
                case Motion.StopRun:id=Rush;weight=1-Ease((frame-462)/14);break;
                case Motion.Sprint:
                    id=Upright;phase=Mathf.Max(0,(frame-125)/30);weight=Ease((frame-103)/22);break;
                case Motion.Regrip:
                    id=Upright;weight=frame<125 ? Ease((frame-103)/22) : 1-Ease((frame-185)/24);break;
                default:return;
            }
            if(weight<=0)return;
            gun.GetLocalPositionAndRotation(out var p,out var q);
            Pose Correction(Profile profile)
            {
                if(id==Walk)
                {
                    var h=Mix(means[Walk],means[Crouch],crouch);
                    var walk=new Pose(p-h.position+means[Walk].position,q*Quaternion.Inverse(h.rotation)*means[Walk].rotation);
                    var low=new Pose(p-h.position+means[Crouch].position,q*Quaternion.Inverse(h.rotation)*means[Crouch].rotation);
                    return Mix(Offset(profile,Walk,phase,walk),Offset(profile,Crouch,phase,low),crouch);
                }
                return Offset(profile,id,phase,weight<1?first[id]:new Pose(p,q));
            }
            var delta=Correction(current);
            if(transition<1)delta=Mix(Correction(previous),delta,Ease(transition));
            if(weight<1)delta=Mix(Pose.identity,delta,weight);
            var rotation=delta.rotation*q;
            gun.SetLocalPositionAndRotation(p+delta.position,rotation);
            if(id!=Upright)return;
            // The loose arm swings independently. Keep it in camera space
            // until it comes back to rejoin the grip.
            float free=frame<125 ? Ease((frame-106)/8) : 1-Ease((frame-194)/10);
            if(free<=0)return;
            var inv=Quaternion.Inverse(rotation);
            var counter=inv*q;
            foreach(var node in left)
            {
                node.GetLocalPositionAndRotation(out var local,out var turn);
                node.SetLocalPositionAndRotation(Vector3.Lerp(local,counter*local-inv*delta.position,free),
                    Quaternion.Slerp(turn,counter*turn,free));
            }
        }
    }
}
