using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace DarkWoods
{
    [DefaultExecutionOrder(20000)]
    public sealed class HarbourWater : MonoBehaviour
    {
        // One small auxiliary view, only while looking across a wet apron.
        static readonly int Active = Shader.PropertyToID("_HarbourMirrorEnabled");
        static readonly int MirrorTexture = Shader.PropertyToID("_HarbourMirror");
        static readonly int Matrix = Shader.PropertyToID("_HarbourMirrorVP");
        const string Map = "Assets/DarkWoods/Game/Scenes/灰潮港.unity";
        Camera mirror, source;
        RenderTexture target;
        UniversalRenderPipeline.SingleCameraRequest request;
        bool ready, unavailable;
        int lastFrame = -1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            SceneManager.sceneLoaded -= OnMap;
            SceneManager.sceneLoaded += OnMap;
            Shader.SetGlobalFloat(Active,0);
        }

        static void OnMap(Scene s,LoadSceneMode mode)
        {
            if (s.path != Map) return;
            var host = new GameObject("港区积水 · 反射");
            SceneManager.MoveGameObjectToScene(host,s);
            host.AddComponent<HarbourWater>();
        }

        void OnEnable() => RenderPipelineManager.beginCameraRendering += Bind;
        void Bind(ScriptableRenderContext context,Camera cam)
        {
            bool show = ready && cam == source && lastFrame == Time.frameCount;
            Shader.SetGlobalFloat(Active,show ? 1 : 0);
        }

        void LateUpdate() => RenderFor(Camera.main);

        public bool RenderFor(Camera eye)
        {
            ready = false;
            source = eye;
            Shader.SetGlobalFloat(Active,0);
            if (!eye || eye.orthographic || eye.stereoEnabled || unavailable
                || !(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset)
                || SystemInfo.graphicsShaderLevel < 45)
                return false;
            Vector3 p=eye.transform.position;
            bool north = Mathf.Abs(p.x-40)<17 && Mathf.Abs(p.z-39)<36;
            bool pier = p.x>106 && p.x<337 && Mathf.Abs(p.z+353)<39;
            if ((!north && !pier) || p.y<.53f || p.y>11f || eye.transform.forward.y>.46f)
                return false;
            float y=north ? .16f : .13f;
            int width=Mathf.Clamp(eye.pixelWidth/3,320,704);
            int height=Mathf.Clamp(Mathf.RoundToInt(width/Mathf.Max(.3f,eye.aspect)),160,512);
            if (!mirror)
            {
                var g = new GameObject("Harbour reflection camera");
                g.hideFlags=HideFlags.HideAndDontSave;
                mirror=g.AddComponent<Camera>();
                mirror.enabled=false;
                var extra=mirror.GetUniversalAdditionalCameraData();
                extra.renderShadows=false;
                extra.renderPostProcessing=false;
                extra.requiresColorTexture=false;
                extra.requiresDepthTexture=false;
                extra.allowXRRendering=false;
                request = new UniversalRenderPipeline.SingleCameraRequest();
            }
            if (!target || target.width!=width || target.height!=height)
            {
                Release();
                target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Default);
                target.name="Harbour / water";
                target.hideFlags=HideFlags.HideAndDontSave;
                target.filterMode=FilterMode.Bilinear;
                target.wrapMode=TextureWrapMode.Clamp;
                if (!target.Create()) { unavailable=true;Release();return false; }
            }
            mirror.CopyFrom(eye);mirror.enabled=false;
            mirror.cameraType=CameraType.Reflection;
            mirror.allowMSAA=false;mirror.allowHDR=false;mirror.allowDynamicResolution=false;
            mirror.useOcclusionCulling=false;
            mirror.cullingMask=eye.cullingMask & ~((1<<5)|(1<<8));
            mirror.targetTexture=target;
            mirror.farClipPlane=Mathf.Min(eye.farClipPlane,pier?145f:89f);
            mirror.nearClipPlane=.08f;
            mirror.aspect=eye.aspect;
            mirror.ResetProjectionMatrix();
            Matrix4x4 reflection=Matrix4x4.identity;
            reflection.m11=-1;reflection.m13=2*y;
            mirror.transform.SetPositionAndRotation(reflection.MultiplyPoint3x4(p),
                Quaternion.LookRotation(reflection.MultiplyVector(eye.transform.forward),reflection.MultiplyVector(eye.transform.up)));
            Matrix4x4 view=eye.worldToCameraMatrix*reflection;
            mirror.worldToCameraMatrix=view;
            Vector3 planePoint=view.MultiplyPoint3x4(new Vector3(0,y+.026f,0));
            Vector3 normal=view.MultiplyVector(Vector3.up).normalized;
            Vector4 plane=new Vector4(normal.x,normal.y,normal.z,-Vector3.Dot(normal,planePoint));
            mirror.projectionMatrix=mirror.CalculateObliqueMatrix(plane);
            request.destination=target;
            if (!RenderPipeline.SupportsRenderRequest(mirror,request)) { unavailable=true;return false; }
            bool previous=GL.invertCulling;
            try
            {
                GL.invertCulling=!previous;
                RenderPipeline.SubmitRenderRequest(mirror,request);
            }
            catch (System.Exception e)
            {
                unavailable=true;
                Debug.LogWarning("灰潮港反射已切回环境贴图。"+e.Message,this);
                return false;
            }
            finally { GL.invertCulling=previous; }
            Shader.SetGlobalMatrix(Matrix,mirror.projectionMatrix*view);
            Shader.SetGlobalTexture(MirrorTexture,target);
            lastFrame=Time.frameCount;
            ready=true;
            return true;
        }
        void Release()
        {
            if (!target) return;
            if (mirror) mirror.targetTexture=null;
            target.Release();
            Destroy(target);
            target=null;
        }
        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering-=Bind;
            Shader.SetGlobalFloat(Active,0);
            Shader.SetGlobalTexture(MirrorTexture,Texture2D.blackTexture);
            Release();
            if (mirror) Destroy(mirror.gameObject);
            mirror=null;
        }
    }
}
