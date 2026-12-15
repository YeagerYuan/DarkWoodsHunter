Shader "DarkWoods/Orchid Original"
{
    Properties
    {
        [MainTexture] _BaseMap("涂装", 2D) = "white" {}
        [MainColor] _BaseColor("底色", Color) = (1,1,1,1)
        [Toggle(_ARM_SURFACE)] _ArmSurface("手臂贴图", Float) = 0
        [Normal] _BumpMap("法线", 2D) = "bump" {}
        _MetallicGlossMap("金属度与光滑度", 2D) = "white" {}
        _Fill("近景补光", Range(0, 1)) = .56
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma shader_feature_local _ARM_SURFACE
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);
            TEXTURE2D(_MetallicGlossMap);
            SAMPLER(sampler_MetallicGlossMap);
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
                half2 finish : TEXCOORD3;
                #if defined(_ARM_SURFACE)
                half4 tangentWS : TEXCOORD4;
                #endif
            };
            Varyings Vert(float3 position : POSITION, float3 normal : NORMAL, float2 uv : TEXCOORD0, half4 color : COLOR, float4 tangent : TANGENT)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(normal);
                o.uv = uv;
                // Orchid V9 packs metallic and smoothness in vertex R/G.
                o.finish = color.rg;
                #if defined(_ARM_SURFACE)
                o.tangentWS = half4(TransformObjectToWorldDir(tangent.xyz), tangent.w * GetOddNegativeScale());
                #endif
                return o;
            }
            half4 Frag(Varyings i) : SV_Target
            {
                InputData inputData = (InputData)0;
                inputData.positionWS = i.positionWS;
                inputData.normalWS = NormalizeNormalPerPixel(i.normalWS);
                #if defined(_ARM_SURFACE)
                half3 tangent = normalize(i.tangentWS.xyz);
                half3 bitangent = cross(inputData.normalWS, tangent) * i.tangentWS.w;
                half3 detail = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), .72h);
                inputData.normalWS = normalize(mul(detail, half3x3(tangent, bitangent, inputData.normalWS)));
                half4 mask = SAMPLE_TEXTURE2D(_MetallicGlossMap, sampler_MetallicGlossMap, i.uv);
                i.finish = half2(mask.r * .55h, .29h + mask.a * .49h);
                #endif
                inputData.viewDirectionWS = GetWorldSpaceNormalizeViewDir(i.positionWS);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                inputData.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                inputData.shadowMask = 1;
                inputData.bakedGI = SampleSH(inputData.normalWS);
                SurfaceData surface = (SurfaceData)0;
                surface.albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                surface.metallic = i.finish.r;
                surface.smoothness = i.finish.g;
                surface.occlusion = 1;
                surface.alpha = 1;
                half4 lit = UniversalFragmentPBR(inputData, surface);
                // Broad, camera-relative fill for the view model only. Keep the port lighting intact.
                half3 n = TransformWorldToViewDir(inputData.normalWS);
                half3 v = TransformWorldToViewDir(inputData.viewDirectionWS);
                half3 key = normalize(half3(-.65h, .82h, .48h));
                half wrap = saturate(dot(n,key)*.7h+.3h);
                half sheen = pow(saturate(dot(n,normalize(key+v))), 22);
                half rim = Pow4(1-saturate(dot(n,v))) * saturate(n.y+.45h);
                lit.rgb += _Fill * (surface.albedo * (.18h + .68h * wrap) +
                    half3(.86h,.94h,1) * (.16h * rim + .19h * sheen * i.finish.g));
                return lit;
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
