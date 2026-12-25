using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    internal sealed class DamageBar
    {
        float lastHit = float.NegativeInfinity;
        float previous;
        public bool Visible => Time.time-lastHit<5f;
        public float Trail(float fraction) => Mathf.Lerp(previous,fraction,Mathf.Clamp01((Time.time-lastHit-.22f)/.45f));
        public void Hit(float fraction)
        {
            previous=Mathf.Max(fraction,Trail(fraction));
            lastHit=Time.time;
        }
    }

    public partial class HunterHUD
    {
        VisualElement lootTag;
        Label useKey,lootCaption;

        static void Frame(VisualElement e,Color line,float radius)
        {
            var s=e.style;
            s.borderTopWidth=s.borderBottomWidth=s.borderRightWidth=s.borderLeftWidth=1;
            s.borderTopColor=s.borderBottomColor=s.borderLeftColor=s.borderRightColor=line;
            s.borderTopLeftRadius=s.borderTopRightRadius=s.borderBottomLeftRadius=s.borderBottomRightRadius=radius;
        }

        void InteractionTag(Vector3 anchor,string action,string binding)
        {
            if(lootTag==null)
            {
                lootTag=new VisualElement {pickingMode=PickingMode.Ignore};
                var style=lootTag.style;
                style.position=Position.Absolute;
                style.flexDirection=FlexDirection.Row;
                style.backgroundColor=new Color(.035f,.073f,.085f,.94f);
                style.alignItems=Align.Center;
                style.height=36;
                style.paddingLeft=4;style.paddingRight=12;
                Frame(lootTag,mint,7);
                useKey=new Label {pickingMode=PickingMode.Ignore};
                useKey.style.backgroundColor=mint;
                useKey.style.color=new Color(.03f,.095f,.10f);
                useKey.style.unityTextAlign=TextAnchor.MiddleCenter;
                useKey.style.unityFontStyleAndWeight=FontStyle.Bold;
                useKey.style.minWidth=26;useKey.style.height=26;
                Frame(useKey,mint,4);
                lootCaption=new Label {pickingMode=PickingMode.Ignore};
                lootCaption.style.color=Color.white;
                lootCaption.style.marginLeft=9;
                lootTag.Add(useKey);lootTag.Add(lootCaption);
                battle.Insert(0,lootTag);
            }
            var v=h.eye.WorldToViewportPoint(anchor);
            bool visible=v.z>0 && v.x>=0 && v.x<=1 && v.y>=0 && v.y<=1 && !string.IsNullOrEmpty(action);
            Show(lootTag,visible);
            if(!visible)return;
            useKey.text=binding;
            lootCaption.text=action;
            var size=battle.contentRect.size;
            float width=float.IsNaN(lootTag.layout.width)?180:lootTag.layout.width;
            lootTag.style.left=Mathf.Clamp(v.x*size.x+25,0,Mathf.Max(0,size.x-width-8));
            lootTag.style.top=Mathf.Clamp((1-v.y)*size.y-45,0,Mathf.Max(0,size.y-40));
        }

        void HealthBar(int index,Vector3 view,Vector2 size,float health,DamageBar damage)
        {
            if(index==enemies.Count)
            {
                var root=new VisualElement {pickingMode=PickingMode.Ignore};
                root.style.position=Position.Absolute;
                root.style.width=88;root.style.height=7;
                root.style.backgroundColor=new Color(.025f,.025f,.025f,.85f);
                Frame(root,Color.black,1);
                foreach(var tint in new[]{new Color(.89f,.13f,.09f),Color.white})
                {
                    var fill=new VisualElement {pickingMode=PickingMode.Ignore};
                    fill.style.position=Position.Absolute;
                    fill.style.height=Length.Percent(100);
                    fill.style.backgroundColor=tint;
                    root.Add(fill);
                }
                battle.Insert(0,root);
                enemies.Add(root);
            }
            var bar=enemies[index];
            Show(bar,true);
            bar.style.left=view.x*size.x-44;
            bar.style.top=(1-view.y)*size.y-14;
            bar[0].style.width=Length.Percent(100*Mathf.Clamp01(damage.Trail(health)));
            bar[1].style.width=Length.Percent(100*Mathf.Clamp01(health));
        }
    }
}
