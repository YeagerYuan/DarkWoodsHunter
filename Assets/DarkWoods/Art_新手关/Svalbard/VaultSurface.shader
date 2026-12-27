Shader "DarkWoods/Svalbard/ColdSteel"
{
    Properties
    {
        [HideInInspector] _SvalDiffuse("库区返光",2D)="black"{}
        [HideInInspector] _SvalLobe("返光方向",2D)="black"{}
        [MainColor]_BaseColor("漆色", Color) = (1,1,1,1)
        [MainTexture][NoScaleOffset]_Mask("遮蔽 · 凸边 · 挂水 · 细缝",2D)="white"{}
        [NoScaleOffset]_Scars("碰伤与挂水",2D)="gray"{}
        [NoScaleOffset]_Enamel("喷釉与抛光",2D)="gray"{}
        [NoScaleOffset]_Plate("冷轧钢",2D)="gray"{}
        [NoScaleOffset]_NoiseMap("露底与霜蚀",2D)="gray"{}
        [NoScaleOffset]_Cycle("冻融 · 水迹 · 刮痕 · 霜晶",2D)="gray"{}
        [NoScaleOffset]_Linen("苫布",2D)="gray"{}
        [NoScaleOffset]_Masonry("破损混凝土",2D)="gray"{}
        [ToggleUI] _Travel("纹理随设备移动",Float)=0
        [NoScaleOffset]_Registry("印刷与编号",2D)="black"{}
        [NoScaleOffset] _Handling("台面磨痕与盘中遮光",2D)="white"{}
        [Enum(None,0,Assay,1,Drawer,2)] _Bench("台面接地",Float)=0
        [ToggleUI] _Press("近景印版",Float)=0
        _Oxide("旧漆",Range(0,2))=1
        _Frost("结霜",Range(0,2))=1
        _MaskStrength("遮蔽贴图",Range(0,1))=1
        _Lamp("灯罩亮度",Range(0,6))=2
        [Toggle(_VAULT_ROTOR)] _Spin("启用转子",Float)=0
        _Hub("转轴 XY · 弧度每秒 · 起始角", Vector)=(0,4.062,.267,0)
    }
    HLSLINCLUDE
    #pragma target 4.5
    #pragma shader_feature_local_vertex _VAULT_ROTOR
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
    TEXTURE2D(_Mask); SAMPLER(sampler_Mask);
    TEXTURE2D(_Enamel);
    TEXTURE2D(_Registry);
    TEXTURE2D(_Handling);
    TEXTURE2D(_Scars);
    TEXTURE2D(_Plate);
    TEXTURE2D(_NoiseMap);
    TEXTURE2D(_Cycle);
    TEXTURE2D(_Linen);
    TEXTURE2D(_Masonry);
    CBUFFER_START(UnityPerMaterial)
        half4 _BaseColor;
        half _Oxide,_Frost,_MaskStrength,_Lamp;
        float4 _Hub;
        half _Spin, _Travel, _Press, _Bench;
    CBUFFER_END
    #include "VaultLighting.hlsl"
    ENDHLSL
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
            #pragma fragment SteelFrag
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
            #define WEATHER(q) SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,q)
            #define CYCLE(q) SAMPLE_TEXTURE2D(_Cycle,sampler_LinearRepeat,q)
            #define STEEL(q) SAMPLE_TEXTURE2D(_Plate,sampler_LinearRepeat,q)
            #include "Surface.hlsl"
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags{"LightMode"="ShadowCaster"}
            ZWrite On ColorMask 0
            HLSLPROGRAM
            #pragma vertex ShadowVertex
            #pragma fragment Shadow
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            float3 _LightDirection,_LightPosition;
            float4 ShadowVertex(VaultVertex a):SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(a); VaultTurn(a);
                float3 w=TransformObjectToWorld(a.pos.xyz),n=TransformObjectToWorldNormal(a.normal.xyz);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 l=normalize(_LightPosition-w);
                #else
                    float3 l=_LightDirection;
                #endif
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w,n,l)));
            }
            half4 Shadow(float4 cs:SV_POSITION):SV_Target{VaultFade(cs);return 0;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags{"LightMode"="DepthOnly"}
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment Depth
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            float4 DepthVertex(VaultVertex a):SV_POSITION{UNITY_SETUP_INSTANCE_ID(a); VaultTurn(a);return TransformObjectToHClip(a.pos.xyz);}
            float Depth(float4 cs:SV_POSITION):SV_Target{VaultFade(cs);return cs.z;}
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags{"LightMode"="DepthNormals"}
            ZWrite On
            HLSLPROGRAM
            #pragma vertex NormalsVertex
            #pragma fragment Normals
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            struct ViewN{float4 cs:SV_POSITION;half3 n:TEXCOORD0;};
            ViewN NormalsVertex(VaultVertex a){UNITY_SETUP_INSTANCE_ID(a); VaultTurn(a);ViewN o;o.cs=TransformObjectToHClip(a.pos.xyz);o.n=TransformObjectToWorldNormal(a.normal.xyz);return o;}
            half4 Normals(ViewN i):SV_Target
            {
                VaultFade(i.cs);
                half3 n=NormalizeNormalPerPixel(i.n);
                #if defined(_GBUFFER_NORMALS_OCT)
                    return half4(PackFloat2To888(saturate(PackNormalOctQuadEncode(n)*.5+.5)),0);
                #else
                    return half4(n,0);
                #endif
            }
            ENDHLSL
        }
    }
    FallBack Off
}
