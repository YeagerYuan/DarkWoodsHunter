using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

namespace DarkWoods.Opening
{
    // Only the current player prefab and its sidearm are rendered. No animation from the reference video is played back.
    internal sealed partial class StagePortrait
    {
        public GameObject Root{get;}
        public RenderTexture Frame{get;}
        readonly Camera camera;
        readonly CatchGlove glove;
        readonly Material metal;
        readonly Transform body,head,chest,arm,elbow,wrist,gun;
        readonly Quaternion head0,chest0,arm0,elbow0,wrist0;
        readonly Vector3 pivot;
        const float Cycle=4.18f, Height=.427f;
        // Constant sight line. Breathing offsets hand, grip and trigger by the same amount.
        static readonly Quaternion Hold=Quaternion.LookRotation(new Vector3(-.096f,.994f,.039f),
            new Vector3(-.995f,-.096f,0))*Quaternion.AngleAxis(41,Vector3.forward);
        public StagePortrait(OpeningMenu o){
            Root=new GameObject("兰 · 离屏镜头"){hideFlags=HideFlags.HideAndDontSave};
            Root.transform.position=new Vector3(0,45,0);
            body=Object.Instantiate(o.lan,Root.transform,false).transform;
            body.localPosition=Vector3.zero;
            body.localScale=Vector3.one*1.12f;
            var anim=body.GetComponentInChildren<Animator>();
            if(anim){anim.enabled=false;anim.runtimeAnimatorController=null;}
            var bones=body.GetComponentsInChildren<Transform>(true);
            Transform Bone(string key)=>bones.First(t=>t.name==key);
            head=Bone("Head");chest=Bone("Chest");
            arm=Bone("UpperArm.R");elbow=Bone("LowerArm.R");wrist=Bone("Hand.R");
            // Keep this instance's open hand inside the cuff; never clip nearby facial geometry.
            wrist.localScale*=.012f;
            arm0=arm.localRotation;elbow0=elbow.localRotation;wrist0=wrist.localRotation;
            head0=head.localRotation;chest0=chest.localRotation;
            pivot=new Vector3(.002f,1.614f,0);
            gun=Object.Instantiate(o.pistol,Root.transform,false).transform;
            foreach(var c in gun.GetComponentsInChildren<Collider>(true))c.enabled=false;
            gun.name="Orchid · 固定持枪";gun.localScale=Vector3.one*.723f;
            metal=new Material(o.capture){hideFlags=HideFlags.HideAndDontSave};
            metal.SetFloat("_Metal",1);
            foreach(var r in body.GetComponentsInChildren<SkinnedMeshRenderer>()){
                r.updateWhenOffscreen=true;
                r.forceMatrixRecalculationPerRender=true;
            }
            foreach(var r in gun.GetComponentsInChildren<MeshRenderer>()){
                r.sharedMaterial=metal;
            }
            glove=new CatchGlove(Root.transform,o.capture);
            foreach(var tr in Root.GetComponentsInChildren<Transform>(true)){
                tr.gameObject.hideFlags=HideFlags.HideAndDontSave;
                tr.gameObject.layer=2;
            }
            foreach(var r in Root.GetComponentsInChildren<Renderer>())r.shadowCastingMode=ShadowCastingMode.Off;
            Frame=new RenderTexture(2304,1536,24,RenderTextureFormat.ARGB32){name="兰 · 轮廓与局部显影",hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp};
            
            // A separate transform keeps the camera from moving the skeleton.
            camera=MakeLens();
        }
        Camera MakeLens(){
            var c=new GameObject("近景",typeof(Camera)).GetComponent<Camera>();
            c.gameObject.hideFlags=HideFlags.HideAndDontSave;c.transform.SetParent(Root.transform,false);
            c.transform.localPosition=pivot+Vector3.forward*3;c.transform.localRotation=Quaternion.Euler(0,180,0);
            c.enabled=false;c.orthographic=true;c.orthographicSize=Height*.5f*1536f/1080;
            c.nearClipPlane=.04f;c.farClipPlane=6;c.cullingMask=1<<2;c.useOcclusionCulling=false;
            c.allowHDR=false;c.clearFlags=CameraClearFlags.SolidColor;c.backgroundColor=Color.clear;
            c.targetTexture=Frame;c.aspect=2304f/1536;return c;
        }
        public void Pose(float time,float film=-1,bool lostCity=false,float aspect=1.778f){
            float phase=Mathf.Repeat(time,Cycle)*Mathf.PI*2/Cycle;
            float breath=Mathf.Cos(phase);
            body.localRotation=Quaternion.Euler(0,.82f*Mathf.Sin(phase-.57f),0);
            body.localPosition=new Vector3(-.006f,.0018f*breath,0);
            chest.localRotation=chest0*Quaternion.Euler(.38f*Mathf.Sin(phase),0,.21f*breath);
            head.localRotation=head0*Quaternion.Euler(-.64f*Mathf.Sin(phase-.2f),.61f*breath,-.55f*Mathf.Cos(phase+.23f));
            arm.localRotation=arm0;elbow.localRotation=elbow0;wrist.localRotation=wrist0;
            Vector3 grip=Root.transform.position+pivot+new Vector3(.194f,-.008f+breath*.00135f,.321f);
            AimArm(grip+new Vector3(-.006f,-.112f,-.024f),grip);
            glove.Fit(wrist.position,elbow.position,grip,Hold);
            metal.SetVector("_Lock",grip);
            metal.SetVector("_Bore",Hold*Vector3.forward);
            metal.SetVector("_Slide",Hold*Vector3.up);
            var basis=Hold*Quaternion.Euler(0,90,0);
            gun.SetPositionAndRotation(grip-basis*new Vector3(.021f,.084f,0)*.723f,basis);
            if(film>=0)Portrait(film,lostCity,aspect);
            camera.Render();
        }
        void AimArm(Vector3 target,Vector3 fingers){
            Vector3 shoulder=arm.position;
            float a=(elbow.position-shoulder).magnitude,b=(wrist.position-elbow.position).magnitude;
            Vector3 d=target-shoulder;
            float len=Mathf.Clamp(d.magnitude,Mathf.Abs(a-b)+.001f,a+b-.001f);
            d.Normalize();
            float along=(len*len+a*a-b*b)/(2*len);
            Vector3 outward=Vector3.ProjectOnPlane(new(.32f,-1,.28f),d).normalized;
            Vector3 joint=shoulder+d*along+outward*Mathf.Sqrt(Mathf.Max(0,a*a-along*along));
            arm.rotation=Quaternion.FromToRotation(elbow.position-shoulder,joint-shoulder)*arm.rotation;
            elbow.rotation=Quaternion.FromToRotation(wrist.position-elbow.position,target-elbow.position)*elbow.rotation;
            var axis=(fingers-wrist.position).normalized;
            wrist.rotation=Quaternion.AngleAxis(64,axis)*Quaternion.FromToRotation(wrist.up,axis)*wrist.rotation;
        }
        public static void Free(Object o){if(o){if(Application.isPlaying)Object.Destroy(o);else Object.DestroyImmediate(o);}}
        public void Dispose(){
            if(camera)camera.targetTexture=null;
            glove.Dispose();Free(Root);if(Frame)Frame.Release();Free(Frame);Free(metal);
        }
    }
}
