Shader "DarkWoods/MegaLightBeam"
{
    // 方塔天井投下来的光束：一个加色混合的方柱体积。沿视线在盒子里采样，边缘柔和，越往下越淡。
    Properties
    {
        [HDR] _Color ("光束颜色", Color) = (0.62, 0.60, 0.54, 1)
        _Density ("浓度", Float) = 0.05
        _BoxMin ("最小点", Vector) = (0, 0, 0, 0)
        _BoxMax ("最大点", Vector) = (1, 1, 1, 0)
        _Falloff ("向下衰减长度", Float) = 85
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "MegaBeam"
            Tags { "LightMode"="UniversalForwardOnly" }
            Blend One One
            ZWrite Off
            Cull Front
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 pos : POSITION; };
            struct Interpolated { float4 pos : SV_POSITION; float3 world : TEXCOORD0; };
            CBUFFER_START(UnityPerMaterial)
                float4 _Color, _BoxMin, _BoxMax;
                float _Density, _Falloff;
            CBUFFER_END

            Interpolated vert(Input v)
            {
                Interpolated o;
                o.world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.world);
                return o;
            }

            half4 frag(Interpolated i) : SV_Target
            {
                float3 ro = _WorldSpaceCameraPos;
                float3 rd = i.world - ro;
                float dist = length(rd);
                rd = rd / max(dist, 0.0001);
                float3 pos01 = step(float3(0.0, 0.0, 0.0), rd);
                float3 rr = (pos01 * 2.0 - 1.0) * max(abs(rd), float3(0.00001, 0.00001, 0.00001));
                float3 t0 = (_BoxMin.xyz - ro) / rr;
                float3 t1 = (_BoxMax.xyz - ro) / rr;
                float3 tn3 = min(t0, t1);
                float3 tf3 = max(t0, t1);
                float tn = max(max(tn3.x, tn3.y), max(tn3.z, 0.0));
                float tf = min(min(tf3.x, tf3.y), min(tf3.z, dist + 0.01));
                float len = max(tf - tn, 0.0);
                float2 c = 0.5 * (_BoxMin.xz + _BoxMax.xz);
                float2 hw = 0.5 * (_BoxMax.xz - _BoxMin.xz);
                float acc = 0.0;
                for (int k = 0; k < 10; k++)
                {
                    float3 q = ro + rd * (tn + len * (k + 0.5) / 10.0);
                    float2 e = abs(q.xz - c) / hw;
                    float edge = saturate(1.0 - max(e.x, e.y));
                    edge = edge * edge * (3.0 - 2.0 * edge);
                    float fall = 0.25 + 0.75 * exp(-max(_BoxMax.y - q.y, 0.0) / _Falloff);
                    acc += edge * fall;
                }
                float a = 1.0 - exp(-acc * 0.1 * len * _Density * 2.0);
                return half4(_Color.rgb * a, 1.0);
            }
            ENDHLSL
        }
    }
}
