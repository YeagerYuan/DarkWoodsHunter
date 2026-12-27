Shader "DarkWoods/HypnosRuins/LeviathanStormDeck"
{
    Properties { [NoScaleOffset]_CloudNoise("Noise",2D)="gray"{} _Squall("Storm",Range(0,1))=1 }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-48" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Offset -1,-1 Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_CloudNoise);
            CBUFFER_START(UnityPerMaterial)
                float _Squall;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float2 p:TEXCOORD0; };
            V vert(float3 pos:POSITION)
            {
                V o;o.cs=TransformObjectToHClip(pos);o.p=pos.xz;return o;
            }
            #define N(uv) SAMPLE_TEXTURE2D(_CloudNoise,sampler_LinearRepeat,(uv)/256)
            float ripple(float2 p,float time)
            {
                float3 seed=SAMPLE_TEXTURE2D_LOD(_CloudNoise,sampler_LinearRepeat,(floor(p)+.5)/256,0).rgb;
                float f=frac(time+seed.z);
                float radial=length(frac(p)-(.27+.46*seed.xy));
                float ring=abs(radial-.25*f);
                return (1-smoothstep(.004,.02+fwidth(radial),ring))*(1-f)*saturate(.034/max(fwidth(radial),.001));
            }
            half4 frag(V i):SV_Target
            {
                float2 p=i.p;
                float3 eye=TransformWorldToObject(GetCameraPositionWS());
                float3 v=normalize(eye-float3(p.x,.01,p.y));
                float t=_Time.y;
                float3 large=N(p*.54+3).rgb;
                float3 fine=N(p*11.52).rgb;
                float3 grit=N(p*54.4).rgb;
                float2 wave=N(p*9.8+t*1.3).rg+N(p*4.2-t*1.8).gb-1;
                float2 g=abs(frac((p+float2(.74,.53))/3.4)-.5)*3.4;
                float seam=1-smoothstep(.003,.013+min(.075,length(fwidth(p))*.38),min(g.x,g.y));
                float patch=.45*large.r+.17*N(p*2.5).r+.25*fine.b+.13*grit.r;
                float wet=smoothstep(.424,.56,patch);
                float3 n=normalize(float3(wave.x*.038,1,wave.y*.038));
                float3 refl=reflect(-v,n);
                float grazed=1-saturate(v.y);
                float3 c=lerp(float3(.087,.102,.112),float3(.165,.19,.2),wet);
                c*=.69+.26*fine.x+.29*grit.g;
                float light=.27+.73*pow(saturate(dot(refl,normalize(float3(1,.19,.24)))),5);
                c+=float3(.17,.204,.217)*(.14+.86*wet)*grazed*light;
                float drops=ripple(p*1.83,t*1.51)+ripple(p*2.2+14,t*1.76);
                c+=drops*wet*.112;
                float hot=0;
                [unroll] for(int side=-1;side<=1;side+=2)
                {
                    float sx=(15.55*side-p.x);
                    float dist=sx/(sign(refl.x)*max(.008,abs(refl.x))+.00001);
                    float z=p.y+dist*refl.z;
                    float bulb=clamp(round(z/7),-3,4);
                    float dz=(z-bulb*7)/(.21+.019*abs(dist));
                    float dy=(dist*refl.y-.80)/(.34+.055*abs(dist));
                    float spark=exp(-abs(dy)*1.8-abs(dz)*1.7);
                    hot+=spark*step(0,dist)*(1-smoothstep(14,29,dist))*step(.5,max((float)side,abs(bulb)));
                }
                c+=float3(3.2,1.22,.37)*hot*(.33+wet+grit.x);
                c*=1-.84*seam;
                return half4(c,(.31+.39*wet+.19*seam)*_Squall);
            }
            ENDHLSL
        }
    }
}
