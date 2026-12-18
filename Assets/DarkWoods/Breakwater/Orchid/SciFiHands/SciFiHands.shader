Shader "DarkWoods/Sci-Fi Hands"
{
    Properties
    {
        [MainTexture] _BaseMap("底色", 2D) = "white" {}
        [MainColor] _BaseColor("颜色", Color) = (1,1,1,1)
        [Normal] _BumpMap("法线", 2D) = "bump" {}
        _BumpScale("法线强度", Float) = 1
        _MetallicGlossMap("金属度与光滑度", 2D) = "white" {}
        _Smoothness("光滑度", Range(0,1)) = 1
        _OcclusionMap("遮蔽", 2D) = "white" {}
        _OcclusionStrength("遮蔽强度", Range(0,1)) = 1
        _EmissionMap("自发光", 2D) = "black" {}
        [HDR] _EmissionColor("发光颜色", Color) = (1,1,1,1)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 3.5
            #pragma vertex HandsVertex
            #pragma fragment LitPassFragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #define _NORMALMAP 1
            #define _METALLICSPECGLOSSMAP 1
            #define _OCCLUSIONMAP 1
            #define _EMISSION 1
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitInput.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"

            Varyings HandsVertex(Attributes input)
            {
                Varyings output = LitPassVertex(input);
                // Match the demo's 70 degree horizontal lens only for the view model.
                // Cap magnification at 16:9 so wider displays retain the full height.
                float aspect = abs(UNITY_MATRIX_P._m11 / UNITY_MATRIX_P._m00);
                float focal = min(1.0, (16.0 / 9.0) / aspect) / tan(radians(35.0));
                output.positionCS.xy *= focal / abs(UNITY_MATRIX_P._m00);
                return output;
            }
            ENDHLSL
        }
    }
}
