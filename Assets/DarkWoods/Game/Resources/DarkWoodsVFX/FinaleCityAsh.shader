Shader "DarkWoods/Finale City Ash"
{
    Properties
    {
        _Noise("Turbulence", 2D) = "white" {}
        _Timecode("Seconds", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+10" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Cull Off ZWrite Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Timecode;
            CBUFFER_END
            TEXTURE2D(_Noise);
            SAMPLER(sampler_Noise);

            struct Input
            {
                float3 start : POSITION;
                float4 birth : TEXCOORD0;
                float4 motion : TEXCOORD1;
                float2 type : TEXCOORD2;
            };
            struct Output
            {
                float4 pos : SV_POSITION;
                float4 uv : TEXCOORD0;
                float4 state : TEXCOORD1;
            };

            Output Vert(Input v)
            {
                Output o;
                float dt = _Timecode - v.birth.z;
                float t = saturate(dt / v.type.x);
                float seed = v.birth.w;
                float kind = v.type.y;
                float2 q = v.birth.xy;
                float3 center = v.start;
                float3 speed = v.motion.xyz;
                float size = v.motion.w;
                float a = seed * 6.283;
                float3 right = UNITY_MATRIX_V[0].xyz;
                float3 up = UNITY_MATRIX_V[1].xyz;
                if (dt <= 0 || t >= 1)
                {
                    size = 0;
                }
                else if (kind < .5)
                {
                    center += speed * (1 - exp(-1.04 * dt));
                    center += float3(2.8, 3.1 + seed * 2.8, -.7) * dt;
                    size *= .18 + .77 * (1 - exp(-2.1 * dt)) + .84 * t;
                    a += dt * (.23 + .21 * seed);
                }
                else if (kind < 2.5)
                {
                    center += speed * (1 - exp(-.48 * dt)) / .48;
                    center.y -= 7.1 * dt * dt;
                    if (kind < 1.5)
                    {
                        float3 tail = speed * exp(-.48 * dt) - float3(0,14.2 * dt,0);
                        right = SafeNormalize(cross(tail, GetWorldSpaceNormalizeViewDir(center)));
                        up = tail * .15;
                        a = 0;
                    }
                    else a += dt * 4.1;
                }
                else
                {
                    center += speed * dt + .16 * sin(a + dt * float3(2.3,1.9,2.8));
                    a += dt;
                    size *= smoothstep(.42, 1.97, distance(_WorldSpaceCameraPos, center));
                }
                float s, c;
                sincos(a, s, c);
                float2 rotated = float2(c*q.x - s*q.y, s*q.x + c*q.y);
                float3 offset = right * rotated.x + up * rotated.y;
                o.pos = TransformWorldToHClip(center + offset * size);
                o.uv = float4(q,seed,rotated.y);
                o.state = float4(t,dt,kind,ComputeFogFactor(o.pos.z));
                return o;
            }

            half4 Frag(Output i) : SV_Target
            {
                float2 q = i.uv.xy;
                float seed = i.uv.z;
                float t = i.state.x;
                float dt = i.state.y;
                float kind = i.state.z;
                float fade = saturate((1 - t) * 3.2);
                float3 color;
                float alpha;
                if (kind < .5)
                {
                    // Advect noise at successively smaller scales. The cooler, pale
                    // upper edges stay visible against the denser shadowed column.
                    float2 p = q * .036 + seed;
                    float2 detail = 0;
                    float weight = .51;
                    [unroll]
                    for (int k = 0; k < 5; k++)
                    {
                        detail += weight * SAMPLE_TEXTURE2D(_Noise,sampler_Noise,p).rg;
                        p = mul(float2x2(1.71,1.04,-1.04,1.71), p) + float2(0,dt*.019);
                        weight *= .51;
                    }
                    float body = 1 - length(q) + (detail.r - .5) * .92;
                    alpha = smoothstep(.07,.42,body) * fade * saturate(1 - dot(q,q)) * .81;
                    float light = saturate(.45 + i.uv.w * .63 + detail.g - detail.r - body * .22);
                    color = lerp(float3(.033,.029,.031), float3(.47,.425,.37),light);
                    float heat = saturate(body + detail.g - dt * 1.02);
                    color += float3(2.8,.61,.072) * heat * heat;
                }
                else if (kind < 1.5)
                {
                    float core = saturate(1 - abs(q.x)) * (.5 + .5 * q.y) * fade;
                    return half4(float3(4,1.47,.23) * core * exp(-1.76 * t),0);
                }
                else
                {
                    float cut = abs(q.x + q.y * (seed-.5)) + abs(q.y) * 1.41;
                    alpha = saturate((1 - cut) * 4) * fade;
                    color = lerp(float3(.047,.043,.038),float3(.41,.385,.31),seed * seed);
                    if (kind > 2.5) alpha *= .64;
                }
                return half4(MixFog(color,i.state.w) * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
