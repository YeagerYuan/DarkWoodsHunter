Shader "DarkWoods/修普诺斯塔/门内远景"
{
    Properties { _BaseMap ("封存库门内取景", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" "RenderType"="Opaque" }
        Pass
        {
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            struct Frame { float4 clip : SV_POSITION; float3 world : TEXCOORD0; float2 door : TEXCOORD1; };
            Frame vert(float4 pos : POSITION)
            {
                Frame o;
                o.world=TransformObjectToWorld(pos.xyz);
                o.clip=TransformWorldToHClip(o.world);
                o.door=pos.xy;
                return o;
            }
            half4 frag(Frame i) : SV_Target
            {
                // Reproject the tower's entrance view onto the far end of the short airlock.
                float3 v=i.world-GetCameraPositionWS();
                float3 q=mul((float3x3)unity_WorldToObject,v);
                q.xy*=float2(5.1,5.34);
                float2 ray=q.xy/max(.05,q.z);
                float2 plane=i.door*float2(5.1,5.34)+float2(0,.81);
                float2 p=(plane+ray*13.0)/17;
                float2 uv=.5+float2(p.x,p.y*.988-.155)/max(.1,.988+p.y*.155)/float2(1.89,1.063);
                float edge=smoothstep(.0,.095,min(min(uv.x,uv.y),min(1-uv.x,1-uv.y)));
                half3 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,saturate(uv)).rgb;
                half3 light=half3(.052,.106,.14)*(1.0-.5*abs(i.door.x));
                return half4(lerp(light,c*1.17+half3(.008,.018,.025),edge),1);
            }
            ENDHLSL
        }
    }
}
