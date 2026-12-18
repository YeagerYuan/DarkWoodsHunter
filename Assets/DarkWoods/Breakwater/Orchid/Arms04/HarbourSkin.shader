Shader "DarkWoods/Harbour Arms 04"
{
    Properties
    {
        [MainTexture] _BaseMap("皮肤与指甲", 2D) = "white" {}
        _DetailMap("法线 RGB · 光滑度 A", 2D) = "bump" {}
        _NormalStrength("肌理强度", Range(0,1.5)) = .8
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
            #include "../UTLProjection.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_DetailMap);
            SAMPLER(sampler_DetailMap);
            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _Fill;
                half _NormalStrength;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half visibility : TEXCOORD3;
                half4 tangentWS : TEXCOORD4;
            };

            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float4 tangent : TANGENT, float2 uv : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = UTLPositionCS(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.tangentWS = half4(TransformObjectToWorldDir(tangent.xyz), tangent.w * GetOddNegativeScale());
                o.uv = uv;
                o.visibility = color.a;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                half4 detail = SAMPLE_TEXTURE2D(_DetailMap, sampler_DetailMap, i.uv);
                half3 normalTS = detail.rgb * 2.0h - 1.0h;
                normalTS.xy *= _NormalStrength;
                half3 n = NormalizeNormalPerPixel(i.normalWS);
                half3 t = SafeNormalize(i.tangentWS.xyz - n * dot(n, i.tangentWS.xyz));
                half3 b = cross(n, t) * i.tangentWS.w;
                inputData.normalWS = NormalizeNormalPerPixel(mul(normalTS, half3x3(t, b, n)));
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
                surface.albedo = albedo;
                surface.smoothness = detail.a;
                surface.occlusion = i.visibility;
                surface.alpha = 1;
                half4 lit = UniversalFragmentPBR(inputData, surface);

                // A broad skylight on the overlay restores shape in the harbour's diffuse ambient.
                // The alpha channel tracks local occlusion from the grip and neighbouring fingers.
                half3 normalVS = TransformWorldToViewDir(inputData.normalWS);
                half3 sky = normalize(half3(-.56h,.82h,.30h));
                half3 viewVS = TransformWorldToViewDir(inputData.viewDirectionWS);
                half skyDot = dot(normalVS, sky);
                half wrap = saturate(.28h + .72h * skyDot);
                half edge = Pow4(1-saturate(dot(inputData.normalWS,inputData.viewDirectionWS)));
                half gleam = Pow4(saturate(dot(normalVS, SafeNormalize(sky + viewVS))));
                half3 bounce = albedo * lerp(half3(.17h,.065h,.045h), half3(.94h,1.0h,1.06h), wrap);
                bounce += edge * half3(.038h,.056h,.075h) * wrap;
                bounce += gleam * gleam * (.018h + .12h * detail.a * detail.a);
                half exposure = 1.0h - _Fill * saturate(.53h - .64h * skyDot);
                lit.rgb = lit.rgb * exposure * lerp(.32h,1.0h,i.visibility) + _Fill * bounce * i.visibility;
                return lit;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
