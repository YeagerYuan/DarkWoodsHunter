Shader "DarkWoods/Toon Lava"
{
    Properties
    {
        _CrustColor("冷却岩浆壳色", Color) = (0.14, 0.04, 0.03, 1)
        _MidColor("流动橙红岩浆色", Color) = (1.0, 0.26, 0.03, 1)
        [HDR] _HotColor("灼热核心岩浆色", Color) = (2.6, 1.45, 0.22, 1)
        _FlowSpeed("流动速度", Vector) = (0.32, 0.18, -0.21, 0.27)
        _Scale("纹理密度", Float) = 1.15
        _WaveHeight("表面波动高度", Range(0.0, 0.15)) = 0.025
        _WaveSpeed("表面波动频率", Float) = 2.4
        _EdgeWidth("边缘高亮宽度", Range(0.01, 0.35)) = 0.09
    }

    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _CrustColor;
            half4 _MidColor;
            half4 _HotColor;
            float4 _FlowSpeed;
            float _Scale;
            float _WaveHeight;
            float _WaveSpeed;
            float _EdgeWidth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ToonLavaForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash21(i);
                float b = Hash21(i + float2(1.0, 0.0));
                float c = Hash21(i + float2(0.0, 1.0));
                float d = Hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.52;
                for (int k = 0; k < 3; k++)
                {
                    v += ValueNoise(p) * amp;
                    p = p * 2.03 + float2(17.1, 31.7);
                    amp *= 0.5;
                }
                return v;
            }

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float topMask = saturate(v.normalOS.y);
                float ripple = sin(posWS.x * 2.6 + _Time.y * _WaveSpeed) * cos(posWS.z * 2.3 - _Time.y * _WaveSpeed * 0.8);
                posWS.y += ripple * _WaveHeight * topMask;
                o.positionWS = posWS;
                o.positionCS = TransformWorldToHClip(posWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float t = _Time.y;
                float3 an = abs(normalize(i.normalWS));
                float2 worldUV = an.y >= max(an.x, an.z) ? i.positionWS.xz : (an.x > an.z ? i.positionWS.zy : i.positionWS.xy);
                worldUV *= max(0.1, _Scale);

                float2 warp = float2(
                    Fbm(worldUV * 0.8 + t * _FlowSpeed.xy),
                    Fbm(worldUV * 0.8 + t * _FlowSpeed.zw + float2(5.2, 1.3))
                );
                float n1 = Fbm(worldUV + warp * 1.35 + t * _FlowSpeed.xy * 0.7);
                float n2 = Fbm(worldUV * 1.8 - warp * 0.9 + t * _FlowSpeed.zw * 0.9);
                float heat = saturate(n1 * 0.68 + n2 * 0.42);

                half crustToMid = smoothstep(0.39h, 0.43h, (half)heat);
                half midToHot = smoothstep(0.64h, 0.68h, (half)heat);
                half pulse = 0.90h + 0.14h * sin(t * 3.4h + heat * 6.0h);
                half inkLine = smoothstep(0.35h, 0.39h, (half)heat) * (1.0h - smoothstep(0.39h, 0.42h, (half)heat));

                half3 col = lerp(_CrustColor.rgb, _MidColor.rgb * 1.15h, crustToMid);
                col = lerp(col, _HotColor.rgb * pulse, midToHot);
                col = lerp(col, half3(0.04h, 0.01h, 0.01h), inkLine * 0.75h);

                float2 rim = min(i.uv, 1.0 - i.uv);
                float edge = 1.0 - smoothstep(0.0, max(0.005, _EdgeWidth), min(rim.x, rim.y));
                half edgeBand = smoothstep(0.35h, 0.55h, (half)edge);
                col = lerp(col, _HotColor.rgb * 0.95h, edgeBand * 0.55h);

                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0h);
            }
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
}
