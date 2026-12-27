#ifndef SVALBARD_LIGHTING
#define SVALBARD_LIGHTING

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif

#include "Bounce.hlsl"

struct VaultVertex
{
    float4 pos : POSITION;
    float4 normal : NORMAL;
    float2 uv : TEXCOORD0;
    float2 registry : TEXCOORD1;
    half4 finish : TEXCOORD3;
    half4 color : COLOR;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

// 转动范围只占用顶点控制位 232。阴影、法线、深度和着色采用同一转轴。
void VaultTurn(inout VaultVertex v)
{
    #if defined(_VAULT_ROTOR)
        if(abs(v.finish.w-232./255.)<.0018)
        {
            float s,c;
            sincos(_Time.y*_Hub.z+_Hub.w,s,c);
            float2x2 matrixXY=float2x2(c,-s,s,c);
            v.pos.xy=mul(matrixXY,v.pos.xy-_Hub.xy)+_Hub.xy;
            v.normal.xy=mul(matrixXY,v.normal.xy);
        }
    #endif
}

struct VaultVaryings
{
    float4 clip : SV_POSITION;
    float3 world : TEXCOORD0;
    half3 n : TEXCOORD1;
    float2 uv : TEXCOORD2;
    half4 finish : TEXCOORD3;
    half4 color : TEXCOORD4;
    half3 sh : TEXCOORD5;
    #if defined(USE_APV_PROBE_OCCLUSION)
        float4 probeOcclusion : TEXCOORD6;
    #endif
    float3 local : TEXCOORD7;
    half4 fogLight : TEXCOORD8;
    nointerpolation float run : TEXCOORD9;
    float2 registry : TEXCOORD10;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

VaultVaryings VaultVert(VaultVertex v)
{
    VaultVaryings o=(VaultVaryings)0;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v,o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.local=v.pos.xyz;
    o.run=v.normal.w;
    o.registry=v.registry;
    VaultTurn(v);
    o.world=TransformObjectToWorld(v.pos.xyz);
    o.clip=TransformWorldToHClip(o.world);
    o.n=TransformObjectToWorldNormal(v.normal.xyz);
    o.uv=v.uv; o.finish=v.finish; o.color=v.color;
    #if !defined(_FOG_FRAGMENT)
        o.fogLight.x=ComputeFogFactor(o.clip.z);
    #endif
    #if defined(_ADDITIONAL_LIGHTS_VERTEX)
        o.fogLight.yzw=VertexLighting(o.world,o.n);
    #endif
    OUTPUT_SH4(GetAbsolutePositionWS(o.world),o.n,GetWorldSpaceNormalizeViewDir(o.world),o.sh,o.probeOcclusion);
    return o;
}

void VaultFade(float4 cs)
{
    #if defined(LOD_FADE_CROSSFADE)
        LODFadeCrossFade(cs);
    #endif
}

// 微表面凹凸采用世界坐标导数，让转弯的保温管、锈边和霜晶共用实际尺度。
half3 VaultBump(half3 n,float3 ws,float height,float limit)
{
    float3 dx=ddx(ws), dy=ddy(ws);
    float3 a=cross(dy,n), b=cross(n,dx);
    float det=dot(a,dx);
    float3 slope=(a*ddx(height)+b*ddy(height))*sign(det)/max(abs(det),1e-9);
    return normalize(n-clamp(slope,-limit,limit)*saturate(1-(length(dx)+length(dy))*9.));
}

half4 VaultLit(VaultVaryings i,SurfaceData s,half3 normal)
{
    InputData d=(InputData)0;
    d.positionWS=i.world;
    d.positionCS=i.clip;
    d.normalWS=normal;
    d.viewDirectionWS=GetWorldSpaceNormalizeViewDir(i.world);
    d.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.clip);
    d.shadowCoord=TransformWorldToShadowCoord(i.world);
    d.vertexLighting=i.fogLight.yzw;
    d.fogCoord=InitializeInputDataFog(float4(i.world,1),i.fogLight.x);
    d.shadowMask=1;
    #if defined(PROBE_VOLUMES_L1) || defined(PROBE_VOLUMES_L2)
        d.bakedGI=SAMPLE_GI(i.sh,GetAbsolutePositionWS(i.world),normal,d.viewDirectionWS,i.clip.xy,i.probeOcclusion,d.shadowMask);
    #else
        d.bakedGI=SampleSHPixel(i.sh,normal);
        d.shadowMask=unity_ProbesOcclusion;
    #endif
    d.bakedGI=ColdBounce(i.world,normal,d.bakedGI);
    half4 c=UniversalFragmentPBR(d,s);
    c.rgb=MixFog(c.rgb,d.fogCoord);
    return c;
}
#endif
