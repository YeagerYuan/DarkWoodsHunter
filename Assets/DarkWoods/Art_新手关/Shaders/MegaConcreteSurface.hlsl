#ifndef DARKWOODS_CONCRETE_SURFACE
#define DARKWOODS_CONCRETE_SURFACE
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D_ARRAY(_AlbedoArray); SAMPLER(sampler_AlbedoArray);
TEXTURE2D_ARRAY(_NormalArray); SAMPLER(sampler_NormalArray);
TEXTURE2D_ARRAY(_MaskArray); SAMPLER(sampler_MaskArray);
TEXTURE2D(_RoofHeights); SAMPLER(sampler_RoofHeights);
TEXTURE2D(_SunDepths); SAMPLER(sampler_SunDepths);

CBUFFER_START(UnityPerMaterial)
    float4 _OverallTint;
    float4 _RoofRect, _SunRect, _SunU, _SunV, _ToSun;
    float _WallMeters, _LayerMeters, _BrushedMeters, _FloorMeters;
    float _DamagedMeters, _StainedMeters, _MossMeters;
    float _LayerAmount, _BrushedAmount, _DamageAmount, _WetAmount, _MossAmount, _MacroAmount;
CBUFFER_END

// 正交投影的局部基底用于颜色、法线和显式纹理梯度；斜面只在主轴权重接近时混合。
struct PlaneUV { float2 uv, dx, dy; half3 tangent, bitangent; };
struct Concrete { half3 color, slope, mask; };

float ConcreteHash(float2 v)
{
    float3 q = frac(float3(v.xyx) * 0.1031);
    q += dot(q, q.yzx + 33.33);
    return frac((q.x + q.y) * q.z);
}

float Noise2(float2 p)
{
    float2 cell = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(ConcreteHash(cell), ConcreteHash(cell + float2(1,0)), f.x),
                lerp(ConcreteHash(cell + float2(0,1)), ConcreteHash(cell + 1), f.x), f.y);
}

float Zone(float3 p, float3 lo, float3 hi)
{
    return saturate(1.0 - length(max(max(lo-p, p-hi), 0.0)) / 0.6);
}

float InteriorMask(float3 p)
{
    float covered = Zone(p, float3(-8.65,-0.27,-14.15), float3(9.85,40.15,13.15));
    covered = max(covered, Zone(p, float3(90.35,17.65,109.95), float3(108.55,58.15,133.25)));
    covered = max(covered, Zone(p, float3(103.85,-24.25,119.35), float3(108.15,17.95,123.65)));
    covered = max(covered, Zone(p, float3(175.85,-11.35,104.35), float3(186.15,-2.05,108.65)));
    return max(covered, Zone(p, float3(185.85,-330.15,91.35), float3(216.15,48.15,121.65)));
}

float RoofY(float2 xz)
{
    return SAMPLE_TEXTURE2D_LOD(_RoofHeights, sampler_RoofHeights, (xz - _RoofRect.xy) * _RoofRect.zw, 0).r;
}

float OpenAndLit(float3 p, float3 n)
{
    float2 uv = (float2(dot(p, _SunU.xyz), dot(p, _SunV.xyz)) - _SunRect.xy) * _SunRect.zw;
    float front = SAMPLE_TEXTURE2D_LOD(_SunDepths, sampler_SunDepths, uv, 0).r;
    float sun = 1.0 - smoothstep(0.4, 1.1, front - dot(p, _ToSun.xyz));
    float sky = 1.0 - smoothstep(0.20, 0.65, RoofY(p.xz) - p.y);
    return sky * sun * smoothstep(0.02, 0.30, dot(n, _ToSun.xyz));
}

Concrete ReadLayer(PlaneUV plane, float slice, float meters)
{
    float scale = rcp(max(0.05, meters));
    float2 uv = plane.uv * scale, dx = plane.dx * scale, dy = plane.dy * scale;
    Concrete s;
    s.color = SAMPLE_TEXTURE2D_ARRAY_GRAD(_AlbedoArray, sampler_AlbedoArray, uv, slice, dx, dy).rgb;
    // 扫描中的暖色地衣、土污仍留少量色相，基体向中性水泥靠拢。
    // 只校正非苔藓层的线性反照率，不改灯光、遮罩或原有色调控制。
    if (slice < 5.5)
    {
        half luminance = dot(s.color, half3(0.2126h, 0.7152h, 0.0722h));
        s.color = (luminance + (s.color - luminance) * 0.24h)
            * (slice >= 3.0 ? 1.25h : 1.12h) + 0.008h;
    }
    half3 normalTS = UnpackNormal(SAMPLE_TEXTURE2D_ARRAY_GRAD(_NormalArray, sampler_NormalArray, uv, slice, dx, dy));
    s.slope = (normalTS.x * plane.tangent + normalTS.y * plane.bitangent) / max(normalTS.z, 0.32h);
    s.mask = SAMPLE_TEXTURE2D_ARRAY_GRAD(_MaskArray, sampler_MaskArray, uv, slice, dx, dy).rgb;
    return s;
}

void AddLayer(inout Concrete base, PlaneUV projection, float slice, float meters, float coverage)
{
    UNITY_BRANCH if (coverage > 0.005)
    {
        Concrete layer = ReadLayer(projection, slice, meters);
        float w = saturate(coverage + (layer.mask.b - base.mask.b) * coverage * (1.0 - coverage) * 1.5);
        base.color = lerp(base.color, layer.color, w);
        base.slope = lerp(base.slope, layer.slope, w);
        base.mask = lerp(base.mask, layer.mask, w);
    }
}

#include "../Svalbard/Formwork.hlsl"

Concrete Wall(PlaneUV uv, float3 p, float3 n, float macro, float interior)
{
    Concrete s = ReadLayer(uv, 0, _WallMeters);
    // 相邻浇筑段保留各自的水平分层线，避免整面百米长墙重复同一条细纹。
    // 分段交界处渐退到板模基材；主材的拉杆孔、板缝和纹理比例始终连续。
    float pour = uv.uv.x / 11.7;
    float inPour = frac(pour);
    float jointFade = smoothstep(0.0, 0.075, min(inPour, 1.0 - inPour));
    float phase = ConcreteHash(float2(floor(pour), floor(dot(p, n) * 0.22 + 0.5)));
    PlaneUV strataUV = uv;
    strataUV.uv += _LayerMeters * float2(phase * 0.61, phase);
    float layers = smoothstep(0.43, 0.72, 0.72 * macro + 0.28 * Noise2(uv.uv / 8.3 + 5.2));
    float footprint = max(length(uv.dx), length(uv.dy));
    float fineStrata = 1.0 - 0.66 * smoothstep(0.028, 0.15, footprint);
    AddLayer(s, strataUV, 1, _LayerMeters, layers * _LayerAmount * jointFade * fineStrata);
    float facingSun = saturate(dot(n, _ToSun.xyz));
    float brushed = smoothstep(0.52, 0.75, Noise2(uv.uv / 28.0 + 18.7)) * facingSun;
    AddLayer(s, uv, 2, _BrushedMeters, brushed * _BrushedAmount);

    // 向外探一小段得到相邻露天平台高度，室内和下层平台使用该区实际标高。
    float nextY = RoofY(p.xz + n.xz * 0.9);
    float foot = max(LocalFloor(p), nextY <= p.y + 0.12 ? nextY : -1e4);
    float rise = lerp(1.0, 3.0, Noise2(float2(uv.uv.x * 0.55, 48.1)));
    float damp = 1.0 - smoothstep(0.12, rise, p.y - foot);
    float capY = RoofY(p.xz - n.xz * 0.75);
    float streak = smoothstep(0.46, 0.78, Noise2(uv.uv * float2(2.5, 0.16) + 41.6));
    float runoff = (1.0 - smoothstep(0.1, 3.0 + 4.0 * streak, abs(capY - p.y))) * streak * (1.0 - interior);
    float wet = saturate((damp * (0.62 + 0.20 * interior) + runoff * 0.8) * _WetAmount);
    s.color *= 1.0 - 0.40 * wet;
    s.mask.g = lerp(s.mask.g, min(s.mask.g, 0.48h), wet);
    FormWall(s,uv,p,n,macro,interior);
    return s;
}

Concrete FloorSurface(PlaneUV uv, float3 p, float3 n, float macro, float interior, half4 traces)
{
    Concrete s = ReadLayer(uv, 3, _FloorMeters);
    float middle = Noise2(p.xz / 3.8 + 23.9);
    float grain = Noise2(p.xz / 0.47 + 6.17);
    float damaged = smoothstep(0.56, 0.72, 0.4 * macro + 0.44 * middle + 0.16 * grain);
    AddLayer(s, uv, 4, _DamagedMeters, damaged * _DamageAmount);
    float moisture = Noise2(p.xz / 7.7 - 16.4) * 0.65 + middle * 0.25 + grain * 0.1;
    float wet = smoothstep(0.50, 0.74, moisture + interior * 0.08) * _WetAmount;
    AddLayer(s, uv, 5, _StainedMeters, wet);
    s.color *= 1.0 - wet * 0.18;
    s.mask.g = lerp(s.mask.g, min(s.mask.g, 0.38h), wet * 0.70);
    float moss = smoothstep(0.60, 0.73, moisture * 0.64 + Noise2(p.xz * 1.36 + 11.2) * 0.22 + grain * 0.14);
    moss *= _MossAmount * (1.0 - interior) * smoothstep(0.70, 0.95, n.y);
    UNITY_BRANCH if (moss > 0.005)
        AddLayer(s, uv, 6, _MossMeters, moss * OpenAndLit(p,n));
    FormFloor(s,uv,p,n,macro,interior,traces);
    return s;
}

void AccumulatePlane(inout Concrete sum, float w, PlaneUV uv, int axis, float3 p, float3 n, float macro, float inside, half4 traces)
{
    UNITY_BRANCH if (w > 0.0)
    {
        Concrete layer;
        if (axis == 1 && n.y > 0.0)
            layer = FloorSurface(uv, p, n, macro, inside, traces);
        else if (axis == 1)
        {
            layer = ReadLayer(uv, 0, _WallMeters);
            layer.color *= 0.82h;
        }
        else
            layer = Wall(uv, p, n, macro, inside);
        sum.color += w * layer.color;
        sum.slope += w * layer.slope;
        sum.mask += w * layer.mask;
    }
}

PlaneUV Projection(float3 p, float3 px, float3 py, half3 tangent, half3 bitangent)
{
    PlaneUV result;
    result.tangent = tangent;
    result.bitangent = bitangent;
    result.uv = float2(dot(p,tangent), dot(p,bitangent));
    result.dx = float2(dot(px,tangent), dot(px,bitangent));
    result.dy = float2(dot(py,tangent), dot(py,bitangent));
    return result;
}

Concrete ProjectConcrete(float3 p, float3 n, out half3 normalWS)
{
    float3 px = ddx(p), py = ddy(p);
    float3 an = abs(n);
    float threshold = max(max(an.x, an.y), an.z) * 0.70;
    float3 weight = max(an - threshold, 0.0);
    weight *= weight;
    weight /= dot(weight, float3(1,1,1));
    float3 side = sign(n);
    float2 broadUV = float2(p.x + p.y * 0.44, p.z - p.y * 0.72);
    float macro = Noise2(broadUV / 34.0 + 3.25);
    float warmth = Noise2(broadUV / 52.0 - 7.4) - 0.5;
    float inside = InteriorMask(p);
    half4 traces = VaultTrace(p,n);
    Concrete s = (Concrete)0;
    AccumulatePlane(s,weight.x,Projection(p,px,py,half3(0,0,-side.x),half3(0,1,0)),0,p,n,macro,inside,traces);
    AccumulatePlane(s,weight.y,Projection(p,px,py,half3(1,0,0),half3(0,0,-side.y)),1,p,n,macro,inside,traces);
    AccumulatePlane(s,weight.z,Projection(p,px,py,half3(side.z,0,0),half3(0,1,0)),2,p,n,macro,inside,traces);
    s.color *= _OverallTint.rgb * (1.0 + (macro - 0.5) * 0.62 * _MacroAmount);
    s.color *= 1.0 + warmth * _MacroAmount * float3(0.105, 0.025, -0.075);
    half contact = 1.0 - saturate(.63*traces.r+.53*traces.g+.47*traces.b);
    s.color *= lerp(.115,1.,contact);
    s.mask.r *= max(.26,1.-traces.r-.43*traces.g);
    s.mask.g = lerp(s.mask.g,.79,.62*(1.-contact));
    normalWS = normalize(n + 1.08 * (s.slope - n * dot(n,s.slope)));
    return s;
}
#endif
