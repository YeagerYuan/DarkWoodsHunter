using UnityEngine;

namespace DarkWoods.Studio
{
    // Weapons without the KV2 wrist rig keep their own pose and use only the field.
    [DisallowMultipleComponent, DefaultExecutionOrder(180)]
    internal sealed class WeaponGuardField : MonoBehaviour
    {
        // KV2's braced emitter in the 55° foreground camera, in metres.
        static readonly Vector3 Emitter=new(-.174f,-.144f,.359f);
        Hunter actor;
        Mesh shell;
        Material material;
        MeshRenderer surface;
        MaterialPropertyBlock props;
        float progress,seconds;
        int channel;

        internal void Bind(Hunter owner)=>actor=owner;

        bool CreateSurface()
        {
            // The shader is included by Resources/StudioKV2. Do not load the rifle
            // textures and animation clips just to deploy a pistol shield.
            var shader=Shader.Find("DarkWoods/Studio/GuardField");
            if(!shader || !shader.isSupported)
            {
                Debug.LogWarning("当前渲染器无法显示蜂窝盾。",actor);
                enabled=false;
                return false;
            }
            material=new Material(shader){name="蜂窝盾"};
            shell=KV2Guard.BuildCanopy();
            surface=KV2Guard.Place(transform,shell,material).GetComponent<MeshRenderer>();
            props=new MaterialPropertyBlock();
            return true;
        }

        void LateUpdate()
        {
            if(!actor || (!actor.guard && progress<=0))return;
            if(actor.HasStudioWeapon || actor.slot>1 || actor.IsMarksman(actor.slot) ||
                !actor.Armed || (progress>0 && channel!=actor.slot))
            {
                Hide();
                return;
            }
            if(!surface && !CreateSurface())return;

            channel=actor.slot;
            seconds+=Time.deltaTime;
            float duration=actor.guard ? .17f : .157f;
            progress=Mathf.MoveTowards(progress,actor.guard ? 1f : 0f,Time.deltaTime/duration);
            if(progress<=0){Hide();return;}

            // Match the angular size of the cells as the world camera's FOV changes.
            var eye=actor.eye;
            float scale=Mathf.Tan(eye.fieldOfView*.5f*Mathf.Deg2Rad)/
                        Mathf.Tan(KV2Rig.VerticalFov*.5f*Mathf.Deg2Rad);
            surface.transform.SetPositionAndRotation(eye.transform.position,eye.transform.rotation);
            surface.transform.localScale=new Vector3(scale,scale,1);
            float energy=progress*(.78f+.22f*Mathf.Clamp01(1f-seconds*2.5f));
            KV2Guard.SetField(props,Emitter,energy,Mathf.SmoothStep(0,1,progress),seconds);
            props.SetFloat(KV2Guard.RedChannel,channel==0 ? 1f : 0f);
            surface.SetPropertyBlock(props);
            surface.enabled=true;
        }

        void Hide()
        {
            if(surface)surface.enabled=false;
            progress=seconds=0;
        }

        void OnDisable()=>Hide();
        void OnDestroy()
        {
            if(shell)Destroy(shell);
            if(material)Destroy(material);
        }
    }
}
