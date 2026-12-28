using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DarkWoods.Studio;

namespace DarkWoods
{
    // Apply after Orchid and the KV motion players (180). Only the support side
    // leaves its weapon. The firing hand, muzzle, optic and aim never move here.
    [DefaultExecutionOrder(230)]
    internal sealed class FirstPersonAid : MonoBehaviour
    {
        Hunter player;
        GameObject weapon;
        OrchidView orchid;
        OrchidHandModel hands;
        Transform grip, arm;
        Mesh handMesh;
        SkinnedMeshRenderer gauntlet;
        MedicalInjector injector;
        AidMotionVectors motion;
        readonly List<Transform> support = new();
        Vector3[] rest;
        bool displaced;
        Transform thumb, thumbTip;
        Quaternion thumbRest, tipRest;
        Vector3 pressAxis, tipAxis;
        float thumbTravel, tipTravel;
        readonly List<(Transform joint, Quaternion rest, Vector3 axis)> fingertips = new(4);

        void Awake() => player = GetComponentInParent<Hunter>();

        internal void Equip(GameObject held)
        {
            if(!isActiveAndEnabled)return;
            if(ReferenceEquals(weapon,held) && grip && (!orchid || hands==orchid.ActiveHands))return;
            weapon = held;
            orchid=held?held.GetComponent<OrchidView>():null;
            hands=orchid?orchid.ActiveHands:default;
            support.Clear();
            if(held)
            {
                // The 06 skeleton is flat in gun space. The FBX versions instead
                // parent the entire arm to the shoulder, including the port cuff.
                foreach(var t in held.GetComponentsInChildren<Transform>(true))
                {
                    string id=t.name;
                    bool left = player.HasStudioOverlay
                        ? id.EndsWith("_l",StringComparison.Ordinal)
                        : id is "Left_UpperArm" or "upperarm_l" or "SM_PistolSupport" or "SM_RifleSupport" or "SM_KnifeSupport";
                    if(left)support.Add(t);
                }
            }
            rest = new Vector3[support.Count];
            if(!grip)
            {
                grip=Node("急救 · 左手",transform);
                injector=MedicalInjector.Create(grip);
            }
            // Keep the equipped Orchid skin and its fitted sleeve. The other
            // weapons use the shared 06 grip, including weapons with no hand rig.
            SkinnedMeshRenderer pistol=null;
            Transform upperArm=null;
            if(orchid)
            {
                upperArm=support.Find(t=>t.name=="Left_UpperArm");
                if(upperArm)
                    foreach(var part in held.GetComponentsInChildren<SkinnedMeshRenderer>())
                        if(part.name=="Arms"){pistol=part;break;}
            }
            Mesh mesh=pistol?pistol.sharedMesh:null;
            if(!arm || mesh!=handMesh)
            {
                if(arm)
                {
                    arm.gameObject.SetActive(false);
                    Destroy(arm.gameObject);
                }
                arm=Node("握持",grip);
                handMesh=mesh;
                BuildGrip(pistol,upperArm);
                grip.gameObject.SetActive(false);
            }
            if(!pistol && gauntlet)
                gauntlet.enabled=!(held && held.GetComponent<SciFiHandsView>());
        }

        // Weapon transitions can capture the previous pose as their starting
        // point. Put the authored transforms back before sampling the next frame.
        internal void RestoreSupport()
        {
            if(!displaced)return;
            for(int i=0;i<support.Count;i++)
                if(support[i])support[i].localPosition=rest[i];
            displaced=false;
        }

        internal void Clear()
        {
            RestoreSupport();
            if(grip && grip.gameObject.activeSelf)grip.gameObject.SetActive(false);
        }

        void OnEnable()=>RenderPipelineManager.beginCameraRendering+=DrawMotion;

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=DrawMotion;
            Clear();
        }

        void OnDestroy()=>motion?.Dispose();

        void DrawMotion(ScriptableRenderContext context,Camera camera)
        {
            if(!grip || !grip.gameObject.activeInHierarchy || !player || camera!=player.eye || player.HasStudioOverlay)return;
            if(!camera.TryGetComponent<UniversalAdditionalCameraData>(out var lens) ||
                !lens.renderPostProcessing || lens.antialiasing!=AntialiasingMode.TemporalAntiAliasing)return;
            motion??=new AidMotionVectors(injector);
            motion.Enqueue(lens.scriptableRenderer,arm);
        }

        static Transform Node(string id,Transform parent)
        {
            var t=new GameObject(id){layer=KV2Rig.ViewLayer}.transform;
            t.SetParent(parent,false);
            return t;
        }

        void BuildGrip(SkinnedMeshRenderer pistol,Transform upperArm)
        {
            fingertips.Clear();
            var bones=new Dictionary<string,Transform>();
            // All right-hand vertices share one collapsed joint outside the view.
            var hidden=Node("未使用侧",arm);
            hidden.localPosition=Vector3.back;
            hidden.localScale=Vector3.one*.0001f;
            Transform Joint(string name)=>bones.TryGetValue(name,out var t)?t:hidden;
            SkinnedMeshRenderer Skin(Mesh mesh,Material material,Transform[] joints)
            {
                var part=Node(mesh.name,arm).gameObject.AddComponent<SkinnedMeshRenderer>();
                part.sharedMesh=mesh;
                part.sharedMaterial=material;
                part.rootBone=arm;
                part.bones=joints;
                part.localBounds=new Bounds(Vector3.zero,Vector3.one);
                part.quality=SkinQuality.Bone4;
                part.shadowCastingMode=ShadowCastingMode.Off;
                part.receiveShadows=false;
                part.motionVectorGenerationMode=MotionVectorGenerationMode.ForceNoMotion;
                return part;
            }
            if(pistol)
            {
                // Copy only the supporting arm, including the original cuff.
                // Its FBX joints use +Y along each finger, unlike 06's +Z.
                var upper=Instantiate(upperArm,arm,false);
                upper.name="Left_UpperArm";
                foreach(var b in upper.GetComponentsInChildren<Transform>())bones[b.name]=b;
                var wrist=bones["Left_Hand"];
                var lower=wrist.parent;
                var rotation=Quaternion.AngleAxis(17,Vector3.forward)*Quaternion.LookRotation(Vector3.up,Vector3.right);
                upper.localScale=Vector3.one;
                upper.localRotation=rotation;
                lower.rotation=arm.rotation*rotation;
                wrist.localRotation=Quaternion.identity;
                upper.position+=arm.TransformPoint(rotation*new Vector3(.025f,-.058f,-.010f))-wrist.position;
                Skin(pistol.sharedMesh,pistol.sharedMaterial,Array.ConvertAll(pistol.bones,t=>Joint(t.name)));
            }
            else
            {
                // The open portion of the guard take supplies the wrist and all
                // twist helpers. Only left bones are sampled, never a second gun.
                var source=Resources.Load<GameObject>("StudioKV2").GetComponent<KV2Rig>();
                var suit=Resources.Load<StudioArm06>("StudioArm06");
                var gun=Node("Gun",arm);
                foreach(var bone in source.nodes)
                    if(bone.name.EndsWith("_l",StringComparison.Ordinal))
                        bones.Add(bone.name,Node(bone.name,gun));
                arm.gameObject.AddComponent<Animator>().applyRootMotion=false;
                var clip=source.clips[(int)KV2Rig.Take.Guard];
                clip.SampleAnimation(arm.gameObject,11f/clip.frameRate);
                // Make the injector the frame of reference. Its long axis runs
                // from little finger to thumb. The dose window faces the eye.
                var hand=bones["hand_l"];
                gun.localRotation=Quaternion.AngleAxis(20,Vector3.forward)*
                    Quaternion.LookRotation(Vector3.right,Vector3.down)*Quaternion.Inverse(hand.localRotation);
                gun.localPosition=-(gun.localRotation*(hand.localPosition+hand.localRotation*new Vector3(-.036f,.008f,.058f)));
                foreach(var skin in source.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    Skin(skin.sharedMesh,skin.sharedMaterial,Array.ConvertAll(skin.bones,t=>Joint(t.name)));
                gauntlet=Skin(suit.mesh,suit.surface,Array.ConvertAll(suit.boneNames,Joint));
            }

            // Contact targets in millimetres, preserving individual bone lengths.
            void Curl(string digit,Vector3 knuckle,Vector3 joint,Vector3 tip)
            {
                Transform a,b,c;
                if(pistol)
                {
                    string key="Left_"+digit;
                    a=bones[key+"Proximal"];
                    b=bones[key+"Intermediate"];
                    c=bones[key+"Distal"];
                }
                else
                {
                    string key=digit.ToLowerInvariant();
                    a=bones[key+"_01_l"];
                    b=bones[key+"_02_l"];
                    c=bones[key+"_03_l"];
                    c.SetParent(b,true);
                    b.SetParent(a,true);
                }
                void Aim(Transform bone,Vector3 target)
                {
                    Vector3 to=arm.TransformPoint(target*.001f)-bone.position;
                    bone.rotation=Quaternion.FromToRotation(pistol?bone.up:bone.forward,to)*bone.rotation;
                }
                Aim(a,knuckle);
                Aim(b,joint);
                Aim(c,tip);
                if(digit=="Thumb"){thumb=b;thumbTip=c;}
                else if(!pistol)fingertips.Add((c,c.localRotation,b.InverseTransformDirection(arm.up)));
            }
            if(pistol)
            {
                Curl("Index", new(37,32,2), new(34,32,-21), new(13,33,-28));
                Curl("Middle",new(39,11,-2),new(32,12,-27), new(10,13,-28));
                Curl("Ring",  new(39,-9,0), new(33,-9,-23), new(12,-8,-28));
                if(hands==OrchidHandModel.Arms04)
                {
                    // Cup the 04 palm around the red grip. There is no separate
                    // metacarpal and this thumb extends farther below the joint.
                    bones["Left_PinkyProximal"].position-=arm.forward*.012f;
                    Curl("Pinky",new(37,-28,-11),new(33,-28,-31),new(15,-27,-28));
                    Curl("Thumb",new(-32,31,18),new(-23,74,7),new(-4,80,-3));
                }
                else
                {
                    Curl("Pinky",new(34,-27,6),new(32,-26,-10),new(17,-25,-24));
                    Curl("Thumb",new(-32,31,18),new(-19,74,7),new(-4,74,-3));
                }
            }
            else
            {
                // The 06 pads sit on the curved casing, with a little extra
                // flex left in the last joint when the grip tightens.
                Curl("Index", new(37,32,2),   new(34,32,-21),     new(13,33,-25));
                Curl("Middle",new(39,11,-2),  new(32,12,-27),     new(10,13,-22.7f));
                Curl("Ring",  new(39,-9,0),   new(33,-9,-23),     new(12,-8,-23.2f));
                Curl("Pinky", new(34,-27,6),  new(33.55f,-26,-10),new(17,-25,-27));
                Curl("Thumb", new(-32,41,21), new(-25.5f,74,6),   new(-4,73.15f,-3));
            }
            arm.localPosition=Vector3.up*.0055f;
            thumbTravel=pistol?-7f:-8.5f;
            tipTravel=pistol?-20f:-19.5f;
            tipRest=thumbTip.localRotation;
            tipAxis=thumbTip.parent.InverseTransformDirection(arm.forward);
            thumbRest=thumb.localRotation;
            pressAxis=thumb.parent.InverseTransformDirection(arm.forward);
        }

        static float Ease(float start,float end,float t)=>Mathf.SmoothStep(0,1,Mathf.InverseLerp(start,end,t));

        void LateUpdate()
        {
            if(!grip)return;
            if(!player.Healing || player.ThirdPersonPreview || player.StoryLocked || player.FurnaceCamera)
            {
                Clear();
                return;
            }
            float t=player.HealFraction;
            var eye=player.eye.transform;
            float fov=player.HasStudioOverlay?KV2Rig.VerticalFov:player.eye.fieldOfView;
            float lens=Mathf.Tan(.5f*fov*Mathf.Deg2Rad);
            // Retreat beneath the magazine before bringing the kit up from the belt.
            float free=Ease(0,.105f,t)*(1-Ease(.94f,1,t));
            Vector3 travel=new Vector3(-.16f*free,-.39f*free,-.075f*free);
            if(player.HasStudioOverlay)travel*=1.35f;
            Vector3 move=eye.rotation*travel;
            for(int i=0;i<support.Count;i++)
            {
                var joint=support[i];
                if(!joint)continue;
                rest[i]=joint.localPosition;
                joint.position+=move;
            }
            displaced=true;
            bool visible=t>.094f && t<.976f;
            if(grip.gameObject.activeSelf!=visible)grip.gameObject.SetActive(visible);
            if(!visible)return;

            Animate(t,eye,lens);
        }

        void Animate(float t,Transform eye,float lens)
        {
            // Wind up outwards, then accelerate into contact. A smoothstep on
            // the downstroke would brake the wrist before it meets the body.
            // At 2.5 s, drive down in 150 ms and stay planted from 1.40 s
            // until the kit is consumed at 2.25 s. Use the gameplay clock.
            const float hit=.56f;
            float draw=Ease(.095f,.232f,t);
            float turn=Ease(.122f,.255f,t);
            float set=Ease(.228f,.342f,t);
            float reach=Ease(.326f,.487f,t);
            float cock=Ease(.373f,.506f,t);
            float strike=Mathf.InverseLerp(hit-.06f,hit,t);
            strike*=strike;
            float impact=Mathf.Max(0,t-hit);
            // The loaded hand bounces off the stop once and settles under
            // pressure. Sample elapsed treatment time so cancellations, views
            // and frame rate changes need no persistent spring state.
            float bounce=1-Mathf.Exp(-37*impact)*Mathf.Cos(92*impact);
            float brace=Ease(hit+.04f,.873f,t);
            float press=Ease(hit-.013f,hit+.033f,t);
            float delivered=Ease(hit,Hunter.HealPayment,t);
            float release=Ease(Hunter.HealPayment,.942f,t);
            float stow=Ease(.931f,.976f,t);
            float breath=Mathf.Sin(Time.time*4.6f);
            float stride=Mathf.Min(1,player.LocalMoveVelocity.magnitude*.23f);
            float bob=.0014f*breath+.0028f*stride*Mathf.Sin(Time.time*11);

            // Camera space, metres. The heel stays below the view during
            // compression. Lead the wrist with the elbow on the way back.
            Vector3 p=new Vector3(-.147f,-.231f,.265f);
            p+=new Vector3(.073f,.185f,-.076f)*draw;
            p+=new Vector3(-.005f,-.018f,.012f)*set;
            p+=new Vector3(-.027f,-.006f,.031f)*reach;
            p.y+=.054f*cock;
            p+=new Vector3(.061f,-.103f,-.068f)*strike;
            p+=new Vector3(-.010f,.020f,.012f)*bounce;
            p+=new Vector3(-.005f,-.008f,-.004f)*brace;
            p+=new Vector3(-.029f,.043f,.047f)*release;
            p+=new Vector3(-.070f,-.194f,.033f)*stow;
            p.y+=bob*(1-.8f*(strike-release));
            p.x*=Mathf.Clamp(player.eye.aspect/(16f/9),.76f,1.16f);
            p.z*=.52057f/lens;

            // The elbow leads the wind-up. The wrist finishes turning just
            // after the stop as the thumb drives the plunger home.
            Vector3 angles=new Vector3(-7,9,-12);
            angles+=new Vector3(40,-37,38)*turn;
            angles+=new Vector3(-6,5,-7)*set;
            angles+=new Vector3(-9,-7,13)*cock;
            angles+=new Vector3(18,16,-13)*strike;
            angles+=new Vector3(4,3,-4)*press;
            angles+=new Vector3(-8,-6,6)*bounce;
            angles+=new Vector3(4,-4,-4)*brace;
            angles+=new Vector3(-14,-9,10)*release;
            angles+=new Vector3(-21,19,-32)*stow;
            angles.y+=.9f*breath;
            grip.SetPositionAndRotation(eye.TransformPoint(p),eye.rotation*Quaternion.Euler(angles));

            float squeeze=2.6f*(.36f*cock+.64f*press-.84f*release);
            foreach(var finger in fingertips)
                finger.joint.localRotation=Quaternion.AngleAxis(squeeze,finger.axis)*finger.rest;
            thumb.localRotation=Quaternion.AngleAxis(thumbTravel*press,pressAxis)*thumbRest;
            thumbTip.localRotation=Quaternion.AngleAxis(tipTravel*press,tipAxis)*tipRest;
            injector.Press(press,delivered);
        }
    }
}
