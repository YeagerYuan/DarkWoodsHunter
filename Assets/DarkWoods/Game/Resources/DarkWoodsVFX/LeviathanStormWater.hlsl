#ifndef DWH_LEVIATHAN_STORM_WATER
#define DWH_LEVIATHAN_STORM_WATER

// 沉星号的水线折角，坐标相对主甲板。右舷朝外海，首尖约 z=54.5，艉端 z=-46。
float HullBeam(float z)
{
    float bow=15.85-.032*max(0,z-24)-.236*max(0,z-34)
        -.31*max(0,z-38)-.31*max(0,z-43)-.14*max(0,z-48);
    float stern=15.85-.29*max(0,-39-z)-.58*max(0,-43-z);
    return max(.22,min(bow,stern));
}
float HullDistance(float2 p)
{
    float across=abs(p.x)-HullBeam(p.y);
    return max(across,max(p.y-54.53,-46-p.y));
}

// 与外海法线图的第一组主轴一致。高度和解析坡度同时供海面和飞沫采样。
void Swell(float2 p,float2 dir,float k,float amp,float phase,inout float3 h)
{
    float angle=dot(p,dir)*k+sqrt(9.81*k)*_Time.y+phase;
    float s,c;sincos(angle,s,c);
    h.x+=amp*(s+.17*(s*s-.5));
    h.yz+=amp*k*dir*c*(1+.34*s);
}
float3 WaveField(float2 p)
{
    float3 h=0;
    Swell(p,float2(.912,.409),.226,.77,.06,h);
    Swell(p,float2(.86,-.51),.326,.43,2.9,h);
    Swell(p,float2(.59,.807),.48,.23,4.3,h);
    Swell(p,float2(.947,-.32),.81,.185,.7,h);
    Swell(p,float2(.8,.6),1.42,.067,5.8,h);
    return h;
}
float WaveHeight(float h,float hull,float coast,float storm)
{
    // 船边保留拍击，远处放开浪高。波谷不穿过港区原有的平水面。
    float energy=lerp(.37,1,smoothstep(.7,12,hull))*lerp(.61,1,storm);
    return (.405+.57*h+.17*h*h)*energy*coast;
}
#endif
