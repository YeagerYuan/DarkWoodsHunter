Shader "DarkWoods/MegaWaterMirror"
{
    // 原光缝继续使用房间内框求交。近处物体用相机深度跟踪，出画后过渡到殿内的局部反射。
    Properties
    {
        _Deep ("水体颜色", Color) = (0.020, 0.024, 0.028, 1)
        _Wall ("倒影里的墙色", Color) = (0.40, 0.41, 0.42, 1)
        _Glow ("倒影里的光缝色", Color) = (1.15, 1.20, 1.25, 1)
        _RoomMin ("房间内框最小点", Vector) = (0, 0, 0, 0)
        _RoomMax ("房间内框最大点", Vector) = (1, 1, 1, 0)
        _Slit ("光缝 z0 z1，地缝 x0 x1", Vector) = (0, 1, 0, 1)
        _Strip ("地缝顶高", Float) = 19
        [NoScaleOffset] _Vault ("记忆殿局部反射", Cube) = "black" {}
        [NoScaleOffset] _Cycle ("冻融微结构", 2D) = "gray" {}
        [NoScaleOffset] _Sectors ("分区索引", 2D) = "black" {}
        [NoScaleOffset] _Imprint ("接地遮蔽", 2D) = "black" {}
        _ProbeOrigin ("反射锚点", Vector) = (99,22,121.6,1)
        _Ripple ("波纹", Range(0, 0.05)) = 0.006
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Transparent-95" }
        Pass
        {
            Name "MegaWaterForward"
            Tags { "LightMode"="UniversalForwardOnly" }
            ZWrite On
            Blend One Zero
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "../../Art_新手关/Svalbard/Permafrost.hlsl"
            TEXTURECUBE(_Vault);
            SAMPLER(sampler_Vault);

            struct Input { float3 pos : POSITION; float3 normal : NORMAL; };
            struct Interpolated { float4 pos : SV_POSITION; float3 world : TEXCOORD0; float3 normal : TEXCOORD1; float fogFactor : TEXCOORD2; };
            CBUFFER_START(UnityPerMaterial)
                float4 _ProbeOrigin, _Deep, _Wall, _Glow, _RoomMin, _RoomMax, _Slit;
                float _Strip, _Ripple;
            CBUFFER_END

            Interpolated vert(Input v)
            {
                Interpolated o;
                o.world = TransformObjectToWorld(v.pos);
                o.pos = TransformWorldToHClip(o.world);
                o.normal = TransformObjectToWorldNormal(v.normal);
                o.fogFactor = ComputeFogFactor(o.pos.z);
                return o;
            }

            // 反射步进和折半搜索的迭代次数取决于每个像素的深度。显式读取 0 级，避免依赖相邻像素的导数。
            float vaultDepth(float2 uv)
            {
                uv=ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv),_CameraDepthTexture_TexelSize.xy);
                return SAMPLE_TEXTURE2D_X_LOD(_CameraDepthTexture,sampler_PointClamp,uv,0).r;
            }

            float3 vaultColor(float2 uv)
            {
                uv=ClampAndScaleUVForBilinear(UnityStereoTransformScreenSpaceTex(uv),_CameraOpaqueTexture_TexelSize.xy);
                return SAMPLE_TEXTURE2D_X_LOD(_CameraOpaqueTexture,sampler_CameraOpaqueTexture,uv,0).rgb;
            }

            // 在屏幕内追踪一次反射。远处、屏外和无深度纹理的画质等级走同一间房的预烘焙环境。
            float3 traceReflection(float3 p,float3 r,float endDist, float3 background)
            {
                float3 result=background;
                #if !defined(SHADER_API_MOBILE)
                UNITY_BRANCH if (_CameraOpaqueTexture_TexelSize.z>=4 && _CameraDepthTexture_TexelSize.z>=4 &&
                    unity_OrthoParams.w<=.5 && r.y>=.023 && endDist>=.08)
                {
                    float4 startCS=ComputeScreenPos(TransformWorldToHClip(p));
                    float4 dirCS=ComputeScreenPos(TransformWorldToHClip(p+r))-startCS;
                    float limit=min(endDist+.30,26.);
                    float a=.024;
                    UNITY_LOOP for(int k=1;k<=14;k++)
                    {
                        float b=.042+limit*(k*k/196.);
                        float4 projected=startCS+dirCS*b;
                        float2 uv=projected.xy/max(.001,projected.w);
                        if(projected.w<.12 || any(abs(uv-.5)>.499))break;
                        float hit=LinearEyeDepth(vaultDepth(uv),_ZBufferParams);
                        if(hit<=projected.w) {
                            float2 where=uv;
                            float err=projected.w-hit;
                            UNITY_UNROLL for(int j=0;j<4;j++) {
                                float mid=(a+b)*.5;
                                projected=startCS+dirCS*mid;
                                float2 coord=projected.xy/projected.w;
                                float offset=projected.w-LinearEyeDepth(vaultDepth(coord),_ZBufferParams);
                                if(offset>0) {where=coord;b=mid;err=offset;}
                                else a=mid;
                            }
                            float edge=1.-smoothstep(.394,.499,max(abs(where.x-.5),abs(where.y-.5)));
                            float confidence=(1.-smoothstep(.065+b*.023,.22+b*.055,err))*edge;
                            float3 reflected=vaultColor(where);
                            result=lerp(background,min(reflected,5.),confidence*.94*smoothstep(.04,.35,b));
                            break;
                        }
                        a=b;
                    }
                }
                #endif
                return result;
            }

            half4 frag(Interpolated i) : SV_Target
            {
                float3 p = i.world;
                float3 v=normalize(p-_WorldSpaceCameraPos);
                float2 xz=p.xz;
                float t=_Time.y;
                float4 slush=SAMPLE_TEXTURE2D(_Cycle,sampler_LinearRepeat,xz*.136);
                float4 fleck=SAMPLE_TEXTURE2D(_Cycle,sampler_LinearRepeat,xz*.494);
                float4 shore=VaultTrace(p,float3(0,1,0));
                float2 wallSpace=min(xz-_RoomMin.xz,_RoomMax.xz-xz);
                float edge=min(wallSpace.x,wallSpace.y);
                float2 shaft=abs(xz-float2(106.25,121.505))-float2(1.75,2.125);
                edge=min(edge,length(max(shaft,0)));
                float rim=1.-smoothstep(0.,1.52,edge);
                float frost=smoothstep(.882,1.219,.78*slush.r+.32*fleck.a+.54*rim+.34*shore.g);
                float2 phase=float2(sin(p.x*1.44+p.z*1.13-t*.32),sin(p.z*2.27+p.x*.61+t*.45));
                float2 wind=SAMPLE_TEXTURE2D(_Cycle,sampler_LinearRepeat,xz*.27+float2(t*.009,-t*.004)).ra-.5;
                float2 rip=_Ripple*(phase*.59+wind*2.4+(slush.ga-.5)*1.41)*(1.-frost*.86);
                float3 wn=normalize(float3(rip.x,1.,rip.y));
                float3 r=reflect(v,wn);
                r.y=max(.012,r.y);
                r=normalize(r);
                float3 pos01 = step(float3(0.0, 0.0, 0.0), r);
                float3 rr = (pos01 * 2.0 - 1.0) * max(abs(r), float3(0.0001, 0.0001, 0.0001));
                float3 tt = (lerp(_RoomMin.xyz, _RoomMax.xyz, pos01) - p) / rr;
                tt = max(tt, float3(0.0, 0.0, 0.0));
                float th = min(tt.x, min(tt.y, tt.z));
                float3 h = p + r * th;

                float slitMid = 0.5 * (_Slit.x + _Slit.y);
                float slitHalf = 0.5 * (_Slit.y - _Slit.x);
                float inSlit = 1.0 - smoothstep(0.0, 0.10, abs(h.z - slitMid) - slitHalf);
                float isEast = step(tt.x, th + 0.001) * pos01.x;
                float isTop = step(tt.y, th + 0.001);
                float isSouth = step(tt.z, th + 0.001) * (1.0 - pos01.z);
                float strip = isSouth * (1.0 - smoothstep(_Strip - 0.05, _Strip + 0.05, h.y)) * step(_Slit.z, h.x) * step(h.x, _Slit.w);
                float bright = saturate(saturate(isEast + isTop) * inSlit + strip);

                float3 lookup=h-_ProbeOrigin.xyz;
                float3 local=min(SAMPLE_TEXTURECUBE_LOD(_Vault,sampler_Vault,lookup,1.17+frost*2.1).rgb,3.6);
                float3 reflected=traceReflection(p,r,th,local);
                float incidence=saturate(dot(-v,wn));
                float fresnel=.476+.443*pow(1.-incidence,4.);
                float3 deep=_Deep.rgb+float3(.007,.016,.021)*(.42+slush.a);
                float3 color=deep*(1.-.81*fresnel)+reflected*fresnel*float3(.83,.964,1.01);
                color+=_Glow.rgb*bright*float3(.57,.63,.67)*(.19+.29*fresnel)*lerp(1.,.226,strip);
                float3 crust=(_Wall.rgb*.417+local*.054)*(.48+.72*fleck.r+.19*slush.a+.45*fleck.b);
                color=lerp(color,crust,frost*.814);
                color*=1.-saturate(.46*shore.r+.76*shore.g);
                color=lerp(deep*.35,color,step(.65,i.normal.y));
                color=MixFog(color,i.fogFactor);
                return half4(color,1);
            }
            ENDHLSL
        }
    }
}
