using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    public partial class Hunter
    {
        internal void HarbourArrival(float elevation)
        {
            pitch=-elevation;
            UpdateCameraTransform();
        }
        internal void HarbourMove(Vector3 position, Quaternion rotation, float elevation)
        {
            RestoreFlight();
            falling = false;
            peak = position.y;
            motor.enabled=false;
            transform.SetPositionAndRotation(position,rotation);
            motor.enabled=true;
            vertical=0;
            LocalMoveVelocity=Vector3.zero;
            HarbourArrival(elevation);
        }
        internal float HarbourFov(float angle) =>
            2*Mathf.Rad2Deg*Mathf.Atan(Mathf.Tan(angle*.5f*Mathf.Deg2Rad)/Magnification)-2*Mathf.Clamp01(1-(Time.time-defenseTime)*8)*(absorbed?1:0)-recoil*18;
    }
    public partial class HunterHUD
    {
        bool harbourHints;
        // Keep the shortcut panel clear of the hands, even after a Game view resize.
        internal void ArrangeHarbourHints()
        {
            harbourHints = true;
            var hints = battle.Q("hints");
            if (hints == null) return;
            hints.style.right = StyleKeyword.Auto;
            hints.style.width = 456;
            void PositionHints(float width)
            {
                bool stack = width < 1180;
                hints.style.left = stack ? 24 : 271;
                hints.style.bottom = stack ? 161 : 25;
            }
            PositionHints(battle.resolvedStyle.width);
            battle.RegisterCallback<GeometryChangedEvent>(e => PositionHints(e.newRect.width));
        }
    }

    [DefaultExecutionOrder(-10)]
    public sealed class HarbourView : MonoBehaviour
    {
        [Range(52,90)] public float 垂直视角=56.5f;
        [Range(-15,20)] public float 入场仰角=6.8f;
        public Camera 预览相机;
        public Light[] 区域灯;
        // A serialized scene dependency keeps Resources.Load on first equip
        // from loading the whole animation set in the middle of a frame.
        [Tooltip("随场景加载的第一人称预制体。只保留资源引用，不生成实例。")]
        public GameObject[] 入场预载;
        [Header("灰潮港写实增强（仅影响灰潮港）")]
        public bool 启用写实增强 = true;
        public UniversalRenderPipelineAsset 写实管线资产;
        public Volume 写实后期体积;
        RenderPipelineAsset previousPipeline;
        bool pipelineOverridden;
        Hunter hunter;
        float nextCheck;
        void Awake()
        {
            if(预览相机) 预览相机.enabled=false;
        }
        void OnEnable()
        {
            ApplyHarbourPipelineOverride();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
        }
        void OnDisable()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
#endif
            RestoreHarbourPipelineOverride();
        }
        void OnDestroy()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
#endif
            RestoreHarbourPipelineOverride();
        }
#if UNITY_EDITOR
        void OnPlayModeChanged(UnityEditor.PlayModeStateChange state)
        {
            if (state == UnityEditor.PlayModeStateChange.ExitingPlayMode || state == UnityEditor.PlayModeStateChange.EnteredEditMode)
                RestoreHarbourPipelineOverride();
        }
#endif
        void ApplyHarbourPipelineOverride()
        {
            if (!Application.isPlaying) return;
            if (写实后期体积) 写实后期体积.enabled = 启用写实增强;
            if (!启用写实增强 || !写实管线资产) return;
            if (!pipelineOverridden && QualitySettings.renderPipeline != 写实管线资产)
            {
                previousPipeline = QualitySettings.renderPipeline;
                QualitySettings.renderPipeline = 写实管线资产;
                pipelineOverridden = true;
            }
        }
        void RestoreHarbourPipelineOverride()
        {
            if (!pipelineOverridden) return;
            if (QualitySettings.renderPipeline == 写实管线资产)
                QualitySettings.renderPipeline = previousPipeline;
            previousPipeline = null;
            pipelineOverridden = false;
        }
        void Start()
        {
            ApplyHarbourPipelineOverride();
            hunter=Hunter.Current;
            if(!hunter || hunter.gameObject.scene!=gameObject.scene){enabled=false;return;}
            hunter.BaseFov = 垂直视角;
            hunter.HarbourArrival(入场仰角);
            if (hunter.TryGetComponent<HunterHUD>(out var hud)) hud.ArrangeHarbourHints();
            var eye=hunter.eye;
            eye.clearFlags=CameraClearFlags.Skybox;
            eye.farClipPlane=2200;
            eye.nearClipPlane=.05f;
            eye.allowHDR=true;
            var cameraData=eye.GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing=true;
            cameraData.dithering=true;
            if (启用写实增强 && 写实管线资产)
            {
                eye.allowMSAA=false;
                eye.allowDynamicResolution=false;
                cameraData.SetRenderer(0);
                cameraData.antialiasing=AntialiasingMode.TemporalAntiAliasing;
                cameraData.taaSettings.quality=TemporalAAQuality.High;
                cameraData.taaSettings.baseBlendFactor=0.88f;
                cameraData.taaSettings.varianceClampScale=0.92f;
                cameraData.taaSettings.contrastAdaptiveSharpening=0.18f;
            }
            else
            {
                cameraData.antialiasing=AntialiasingMode.SubpixelMorphologicalAntiAliasing;
                cameraData.antialiasingQuality=AntialiasingQuality.High;
                if(hunter.arena.TryGetComponent<Volume>(out var v))
                {
                    if(v.profile.TryGet<Bloom>(out var bloom)){bloom.intensity.Override(.235f);bloom.threshold.Override(.98f);bloom.scatter.Override(.69f);}
                    if(v.profile.TryGet<ColorAdjustments>(out var color)){color.contrast.Override(9);color.saturation.Override(-11);}
                }
            }
        }
#if UNITY_EDITOR
        public void GoToInEditor(Vector3 feet,float yaw,float elevation)
        {
            if(!hunter)return;
            if(hunter.Driving)hunter.ResumeWalking(feet+Vector3.up*.09f,Quaternion.Euler(0,yaw,0));
            hunter.HarbourMove(feet+Vector3.up*.09f,Quaternion.Euler(0,yaw,0),elevation);
            nextCheck=0;
        }
#endif
        void LateUpdate()
        {
            if(!hunter||!hunter.eye)return;
            if(!hunter.Driving&&!hunter.ThirdPersonPreview)hunter.eye.fieldOfView=hunter.HarbourFov(垂直视角);
            if(!hunter.Driving&&hunter.health>0&&hunter.transform.position.y < -7.05f)
            {
                hunter.HarbourMove(hunter.arena.spawnPosition,hunter.arena.EntryRotation,入场仰角);
                hunter.Notice("已自动返回岸边");
                nextCheck=0;
            }
            if(Time.unscaledTime<nextCheck)return;
            nextCheck=Time.unscaledTime+.23f;
            Vector3 pos=hunter.eye.transform.position;
            foreach(var lamp in 区域灯)
            {
                if(!lamp)continue;
                bool lit=(lamp.transform.position-pos).sqrMagnitude<(lamp.enabled?9409f:8100f);
                if(lamp.enabled!=lit)lamp.enabled=lit;
            }
        }
    }
}


