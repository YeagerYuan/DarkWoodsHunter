// 露天街区的地面与近景倒影共用低点和湿边。跟随世界位置，镜头移动时不漂移。
#ifndef HYPNOS_STREET_RAIN
#define HYPNOS_STREET_RAIN
half2 StreetPool(half control,half4 macro,half4 middle,half4 grit,half4 grain)
{
    half height=control+.117h*(middle.a-.5h)+.134h*(grit.b-.5h)
                +.049h*(grain.r-.5h)+.099h*(macro.r-.5h);
    half aa=min(.067h,.51h*fwidth(height));
    half water=smoothstep(.438h-aa,.536h+aa,height);
    half bank=smoothstep(.298h-aa,.439h+aa,height)*(1-smoothstep(.465h,.549h,height));
    return half2(water,bank);
}
#endif
