#ifndef SVALBARD_FORMWORK
#define SVALBARD_FORMWORK
#include "Permafrost.hlsl"
#include "Pool.hlsl"
#include "Landing.hlsl"

#define FIELD(a,f) SAMPLE_TEXTURE2D_GRAD(_Cycle, sampler_LinearRepeat, (a).uv * (f), (a).dx * (f), (a).dy * (f))
float Band(float distanceToEdge,float aa,float size)
{
    return 1.-smoothstep(size-aa,size+aa,distanceToEdge);
}
float Slab(float2 pos,float2 size, float aa, out half2 slope)
{
    float2 fromEdge=frac(pos/size+.5)-.5;
    float2 distance=abs(fromEdge)*size;
    float nearest=min(distance.x,distance.y);
    float seam=Band(nearest,aa,.0065);
    float edge=Band(nearest,aa,.0185);
    slope=sign(fromEdge)*float2(step(distance.x,distance.y),step(distance.y,distance.x))*(edge-seam)*.143;
    return (.76*seam+.31*edge)*(1.-smoothstep(.028,.125,aa));
}

float LocalFloor(float3 p)
{
    // 各层实际检修面的标高。薄栏板和支柱共享材质时也不依赖渲染器批次的包围盒。
    if(p.x>=-8.56 && p.x<=9.74 && p.z>=-14.05 && p.z<12.98)return -.12;
    if(p.x>=-2.06 && p.x<=10.99 && p.z>=12.98 && p.z<34.66)return 5.;
    if(p.x>=.21 && p.x<24.49 && p.z>=111.98 && p.z<149.01)return -.12;
    if(p.x>=24.46 && p.x<64.49 && p.z>111.96 && p.z<129){
        if(p.y>12.862 && p.x<54.49)return 12.88;
        return p.x>59.74 ? 7.88 : 5.88;
    }
    if(p.x>=90.4 && p.x<109 && p.z>109.94 && p.z<133.14 && p.y>17.4)return 17.86;
    if(p.x>=77.99 && p.x<108.1 && p.y<-16 && p.z>=101.4){
        if(p.x>82.61 && p.x<96.04 && p.z>=107.501 && p.z<119.51)return -24.10;
        return -23.13;
    }
    if(p.x>=132 && p.x<186.02 && p.z>102.4 && p.z<110.6)return -11.20;
    if(p.y>=50.39 && p.x>175 && p.x<226.6 && p.z>80.6 && p.z<132)return 50.40;
    return -300.;
}
half CoatZone(float3 p)
{
    if(p.x>132 && p.x<175.99)return 0.;
    if(p.z>4.82 && p.z<12.93 && p.x>1.81 && p.x<9.2)return 0.;
    if(p.x>.32 && p.x<10.812 && p.z>112.05 && p.z<118.45)return 0.;
    if(p.x>56.51 && p.x<59.7 && p.z>112.12 && p.z<128.)return 0.;
    return 1.;
}

// 取值来自巨构关各楼梯实际顶面和踢面。只选面内的点，平台、侧面和梯底不参与。
struct Nosing
{
    float2 ascent;
    float lane, clearWidth, index, depth, tread;
    half series, enabled;
};
Nosing ReadRise(float3 p, float3 n, bool horizontal)
{
    Nosing ledge=(Nosing)0;
    UNITY_BRANCH if(p.x>56.546 && p.x<216.002 && p.z>91.498 && p.z<128.153)
    {
        float run=0., base=0., count=0., span=0., lane=0.;
        float2 direction=float2(1.,0.);
        float tread=.5, rise=.2;
        // 西坡五段，装卸厅两列。
        if(p.x>=64.547 && p.x<=89.549 && p.y>7.878 && p.y<17.882)
        {
            run=p.x-64.5482; lane=p.z-118.05; base=7.88; count=50.; span=5.63;
        }
        else if(p.x<59.55 && p.y>=5.878 && p.y<7.882)
        {
            bool right=p.z>120.;
            direction=float2(0.,right?1.:-1.);
            run=right?p.z-123.1506:117.1506-p.z;
            lane=p.x-56.5482; base=5.88; count=10.; span=3.;
            ledge.series=1.;
        }
        // 机房最后一排楼梯分成左右两支，中间留空。
        else if(p.x>98.534 && p.x<125.538 && p.y< -11.143)
        {
            float level=floor((p.x-98.534)/8.);
            run=p.x-98.5364-8.*level; base=-23.145+level*3.;
            lane=p.z-(level<2.5?104.0006:(p.z>106.?108.0006:100.0006));
            tread=.30; rise=.30; count=10.; span=4.; ledge.series=2.;
        }
        // 井壁盘旋七段。第二圈与第一圈同一平面投影，按实际高度分离。
        else if(p.x>=185.998 && p.z<121.502)
        {
            span=3.; count=48.; ledge.series=3.;
            if(p.x<189.001 && p.z>=94.499 && p.z<=118.501) {
                bool upper=p.y>7.2;
                direction=float2(0.,1.); lane=p.x-186.;
                run=p.z-(upper?94.5:108.5); base=upper?21.6:-11.2;
                count=upper?48.:20.;
            } else if(p.x>212.999 && p.z>=94.499 && p.z<=118.501) {
                direction=float2(0.,-1.); lane=216.-p.x;
                run=118.5-p.z; base=p.y<26.?2.4:40.8;
            } else if(p.z>=118.499) {
                run=p.x-189.; lane=121.5-p.z; base=p.y<17.?-7.2:31.2;
            } else if(p.z<=94.501) {
                direction=float2(-1.,0.); lane=p.z-91.5;
                run=213.-p.x; base=12.;
            } else count=0.;
        }
        float stair=horizontal?(p.y-base)/rise-1.:run/tread;
        float ordinal=round(stair);
        float depth=horizontal ? run-tread*ordinal : rise*(ordinal+1.)+base-p.y;
        if (abs(stair-ordinal)<.003 && ordinal>=0. && ordinal<count && lane>=-.0005 && lane<=span+.0005 &&
            (horizontal ? n.y>.995 : dot(n.xz,direction)<-.995) && depth>=-.0006 && depth<=(horizontal?tread:rise)+.0006)
        {
            ledge.enabled=1.;
            ledge.lane=lane; ledge.clearWidth=span;
            ledge.tread=tread; ledge.index=ordinal;
            ledge.depth=depth; ledge.ascent=direction;
        }
    }
    return ledge;
}

void DressRise(inout Concrete s, Nosing ledge, float aa, half4 grain, half4 grit, bool horizontal)
{
    UNITY_BRANCH if(ledge.enabled<.5) return;
    float stepNo=ledge.index;
    float depth=ledge.depth;
    float lane=ledge.lane;
    float margin=min(lane,ledge.clearWidth-lane);

    half filth = 1.-smoothstep(.02,.51,margin);
    half traffic = 1.-smoothstep(.14,.347*ledge.clearWidth,abs(lane-.49*ledge.clearWidth+.45*(grain.a-.48)));
    half notch = 1.-smoothstep(.0,.064,depth);
    half corner = 1.-smoothstep(.0,.042,horizontal ? (ledge.tread-depth) : (.2-depth));
    half pit = smoothstep(.743,.865,grit.r*.65+grit.a*.5+grain.g*.27);
    half rubbed = notch * (.48+.52*traffic);
    s.color *= (1.15+.12*grain.a+.09*traffic-.33*corner-.15*filth-.16*pit);
    s.mask.g = clamp(s.mask.g+.06*filth-.11*rubbed, .27, .97);
    s.mask.r *= 1.-.23*corner-.18*filth;
    float key = ConcreteHash(float2(stepNo,3.49));
    float ease = clamp(aa,.0013,.055);
    float width = horizontal ? ((ledge.series==0.)?.091:.074) : .042;
    float end = smoothstep(.112-ease,.112+ease,margin);
    float metal = Band(depth,ease,width) * end;
    float groove = Band(abs(depth-width),ease,.0031)*end;
    float inside = Band(abs(depth-.062),ease,.014)*(horizontal ? 1. : 0.);
    float screw = length(float2(.494*(frac((lane-.364)/.494+.5)-.5),depth-.028));
    float bolt = Band(screw,ease,.0075)*(1.-smoothstep(.006,.017,ease));
    float2 stain = float2(grain.g-.48,grit.b-.52);
    float chip = .54*grit.r+.29*grain.a+.36*grit.a+.34*grit.b + .22*traffic + .19*notch + .14*key;
    half remain = 1.-smoothstep(1.04,1.29, chip);
    half guide = 1.-smoothstep(.32,.64,margin);
    half mark = saturate(guide + (1.-step(.5,fmod(stepNo,10.)))*.39 + .07);
    half3 bare = half3(.135,.155,.165)*(.53+grain.a+.27*key+.21*traffic);
    half3 paint = lerp(half3(.43,.366,.225),half3(.686,.385,.079),.51+.4*mark);
    if(ledge.series>2.5)
    {
        paint=half3(.539,.374,.171);
        mark*=.59;
        bare*=half3(.81,.78,.71);
    }
    else if(ledge.series>1.5)
    {
        paint=half3(.626,.444,.193);
        mark=max(mark,.419);
    }
    half coverage = remain * (.29+.71*mark) * (1.-bolt);
    half3 strip = lerp(bare,paint*(.84+.29*stain.x+.31*stain.y),coverage);
    strip *= clamp(1.+.68*stain.y+.38*stain.x+.46*bolt-.68*inside,.23,1.6);
    s.color = lerp(s.color,strip,metal)* (1.-.51*groove);
    s.mask.g = lerp(s.mask.g,clamp(.432+coverage*.213+.123*stain.x+.42*inside-.129*bolt,.245,.912),metal);
    s.slope *= 1.-metal*.47;
    s.slope += (horizontal ? float3(-ledge.ascent.x,0,-ledge.ascent.y) : float3(0,1,0))*
      (.25*sign(width-depth)*groove+.21*metal*(1.-smoothstep(.0035,.009+ease,depth)));
}


// 叉车防撞墩的四个侧面、顶和脚。使用地坪图集剩下的空白区，坐标沿原方块中心局部展开。
void BollardContact(inout Concrete s,float3 p,float3 n,float aa,half grain)
{
    float3 q=p-float3(7.4669,.38,122.575);
    UNITY_BRANCH if (all(abs(q)<float3(.75,.502,.75)))
    {
        bool floorTile=n.y>.99 && q.y<-.497;
        bool valid=floorTile || (all(abs(q)<.502) && dot(n,q)>.498);
        if(valid)
        {
            float3 axis=abs(n);
            float2 patchId=axis.y>.98?float2(floorTile?2.:1.,1.):(axis.x>.98?(n.x>0.?float2(1.,0.):float2(0.,1.)):float2(n.z>0.?2.:0.,0.));
            float2 side=axis.x>.98?q.zy:(axis.y>.98?q.xz:q.xy);
            float2 localUV=saturate(.5+side*(floorTile?.6666667:1.));
            float2 texel=(float2(110.,1902.)+320.*patchId+292.*localUV)/4096.;
            float mip=clamp(log2(max(1.,aa*326.)),0.,3.);
            half4 transfer=SAMPLE_TEXTURE2D_LOD(_Seep,sampler_LinearClamp,texel,mip);
            half contact=saturate(.647*transfer.r+.4*transfer.g);
            half smear=transfer.a*(.52+.42*grain);
            half rust=transfer.b*(.69+.49*grain);
            // 原混凝土已有大范围基脚遮蔽，近处只补压胶边的暗线。
            contact*=floorTile?.39:.91;
            if (!floorTile)
            {
                float2 edge=abs(q.xz);
                half3 dir=abs(q)-.5;
                half3 lip=1.-smoothstep(.0007,.007+.004*grain,abs(dir));
                s.slope+=sign(q)*lip*(1.-abs(n))*.517;
                half crown=1.-smoothstep(.0,.014+.01*grain,.5-(n.y>.98?max(edge.x,edge.y):q.y));
                s.color*=1.+.29*crown;
                s.mask.g-=.114*crown;
            }
            s.color*=lerp(half3(1,1,1),half3(.834,.423,.158),rust);
            s.color=lerp(s.color,half3(.042,.037,.031),.79*smear);
            s.color*=1.-contact;
            s.mask.r*=1.-.873*contact;
            s.mask.g=clamp(s.mask.g+.12*rust-.236*smear,.129,.997);
        }
    }
}
// 检疫厅背面的折返踏台，每级 2 m 见方。耐磨条在每级外沿回折，落脚处磨出底钢。
bool RampBlock(float3 p)
{
    float2 tile=p.xz-float2(.4917,112.1272);
    return all(tile>-.001) && all(tile<float2(4.001,6.001)) && (tile.x<2.001 || tile.y>3.999)
        && p.y>-.119 && p.y<3.882;
}
void ServiceStop(inout Concrete s,float3 p,float3 n,float aa,half4 grit,half4 grain)
{
    UNITY_BRANCH if(RampBlock(p))
    {
        float2 xy=clamp(p.xz-.002*n.xz-float2(.4917,112.1272),.0001,float2(3.9999,5.9999));
        float2 k=floor(xy*.5);
        float2 uv=xy-2.*k;
        bool top=n.y>.99;
        float drop=3.88-k.x-k.y-p.y;
        bool front=top ? uv.y>uv.x : n.z>.99;
        float lane=front?uv.x:uv.y;
        float setback=top ? 2.-max(uv.x,uv.y) : drop;
        float angle=k.x+k.y*1.64;
        half traffic=1.-smoothstep(.09,.83,abs(lane-.921+.36*grain.g));
        half lip=1.-smoothstep(.001,.011+.006*grit.r,setback);
        half inner=1.-smoothstep(.002,.13,min(uv.x,uv.y));
        half split=Band(abs(setback-(top?.132:.103)),aa,.004);
        half angleFace=Band(setback,aa,top?.128:.099);
        half edge=Band(abs(setback-.058),aa,.029);
        angleFace*=(top || n.x>.99 || n.z>.99) ? 1. : 0.;
        float scuff=grit.g*.482+grain.g*.389+grit.b*.33+.26*grit.r+.147*traffic+.184*lip+.088*frac(.834*angle);
        half pigment=(1.-smoothstep(.785,1.117,scuff))*(.57+.39*grain.a);
        half3 iron=half3(.103,.116,.114)*(.45+.56*grit.r+.25*grain.a+.415*traffic+.481*lip);
        half3 stripe=lerp(iron,half3(.59,.346,.099)*(.628+.76*grit.a),pigment*edge);
        half key=Band(abs(frac(.5+(lane-.10)/.45)-.5)*.45,aa,.009)*Band(abs(setback-.019),aa,.009);
        s.color*=1.-.37*inner-.17*grit.b;
        s.color=lerp(s.color,stripe*(1.-.57*key),angleFace)*(1.-.667*split);
        s.mask.g=lerp(s.mask.g,clamp(.52+.179*(grain.r-.48)-.135*traffic-.089*lip+.147*edge*pigment,.213,.81),angleFace);
        s.mask.r*=1.-.47*split-.31*inner;
        s.slope*=1.-.44*angleFace;
        s.slope+=(top?(front?float3(0,0,1):float3(1,0,0)):float3(0,1,0))*(.47*lip-.2*split);
    }
}
void FormWall(inout Concrete s,PlaneUV plane,float3 p,float3 n,float macro,float interior)
{
    half4 broad=FIELD(plane,float2(.095,.076));
    half4 rains=FIELD(plane,float2(.275,.162));
    half4 grit=FIELD(plane,.872);
    half4 oxide=FIELD(plane,2.71);
    float aa=max(.0024,.65*max(length(plane.dx),length(plane.dy)));
    float2 xy=plane.uv;
    float floorY=LocalFloor(p);
    float h=p.y-floorY;
    float2 coursing=xy+float2(.8,.12);
    half2 slope;
    float seam=Slab(coursing,float2(2.96,1.48),aa,slope);
    float panel=ConcreteHash(floor(coursing/float2(2.96,1.48))) - .5;
    float2 rods=(frac(coursing/float2(1.48,.74))-.5)*float2(1.48,.74);
    float d=length(rods);
    float hole=Band(d,aa,.022)*(1.-smoothstep(.018,.058,aa));
    float rim=Band(d,aa,.039)*(1.-smoothstep(.018,.058,aa));
    // 独立预制墩由整模浇筑，没有墙身的分块缝和拉杆孔。
    Nosing nosing=ReadRise(p,n,false);
    if(all(abs(p-float3(7.4669,.38,122.575))<.502) || RampBlock(p) || nosing.enabled>.5)
    {
        rim=hole=seam=panel=0.;
        slope=0.;
    }
    half run=saturate(broad.g*.63+rains.g*.5+grit.g*.34-.19);
    half aging=(grit.r-.5)*.65+(oxide.g-.5)*.24+(rains.a-.5)*.26+(broad.r-.49)*.81;
    half salt=saturate(grit.a*.5+rains.r*.46+broad.g*.21-.071);
    half etched=smoothstep(.64,.91,grit.r*.31+rains.a*.25+oxide.r*.33+grit.b*.55+.23*seam+.31*hole);
    half damp=saturate((run-.53)*2.87+(.63-broad.a)*.82);
    half dark=saturate((run-.46)*1.75)*(.45+.55*grit.r);
    half tone=clamp(.957+aging*.695+panel*.148-(run-.4)*.465-.11*dark,.39,1.48);
    half3 raw=s.color*half3(1.01,1.048,1.015)*tone;
    raw*=lerp(half3(1,1,1),half3(.67,.52,.365),damp*max(.1,rains.r));
    // 下部薄涂层在检修段和洁净室连贯。1.5 米以上露出分段浇筑的灰色板模。
    half scratch=smoothstep(.51,.79,.22*grit.r+.24*oxide.r+.29*broad.r+.31*grit.b+.24*rains.r+.29*etched);
    float edgeNoise=(grit.r-.5)*.043+(oxide.a-.5)*.017;
    float ht=1.68+edgeNoise;
    half rail=Band(abs(h-ht),aa+.004,.025);
    half rail2=Band(abs(h-ht-.085),aa+.005,.008);
    half lower=1.-smoothstep(ht-.109-aa,ht-.109+aa,h);
    half foot=1.-smoothstep(.15-aa,.17+aa,h+edgeNoise);
    half painted=saturate(step(-.016,h)*step(floorY,49.)*CoatZone(p));
    half3 color=raw;
    half3 dye=lerp(half3(.148,.306,.31),half3(.146,.219,.228),step(16.,floorY));
    half3 lime=half3(1.24,.716,.222);
    half coat=painted*(1-scratch*.927)*saturate(1.-.46*damp-.31*etched);
    color=lerp(color,raw*dye+half3(.005,.007,.007),lower*coat);
    color=lerp(color,raw*lime+half3(.055,.03,.01),saturate(rail+.76*rail2)*coat);
    color*=1.-foot*painted*.48;
    half wornSeal=(1.-smoothstep(.05,.82,h))*(step(-.018,h))*.64;
    color*=1.-wornSeal*(.52+.43*run);
    color*=clamp(1.-.48*seam-.54*hole-.21*rim-.26*etched,.13,1.03);
    // 远墙保留纵向渗流。冻结处的白华沿表面破损扩散。
    half efflorescence=smoothstep(.62,.91,salt*.62+grit.a*.27+damp*.19+seam*.113)*(.76-.55*lower*painted);
    color=lerp(color,half3(.42,.49,.485)*(.57+grit.a*.43),.395*efflorescence);
    s.color=max(.002,color);
    s.mask.g=clamp(s.mask.g+.038+(.5-grit.r)*.14-.162*damp-.082*lower*coat+.19*etched,.294,.974);
    s.mask.r*=clamp(1-.36*seam-.49*hole-.088*damp,.31,1);
    half2 micro=-slope-(rim-hole)*rods*3.54;
    s.slope+=plane.tangent*micro.x+plane.bitangent*micro.y;
    DressRise(s,nosing,aa,grit,oxide,false);
    BollardContact(s,p,n,aa,grit.r);
    ServiceStop(s,p,n,aa,oxide,grit);
}

half OpenSnow(float3 p)
{
    half roof=step(175.91,p.x)*step(50.34,p.y);
    half exposed=step(p.x,12.2)*step(34.62,p.z)*step(p.z,106.05)*step(.2,p.y);
    half bridge=step(133.,p.x)*step(p.x,176.06)*step(-11.21,p.y)*step(p.y,-9.6);
    half crest=step(64.5,p.x)*step(p.x,89.55)*step(7.85,p.y)*step(p.z,125.18);
    return saturate(roof+exposed*.84+bridge*.71+crest*.33);
}
void FormFloor(inout Concrete s,PlaneUV plane,float3 p,float3 n,float macro,float interior,half4 traces)
{
    float aa=max(.0017,.58*max(length(plane.dx),length(plane.dy)));
    half4 coarse=FIELD(plane,float2(.127,.086));
    half4 grain=FIELD(plane,.52);
    half4 detail=FIELD(plane,2.37);
    half4 trail=FIELD(plane,float2(.78,.14));
    half2 slope;
    float2 pos=plane.uv+float2(.573,.434);
    float seam=Slab(pos,float2(2.58,3.44),aa,slope);
    half block=ConcreteHash(floor(pos/float2(2.58,3.44)))-.5;
    Nosing nosing=ReadRise(p,n,true);
    if(all(abs(p-float3(7.4669,.88,122.575))<float3(.502,.003,.502)) || RampBlock(p) || nosing.enabled>.5)
    {
        seam=block=0.;
        slope=0.;
    }
    half erosion=smoothstep(.624,.928,.38*detail.r+.34*grain.r+.26*coarse.r+.23*detail.b+.31*seam);
    half pits=saturate(.73*detail.r+.44*grain.r+.27*detail.b-.192);
    half dark=saturate((.527-coarse.r)*.95+(.5-grain.r)*.84+.08);
    half wet=.46*smoothstep(.51,.861,.31*coarse.a+.4*grain.a+.16*detail.a+.22*macro+.17*traces.r);
    half traffic=traces.a*(.61+.345*trail.g+.16*grain.b);
    s.color=lerp(s.color,half3(.146,.16,.154)*(.394+grain.r*.72+pits*.43),.25);
    s.color*=half3(.923,.976,1.018)*clamp(1.028+.161*block+.53*(pits-.45)-.23*wet-.43*dark-.54*seam-.37*erosion-.43*traffic,.26,1.29);
    s.mask.g=clamp(lerp(s.mask.g,.413-.108*grain.r,wet)+.18*(pits-.5)+.138*erosion+.08*seam+.085*traffic,.252,.945);
    s.mask.r*=1.-.47*seam-.15*erosion;
    half snow=OpenSnow(p);
    half4 dune=FIELD(plane,float2(.034,.073));
    half4 scour=FIELD(plane,float2(.18,.042));
    half wind=(scour.g-.5)*.158+coarse.r*.395+dune.a*.37+grain.r*.149+detail.a*.068+traces.r*.51+.063*dark-.18*traffic;
    // 铲雪时走道正中积雪薄，向外沿和栏板下加厚。
    half edge=step(p.x,12.2)?smoothstep(.78,4.4,abs(p.x-6.2)):smoothstep(.91,3.17,abs(p.z-106.5));
    if(p.y>50.37)edge=smoothstep(5.28,8.44,distance(p.xz,float2(185.5,107.)));
    half fringe=saturate(.94*traces.r+.38*traces.g+.12*erosion+seam*.11-.11);
    half drift=smoothstep(.49,.827,wind+snow*(.241*edge+.181)-.229);
    if(p.y>50.37 && p.x>175.91){
        float2 rel=p.xz-float2(185.5,107.);
        float sweep=smoothstep(5.64,7.73,length(rel));
        float rim=min(min(225.4-p.x,p.x-176.6),min(130.9-p.z,p.z-82.1));
        float blade=abs(length(rel+(grain.ra-.5)*.256)-6.108);
        float banks=(1.-smoothstep(.11,3.48,rim))*.329;
        float groove=smoothstep(.03,.209,blade);
        drift=smoothstep(.486,.863,wind+.341*sweep-.169+banks)*(.174+.826*groove);
    }
    half4 apron=LoadingApron(p);
    // 细雪受滑橇、靴面和除冰拖车挤压，鞋印内保留融冰，边沿翻出一圈雪。
    half crushed=apron.r;
    half brine=smoothstep(.063,.768,apron.b+apron.b*.38*(grain.r-.51));
    half pile=Rime(p,snow);
    half fringeWind=pile*(.877+.39*(grain.r-.51)+.389*(coarse.r-.54)+.18*(detail.a-.5));
    drift=saturate(max(drift,fringeWind)+apron.g*.39-.855*crushed-.888*brine);
    half powder=saturate(snow*(.057+drift*.92)+.66*fringe*smoothstep(.34,.81,wind)*(.41+grain.a));
    s.color=lerp(s.color,half3(.644,.73,.805)*(.727+.244*detail.a+.144*coarse.r+.103*dune.r),powder);
    s.mask.g=lerp(s.mask.g,.822-.187*grain.r,powder);
    s.slope+=plane.tangent*slope.x+plane.bitangent*slope.y;
    s.slope*=1.21-.64*wet-.46*powder;
    // R 地面含水与水位，G 靴纹，B 沉降裂纹，A 晒干的盐圈。水沿裂缝退去。
    half4 basin=WaterLevel(p);
    half pool=Liquid(basin.r);
    half damp=smoothstep(.315,.632,basin.r);
    half tide=basin.a*(.33+.77*grain.a)*(1.-damp);
    half smear=max(basin.g*(1.-.82*pool),.34*basin.b);
    half fissure=basin.b*(1.-.883*pool);
    s.color*=clamp(1.-.44*fissure-.38*smear,.22,1.);
    s.color=lerp(s.color,half3(.34,.361,.327)*(.617+.6*grain.a),.39*tide);
    s.color*=lerp(half3(1,1,1),half3(.434,.487,.51),damp);
    s.color*=1.-.29*pool;
    s.mask.r*=1.-.35*fissure;
    half dry=clamp(s.mask.g+.046-.18*smear,.306,.927);
    half rough=lerp(dry,.302+.092*(grain.a-.5)+.088*fissure,damp);
    s.mask.g=lerp(rough,.117+.076*detail.a,pool);
    s.slope*=1.-.275*damp-.683*pool;
    s.color*=clamp(1.-.537*crushed-.477*brine+.177*apron.g,.239,1.27);
    s.mask.g=lerp(s.mask.g,.274+.11*grain.g,saturate(.78*crushed+.891*brine));
    s.mask.r*=1.-.241*crushed;
    float compact=(apron.g-.892*apron.r)*smoothstep(.129,.821,powder+.39);
    float2 emboss=clamp(float2(ddx(compact),ddy(compact)),-.33,.33)*smoothstep(0.,.024,.028-aa);
    float2 baseU=plane.dx/max(.001,length(plane.dx));
    float2 baseV=plane.dy/max(.001,length(plane.dy));
    float2 grade=(baseU*emboss.x+baseV*emboss.y)*.236;
    s.slope+=plane.tangent*grade.x+plane.bitangent*grade.y;
    DressRise(s,nosing,aa,grain,detail,true);
    BollardContact(s,p,n,aa,detail.r);
    ServiceStop(s,p,n,aa,detail,grain);
}
#endif
