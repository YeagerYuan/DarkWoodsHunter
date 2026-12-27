Shader "DarkWoods/Studio/KV5R 4x"
{
    Properties
    {
        [NoScaleOffset] _Scene ("镜内场景", 2D) = "black" {}
        _Open ("入瞳", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry+20" }
        Pass
        {
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_Scene);
            SAMPLER(sampler_Scene);
            CBUFFER_START(UnityPerMaterial)
                float _Open;
            CBUFFER_END
            float _StudioRed;
            struct Varyings { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; };
            Varyings Vert(float3 pos:POSITION,float2 uv:TEXCOORD0)
            {
                Varyings o;
                o.vertex=TransformObjectToHClip(pos);
                o.uv=uv;
                return o;
            }

            // Etched marks in lens coordinates. Keep the same angular spacing
            // and open centre as the first-person Blender reticle.
            float strokeMask(float2 p,float2 halfSize,float aa)
            {
                float2 d=abs(p)-halfSize;
                return saturate(.5-max(d.x,d.y)/aa);
            }
            float scaleMarks(float2 p,float aa)
            {
                float tick=clamp(round(p.x/.035),1,8);
                float h=lerp(.012,.0065,fmod(tick,2));
                return strokeMask(p-float2(tick*.035,0),float2(.0013,h),aa);
            }
            half4 Frag(Varyings i):SV_Target
            {
                float2 p=i.uv-.5;
                float2 q=abs(p);
                float r=length(p);
                float aa=max(.00035,length(fwidth(p))*.67);
                float3 image=SAMPLE_TEXTURE2D(_Scene,sampler_Scene,i.uv).rgb;
                clip(.5-r);
                float ink=max(strokeMask(float2(q.x-.255,p.y),float2(.244,.0013),aa),
                              strokeMask(float2(p.x,q.y-.255),float2(.0013,.244),aa));
                ink=max(ink,max(strokeMask(float2(q.x-.413,p.y),float2(.087,.0055),aa),
                                strokeMask(float2(p.x,p.y+.406),float2(.0055,.0955),aa)));
                ink=max(ink,max(scaleMarks(q,aa),scaleMarks(q.yx,aa)));
                float2 dotId=round(float2(q.x/.035,-p.y/.07));
                if(dotId.x>=1 && dotId.x<dotId.y && dotId.y<=4)
                    ink=max(ink,.74*saturate(.5+(.00212-length(float2(q.x,p.y)-dotId*float2(.035,-.07)))/aa));
                ink=max(ink,.88*saturate(.5+(.00145-abs(r-.023))/aa));
                ink=max(ink,saturate(.5+(.0069-r)/aa));
                image*=1-.38*smoothstep(.27,.5,r);
                image=lerp(image,float3(.001,.0016,.0027),ink);
                float3 dotColor=lerp(float3(.064,.52,1),float3(1.,.062,.022),_StudioRed);
                image=lerp(image,dotColor,saturate(.5+(.0047-r)/aa));
                float pupil=_Open*(1-smoothstep(.46,.51,r));
                return half4(lerp(float3(.004,.005,.007),image,pupil),1);
            }
            ENDHLSL
        }
    }
}
