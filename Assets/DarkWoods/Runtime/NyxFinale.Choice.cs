using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace DarkWoods
{
    public sealed partial class NyxFinale
    {
        Canvas matte;
        Image dissolve;
        Text caption;
        GameObject subtitle, ballot;
        readonly Image[] cards=new Image[2];
        readonly Text[] names=new Text[2];
        int selected=-1;
        Vector2 lastPointer;
        readonly Color pearl=new Color32(242,237,221,255), soot=new Color32(21,24,24,232);

        static Image Panel(Transform parent,string id,float x,float y,float w,float h,Color ink)
        {
            var image=new GameObject(id,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
            var tr=image.rectTransform;
            tr.SetParent(parent,false);
            tr.anchorMin=new Vector2(x,y);
            tr.anchorMax=new Vector2(x+w,y+h);
            tr.offsetMin=tr.offsetMax=Vector2.zero;
            image.color=ink;
            image.raycastTarget=false;
            return image;
        }
        static Text Type(Transform parent,string text,int size,Color ink)
        {
            var label=new GameObject("字",typeof(RectTransform),typeof(Text)).GetComponent<Text>();
            var t=label.rectTransform;t.SetParent(parent,false);
            t.anchorMin=Vector2.zero;t.anchorMax=Vector2.one;
            t.offsetMin=new Vector2(10,0);t.offsetMax=new Vector2(-10,0);
            label.font=HunterHUD.UiFont;label.color=ink;label.fontSize=size;
            label.resizeTextForBestFit=true;label.resizeTextMinSize=16;label.resizeTextMaxSize=size;
            label.alignment=TextAnchor.MiddleCenter;label.supportRichText=false;label.raycastTarget=false;
            label.text=text;
            return label;
        }
        void Frame()
        {
            matte=new GameObject("终幕 · 画幅",typeof(RectTransform),typeof(Canvas)).GetComponent<Canvas>();
            matte.renderMode=RenderMode.ScreenSpaceOverlay;matte.sortingOrder=30000;
            var scale=matte.gameObject.AddComponent<CanvasScaler>();
            scale.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scale.referenceResolution=new Vector2(1920,1080);scale.matchWidthOrHeight=.65f;
            var root=matte.transform;
            Panel(root,"上遮幅",0,.893f,1,.107f,Color.black);
            Panel(root,"下遮幅",0,0,1,.107f,Color.black);
            subtitle=Panel(root,"字幕",.04f,.006f,.92f,.09f,Color.clear).gameObject;
            caption=Type(subtitle.transform,"",36,pearl);
            var speaker=Panel(subtitle.transform,"声源",.018f,.22f,.112f,.56f,Color.clear).transform;
            Type(speaker,"S O N N Y",24,new Color32(221,187,128,255));
            Panel(speaker,"分隔",1,.27f,.008f,.46f,pearl);
            caption.rectTransform.anchorMin=new Vector2(.13f,0);
            caption.rectTransform.anchorMax=new Vector2(.87f,1);
            ballot=Panel(root,"选择",.535f,.29f,.40f,.221f,Color.clear).gameObject;
            string[] options={dialogue.毁灭选项,dialogue.拒绝选项};
            for(int i=0;i<2;i++)
            {
                var rect=Panel(ballot.transform,"回应 "+(i+1),0,i==0?.559f:0,1,.441f,pearl).transform;
                var card=cards[i]=Panel(rect,"底",.0015f,.016f,.997f,.968f,soot);
                names[i]=Type(card.transform,options[i],34,pearl);
                names[i].rectTransform.anchorMin=new Vector2(.139f,0);
                names[i].alignment=TextAnchor.MiddleLeft;
                var number=Panel(rect,"序号",.014f,.135f,.083f,.73f,pearl);
                Type(number.transform,(i+1).ToString(),32,soot);
            }
            ballot.SetActive(false);
            dissolve=Panel(root,"转场",0,0,1,1,Color.clear);
        }
        void Fade(float opacity)=>dissolve.color=new Color(0,0,0,Mathf.Clamp01(opacity));
        void Listen()
        {
            var k=Keyboard.current;var pad=Gamepad.current;
            if(k?.digit1Key.wasPressedThisFrame==true || k?.numpad1Key.wasPressedThisFrame==true){Choose(true);return;}
            if(k?.digit2Key.wasPressedThisFrame==true || k?.numpad2Key.wasPressedThisFrame==true){Choose(false);return;}
            var p=Pointer.current;
            bool tap=p?.press.wasPressedThisFrame==true;
            if(p!=null && (p.position.ReadValue()!=lastPointer || tap))
            {
                lastPointer=p.position.ReadValue();selected=-1;
                for(int i=0;i<2;i++)
                    if(RectTransformUtility.RectangleContainsScreenPoint(cards[i].rectTransform,lastPointer,null))selected=i;
            }
            if(k?.upArrowKey.wasPressedThisFrame==true || pad?.dpad.up.wasPressedThisFrame==true)selected=0;
            if(k?.downArrowKey.wasPressedThisFrame==true || pad?.dpad.down.wasPressedThisFrame==true)selected=1;
            for(int i=0;i<2;i++)
            {
                cards[i].color=selected==i?pearl:soot;
                names[i].color=selected==i?soot:pearl;
            }
            if(selected>=0 && (tap || k?.enterKey.wasPressedThisFrame==true || pad?.buttonSouth.wasPressedThisFrame==true))
                Choose(selected==0);
        }
    }
}
