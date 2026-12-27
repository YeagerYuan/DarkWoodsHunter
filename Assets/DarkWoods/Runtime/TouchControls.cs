using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;
namespace DarkWoods
{
    public class TouchControls : MonoBehaviour
    {
        Sprite thumb, background;
        Font font;
        public static void Install(GameObject parent)
        {
            if(!Application.isMobilePlatform)return;
            var ui=new GameObject("触摸操作",typeof(RectTransform),typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(TouchControls));
            ui.transform.SetParent(parent.transform,false);
            var canvas=ui.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=1;
            var scaler=ui.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1280,720);scaler.matchWidthOrHeight=.5f;
            if(!EventSystem.current){var events=new GameObject("触摸事件",typeof(EventSystem),typeof(InputSystemUIInputModule));events.transform.SetParent(parent.transform,false);}
            ui.GetComponent<TouchControls>().Build(parent.GetComponent<Arena>());
        }
        static Sprite SpriteFrom(string name){
            var tex=Resources.Load<Texture2D>("DarkWoodsUI/"+name);
            return tex?Sprite.Create(tex,new Rect(0,0,tex.width,tex.height),Vector2.one*.5f):null;
        }
        RectTransform ImageAt(Transform parent,string name,Vector2 anchor,Vector2 position,Vector2 size,Sprite sprite){
            var obj=new GameObject(name,typeof(RectTransform),typeof(Image));
            var rect=obj.GetComponent<RectTransform>();rect.SetParent(parent,false);rect.anchorMin=rect.anchorMax=anchor;rect.anchoredPosition=position;rect.sizeDelta=size;
            var graphic=obj.GetComponent<Image>();graphic.sprite=sprite;graphic.color=EndflowerUI.IvorySoft;return rect;
        }
        void Diamond(RectTransform parent,float side,Color color){
            var rect=ImageAt(parent,"菱形饰片",Vector2.one*.5f,Vector2.zero,Vector2.one*side,null);
            rect.localRotation=Quaternion.Euler(0,0,45);
            var graphic=rect.GetComponent<Image>();graphic.color=color;graphic.raycastTarget=false;
        }
        GameObject Button(string label,Vector2 position,string control,Color? accent=null){
            var pad=ImageAt(transform,label,new Vector2(1,0),position,new Vector2(66,66),thumb);
            if(accent.HasValue)pad.GetComponent<Image>().color=accent.Value;
            Diamond(pad,41,EndflowerUI.ObsidianSoft);
            var text=new GameObject(label,typeof(RectTransform),typeof(Text));var rect=text.GetComponent<RectTransform>();rect.SetParent(pad,false);
            rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=rect.offsetMax=Vector2.zero;
            var t=text.GetComponent<Text>();t.font=font;t.text=label;t.alignment=TextAnchor.MiddleCenter;t.fontSize=19;t.raycastTarget=false;t.color=EndflowerUI.Ivory;
            if(control!=null)pad.gameObject.AddComponent<OnScreenButton>().controlPath="<Gamepad>/"+control;
            return pad.gameObject;
        }
        void Build(Arena world){
            thumb=SpriteFrom("VirtualJoystick_Thumb");background=SpriteFrom("VirtualJoystick_Background");
            font=HunterHUD.UiFont;
            foreach(bool left in new[]{true,false}){
                var pad=ImageAt(transform,left?"移动摇杆":"视角摇杆",new Vector2(left?0:1,0),new Vector2(left?108:-145,125),Vector2.one*160,background);
                var handle=ImageAt(pad,"摇杆帽",Vector2.one*.5f,Vector2.zero,Vector2.one*72,thumb);
                Diamond(handle,12,EndflowerUI.IvorySoft);
                var stick=handle.gameObject.AddComponent<OnScreenStick>();stick.controlPath=left?"<Gamepad>/leftStick":"<Gamepad>/rightStick";stick.movementRange=53;
            }
            Button("跳",new Vector2(-245,185),"buttonSouth");
            Button("跑",new Vector2(-230,290),"leftStickPress");
            if(world.mode==Arena.Mode.基础||world.mode==Arena.Mode.恐怖)return;
            Button("射击",new Vector2(-66,265),"rightTrigger");Button("换弹",new Vector2(-330,106),"buttonWest");Button("拾取",new Vector2(-330,184),"buttonNorth");
            if(world.mode==Arena.Mode.射击){
                Button("换枪",new Vector2(-153,265),null).AddComponent<Button>().onClick.AddListener(()=>Hunter.Current.CycleSample());return;
            }
            Button("护盾",new Vector2(-153,265),"leftTrigger");Button("蹲",new Vector2(-245,107),"buttonEast");
            Button("红",new Vector2(-520,47),"dpad/left",EndflowerUI.PolarRed);Button("蓝",new Vector2(-440,47),"dpad/right",EndflowerUI.PolarBlue);Button("刀",new Vector2(-360,47),"dpad/down");
        }
        void OnDestroy(){if(thumb)Destroy(thumb);if(background)Destroy(background);}
    }
}

