Shader "DarkWoods/Combat/LeviathanWarning"
{
    Properties
    {
        _Mode ("水柱 / 扫射 / 横贯", Float) = 0
        _Wave ("波前半径、偏移、横线、进度", Vector) = (0, 0, 1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-32" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest LEqual Offset -1,-1
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Wave;
                float _Mode;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 p : TEXCOORD0;
                float2 steel : TEXCOORD1;
            };

            Varyings vert(float3 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varyings o;
                float3 world = TransformObjectToWorld(vertex);
                o.positionCS = TransformWorldToHClip(world);
                o.steel = world.xz;
                o.p = 2 * uv - 1;
                return o;
            }

            // 透视缩小时保留波前亮度，细丝超过像素密度后退为平均亮度。
            float lineAA(float d, float halfWidth, float pixel)
            {
                float w = max(halfWidth, pixel * .42);
                return 1 - smoothstep(w - pixel * .55, w + pixel * .55, abs(d));
            }

            float silk(float cycle)
            {
                float visibility = 1 - smoothstep(.2, .6, fwidth(cycle));
                float k = saturate(1 - abs(frac(cycle) - .5) * 4);
                return lerp(.167, k * k, visibility);
            }

            // 潮湿钢板保留沿风向被雨切断的反光。仅调节光晕，边界与倒计时仍取判定坐标。
            half wetGlint(float2 steel)
            {
                float across = dot(steel, float2(-.409, .912));
                float along = dot(steel, float2(.912, .409));
                float ripple = sin(along * 4.2 + _Time.y * 4.6);
                return silk(7.6 * across + .39 * ripple + .33 * along);
            }

            half4 disc(float2 p, half glint)
            {
                // 普通水柱只改半径。扫射保持等径且偏移圆心，仅在接光圆阵内显示相交弧。
                float r = length(p);
                float2 q = p - float2(0, _Wave.y);
                float d = length(q) - _Wave.x;
                float px = clamp(fwidth(r), .0004, .13);
                float dx = clamp(fwidth(d), .0004, .13);
                float mask = saturate((1 - r) / px + .5);
                float rim = lineAA(1 - r, .014, px);
                float crest = lineAA(d, .011, dx);
                float foam = exp2(-abs(d) * 40);
                float tail = exp2(-abs(d) * 10) * saturate(-d * 32);
                float outer = exp2(-max(0, 1 - r) * 13);
                float sparks = silk(p.x * 32 + p.y * 24 + (r - abs(d)) * 9 - 2 * _Wave.w);
                float finish = smoothstep(.75, 1, _Wave.w);

                // 背光侧压暗，亮面与暗面都能读出蓝色边界。扫射的接光弧比密集水圈更亮。
                float sweep = step(.5, _Mode);
                float key = max(lineAA(d, .043, dx), lineAA(1 - r, .048, px));
                float blue = outer * (.62 + .34 * sparks) + tail * (.56 + 1.15 * sparks);
                half3 c = half3(.001, .011, .04) * (1 + finish + sweep * .5);
                c += half3(.002, .132, .73) * blue * (.91 + .55 * glint);
                c += half3(.015, .47, 1.23) * (rim * (.68 + sweep * .48) + foam);
                c += half3(.79, 1.25, 1.5) * crest * (1 + .22 * sweep + .19 * finish);
                c += half3(.018, .18, .34) * glint * (outer + tail + foam);
                half alpha = saturate(.36 + .37 * blue + .39 * key + .5 * foam + crest);
                return half4(c, alpha) * mask;
            }

            half4 lane(float2 p, half glint)
            {
                // 外海在甲板 +X 侧。波前向引桥推进，尚未到达的区域始终能看清两条边界。
                float d = p.x - _Wave.z;
                float side = 1 - abs(p.y);
                float px = clamp(fwidth(p.x), .0001, .045);
                float py = clamp(fwidth(p.y), .0004, .13);
                float rail = lineAA(side, .026, py);
                float front = lineAA(d, .0032, px);
                float wake = saturate(d / px + .5);
                float scroll = _Wave.w * 5;
                float s = sin(p.y * 21 + d * 3 - scroll);
                float streaks = silk(p.y * 11 + .28 * s + d * .85);
                float shafts = .5 + .5 * sin(p.y * 10 - .33 * scroll + 1.4 * s);
                float trail = wake * exp2(-max(0, d) * 4.8);
                float power = trail * (.25 + .85 * shafts + .79 * streaks);
                float edge = exp2(-side * 7);
                float hot = exp2(-abs(d) * 43);
                half3 c = half3(.001, .012, .039) * (1 + wake);
                c += half3(.002, .15, .72) * (edge * .46 + power + hot);
                c += half3(.03, .45, 1.18) * (rail + hot * .56 + power * .38);
                c += half3(.05, .27, .48) * glint * (edge + hot + trail);
                c += half3(.22, .46, .78) * streaks * trail;
                c += half3(1.02, 1.19, 1.5) * front;
                half alpha = saturate(.45 + .11 * wake + .35 * power + .32 * edge + .54 * rail + hot);
                return half4(c, alpha);
            }

            half4 frag(Varyings i) : SV_Target
            {
                half glint = wetGlint(i.steel);
                UNITY_BRANCH if (_Mode > 1.5) return lane(i.p, glint);
                return disc(i.p, glint);
            }
            ENDHLSL
        }
    }
}
