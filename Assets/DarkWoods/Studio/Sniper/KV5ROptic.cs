using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

namespace DarkWoods.Studio
{
    // Render just the field seen through the physical ocular. The scene camera,
    // its 55° overlay and the hunter's ray all keep their original projections.
    internal sealed class KV5ROptic
    {
        public const float Power=4;
        const float Radius=.0195f,EyeRelief=.0713f;
        static readonly int Open=Shader.PropertyToID("_Open");
        static readonly int Scene=Shader.PropertyToID("_Scene");
        readonly Camera eye;
        readonly UniversalAdditionalCameraData data;
        readonly Renderer lens;
        readonly Material glass;
        readonly RenderTexture field;
        public Camera Camera { get; }
        public bool Visible=>lens && lens.enabled;

        public KV5ROptic(Hunter owner,KV2Rig rig)
        {
            eye=owner.eye;
            lens=rig.indicator;
            glass=new Material(lens.sharedMaterial);
            lens.sharedMaterial=glass;
            field=new RenderTexture(1024,1024,24,RenderTextureFormat.ARGB32)
            {
                name="KV5R · 镜内场景",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
            };
            glass.SetTexture(Scene,field);
            var scope=new GameObject("KV5R · 4× 目镜");
            scope.transform.SetParent(rig.transform.parent,false);
            Camera=scope.AddComponent<Camera>();
            Camera.enabled=false;
            Camera.useOcclusionCulling=false;
            Camera.allowHDR=false;
            Camera.allowMSAA=false;
            Camera.targetTexture=field;
            Camera.aspect=1;
            Camera.depth=eye.depth-1;
            Camera.clearFlags=eye.clearFlags;
            Camera.backgroundColor=eye.backgroundColor;
            data=Camera.GetUniversalAdditionalCameraData();
            data.renderType=CameraRenderType.Base;
            data.requiresColorTexture=false;
            data.requiresDepthTexture=false;
            data.renderPostProcessing=false;
        }

        public void SetRenderer(int index)=>data.SetRenderer(index);

        public void Tick(float transmission)
        {
            bool visible=transmission>.001f;
            lens.enabled=visible;
            Camera.enabled=visible;
            if(!visible)return;
            // A square texture occupies only the angular diameter of the lens
            // in the overlay. Four times magnification is relative to the scene.
            float tanWorld=Mathf.Tan(eye.fieldOfView*Mathf.Deg2Rad*.5f);
            float tanView=Mathf.Tan(KV2Rig.VerticalFov*Mathf.Deg2Rad*.5f);
            Camera.fieldOfView=2*Mathf.Rad2Deg*Mathf.Atan(Radius/EyeRelief*tanWorld/tanView/Power);
            Camera.nearClipPlane=eye.nearClipPlane;
            Camera.farClipPlane=eye.farClipPlane;
            Camera.cullingMask=eye.cullingMask & ~KV2Rig.Mask;
            Camera.transform.SetPositionAndRotation(eye.transform.position,eye.transform.rotation);
            glass.SetFloat(Open,transmission);
        }

        public void Hide()
        {
            if(Camera)Camera.enabled=false;
            if(lens)lens.enabled=false;
            if(field && field.IsCreated())field.Release();
        }

        public void Dispose()
        {
            if(Camera)Camera.targetTexture=null;
            Hide();
            Object.Destroy(field);
            Object.Destroy(glass);
        }
    }
}
