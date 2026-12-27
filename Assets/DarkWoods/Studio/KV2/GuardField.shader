Shader "DarkWoods/Studio/GuardField"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+10" "RenderType"="Transparent" "DisableBatching"="True"}
        Pass
        {
            ZTest LEqual ZWrite Off Cull Back Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma editor_sync_compilation
            #pragma target 4.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Vertex { float4 vertex:POSITION; float3 normal:NORMAL; float2 texcoord:TEXCOORD0; };
            #include "GuardOptics.hlsl"
            float _StudioRed;
            float4 _PulseA, _PulseB, _PulseC;
            float _Reflect;
            float wavefront(float2 p,float4 source)
            {
                float r=length(p-source.xy);
                float d=r-source.z*2.73;
                return source.w*(exp2(-abs(d)*34.)+.44*exp2(-abs(d+.105)*22.)+
                    .19*exp2(-abs(d+.19)*12.))*exp2(-r*1.3);
            }


            struct V {float4 p:SV_POSITION; float3 local:TEXCOORD0;};
            V vert(Vertex v)
            {
                V o;
                o.p=TransformObjectToHClip(v.vertex.xyz);
                o.local=v.vertex.xyz;
                return o;
            }
            float fieldNoise(float2 p)
            {
                float2 h=floor(p),u=frac(p);
                u=u*u*(3.-2.*u);
                return lerp(lerp(shieldRand(h),shieldRand(h+float2(1,0)),u.x),
                            lerp(shieldRand(h+float2(0,1)),shieldRand(h+1.),u.x),u.y);
            }
            float glow(float d,float slope){return exp2(-abs(d)*slope);}
            float sq(float x){return x*x;}
            float stroke(float d,float r,float aa){return 1.-smoothstep(max(0.,r-aa),r+aa,abs(d));}

            float4 frag(V i):SV_Target
            {
                if(_GuardPhase.w<=0.)return 0;
                float aspect=abs(UNITY_MATRIX_P._m11/UNITY_MATRIX_P._m00);
                float2 n=i.local.xy/(i.local.z*_GuardPhase.w*float2(aspect,1.));
                ShieldCoord s=shieldCoord(n,aspect);
                float t=_GuardPhase.x;
                float e=_GuardSource.w;
                float burst=smoothstep(.818,.99,e);
                float cover=guardCoverage(s);
                float2 p=s.p;
                float rand=s.random;
                float clear=smoothstep(.17,.60,length(p));
                float zone=s.zone;
                float gain=clear*(.11+1.07*zone*zone+.17*zone)+burst*(.11+.15*clear);
                float roll=fieldNoise(p*2.64+float2(t*.26,7.6));

                // Individual clear plates catch the overhead light on their
                // bevels. A few junctions carry current, the rest stay quiet.
                float2 q=s.tile;
                float2 h=abs(q);
                float face=step(h.x,dot(h,float2(.5,.8660254)));
                float2 normal=sign(q)*lerp(float2(1.,0.),float2(.5,.8660254),face);
                float lit=saturate(dot(normal,normalize(float2(-.6,.93)-.42*n)));
                float contact=dot(q,float2(normal.y,-normal.x));
                float tip=smoothstep(.229,.287,abs(contact));
                float px=.69*length(fwidth(q+s.id));
                px=min(.024,px);
                float seam=stroke(s.gap,.006,px*.77);
                float bevel=glow(s.gap-.016,119.)*(.19+.81*lit);
                float shadow=glow(s.gap-.009,37.);
                float light=fieldNoise(s.id*.27+float2(.17*t,-.061*t));
                float edgeLight=pow(saturate(light*1.16+rand*.31-.19),2.);
                float gleam=sq(saturate(1.25*rand-.24))*(.35+.75*lit);
                float trim=stroke(s.gap-.031,.0035,px*.51)*smoothstep(.61,.9,rand)*(.17+lit);
                float nodes=tip*seam*gleam*edgeLight;
                // The same junction is shared by three plates.
                float2 junction=normal*.5+float2(normal.y,-normal.x)*sign(contact)*.28867513;
                float2 vertexID=s.id+junction;
                float nodeID=shieldRand(round(vertexID*10.)+21.3);
                float nodeT=frac(t*.38+nodeID*11.);
                float on=1.-abs(nodeT*2.-1.);
                float2 local=q-junction;
                float spark=glow(length(local),67.)+.077*glow(length(local),11.);
                float node=gain*spark*on*on*pow(nodeID,3.);
                float conduit=gain*(.15+.51*light)*saturate((rand-.44)*2.)*glow(s.gap,76.);
                float fill=pow(saturate(.7*light+.84*rand-.48),3.)*
                           (.92+dot(q,float2(.34,.93))+.2*roll);
                float facet=(.11+.46*rand+.45*light);
                float lines=gain*((.041+.59*edgeLight+.34*gleam)*seam+
                                  bevel*(.25+1.46*edgeLight)+.32*trim+2.36*nodes);

                // The upper facets see the skylight at different angles.
                float3 axis=normalize(i.local+float3(.11,.044,.94)+float3(s.tile*.052,0.));
                float3 rEye=reflect(normalize(i.local),axis);
                float3 rw=mul((float3x3)UNITY_MATRIX_I_V,float3(rEye.xy,-rEye.z));
                float sky=saturate(.54+.46*rw.y);
                float sun=pow(saturate(dot(rw,_MainLightPosition.xyz)),14.);
                float glancing=pow(saturate(dot(normal,shieldDirection(rEye.xy+float2(.17,.3)))),3.);
                float glint=glow(s.gap-.011,87.)*(.51+.49*lit)*glancing;
                float reflection=saturate(.47+.43*rw.y+.12*rand);
                float grazing=gain*((.47*sun+.19*reflection)*seam+.45*glint)*(.64+.78*sky);

                // Recessed inner panes. A much finer lattice is restricted to
                // the facets carrying the charge, not placed across the reticle.
                float2 sampleP=(q+s.id)*7.;
                float2 pitch=float2(1.,1.73205081);
                float2 x=sampleP-round(sampleP/pitch)*pitch;
                float2 y=sampleP-(round(sampleP/pitch-.5)+.5)*pitch;
                float2 h2=abs(dot(x,x)<dot(y,y)?x:y);
                float honey=.5-max(h2.x,dot(h2,float2(.5,.8660254)));
                float veil=smoothstep(.30,.94,fill+.27*light+.21*burst);
                float limit=.33*smoothstep(530.,940.,_ScreenParams.y);
                float micro=limit*glow(honey,17.)*gain*veil*smoothstep(.048,.24,s.gap);
                float inner=glow(s.gap-.061,93.)*(.24+.76*lit)*saturate(rand*2.1-.55);
                float marks=smoothstep(.48,.84,rand)*smoothstep(.057,.11,abs(contact));
                float bevel2=gain*(inner*marks+.42*glow(s.gap-.039,76.)*lit*tip);

                // Every highlight belongs to a cell face, seam or junction.
                float channel=_StudioRed*(1-_Reflect);
                float3 core=lerp(float3(.013,.097,1.),float3(.82,.009,.016),channel);
                float3 edge=lerp(float3(.018,.337,1.),float3(1.24,.061,.027),channel);
                float3 flare=lerp(float3(.205,.705,1.),float3(1.5,.318,.134),channel);
                float3 sparkTint=lerp(float3(.62,.88,1.),float3(1.3,.72,.51),channel);
                float pane=gain*(.091*facet+.44*fill);
                float3 col=core*(.081*gain+.25*pane+.88*micro+.12*bevel2+.16*gain*fill);
                col+=edge*(.14*pane+.17*gain*shadow*gleam+.48*lines);
                col+=edge*(1.14*conduit+1.03*node+.79*bevel2+.79*grazing+.085*gain*veil);
                col+=flare*(.71*lines*edgeLight+1.87*node+2.4*sq(conduit)+1.19*grazing+.51*micro+.42*bevel2);
                col+=sparkTint*(2.47*nodes*gain+2.17*node);
                float alpha=gain*(.101+.16*facet+.27*shadow+.088*veil)+.41*pane;
                alpha+=.66*grazing+.48*bevel2+.41*micro+.78*conduit+3.28*node+.6*lines;
                float pulse=wavefront(p,_PulseA)+wavefront(p,_PulseB)+wavefront(p,_PulseC);
                float d=length(p);
                float ripple=frac(length(p-float2(.14,-.68))*2.75-t*3.6+.057*sin(t*12.+p.x*8.)+.09*roll);
                float pressure=_Reflect*smoothstep(.16,.65,d)*(.048+.39*glow(ripple-.55,19.)+.16*glow(ripple-.4,13.));
                float wave=(pulse+pressure)*(.48+1.85*seam+.48*bevel+.67*facet);
                col+=wave*(flare*.68+edge*.62)+flare*wave*wave;
                alpha+=.28*wave;
                return float4(col*(.88+.28*burst),saturate(alpha))*cover;
            }
            ENDHLSL
        }
    }
}
