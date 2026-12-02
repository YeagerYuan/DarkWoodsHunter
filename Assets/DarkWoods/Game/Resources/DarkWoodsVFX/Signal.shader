Shader "DarkWoods/Combat Signal"
{
    Properties {
        [HDR] _Tint ("信号颜色", Color) = (1,1,1,1)
        _Surface ("边缘场强", Range(0,1)) = 0
        _Soft ("软粒子外形", Range(0,1)) = 0
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass {
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float3 positionOS:POSITION; float3 normalOS:NORMAL; float4 color:COLOR; float2 uv:TEXCOORD0; };
            struct Varyings { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float3 normal:TEXCOORD1; float4 color:COLOR; float2 uv:TEXCOORD2; };
            CBUFFER_START(UnityPerMaterial)
                float4 _Tint; float _Surface; float _Soft;
            CBUFFER_END
            Varyings vert(Attributes v) {
                Varyings o;
                o.world=TransformObjectToWorld(v.positionOS);
                o.pos=TransformWorldToHClip(o.world);
                o.normal=TransformObjectToWorldNormal(v.normalOS); o.color=v.color; o.uv=v.uv;
                return o;
            }
            half4 frag(Varyings i):SV_Target {
                float fresnel=pow(1-abs(dot(normalize(i.normal),GetWorldSpaceNormalizeViewDir(i.world))),2.6);
                float scan=.65+.35*sin(i.world.y*21-_Time.y*5);
                float mask=lerp(1,.012+fresnel*scan,_Surface);
                float soft=saturate(1-dot(i.uv*2-1,i.uv*2-1));
                float4 c=i.color*_Tint; c.a*=mask*lerp(1,soft*soft,_Soft); return c;
            }
            ENDHLSL
        }
    }
}

