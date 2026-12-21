Shader "DarkWoods/Impact Print"
{
    Properties { [MainTexture] _MainTex("Print",2D)="white"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-50" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            struct v2f { float4 pos:SV_POSITION; float2 uv:TEXCOORD0; half fog:TEXCOORD1; };
            v2f vert(float4 p:POSITION,float2 uv:TEXCOORD0)
            {
                v2f o; o.pos=TransformObjectToHClip(p.xyz);o.uv=uv;o.fog=ComputeFogFactor(o.pos.z);return o;
            }
            half4 frag(v2f i):SV_Target
            {
                half4 c=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,i.uv);
                c.rgb=MixFog(c.rgb,i.fog);return c;
            }
            ENDHLSL
        }
    }
}
