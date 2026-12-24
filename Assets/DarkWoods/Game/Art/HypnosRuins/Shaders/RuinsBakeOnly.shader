// 只参与环境光烘焙的替身：画面里什么都不画，烘焙时当一块混凝土。物体带 EditorOnly 标签，不进成品。
Shader "DarkWoods/HypnosRuins/BakeOnly"
{
    Properties{[MainColor]_BaseColor("反照率",Color)=(.34,.34,.31,1)}
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
        Pass
        {
            Name "Meta"
            Tags{"LightMode"="Meta"}
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Common.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/MetaInput.hlsl"
            CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            CBUFFER_END
            struct A{float4 p:POSITION;float2 uv0:TEXCOORD0;float2 uv1:TEXCOORD1;float2 uv2:TEXCOORD2;};
            struct V{float4 p:SV_POSITION;};
            V vert(A a){V o;o.p=UnityMetaVertexPosition(a.p.xyz,a.uv1,a.uv2);return o;}
            half4 frag(V i):SV_Target{UnityMetaInput m=(UnityMetaInput)0;m.Albedo=_BaseColor.rgb;return UnityMetaFragment(m);}
            ENDHLSL
        }
    }
}
