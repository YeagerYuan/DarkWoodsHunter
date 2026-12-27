Shader "DarkWoods/HypnosRuins/LeviathanStormBreakers"
{
    Properties { _Plume ("Elapsed / power", Vector) = (0,1,0,0) }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-4" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            ZWrite Off Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Plume;
            CBUFFER_END
            struct V { float4 clip:SV_POSITION; float2 disc:TEXCOORD0; half2 tint:TEXCOORD1; };
            // Reuse the storm's seeded quads as ballistic spray. The front breaks into fine streaks.
            V vert(float3 seed:POSITION,float2 uv:TEXCOORD0)
            {
                float s=frac(dot(seed,float3(37.3,86.1,107.9)));
                float phi=6.2831853*seed.x;
                float2 radial=float2(cos(phi),sin(phi));
                float t=max(0,_Plume.x-.32*seed.y-.18*seed.z);
                float lift=pow(seed.z,2)*(.78+.22*sin(9*phi));
                float duration=.62+1.3*lift+.3*seed.y;
                float u=saturate(t/duration);
                float h=4*u*(1-u)*(2.2+21*lift)*_Plume.y;
                float spread=(4+12*seed.y+(10+14*s)*t)*(1-.26*lift);
                float3 p=float3(radial.x*spread,h,radial.y*spread-t*3);
                float3 eye=SafeNormalize(TransformWorldToObject(GetCameraPositionWS())-p);
                float3 velocity=float3(radial.x,2.9*(1-2*u),radial.y-.18);
                float3 side=SafeNormalize(cross(eye,velocity));
                float3 axis=cross(side,eye);
                float radius=.03+.14*s*s+.35*(1-lift)*pow(s,6);
                float2 disc=2*uv-1;
                p+=radius*(disc.x*side+disc.y*axis*(1+abs(1-2*u)*(1.5+s*4)));
                V o;
                o.clip=TransformObjectToHClip(p);
                o.disc=disc;
                o.tint=half2((.56+.44*seed.y),smoothstep(.0,.07,u)*(1-smoothstep(.74,1,u))*(.69-.3*s));
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half edge=saturate(1-dot(i.disc,i.disc));
                return half4(half3(.79,.95,1.0)*i.tint.x,edge*i.tint.y);
            }
            ENDHLSL
        }
    }
}
