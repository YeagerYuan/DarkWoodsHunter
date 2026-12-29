Shader "DarkWoods/HypnosRuins/LeviathanStormRain"
{
    Properties
    {
        _Squall("Storm",Range(0,1))=1
        _Lightning("Cloud flash",Vector)=(0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+35" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                float4 _Lightning;
                float _Squall;
            CBUFFER_END
            struct V { float4 cs:SV_POSITION; float2 uv:TEXCOORD0; half alpha:TEXCOORD1; };
            V vert(float3 seed:POSITION,float2 uv:TEXCOORD0)
            {
                V o;
                float3 camera=GetCameraPositionWS();
                float s=frac(dot(seed,float3(117.13,4.3,36.53)));
                float3 drift=float3(-8,-17.2,-3.6);
                float2 phase=_Time.y*float2(1.4,.74);
                float3 wind=drift+float3(2.25*sin(phase.x),0,1.42*sin(phase.y));
                float3 travel=_Time.y*drift-float3(2.25*cos(phase.x)/1.4,0,1.42*cos(phase.y)/.74);
                float3 box=float3(29,23,29);
                float3 delta=(frac(seed+(travel*(.8+s*.41)-camera)/box)-.5)*box;
                float distance=length(delta);
                float3 across=SafeNormalize(cross(wind,delta));
                float len=(.128+.024*distance)*(.69+.92*s);
                float width=.0047+.00129*distance;
                float3 w=camera+delta+normalize(wind)*((uv.y-.5)*len)+across*((uv.x-.5)*width);
                o.cs=TransformWorldToHClip(w);
                o.uv=uv;
                o.alpha=smoothstep(.72,2.7,distance)*(1-smoothstep(6,11.5,distance))*(.194+.43*s*s)*_Squall;
                return o;
            }
            half4 frag(V i):SV_Target
            {
                float edge=1-abs(i.uv.x*2-1);
                float a=edge*saturate(4*i.uv.y)*saturate(2.5*(1-i.uv.y))*i.alpha;
                return half4(half3(.48,.64,.75)*a*(1+.66*_Lightning.z),a);
            }
            ENDHLSL
        }
    }
}
