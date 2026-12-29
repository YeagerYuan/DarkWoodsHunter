#ifndef HYPNOS_MATERIAL_RELIEF
#define HYPNOS_MATERIAL_RELIEF
// 投影用的两个轴也是切线与副切线。朝向相反的墙面处仍保留同一个排砖坐标。
float2 MillPlane(float3 p,float3 n,out float3 U,out float3 V)
{
    float3 a=abs(n);
    bool x=a.x>=max(a.z,a.y);
    bool y=a.y>max(a.x,a.z);
    U=x?float3(0,0,1):float3(1,0,0);
    V=y?float3(0,0,1):float3(0,1,0);
    return float2(dot(p,U),dot(p,V));
}
half3 MillNormal(half3 n,float3 U,float3 V,half2 slope)
{
    half3 offset=U*slope.x+V*slope.y;
    return normalize(n+offset-n*dot(n,offset));
}
half3 MillLip(float3 p,half3 ng,half3 n,float h,float limit)
{
    float3 dx=ddx(p),dy=ddy(p);
    float3 u=cross(dy,ng),v=cross(ng,dx);
    float det=dot(dx,u);
    float3 g=(u*ddx(h)+v*ddy(h))*sign(det)/max(abs(det),1.e-10);
    return normalize(n-clamp(g,-limit,limit));
}
#endif
