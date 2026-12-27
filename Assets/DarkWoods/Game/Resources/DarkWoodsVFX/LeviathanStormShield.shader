Shader "DarkWoods/HypnosRuins/LeviathanStormShield"
{
    Properties { _Squall("Storm",Range(0,1))=1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+6" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Back Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float _Squall;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float2 uv:TEXCOORD0; float3 w:TEXCOORD1; float3 n:TEXCOORD2; };
            V vert(float3 pos:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                o.w=TransformObjectToWorld(pos);
                o.cs=TransformWorldToHClip(o.w);
                o.uv=uv;o.n=TransformObjectToWorldNormal(pos);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float3 b=float3(i.uv,1-i.uv.x-i.uv.y);
                float hi=max(max(b.x,b.y),b.z);
                float lo=min(min(b.x,b.y),b.z);
                float edgeDistance=abs(hi-(1-lo-hi));
                float aa=max(.008,fwidth(edgeDistance));
                float wire=(1-smoothstep(.01,.052+aa,edgeDistance))*saturate(.085/aa);
                float3 n=normalize(i.n);
                float f=1-saturate(dot(n,GetWorldSpaceNormalizeViewDir(i.w)));
                float rim=f*f;
                float scan=.5+.5*cos(_Time.y*2.2+n.y*9+n.z*3.4);
                float k=(.018+.16*rim+1.63*rim*rim*rim+wire*(.058+rim*.61))*(.78+.24*scan);
                // 核心光晕按视线到球心的最短距离衰减，独眼中心和实际射线判定保持不变。
                float3 toCore=TransformObjectToWorld(float3(0,0,0))-GetCameraPositionWS();
                float d=length(cross(toCore,GetWorldSpaceNormalizeViewDir(i.w)));
                float glow=.48*exp(-d*d*.194)+.22*exp(-d*.42);
                float3 c=float3(.16,.69,1.35)*k+float3(1,.203,.043)*glow;
                return half4(c*_Squall,0);
            }
            ENDHLSL
        }
    }
}
