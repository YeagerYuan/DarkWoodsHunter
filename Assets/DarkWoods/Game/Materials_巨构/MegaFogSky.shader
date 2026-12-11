Shader "DarkWoods/MegaFogSky"
{
    Properties
    {
        _Top ("Top", Color) = (0.80, 0.82, 0.83, 1)
        _Horizon ("Horizon", Color) = (0.74, 0.76, 0.77, 1)
        _Bottom ("Bottom", Color) = (0.60, 0.62, 0.63, 1)
        _Glow ("Sun Glow", Color) = (0.22, 0.17, 0.09, 1)
        _SunDir ("Sun Direction", Vector) = (-0.864, 0.469, -0.184, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
            fixed4 _Top, _Horizon, _Bottom, _Glow;
            float4 _SunDir;
            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.dir = v.vertex.xyz;
                return o;
            }
            fixed4 frag (v2f i) : SV_Target
            {
                float3 d = normalize(i.dir);
                fixed4 c = d.y > 0 ? lerp(_Horizon, _Top, saturate(d.y * 1.4)) : lerp(_Horizon, _Bottom, saturate(-d.y * 1.4));
                float g = pow(saturate(dot(d, normalize(_SunDir.xyz))), 3.0);
                return c + _Glow * g;
            }
            ENDCG
        }
    }
}
