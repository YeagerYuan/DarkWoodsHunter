Shader "DarkWoods/Sonny Film"
{
    Properties
    {
        [PerRendererData] _MainTex ("Video", 2D) = "black" {}
        _Source ("Emitter xy, clock, progress", Vector) = (-500,0,0,0)
        _Buttons ("Button layout", Vector) = (200,0,0,0)
        _Ready ("First frame", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay-20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off ZWrite Off ZTest Always
        Blend One OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _Source, _Buttons;
            float _Ready;
            struct Varying { float4 position : SV_POSITION; float2 uv : TEXCOORD0; };
            Varying vert(float4 vertex : POSITION, float2 uv : TEXCOORD0)
            {
                Varying o;
                o.position = UnityObjectToClipPos(vertex);
                o.uv = uv;
                return o;
            }

            float edge(float2 p, float2 halfSize, float r)
            {
                float2 q = abs(p) - halfSize + r;
                return length(max(q,0)) + min(max(q.x,q.y),0) - r;
            }

            half4 frag(Varying i) : SV_Target
            {
                float2 pos = (i.uv - .5) * float2(1600,900);
                float2 p = pos - float2(200,45);
                float2 halfSize = float2(544,306);
                float aa = max(.65, .6 * fwidth(pos.x));
                half3 gold = half3(1,.775,.39);
                half3 ice = half3(.31,.80,1);
                float d = edge(p,halfSize,8);
                if (d < 0)
                {
                    half3 image = tex2D(_MainTex,p / (2*halfSize) + .5).rgb;
                    half3 rgb = lerp(half3(.012,.019,.022),image,_Ready);
                    return half4(rgb + gold * (.34 * exp2(d*.28)),1);
                }

                float2 button = pos - float2(_Buttons.x,-347);
                float lit = _Buttons.y;
                if (_Buttons.z > 0 && pos.x < 200)
                {
                    button.x = pos.x - 57;
                    lit = _Buttons.w;
                }
                float b = edge(button,float2(120,37),7);
                if (b < aa)
                {
                    half3 base = lerp(half3(.016,.021,.024),half3(.13,.098,.052),lit);
                    return half4(base + gold*(.7+.55*lit)*smoothstep(-2*aa,0,b),.95);
                }

                // 外侧四枚独立金色角标，内框跟随放映面的圆角。
                float outer = abs(edge(p,halfSize+18,12));
                float corners = smoothstep(-54,-41,min(abs(p.x)-halfSize.x,abs(p.y)-halfSize.y));
                float trim = (1-smoothstep(.7-aa,.7+aa,abs(d-3))) + .18*exp2(-abs(d-3)*.14);
                trim += corners * (1.28*(1-smoothstep(1.5-aa,1.5+aa,outer)) + .42*exp2(-outer*.16));
                if (p.y < 0 && abs(p.x)<halfSize.x-13)
                    trim += (1-smoothstep(1,1+aa,abs(p.y+314))) * step(p.x,(_Source.w*2-1)*(halfSize.x-13));

                // 光从随头部摆动的发射点向画面左边缘散开，保持视频区域干净。
                float2 ray = pos - _Source.xy;
                float u = saturate(ray.x / max(1,-344-_Source.x));
                float v = (pos.y - lerp(_Source.y,45,u)) / (5 + 300*u);
                float spread = exp2(-3.7*v*v) * smoothstep(-3,8,ray.x) * (1-smoothstep(-367,-342,pos.x));
                float strand = .42 + .13*sin(18*v + sin(_Source.z)) + .08*sin(37*v+.7*_Source.z);
                float pulse = .96 + .04*cos(_Source.z*4);
                float flare = exp2(-length(ray)*.068) + 1.45*exp2(-dot(ray,ray)*.024);
                half3 beam = lerp(ice,gold,.5+.44*sin(v*6+u*2)) * spread * strand * (1-.55*u);
                return half4(gold*trim + (beam + half3(1,.93,.71)*flare)*pulse, saturate(.62*trim+.28*flare));
            }
            ENDCG
        }
    }
}
