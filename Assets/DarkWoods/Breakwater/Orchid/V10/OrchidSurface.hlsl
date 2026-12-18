#ifndef DWH_ORCHID_SURFACE_INCLUDED
#define DWH_ORCHID_SURFACE_INCLUDED

// Vertex RG contains linear metal and smoothness. B is the emitter weight.
// A distinguishes paint accents, the grip and the position along the ribbon.
half OrchidSurface(half3 tex, half4 data, half blue, half gripGlow, half3 emission,
                   out half3 paint, out half3 glow)
{
    #ifdef UNITY_COLORSPACE_GAMMA
        tex = tex * (tex * (tex * 0.305306011 + 0.682171111) + 0.012522878);
    #endif
    half mainStrip = step(0.18, data.a);
    half chroma = max(tex.r, 0.46 * tex.b) - 1.2 * tex.g;
    half detail = saturate((chroma - 0.014) * 16.667);
    half mask = step(0.03, data.a) * lerp(detail, 1.0, mainStrip);
    half t = saturate((data.a - 0.2) * 1.25);
    half t1 = saturate(t * 3.225806);
    half t2 = saturate((t - 0.31) * 1.449275);
    half3 low = lerp(half3(1.0,0.002,0.047),half3(0.024,0.022,1.0),blue);
    half3 mid = lerp(half3(1.0,0.003,0.127),half3(0.002,0.096,1.0),blue);
    half3 high = lerp(half3(1.0,0.195,0.003),half3(0.001,0.675,1.0),blue);
    half3 ramp = lerp(lerp(low,mid,t1),high,t2);
    half level = max(tex.r,0.74 * tex.b);
    half3 coolPaint = level * ramp + 0.16 * min(tex.g,tex.b);
    paint = lerp(tex,coolPaint,mask * blue);
    half strength = data.b * mask * lerp(gripGlow,1.0,mainStrip) * saturate(1.58 * level);
    glow = ramp * strength * emission;
    #ifdef UNITY_COLORSPACE_GAMMA
        paint = max(1.055 * pow(max(paint,0.00001),0.41666667) - 0.055,0.0);
        glow = max(1.055 * pow(max(glow,0.00001),0.41666667) - 0.055,0.0);
    #endif
    return mask;
}

#endif
