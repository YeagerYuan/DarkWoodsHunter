Shader "DarkWoods/Studio/KV2/Flash"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent"}
        Pass
        {
            Cull Off ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Vertex { float4 vertex:POSITION; float3 normal:NORMAL; float2 texcoord:TEXCOORD0; };
            float4 _KV2Fire;
            struct V {float4 p:SV_POSITION;float2 uv:TEXCOORD0;};
            V vert(Vertex a)
            {
                V o;
                o.p=TransformObjectToHClip(a.vertex.xyz);
                o.uv=a.texcoord.xy*2-1;
                return o;
            }
            float4 frag(V i):SV_Target
            {
                float r=length(i.uv);
                float a=atan2(i.uv.y,i.uv.x);
                float lobe=.68+.22*sin(5*a+9*r)+.14*sin(13*a-18*r);
                float plume=saturate(1-r*1.22/max(lobe,.12));
                float core=exp(-30*r*r);
                float glow=1.9*plume*plume+6.4*core;
                return float4(glow.xxx*_KV2Fire.w,0);
            }
            ENDHLSL
        }
    }
}
