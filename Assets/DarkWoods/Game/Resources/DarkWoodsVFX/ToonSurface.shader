Shader "DarkWoods/Toon Surface"
{
    Properties
    {
        [MainTexture] _BaseMap("基础贴图", 2D) = "white" {}
        [MainColor] _BaseColor("基础色", Color) = (1, 1, 1, 1)
        _ShadowTint("暗部色调", Color) = (0.46, 0.50, 0.64, 1)
        _ShadowStep("明暗分界", Range(0.0, 1.0)) = 0.42
        _ShadowFeather("分界柔化", Range(0.002, 0.25)) = 0.04
        _MidBand("中灰阶梯强度", Range(0.0, 1.0)) = 0.35
        [NoScaleOffset] _BumpMap("法线贴图", 2D) = "bump" {}
        _BumpScale("法线强度", Float) = 1.0
        _Metallic("金属度", Range(0.0, 1.0)) = 0.1
        _Smoothness("光滑度", Range(0.0, 1.0)) = 0.45
        _SpecColor("高光色", Color) = (1, 1, 1, 1)
        _SpecStep("高光色块阈值", Range(0.1, 0.995)) = 0.86
        _RimColor("边缘光颜色", Color) = (0.76, 0.88, 1.0, 1)
        _RimPower("边缘光锐度", Range(0.5, 8.0)) = 3.2
        _RimStrength("边缘光强度", Range(0.0, 2.0)) = 0.34
        _OutlineColor("描边颜色", Color) = (0.04, 0.05, 0.08, 1)
        _OutlineWidth("描边宽度", Range(0.0, 0.03)) = 0.0045
        [HDR] _EmissionColor("自发光", Color) = (0, 0, 0, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadowTint;
            half _ShadowStep;
            half _ShadowFeather;
            half _MidBand;
            half _BumpScale;
            half _Metallic;
            half _Smoothness;
            half4 _SpecColor;
            half _SpecStep;
            half4 _RimColor;
            half _RimPower;
            half _RimStrength;
            half4 _OutlineColor;
            half _OutlineWidth;
            half4 _EmissionColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ToonForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma shader_feature_local _NORMALMAP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                half fogFactor : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.normalWS = nrm.normalWS;
                o.tangentWS = float4(nrm.tangentWS, v.tangentOS.w);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 albedo = tex.rgb * _BaseColor.rgb;

                float3 n = normalize(i.normalWS);
                #ifdef _NORMALMAP
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                float3 t = normalize(i.tangentWS.xyz);
                float3 b = cross(n, t) * i.tangentWS.w;
                n = normalize(nTS.x * t + nTS.y * b + nTS.z * n);
                #endif

                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                float3 lightDir = length(mainLight.direction) > 0.001 ? normalize(mainLight.direction) : normalize(float3(0.45, 0.78, -0.42));

                half ndotl = dot(n, lightDir) * 0.5h + 0.5h;
                half litSignal = ndotl * lerp(0.38h, 1.0h, mainLight.shadowAttenuation);

                half f = max(_ShadowFeather, 0.002h);
                half mainBand = smoothstep(_ShadowStep - f, _ShadowStep + f, litSignal);
                half midStep = saturate(_ShadowStep + 0.24h);
                half midBand = smoothstep(midStep - f, midStep + f, litSignal);
                half cel = lerp(mainBand, (mainBand * 0.65h + midBand * 0.35h), _MidBand);

                half3 ambient = max(SampleSH(n), half3(0.26h, 0.28h, 0.34h));
                half3 keyColor = max(mainLight.color, half3(0.75h, 0.77h, 0.82h));
                half3 shadowColor = albedo * _ShadowTint.rgb * (0.62h + ambient * 0.55h);
                half3 litColor = albedo * (ambient * 0.35h + keyColor * 1.05h);
                half3 color = lerp(shadowColor, litColor, cel);

                // Cel specular band
                float3 halfDir = normalize(lightDir + viewDir);
                half ndoth = saturate(dot(n, halfDir));
                half specPower = exp2(2.0h + _Smoothness * 7.0h);
                half specRaw = pow(ndoth, specPower);
                half specMask = smoothstep(_SpecStep - 0.04h, _SpecStep + 0.04h, specRaw) * mainBand * mainLight.shadowAttenuation;
                half specScale = lerp(0.22h, 0.95h, saturate(_Smoothness * 0.7h + _Metallic * 0.65h));
                color += _SpecColor.rgb * keyColor * (specMask * specScale);

                // Additional point/spot lights with cel step
                #ifdef _ADDITIONAL_LIGHTS
                uint extraCount = GetAdditionalLightsCount();
                for (uint li = 0u; li < extraCount; ++li)
                {
                    Light add = GetAdditionalLight(li, i.positionWS);
                    half aNdotL = saturate(dot(n, add.direction));
                    half aBand = smoothstep(0.18h, 0.28h, aNdotL) * add.distanceAttenuation * add.shadowAttenuation;
                    color += albedo * add.color * (aBand * 0.65h);
                }
                #endif

                // Cel rim light
                half fresnel = pow(1.0h - saturate(dot(n, viewDir)), _RimPower);
                half rimMask = smoothstep(0.45h, 0.58h, fresnel) * lerp(0.35h, 1.0h, mainBand);
                color += _RimColor.rgb * (rimMask * _RimStrength);

                color += _EmissionColor.rgb;
                color = MixFog(color, i.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex VertShadow
            #pragma fragment FragShadow
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings VertShadow(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                posWS = ApplyShadowBias(posWS, nWS, _LightDirection);
                o.positionCS = TransformWorldToHClip(posWS);
                #if UNITY_REVERSED_Z
                o.positionCS.z = min(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                o.positionCS.z = max(o.positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return o;
            }
            half4 FragShadow(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex VertDepth
            #pragma fragment FragDepth
            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings VertDepth(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half FragDepth(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex VertDN
            #pragma fragment FragDN
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings VertDN(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 FragDN(Varyings i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
    Fallback "Universal Render Pipeline/Lit"
}
