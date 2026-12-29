// 海面、淹水的街道和浅水院子。先在屏幕里找倒影，找不到再用反射探针。
Shader "DarkWoods/HypnosRuins/Water"
{
    Properties
    {
        [Normal]_BumpMap("水纹",2D)="bump"{}
        [NoScaleOffset]_NoiseMap("噪声",2D)="gray"{}
        _Shallow("浅水颜色",Color)=(.16,.20,.15,1)
        _Deep("深水颜色",Color)=(.030,.042,.036,1)
        _Clear("可见深度（米）",Float)=1.2
        _Scale("水纹比例",Float)=.12
        _Wave("水纹强度",Range(0,1))=.22
        _Flow("流向和速度",Vector)=(.02,.012,0,0)
        _Edge("岸边柔化（米）",Float)=.12
        _Open("见天程度",Range(0,1))=1
        _Offshore("外海涌浪",Range(0,1))=0
        _Reflect("倒影强度",Range(0,1.5))=1
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-60"}
        Pass
        {
            Name "Water"
            Tags{"LightMode"="UniversalForward"}
            ZWrite On ZTest LEqual Cull Off Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vs
            #pragma fragment fs
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_instancing
            #include "RuinsCore.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_BumpMap);SAMPLER(sampler_BumpMap);TEXTURE2D(_NoiseMap);
            CBUFFER_START(UnityPerMaterial)
            float4 _BumpMap_ST;
            half4 _Shallow,_Deep;
            float4 _Flow;
            float _Clear,_Scale,_Edge;
            half _Wave,_Reflect,_Open,_Offshore;
            CBUFFER_END
            struct A{float4 pos:POSITION;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct V{float4 cs:SV_POSITION;float3 ws:TEXCOORD0;UNITY_VERTEX_OUTPUT_STEREO};
            V vs(A a){V o=(V)0;UNITY_SETUP_INSTANCE_ID(a);UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);o.ws=TransformObjectToWorld(a.pos.xyz);o.cs=TransformWorldToHClip(o.ws);return o;}
            float3 ScreenOf(float3 w){float4 c=TransformWorldToHClip(w);float3 s=c.xyz/c.w;s.xy=s.xy*.5+.5;
                #if UNITY_UV_STARTS_AT_TOP
                s.y=1-s.y;
                #endif
                return float3(s.xy,c.w);}
            float ZAt(float2 uv){return LinearEyeDepth(SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,UnityStereoTransformScreenSpaceTex(uv),0).r,_ZBufferParams);}
            half4 Mirror(float3 ws,float3 r,float jitter)
            {
                float t=.35+jitter*.35,step=.55;float3 last=ws;
                UNITY_LOOP for(int i=0;i<30;i++)
                {
                    float3 q=ws+r*t;float3 s=ScreenOf(q);
                    if(s.z<=.05||any(s.xy<.002)||any(s.xy>.998))return 0;
                    float z=ZAt(s.xy);
                    float d=s.z-z;
                    if(d>0&&d<step*1.9+.6)
                    {
                        float3 lo=last,hi=q;
                        for(int k=0;k<5;k++){float3 m=(lo+hi)*.5;float3 u=ScreenOf(m);if(u.z>ZAt(u.xy))hi=m;else lo=m;}
                        s=ScreenOf(hi);
                        float2 e=smoothstep(0,.10,s.xy)*smoothstep(0,.06,1-s.xy);
                        return half4(SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_CameraOpaqueTexture,UnityStereoTransformScreenSpaceTex(s.xy),0).rgb,e.x*e.y*saturate(1.25-t/160));
                    }
                    last=q;step*=1.17;t+=step;
                }
                return 0;
            }
            half4 fs(V i):SV_Target
            {
                float3 v=GetWorldSpaceNormalizeViewDir(i.ws);
                float dist=distance(i.ws,_WorldSpaceCameraPos);
                float2 uv=GetNormalizedScreenSpaceUV(i.cs);
                float t=_Time.y;
                float2 p=i.ws.xz*_Scale;
                half3 b=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,p+_Flow.xy*t));
                b+=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,p.yx*.43-_Flow.yx*t*.7));
                half calm=SAMPLE_TEXTURE2D(_NoiseMap,sampler_LinearRepeat,i.ws.xz*.013+t*.002).r;
                half amp=_Wave*(.35+.9*calm)*saturate(1.2-dist/420);
                // 近堤浪脊斜穿短波。高频随视距减小，海天线仍服从同一高度雾。
                UNITY_BRANCH if(_Offshore>.5)
                {
                    float2 swell=float2(dot(i.ws.xz,float2(.912,.409)),dot(i.ws.xz,float2(-.409,.912)));
                    half2 ripples=UnpackNormal(SAMPLE_TEXTURE2D(_BumpMap,sampler_BumpMap,swell*float2(.027,.056)+float2(-.005,.009)*t)).xy;
                    b.xy=b.xy*lerp(.88,.38,smoothstep(35,122,dist))+ripples*half2(.79,1.49);
                }
                half3 n=normalize(half3(b.x*amp,1,b.y*amp));
                float raw=LinearEyeDepth(SampleSceneDepth(uv),_ZBufferParams);
                float self=LinearEyeDepth(i.ws,UNITY_MATRIX_V);
                float2 off=n.xz*.05*saturate((raw-self)*.8);
                float under=LinearEyeDepth(SampleSceneDepth(uv+off),_ZBufferParams);
                if(under<self){off=0;under=raw;}
                float depth=max(under-self,0)*saturate(v.y*1.4+.15);
                half3 bed=SampleSceneColor(uv+off);
                half see=exp(-depth/max(_Clear,.01)*2.2);
                Light m=GetMainLight(TransformWorldToShadowCoord(i.ws));
                half3 amb=SampleSH(half3(0,1,0))*_Open;
                half3 body=lerp(_Deep.rgb,_Shallow.rgb,see)*(amb*1.1+m.color*m.shadowAttenuation*.35);
                half3 c=lerp(body,bed*lerp(half3(.62,.72,.62),1,see),see);
                float3 r=reflect(-v,n);r.y=abs(r.y)+.01;r=normalize(r);
                half f=.025+.975*pow(1-saturate(dot(n,v)),5);
                half3 env=GlossyEnvironmentReflection(r,i.ws,.06,1,uv)*_Open;
                float jit=InterleavedGradientNoise(i.cs.xy,0);
                half4 ss=Mirror(i.ws,r,jit);
                env=lerp(env,ss.rgb,ss.a);
                half visibility=saturate(f*1.15+.035);
                // 翻转的浪面保留可辨的青灰水体和被风打碎的倒影。控制低视角截白。
                half trough=lerp(.515,.862,smoothstep(-.11,.105,dot(n.xz,v.xz)));
                visibility*=lerp(1,lerp(trough,1,ss.a*.73),_Offshore);
                c=lerp(c,env,visibility*_Reflect);
                half sp=pow(saturate(dot(r,m.direction)),420)*6+pow(saturate(dot(r,m.direction)),60)*.35;
                c+=m.color*sp*m.shadowAttenuation*(.4+f);
                c=RuinAir(c,i.ws);
                half a=saturate((raw-self)*saturate(v.y+.2)/max(_Edge,.001));
                return half4(c,a);
            }
            ENDHLSL
        }
    }
}
