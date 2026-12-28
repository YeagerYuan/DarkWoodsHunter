Shader "DarkWoods/Finale/SonnyContact"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" }
        Pass
        {
            Offset -1,-1
            ZWrite Off
            Blend Zero SrcColor
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Shade
            #pragma editor_sync_compilation
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Landing;
            CBUFFER_END
            struct V {float4 clipPos:SV_POSITION;float3 relative:TEXCOORD0;};
            V Vertex(float3 p:POSITION)
            {
                V o;
                o.clipPos=TransformObjectToHClip(p);
                o.relative=p-_Landing.xyz;
                return o;
            }
            half4 Shade(V i):SV_Target
            {
                float3 d=i.relative;
                float2 delta=float2(d.x,d.z+.055)*float2(3.6,3.05);
                float falloff=dot(delta,delta);
                float fa=exp(-falloff*1.4)*.67+exp(-falloff*.42)*.25;
                float mask=(1-smoothstep(.34,.69,abs(d.y)))*_Landing.w;
                return half4(1-mask*fa*float3(1,.98,.94),1);
            }
            ENDHLSL
        }
    }
}