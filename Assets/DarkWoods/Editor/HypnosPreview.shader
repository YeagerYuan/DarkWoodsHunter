Shader "Hidden/DarkWoods/Editor/HypnosPreview"
{
    // The studio camera keeps an HDR target until after downsampling. Leave
    // blacks and midtones unmodified. Compress hot reflections before sRGB output.
    Properties
    {
        [HideInInspector] _MainTex ("Camera HDR buffer", 2D) = "black" {}
    }
    SubShader
    {
        Pass
        {
            ZWrite Off ZTest Always Cull Off
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float4 frag(v2f_img v) : SV_Target
            {
                float3 c=max(0,tex2D(_MainTex,v.uv).rgb);
                float3 h=max(0,c-0.54);
                float3 mapped=min(c,0.54)+0.448*h/(0.448+h);
                return float4(mapped,1);
            }
            ENDCG
        }
    }
    Fallback Off
}
