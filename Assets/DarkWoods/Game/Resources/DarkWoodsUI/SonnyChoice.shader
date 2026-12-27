Shader "DarkWoods/Sonny Choice"
{
    Properties
    {
        [PerRendererData] _MainTex ("UI texture", 2D) = "white" {}
        _KeyFace ("Key face", Color) = (.937, .922, .875, 1)
        _KeyEdge ("Key edge", Color) = (.09, .09, .082, 1)
    }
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

            fixed4 _KeyFace, _KeyEdge;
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
                // The same ivory rail as the menu button, outlined for bright world backgrounds.
                float2 p = i.uv * 70;
                float2 edge = min(p, 70-p);
                float mask = min(edge.x,edge.y);
                float aa = max(.5,.65*fwidth(mask));
                float gap = abs(p.x - 6) - 1.6;
                float face = smoothstep(-aa,aa,min(mask - 1.5,gap));
                half3 rgb = lerp(_KeyEdge.rgb,_KeyFace.rgb,face);
                return half4(rgb,smoothstep(0,aa,mask)*i.color.a);
            }
            ENDCG
        }
    }
}
