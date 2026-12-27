Shader "DarkWoods/Studio/06 Left Gauntlet"
{
    SubShader
    {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float4 _KV2Fire;
            float _StudioRed;
            struct Vertex
            {
                float4 pos:POSITION;
                float3 normal:NORMAL;
                half4 color:COLOR;
                float4 finish:TEXCOORD0;
                float3 rest:TEXCOORD1;
            };
            struct Varyings
            {
                float4 pos:SV_POSITION;
                float3 world:TEXCOORD0;
                float3 n:TEXCOORD1;
                half4 tint:TEXCOORD2;
                float4 finish:TEXCOORD3;
                float3 rest:TEXCOORD4;
            };
            Varyings vert(Vertex v)
            {
                Varyings o;
                o.world=TransformObjectToWorld(v.pos.xyz);
                o.pos=TransformWorldToHClip(o.world);
                o.n=TransformObjectToWorldNormal(v.normal);
                // TEXCOORD1 stores bind-pose positions. Only the left arm is on negative X,
                // including when animation brings the two hands across one another.
                float3 base=SRGBToLinear(v.color.rgb);
                bool enamel=abs(v.finish.z-1.)<.4;
                bool metal=abs(v.finish.z-2.)<.4;
                if(v.rest.x<0. && (enamel || metal))
                {
                    // Keep recesses darker than the covers and retain highlights on the moving steel.
                    float value=dot(base,float3(.2126,.7152,.0722));
                    float level=enamel ? lerp(.008,.039,smoothstep(.04,.175,value)) : .006+.240*value;
                    base=float3(.93,.99,1.04)*level;
                }
                else if(metal && all(abs(v.color.rgb*255.-float3(65,62,57))<.5))
                {
                    // The firing glove shares the titanium swatch (#413E39) with the forearm.
                    base=float3(.448,.470,.491);
                }
                o.tint=half4(base,v.color.a);
                o.finish=v.finish;
                o.rest=v.rest;
                return o;
            }
            float hash31(float3 x)
            {
                x=frac(x*.1031);
                x+=dot(x,x.yzx+33.33);
                return frac((x.x+x.y)*x.z);
            }
            float4 frag(Varyings i):SV_Target
            {
                float3 n=normalize(i.n);
                float3 v=GetWorldSpaceNormalizeViewDir(i.world);
                float3 eye=TransformWorldToView(i.world);
                float3 normalVS=mul((float3x3)UNITY_MATRIX_V,n);
                float3 base=i.tint.rgb;
                float mat=i.finish.z;
                float grain=(hash31(floor(i.rest*1470.))-.5)
                    *(1.-smoothstep(.00037,.00162,length(fwidth(i.rest))));
                float ao=i.tint.a;
                float rough=i.finish.x;
                float metal=i.finish.y;
                float fabric=step(3.5,mat)*(1.-step(7.5,mat));
                float signal=step(7.5,mat);
                float light=1.-step(.4,abs(mat-3.));
                float3 channelColor=lerp(float3(.04,.47,1.),float3(1.,.058,.012),_StudioRed);
                float weave=cos(i.rest.x*4200.+i.rest.y*4800.)*sin(i.rest.z*4950.-i.rest.y*3620.);
                base*=1.+grain*lerp(.105,.30,fabric)+fabric*weave*.067;
                InputData data=(InputData)0;
                data.positionWS=i.world;
                data.positionCS=i.pos;
                data.normalWS=n;
                data.viewDirectionWS=v;
                data.bakedGI=max(SampleSH(n),float3(.134,.14,.154));
                data.normalizedScreenSpaceUV=GetNormalizedScreenSpaceUV(i.pos);
                data.shadowMask=1;
                SurfaceData surface=(SurfaceData)0;
                surface.albedo=base;
                surface.smoothness=1.-clamp(rough+grain*.075,.21,.94);
                surface.metallic=metal;
                surface.occlusion=lerp(.38,1.,ao);
                surface.alpha=1;
                float3 lit=UniversalFragmentPBR(data,surface).rgb;
                float rim=pow(1.-saturate(dot(v,n)),3.);
                float west=saturate(dot(normalVS,float3(-.64,.53,.53)));
                // Broad window bounce on the wrist. The neutral finish is shared by both channels.
                float3 c=lit+base*(.159+.37*west+metal*.13)+(.012+.075*metal)*rim*float3(.66,.84,1.);
                c*=lerp(.42,1.,ao);
                float3 fire=_KV2Fire.xyz-eye;
                c+=base*_KV2Fire.w*2.7/(1.+26.*dot(fire,fire));
                // Only the wrist indicators follow the weapon slot. Shield state never tints the outfit.
                c+=signal*channelColor*.83;
                c+=light*float3(.84,.033,.008);
                return float4(c/(1.+max(0.,c-1.)*.48),1.);
            }
            ENDHLSL
        }
    }
}
