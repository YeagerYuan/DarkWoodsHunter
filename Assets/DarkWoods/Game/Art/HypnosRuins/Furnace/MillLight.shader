// 局部浮尘。视线只在房间包围盒内、相机和第一个不透明表面之间积分。
// 直接读太阳的级联阴影，钢架和门扇改变时光柱跟着变化，不另渲染一台相机。
Shader "DarkWoods/HypnosRuins/WindowLight"
{
    Properties
    {
        _Dust("空气散射",Range(0,.015))=.0031
        _Falloff("衰减距离",Range(10,65))=41
        _Feather("边缘过渡",Range(0,.25))=.105
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+16" "RenderType"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Name "WindowLight"
            Tags {"LightMode"="UniversalForward"}
            Cull Front ZTest Always ZWrite Off
            Blend One One
            ColorMask RGB
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Scatter
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_instancing
            #define _SURFACE_TYPE_TRANSPARENT 1
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Dust, _Falloff, _Feather;
            CBUFFER_END
            struct A
            {
                float3 pos : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct V
            {
                float4 cs : SV_POSITION;
                float3 ws : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };
            V Vert(A a)
            {
                V v=(V)0;
                UNITY_SETUP_INSTANCE_ID(a);
                UNITY_TRANSFER_INSTANCE_ID(a,v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(v);
                v.ws=TransformObjectToWorld(a.pos);
                v.cs=TransformWorldToHClip(v.ws);
                return v;
            }
            half4 Scatter(V i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                #if !defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    return 0;
                #else
                    if(unity_OrthoParams.w>.5 || _CameraDepthTexture_TexelSize.z<128 || _MainLightPosition.y<.01)return 0;
                    float3 eye=GetCameraPositionWS();
                    float3 ray=normalize(i.ws-eye);
                    float3 localEye=TransformWorldToObject(eye);
                    float3 localRay=TransformWorldToObjectDir(ray,false);
                    float3 rcpRay=(step(0,localRay)*2-1)/max(abs(localRay),1.e-6);
                    float3 marker=(-.5-localEye)*rcpRay;
                    float3 other=(.5-localEye)*rcpRay;
                    float3 enter=min(marker,other);
                    float begin=max(.18,Max3(enter.x,enter.y,enter.z));
                    float depth=SampleSceneDepth(GetNormalizedScreenSpaceUV(i.cs));
                    float viewZ=LinearEyeDepth(depth,_ZBufferParams);
                    float end=min(length(i.ws-eye),viewZ/max(.01,-TransformWorldToViewDir(ray).z));
                    float span=min(end-begin,42);
                    float luminous=0;
                    UNITY_BRANCH if(span>=.015 && begin<=_Falloff)
                    {
                        float weight=1-smoothstep(_Falloff*.65,_Falloff,begin);
                        // 交错采样只改变步内相位。时间不参与散列，静止机位没有噪点漂移。
                        float phase=frac(52.982*frac(dot(floor(i.cs.xy),float2(.06711056,.00583715))));
                        #if defined(SHADER_API_MOBILE)
                            const int taps=9;
                        #else
                            const int taps=16;
                        #endif
                        float stepLength=span/taps;
                        float t=begin+stepLength*(.06+.88*phase);
                        float scatter=0;
                        // 射线和四个阴影分区球各求一次交点，循环内只需比较区间。
                        #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                            float3 c0=_CascadeShadowSplitSpheres0.xyz-eye;
                            float3 c1=_CascadeShadowSplitSpheres1.xyz-eye;
                            float3 c2=_CascadeShadowSplitSpheres2.xyz-eye;
                            float3 c3=_CascadeShadowSplitSpheres3.xyz-eye;
                            float4 centre=float4(dot(ray,c0),dot(ray,c1),dot(ray,c2),dot(ray,c3));
                            float4 dsq=float4(dot(c0,c0),dot(c1,c1),dot(c2,c2),dot(c3,c3));
                            float4 halfSpan=sqrt(max(0.,centre*centre+(_CascadeShadowSplitSphereRadii-dsq)));
                        #endif
                        [loop] for(int k=0;k<taps;k++)
                        {
                            float3 probe=eye+t*ray;
                            float3 unit=localEye+localRay*t;
                            half edge=saturate((.5-Max3(abs(unit.x),abs(unit.y),abs(unit.z)))/max(_Feather,.001));
                            #if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
                                half4 w=half4(abs(t-centre)<halfSpan);
                                w.yzw=saturate(w.yzw-w.xyz);
                                half slice=4.0h-dot(w,half4(4,3,2,1));
                                float3 uv=mul(_MainLightWorldToShadow[slice],float4(probe,1.)).xyz;
                            #else
                                float3 uv=TransformWorldToShadowCoord(probe).xyz;
                            #endif
                            half access=SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture,sampler_LinearClampCompare,uv.xyz);
                            half height=saturate(unit.y+.61);
                            scatter+=access*edge*(.64+.72*height);
                            t+=stepLength;
                        }
                        luminous=scatter*stepLength*weight;
                    }
                    // 在同一块连续受光表面上合并相邻的交错采样，深度突变时保留本像素。
                    // 在分支汇合后取导数。由光栅坐标的导数校正不同平台的 Y 轴。
                    float2 pixel=float2(luminous,span);
                    float2 parity=1.-4.*frac(floor(i.cs.xy)*.5);
                    float2 stepToMate=parity*sign(float2(ddx(i.cs.x),ddy(i.cs.y)));
                    float2 dx=ddx(pixel)*stepToMate.x;
                    float2 dy=ddy(pixel)*stepToMate.y;
                    float2 share=1.-smoothstep(.06,.35,abs(float2(dx.y,dy.y)));
                    luminous=max(0.,luminous+dot(share,float2(dx.x,dy.x))*.298);
                    if(span<.015 || begin>_Falloff)return 0;
                    half alignment=saturate(dot(ray,_MainLightPosition.xyz));
                    half phaseFn=.52+.46*alignment+1.72*Pow4(alignment);
                    half3 energy=_MainLightColor.rgb*half3(.966,.975,1.012);
                    return half4(energy*min(.137,luminous*_Dust*phaseFn),0);
                #endif
            }
            ENDHLSL
        }
    }
}
