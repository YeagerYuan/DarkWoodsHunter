Shader "DarkWoods/P15 Runoff"
{
    Properties
    {
        [HideInInspector] _PitShape("Wall, cover, roof radius squared, port",Vector)=(13.59,9.56,196,0)
        [HideInInspector] _Layout("Cover count, wall height",Vector)=(0,6,0,0)
        [NoScaleOffset] _Banks("Clouds",2D)="gray"{}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-110" "RenderType"="Transparent" }
        Pass
        {
            ZWrite Off Cull Back Offset -1,-1
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_Banks); SAMPLER(sampler_Banks);
            CBUFFER_START(UnityPerMaterial)
                float4 _PitShape;
                float4 _Layout;
                float4 _CoverPose[16], _CoverSize[16];
            CBUFFER_END
            struct Interpolator { float4 pos:SV_POSITION; float3 w:TEXCOORD0; half haze:TEXCOORD1; float2 pit:TEXCOORD2; };
            Interpolator vert(float4 v:POSITION)
            {
                Interpolator o;
                o.pit=v.xz;
                o.w=TransformObjectToWorld(v.xyz);
                o.pos=TransformWorldToHClip(o.w);
                o.haze=ComputeFogFactor(o.pos.z);
                return o;
            }
            float hash2(float2 uv)
            {
                float3 p=frac(uv.xyx*float3(.1031,.103,.0973));
                p+=dot(p,p.yzx+33.33);
                return frac((p.x+p.y)*p.z);
            }
            float noise2(float2 p)
            {
                float2 ij=floor(p),uv=frac(p);
                uv=uv*uv*(3.-2.*uv);
                return lerp(lerp(hash2(ij),hash2(ij+float2(1,0)),uv.x),
                            lerp(hash2(ij+float2(0,1)),hash2(ij+1),uv.x),uv.y);
            }
            half4 frag(Interpolator i):SV_Target
            {
                // Keep contact shadows, seams and the roof reflection centred on the furnace in both scenes.
                float2 p=i.pit;
                float r=length(p);
                float2 q=abs(p);
                float major=max(q.x,q.y),minor=min(q.x,q.y);
                float wall=_PitShape.x-max(major,.8660254*major+.5*minor);
                if (_PitShape.w > .5)
                {
                    clip(wall+.02);
                    if (abs(p.y)<3.1) clip((_PitShape.w>1.5 ? _PitShape.x : 14.3)-p.x);
                }
                float dist=min(r-6,wall);
                if(_PitShape.w>.5 && _PitShape.w<1.5)
                {
                    float2 cover=abs(float2((q.x-q.y)*.707107,(q.x+q.y)*.707107-_PitShape.y))-float2(1.275,.70);
                    dist=min(dist,length(max(cover,0)));
                }
                else
                {
                    float nearestCover=1e6;
                    [loop] for(int k=0;k<(int)_Layout.x;k++)
                    {
                        float4 pose=_CoverPose[k];
                        float2 delta=p-pose.xy;
                        float2 local=float2(dot(delta,pose.zw),dot(delta,float2(-pose.w,pose.z)));
                        float2 gap=max(abs(local)-_CoverSize[k].xy,0);
                        nearestCover=min(nearestCover,dot(gap,gap));
                    }
                    dist=min(dist,sqrt(nearestCover));
                }
                dist=max(0,dist);
                half ao=.49*exp2(-dist*9)+.29*exp2(-dist*2.4);
                float2 g=p*float2(.68,1.23);
                float rough=noise2(g*22);
                float grain=noise2(g*5.1);
                float hydro=(.54*noise2(g)+.27*noise2(g*2.2)+.12*grain+.07*rough);
                half water=smoothstep(.58,.66,hydro);
                float3 view=GetWorldSpaceNormalizeViewDir(i.w);
                float3 bounce=reflect(-view,float3(0,1,0));
                bounce.xz+=(float2(grain,rough)-.5)*.035;
                float2 skyUV=float2(.5-atan2(bounce.z,bounce.x)*.159155,.5+asin(saturate(bounce.y))*.31831);
                half3 sky=SAMPLE_TEXTURE2D_LOD(_Banks,sampler_Banks,skyUV,3.4).rgb;
                // Cheap diffuse approximation of the reflected skyline, bounded by the pit wall
                // and by the central furnace. No planar camera or runtime probe.
                float2 rayXZ=bounce.xz*rsqrt(max(dot(bounce.xz,bounce.xz),.00001));
                float u=dot(rayXZ,p);
                float nearest=r*r-u*u;
                float slope=bounce.y*rsqrt(max(dot(bounce.xz,bounce.xz),.00001));
                float height=(sqrt(max(_PitShape.z-nearest,0.))-u)*slope;
                half lit=smoothstep(_Layout.y-.4,_Layout.y+1.4,height+rough*.7);
                float skyCone=lerp(10.,1.9,smoothstep(8.,12.4,-u*slope));
                if(u<0)lit*=lerp(smoothstep(skyCone-1,skyCone+.8,nearest),1.,smoothstep(12.15,13.,-u*slope));
                half fresnel=.06+.8*pow(1.-saturate(view.y),4.);
                half3 wet=lerp(half3(.02,.025,.024),sky*half3(.47,.54,.61),fresnel*lit);
                float2 panel=abs(frac(p/2.35+.5)-.5)*2.35;
                float seam=min(panel.x,panel.y);
                float aa=max(.003,fwidth(seam));
                float joint=1.-smoothstep(.005,.005+aa,seam);
                joint*=smoothstep(6.3,7.,r);
                half4 result=half4(lerp(wet,half3(.006,.009,.009),saturate(ao+joint)),saturate(ao+.45*joint+.47*water+.06*grain));
                result.rgb=MixFog(result.rgb,i.haze);
                return result;
            }
            ENDHLSL
        }
    }
}

