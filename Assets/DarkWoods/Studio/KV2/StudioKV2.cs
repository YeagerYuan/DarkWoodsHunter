using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DarkWoods.Studio
{
    // The existing body and the scene eye remain owned by the Arena. Reuse this one
    // overlay for repeated Q/1/2/3 swaps; C disables it along with the weapon mount.
    [DisallowMultipleComponent, DefaultExecutionOrder(180)]
    internal sealed class StudioKV2 : MonoBehaviour
    {
        Hunter actor;
        Camera view;
        UniversalAdditionalCameraData baseData, foreground;
        KV2Motion motion;
        KV2Rig rig;
        bool restoreLayer, draw;
        internal string ActionName => motion.Label;
        internal Vector3 WorldMuzzle
        {
            get
            {
                // Map the 55° muzzle onto the live scene camera for the optional tracer.
                var v=view.WorldToViewportPoint(rig.Muzzle);
                return actor.eye.ViewportToWorldPoint(v);
            }
        }

        internal static StudioKV2 Create(Hunter owner,Transform parent)
        {
            var source=Resources.Load<GameObject>("StudioKV2");
            var data=owner.eye.GetUniversalAdditionalCameraData();
            if(!source || data.cameraStack==null || !source.TryGetComponent<KV2Rig>(out _))
            {
                Debug.LogWarning("零号摄影棚未能载入 KV2，沿用蓝色步枪外观。",owner);
                return null;
            }
            var go=new GameObject("KV2 · 06 双臂 · 55°");
            go.SetActive(false);
            go.transform.SetParent(parent,false);
            var player=go.AddComponent<StudioKV2>();
            player.actor=owner;
            player.baseData=data;
            var cam=player.view=go.AddComponent<Camera>();
            cam.cullingMask=KV2Rig.Mask;
            cam.fieldOfView=KV2Rig.VerticalFov;
            cam.nearClipPlane=.008f;
            cam.farClipPlane=3;
            cam.useOcclusionCulling=false;
            var overlay=player.foreground=cam.GetUniversalAdditionalCameraData();
            overlay.renderType=CameraRenderType.Overlay;
            overlay.renderShadows=false;
            overlay.requiresColorTexture=false;
            overlay.requiresDepthTexture=false;
            overlay.renderPostProcessing=false;
            var instance=Instantiate(source,go.transform,false);
            instance.name="KV2 · 摄影棚";
            player.rig=instance.GetComponent<KV2Rig>();
            player.motion=new KV2Motion(owner,player.rig);
            return player;
        }

        internal void Equip()
        {
            draw=true;
            gameObject.SetActive(true);
        }

        void OnEnable()
        {
            if(!actor)return;
            var eye=actor.eye;
            restoreLayer=(eye.cullingMask & KV2Rig.Mask)!=0;
            eye.cullingMask &= ~KV2Rig.Mask;
            if(!baseData.cameraStack.Contains(view))baseData.cameraStack.Add(view);
            actor.Jumped+=motion.Jump;
            actor.WeaponFired+=motion.Shot;
            motion.Reset(draw);
            draw=false;
        }

        void OnDisable()
        {
            if(actor)
            {
                actor.Jumped-=motion.Jump;
                actor.WeaponFired-=motion.Shot;
                if(restoreLayer && actor.eye)actor.eye.cullingMask |= KV2Rig.Mask;
            }
            if(baseData)baseData.cameraStack?.Remove(view);
        }

        void OnDestroy()=>motion?.Dispose();

        internal void SetRenderer(int index)=>foreground.SetRenderer(index);

        void LateUpdate()
        {
            // LateUpdate runs after Hunter has handled movement, view change and recoil.
            // Its ordinary preview mount must not add another reload/guard transform.
            var eye=actor.eye.transform;
            transform.SetPositionAndRotation(eye.position,eye.rotation);
            motion.Tick(Time.deltaTime);
        }
    }
}
