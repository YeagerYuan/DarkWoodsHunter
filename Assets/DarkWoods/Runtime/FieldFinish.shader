Shader "DarkWoods/Vertex Finish"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Input { float4 position:POSITION; float3 normal:NORMAL; float4 color:COLOR; };
            struct Varying { float4 position:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1; float4 color:COLOR; };
            Varying vert(Input v){Varying o;o.world=TransformObjectToWorld(v.position.xyz);o.position=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(v.normal);o.color=v.color;return o;}
            half4 frag(Varying i):SV_Target {
                Light l=GetMainLight();
                float3 n=normalize(i.normal);
                float3 v=normalize(GetWorldSpaceViewDir(i.world));
                half ndl=dot(n,l.direction)*0.5h+0.5h;
                half cel=smoothstep(0.40h,0.46h,ndl)*0.7h+smoothstep(0.66h,0.72h,ndl)*0.3h;
                half3 amb=max(SampleSH(n),half3(0.20h,0.22h,0.28h));
                half3 darkCol=i.color.rgb*half3(0.48h,0.52h,0.66h)*(0.55h+amb*0.6h);
                half3 litCol=i.color.rgb*(amb*0.42h+l.color*0.95h);
                half3 col=lerp(darkCol,litCol,cel);
                half spec=smoothstep(0.84h,0.88h,pow(saturate(dot(n,normalize(l.direction+v))),24.0h))*cel;
                half rim=smoothstep(0.48h,0.60h,pow(1.0h-saturate(dot(n,v)),3.0h))*lerp(0.35h,1.0h,cel);
                return half4(col+l.color*(spec*0.32h)+half3(0.75h,0.86h,1.0h)*(rim*0.24h),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    Fallback "Standard"
}
