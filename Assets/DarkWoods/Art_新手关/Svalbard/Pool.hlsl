#ifndef SVALBARD_POOL_INCLUDED
#define SVALBARD_POOL_INCLUDED
TEXTURE2D(_Seep);
float2 FloorAddress(float3 p)
{
    if(abs(p.y-(-0.12))<.033 && p.x>-10 && p.x<10 && p.z>-15 && p.z<14) return (p.xz+float2(10,15))*(1./64.);
    if(abs(p.y-(-0.12))<.033 && p.x>0 && p.x<24 && p.z>111 && p.z<150) return (p.xz+float2(20,-111))*(1./64.);
    if(abs(p.y-(5.88))<.033 && p.x>24 && p.x<64 && p.z>111 && p.z<129) return (p.xz+float2(-24,-71))*(1./64.);
    if(abs(p.y-(5.01))<.048 && p.x>-3 && p.x<12 && p.z>13 && p.z<35) return (p.xz+float2(48,-13))*(1./64.);
    if(abs(p.y-(-24.1))<.033 && p.x>80 && p.x<98 && p.z>103 && p.z<121) return (p.xz+float2(-35,-81))*(1./64.);
    if(abs(p.y-(12.88))<.033 && p.x>35 && p.x<56 && p.z>112 && p.z<128) return (p.xz+float2(6,-71))*(1./64.);
    if(abs(p.y-(-11.2))<.033 && p.x>129 && p.x<186 && p.z>103.5 && p.z<109.5) return (p.xz+float2(-129,-45.5))*(1./64.);
    return float2(-1.,-1.);
}
half4 WaterLevel(float3 p)
{
    float2 uv=FloorAddress(p);
    half4 pool=0;
    UNITY_BRANCH if(uv.x>=0.)
    {
        // 1 m 对应 64 像素。墙脚和相机俯视时的清晰度一致，远处合并细小凹坑。
        float level=clamp(log2(max(1.,distance(p,GetCameraPositionWS())*.066)),0.,3.);
        pool=SAMPLE_TEXTURE2D_LOD(_Seep,sampler_LinearClamp,uv,level);
        half4 relief=SAMPLE_TEXTURE2D_LOD(_Cycle,sampler_LinearRepeat,p.xz*.81+float2(.78,.42),level+1.7);
        pool.r=saturate(pool.r+.089*(relief.r-.49)+.074*(relief.g-.5)-.111*relief.b);
    }
    return pool;
}
half Liquid(half height){return smoothstep(.572,.654,height);}
#endif
