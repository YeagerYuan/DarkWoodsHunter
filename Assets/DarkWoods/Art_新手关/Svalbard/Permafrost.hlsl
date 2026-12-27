#ifndef SVALBARD_PERMAFROST
#define SVALBARD_PERMAFROST
TEXTURE2D(_Cycle);
TEXTURE2D(_Sectors);
TEXTURE2D(_Imprint);

// 每个索引指向 4 米见方的一个投影面。深度和朝向分离上下层、墙脚和竖井。
// R 与 G 分别是大范围环境遮蔽和近场接触，B 为实灯背面的挡光，A 记录手推车痕迹。
half4 VaultTrace(float3 p, float3 n)
{
    float3 an=abs(n);
    bool floorFace=an.y>.96;
    bool side=an.x>an.z;
    int face = floorFace ? 0 : side ? (n.x>0 ? 1 : 2) : (n.z>0 ? 3 : 4);
    float3 block = floor((p+n*.022)*.25);
    int3 cell = (int3)block+int3(4,8,4);
    half4 trace = half4(0,0,0,0);
    UNITY_BRANCH if (all(cell>=0) && all(cell < int3(64,32,48)) && n.y>=-.1 && max(an.x,max(an.y,an.z))>=.96)
    {
        int address=cell.x+64*(cell.y+32*(cell.z+48*face));
        float4 entry=round(LOAD_TEXTURE2D(_Sectors,int2(address&1023,address>>10))*255.);
        UNITY_BRANCH if (entry.z>=.5)
        {
            float3 relative=p-block*4;
            float depth=floorFace?relative.y:side?relative.x:relative.z;
            float expected=entry.w*.016-.04;
            if (floorFace && abs(p.y-50.6)<.01 && p.x>178.9 && p.x<192.1 && p.z>100.4 && p.z<113.6)
                expected+=.2;
            if (abs(expected-depth)<=.062)
            {
                float2 uv=floorFace?relative.xz:side?relative.zy:relative.xy;
                float2 key=(32.*entry.xy+3.+uv*.25*(entry.z*32.-6.))*(1./4096.);
                // 最粗一级仅覆盖边界留白，图块之间不串色。
                float mip=clamp(log2(max(.0001,distance(_WorldSpaceCameraPos,p)*(entry.z*.013))),0.,1.25);
                trace=SAMPLE_TEXTURE2D_LOD(_Imprint,sampler_LinearClamp,key,mip);
            }
        }
    }
    return trace;
}
#endif
