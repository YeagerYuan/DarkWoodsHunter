#ifndef SVALBARD_APERTURE_INCLUDED
#define SVALBARD_APERTURE_INCLUDED
// 聚光投影与离线投射的首个遮挡距离。只在实际光锥与当前像素视线相交的区间积分。
TEXTURE2D(_Apertures);
float _BeamCount;
float4 _Beams[40];

float3 Aperture(float3 eye,float3 dir,float distanceToSurface,float noise)
{
    float3 sum=0.;
    UNITY_LOOP for(int index=0;index<(int)_BeamCount;index++)
    {
        int k=5*index;
        float4 lamp=_Beams[k];
        float3 v=eye-lamp.xyz;
        float nearT=clamp(-dot(v,dir),0.,distanceToSurface);
        if(dot(v+nearT*dir,v+nearT*dir)>lamp.w*lamp.w)continue;
        float4 x=_Beams[k+1];
        float4 y=_Beams[k+2];
        float4 z=_Beams[k+3];
        float3 a=float3(dot(x.xyz,v),dot(y.xyz,v),dot(z.xyz,v));
        float3 b=float3(dot(x.xyz,dir),dot(y.xyz,dir),dot(z.xyz,dir));
        float2 d0=(float2(z.w,lamp.w)-a.z)/(b.z+(b.z<0.?-.000001:.000001));
        float lo=max(.031,min(d0.x,d0.y));
        float hi=min(distanceToSurface,max(d0.x,d0.y));
        if(lo>=hi)continue;
        float4 plane=a.zzzz+float4(a.xy,-a.xy);
        float4 slope=b.zzzz+float4(b.xy,-b.xy);
        float4 side=step(0.,slope);
        float4 edge=-plane/(slope+(side-.5)*.000002);
        float4 start=lerp(lo.xxxx,edge,side);
        float4 end=lerp(edge,hi.xxxx,side);
        lo=max(lo,max(max(start.x,start.y),max(start.z,start.w)));
        hi=min(hi,min(min(end.x,end.y),min(end.z,end.w)));
        if(lo>=hi)continue;
        float4 energy=_Beams[k+4];
        float gain=0;
        const int steps=20;
        float dt=(hi-lo)*(1./steps);
        float t=lo+noise*dt;
        float invRR=rcp(lamp.w*lamp.w);
        float facing=saturate(.5-.5*dot(dir,z.xyz));
        float phase=.59+1.14*facing*facing*facing;
        float rangeGate=1.-smoothstep(52.,72.,lo);
        UNITY_LOOP for(int j=0;j<steps;j++,t+=dt)
        {
            float3 q=a+b*t;
            float2 film=q.xy/max(.064,q.z);
            float2 uv=float2(x.w,y.w)+film*float2(.12451,.24902);
            float3 slide=SAMPLE_TEXTURE2D_LOD(_Apertures,sampler_LinearClamp,uv,0).rgb;
            float blocker=(slide.g+slide.b*(1./255.))*lamp.w;
            float clear=saturate((blocker-q.z)*5.35+.195);
            float3 world=v+t*dir;
            float rr=dot(world,world);
            float atten=saturate(1.-(rr*invRR)*(rr*invRR));
            float watt=min(energy.w/(rr+1.26),9.5);
            // 峡谷露天光在远处逐渐散开，失去近距离的灯口轮廓。
            if(lamp.w>48.)watt*=smoothstep(6.,24.,q.z);
            gain+=slide.r*clear*watt*atten*atten;
        }
        sum+=energy.rgb*(gain*dt*phase*rangeGate);
    }
    return sum;
}
#endif
