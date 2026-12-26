Shader "DarkWoods/Title/Portrait" {
Properties { _Brass("Sonny", Float)=0 }
SubShader { Tags {"RenderType"="Opaque" "RenderPipeline"="UniversalPipeline"} Pass {
Cull Off
HLSLPROGRAM
#pragma vertex vert
#pragma fragment frag
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
float _Brass;
struct v2f {float4 p:SV_POSITION;float3 n:TEXCOORD0;};
v2f vert(float4 v:POSITION,float3 n:NORMAL){v2f o;o.p=TransformObjectToHClip(v.xyz);o.n=TransformObjectToWorldNormal(n);return o;}
half4 frag(v2f i):SV_Target{
 float3 n=normalize(i.n);float l=saturate(dot(n,normalize(float3(-.5,.78,-.38))));
 float edge=pow(1-abs(n.z),3);
 if(_Brass>0) return half4(.016+.4*l+.26*edge,.013+.282*l+.189*edge,.01+.163*l+.125*edge,1);
 return half4(.07+.48*l+.38*edge,0,0,1);
}
ENDHLSL
} } }
