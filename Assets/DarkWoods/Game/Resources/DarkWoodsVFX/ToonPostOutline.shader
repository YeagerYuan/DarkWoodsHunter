Shader "DarkWoods/Toon Post Outline"
{
    Properties
    {
        _OutlineColor("轮廓墨线色", Color) = (0.04, 0.05, 0.08, 1)
        _OutlineStrength("轮廓线强度", Range(0.0, 1.0)) = 0.72
        _Thickness("线宽像素", Range(0.5, 2.5)) = 1.0
        _DepthThreshold("深度边缘阈值", Range(0.01, 2.0)) = 0.22
        _NormalThreshold("法线边缘阈值", Range(0.1, 1.5)) = 0.55
        _CelPosterize("全局色阶混合", Range(0.0, 0.6)) = 0.22
        _CelSteps("色阶档数", Range(3.0, 8.0)) = 5.0
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        ZTest Always
        ZWrite Off
        Cull Off

        Pass
        {
            Name "ToonPostOutline"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                half _OutlineStrength;
                float _Thickness;
                float _DepthThreshold;
                float _NormalThreshold;
                half _CelPosterize;
                half _CelSteps;
            CBUFFER_END

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float centerRawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                bool isSky = centerRawDepth <= 0.00001;
                #else
                bool isSky = centerRawDepth >= 0.99999;
                #endif

                half3 col = src.rgb;

                if (!isSky)
                {
                    // Gentle cel luminance banding for non-HDR surfaces (keeps Bloom/emissives crisp)
                    half lum = dot(col, half3(0.2126h, 0.7152h, 0.0722h));
                    if (lum > 0.001h && lum < 1.05h && _CelPosterize > 0.001h)
                    {
                        half stepped = floor(lum * _CelSteps + 0.35h) / _CelSteps;
                        half targetLum = lerp(lum, max(stepped, 0.04h), _CelPosterize);
                        col *= (targetLum / lum);
                    }

                    // Roberts Cross edge detection on depth + view/world normals
                    float2 texel = _BlitTexture_TexelSize.xy * _Thickness;
                    float2 uv0 = uv + float2(-texel.x, -texel.y);
                    float2 uv1 = uv + float2( texel.x,  texel.y);
                    float2 uv2 = uv + float2(-texel.x,  texel.y);
                    float2 uv3 = uv + float2( texel.x, -texel.y);

                    float d0 = LinearEyeDepth(SampleSceneDepth(uv0), _ZBufferParams);
                    float d1 = LinearEyeDepth(SampleSceneDepth(uv1), _ZBufferParams);
                    float d2 = LinearEyeDepth(SampleSceneDepth(uv2), _ZBufferParams);
                    float d3 = LinearEyeDepth(SampleSceneDepth(uv3), _ZBufferParams);
                    float centerEye = LinearEyeDepth(centerRawDepth, _ZBufferParams);

                    float depthDiff = sqrt((d0 - d1) * (d0 - d1) + (d2 - d3) * (d2 - d3));
                    float depthEdge = smoothstep(_DepthThreshold * max(0.35, centerEye * 0.14), _DepthThreshold * max(0.35, centerEye * 0.14) * 1.9, depthDiff);

                    float3 n0 = SampleSceneNormals(uv0);
                    float3 n1 = SampleSceneNormals(uv1);
                    float3 n2 = SampleSceneNormals(uv2);
                    float3 n3 = SampleSceneNormals(uv3);
                    float3 ndA = n0 - n1;
                    float3 ndB = n2 - n3;
                    float normalDiff = sqrt(dot(ndA, ndA) + dot(ndB, ndB));
                    float normalEdge = smoothstep(_NormalThreshold, _NormalThreshold + 0.25, normalDiff);

                    float distanceFade = 1.0 - smoothstep(28.0, 68.0, centerEye);
                    half edge = saturate(max(depthEdge, normalEdge * 0.85)) * _OutlineStrength * (half)distanceFade;
                    col = lerp(col, _OutlineColor.rgb, edge);
                }

                return half4(col, src.a);
            }
            ENDHLSL
        }
    }
}
