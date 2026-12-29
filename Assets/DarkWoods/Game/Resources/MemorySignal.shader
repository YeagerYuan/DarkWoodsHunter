Shader "DarkWoods/MemorySignal"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+15" "RenderType"="Transparent" }
        Pass
        {
            Blend One One
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float3 _Origin, _End, _Toward;
            float4 _Fade;
            float _Bezel;
            struct Varyings { float4 position : SV_POSITION; float2 uv : TEXCOORD0; half power : TEXCOORD1; };

            Varyings Vert(float3 seed : POSITION, float2 corner : TEXCOORD0)
            {
                Varyings o;
                if (_Bezel > .5)
                {
                    o.position = TransformObjectToHClip(seed);
                    o.uv = (corner - .5) * float2(.55, .44);
                    o.power = 1;
                    return o;
                }
                float time = _Fade.w;
                float lengthFactor = saturate(_Fade.z / 6);
                float phase = frac(seed.x + time * (1.32 + seed.z * .76) / max(_Fade.z, 2));
                float t = lerp(phase, 1, _Fade.y);
                float envelope = sin(t * PI);
                float3 side = cross(float3(0,1,0), _End - _Origin);
                side *= rsqrt(max(dot(side,side), .001));
                float angle = seed.y * 6.283 + time * 1.3;
                float spread = .011 + (.09 + .33 * pow(seed.z, 8)) * envelope;
                float3 world = lerp(_Origin, _End, t);
                // Approach the glass from the front even when the player stands beside the cabinet.
                float lateral = saturate(1 - dot(_Origin - _End, _Toward) / max(_Fade.z, 1));
                world += _Toward * (2.2 * t * envelope * lengthFactor * lateral);
                world.y += lengthFactor * envelope * (.39 - .59 * cos(t * 5.55 + time * .55))
                    + spread * sin(angle);
                world += side * (.34 * lengthFactor * envelope * sin(t * 6.28 + time * .68) + spread * cos(angle));
                float3 view = TransformWorldToView(world);
                float radius = (.013 + .026 * pow(seed.y, 5)) * clamp(-view.z * .23, .54, 2.2);
                view.xy += corner * radius;
                o.position = mul(UNITY_MATRIX_P, float4(view, 1));
                o.uv = corner;
                o.power = _Fade.x * smoothstep(0, .36, phase) * (1 - _Fade.y)
                    * (.56 + .44 * sin(7 * time + seed.z * 69)) * smoothstep(.4, 1.45, -view.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_Bezel > .5)
                {
                    half2 q = abs(i.uv) - half2(.163, .115);
                    half edge = abs(length(max(q, 0)) + min(max(q.x, q.y), 0) - .016);
                    half light = .53 * exp2(-edge * 54) + 1.65 * exp2(-edge * 290);
                    return half4(half3(1, .68, .19) * light, 0);
                }
                half d = max(abs(i.uv.x), abs(i.uv.y));
                half pixel = 1 - smoothstep(.24, .40, d);
                half bloom = pow(saturate(1 - length(i.uv)), 3);
                return half4((pixel * half3(4.2,3.1,1.08) + bloom * half3(3.4,1.94,.28)) * i.power, 0);
            }
            ENDHLSL
        }
    }
}
