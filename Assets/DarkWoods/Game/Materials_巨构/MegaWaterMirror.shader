Shader "DarkWoods/MegaWaterMirror"
{
    // 记忆殿地面上的一层薄水。倒影不靠反射探针：房间是个方盒子，直接把反射光线和房间内框求交，
    // 算出打到的是墙、顶还是光缝，所以任何画质设置下都能看到那道光缝的倒影。
    Properties
    {
        _Deep ("水体颜色", Color) = (0.020, 0.024, 0.028, 1)
        _Wall ("倒影里的墙色", Color) = (0.40, 0.41, 0.42, 1)
        _Glow ("倒影里的光缝色", Color) = (1.15, 1.20, 1.25, 1)
        _RoomMin ("房间内框最小点", Vector) = (0, 0, 0, 0)
        _RoomMax ("房间内框最大点", Vector) = (1, 1, 1, 0)
        _Slit ("光缝 z0 z1，地缝 x0 x1", Vector) = (0, 1, 0, 1)
        _Strip ("地缝顶高", Float) = 19
        _Ripple ("波纹", Range(0, 0.05)) = 0.006
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "MegaWaterForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Input { float3 pos : POSITION; float3 normal : NORMAL; };
            struct Interpolated { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float fogFactor : TEXCOORD2; };
            CBUFFER_START(UnityPerMaterial)
                float4 _Deep, _Wall, _Glow, _RoomMin, _RoomMax, _Slit;
                float _Strip, _Ripple;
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

            half4 frag(Interpolated i) : SV_Target
            {
                float3 p = i.world;
                float3 n = normalize(i.normal);
                float3 v = normalize(p - _WorldSpaceCameraPos);
                float top = step(0.5, n.y);
                float t = _Time.y;
                float2 rip = float2(sin(p.x * 1.7 + t * 0.6) + sin(p.z * 2.3 - t * 0.45), sin(p.z * 1.9 + t * 0.5) + sin(p.x * 2.6 - t * 0.4)) * _Ripple;
                float3 wn = normalize(float3(rip.x, 1.0, rip.y));
                float3 r = reflect(v, wn);
                r.y = max(r.y, 0.02);
                r = normalize(r);

                float3 pos01 = step(float3(0.0, 0.0, 0.0), r);
                float3 rr = (pos01 * 2.0 - 1.0) * max(abs(r), float3(0.0001, 0.0001, 0.0001));
                float3 tt = (lerp(_RoomMin.xyz, _RoomMax.xyz, pos01) - p) / rr;
                tt = max(tt, float3(0.0, 0.0, 0.0));
                float th = min(tt.x, min(tt.y, tt.z));
                float3 h = p + r * th;

                float slitMid = 0.5 * (_Slit.x + _Slit.y);
                float slitHalf = 0.5 * (_Slit.y - _Slit.x);
                float inSlit = 1.0 - smoothstep(0.0, 0.10, abs(h.z - slitMid) - slitHalf);
                float isEast = step(tt.x, th + 0.001) * pos01.x;
                float isTop = step(tt.y, th + 0.001);
                float isSouth = step(tt.z, th + 0.001) * (1.0 - pos01.z);
                float strip = isSouth * (1.0 - smoothstep(_Strip - 0.05, _Strip + 0.05, h.y)) * step(_Slit.z, h.x) * step(h.x, _Slit.w);
                float bright = saturate(saturate(isEast + isTop) * inSlit + strip);

                float nearSlit = exp(-length(h.xz - float2(_RoomMax.x, slitMid)) / 10.0);
                float3 wall = _Wall.rgb * (0.50 + 0.60 * nearSlit) * lerp(1.0, 0.6, isTop);
                float3 refl = lerp(wall, _Glow.rgb, bright);

                float cosv = saturate(dot(-v, wn));
                float fres = 0.30 + 0.70 * pow(1.0 - cosv, 4.0);
                float3 col = lerp(_Deep.rgb, refl, fres * top);
                col = MixFog(col, i.fogFactor);
                return half4(col, 1.0);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
