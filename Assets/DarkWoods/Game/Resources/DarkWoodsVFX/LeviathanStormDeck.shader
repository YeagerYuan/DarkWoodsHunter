Shader "DarkWoods/HypnosRuins/LeviathanStormDeck"
{
    Properties
    {
        [NoScaleOffset]_CloudNoise("Noise",2D)="gray"{}
        _Squall("Storm",Range(0,1))=1
        _Lightning("Cloud flash",Vector)=(0,0,0,0)
    }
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_CloudNoise);
            CBUFFER_START(UnityPerMaterial)
                float4 _Lightning;
                float _Squall;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float3 p:TEXCOORD0; };
            V vert(float3 pos:POSITION)
            {
                V o;o.cs=TransformObjectToHClip(pos);o.p=pos;return o;
            }
            float DeckDepth(float4 cs,out float2 uv)
            {
                uv=cs.xy/max(.001,cs.w)*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y=1-uv.y;
                #endif
                float raw=SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,UnityStereoTransformScreenSpaceTex(uv),0).r;
                return cs.w-LinearEyeDepth(raw,_ZBufferParams);
            }
            // 仅近处低洼积水追踪船楼和管架。未命中时透出原甲板的材质与探针反照。
            half4 DeckMirror(float3 pos,float3 ray,float visible)
            {
                #if defined(SHADER_API_MOBILE)
                    return 0;
                #else
                if(_CameraOpaqueTexture_TexelSize.z<64 || _CameraDepthTexture_TexelSize.z<64 ||
                    unity_OrthoParams.w>.5 || visible<.095 || ray.y<.025)return 0;
                float4 origin=TransformObjectToHClip(pos+float3(0,.014,0));
                float4 dir=mul(UNITY_MATRIX_VP,float4(TransformObjectToWorldDir(ray),0));
                float prev=0,t=.16,dt=.21;
                float2 uv;
                UNITY_LOOP for(int j=0;j<12;j++)
                {
                    float4 cs=origin+dir*t;
                    float overlap=DeckDepth(cs,uv);
                    if(cs.w<.12 || any(uv<.004) || any(uv>.996))return 0;
                    if(overlap>0 && overlap<dt*1.65+.16)
                    {
                        UNITY_UNROLL for(int k=0;k<3;k++)
                        {
                            float mid=(prev+t)*.5;
                            if(DeckDepth(origin+dir*mid,uv)>0)t=mid;else prev=mid;
                        }
                        float dz=DeckDepth(origin+dir*t,uv);
                        float2 edge=smoothstep(.007,.09,min(uv,1-uv));
                        float a=edge.x*edge.y*(1-smoothstep(.045,.19+dt*.16,abs(dz)))*(1-smoothstep(12,26,t));
                        half3 c=SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_LinearClamp,UnityStereoTransformScreenSpaceTex(uv),0).rgb;
                        return half4(min(c,3),a*visible);
                    }
                    prev=t;
                    t+=dt;
                    dt*=1.39;
                }
                return 0;
                #endif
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
                float2 p=i.p.xz;
                float3 eye=TransformWorldToObject(GetCameraPositionWS());
                float3 v=normalize(eye-i.p);
                float t=_Time.y;
                float3 large=N(p*.54+3).rgb;
                float3 fine=N(p*11.52).rgb;
                float3 grit=N(p*54.4).rgb;
                float2 drift=float2(.912,.409)*t;
                float2 wave=N(p*9.8+drift*1.3).rg+N(p*4.2+drift*1.8).gb-1;
                float patch=.45*large.r+.17*N(p*2.5).r+.25*fine.b+.13*grit.r;
                float wet=smoothstep(.624-.19*_Squall,.75-.19*_Squall,patch);
                float3 n=normalize(float3(wave.x*.023,1,wave.y*.023));
                float3 refl=reflect(-v,n);
                float grazed=1-saturate(v.y);
                float3 c=lerp(float3(.035,.044,.049),float3(.081,.099,.109),wet);
                c*=.69+.26*fine.x+.29*grit.g;
                float light=.27+.73*pow(saturate(dot(refl,normalize(float3(.912,.19,.409)))),5);
                c+=float3(.17,.204,.217)*(.14+.86*wet)*grazed*light;
                float drops=ripple(p*1.83,t*1.51)+ripple(p*2.2+14,t*1.76);
                float visible=wet*smoothstep(.04,.15,v.y)*(1-smoothstep(13,29,length(eye-i.p)));
                half4 mirror=DeckMirror(i.p,refl,visible);
                c=lerp(c,mirror.rgb*float3(.83,.91,.94),mirror.a*(.36+.60*grazed));
                c+=drops*wet*.26;
                c+=float3(.16,.22,.32)*wet*_Lightning.z*(.17+pow(saturate(dot(refl.xz,_Lightning.xy)),8));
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
                return half4(c,(.12+.27*wet+.21*wet*grazed+.08*mirror.a)*_Squall);
            }
            ENDHLSL
        }
    }
}
