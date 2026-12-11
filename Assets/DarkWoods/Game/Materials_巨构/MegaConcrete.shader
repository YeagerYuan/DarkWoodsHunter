Shader "DarkWoods/MegaConcrete"
{
    // 巨构用的粗混凝土：世界坐标程序纹理（浇筑分层线、模板拉杆孔、雨水污渍、苔藓），不需要贴图和 UV。
    // 室内分区（压暗环境光、关掉阳光、换浅色混凝土）和局部补光是生成脚本直接写进着色器里的常量，
    // 所以不依赖 URP 的附加光数量限制，也不需要烘焙。以后换成正式材质时整个着色器可以直接丢掉。
    Properties
    {
        _Base ("混凝土底色", Color) = (0.46, 0.455, 0.44, 1)
        _Pale ("浅色混凝土（记忆殿）", Color) = (0.72, 0.72, 0.71, 1)
        _Moss ("苔藓色", Color) = (0.30, 0.35, 0.17, 1)
        _MossAmount ("苔藓量", Range(0, 1)) = 0.7
        _Detail ("模板线与污渍强度", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "MegaConcreteForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Input { float3 pos : POSITION; float3 normal : NORMAL; };
            struct Interpolated { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float fogFactor : TEXCOORD2; };
            CBUFFER_START(UnityPerMaterial)
                float4 _Base, _Pale, _Moss;
                float _MossAmount, _Detail;
            CBUFFER_END

            Interpolated vert(Input v)
            {
                Interpolated o;
                o.world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.fogFactor = ComputeFogFactor(o.pos.z);
                return o;
            }

            float MegaHash(float3 p)
            {
                p = frac(p * 0.1031);
                p += dot(p, p.zyx + 31.32);
                return frac((p.x + p.y) * p.z);
            }

            float MegaNoise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = MegaHash(i);
                float n100 = MegaHash(i + float3(1.0, 0.0, 0.0));
                float n010 = MegaHash(i + float3(0.0, 1.0, 0.0));
                float n110 = MegaHash(i + float3(1.0, 1.0, 0.0));
                float n001 = MegaHash(i + float3(0.0, 0.0, 1.0));
                float n101 = MegaHash(i + float3(1.0, 0.0, 1.0));
                float n011 = MegaHash(i + float3(0.0, 1.0, 1.0));
                float n111 = MegaHash(i + float3(1.0, 1.0, 1.0));
                float a = lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y);
                float b = lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y);
                return lerp(a, b, f.z);
            }

            // 每隔 1 个单位一条线，width 是线的半宽（单位：格）。远处自动淡出。
            float MegaLine(float x, float width)
            {
                float aa = max(fwidth(x), 0.00001);
                float dist = abs(frac(x + 0.5) - 0.5);
                return (1.0 - smoothstep(max(0.0, width - aa * 0.5), width + aa * 0.5, dist)) * saturate(1.0 - aa * 4.0);
            }

            // 室内分区：盒子内部环境光乘 amb、阳光乘 sun、浅色混凝土比例 pale，盒子外 0.6 米内过渡。
            void MegaZone(float3 p, float3 bmin, float3 bmax, float amb, float sun, float pale, inout float za, inout float zs, inout float zp)
            {
                float3 d = max(max(bmin - p, p - bmax), float3(0.0, 0.0, 0.0));
                float w = saturate(1.0 - length(d) / 0.6);
                za = lerp(za, amb, w);
                zs = lerp(zs, sun, w);
                zp = lerp(zp, pale, w);
            }

            // 局部补光：没有阴影的点光，range 之外为 0。
            float3 MegaGlow(float3 p, float3 n, float3 lp, float3 lc, float range)
            {
                float3 d = lp - p;
                float dist = length(d);
                float k = dist / range;
                float att = saturate(1.0 - k * k);
                att = att * att / (1.0 + (k / 0.3) * (k / 0.3));
                float nd = saturate(dot(n, d / max(dist, 0.0001))) * 0.75 + 0.25;
                return lc * (nd * att);
            }

            half4 frag(Interpolated i) : SV_Target
            {
                float3 n = normalize(i.normal);
                float3 p = i.world;
                float3 an = abs(n);
                float wallMask = step(an.y, 0.5);
                float up = saturate(n.y * 5.0 - 3.0);
                float horiz = an.x > an.z ? p.z : p.x;

                float za = 1.0;
                float zs = 1.0;
                float zp = 0.0;
                MegaZone(p, float3(-8.65, -0.27, -14.15), float3(9.85, 40.15, 13.15), 0.55, 0.0, 0.0, za, zs, zp);   // 筒仓
                MegaZone(p, float3(90.35, 17.65, 109.95), float3(108.55, 58.15, 133.25), 1.2, 0.0, 1.0, za, zs, zp);   // 记忆殿
                MegaZone(p, float3(103.85, -24.25, 119.35), float3(108.15, 17.95, 123.65), 0.42, 0.0, 0.0, za, zs, zp);   // 深井
                MegaZone(p, float3(175.85, -11.35, 104.35), float3(186.15, -2.05, 108.65), 0.6, 0.0, 0.0, za, zs, zp);   // 方塔门洞
                MegaZone(p, float3(185.85, -330.15, 91.35), float3(216.15, 48.15, 121.65), 0.34, 0.0, 0.0, za, zs, zp);   // 方塔

                float big = MegaNoise(p / 9.0 + 17.0);
                float mid = MegaNoise(p / 3.1 + 5.0);
                float fine = MegaNoise(p / 0.9 + 2.0);
                float tone = 0.78 + 0.34 * big + 0.16 * (mid - 0.5) + 0.12 * (fine - 0.5);
                float streak = MegaNoise(float3(horiz / 1.3, p.y / 38.0, 3.3));
                tone *= lerp(1.0, 0.62 + 0.50 * streak, wallMask * _Detail);
                float joint = max(MegaLine(p.y / 3.6, 0.010), MegaLine(horiz / 14.4, 0.0025)) * wallMask;
                float2 hg = float2(horiz / 1.2, p.y / 1.2 + 0.5);
                float2 hc = frac(hg) - 0.5;
                float haa = max(fwidth(hg.x), fwidth(hg.y));
                float hole = (1.0 - smoothstep(0.020, 0.020 + haa * 1.5, length(hc))) * saturate(1.0 - haa * 12.0) * wallMask;
                tone *= 1.0 - _Detail * (0.20 * joint + 0.45 * hole);
                float3 albedo = lerp(_Base.rgb, _Pale.rgb, zp) * tone * float3(1.0, 0.985, 0.955);

                float mn = MegaNoise(p / 2.6 + 11.0) * 0.6 + MegaNoise(p / 0.7 + 12.0) * 0.4;
                float mossUp = saturate((mn - 0.56) * 4.0) * up;
                float mossSide = saturate((mn - 0.63) * 6.0) * wallMask * saturate(1.2 - streak * 1.6) * 0.55;
                float moss = max(mossUp, mossSide) * _MossAmount * (1.0 - zp) * saturate(za * 2.0 - 0.7);
                float3 mossCol = _Moss.rgb * (0.8 + 0.5 * MegaNoise(p / 0.6 + 13.0));
                albedo = lerp(albedo, mossCol, moss);

                Light light = GetMainLight(TransformWorldToShadowCoord(p));
                float ndl = saturate(dot(n, light.direction));
                float3 sunLight = light.color * (ndl * light.shadowAttenuation * zs);
                float3 amb = max(SampleSH(n), float3(0.0, 0.0, 0.0)) * (za * lerp(0.62, 1.0, saturate((p.y + 60.0) / 80.0)));
                float3 loc = float3(0.0, 0.0, 0.0);
                loc += MegaGlow(p, n, float3(106.6, 22.0, 121.55), float3(0.8514, 0.9207, 0.99), 22.0);   // 记忆殿_光缝灯1
                loc += MegaGlow(p, n, float3(106.6, 34.0, 121.55), float3(0.8514, 0.9207, 0.99), 24.0);   // 记忆殿_光缝灯2
                loc += MegaGlow(p, n, float3(106.6, 48.0, 121.55), float3(0.8514, 0.9207, 0.99), 24.0);   // 记忆殿_光缝灯3
                loc += MegaGlow(p, n, float3(95.5, 18.5, 111.2), float3(0.81, 0.846, 0.9), 12.0);   // 记忆殿_地缝灯1
                loc += MegaGlow(p, n, float3(102.5, 18.5, 111.2), float3(0.81, 0.846, 0.9), 12.0);   // 记忆殿_地缝灯2
                loc += MegaGlow(p, n, float3(201.0, -34.0, 106.5), float3(0.63, 0.5985, 0.5355), 34.0);   // 方塔_光束灯1
                loc += MegaGlow(p, n, float3(201.0, -6.0, 106.5), float3(0.81, 0.7695, 0.6885), 36.0);   // 方塔_光束灯2
                loc += MegaGlow(p, n, float3(201.0, 20.0, 106.5), float3(0.99, 0.9405, 0.8415), 36.0);   // 方塔_光束灯3
                loc += MegaGlow(p, n, float3(201.0, 42.0, 106.5), float3(1.17, 1.1115, 0.9945), 34.0);   // 方塔_光束灯4
                loc += MegaGlow(p, n, float3(0.5, 22.0, 4.0), float3(1.458, 1.5066, 1.5714), 30.0);   // 筒仓_顶光
                loc += MegaGlow(p, n, float3(108.0, -38.0, 105.5), float3(0.648, 0.756, 0.9), 55.0);   // 竞技场_深渊光1
                loc += MegaGlow(p, n, float3(124.0, -38.0, 105.5), float3(0.648, 0.756, 0.9), 55.0);   // 竞技场_深渊光2

                float3 col = albedo * (amb + sunLight + loc);
                col = MixFog(col, i.fogFactor);
                // 往深处去逐渐化进雾里（室内分区里化进黑暗里），做出深不见底的感觉。
                float openAir = saturate((za - 0.34) / 0.5);
                float abyss = saturate((-50.0 - p.y) / 150.0);
                abyss = abyss * abyss * (3.0 - 2.0 * abyss);
                col = lerp(col, unity_FogColor.rgb * lerp(0.06, 1.0, openAir), abyss);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
