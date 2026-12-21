Shader "DarkWoods/Nexus Lens"
{
    Properties
    {
        _Signal ("Linear tint and state", Vector) = (1,.01,.002,1)
        _CenterRadius ("Local center, world radius", Vector) = (0,0,0,.775)
        _LensNormal ("World optical axis", Vector) = (0,0,1,0)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Lens"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Signal;
                float4 _CenterRadius;
                float4 _LensNormal;
            CBUFFER_END
            struct Varyings
            {
                float4 clip : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 radial : TEXCOORD1;
                half fog : TEXCOORD2;
            };
            Varyings Vert(float3 positionOS : POSITION)
            {
                Varyings o;
                o.world=TransformObjectToWorld(positionOS);
                o.clip=TransformWorldToHClip(o.world);
                float3 center=TransformObjectToWorld(_CenterRadius.xyz);
                float3 d=o.world-center;
                o.radial=(d-dot(d,_LensNormal.xyz)*_LensNormal.xyz)/max(.001,_CenterRadius.w);
                o.fog=ComputeFogFactor(o.clip.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float r=length(i.radial);
                float3 axis=_LensNormal.xyz;
                float3 eye=GetWorldSpaceNormalizeViewDir(i.world);
                // Fresnel lens steps fade below the pixel limit, avoiding shimmering at distance.
                // The model has 79 mm groove spacing on an 806 mm radius.
                float phase=r*10.20;
                float weight=1.0-smoothstep(.14,.49,fwidth(phase));
                float ridge=.5+.5*cos(phase*6.2831853);
                float facets=lerp(.375,ridge*ridge,weight);
                float3 normal=normalize(axis+i.radial*(.51+.17*weight*sin(phase*6.2831853)));
                float grazing=pow(1.0-saturate(dot(normal,eye)),3.0);
                float highlight=pow(saturate(dot(normal,normalize(eye+float3(-.28,.91,.24)))),48.0);
                float rim=1.0-.79*smoothstep(.81,1.01,r);
                half3 glass=(half3(.012,.018,.024)+_Signal.rgb*(.031+.031*facets))*rim;
                glass+=half3(.38,.51,.64)*(.15*grazing+.41*highlight);
                // A pressed glass face catches a slim ring of light around the gasket.
                // These are lens-local optical details. They never move the active centre.
                float3 tangent=float3(axis.z,0,-axis.x);
                float2 disk=float2(dot(i.radial,tangent),i.radial.y);
                float bevel=1.0-smoothstep(.004,.045,abs(r-.923));
                float shroud=smoothstep(.41,.93,disk.y+.16*r);
                float2 halfAngle=disk+.48*float2(dot(eye,tangent),eye.y);
                float glint=saturate(1.0-length((halfAngle-float2(-.21,.40))*float2(2.4,11.)));
                glint=glint*glint*glint;
                glass*=1.0-.34*shroud;
                glass+=half3(.83,.92,1.0)*(.034*bevel*(.32+.68*disk.y*disk.y)+.147*glint);
                float hot=pow(saturate(1.0-r),4.25);
                half3 emission=(_Signal.rgb*(.39+.91*facets+1.59*hot)+half3(.17,.12,.09)*hot)*rim;
                emission*=1.0-.24*shroud;
                // Keep groove contrast in LDR. Let only the hot focal point bloom.
                emission=emission/(1.0+.48*emission);
                emission+=_Signal.rgb*.66*hot;
                glass+=half3(.74,.81,.92)*(.15*glint+.05*bevel);
                return half4(MixFog(glass+emission*_Signal.a,i.fog),1);
            }
            ENDHLSL
        }
    }
}
