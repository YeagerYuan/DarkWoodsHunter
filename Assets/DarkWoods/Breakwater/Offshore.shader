Shader "Breakwater/Cloud bank"
{
    Properties{[NoScaleOffset] _Banks("Cloud bank",2D)="gray"{} [NoScaleOffset] _Tidal("Cloud noise",2D)="gray"{}}
    SubShader{
        Tags{"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline"}
        Cull Off ZWrite Off
        Pass{
            HLSLPROGRAM
            #pragma vertex cloudVertex
            #pragma fragment clouds
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Tidal); SAMPLER(sampler_Tidal);
            TEXTURE2D(_Banks); SAMPLER(sampler_Banks);
            struct V {float4 p:SV_POSITION;float3 dir:TEXCOORD0;};
            V cloudVertex(float4 p:POSITION)
            {
                V v;v.p=TransformObjectToHClip(p.xyz);v.dir=p.xyz;return v;
            }
            half4 clouds(V i):SV_Target{
                float3 n=normalize(i.dir);
                float h=saturate(n.y);
                float2 uv=float2(.5-atan2(n.z,n.x)*.15915494,.5+asin(h)*.31830989);
                float2 dx=ddx(uv),dy=ddy(uv);
                dx.x-=round(dx.x);dy.x-=round(dy.x);
                half3 dome=SAMPLE_TEXTURE2D_GRAD(_Banks,sampler_Banks,uv,dx,dy).rgb;
                float toward=saturate(dot(n,normalize(float3(.85,.20,-.49))));
                float3 low=half3(.486,.57,.645)+half3(.42,.288,.178)*pow(toward,6);
                half3 tone=dome*half3(.591,.681,.788);
                float3 layer=lerp(low,tone,smoothstep(.002,.43,h)*.91);
                layer+=smoothstep(.007,.26,h)*pow(toward,26)*half3(.63,.439,.245);
                return half4(layer,1);
            }
            ENDHLSL
        }
    }
}
