using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods.Studio
{
    // The three studio weapons share one mesh, one material and a name-based 06 bind table.
    public sealed class StudioArm06 : ScriptableObject
    {
        public Mesh mesh;
        public Material surface;
        public string[] boneNames;
        [System.Serializable] public struct Finger
        {
            public int child,parent;
            public Vector3 offset, marker;
            public Quaternion turn;
        }
        [System.Serializable] public struct Clearance
        {
            public int weapon;
            public float radius;
            public Vector3 palm;
            public Finger[] fingers;
        }
        public Clearance[] fits;

        internal static float SleeveTravel(Transform shoulder,Transform hand)
        {
            float distance=Vector3.Distance(shoulder.localPosition,hand.localPosition);
            return 100f*Mathf.Pow(Mathf.Clamp01((.437f-distance)/.202f),1.65f);
        }

        internal static Mount Attach(KV2Rig rig,int profile)
        {
            var asset=Resources.Load<StudioArm06>("StudioArm06");
            if(!asset || !asset.mesh || !asset.surface || asset.fits==null || asset.fits.Length==0)return null;
            Transform gun=rig.nodes[KV2Rig.Gun];
            var sources=new Transform[asset.boneNames.Length];
            for(int i=0;i<sources.Length;i++)
            {
                sources[i]=gun.Find(asset.boneNames[i]);
                if(!sources[i])return null;
            }
            return new Mount(asset,rig,sources,profile);
        }

        internal sealed class Mount
        {
            readonly StudioArm06 data;
            readonly SkinnedMeshRenderer armour;
            readonly Transform shoulder,hand;
            readonly Transform[] source, display;
            readonly int weapon;
            readonly Transform palm;
            readonly float[] weights;
            float stroke=-1;

            internal Mount(StudioArm06 asset,KV2Rig rig,Transform[] bones,int profile)
            {
                data=asset;
                source=bones;
                display=(Transform[])bones.Clone();
                var gun=rig.nodes[KV2Rig.Gun];
                shoulder=gun.Find("upperarm_l");
                hand=gun.Find("hand_l");
                weapon=profile;
                weights=new float[asset.fits.Length];

                // Fit only the displayed left hand. All animation tracks, transitions,
                // trigger, bolt, weapon and shield emitter keep their source transforms.
                var digits=asset.fits[0].fingers;
                int baseIndex=digits[0].parent;
                for(int k=-1;k<digits.Length;k++)
                {
                    int i=k<0?baseIndex:digits[k].child;
                    var node=new GameObject("LX06_"+bones[i].name).transform;
                    node.SetParent(gun,false);
                    node.SetLocalPositionAndRotation(bones[i].localPosition,bones[i].localRotation);
                    node.localScale=bones[i].localScale;
                    display[i]=node;
                }
                palm=display[baseIndex];
                foreach(var skin in rig.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var joints=skin.bones;
                    for(int i=0;i<joints.Length;i++)
                    {
                        int b=System.Array.IndexOf(bones,joints[i]);
                        if(b>=0 && display[b]!=bones[b])joints[i]=display[b];
                    }
                    skin.bones=joints;
                }

                var go=new GameObject("06 左臂外骨骼与右手半指手套"){layer=KV2Rig.ViewLayer};
                go.transform.SetParent(rig.transform,false);
                armour=go.AddComponent<SkinnedMeshRenderer>();
                armour.sharedMesh=asset.mesh;
                armour.sharedMaterial=asset.surface;
                armour.rootBone=rig.transform;
                armour.bones=display;
                armour.quality=SkinQuality.Bone4;
                armour.updateWhenOffscreen=true;
                armour.localBounds=new Bounds(new Vector3(0,-.18f,.33f),Vector3.one*2.8f);
                armour.shadowCastingMode=ShadowCastingMode.Off;
                armour.receiveShadows=false;
                armour.lightProbeUsage=LightProbeUsage.BlendProbes;
                armour.reflectionProbeUsage=ReflectionProbeUsage.Simple;
                armour.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                Follow();
            }

            public void Follow()
            {
                // Match the cuff's shoulder-to-wrist driver in the Blender master.
                float travel=SleeveTravel(shoulder,hand);
                if(Mathf.Abs(travel-stroke)>.01f)
                {
                    armour.SetBlendShapeWeight(0,travel);
                    stroke=travel;
                }

                // Use the unmodified fingertip locations in wrist space. Blending
                // overlapping profiles keeps transitions continuous at any playback rate.
                var inv=Quaternion.Inverse(hand.localRotation);
                float total=0,closest=0;
                Vector3 shift=default;
                for(int t=0;t<data.fits.Length;t++)
                {
                    var fit=data.fits[t];
                    weights[t]=0;
                    if(fit.weapon>=0 && fit.weapon!=weapon)continue;
                    float gap=0;
                    // Thumb has three phalanges. The other chains include a metacarpal.
                    for(int k=2;k<fit.fingers.Length;k+=4)
                    {
                        var j=fit.fingers[k];
                        var local=inv*(source[j.child].localPosition-hand.localPosition);
                        gap=Mathf.Max(gap,(local-j.marker).sqrMagnitude);
                    }
                    if(gap>=fit.radius*fit.radius)continue;
                    float w=1f-Mathf.SmoothStep(0,1,Mathf.Sqrt(gap)/fit.radius);
                    weights[t]=w;
                    total+=w;
                    closest=Mathf.Max(closest,w);
                    shift+=w*fit.palm;
                }
                palm.SetLocalPositionAndRotation(hand.localPosition+hand.localRotation*(shift/Mathf.Max(1,total)),hand.localRotation);
                palm.localScale=hand.localScale;
                var fingers=data.fits[0].fingers;
                for(int i=0;i<fingers.Length;i++)
                {
                    var key=fingers[i];
                    var from=source[key.child];
                    var to=display[key.child];
                    from.GetLocalPositionAndRotation(out Vector3 p,out Quaternion q);
                    if(total>0)
                    {
                        var parent=display[key.parent];
                        var joint=source[key.parent];
                        var offset=Quaternion.Inverse(joint.localRotation)*(p-joint.localPosition);
                        var turn=Quaternion.identity;
                        float sum=Mathf.Max(0,1-total);
                        for(int t=0;t<weights.Length;t++)
                        {
                            float w=weights[t];
                            if(w<=0)continue;
                            var pose=data.fits[t].fingers[i];
                            sum+=w;
                            offset=Vector3.Lerp(offset,pose.offset,w/sum);
                            turn=Quaternion.Slerp(turn,pose.turn,w/sum);
                        }
                        p=parent.localPosition+parent.localRotation*offset;
                        q*=turn;
                    }
                    to.SetLocalPositionAndRotation(p,q);
                    to.localScale=from.localScale;
                }
                if(closest<1)Fan(fingers,Mathf.Min(1,(1-closest)*1.6f));
            }

            // As a grip opens, rotate each rigid finger chain about its metacarpal.
            // The axis is perpendicular to that finger and the width of the palm.
            static readonly float[] openAngles={3.8f,1.3f,-.9f,-8.7f};
            void Fan(Finger[] fingers,float amount)
            {
                Vector3 across=palm.localRotation*Vector3.up;
                for(int i=0;i<4;i++)
                {
                    int first=3+i*4;
                    var pivot=display[fingers[first].child].localPosition;
                    var tip=display[fingers[first+3].child].localPosition;
                    var axis=Vector3.Cross(across,tip-pivot);
                    if(axis.sqrMagnitude<1e-8f)continue;
                    var turn=Quaternion.AngleAxis(amount*openAngles[i],axis);
                    for(int j=first;j<first+4;j++)
                    {
                        var bone=display[fingers[j].child];
                        bone.GetLocalPositionAndRotation(out Vector3 p,out Quaternion q);
                        bone.SetLocalPositionAndRotation(pivot+turn*(p-pivot),turn*q);
                    }
                }
            }
        }
    }
}
