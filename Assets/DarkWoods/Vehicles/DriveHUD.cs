using UnityEngine;
using UnityEngine.UIElements;
namespace DarkWoods
{
    public partial class HunterHUD
    {
        VisualElement dash,velocityBar,carBeacon;
        Label roadSpeed,driveGear,driveInfo,controlsHint,drivePrompt,carDistance;
        int previousSpeed=-1;
        float refreshCompass;
        static readonly Color RoadInk=new(.025f,.058f,.072f,.94f),RoadLine=new(.34f,.89f,.85f);
        static readonly string[] Directions={"北","东北","东","东南","南","西南","西","西北"};
        VisualElement Piece(VisualElement parent,float width,float height,Color color)
        {
            var el=new VisualElement{pickingMode=PickingMode.Ignore};parent.Add(el);
            el.style.position=Position.Absolute;el.style.width=width;el.style.height=height;
            el.style.backgroundColor=color;return el;
        }
        static Label RoadText(VisualElement parent,string txt,int pixels,float x,float y,float w,float height,Color color,TextAnchor anchor=TextAnchor.MiddleLeft)
        {
            var el=new Label(txt){pickingMode=PickingMode.Ignore};parent.Add(el);
            el.style.position=Position.Absolute;el.style.left=x;el.style.top=y;el.style.width=w;el.style.height=height;
            el.style.unityTextAlign=anchor;el.style.fontSize=pixels;el.style.color=color;
            el.style.unityFontStyleAndWeight=FontStyle.Bold;el.style.paddingLeft=el.style.paddingRight=0;
            return el;
        }
        void BuildDriveUi()
        {
            dash=Piece(root,282,108,RoadInk);
            dash.style.left=28;dash.style.bottom=30;
            var tab=Piece(dash,5,108,RoadLine);tab.style.left=0;tab.style.top=0;
            roadSpeed=RoadText(dash,"000",48,17,5,115,64,Color.white);
            RoadText(dash,"km/h",16,134,31,60,28,muted);
            driveGear=RoadText(dash,"D",22,213,16,49,38,RoadInk,TextAnchor.MiddleCenter);
            driveGear.style.backgroundColor=gold;
            var line=Piece(dash,242,4,new Color(.16f,.25f,.27f));line.style.left=19;line.style.top=65;
            velocityBar=Piece(line,0,4,RoadLine);
            driveInfo=RoadText(dash,"",15,18,73,252,28,RoadLine);
            controlsHint=RoadText(root,"W S 前进/倒车   A D 转向   空格 手刹   M 地图导航   C 视角   F 下车",15,0,0,612,39,Color.white,TextAnchor.MiddleCenter);
            controlsHint.style.left=StyleKeyword.Auto;controlsHint.style.top=StyleKeyword.Auto;
            controlsHint.style.right=28;controlsHint.style.bottom=30;controlsHint.style.backgroundColor=RoadInk;
            drivePrompt=RoadText(root,"",18,0,0,468,43,Color.white,TextAnchor.MiddleCenter);
            drivePrompt.style.left=Length.Percent(50);drivePrompt.style.marginLeft=-234;
            drivePrompt.style.top=Length.Percent(68);drivePrompt.style.backgroundColor=RoadInk;
            carBeacon=Piece(root,176,33,RoadInk);
            var stripe=Piece(carBeacon,4,33,gold);stripe.style.left=0;
            carDistance=RoadText(carBeacon,"",14,8,0,164,33,gold,TextAnchor.MiddleCenter);
        }
        bool DriveUi()
        {
            var car=h.Vehicle;var near=h.CarAtDoor;var target=near?near:h.MarkedCar;
            if(dash==null){
                if(!car&&!target)return false;
                BuildDriveUi();
            }
            bool show=!h.HideVehicleUi;
            Show(dash,show&&car);Show(controlsHint,show&&car);
            bool notice=Time.unscaledTime<h.StatusEnd;
            Show(drivePrompt,show&&(notice || !car && near || car && car.RearView));
            // Keep clear of HarbourMapUI top strip & arrival banner (top 96..138px) at all resolutions including 720p.
            if (car) drivePrompt.style.top = 152;
            else drivePrompt.style.top = Length.Percent(harbourHints ? 33 : 68);
            if(car && car.RearView)drivePrompt.text="后视影像    /    松开右键返回";
            else if(notice) drivePrompt.text=h.DriveStatus;
            else if(near)drivePrompt.text="F   /   驾驶  "+near.车型;
            bool mark=show&&!car&&target&&!near;
            if(mark){
                Vector3 p=target.transform.position+Vector3.up*2.27f;
                var delta=p-h.transform.position;
                var screen=h.eye.WorldToViewportPoint(p);
                float u=screen.x,v=screen.y;
                if(screen.z<.1f){u=Vector3.Dot(delta,h.transform.right)>0?1:0;v=.5f;}
                u=Mathf.Clamp(u,.113f,.887f);v=Mathf.Clamp(v,.24f,.81f);
                carBeacon.style.left=Length.Percent(100*u);carBeacon.style.marginLeft=-88;
                carBeacon.style.top=Length.Percent(100*(1-v));
                if(Time.unscaledTime>refreshCompass){
                    float dist=delta.magnitude;
                    carDistance.text=target.Arriving?$"驶近中   {Mathf.RoundToInt(dist)} m"
                        : screen.z<0 ? $"载具·{(u>.5f?"右后方":"左后方")}  {Mathf.RoundToInt(dist)}m"
                        : dist<5.5f && target.CanBoard ? "绕至侧门按 F 上车"
                        : (dist>8?"G  呼叫":"载具")+$"   {Mathf.RoundToInt(dist)} m";
                    refreshCompass=Time.unscaledTime+.12f;
                }
            }
            Show(carBeacon,mark);
            if(!car)return false;
            Show(battle,false);Show(wheel,false);Show(bag,false);Show(settings,false);
            int speed=Mathf.RoundToInt(car.Kph);
            if(speed!=previousSpeed){
                previousSpeed=speed;roadSpeed.text=speed.ToString("000");
                velocityBar.style.width=Length.Percent(Mathf.Clamp01(car.Kph/car.前进限速)*100);
            }
            driveGear.text=car.Handbrake?(speed<2?"P":"制动"):car.Reverse?"R":"D";
            driveGear.style.backgroundColor=car.Handbrake?new Color(1,.32f,.17f):gold;
            if(Time.unscaledTime>refreshCompass){
                refreshCompass=Time.unscaledTime+.085f;
                var heading=Directions[Mathf.RoundToInt(car.transform.eulerAngles.y/45f)%8];
                driveInfo.text=car.车型+"   /   "+heading+"   /   "+(car.Lights?"近光灯":"灯灭");
                controlsHint.text=car.Kph<2 && (Time.time%9f>5f)?
                    "L 车灯   H 鸣笛   右键 回看   M 地图导航   长按 R 复位   F 下车":
                    "W S 前进/倒车   A D 转向   空格 手刹   M 地图导航   C 视角   F 下车";
            }
            return true;
        }
    }
}
