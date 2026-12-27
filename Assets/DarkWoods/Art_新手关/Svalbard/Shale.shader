Shader "DarkWoods/Svalbard/Shale"
{
    Properties
    {
        [NoScaleOffset] _Cycle("风化",2D)="gray"{}
        [NoScaleOffset] _Slate("层理与石英",2D)="gray"{}
        [NoScaleOffset] _Cleft("裂隙遮光",2D)="black"{}
        _Pigment("岩色",Color)=(.56,.46,.4,1)
        [HideInInspector] _SvalDiffuse("库区返光",2D)="black"{}
        [HideInInspector] _SvalLobe("返光方向",2D)="black"{}
        [HideInInspector] _Cut("断面编号",Float)=0
        [HideInInspector] _Stratum("矿脉编号",Float)=0
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" "UniversalMaterialType"="Lit"}
        Cull Back
        Pass
        {
            Name "ForwardLit"
            Tags{"LightMode"="UniversalForwardOnly"}
            HLSLPROGRAM
            #pragma vertex VaultVert
            #pragma fragment Fracture
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LIGHT_COOKIES
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma instancing_options renderinglayer
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/ProbeVolumeVariants.hlsl"
            #pragma target 4.5
            #include "VaultLighting.hlsl"
            #include "Shale.hlsl"
            ENDHLSL
        }
        UsePass "DarkWoods/Svalbard/ColdSteel/ShadowCaster"
        UsePass "DarkWoods/Svalbard/ColdSteel/DepthOnly"
        UsePass "DarkWoods/Svalbard/ColdSteel/DepthNormals"
    }
    FallBack Off
}
