Shader "DarkWoods/Vertex Finish"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Input { float4 position:POSITION; float3 normal:NORMAL; float4 color:COLOR; };
            struct Varying { float4 position:SV_POSITION; float3 normal:TEXCOORD0; float4 color:COLOR; };
            Varying vert(Input v){Varying o;o.position=TransformObjectToHClip(v.position.xyz);o.normal=TransformObjectToWorldNormal(v.normal);o.color=v.color;return o;}
            half4 frag(Varying i):SV_Target {Light l=GetMainLight();float3 n=normalize(i.normal);return half4(i.color.rgb*(max(SampleSH(n),half3(.17,.18,.20))+l.color*saturate(dot(n,l.direction))),1);}
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
    Fallback "Standard"
}
