using UnityEngine;
using UnityEngine.UIElements;

namespace DarkWoods
{
    public partial class Hunter
    {
        Vector3 nexusPush;
        internal void DeployAtCrossing(Vector3 point)
        {
            var heading=Quaternion.Euler(0,116,0);
            if(Driving)ResumeWalking(point,heading);
            RestoreFlight();
            motor.enabled=false;
            transform.SetPositionAndRotation(point,heading);
            motor.enabled=true;
            falling=false;peak=point.y;
            nexusPush=Vector3.zero;
            pitch=-7;vertical=0;guard=false;flightEnd=0;Scope=0;
            if(pack.Count(Item.红弹)+magazine[0]<12)pack.Add(Item.红弹,12,true,true);
            Notice("已进入 1 区　沿箭头前往 2 区");
        }
        int lastNexusBodyFrame = -1;
        internal void RecordNexusHit(float dealt,bool core,Vector3 point)
        {
            contactPoint=point;attackTime=Time.time;critical=core;confirmed=true;
            // 一次融合爆炸可能击中多台车。同帧只响一次车体命中，保留核心音。
            if (dealt > 0 && (core || lastNexusBodyFrame != Time.frameCount))
            {
                FieldSound(core ? "Head" : "Body", core ? .82f : .68f);
                if (!core) lastNexusBodyFrame = Time.frameCount;
            }
            hits++;damageDealt+=dealt;recent.Enqueue((Time.time,dealt));
            Feedback(core?"红灯核心命中":"命中",core?Effects.Polar(0):Color.white);
        }
        internal bool ParryCar(int color,TrafficNexusSettings s,out string failReason,out Color failColor)
        {
            failReason=null; failColor=Effects.Polar(color);
            if(IsMarksman(slot)){failReason="远望狙击无法举盾，请切换手枪/冲锋枪/步枪等武器";failColor=new Color(1f,.72f,.24f);return false;}
            if(slot>1){failReason="持刀无法举盾，请按 1/2 切枪";failColor=new Color(1f,.72f,.24f);return false;}
            if(Broken){failReason=$"护盾过载恢复中（{broken-Time.time:0.0}s），暂无法反弹";failColor=new Color(1f,.52f,.24f);return false;}
            if(!guard){failReason=$"需按住右键举{(color==0?"红":"蓝")}盾反弹车辆";return false;}
            if(slot!=color){failReason=$"护盾颜色不匹配（需{(color==0?"红盾 1":"蓝盾 2")}）";return false;}
            stamina=Mathf.Max(0,stamina-s.格挡消耗体力);
            if(stamina<=0){broken=Time.time+balance.破盾时长;guard=false;}
            incoming++;blocks++;absorbed=true;defenseTime=Time.time;defenseColor=Effects.Polar(color);
            Feedback("车辆反弹",defenseColor);ShieldParryAudio();
            return true;
        }
        internal void NexusPush(Vector3 direction,float meters)
        {
            if(meters<=0)return;
            nexusPush=direction*meters;vertical=Mathf.Max(vertical,3.2f);ResetSlide();
        }
        Vector3 PushStep()
        {
            if(nexusPush.sqrMagnitude<.00001f)return Vector3.zero;
            var delta=Vector3.ClampMagnitude(nexusPush,10*Time.deltaTime);
            nexusPush-=delta;return delta;
        }
    }
    public partial class HunterHUD
    {
        readonly Label[] corners=new Label[4];
        void CrosswalkDisplay()
        {
            var n=TrafficNexus.Instance;
            if(!n||!n.Active)
            {
                foreach(var badge in corners)if(badge!=null)Show(badge,false);
                return;
            }
            var panel=battle.contentRect;
            if(panel.width<160||panel.height<250)return;
            for(int i=0;i<4;i++)
            {
                if(corners[i]==null)
                {
                    var label=corners[i]=new Label {pickingMode=PickingMode.Ignore};
                    label.style.position=Position.Absolute;label.style.width=84;label.style.height=26;
                    label.style.unityTextAlign=TextAnchor.MiddleCenter;
                    label.style.unityFontStyleAndWeight=FontStyle.Bold;
                    battle.Insert(0,label);
                }
                var b=corners[i];bool target=i==n.Target;
                var world=n.Corner(i);
                var v=h.eye.WorldToViewportPoint(world+Vector3.up*2.42f);
                bool near=(world-h.transform.position).sqrMagnitude<9;
                bool visible=!near && v.z>0 && v.x>0 && v.x<1 && v.y>0 && v.y<1;
                Show(b,!near && (visible||target));
                if(near||(!visible&&!target))continue;
                b.style.left=Mathf.Clamp((v.z>0?v.x:1-v.x)*panel.width-42,18,panel.width-102);
                b.style.top=visible?Mathf.Clamp((1-v.y)*panel.height-13,98,panel.height-124):panel.height*.48f;
                b.style.backgroundColor=target?new Color(.24f,1,.67f):i==n.Safe?gold:new Color(.05f,.1f,.14f,.85f);
                b.style.color=target||i==n.Safe?Color.black:Color.white;
                var text=(i+1)+" 区";
                b.text=!target?text:visible?(h.portHUD?"◆  ":"目标  ")+text:b.style.left.value.value<panel.width*.5f?"<  "+text:text+"  >";
            }
        }
        void CrosswalkReadout(TrafficNexus n)
        {
            Show(root.Q("boss"),true);
            Write("title","交通中枢　／　中心大道");
            string timer = n.Disabled ? $"停火 {n.Remaining:0.0}s" : $"{(n.Green?"通行":"黄灯准备")} {n.Remaining:0.0}s";
            Write("scenario",n.Disabled?$"停火　／　下个安全区 {n.Target+1}　　{n.Remaining:0.0} 秒":$"{n.Safe+1} 区  →  {n.Target+1} 区　　{(n.Green?"通行":"准备")}  {n.Remaining:0.0} 秒");
            Write("bossTitle",$"交通中枢怪　／　{n.配置.阶段[n.PhaseIndex].阶段名}　·　{timer}　　{n.Health-n.配置.Remaining(n.PhaseIndex+1):0} / {n.配置.阶段[n.PhaseIndex].阶段生命:0}");
            Bar("bossLife",(n.Health-n.配置.Remaining(n.PhaseIndex+1))/Mathf.Max(1,n.配置.阶段[n.PhaseIndex].阶段生命));
            if(h.portHUD){PortNexus(n);return;}
            string guide=n.Green?(n.Reached?"已到达，守住目标区":"沿斑马线前往 "+(n.Target+1)+" 区")+(n.Reached?"":"　·　斑马线内红枪射击红灯"):"黄灯准备　·　下次通行前往 "+(n.Target+1)+" 区";
            if(n.Shielded)guide=n.Green?$"护罩 {n.Reflected}/{n.Required}　{n.ApproachCue(h)}":$"黄灯准备　·　护罩 {n.Reflected}/{n.Required}　·　下次前往 {n.Target+1} 区";
            if(n.Disabled)guide="中枢瘫痪　全场可用红枪射击红灯";
            string warn = n.Green ? TrafficNexus.Warning : "黄灯准备：请尽快回到斑马线或安全角区";
            Write("bossCue",n.Illegal?warn:guide);
            labels["bossCue"].style.color=n.Illegal?(n.Green?new Color(1,.38f,.25f):gold):n.Green?mint:gold;
        }
    }
}
