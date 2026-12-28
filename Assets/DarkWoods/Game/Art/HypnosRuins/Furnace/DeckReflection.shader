// 复用受潮地坪的网格和水线。只给可见的薄水添近景反照，未命中处留给地面原有的局部探针。
Shader "DarkWoods/HypnosRuins/DeckReflection"
{
    Properties
    {
        [NoScaleOffset]_Control("低洼 · 积水",2D)="black"{}
        [NoScaleOffset]_NoiseMap("砂砾和微波",2D)="gray"{}
        [NoScaleOffset]_Apertures("棚顶落水",2D)="black"{}
        _ControlRect("地面范围",Vector)=(0,0,1,1)
        _UseControl("读取低洼",Range(0,1))=1
        _Deck("地段",Float)=1
        _Strength("反照",Range(0,1.5))=1
        _NormalScale("微波",Range(0,.1))=.017
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "Queue"="Transparent-64" "RenderType"="Transparent"}
        Pass
        {
            Name "Rain"
            Tags{"LightMode"="UniversalForward"}
            Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off ZTest LEqual Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex DeckVertex
            #pragma fragment DeckFragment
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_Control);
            TEXTURE2D(_Apertures);
            TEXTURE2D(_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _ControlRect;
            float _Deck;
            half _UseControl,_Strength,_NormalScale;
            CBUFFER_END
            #include "DeckRelief.hlsl"
            #include "../Tide/Puddle.hlsl"
            #define SURGE_NOISE(q) SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,q)
            struct App {float4 p:POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct DeckV {float4 cs:SV_POSITION;float3 ws:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
            DeckV DeckVertex(App i)
            {
                UNITY_SETUP_INSTANCE_ID(i);
                DeckV o=(DeckV)0;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ws=TransformObjectToWorld(i.p.xyz);
                o.cs=TransformWorldToHClip(o.ws);
                return o;
            }
            // 与相机深度比较时用线性眼空间米数。射线第一次越过可见物体时回退以找出交点。
            float3 DeckProject(float4 clipPos)
            {
                float2 uv=clipPos.xy/max(clipPos.w,.0001)*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                    uv.y=1-uv.y;
                #endif
                return float3(uv,clipPos.w);
            }
            float DeckZ(float2 uv)
            {
                float z=SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,UnityStereoTransformScreenSpaceTex(uv),0).r;
                return LinearEyeDepth(z,_ZBufferParams);
            }
            half4 WetMirror(float3 pos,float3 ray,half rough)
            {
                float4 p=TransformWorldToHClip(pos);
                float4 v=mul(UNITY_MATRIX_VP,float4(ray,0));
                float t=.109,advance=.149,prev=0;
                UNITY_LOOP for(int j=0;j<19;j++)
                {
                    float3 s=DeckProject(p+v*t);
                    if(s.z<.17||any(s.xy<.002)||any(s.xy>.998))return 0;
                    float dz=s.z-DeckZ(s.xy);
                    if(dz>.0 && dz<advance*1.623+.109)
                    {
                        float nearT=prev,farT=t;
                        UNITY_UNROLL for(int k=0;k<5;k++)
                        {
                            float midT=(nearT+farT)*.5;
                            float3 m=DeckProject(p+v*midT);
                            if(m.z>=DeckZ(m.xy))farT=midT;else nearT=midT;
                        }
                        s=DeckProject(p+v*farT);
                        half confidence=1-smoothstep(.049,.19+advance*.092,abs(DeckZ(s.xy)-s.z));
                        half2 screen=smoothstep(.011,.084,min(s.xy,1-s.xy));
                        half fade=screen.x*screen.y*confidence*(1-smoothstep(21,47,farT));
                        float2 uv=UnityStereoTransformScreenSpaceTex(s.xy);
                        float2 d=_CameraOpaqueTexture_TexelSize.xy*rough*min(3.2,.84+.136*farT);
                        half3 l=SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_LinearClamp,uv,0).rgb;
                        half3 lo=SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_LinearClamp,uv-d,0).rgb;
                        half3 hi=SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_LinearClamp,uv+d,0).rgb;
                        return half4(l*.5+(lo+hi)*.25,fade);
                    }
                    prev=t;
                    advance*=1.251;
                    t+=advance;
                }
                return 0;
            }
            half4 DeckFragment(DeckV i):SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                #if defined(SHADER_API_MOBILE)
                    return 0;
                #else
                if(_CameraOpaqueTexture_TexelSize.z<64||_CameraDepthTexture_TexelSize.z<64 || unity_OrthoParams.w>.5)return 0;
                float3 view=GetWorldSpaceViewDir(i.ws);
                float distanceToEye=length(view);
                view*=rcp(max(distanceToEye,.001));
                float2 q=i.ws.xz;
                half ctrl=SAMPLE_TEXTURE2D(_Control,sampler_LinearClamp,(q-_ControlRect.xy)/_ControlRect.zw).g*_UseControl;
                half rain=SAMPLE_TEXTURE2D_LOD(_Apertures,sampler_LinearClamp,(q+float2(80,22))/float2(160,100),0).r;
                half4 macro=SURGE_NOISE(q*.0173+.11);
                half4 middle=SURGE_NOISE(q.yx*.083);
                half4 grit=SURGE_NOISE(q*.57);
                half4 grain=SURGE_NOISE(q*1.9+.3);
                half water;
                UNITY_BRANCH if(_Deck<.5)
                {
                    // 只在已绘制的路面低点追踪反射，避免路标与人行道也变成镜面。
                    water=StreetPool(ctrl,macro,middle,grit,grain).x;
                }
                else water=DeckWater(q,ctrl,rain,macro,middle,grit,grain);
                half visible=water*(1-smoothstep(21,39,distanceToEye))*smoothstep(.021,.09,view.y);
                clip(visible-.026);
                half2 ripple=(grain.ag-.5)*.689+(grit.rb-.5)*1.211;
                float3 n=normalize(float3(ripple.x*_NormalScale,1,ripple.y*_NormalScale));
                float3 ray=reflect(-view,n);
                half rough=1.251-.651*water+.116*grit.b;
                half4 reflected=WetMirror(i.ws+float3(0,.012,0),ray,rough);
                half angle=saturate(dot(n,view));
                half alpha=.128+.806*Pow4(1-angle);
                if(_Deck<.5)alpha=.169+.709*Pow4(1-angle);
                half3 light=min(reflected.rgb,half3(5.04,5.17,5.22))*half3(.839,.88,.902);
                return half4(light,saturate(reflected.a*visible*alpha*_Strength));
                #endif
            }
            ENDHLSL
        }
    }
}
