Shader "DarkWoods/Sonny Choice"
{
    Properties { [PerRendererData] _MainTex ("UI texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Overlay-20" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Cull Off
        ZTest Always
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            struct AppData { float4 vertex : POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };
            struct Varyings { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; fixed4 color : COLOR; };

            Varyings Vert(AppData v)
            {
                Varyings o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color;
                return o;
            }

            fixed4 Frag(Varyings i) : SV_Target
            {
                // Just the numbered key, with two cut corners and a narrow lower edge.
                float2 p = i.uv * 70;
                float2 edge = min(p, 70-p);
                float mask = min(min(edge.x,edge.y), min(p.x+p.y,140-p.x-p.y)-11);
                float aa = max(0.5,0.65*fwidth(p.x));
                half3 gold = lerp(half3(.96,.71,.12), half3(1,.88,.36),i.uv.y);
                half3 rgb = lerp(half3(.13,.12,.09),gold,smoothstep(.6,1.4+aa,mask));
                #ifndef UNITY_COLORSPACE_GAMMA
                    rgb = GammaToLinearSpace(rgb);
                #endif
                return half4(rgb,smoothstep(0,aa,mask)*i.color.a);
            }
            ENDCG
        }
    }
}
