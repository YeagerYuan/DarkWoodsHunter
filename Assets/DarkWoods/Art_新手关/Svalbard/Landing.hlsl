#ifndef SVALBARD_LANDING_INCLUDED
#define SVALBARD_LANDING_INCLUDED
TEXTURE2D(_Apron);
// 停机坪微地貌分别落在厚 20 cm 的圆形承台和外侧混凝土。阶沿与内井不取样。
half4 LoadingApron(float3 p)
{
    float2 uv=(p.xz-float2(176.,93.))*.03125;
    half4 wear=0.;
    UNITY_BRANCH if(all(uv>=.0001) && all(uv<=.9999) && min(abs(p.y-50.4),abs(p.y-50.6))<=.027)
    {
        float mip=clamp(log2(max(1.,distance(p,GetCameraPositionWS())*.079)),0.,4.);
        wear=SAMPLE_TEXTURE2D_LOD(_Apron,sampler_LinearClamp,uv,mip);
        wear.a=0.;
    }
    return wear;
}
half Rime(float3 p,half snowfall)
{
    half frost=0.;
    UNITY_BRANCH if(snowfall>=.681)
    {
        float2 loc=p.xz;
        if(p.y>49.)loc-=float2(174.,80.);
        else if(p.y<-10.)loc-=float2(130.,44.);
        else loc+=float2(56.,-32.);
        float mip=clamp(log2(max(1.,distance(p,GetCameraPositionWS())*.052)),0.,4.);
        frost=SAMPLE_TEXTURE2D_LOD(_Apron,sampler_LinearClamp,loc*(26./2048.),mip).a;
    }
    return frost;
}
#endif
