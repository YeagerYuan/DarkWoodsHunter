using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DarkWoods.Studio
{
    // Shared by the first-person weapons. Only the equipped rig listens to Hunter.
    internal interface IStudioMotion : System.IDisposable
    {
        string Label { get; }
        float ReloadTime(bool empty);
        void Jump();
        void Shot();
        void Reset(bool draw);
        void Tick(float dt);
    }

    // The existing body and the scene eye remain owned by the Arena. Reuse this one
    // overlay for repeated Q/1/2/3 swaps; C disables it along with the weapon mount.
    [DisallowMultipleComponent, DefaultExecutionOrder(180)]
    internal sealed class StudioKV2 : MonoBehaviour
    {
        Hunter actor;
        Camera view;
        UniversalAdditionalCameraData baseData, foreground;
        IStudioMotion motion;
        KV2Rig rig;
        bool restoreLayer, restoreTemporal, draw;
        internal StudioKnifeMotion Knife => motion as StudioKnifeMotion;
        internal KV5RMotion Sniper => motion as KV5RMotion;
        internal string ActionName => motion.Label;
        internal float ReloadTime(bool empty) => motion.ReloadTime(empty);
        internal Vector3 WorldMuzzle
        {
            get
            {
                // Map the 55° muzzle onto the live scene camera for the optional tracer.
                var v=view.WorldToViewportPoint(rig.Muzzle);
                return actor.eye.ViewportToWorldPoint(v);
            }
        }

        internal static StudioKV2 Create(Hunter owner,Transform parent,Item item)
        {
            var id=item switch { Item.刀=>"Knife06",Item.红狙 or Item.蓝狙=>"KV5R",Item.红枪 or Item.蓝枪=>"KV5",_=>"KV2" };
            var source=Resources.Load<GameObject>("Studio"+id);
            var data=owner.eye.GetUniversalAdditionalCameraData();
            if(!source || data.cameraStack==null || (item==Item.刀
                ? !source.TryGetComponent<StudioKnifeRig>(out _) : !source.TryGetComponent<KV2Rig>(out _)))
            {
                Debug.LogWarning($"未能载入 {id}，沿用默认外观。",owner);
                return null;
            }
            var go=new GameObject(id+" · 06 双臂 · 55°");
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
            instance.name=owner.InStudio?id+" · 摄影棚":id;
            if(item==Item.刀)
            {
                player.motion=new StudioKnifeMotion(owner,instance.GetComponent<StudioKnifeRig>());
                return player;
            }
            player.rig=instance.GetComponent<KV2Rig>();
            // The enclosed studio has its own window lights. Only the port needs
            // world occlusion on its shadowless first-person overlay.
            player.rig.ProbePortLight=owner.arena && owner.arena.TryGetComponent<HypnosPort>(out _);
            player.motion=item switch
            {
                Item.红狙 or Item.蓝狙=>new KV5RMotion(owner,player.rig),
                Item.红枪 or Item.蓝枪=>new KV5Motion(owner,player.rig),
                _=>new KV2Motion(owner,player.rig)
            };
            return player;
        }

        internal void Equip()
        {
            if(rig)rig.RedChannel=actor.slot==0;
            draw=true;
            gameObject.SetActive(true);
        }

        void OnEnable()
        {
            if(!actor)return;
            var eye=actor.eye;
            // An I-panel click can equip a weapon after this component's LateUpdate.
            // Align immediately so even the first rendered frame has the correct origin.
            transform.SetPositionAndRotation(eye.transform.position,eye.transform.rotation);
            restoreLayer=(eye.cullingMask & KV2Rig.Mask)!=0;
            eye.cullingMask &= ~KV2Rig.Mask;
            if(!baseData.cameraStack.Contains(view))baseData.cameraStack.Add(view);
            UseStackAntialiasing();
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
            Sniper?.Hide();
            if(baseData)
            {
                baseData.cameraStack?.Remove(view);
                if(restoreTemporal && baseData.cameraStack?.Count==0 &&
                   baseData.antialiasing==AntialiasingMode.SubpixelMorphologicalAntiAliasing)
                    baseData.antialiasing=AntialiasingMode.TemporalAntiAliasing;
            }
            restoreTemporal=false;
        }

        // The port can select TAA in Start, after the weapon has been enabled.
        void UseStackAntialiasing()
        {
            if(baseData.antialiasing!=AntialiasingMode.TemporalAntiAliasing)return;
            restoreTemporal=true;
            baseData.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        }

        void OnDestroy()=>motion?.Dispose();

        internal void SetRenderer(int index)
        {
            foreground.SetRenderer(index);
            Sniper?.Optic.SetRenderer(index);
        }

        void LateUpdate()
        {
            // LateUpdate runs after Hunter has handled movement, view change and recoil.
            // Its ordinary preview mount must not add another reload/guard transform.
            var eye=actor.eye.transform;
            UseStackAntialiasing();
            transform.SetPositionAndRotation(eye.position,eye.rotation);
            motion.Tick(Time.deltaTime);
        }
    }
}
