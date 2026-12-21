using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DarkWoods
{
    [Serializable]
    [VolumeComponentMenu("DarkWoods/灰潮港写实增强")]
    [SupportedOnRenderPipeline(typeof(UniversalRenderPipelineAsset))]
    public sealed class HarbourRealismVolume : VolumeComponent, IPostProcessComponent
    {
        [Header("总开关")]
        [Tooltip("启用灰潮港专用写实增强（接触阴影、屏幕空间反射、高度大气雾与逆光散射）。默认关闭，确保非灰潮港关卡零开销。")]
        public BoolParameter enableRealism = new BoolParameter(false);

        [Header("屏幕空间接触阴影 (Contact Shadows)")]
        [Tooltip("近景微阴影强度，用于补齐级联阴影偏差导致的柱脚、轮胎、栏杆、器械接缝悬空感。")]
        public ClampedFloatParameter contactShadowIntensity = new ClampedFloatParameter(0.56f, 0f, 1f);
        [Tooltip("沿太阳光方向屏幕空间追踪的最大世界长度（米）。")]
        public ClampedFloatParameter contactShadowLength = new ClampedFloatParameter(0.45f, 0.05f, 2.0f);
        [Tooltip("接触阴影步进次数。")]
        public ClampedIntParameter contactShadowSteps = new ClampedIntParameter(14, 6, 24);
        [Tooltip("深度厚度容差（米），过大容易产生误遮挡，过小容易漏影。")]
        public ClampedFloatParameter contactShadowThickness = new ClampedFloatParameter(0.09f, 0.02f, 0.45f);
        [Tooltip("接触阴影淡出最远距离（米）。")]
        public MinFloatParameter contactShadowMaxDistance = new MinFloatParameter(52f, 5f);
        [Tooltip("近处排除距离（米），避免第一人称手模/武器出现自阴影伪影。")]
        public ClampedFloatParameter contactShadowNearExclude = new ClampedFloatParameter(0.75f, 0f, 2.5f);
        [Tooltip("接触阴影的冷色环境底色，避免暗部死黑。")]
        public ColorParameter contactShadowTint = new ColorParameter(new Color(0.72f, 0.80f, 0.90f, 1f), false, false, true);

        [Header("屏幕空间反射 (SSR)")]
        [Tooltip("屏幕空间反射总强度。")]
        public ClampedFloatParameter ssrIntensity = new ClampedFloatParameter(0.55f, 0f, 1f);
        [Tooltip("反射追踪最远世界距离（米）。")]
        public ClampedFloatParameter ssrMaxDistance = new ClampedFloatParameter(48f, 4f, 120f);
        [Tooltip("反射线性追踪步数（命中后自动追加二分细化）。")]
        public ClampedIntParameter ssrSteps = new ClampedIntParameter(36, 12, 64);
        [Tooltip("深度命中厚度容差（米）。")]
        public ClampedFloatParameter ssrThickness = new ClampedFloatParameter(0.38f, 0.05f, 1.5f);
        [Tooltip("水平湿润路面/地坪/积水膜反射强度。")]
        public ClampedFloatParameter ssrGroundWetness = new ClampedFloatParameter(0.72f, 0f, 1f);
        [Tooltip("立面潮湿混凝土、金属结构与车体的掠射菲涅尔反射强度。")]
        public ClampedFloatParameter ssrWallGrazing = new ClampedFloatParameter(0.22f, 0f, 1f);
        [Tooltip("屏幕边缘平滑淡出宽度。")]
        public ClampedFloatParameter ssrEdgeFade = new ClampedFloatParameter(0.14f, 0.02f, 0.35f);
        [Tooltip("基于粗糙度/湿度的双边模糊半径（像素）。")]
        public ClampedFloatParameter ssrBlurRadius = new ClampedFloatParameter(1.6f, 0f, 4.0f);
        [Tooltip("在北闸/东码头平面镜积水区域内自动避让的强度，避免双重反射。")]
        public ClampedFloatParameter ssrSuppressNearPlanar = new ClampedFloatParameter(0.75f, 0f, 1f);

        [Header("大气高度雾与逆光散射 (Atmospheric Fog & Sun Shafts)")]
        [Tooltip("大气高度雾与逆光散射总混合权重。")]
        public ClampedFloatParameter atmosIntensity = new ClampedFloatParameter(0.45f, 0f, 1f);
        [Tooltip("海港低层冷雾基色。")]
        public ColorParameter atmosFogColor = new ColorParameter(new Color(0.56f, 0.65f, 0.74f, 1f), false, false, true);
        [Tooltip("高度指数雾基础密度（保持克制，配合灰潮港原有远景雾）。")]
        public ClampedFloatParameter atmosDensity = new ClampedFloatParameter(0.0020f, 0f, 0.02f);
        [Tooltip("高度雾起始距离（米），保证前景通透锐利。")]
        public MinFloatParameter atmosStartDistance = new MinFloatParameter(16f, 0f);
        [Tooltip("海雾基准海拔高度（米）。")]
        public FloatParameter atmosBaseHeight = new FloatParameter(-3.5f);
        [Tooltip("高度衰减系数，越大雾越贴近海面与低层街道。")]
        public ClampedFloatParameter atmosHeightFalloff = new ClampedFloatParameter(0.036f, 0.002f, 0.25f);
        [Tooltip("逆光穿透云雾时的暖色散射光色。")]
        public ColorParameter sunScatterColor = new ColorParameter(new Color(1.0f, 0.85f, 0.66f, 1f), false, false, true);
        [Tooltip("太阳方向米氏前向散射强度。")]
        public ClampedFloatParameter sunScatterIntensity = new ClampedFloatParameter(0.50f, 0f, 1.5f);
        [Tooltip("太阳散射光晕聚拢度。")]
        public ClampedFloatParameter sunScatterPower = new ClampedFloatParameter(5.0f, 1f, 16f);
        [Tooltip("屏幕空间丁达尔体积光束强度。")]
        public ClampedFloatParameter sunShaftIntensity = new ClampedFloatParameter(0.22f, 0f, 1f);
        [Tooltip("屏幕空间体积光束采样步数。")]
        public ClampedIntParameter sunShaftSamples = new ClampedIntParameter(16, 8, 32);
        [Tooltip("天空地平线与逆光柔和融合比例。")]
        public ClampedFloatParameter skyFogInfluence = new ClampedFloatParameter(0.28f, 0f, 1f);

        public bool IsActive() => enableRealism.value && (
            contactShadowIntensity.value > 0.001f ||
            ssrIntensity.value > 0.001f ||
            atmosIntensity.value > 0.001f);

        public bool IsTileCompatible() => false;
    }
}
