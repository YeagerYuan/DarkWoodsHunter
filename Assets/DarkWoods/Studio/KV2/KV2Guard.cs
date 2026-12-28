using System;
using UnityEngine;
using Object=UnityEngine.Object;

namespace DarkWoods.Studio
{
    // All meshes use the 55° foreground layer. The palm sets the outward side
    // and the elbow locks the straps to the forearm as the hand rotates.
    sealed class KV2Guard
    {
        readonly KV2Rig data;
        readonly StudioArm06.Mount outfit;
        readonly Transform eye,cuff,wrist,elbow;
        readonly Transform[] joints=new Transform[20], visible=new Transform[20];
        readonly Vector4[] points=new Vector4[20];
        static readonly float[] tip={.024f,.023f,.024f,.022f,.018f};
        readonly Mesh shell;
        readonly GameObject surface;
        internal static readonly int RedChannel=Shader.PropertyToID("_StudioRed");
        static readonly int Source=Shader.PropertyToID("_GuardSource"),Local=Shader.PropertyToID("_GLocal"),
            Joints=Shader.PropertyToID("_JointsL"),
            Phase=Shader.PropertyToID("_GuardPhase");

        internal static GameObject Place(Transform parent,Mesh mesh,Material material)
        {
            var go=new GameObject(mesh.name,typeof(MeshFilter),typeof(MeshRenderer));
            go.layer=KV2Rig.ViewLayer;
            go.transform.SetParent(parent,false);
            go.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.motionVectorGenerationMode=UnityEngine.MotionVectorGenerationMode.ForceNoMotion;
            return go;
        }

        public Transform DisplayJoint(string name)
        {
            var gun=data.nodes[KV2Rig.Gun];
            return outfit==null?gun.Find(name):gun.Find("LX06_"+name);
        }

        public KV2Guard(KV2Rig rig,int profile)
        {
            data=rig;
            eye=rig.transform.parent;
            var gun=rig.nodes[KV2Rig.Gun];
            wrist=gun.Find("hand_l");
            elbow=gun.Find("lowerarm_l");
            Measure(gun);
            outfit=StudioArm06.Attach(rig,profile);
            string[] fingers={"thumb","index","middle","ring","pinky"};
            for(int k=0;k<5;k++)
                for(int j=0;j<4;j++)
                {
                    string name=fingers[k]+"_0"+Math.Min(j+1,3)+"_l";
                    joints[k*4+j]=gun.Find(name);
                    visible[k*4+j]=DisplayJoint(name);
                }
            cuff=new GameObject("左臂护盾发生器").transform;
            cuff.SetParent(rig.transform,false);
            if(outfit==null)
            {
                Debug.LogWarning("06 左手外甲未能载入，沿用原护盾腕带。",rig);
                for(int i=0;i<data.plates.Length;i++)
                    Place(cuff,data.plates[i],data.plateMaterials[i]);
            }
            shell=BuildCanopy();
            surface=Place(eye,shell,rig.fieldMaterial);
            surface.SetActive(false);
        }

        // A patch of a sphere inside the near camera, beyond the KV2 muzzle.
        // Use angular limits rather than a quad sized for a single monitor.
        internal static Mesh BuildCanopy()
        {
            const int columns=72,rows=36,stride=columns+1;
            var pos=new Vector3[stride*(rows+1)];
            var indices=new int[columns*rows*6];
            int k=0;
            for(int y=0;y<=rows;y++)
            for(int x=0;x<=columns;x++)
            {
                float yaw=Mathf.Lerp(-82,82,(float)x/columns)*Mathf.Deg2Rad;
                float pitch=Mathf.Lerp(-36,36,(float)y/rows)*Mathf.Deg2Rad;
                int a=y*stride+x;
                pos[a]=1.42f*new Vector3(Mathf.Sin(yaw)*Mathf.Cos(pitch),
                    Mathf.Sin(pitch),Mathf.Cos(yaw)*Mathf.Cos(pitch));
                if(x==columns || y==rows)continue;
                indices[k++]=a; indices[k++]=a+stride; indices[k++]=a+1;
                indices[k++]=a+1; indices[k++]=a+stride; indices[k++]=a+stride+1;
            }
            return new Mesh{name="能量盾",vertices=pos,triangles=indices};
        }

        // Blender samples are rigid. Linear interpolation in local gun space
        // shortens the forearm during a wide swing. Rebuild the twist chain
        // from the wrist outward, preserving the hand pose and its axial roll.
        readonly Transform[] lower=new Transform[8],upper=new Transform[4];
        readonly float[] lengths=new float[8],fractions=new float[4];
        void Measure(Transform gun)
        {
            lower[0]=elbow;
            upper[0]=gun.Find("upperarm_l");
            for(int i=1;i<lower.Length;i++)lower[i]=gun.Find("lowerarm_twist_0"+i+"_l");
            for(int i=1;i<upper.Length;i++)upper[i]=gun.Find("upperarm_twist_0"+i+"_l");
            for(int i=0;i<lower.Length;i++)
                lengths[i]=Vector3.Distance(wrist.localPosition,lower[i].localPosition);
            var shoulder=upper[0].localPosition;
            float length=Vector3.Distance(shoulder,elbow.localPosition);
            for(int i=1;i<upper.Length;i++)
                fractions[i]=Vector3.Distance(shoulder,upper[i].localPosition)/length;
        }

        public void AlignForearm()
        {
            Vector3 hand=wrist.localPosition;
            Vector3 axis=hand-elbow.localPosition;
            if(Mathf.Abs(axis.magnitude-lengths[0])<.00002f)return;
            axis.Normalize();
            for(int i=0;i<lower.Length;i++)
            {
                var q=lower[i].localRotation;
                lower[i].SetLocalPositionAndRotation(hand-lengths[i]*axis,
                    Quaternion.FromToRotation(q*Vector3.forward,axis)*q);
            }
            Vector3 shoulder=upper[0].localPosition;
            Vector3 direction=elbow.localPosition-shoulder;
            for(int i=0;i<upper.Length;i++)
            {
                var q=upper[i].localRotation;
                upper[i].SetLocalPositionAndRotation(shoulder+fractions[i]*direction,
                    Quaternion.FromToRotation(q*Vector3.forward,direction)*q);
            }
        }

        internal static void SetField(MaterialPropertyBlock props,Vector3 emitter,float energy,float open,float seconds)
        {
            const float cellDensity=5.67f;
            props.SetVector(Phase,energy>.075f ? new Vector4(seconds,open,cellDensity,
                Mathf.Tan(.5f*KV2Rig.VerticalFov*Mathf.Deg2Rad)):Vector4.zero);
            props.SetVector(Source,new Vector4(emitter.x,emitter.y,emitter.z,energy));
            if(Hunter.Current)Hunter.Current.GuardWaves(props);
        }

        public void Follow(MaterialPropertyBlock props,float energy,float frame,float seconds)
        {
            outfit?.Follow();
            Vector3 along=(wrist.position-elbow.position).normalized;
            Vector3 palm=Vector3.Lerp(joints[8].position,joints[12].position,.45f)-wrist.position;
            Vector3 radial=joints[4].position-joints[16].position;
            Vector3 outward=Quaternion.AngleAxis(-4,along)*Vector3.Cross(palm,radial).normalized;
            cuff.SetPositionAndRotation(wrist.position,Quaternion.LookRotation(along,outward));
            Vector3 emitter=eye.InverseTransformPoint(cuff.TransformPoint(data.emitter));
            if(surface.activeSelf!=(energy>.075f))surface.SetActive(energy>.075f);
            // Each cell switches on as a unit, in order from the sleeve.
            float open=Mathf.SmoothStep(0,1,Mathf.Min((frame-13.6f)/10.2f,(113-frame)/9.4f));
            SetField(props,emitter,energy,open,seconds);
            props.SetMatrix(Local,cuff.worldToLocalMatrix*eye.localToWorldMatrix);
            FingerOcclusion(props,visible,points);
        }

        // Both firearm and knife skins shade the gaps between the visible fingers.
        internal static void FingerOcclusion(MaterialPropertyBlock props,Transform[] visible,Vector4[] points)
        {
            for(int k=0;k<5;k++)
            {
                float thick=k==0?.0105f:.0094f-.00055f*(k-1);
                for(int j=0;j<4;j++)
                {
                    int i=k*4+j;
                    var t=visible[i];
                    var v=t.position+(j==3?tip[k]:0)*t.forward;
                    points[i]=new Vector4(v.x,v.y,v.z,thick*(1.14f-(j+1)*.065f));
                }
            }
            props.SetVectorArray(Joints,points);
        }

        public void Dispose()=>Object.Destroy(shell);
    }
}
