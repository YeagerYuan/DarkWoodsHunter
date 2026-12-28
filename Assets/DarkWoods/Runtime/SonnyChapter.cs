using System;
using UnityEngine;

namespace DarkWoods
{
    [CreateAssetMenu(menuName="DarkWoods/教学与收藏")]
    public class SonnyChapter:ScriptableObject
    {
        [Serializable] public class Card
        {
            [Tooltip("存档键。发布后保持不变")] public string 编号;
            public string 标题,分类;
            public Texture2D 插画;
            [TextArea(5,18)] public string 正文;
            public Card(string id,string title,string tag,string body){编号=id;标题=title;分类=tag;正文=body;}
        }
        [Serializable] public class Zone
        {
            public string 事件;
            public Bounds 范围;
            public Zone(string id,Vector3 p,Vector3 size){事件=id;范围=new Bounds(p,size);}
        }
        public TextAsset 对话;
        public GameObject 首台终端;
        public Vector3 终端位置=new(1.52f,.03f,-4.4f),急救包位置=new(96.94f,-24,110);
        public Zone[] 触发区={
            new("风道",new(5,5,36),new(25,31,9)),
            new("密室",new(5.08f,3,110),new(10,7,4)),
            new("双枪",new(7,.15f,115),new(14,1.6f,16)),
            new("弹药",new(32,6,125),new(12,14,14)),
            new("通过",new(96,-22,109),new(16,10,9)),
            new("直升机",new(201,53,106.5f),new(50,5.6f,50))};
        public Card[] 档案={
            new("sonny","Sonny","同行者","“兰，听得见吗？”\n\n兰还不会说话时，Sonny 就守在她身边。后来，兰每长高一点，那台黄漆斑驳的小机器人就往上浮一点，恰好停在她肩头。\n\n机身旁一直挂着一只密封的小漂流瓶。瓶里那朵兰花，是兰很小的时候送给他的。\n\nSonny 给自己取了名字。至于人该怎样活才算幸福，他也有自己的答案。"),
            new("vault","斯瓦尔巴","遗址","冻土之下，种子按故乡的名字归档。很久以前，人类把下一场春天交给了这里。\n\n保存库向上生长，冷却管、打印舱和停机坪逐层封住了天光。最深处的抽屉里，还有表面结霜的纸袋。"),
            new("tower","修普诺斯（Hypnos）塔","地标","从港口仰望，只能看到塔身消失在低云里。没有人知道最上层的房间是否还留着窗。\n\n全城的信号在塔下汇成一束。沿着它们逆流而上，兰就能找到守着人类梦境的尼克斯。"),
            new("port","修普诺斯港","城市","“灰潮港”是老水手给它起的名字。落潮时，盐雾从排水口漫过大街，连交通灯都只剩一圈模糊的光。\n\n港口早已听不见人声。每到整点，十条车道仍会为一群并不存在的行人停下来。"),
            new("nyx","尼克斯（Nyx）","人工智能","修普诺斯塔里，尼克斯看守着沉睡的「缸中之脑」。在尼克斯维系的梦里，人们衣食无忧，免于伤痛，也永远不必和所爱的人告别。\n\nSonny 最后一次给尼克斯发去的消息只有一句话。\n\n“要是有人想醒来呢？”\n\n那条消息至今只有两个字的回执。\n\n“已读。”"),
            new("blade","归零之刃","近战","磨损最深的地方在刀背。兰用它撬过通风道，也用它在墙上刻下回去的路。\n\n刀锋可以破坏黑色障碍物，近身时能对不同逻辑态的普通敌人造成伤害。握住它时，手里没有可供展开力场的枪。"),
            new("zero","归零算子","蓝色武器","套筒上的蓝色刻线，在 Sonny 的镜头里只是一道划痕。\n\n兰看得见更深的那一层。蓝色子弹能够改写同色按钮和障碍物的状态。面向来弹按住右键，蓝色力场也能吸收无色的直线与追踪弹。"),
            new("one","置壹算子","红色武器","有人在握把内侧刻了一个极细的“1”。两把枪并排时，刻痕刚好合在一起。\n\n红色子弹作用于同色目标。白色弹体不挑护盾颜色，但迎上红色领域时，记得把红盾转向冲击的源头。")};
    }
}