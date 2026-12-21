using UnityEngine;

namespace DarkWoods
{
    public partial class Hunter
    {
        public bool IsCarbine(int channel)=>EquippedKind(channel) is Item.红色步枪 or Item.蓝色步枪;
        public bool JumpBoosted => pack!=null && pack.Count(Item.跳跃型装置)>0;
        public float JumpSpeed => 6.4f*(JumpBoosted?Mathf.Sqrt(Mathf.Max(1,FieldGear.Current.跳高倍率)):1);
        int patternIndex;
        float lastRound=-20;
        Transform rifleMuzzle;

        // Angular offsets, expressed relative to the player's current aim. No random spread.
        static readonly Vector2[] pattern={
            new(0,0),new(.02f,.16f),new(-.06f,.37f),new(-.1f,.66f),new(-.04f,.97f),
            new(.08f,1.31f),new(.24f,1.63f),new(.5f,1.93f),new(.79f,2.14f),new(1.12f,2.27f),
            new(1.24f,2.41f),new(1.1f,2.5f),new(.79f,2.55f),new(.43f,2.49f),new(.06f,2.42f),
            new(-.34f,2.38f),new(-.71f,2.46f),new(-1.04f,2.55f),new(-1.26f,2.67f),new(-1.2f,2.77f),
            new(-.95f,2.78f),new(-.54f,2.7f),new(-.12f,2.59f),new(.22f,2.56f),new(.59f,2.63f),
            new(.88f,2.76f),new(1.04f,2.88f),new(.89f,2.91f),new(.52f,2.83f),new(.11f,2.73f)
        };
        Vector3 ShotDirection()
        {
            var t=eye.transform;
            if(!IsCarbine(slot))return t.forward;
            if(Time.time-lastRound>Mathf.Max(.28f,85/Mathf.Max(1,Weapon.rpm)))patternIndex=0;
            var a=pattern[Mathf.Min(patternIndex++,pattern.Length-1)]*balance.步枪弹道倍率;
            lastRound=Time.time;
            return t.rotation*Quaternion.Euler(-a.y,a.x,0)*Vector3.forward;
        }
        public static GameObject BuildCarbine(Transform parent,int channel,out Transform rifleMuzzle)
        {
            var gun=new GameObject(channel==0?"红色步枪":"蓝色步枪");
            var mount=gun.transform;mount.SetParent(parent,false);
            mount.localRotation=Quaternion.Euler(-2f,-5f,0);
            Color graphite=new(.108f,.128f,.14f),rubber=new(.047f,.061f,.07f),alloy=new(.26f,.285f,.29f),accent=Effects.Polar(channel);
            Transform Block(string n,float y,float z,float w,float h,float l,Color c,float x=0,float angle=0)
            {
                var o=Effects.Shape(n,PrimitiveType.Cube,mount,new(x,y,z),new(w,h,l),c);
                o.transform.localRotation=Quaternion.Euler(angle,0,0);
                return o.transform;
            }
            Transform Tube(string n,float y,float z,float diam,float len,Color c)
            {
                var o=Effects.Shape(n,PrimitiveType.Cylinder,mount,new(0,y,z),new(diam,len*.5f,diam),c);
                o.transform.localRotation=Quaternion.Euler(90,0,0);return o.transform;
            }
            Tube("缓冲管",0,-.128f,.051f,.17f,rubber);
            Block("伸缩托",-.022f,-.212f,.076f,.108f,.13f,graphite);
            Block("握把",-.09f,-.044f,.047f,.13f,.067f,rubber,0,18);
            Block("下机匣",-.028f,.041f,.066f,.069f,.212f,graphite);
            Tube("上机匣",.005f,.026f,.079f,.235f,graphite);
            Block("弹匣井",-.061f,.096f,.068f,.048f,.089f,alloy);
            for(int i=0;i<3;i++)Block("弧形弹匣",-.104f-i*.043f,.096f+.006f*i*i,.047f,.05f,.077f,i==1?accent:rubber,0,-i*10);
            Tube("枪管",.007f,.37f,.031f,.45f,alloy);
            Tube("护木",.007f,.271f,.082f,.24f,rubber);
            Tube("枪口制退器",.007f,.578f,.044f,.066f,graphite);
            rifleMuzzle=Tube("枪口",.007f,.611f,.029f,.003f,rubber);
            for(int i=0;i<4;i++)Tube("锁环",.007f,new[]{.146f,.168f,.38f,.54f}[i],i==3?.046f:.09f,.012f,i==1||i==3?accent:alloy);
            Block("导轨",.05f,.146f,.037f,.012f,.44f,graphite);
            for(int i=0;i<18;i++)Block("齿",.06f,-.051f+i*.023f,.041f,.01f,.013f,i==2?accent:alloy);
            for(int sign=-1;sign<=1;sign+=2)
            {
                Block("护木饰板",.005f,.268f,.009f,.048f,.18f,accent,sign*.039f);
                for(int i=0;i<7;i++)Block("散热孔",.003f,.201f+.022f*i,.005f,.029f,.012f,rubber,sign*.044f,-12);
                Block("机匣标记",-.016f,.016f,.006f,.013f,.105f,accent,sign*.037f);
                Block("照门",.083f,-.014f,.012f,.044f,.038f,rubber,sign*.025f);
                Block("前准星座",.05f,.415f,.011f,.087f,.023f,graphite,sign*.011f,sign*11);
            }
            Block("准星",.097f,.414f,.006f,.024f,.01f,accent);
            Block("拉机柄",.029f,-.088f,.113f,.02f,.026f,rubber);
            Block("识别条",.018f,-.093f,.065f,.011f,.023f,accent);
            return gun;
        }
    }
}
