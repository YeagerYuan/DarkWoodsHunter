Shader "DarkWoods/Character Sleeves"
{
    Properties
    {
        [MainTexture] _BaseMap("角色手臂", 2D) = "white" {}
        [MainColor] _BaseColor("颜色", Color) = (1,1,1,1)
        _Fill("近景补光", Range(0,1)) = .48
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
            #pragma vertex Vert
            #pragma shader_feature_local_vertex _UTL_VIEW
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "UTLProjection.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Fill;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half visibility : TEXCOORD3;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = UTLPositionCS(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                o.visibility = color.a;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(i.normalWS);
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                #if defined(_MAIN_LIGHT_SHADOWS_SCREEN)
                    inputData.shadowCoord = ComputeScreenPos(TransformWorldToHClip(i.positionWS));
                #else
                    inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                #endif
                inputData.shadowMask = 1;
                inputData.bakedGI = SampleSH(inputData.normalWS);

                SurfaceData surface = (SurfaceData)0;
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half skin = smoothstep(.04h,.19h,albedo.r-albedo.b);
                surface.albedo = albedo;
                surface.smoothness = lerp(.32h,.39h,skin);
                surface.occlusion = i.visibility;
                surface.alpha = 1;
                half4 lit = UniversalFragmentPBR(inputData, surface);

                // Soft fill for the close-up rig. The vertex alpha stores baked contact visibility.
                half3 normalVS = TransformWorldToViewDir(inputData.normalWS);
                half wrap = saturate(.46h+.54h*dot(normalVS,normalize(half3(-.6h,.8h,.47h))));
                half edge = Pow4(1-saturate(dot(inputData.normalWS,inputData.viewDirectionWS)));
                half3 bounce = albedo * (.14h + .63h * wrap) + edge * half3(.04h,.052h,.06h);
                bounce += albedo * skin * (1-wrap) * half3(.17h,.067h,.05h);
                lit.rgb = lit.rgb * lerp(.44h,1.0h,i.visibility) + _Fill * bounce * i.visibility;
                return lit;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
