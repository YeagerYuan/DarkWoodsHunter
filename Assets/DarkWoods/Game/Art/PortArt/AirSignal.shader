Shader "DarkWoods/Air Signal"
{
    Properties
    {
        _BaseColor("光源色",Color)=(1,0.035,0.018,1)
        [HDR]_EmissionColor("灯光",Color)=(4,.13,.063,1)
        _Jet("推进口",Float)=0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+8" "RenderType"="Transparent" }
        Pass
        {
            Cull Back ZWrite Off Blend One One
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseColor, _EmissionColor;
                float _Jet;
            CBUFFER_END
            struct A {float4 positionOS:POSITION; float3 normalOS:NORMAL;};
            struct V {float4 pos:SV_POSITION; float3 local:TEXCOORD0; half facing:TEXCOORD1; float fog:TEXCOORD2;};
            V vert(A v)
            {
                V o;
                VertexPositionInputs p=GetVertexPositionInputs(v.positionOS.xyz);
                o.pos=p.positionCS;
                o.local=v.positionOS.xyz;
                o.facing=saturate(dot(TransformObjectToWorldNormal(v.normalOS),GetWorldSpaceNormalizeViewDir(p.positionWS)));
                o.fog=ComputeFogFactor(o.pos.z);
                return o;
            }
            half4 frag(V i):SV_Target
            {
                half3 radiance;
                if(_Jet>.5)
                {
                    float falloff=saturate(1.+(i.local.y-.008)*9.7);
                    float ripple=.89+.11*sin(36.*_Time.y+37.*i.local.x+60.*i.local.y);
                    radiance=lerp(half3(.62,.064,.023), half3(1.7,.76,.32),pow(falloff,6.))*i.facing*i.facing*falloff*falloff*ripple;
                }
                else
                {
                    float2 p=i.local.xy/.089;
                    float r=length(p);
                    float ring=exp2(-1550.*pow(abs(r-.39),2.))+.24*exp2(-640.*pow(abs(r-.94),2.));
                    float3 primary=_BaseColor.rgb*_BaseColor.rgb;
                    float hot=exp2(-76.*dot(p,p));
                    float f=(.36+2.37*exp2(-9.*r*r)+.67*ring)*(.55+.45*i.facing);
                    radiance=f*primary+hot*half3(1.,.86,.71)+.032*_EmissionColor.rgb;
                }
                return half4(MixFogColor(radiance,half3(0,0,0),i.fog),0);
            }
            ENDHLSL
        }
    }
}