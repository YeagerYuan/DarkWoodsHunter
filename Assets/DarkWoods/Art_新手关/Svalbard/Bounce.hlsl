#ifndef SVALBARD_BOUNCE_INCLUDED
#define SVALBARD_BOUNCE_INCLUDED

// 仅种子库材质读取。三线性插值 1 m 的间接辐照度与一阶方向矩。
// 每一水平层 256 × 160 像素，单独留出 8 个空行。与主工程 APV 共存。
TEXTURE2D(_SvalDiffuse);
TEXTURE2D(_SvalLobe);

float2 SvalLightCoord(float2 xz,float row)
{
    float v=floor(row*.125);
    return (xz+float2((row-8*v)*256.,v*168.))*(1./2048.);
}
half3 ColdBounce(float3 world, half3 n,half3 ambient)
{
    float3 loc=world+n*.46+float3(16.,31.5,16.);
    half3 result=ambient;
    UNITY_BRANCH if(all(loc>=float3(.51,0.,.51)) && all(loc<=float3(255.49,94.999,159.49)))
    {
        float y=floor(loc.y);
        half t=loc.y-y;
        float2 uv0=SvalLightCoord(loc.xz,y),uv1=SvalLightCoord(loc.xz,y+1.);
        half4 term=lerp(SAMPLE_TEXTURE2D_LOD(_SvalDiffuse,sampler_LinearClamp,uv0,0),
                        SAMPLE_TEXTURE2D_LOD(_SvalDiffuse,sampler_LinearClamp,uv1,0),t);
        half4 weighted=lerp(SAMPLE_TEXTURE2D_LOD(_SvalLobe,sampler_LinearClamp,uv0,0),
                            SAMPLE_TEXTURE2D_LOD(_SvalLobe,sampler_LinearClamp,uv1,0),t);
        // 角落不受另一侧墙面漏色，室外保留原有天空曝光。
        half open=smoothstep(.048,.228,weighted.a);
        half hemi=clamp(1.+dot(weighted.rgb*2.-1.,n)*1.723,.144,2.46);
        half3 bounced=term.rgb*term.rgb*(.455*hemi);
        half valid=smoothstep(.008,.26,term.a);
        half3 occluded=ambient*lerp(.39,.813,open);
        half3 indirect=occluded+bounced*(1.02-.64*open)*(.246+.754*term.a);
        result=lerp(ambient,indirect,valid);
    }
    return result;
}
#endif
