Shader "DarkWoods/Studio/KV2/Optic"
{
    Properties { _Reticle ("Original reticle",2D)="black"{} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline"  "Queue"="Transparent+1" "RenderType"="Transparent" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Vertex { float4 vertex:POSITION; float3 normal:NORMAL; float2 texcoord:TEXCOORD0; };
            sampler2D _Reticle;
            struct V { float4 p:SV_POSITION;float3 n:TEXCOORD0;float3 v:TEXCOORD1;float2 uv:TEXCOORD2; };
            V vert(Vertex a)
            {
                V o;
                o.p=TransformObjectToHClip(a.vertex.xyz);
                o.n=mul((float3x3)UNITY_MATRIX_V,TransformObjectToWorldNormal(a.normal));
                o.v=-TransformWorldToView(TransformObjectToWorld(a.vertex.xyz));
                o.uv=a.texcoord.xy;
                return o;
            }
            float4 frag(V a):SV_Target
            {
                float facing=abs(dot(normalize(a.v),normalize(a.n)));
                float coat=.19+.28*pow(1-saturate(facing),2);
                // Keep the original engraving as a mask. A dark rim keeps the
                // white reticle readable against the bright north aperture.
                float width=clamp(_ScreenParams.y*.00195,1.15,3.6);
                float2 dx=ddx(a.uv)*width,dy=ddy(a.uv)*width;
                float mark=saturate(tex2D(_Reticle,a.uv).r*1.45);
                float rim=max(max(tex2D(_Reticle,a.uv+dx).r,tex2D(_Reticle,a.uv-dx).r),
                              max(tex2D(_Reticle,a.uv+dy).r,tex2D(_Reticle,a.uv-dy).r));
                float2 u=(dx+dy)*.7071,v=(dx-dy)*.7071;
                rim=max(rim,max(max(tex2D(_Reticle,a.uv+u).r,tex2D(_Reticle,a.uv-u).r),
                                max(tex2D(_Reticle,a.uv+v).r,tex2D(_Reticle,a.uv-v).r)));
                float edge=smoothstep(.055,.255,max(mark,rim));
                float lum=coat*.065+mark*(.32+3.48*mark);
                return float4(lum.xxx,lerp(coat,1.,edge));
            }
            ENDHLSL
        }
    }
}
