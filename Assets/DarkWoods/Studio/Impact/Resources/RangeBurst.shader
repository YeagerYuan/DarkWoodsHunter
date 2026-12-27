Shader "DarkWoods/Studio/Range Burst"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual
            // Premultiplied dust and self-luminous metal share the same buffer.
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Varyings { float4 pos : SV_POSITION; float4 data : TEXCOORD0; half4 color : COLOR; };
            Varyings vert(float3 position : POSITION, float4 data : TEXCOORD0, half4 color : COLOR)
            {
                Varyings o;
                o.pos = TransformWorldToHClip(position);
                o.data = data;
                o.color = color;
                return o;
            }
            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q,q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }
            float noise(float2 p)
            {
                float2 i=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(i),hash(i+float2(1,0)),f.x),
                    lerp(hash(i+float2(0,1)),hash(i+1),f.x),f.y);
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p=i.data.xy;
                float r2=dot(p,p), kind=i.data.z;
                half4 c=i.color;
                if(kind<.5) // Hot tip, feathered tail.
                {
                    float band=saturate(1-abs(p.y));
                    float h=band*band*saturate(.59+.52*p.x)*saturate((1-p.x)*6);
                    return half4(c.rgb*h*(1.4+2*band*band),0);
                }
                if(kind<1.5)
                {
                    float glow=exp2(-r2*8)*.29 + exp2(-r2*108)*1.3;
                    return half4(c.rgb*glow,0);
                }
                if(kind<2.5)
                {
                    float2 q=p*2.05+i.data.w;
                    float v=noise(q)*.55+noise(q*2.57)*.31+noise(q*5.3)*.14;
                    float d=saturate((1-r2)*1.46+v-.93)*v;
                    return c*d;
                }
                if(kind<3.5)
                {
                    float d=abs(sqrt(r2)-.76);
                    return half4(c.rgb*(.19*exp2(-d*17)+.8*exp2(-d*90)),0);
                }
                if(kind<4.5)
                {
                    clip(.86-abs(p.y+p.x*.36)-abs(p.x*.66));
                    return c;
                }
                return c*saturate(1-r2)*saturate(1-r2);
            }
            ENDHLSL
        }
    }
}
