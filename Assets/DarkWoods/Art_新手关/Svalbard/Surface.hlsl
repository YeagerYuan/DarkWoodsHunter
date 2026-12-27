#ifndef SVALBARD_FINISH_INCLUDED
#define SVALBARD_FINISH_INCLUDED
// normal.w 分为两部分，高 4 位为材质的使用部位，低 11 位为单件编号。
// 烤漆、经常触碰、结霜、传动件、裸金属、纸布、玻璃、胶条、油墨、重磨损、露天件、瓷面、铜、刻字。
half4 PaintSample(TEXTURE2D_PARAM(tex,sm),float3 p,half3 axes)
{
    return SAMPLE_TEXTURE2D(tex,sm,p.xy)*axes.z
        + SAMPLE_TEXTURE2D(tex,sm,p.zy)*axes.x
        + SAMPLE_TEXTURE2D(tex,sm,p.xz)*axes.y;
}
half IsStock(half slot,half value){return 1.-step(.41,abs(slot-value));}
half4 SteelFrag(VaultVaryings i):SV_Target
{
    UNITY_SETUP_INSTANCE_ID(i);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
    VaultFade(i.clip);
    float3 p=i.world;
    half3 n=normalize(i.n);
    half3 base=i.color.rgb*i.color.rgb*_BaseColor.rgb;
    float stock=round(saturate(i.run)*32767.);
    half slot=floor(stock*(1./2048.));
    half batch=frac(stock*(1./2048.));
    half lived=saturate(i.finish.z);
    half tag=i.finish.w;
    half ao=i.color.a;
    half upward=saturate(n.y);
    half rub=IsStock(slot,2.);
    half cold=IsStock(slot,3.);
    half drive=IsStock(slot,4.);
    half rolled=IsStock(slot,5.);
    half fibre=IsStock(slot,6.);
    half pane=IsStock(slot,7.);
    half rubber=IsStock(slot,8.);
    half legend=IsStock(slot,9.)+IsStock(slot,14.);
    half struck=IsStock(slot,10.);
    half polar=IsStock(slot,11.);
    half china=IsStock(slot,12.);
    half brass=IsStock(slot,13.);
    half coated=saturate(IsStock(slot,1.)+struck+china+cold*.66);
    half active=1.-saturate(fibre+rubber+legend+pane+step(.0001,tag)*step(tag,.904));
    float2 center=GetObjectToWorldMatrix()._m03_m23;
    float serial=frac(dot(floor(center*3.1+.5),float2(.462387,.783039))+.17);
    // 活动门和物资锁定到部件，不随世界坐标重掷纹理。
    serial=lerp(serial,.392,_Travel);
    float3 basis=i.local+float3(1.14,.589,.814)*serial;
    // 近处漆的斑驳跟着外壳一起走。宏观明暗保留到远档，避免远近忽然变色。
    float2 u=float2(basis.x+.704*basis.z,basis.y+.153*basis.z-.236*basis.x);
    half4 broad=WEATHER(u*.126+.282);
    half4 mid=CYCLE(u*.519+.347);
    half macro=(broad.r-.48)*.68+(mid.r-.5)*.58+(mid.g-.54)*.245;
    half skew=active*(.75*lived+.267);
    SurfaceData s=(SurfaceData)0;
    s.normalTS=half3(0,0,1);
    s.alpha=1;
    half front=saturate(.71+.32*ao);
    s.albedo=base*clamp(1.+skew*(macro*.72+(batch-.45)*.19+(serial-.5)*.081),.555,1.352)*front;
    s.occlusion=lerp(.067,1,ao);
    s.metallic=i.finish.x;
    s.smoothness=clamp(i.finish.y+skew*(macro*.147-(mid.g-.5)*.275-.035),.056,.854);
    s.emission=tag<.905?base*tag*3.*_Lamp:0;
    half4 ink=0;
    UNITY_BRANCH if(_Press>.5)
        ink=SAMPLE_TEXTURE2D_BIAS(_Registry,sampler_LinearClamp,i.registry,-.33);
    half jacket=rubber*step(.001,i.registry.x)*step(.5,_Press);
    UNITY_BRANCH if(_MaskStrength>.005)
    {
        // 近处通过烘焙凸边和积水方向区分露底、油渍和冷凝。
        half4 mask=SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv);
        float pixel=max(length(ddx(i.uv)),length(ddy(i.uv)));
        // 补装接头没有旧的展开图。UV 原点预留给直接烘入顶点的遮挡，避免误采样角落。
        half fade=_MaskStrength*step(.000006,i.uv.x+i.uv.y)*(1.-smoothstep(.0038,.015,pixel));
        ao=lerp(ao,max(.055,mask.r),fade);
        half seam=saturate(lerp(.7*(1.-ao),mask.a,fade));
        half edge=mask.g*fade;
        half leak=mask.b*fade;
        half3 local=normalize(TransformWorldToObjectDir(n));
        half3 w=local*local;
        w=w*w*w;
        w/=max(dot(w,half3(1,1,1)),.0001);
        // 无需改 UV，方向和工具纹路锁在模块坐标。交叠的轮廓各用自己的纹理起点。
        float3 point3=basis+float3(.597,.131,.649)*batch;
        half4 drag=PaintSample(TEXTURE2D_ARGS(_Scars,sampler_LinearRepeat),point3*(1./1.72),w);
        half4 glaze=PaintSample(TEXTURE2D_ARGS(_Enamel,sampler_LinearRepeat),point3*(1./.54),w);
        half4 old=PaintSample(TEXTURE2D_ARGS(_Cycle,sampler_LinearRepeat),basis*.701,w);
        half3 mill=PaintSample(TEXTURE2D_ARGS(_Plate,sampler_LinearRepeat),basis*.735+.348,w).rgb;
        half steel=saturate((dot(mill,half3(.261,.656,.083))-.023)*7.62);
        half loose=(old.r-.5)*.49+(drag.a-.5)*.65+(old.g-.5)*.37+(glaze.g-.5)*.19+.127*(steel-.411);
        half fold=saturate(.52*leak+.53*seam+.26*(1.-ao));
        half hanging=smoothstep(.4,.815,drag.g+.14*(old.g-.5)+.39*fold)*(1.-upward);
        half finger=smoothstep(.19,.73,glaze.g*.79+edge*.25+ao*.21);
        half polished=saturate((rub*.98+drive*.52+brass*.427)*finger*(1.-seam*.78));
        half grease=drive*saturate(seam*.77+leak*.32+.62*drag.g+.47*drag.a-.14);
        half streak=saturate(.81*drag.b+glaze.a*.531);
        half worn=saturate(.52*lived+struck*.432+rub*.136+.14*rolled);
        // 钣金的受撞区只局部崩漆。露底处，底漆、发暗钢材、湿锈各自改变粗糙度。
        half impact=.492*drag.r+.255*drag.a+.135*glaze.r+.119*old.r+.165*streak;
        half mark=saturate(.76*edge+.149*leak+.12*seam);
        half loss=impact+mark*(.19+.154*worn)+.169*worn;
        half primer=smoothstep(.834,.912,loss)*coated;
        half chip=smoothstep(.89,.977,loss+.021*drag.b)*coated;
        half scar=smoothstep(.38,.83,streak+.094*lived+.056*edge)*active;
        half roots=saturate((leak+.25*seam)*smoothstep(.39,.785,drag.g));
        half corrode=saturate(chip*.74+rolled*.259+struck*.31+drive*.249+edge*.17);
        half oxidation=smoothstep(.664,.874,.35*drag.a+.319*drag.g+.267*old.r+.12*steel+.13*roots+.157*chip+.098*seam);
        half rust=saturate(oxidation*corrode*(1.-.947*polished)*_Oxide*1.54);
        half3 zinc=half3(.127,.12,.103)*(.62+drag.a*.79);
        half3 strip=half3(.326,.336,.314)*(.438+.56*steel+.46*glaze.b);
        half3 oxide=lerp(half3(.071,.02,.006),half3(.306,.106,.018),saturate(steel*.491+glaze.g*.809-.186*seam));
        half3 c=s.albedo*clamp(1.+loose*(active*(.34+.413*lived)+.178*fibre+.122*rubber),.49,1.57);
        c*=lerp(half3(1,1,1),half3(.675,.401,.238),saturate((.41*roots+.292*hanging)*(.38+.79*lived)*active));
        c*=1.-.614*grease;
        c=lerp(c,zinc,primer*.827);
        c=lerp(c,strip,chip);
        c=lerp(c,oxide,rust);
        c=lerp(c,strip*.711,scar*(.214+coated*.108));
        // 高频接触端头逐渐抛亮，旧漆中间和纸包装上不加整圈白边。
        c*=1.+polished*(.19+.104*glaze.g);
        half milky=saturate(.11*mid.r+.29*old.a+.26*drag.a+.247*glaze.g+.19*glaze.r+.18*macro);
        half rime=(.32*seam+.126*edge+.24*leak+.246*upward);
        half exposure=cold*.724+polar*.522+active*(.022+.082*lived);
        half frost=saturate(_Frost*exposure*smoothstep(.732,.944,milky+rime*.942));
        c=lerp(c,half3(.511,.625,.696)*(.604+.467*glaze.r+.164*drag.a),frost);
        half dust=active*upward*smoothstep(.438,.884,drag.a+.21*seam+.19*macro)*(.175+.182*lived);
        c=lerp(c,half3(.135,.118,.09),dust);
        s.albedo=c*clamp(.975-.34*seam-.134*(1.-ao),.53,1.);
        s.occlusion=lerp(.063,1.,ao);
        s.metallic=saturate(lerp(s.metallic,.915,chip)*(1.-rust*.968)*(1.-frost)*(.998-.46*grease));
        half touch=polished*.168+grease*.162+chip*.076-dust*.274-.11*seam;
        half direction=(glaze.b-.5)*(.155*coated+.452*(rolled+brass+rub+drive));
        half film=active*.856*((glaze.g-.5)*.173+(drag.a-.5)*.206-(old.r-.5)*.217+.117*hanging)+direction;
        s.smoothness=clamp(s.smoothness+touch+film-oxidation*rust*.317-.276*scar-.26*frost,.057,.881);
        // 世界单位为米。起漆、磕碰、抛光、橡胶只改变与本身工艺相符的微表面高度。
        float h=(((glaze.r-.5)*.000197+(drag.a-.5)*.00174+(steel-.4)*.000778
                 -.00046*glaze.a+.000153*(glaze.b-.5))
                  *(.374+.814*lived)*(1.-polished*.759)-.000608*primer-.0011*chip
                  -.000762*scar+.0013*rust+.00164*frost)*active;
        h+=(glaze.r-.5)*(.000126*rubber+.000091*fibre+.000052*legend);
        if(fibre>.51 && tag<.9 && i.finish.y<.21 && max(base.r,max(base.g,base.b))<.24) {
            half3 strap=PaintSample(TEXTURE2D_ARGS(_Linen,sampler_LinearRepeat),point3*2.31,w).rgb;
            s.albedo*=clamp(.65+strap*1.35,.74,1.23);
            h+=strap.g*.00059;
        }
        if(tag>.989){
            half3 weave=SAMPLE_TEXTURE2D(_Linen,sampler_LinearRepeat,float2(basis.x+.39*basis.y,basis.z+.79*basis.y)*.68).rgb;
            s.albedo*=clamp(.59+weave*1.43,.62,1.33);
            s.metallic=.01;s.smoothness=.178+.06*glaze.g;
            h+=dot(weave,half3(.0003,.0007,.0002));
        }else if(tag>.975){s.albedo=base*(.9+mid.g*.23);s.smoothness=.76;}
        else if(tag>.946){
            half ice=step(tag,.964);
            // 风蚀雪用无方向颗粒。迎风面结壳，落地处带少量泥盐，禁止沿用挂锈的纵纹。
            float2 tundra=i.world.xz+i.world.y*float2(.377,.527);
            half4 bank=CYCLE(tundra*.296);
            float2 spiral=float2(.884*tundra.x+.466*tundra.y,.884*tundra.y-.466*tundra.x);
            half4 vein=CYCLE(spiral*float2(.216,.613)+bank.ra*.066);
            half4 powder=CYCLE(tundra*3.48);
            half grit=saturate(.76*powder.r+.34*powder.a);
            half crust=smoothstep(.54,.831,.59*bank.r+.517*vein.r+.12*(powder.r-.5));
            half salt=(1.-smoothstep(.01,.163,i.local.y))*(.63+.37*bank.r);
            half3 hue=lerp(half3(.42,.625,.802),half3(.941,.998,1.033),sqrt(upward));
            s.albedo=base*hue*(.72+bank.r*.25+.113*vein.r+.09*grit);
            s.albedo=lerp(s.albedo,half3(.271,.312,.35),saturate(.68*salt+.176*crust));
            s.smoothness=lerp(.136+.112*vein.r+.19*crust+.146*saturate(salt),.759,ice);
            s.smoothness+=.126*step(.839,grit);
            s.metallic=.003;
            h=(bank.r-.5)*.00426+(vein.r-.5)*.00419+(grit-.5)*.000657;
        }else if(tag>.917){
            half3 face=PaintSample(TEXTURE2D_ARGS(_Masonry,sampler_LinearRepeat),basis*.31,w).rgb;
            s.albedo*=clamp(.46+face*2.3,.42,1.28);
            s.smoothness=.24+hanging*.086;s.metallic=.012;
            h+=face.g*.029;
        }
        h+=jacket*((ink.a-.524)*.000563+(glaze.g-.5)*.000208);
        n=VaultBump(n,i.world,h,.256);
    }
    UNITY_BRANCH if(_Press>.5)
    {
        // 专用第二组展开。透明部分露出底漆和纸筋，印刷墨面与机身共用遮光。
        // 接头的橡胶布带另用 A 存轧纹高度。薄胶和褪色标线贴合软管。
        half gate=step(.001,i.registry.x)*lerp(ink.a,.89,jacket);
        half wornThrough=active*saturate(.24*(mid.g+.48*mid.r)+.23*(1.-s.occlusion));
        half deposit=gate*(1.-wornThrough);
        half3 tint=ink.rgb*(.897+.18*mid.a+.092*(mid.r-.5))*(.831+.169*ao);
        s.albedo=lerp(s.albedo,tint,deposit);
        s.metallic*=1.-deposit;
        s.smoothness=lerp(s.smoothness,.199+.126*mid.r,deposit);
        s.smoothness+=jacket*(.11+.23*(ink.a-.517)+.22*(mid.g-.5));
    }
    UNITY_BRANCH if(_Bench>1.5)
    {
        float piece=stock-2048.*floor(stock/2048.);
        float roof=1.-step(.5,abs(piece-397.));
        float seal=1.-step(.5,abs(piece-732.));
        float2 desk=i.local.xz/float2(1.24,.722)+.5;
        float2 edge=(i.local.xz-float2(.292,-.81))/float2(.57,.105)+.5;
        float2 tab=lerp((saturate(desk)+float2(.5,3.))*float2(.5,.25),
                         (saturate(edge)+3.)*.25,seal);
        half2 visibility=SAMPLE_TEXTURE2D(_Handling,sampler_LinearClamp,tab).rg;
        half weight=(roof+seal)*smoothstep(.68,.94,upward);
        half shelter=(.268+.732*visibility.g)*(.458+.542*visibility.r);
        s.albedo*=lerp(1.,shelter,weight);
        s.occlusion*=lerp(1.,shelter,weight);
        // 抽屉口受压的橡胶密封条，避免压条连续纯黑。
        s.albedo+=half3(.013,.014,.014)*seal*weight*shelter*(.36+.87*mid.r);
        s.smoothness+=.21*weight*seal*mid.r;
    }
    else if(_Bench>.5)
    {
        // Blender 的三个零件编号在导出时固定，布局源见称重板的烘焙脚本。
        float piece=stock-2048.*floor(stock/2048.);
        float mat=1.-step(.5,abs(piece-662.));
        float smallPan=1.-step(.5,abs(piece-1161.));
        float largePan=1.-step(.5,abs(piece-824.));
        float2 desk=(i.local.xz-float2(.032,-.059))/float2(1.468,.548)+.5;
        float2 panPos=lerp(float2(-.38887,-.03223),float2(.041,-.176),smallPan);
        float2 plate=(i.local.xz-panPos)/lerp(.207,.138,smallPan)+.5;
        float2 uv=lerp((plate+float2(largePan,3.))*float2(.125,.25),desk*float2(1.,.75),mat);
        half4 trace=SAMPLE_TEXTURE2D(_Handling,sampler_LinearClamp,uv);
        half apply=(mat+smallPan+largePan)*smoothstep(.7,.93,upward);
        half basin=smallPan+largePan;
        half shadow=lerp(.38,.76,mat)*(1.-trace.r);
        half nearAO=.484*(1.-trace.g);
        half water=trace.b*mat*apply;
        half scratch=trace.a*mat*apply;
        half contact=saturate((1.-shadow)*(1.-nearAO));
        s.albedo*=lerp(1.,contact,apply);
        s.albedo*=1.-.413*water+.692*scratch;
        s.occlusion*=lerp(1.,contact,apply);
        s.smoothness=clamp(s.smoothness+.345*water-.124*scratch-.167*basin*apply,.073,.881);
        s.albedo*=1.-.242*basin*apply;
        n=VaultBump(n,i.world,.00035*water-.00013*scratch,.089);
    }
    return VaultLit(i,s,n);
}
#endif
