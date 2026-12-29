#ifndef HYPNOS_WEATHERED_CAST
#define HYPNOS_WEATHERED_CAST

// 与模板的对拉孔使用同一米制坐标。每个孔独立决定渗漏长度，不在板缝截断。
half2 TieLeak(float2 uv,float2 span,float origin,float seed,half4 wash,half4 dust,half grit,float aa)
{
    float panel=floor(uv.x/span.x);
    float side=step(span.x*.5,uv.x-panel*span.x);
    float pin=panel*span.x+lerp(.306,span.x-.306,side);
    float row=ceil((uv.y-origin)/span.y);
    float drop=row*span.y+origin-uv.y;
    float3 r=frac(float3(panel*2+side,row,seed)*float3(.1031,.11369,.13787));
    r+=dot(r,r.yzx+33.33);
    float3 key=frac((r.xxy+r.yzz)*r.zyx);
    float reach=.19+.92*key.z;
    float flow=saturate(drop/reach);
    float drift=flow*(.107*(wash.g-.5)+.038*(dust.r-.5)+.011*(grit-.5)+.061*(key.x-.5));
    float x=abs(uv.x-pin+drift);
    float radius=(.011+.033*key.x)*(.84+.37*dust.g)*(1-.68*flow);
    float core=(1-smoothstep(radius*.26,radius+aa,x))*saturate(radius*1.74/aa);
    float wick=(1-smoothstep(radius*.7,radius*2.5+.015+aa,x))*saturate((radius*4+.018)/aa);
    float paint=smoothstep(.694,.943,key.y)*saturate(1.31+.62*(dust.g-.5)+.48*(grit-.5)-flow*1.44);
    paint*=1-smoothstep(.76,1.,flow);
    return half2(core,wick)*paint;
}

// 海边在相同高程留下浪打、盐壳和一道断续的潮线。厂内油污沿低处孔隙渗开。
// 新的三套 NR 贴图各以 B 存粗糙度、A 存盐霜、渗油或气孔覆盖度。
void AgeConcrete(float2 q,float y,float seed,float px,half standing,half up,half4 mac,half4 wash,
                 half4 dust,half4 faults,half4 run,half thread,half deposit,
                 inout half3 color,inout half damp,inout half rough)
{
    half coastal=step(.5h,_CastArea)*(1-step(1.5h,_CastArea));
    half works=step(1.5h,_CastArea)*(1-step(2.5h,_CastArea));
    half tower=step(2.5h,_CastArea);
    half stain=0;
    half halo=0;
    UNITY_BRANCH if(_Form>.002h && standing>.0h && px<.268)
    {
        float2 span=max(_FormSize.xy,float2(.74,.55));
        float aa=max(.002,px*.736);
        seed=floor(seed*2.13)+.168;
        half2 top=TieLeak(q,span,span.y-.238,seed+1.2,wash,dust,faults.a,aa);
        half2 low=TieLeak(q,span,.238,seed+.74,wash,dust,faults.a,aa);
        half2 leak=max(top,low)*standing*(1-smoothstep(.137,.268,px));
        leak*=saturate(_Form*2.1)*(1-.88*tower);
        stain=leak.x;
        halo=leak.y;
    }
    half dried=smoothstep(.605,.824h,.36h*wash.r+.34h*run.r+.18h*thread+.12h*faults.a);
    half bloom=4*dried*(1-dried)*standing*smoothstep(.38,.76,mac.r+.247*(wash.g-.47));
    color=lerp(color,half3(.397,.387,.356),bloom*(.169+.117*coastal-.121*tower));
    color=lerp(color,half3(.229,.112,.053)*(.75+.52*dust.g),halo*.46);
    color=lerp(color,half3(.132,.049,.016)*(.69+.6*dust.g),stain*.84);
    damp+=.229*halo+.173*stain;
    UNITY_BRANCH if(coastal>.5)
    {
        // 实际外海为 -1.70 米。盐雾会越过压顶，藻带留在最高水位以下。
        float h=y+.326*(mac.r-.5)+.389*(wash.a-.5)+.144*(dust.a-.5)+.079*(faults.r-.5);
        half splash=(1-smoothstep(-.62,1.27,h+.92*(run.g-.5)))*standing;
        half tide=(1-smoothstep(-1.45,-.824,h))*standing;
        half highTide=(1-smoothstep(.063,.294,abs(h+1.095)))*standing;
        half pocket=smoothstep(.416h,.783h,.51*wash.r+.26*mac.a+.23*run.a);
        half shell=saturate(deposit*(.079+.176*pocket)+(.32+.48*deposit)*splash+.097*up*deposit)*(.63+.57*faults.r);
        shell*=1-.864*tide;
        color=lerp(color,half3(.439,.413,.36),saturate(.493*shell+.376*highTide));
        color=lerp(color,half3(.066,.079,.048)*(.72+.57*dust.a),.571*tide);
        rough+=.093*shell-.081*tide;
        damp+=.466*tide+.086*splash;
    }
    UNITY_BRANCH if(works>.5)
    {
        float h=y+.413*(wash.a-.5)+.62*(mac.r-.5)+.09*(faults.g-.5);
        half ground=(1-smoothstep(.17,1.72,h))*standing;
        half oil=smoothstep(.332,.825,.57*deposit+.19*thread+.17*dust.r+.24*ground+.16*halo);
        oil*=saturate(.295+.768*ground+.39*up+.297*halo);
        color=lerp(color,half3(.036,.031,.021)*(.83+.35*dust.a),.783*oil);
        rough-=.236*oil;
        damp+=.176*oil;
    }
    damp=saturate(damp);
}
#endif
