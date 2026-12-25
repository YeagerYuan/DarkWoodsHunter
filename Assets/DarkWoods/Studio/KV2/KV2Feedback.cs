using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace DarkWoods.Studio
{
    sealed class KV2Feedback
    {
        static readonly int Ammo=Shader.PropertyToID("_Rounds");
        static readonly int Fire=Shader.PropertyToID("_KV2Fire");
        static readonly int GunMatrix=Shader.PropertyToID("_KV2GunFromWorld");
        static readonly int Contact=Shader.PropertyToID("_KV2Contact");
        readonly Vector4[] contact=new Vector4[8];
        readonly Transform[] fingers;

        readonly KV2Rig rig;

        readonly Transform flash;

        readonly Mesh mesh;
        bool lit;
        // Per-instance data stays on the studio renderers, including in multi-camera views.
        readonly Renderer[] parts;
        readonly MaterialPropertyBlock props=new MaterialPropertyBlock();
        readonly KV2Guard guard;

        public KV2Feedback(KV2Rig model)
        {
            guard=new KV2Guard(model);
            rig=model;
            var parent=rig.nodes[KV2Rig.Gun];
            fingers=new[]{parent.Find("hand_l"),parent.Find("middle_01_l"),parent.Find("thumb_03_l"),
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

        public void Reset(int channel)
        {
            flash.gameObject.SetActive(false);
            lit=false;
            props.SetFloat(KV2Guard.RedChannel,channel==0 ? 1f : 0f);
            props.SetVector(Fire,Vector4.zero);
            guard.Clear();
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
            contact[0]=magazine.localPosition;
            contact[1]=magazine.localPosition+magazine.localRotation*new Vector3(-.027f,-.157f,0);
            for(int i=0;i<fingers.Length;i++)contact[i+2]=fingers[i].localPosition;
            props.SetMatrix(GunMatrix,gun.worldToLocalMatrix);
            props.SetVectorArray(Contact,contact);
            guard.AlignForearm();
            guard.Follow(props,energy,frame,guardTime);
            UpdateFlash(elapsed);
            props.SetFloat(Ammo,rounds);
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
            flash.position=rig.Muzzle-rig.nodes[0].right*.026f;
            flash.localScale=Vector3.one*(.065f+power*.06f);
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
