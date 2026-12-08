Shader "DarkWoods/Prototype Grid"
{
    Properties {
        _Side("侧面", Color)=(.18,.18,.18,1)
        _Top("顶面", Color)=(.048,.048,.048,1)
        _Major("侧面主格",Color)=(0,0,0,1)
        _Minor("侧面小格",Color)=(0,0,0,1)
        _TopMajor("顶面主格",Color)=(.16,.16,.16,1)
        _TopMinor("顶面小格",Color)=(.16,.16,.16,1)
        _Lines("线宽",Vector)=(.0218,.00135,.5,0)
    }
    SubShader {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            struct Input {float3 pos:POSITION;float3 normal:NORMAL;};
            struct Interpolated {float4 pos:SV_POSITION;float3 world:TEXCOORD0;float3 normal:TEXCOORD1;};
            CBUFFER_START(UnityPerMaterial)
                float4 _Side,_Top,_Major,_Minor,_TopMajor,_TopMinor,_Lines;
            CBUFFER_END
            Interpolated vert(Input v){Interpolated o;o.world=TransformObjectToWorld(v.pos);o.pos=TransformWorldToHClip(o.world);o.normal=TransformObjectToWorldNormal(v.normal);return o;}
            float grid(float2 xy,float width){
                float2 aa=max(fwidth(xy),.0001);float2 dist=abs(frac(xy+.5)-.5);
                float2 edge=1-smoothstep(max(0,width-aa*.5),width+aa*.5,dist);
                return max(edge.x,edge.y)*saturate(1-max(aa.x,aa.y));
            }
            half4 frag(Interpolated i):SV_Target{
                float3 n=normalize(i.normal),axis=abs(n);
                float2 uv=axis.y>=max(axis.x,axis.z)?i.world.xz:(axis.x>axis.z?i.world.zy:i.world.xy);
                float top=saturate(n.y*5-3);
                float3 color=lerp(_Side.rgb,_Top.rgb,top);
                color=lerp(color,lerp(_Minor.rgb,_TopMinor.rgb,top),grid(uv*5,_Lines.y*5));
                color=lerp(color,lerp(_Major.rgb,_TopMajor.rgb,top),grid(uv,_Lines.x));
                Light light=GetMainLight(TransformWorldToShadowCoord(i.world));
                half ndl=(dot(n,light.direction)*0.5h+0.5h)*lerp(0.38h,1.0h,light.shadowAttenuation);
                half cel=smoothstep(0.38h,0.44h,ndl)*0.68h+smoothstep(0.66h,0.72h,ndl)*0.32h;
                half3 amb=max(SampleSH(n),half3(0.18h,0.20h,0.25h));
                half3 shadowCol=color*half3(0.48h,0.52h,0.65h)*(0.58h+amb*0.55h);
                half3 litCol=color*(amb*0.42h+light.color*0.95h);
                return half4(lerp(shadowCol,litCol,cel),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}

