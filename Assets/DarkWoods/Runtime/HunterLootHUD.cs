using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        VisualElement lootTag, lootIcon;
        Label lootCaption;
        ArenaObject marked;
        void UpdateLootMark(ArenaObject target)
        {

            if(lootTag==null)
            {
                lootTag=new VisualElement();
                lootTag.style.position=Position.Absolute;
                lootTag.style.flexDirection=FlexDirection.Row;
                lootTag.style.backgroundColor=new Color(.045f,.075f,.09f,.92f);
                lootTag.style.alignItems=Align.Center;
                lootTag.style.paddingLeft=5;lootTag.style.paddingRight=9;
                lootIcon=new VisualElement();lootIcon.style.width=28;lootIcon.style.height=28;
                lootIcon.generateVisualContent+=ctx=>DrawIcon(ctx,marked);
                lootTag.Add(lootIcon);lootCaption=new Label();lootTag.Add(lootCaption);
                foreach(var e in new VisualElement[]{lootTag,lootIcon,lootCaption})e.pickingMode=PickingMode.Ignore;
                battle.Insert(0,lootTag);
            }
            marked=target;Show(lootTag,target);
            if(!target)return;
            var view=h.eye.WorldToViewportPoint(target.Focus);
            var size=battle.contentRect.size;
            // The item icon remains attached to the aim target. Sonny handles the spoken action.
            lootCaption.text=h.portHUD?"":"["+h.PickupBinding+"]  "+target.ActionText;
            lootTag.style.left=Mathf.Clamp(view.x*size.x+15,0,Mathf.Max(0,size.x-190));
            lootTag.style.top=Mathf.Clamp((1-view.y)*size.y-18,0,Mathf.Max(0,size.y-32));
            lootIcon.MarkDirtyRepaint();
        }
        void DrawIcon(MeshGenerationContext context,ArenaObject marked)
        {
            if(!marked)return;
            var p=context.painter2D;p.lineWidth=2;
            p.strokeColor=marked.IsBox?gold:marked.LooseKind==Item.红弹||marked.LooseKind.Slot()==0?Effects.Polar(0):
                marked.LooseKind==Item.蓝弹||marked.LooseKind.Slot()==1?Effects.Polar(1):mint;
            void Shape(bool closed,params Vector2[] points)
            {
                p.BeginPath();p.MoveTo(points[0]);for(int i=1;i<points.Length;i++)p.LineTo(points[i]);if(closed)p.ClosePath();p.Stroke();
            }
            if(marked.IsBox)
            {
                Shape(true,new(3,8),new(24,8),new(24,21),new(3,21));
                Shape(false,new(3,12),new(24,12));return;
            }
            if(marked.LooseKind==Item.跳跃型装置)
            {
                for(int y=4;y<18;y+=8)Shape(false,new(4,y+8),new(13,y),new(22,y+8));
                return;
            }
            if(marked.LooseKind==Item.急救包)
            {
                Shape(false,new(13,5),new(13,23));Shape(false,new(4,14),new(22,14));return;
            }
            if(marked.类型==Role.武器拾取 || (int)marked.LooseKind>=3)
                Shape(true,new(3,8),new(24,8),new(24,12),new(12,12),new(9,21),new(5,21),new(7,12),new(3,12));
            else for(int x=6;x<18;x+=8)Shape(true,new(x,21),new(x,11),new(x+2,6),new(x+4,11),new(x+4,21));
        }
    }
}
