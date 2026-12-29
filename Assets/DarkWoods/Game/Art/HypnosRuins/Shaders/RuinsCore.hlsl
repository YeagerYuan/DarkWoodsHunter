// 修普诺斯港重构专用：空气、光照和做旧，所有材质共用这一份，保证整张图是同一种天气。
#ifndef HYPNOS_RUINS_CORE
#define HYPNOS_RUINS_CORE

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(LOD_FADE_CROSSFADE)
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

// ---------- 空气 ----------
#define RUIN_MIST_DENSITY .0024
#define RUIN_MIST_FALL    .085

half3 RuinHazeTint(half3 dir)
{
    half s=saturate(dot(dir,_MainLightPosition.xyz));
    half g=pow(s,4)*.34+pow(s,22)*.42;
    half3 sun=half3(1.02,.985,.86);
    return lerp(unity_FogColor.rgb,sun,g);
}
// xyz 雾色，w 透过率
half4 RuinHaze(float3 ws,float distanceScale)
{
    float3 v=ws-_WorldSpaceCameraPos;
    float d=length(v);
    half3 dir=v/max(d,.0001);
    float f=d*unity_FogParams.x*.8325546*distanceScale;
    float t=exp(-f*f);
    float x=RUIN_MIST_FALL*v.y;
    float k=abs(x)>.001?(1-exp(-x))/x:1-.5*x;
    float base=exp(-RUIN_MIST_FALL*max(_WorldSpaceCameraPos.y+2,0));
    t*=exp(-RUIN_MIST_DENSITY*base*k*max(d-4,0));
    return half4(RuinHazeTint(dir),saturate(t));
}
half4 RuinHaze(float3 ws)
{
    return RuinHaze(ws,1.0);
}
half3 RuinAir(half3 c,float3 ws)
{
    half4 h=RuinHaze(ws);
    return lerp(h.rgb,c,h.a);
}

// ---------- 光照 ----------
struct RuinV
{
    float4 cs:SV_POSITION;
    float3 ws:TEXCOORD0;
    half3 n:TEXCOORD1;
    half4 t:TEXCOORD2;
    float2 uv:TEXCOORD3;
    half4 col:TEXCOORD4;
    half3 sh:TEXCOORD5;
    #ifdef USE_APV_PROBE_OCCLUSION
    float4 probeOcclusion:TEXCOORD6;
    #endif
    float3 os:TEXCOORD7;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

InputData RuinInput(RuinV i,half3 n)
{
    InputData d=(InputData)0;
    d.positionWS=i.ws;
    d.positionCS=i.cs;
    d.normalWS=n;
    d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.ws);
    d.shadowCoord=TransformWorldToShadowCoord(i.ws);
    d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.cs);
    d.shadowMask=half4(1,1,1,1);
    #if defined(PROBE_VOLUMES_L1)||defined(PROBE_VOLUMES_L2)
        #ifdef USE_APV_PROBE_OCCLUSION
        d.bakedGI=SAMPLE_GI(i.sh,GetAbsolutePositionWS(i.ws),n,d.viewDirectionWS,i.cs.xy,i.probeOcclusion,d.shadowMask);
        #else
        d.bakedGI=SampleProbeVolumePixel(i.sh,GetAbsolutePositionWS(i.ws),n,d.viewDirectionWS,i.cs.xy);
        #endif
    #else
        d.bakedGI=SampleSHPixel(i.sh,n);
    #endif
    return d;
}

half Lum(half3 c){return dot(c,half3(.2126,.7152,.0722));}
// 室内和桥下看不到天：天空反射按当地环境光的强弱压下去，漫反射不变
void RuinEnclose(inout SurfaceData s,inout InputData d)
{
    #if defined(PROBE_VOLUMES_L1)||defined(PROBE_VOLUMES_L2)
    half open=clamp(Lum(d.bakedGI)/(Lum(SampleSH(d.normalWS))*.8+.01),.06,1);
    half ao=GetScreenSpaceAmbientOcclusion(d.normalizedScreenSpaceUV).indirectAmbientOcclusion;
    half want=min(ao,s.occlusion);
    // 潮湿地坪和裸金属还会反射近处的窗、梁和灯。仅压低漏进室内的天空亮度。
    half localReflection=saturate(.164h+.287h*s.metallic+.197h*smoothstep(.38h,.84h,s.smoothness));
    s.occlusion*=lerp(localReflection,1,open);
    d.bakedGI*=want/max(min(ao,s.occlusion),.01);
    #endif
}

// ---------- 做旧 ----------
half3 RuinGrade(half3 c,half3 tint,half desat,half contrast)
{
    half l=Lum(c);
    c=lerp(c,l.xxx,desat);
    c=max(0,(c-.18)*contrast+.18);
    return c*tint;
}
#endif
