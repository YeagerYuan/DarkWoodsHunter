// 港区分件材质。UV3.w 存离散表面编号；1–180 仍按原有的灯罩强度解码。
// 气候影响取自装配地段，面漆剥离、刻痕与流痕跟随各自物体，移动门扇不会穿过贴图。
#ifndef DOCK_SECTION_FINISH
#define DOCK_SECTION_FINISH

#define DOCK_PAINT 201
#define DOCK_IRON 202
#define DOCK_SCALE 203
#define DOCK_STEEL 204
#define DOCK_BRASS 205
#define DOCK_RUBBER 206
#define DOCK_CEMENT 207
#define DOCK_BREAK 208
#define DOCK_WOOD 209
#define DOCK_TEXTILE 210
#define DOCK_PANE 211
#define DOCK_INK 212
#define DOCK_LAMP 213
#define DOCK_FOLIAGE 214
#define DOCK_FILM 215
#define DOCK_SIGNAL 216
#define WEATHER(x) SAMPLE_TEXTURE2D(_Aging,sampler_LinearRepeat,x)
#define TILE(x,y) SAMPLE_TEXTURE2D(x,sampler_LinearRepeat,y)

float3 FacingWeights(float3 n)
{
    float3 a=n*n;
    a=a*a*a;
    return a/max(dot(a,float3(1,1,1)),1e-5);
}

float2 SheetUV(float3 p,half3 localNormal)
{
    half3 a=abs(localNormal);
    return a.y>max(a.x,a.z) ? p.xz : float2(a.x>a.z?p.z:p.x,p.y);
}

// 随实际视距衰减的表面梯度。钳制矢量，保护小字边缘以及细管的光滑轮廓。
half3 ReliefNormal(float3 world,half3 n,float height,float scale)
{
    float3 dx=ddx(world), dy=ddy(world);
    float3 t=cross(dy,n), b=cross(n,dx);
    float d=dot(t,dx);
    float3 v=(t*ddx(height)+b*ddy(height))*(sign(d)/max(abs(d),1e-10));
    float visible=1-smoothstep(.004,.054,length(dx)+length(dy));
    return normalize(n-clamp(v,-.28,.28)*scale*visible);
}

// 同一款卷扬、闸框、储罐在海侧、炉房与泵庭使用不同沉积物。这里只改变风化程度。
half3 HarbourAir(float3 mount)
{
    float x=mount.x, z=mount.z;
    float sea=smoothstep(23.,68.,x)*(1-smoothstep(23.,45.,abs(z)));
    float foundry=(1-smoothstep(12.,25.,abs(z)))*(1-smoothstep(-31.,-9.,x));
    float pump=(1-smoothstep(13.,35.,abs(z-57.)))*(1-smoothstep(10.,30.,x));
    return half3(sea,foundry,pump);
}

void QuaySurface(RuinV i,half3 ng,half3 on,half3 base,inout SurfaceData s,inout half3 normal)
{
    int kind=(int)round(i.t.w*255.);
    // 亮度和发光色只来自原始灯罩，不让涂装、透窗与标字误触发自发光。
    bool lit=kind>0 && kind<=180;
    bool mineral=kind==DOCK_CEMENT || kind==DOCK_BREAK;
    bool exposed=kind==DOCK_STEEL || kind==DOCK_BRASS;
    half metal=saturate(i.t.x);
    half gloss=saturate(i.t.y);
    half wear=saturate(i.t.z);
    half top=saturate(ng.y);
    half vertical=1-abs(ng.y);
    float3 worldAnchor=TransformObjectToWorld(float3(0,0,0));
    float3 p=i.os;
    float2 uv=SheetUV(p,on);
    float2 shift=frac(_Placement.w*float2(17.32,11.61)+worldAnchor.xz*float2(.051,.093)*(1-_Placement.z));
    uv+=shift*2.56;
    float2 crossGrain=float2(p.x+.472*p.z+.161*p.y,p.y+.362*p.z-.193*p.x)+shift;
    half3 atmosphere=HarbourAir(worldAnchor);
    half4 low=NOISE(crossGrain*.187+.43);
    half4 flow=WEATHER(uv*.390625);
    float3 ground=lerp(i.ws,p,_Placement.z);
    half4 groundSeed=NOISE(ground.xz*.107+float2(.042,.073)*ground.y);
    half cloudy=low.r-.50;
    half pebbles=flow.b-.455;
    half streak=flow.g-.292;
    half suncoat=top*.55+.45;
    half ao=i.col.a;
    half trough=1-ao;
    half oxide=0;
    half soot=0;
    half flecks=0;
    half salt=0;
    half water=0;
    half chipped=0;
    half contact=0;
    half polish=0;
    half moss=0;
    float height=0;
    half3 c=base;
    // 船舱胶皮、杆件釉面和钢板的微观起伏不同，避免把铸铁砂眼带到软材料上。
    half bump=kind==DOCK_RUBBER?.26:kind==DOCK_TEXTILE?.45:
              exposed?.44:kind==DOCK_INK?.33:kind==DOCK_PAINT?.55:
              kind==DOCK_WOOD?.53:mineral?.84:.73;
    s.alpha=1;
    s.emission=lit?base*i.t.w*3.:half3(0,0,0);
    // 中远景也保留米制颗粒与竖向流痕。使用已烘焙到顶点的遮蔽，避免读取近景 UV。
    UNITY_BRANCH if(_MaskStrength<.001)
    {
        half loose=clamp(1.025+cloudy*.22+pebbles*.38-streak*.28*vertical-.23*trough,.47,1.33);
        c*=loose;
        c*=1.-.11*wear*trough;
        if(mineral) {
            half wall=Lum(TILE(_Masonry,uv*.186).rgb);
            c*=clamp(.79+1.28*wall-.21*max(0,1-i.ws.y*.54),.4,1.3);
            metal=0;
        }
        if(kind==DOCK_TEXTILE) {
            c*=1.09;
            s.emission=c*max(0,-ng.y)*ao*.066;
        }
        if(kind==DOCK_PAINT || kind==DOCK_IRON || kind==DOCK_SCALE) {
            half fade=saturate(.10+pebbles*.21+top*.15+trough*.19+flow.r*.24);
            c=lerp(c,c*half3(.93,.78,.61),wear*saturate(streak*1.6)*vertical);
            c=lerp(c,half3(.164,.145,.114),.108*fade);
            metal*=1-.39*fade;
            gloss-=.09*fade;
        }
        if(kind==DOCK_WOOD) c*=clamp(.63+3.2*Lum(TILE(_Oak,uv*float2(.43,.8)).rgb),.52,1.25);
        if(kind==DOCK_PANE) gloss=clamp(gloss+.13-trough*.1,.40,.67);
        if(kind==DOCK_SCALE) metal*=.54;
        if(kind==DOCK_INK) c*=1-.14*saturate(streak*2);
        gloss=clamp(gloss+top*.017-trough*.062+pebbles*.13,.055,.7);
    }
    else
    {
        half4 mask=SAMPLE_TEXTURE2D(_Mask,sampler_Mask,i.uv);
        float texel=max(length(ddx(i.uv)),length(ddy(i.uv)));
        half useMask=_MaskStrength*(1-smoothstep(.003,.02,texel));
        ao=lerp(ao,max(.09,mask.r),useMask);
        trough=lerp(.66*trough,mask.a,useMask);
        half edge=mask.g*useMask;
        half under=mask.b*useMask;
        half4 chip=WEATHER(uv*.914+float2(.593,.11));
        half4 fine=NOISE(crossGrain*1.653+.172);
        half4 medium=NOISE(crossGrain*.591+.049);
        half4 rills=WEATHER(uv*float2(.757,.288)+float2(.821,.368));
        half rainStrength=max(0,_Runoff+.23*atmosphere.x-.17*atmosphere.y+.16*atmosphere.z);
        half sea=min(1.45,_Salt+.24*atmosphere.x);
        half ash=_Shelter.x+.31*atmosphere.y;
        half grease=_Shelter.y+.26*atmosphere.y;
        half damp=_Shelter.z+.37*atmosphere.z;
        float footing=clamp(_Placement.y*.21,.12,.51);
        float level=max(0,p.y-_Placement.x);
        half bottom=1-smoothstep(0,footing*(.75+.6*groundSeed.r),level);
        contact=saturate(bottom*_Shelter.w);
        half dirt=saturate(trough*.59+(1-ao)*.38+.16*under);
        half path=saturate(.87*flow.g+.69*rills.g-.23+under*.25+cloudy*.23);
        water=saturate((.52*path*vertical+.40*under+.23*trough+.32*contact)*rainStrength);
        half spots=saturate(.68*flow.r+.43*chip.r+.084*fine.r);
        half mottled=flow.b-.45+.53*(chip.b-.46);
        half lines=saturate(.86*flow.a+.55*chip.a);
        half abrasion=saturate(.47*edge+.33*chip.r+.38*spots+.26*lines);
        half hollows=saturate(.9*trough+.19*under-.22*edge);
        half fallout=saturate(.56*top+.22*dirt+.3*contact);
        soot=saturate(grease*(dirt*.62+water*.23+contact*.4)*(.48+.56*medium.r));
        half rustBase=saturate(.57*spots+.135*edge+.16*water+.11*contact+.18*flow.r+.16*medium.r+.07*cloudy);
        half3 weights=FacingWeights(on);
        // 装配偏移固定在自有门扇上。不同构件打散钢锈层与原污垢遮罩的相位。
        float3 q=p*.536+float3(shift.x,shift.y,shift.x+shift.y)+float3(.268,.072,.543)*_Placement.w;
        half3 sheet=TILE(_Hull,q.zy).rgb*weights.x+TILE(_Hull,q.xz).rgb*weights.y+TILE(_Hull,q.xy).rgb*weights.z;
        half sheetGrain=clamp((Lum(sheet)-.148)*4.9,-.53,.66);
        half pits=saturate((sheet.r-sheet.b)*9);
        half enameled=saturate((base.r-base.b-.128)*7.3)*saturate((base.g-.092)*8.33);
        half washPlate=max(enameled,saturate(_Placement.z));
        sheetGrain*=1-.683*washPlate;
        pits*=1-.39*washPlate;
        half4 rinse=NOISE(uv*float2(.29,.048)+shift*.37);
        half4 bloom=NOISE(uv*float2(1.413,.154)+.268);
        half streaks=smoothstep(.522,.794,rinse.g*.52+bloom.r*.18+low.a*.30);
        half weep=streaks*vertical*saturate(under*.831+.47*trough+.21*wear);
        rustBase=lerp(rustBase,rustBase*.76+.21*weep+.122*trough+.052*bloom.a,washPlate);
        water=saturate(water+.26*weep);
        half run=saturate(smoothstep(.41,.79,path)*vertical*(.26+.55*under+.25*trough));
        // 锡皮、水泵旧漆、铸铁的擦亮、底漆、锈核是三种不同的反光。
        half paint=(kind==DOCK_PAINT || kind==DOCK_IRON || kind==DOCK_SCALE)?1:0;
        polish=smoothstep(.42,.83,abrasion)*wear;
        chipped=saturate(smoothstep(.46,.70,abrasion+.14*pits)*(.38+.9*wear))*paint;
        half risk=saturate((.31+wear*1.13)*_Oxide);
        oxide=smoothstep(.405,.64,rustBase+.115*pits)*risk;
        if(kind==DOCK_SCALE)oxide=max(oxide,saturate(.61+.45*spots+.11*cloudy));
        if(kind==DOCK_STEEL)oxide*=.36;
        if(kind==DOCK_BRASS)oxide*=.19;
        half3 subcoat=lerp(half3(.055,.054,.044),half3(.20,.19,.158),saturate(.39+sheetGrain+edge*.26));
        half3 rustTone=TILE(_Plate,uv*.583+.15).rgb;
        rustTone=lerp(rustTone*half3(.62,.65,.72),rustTone*half3(1.72,1.57,1.18),saturate(.53+cloudy+.62*mottled-.19*dirt));
        c*=clamp(1+sheetGrain*.48+cloudy*.29+mottled*.36+.109*(medium.a-.5)-water*.12,.46,1.49);
        half wash=smoothstep(.15,.70,under+trough*.48)*vertical;
        half trail=saturate(run*(.91+.86*wash)+.49*wash*smoothstep(.39,.84,flow.g+.11*cloudy));
        c=lerp(c,c*half3(.78,.53,.32),saturate(trail*wear*1.18));
        c=lerp(c,subcoat,chipped);
        c=lerp(c,rustTone,saturate(oxide));
        c=lerp(c,lerp(c*half3(.773,.752,.688),half3(.118,.042,.018),.543),weep*.593);
        c=lerp(c,half3(.239,.239,.212),washPlate*vertical*smoothstep(.688,.877,rinse.a*.59+.41*bloom.g)*.24);
        metal=saturate(lerp(metal,.58,polish)*(1-oxide*.97));
        gloss+=.058*polish-.19*oxide-.15*mottled-.09*sheetGrain+.047*lines;
        height=.00103*sheetGrain+.00115*mottled-.0014*chipped+.00165*oxide-.0008*lines;
        if(kind==DOCK_BRASS) {
            half patina=smoothstep(.37,.88,water*.6+trough*.33+spots*.5+.11*medium.r);
            c=lerp(c,half3(.036,.089,.071),patina*.64);
            metal*=1-.6*patina;
            gloss-=.09*patina;
        }
        // 橡胶只泛粉、磨光和积垢。软绳、织带与帆布保留吸水后的深色褶皱。
        if(kind==DOCK_RUBBER) {
            half rub=saturate(lines*.61+spots*.52+edge*.28);
            half bloom=saturate(.12+suncoat*.32+cloudy*.47+.18*medium.b-water*.29);
            c=base*clamp(.945+mottled*.22+sheetGrain*.26+cloudy*.175-.25*run,.49,1.30);
            half3 chalk=lerp(c*half3(1.17,1.10,1.02)+.009,half3(.45,.35,.255),saturate(Lum(c)*2));
            c=lerp(c,chalk,saturate(.16*bloom+rub*.35));
            c*=1-.18*smoothstep(.21,.81,spots+.28*lines);
            gloss=i.t.y+.115*rub-.082*bloom+.065*mottled;
            height=mottled*.00098-lines*.00085-spots*.00071;
            metal=0;
        }
        if(kind==DOCK_TEXTILE) {
            float2 weave=float2(p.x+.39*p.y,p.z+.79*p.y)*.65+shift;
            half thread=Lum(TILE(_Linen,weave).rgb);
            half wetFold=saturate(.52*water+.37*path+.31*hollows);
            half shade=clamp(.55+thread*.84+.28*mottled+cloudy*.24-.15*spots,.34,1.33);
            c=base*shade*lerp(half3(1,1,.97),half3(.57,.54,.47),wetFold);
            gloss=clamp(i.t.y+.10*wetFold-.11*pebbles,.09,.42);
            s.emission=c*max(0,-ng.y)*ao*.063;
            metal=0;height=thread*.002+mottled*.00099;
        }
        if(kind==DOCK_WOOD) {
            float2 plank=float2(p.x+p.z*.87,p.y+.28*p.z)*float2(.43,.80)+shift;
            half3 timber=TILE(_Oak,plank).rgb;
            half grain=clamp(.50+Lum(timber)*4.6,.29,1.6);
            half grey=saturate(.26+cloudy*.32+.28*top+.4*lines-.21*water);
            c=lerp(base,half3(.18,.153,.105),.25*grey)*grain;
            c*=1-.34*water;
            gloss=clamp(i.t.y+.17*water+.08*(grain-.93),.12,.52);
            metal=0;height=grain*.0026-.0006*lines;
        }
        if(mineral) {
            float3 block=p*.186;
            half3 wall=TILE(_Masonry,block.zy).rgb*weights.x+TILE(_Masonry,block.xz).rgb*weights.y+TILE(_Masonry,block.xy).rgb*weights.z;
            half plaster=clamp(.44+Lum(wall)*3.78+.32*mottled+.19*cloudy,.34,1.43);
            c=base*plaster*(1-.23*run-.20*water);
            c=lerp(c,c*half3(.66,.65,.55),smoothstep(.58,.94,rills.g+trough*.20));
            gloss=.16+.12*water;metal=.01;
            height=.0046*plaster-.002*spots;
        }
        if(kind==DOCK_PANE) {
            c=base*lerp(.52,.80,flow.g);
            c=lerp(c,half3(.042,.062,.064),.09*dirt);
            gloss=clamp(i.t.y+.13-dirt*.13-streak*.18,.42,.81);
            metal=.24;height=.00026*streak;
        }
        if(kind==DOCK_INK || kind==DOCK_FILM) {
            half mark=smoothstep(.30,.81,spots+.18*lines+.17*edge);
            c=base*(1-.29*mark-.12*water+.17*cloudy+.24*pebbles);
            metal=.015;gloss=min(i.t.y,.34);height=pebbles*.001;
        }
        if(kind==DOCK_FOLIAGE) {
            c=base*(.93+.27*cloudy+.38*mottled);
            metal=0;gloss=.21+.16*water;height=mottled*.0012;
        }
        // 飞溅线与凹槽先攒盐，向上且背风的面留尘，泵庭与温室留苔。
        half shell=Lum(TILE(_Crust,uv*.46).rgb);
        half chalky=saturate(.27*spots+.28*fallout+.23*dirt+.22*top+.49*(shell-.63)+.14*medium.r);
        salt=smoothstep(.39,.76,chalky)*sea;
        flecks=saturate(smoothstep(.24,.72,fallout+cloudy*.26+.21*saturate(pebbles))*ash);
        half mossSeed=top*.71+contact*.56+water*.29+trough*.16+.28*groundSeed.r+cloudy*.29-.16;
        moss=saturate(smoothstep(.46,.99,mossSeed)*damp);
        if(kind==DOCK_RUBBER) {
            moss*=.32;salt*=.38;flecks*=.51;
        }
        if(kind==DOCK_INK||kind==DOCK_PANE||kind==DOCK_TEXTILE) {
            moss*=.20;salt*=.38;flecks*=.44;
        }
        if(kind==DOCK_PANE) {
            salt*=.31;flecks*=.26;
        }
        // 经常冲刷的甲板设备上表面保留潮湿暗漆。套环、缆绳和防滑标志维持本色。
        if(kind==DOCK_PAINT) {
            half rinse=_Washdown*top;
            half darken=rinse*(1-smoothstep(.11,.23,Lum(base)));
            c*=1-.31*darken;
            salt*=1-.56*rinse;
            gloss+=.053*darken;
        }
        c*=clamp(1-.16*(1-ao)-.18*hollows-.24*contact-.29*soot-.14*run,.42,1);
        c=lerp(c,half3(.163,.141,.105)*(.9+mottled*.3),flecks*.22);
        c=lerp(c,half3(.327,.312,.257)*(.79+pebbles*.6),saturate(.27*salt));
        half3 green=lerp(half3(.026,.036,.016),half3(.097,.116,.049),saturate(fine.a*.9+medium.a*.35));
        c=lerp(c,green,moss*.77);
        metal*=1-saturate(.63*salt+.61*flecks+.92*moss+.29*dirt);
        gloss=clamp(gloss+.08*water-.136*salt-.093*flecks-.12*moss-.045*hollows+.027*top,.07,exposed?.77:.69);
        height+=.0012*salt+.0014*moss;
        if(lit||kind==DOCK_LAMP||kind==DOCK_SIGNAL) {
            c=base*(.99-.12*dirt+.09*streak);metal=i.t.x;gloss=i.t.y;height*=.12;
        }
        normal=ReliefNormal(i.ws,ng,height,_Relief*bump);
    }
    // 分件遮蔽贴图负责锈蚀位置。细法线和反射锥宽度跟随物体旋转，
    // 合页、门扇移动时不发生纹理滑动。非金属保留原来的材质属性。
    bool aggregate=kind==DOCK_CEMENT || kind==DOCK_BREAK;
    bool hard=kind==DOCK_PAINT || kind==DOCK_IRON || kind==DOCK_SCALE || exposed;
    float3 U,V;
    float2 q=MillPlane(p,on,U,V);
    half4 steel=TILE(_OldIronNR,q*.917+shift);
    half4 grit=TILE(_GrainNR,q*.522+shift);
    if(!lit && (aggregate||hard)){
        half4 grain=aggregate?grit:steel;
        half bare=hard?grain.a*(1-oxide)*saturate(chipped+polish+metal*.587):0;
        half gritScale=aggregate?.87h:(.64h+.29h*oxide);
        half3 b=MillNormal(on,U,V,(grain.xy-.5)*gritScale*_Relief);
        half3 offset=TransformObjectToWorldNormal(b)-ng;
        normal=normalize(normal+offset);
        half subpixel=smoothstep(.006,.041,max(length(ddx(q)),length(ddy(q))));
        gloss=clamp(gloss+(.734-grain.b)*(aggregate?.32:.411)+bare*.062-.088*subpixel,.068,.727);
        metal=aggregate?0:saturate(metal+bare*(1-metal)*.644);
    }
    s.albedo=max(0,c);
    s.metallic=saturate(metal);
    s.smoothness=GeometricNormalFiltering(gloss,normal,.126,.217);
    s.occlusion=lerp(.43,1,ao);
}
#endif
