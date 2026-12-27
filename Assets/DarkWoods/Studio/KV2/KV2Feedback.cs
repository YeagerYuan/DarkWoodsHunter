using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkWoods.Studio
{
    sealed class KV2Feedback
    {
        static readonly int GripProfile=Shader.PropertyToID("_KV5Grip");
        static readonly int LightAccess=Shader.PropertyToID("_KV2LightAccess");
        static readonly int Ammo=Shader.PropertyToID("_Rounds");
        static readonly int Fire=Shader.PropertyToID("_KV2Fire");
        static readonly int GunMatrix=Shader.PropertyToID("_KV2GunFromWorld");
        static readonly int Contact=Shader.PropertyToID("_KV2Contact");
        readonly Vector4[] contact=new Vector4[8];
        readonly Transform[] fingers;

        readonly KV2Rig rig;
        readonly bool pistol,sniper;

        readonly Transform flash;

        readonly Mesh mesh;
        bool lit;
        // Per-instance data stays on the studio renderers, including in multi-camera views.
        readonly Renderer[] parts;
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        readonly KV2Guard guard;
        Vector3 sampleOrigin;
        Vector2 lightAccess,targetAccess;
        float nextLightSample;

        public KV2Feedback(KV2Rig model,bool pistol=false,bool sniper=false)
        {
            this.pistol=pistol;
            this.sniper=sniper;
            int profile=sniper?2:pistol?1:0;
            props.SetFloat(GripProfile,profile);
            guard=new KV2Guard(model,profile);
            rig=model;
            var parent=rig.nodes[KV2Rig.Gun];
            fingers=new[]{guard.DisplayJoint("hand_l"),guard.DisplayJoint("middle_01_l"),guard.DisplayJoint("thumb_03_l"),
                parent.Find("hand_r"),parent.Find("middle_01_r"),parent.Find("index_02_r")};
            // A tiny camera-facing bloom fixed to the actual muzzle marker.
            var go=new GameObject("Muzzle"){layer=KV2Rig.ViewLayer};
            flash=go.transform;
            flash.SetParent(rig.transform,false);
            mesh=new Mesh{name="KV2 flash"};
            mesh.vertices=new[]{new Vector3(-1,-1),new Vector3(1,-1),new Vector3(-1,1),new Vector3(1,1)};
            mesh.uv=new[]{Vector2.zero,Vector2.right,Vector2.up,Vector2.one};
            mesh.triangles=new[]{0,2,1,2,3,1};
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=rig.flashMaterial;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            go.SetActive(false);
            parts=rig.transform.parent.GetComponentsInChildren<Renderer>(true);
        }

        // The first-person camera renders only the weapon layer. Probe the world
        // near the receiver for direct sunlight and open sky, ignoring trigger volumes.
        static Vector2 MeasureLight(Vector3 origin,Quaternion rotation)
        {
            const int layers=Physics.DefaultRaycastLayers & ~KV2Rig.Mask;
            var sun=RenderSettings.sun;
            var direction=sun ? -sun.transform.forward : new Vector3(-.32f,.56f,-.76f);
            int direct=0,sky=0;
            for(int x=-1;x<=1;x++)
            for(int y=-1;y<=1;y++)
            {
                var offset=rotation*new Vector3(.20f*x,.12f*y,0);
                if(!Physics.Raycast(origin+offset,direction,200f,layers,QueryTriggerInteraction.Ignore))direct++;
                var up=new Vector3(1.17f*x,1f,1.17f*y).normalized;
                if(!Physics.Raycast(origin,up,54f,layers,QueryTriggerInteraction.Ignore))sky++;
            }
            return new Vector2(direct,sky)/9f;
        }

        void UpdateLight(bool reset)
        {
            if(!rig.ProbePortLight)
            {
                if(reset)props.SetVector(LightAccess,new Vector4(1,1,0,0));
                return;
            }
            var view=rig.transform.parent;
            var rotation=view.rotation;
            var origin=view.position+rotation*new Vector3(.13f,-.11f,.35f);
            // Sample at most 12 times per second during ordinary movement.
            // Snap on equip or teleport so the previous room never flashes through.
            bool snap=reset || (origin-sampleOrigin).sqrMagnitude>4f;
            if(snap || Time.time>=nextLightSample)
            {
                sampleOrigin=origin;
                targetAccess=MeasureLight(origin,rotation);
                nextLightSample=Time.time+1f/12f;
            }
            lightAccess=snap ? targetAccess : Vector2.Lerp(lightAccess,targetAccess,1f-Mathf.Exp(-14f*Time.deltaTime));
            props.SetVector(LightAccess,new Vector4(lightAccess.x,lightAccess.y,1,0));
        }

        public void Reset()
        {
            flash.gameObject.SetActive(false);
            lit=false;
            props.SetVector(Fire,Vector4.zero);
            // A panel click may occur after LateUpdate. Bind the new pose before rendering.
            guard.Follow(props,0,0,0);
            // The panel can re-equip a cached view after LateUpdate. Set its
            // accent before the very first draw, including the sight and cuff.
            props.SetFloat(KV2Guard.RedChannel,rig.RedChannel?1f:0f);
            UpdateLight(true);
            foreach(var part in parts)part.SetPropertyBlock(props);
        }

        public void Shot(int index)
        {
            flash.localRotation=Quaternion.Euler(0,0,index*113.2f);
            flash.gameObject.SetActive(true);
            lit=true;
        }
        public void Tick(float elapsed,int rounds,float energy,float frame,float guardTime)
        {
            // Analytic contact shading follows the animated palms, thumb,
            // trigger finger and the detached magazine in gun space.
            var gun=rig.nodes[KV2Rig.Gun];
            var magazine=rig.nodes[KV2Rig.Magazine];
            if(sniper)
            {
                contact[0]=magazine.localPosition+magazine.localRotation*new Vector3(0,.061f,.17f);
                contact[1]=magazine.localPosition+magazine.localRotation*new Vector3(0,-.053f,.173f);
            }
            else if(pistol)
            {
                // KV5 mechanical channels are deltas over the prefab's bind position.
                contact[0]=magazine.localPosition+magazine.localRotation*new Vector3(0,.001f,.002f);
                contact[1]=magazine.localPosition+magazine.localRotation*new Vector3(0,-.079f,-.025f);
            }
            else
            {
                contact[0]=magazine.localPosition;
                contact[1]=magazine.localPosition+magazine.localRotation*new Vector3(-.027f,-.157f,0);
            }
            guard.AlignForearm();
            guard.Follow(props,energy,frame,guardTime);
            for(int i=0;i<fingers.Length;i++)contact[i+2]=fingers[i].localPosition;
            props.SetMatrix(GunMatrix,gun.worldToLocalMatrix);
            props.SetVectorArray(Contact,contact);
            UpdateFlash(elapsed);
            props.SetFloat(Ammo,rounds);
            UpdateLight(false);
            foreach(var part in parts) part.SetPropertyBlock(props);
        }

        void UpdateFlash(float elapsed)
        {
            if(!lit)return;
            if(elapsed>=.059f)
            {
                lit=false;
                flash.gameObject.SetActive(false);
                props.SetVector(Fire,Vector4.zero);
                return;
            }
            float power=Mathf.Exp(-elapsed*68);
            flash.position=rig.Muzzle+(sniper?rig.nodes[0].forward*.035f:pistol?rig.nodes[0].forward*.018f:-rig.nodes[0].right*.026f);
            flash.localScale=Vector3.one*((.065f+power*.06f)*(sniper?1.8f:pistol?.76f:1f));
            var pos=rig.transform.parent.InverseTransformPoint(flash.position);
            props.SetVector(Fire,new Vector4(pos.x,pos.y,-pos.z,power));
        }

        public void Dispose()
        {
            guard.Dispose();
            if(mesh)Object.Destroy(mesh);
        }
    }
}
