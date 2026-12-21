Shader "DarkWoods/Nexus Field"
{
    Properties { _Power("Charge", Float)=1  _Pulse("Impact", Float)=0 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
              float _Power, _Pulse;
            CBUFFER_END
            struct Varying { float4 p:SV_POSITION;float3 local:TEXCOORD0;float3 world:TEXCOORD1;float3 normal:TEXCOORD2; };
            Varying vert(float4 p:POSITION, float3 n:NORMAL)
            {
                Varying o;
                o.local=p.xyz;o.world=TransformObjectToWorld(p.xyz);
                o.p=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(n);
                return o;
            }
            half4 frag(Varying i):SV_Target
            {
                float3 normal=normalize(i.normal);
                float3 local=normalize(i.local);
                float rim=pow(1-saturate(dot(normal,GetWorldSpaceNormalizeViewDir(i.world))),2);
                float scan=pow(saturate(.5+.5*cos(local.y*16-_Time.y*3.5)),18);
                float grooves=pow(saturate(.5+.5*cos(atan2(local.z,local.x)*20)),32);
                float band=smoothstep(.94,.98,cos(local.y*26));
                float gridMask=max(grooves,band);
                float3 tint=lerp(float3(.96,.29,.036),float3(.015,.57,.99),_Power);
                float3 color=lerp(float3(.014,.067,.135),tint,.14+rim+.27*scan);
                color+=tint*(1.5*rim+.46*gridMask+.18*scan)+_Pulse*.64;
                float alpha=saturate(.34+rim*.95+.088*gridMask+.22*scan+.23*_Pulse);
                return half4(color,alpha);
            }
            ENDHLSL
        }
    }
}
