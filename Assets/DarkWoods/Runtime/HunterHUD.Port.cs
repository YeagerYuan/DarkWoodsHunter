using System;
using System.Collections.Generic;
using UnityEngine;

namespace DarkWoods
{
    public partial class HunterHUD
    {
        // One replaceable call in each category. A live danger supersedes sightseeing, and
        // a missed cue cannot come back seconds later after the attack or interaction ends.
        enum Call { Aside, Use, Route, Tactical, Danger, Transfer }
        struct Utterance
        {
            public string text,key;
            public float expires,cooldown;
        }
        readonly Utterance[] portPending=new Utterance[(int)Call.Transfer+1];
        readonly Dictionary<string,float> portNext=new();
        Call portPlaying;
        string portKey,portPrompt,battleCue;
        float portBegan,portPause=-1,promptSince,lastUse=-30;
        bool portDead,portFell,gateCounting;
        int previousSlot=-1;
        ArenaObject portLoot;

        internal void JoinPort(string battleId=null)
        {
            if(h.portHUD || h.Prologue)return;
            h.portHUD=this;
            EnsureSpeaker();
            if(battleId=="P1")Offer(Call.Route,"烟囱里冒出的白烟会追人。按 **P** 能撤。");
            if(battleId=="P3")Offer(Call.Route,"兰，步行进路口中央。想撤就按 **P**。");
        }

        void Offer(Call rank,string words,string key=null,float cooldown=8,float lifespan=4)
        {
            if(h.health<=0 || string.IsNullOrWhiteSpace(words))return;
            key??=words;
            float now=Time.time;
            if(portNext.TryGetValue(key,out float next) && now<next)return;
            if(portKey==key && sonny.Speaking)return;
            portPending[(int)rank]=new Utterance { text=words,key=key,cooldown=cooldown,expires=now+lifespan };
        }

        void PortStop()
        {
            sonny.Stop();
            if(voice)voice.Stop();
            portKey=null;
        }

        void PortTick(bool hidden)
        {
            if(h.health<=0)
            {
                if(!portDead)
                {
                    portDead=true;
                    PortStop();
                    Array.Clear(portPending,0,portPending.Length);
                    portNext.Clear();
                    battleCue=portPrompt=null;portLoot=null;
                    portPause=-1;previousSlot=-1;gateCounting=false;
                }
                return;
            }
            portDead=false;
            if(hidden)
            {
                if(portPause<0)
                {
                    portPause=Time.time;
                    if(voice)voice.Pause();
                    // Avoid carrying a pickup or a telegraph across an inventory visit.
                    if(portPlaying!=Call.Route && portPlaying!=Call.Transfer)PortStop();
                    portPrompt=null;portLoot=null;
                    portPending[(int)Call.Use]=default;
                }
                return;
            }
            if(portPause>=0)
            {
                if(portKey!=null)
                {
                    sonny.Delay(Time.time-portPause);
                    if(voice)voice.UnPause();
                }
                portPause=-1;
            }
            for(int i=portPending.Length-1;i>=0;i--)
            {
                var call=portPending[i];
                if(call.text==null)continue;
                float now=Time.time;
                if(now>call.expires){portPending[i]=default;continue;}
                if(sonny.Speaking)
                {
                    if(i<(int)portPlaying || i==(int)portPlaying && i<(int)Call.Tactical)return;
                    if(i<(int)Call.Danger && now-portBegan<.92f)return;
                    if(i==(int)Call.Danger && now-portBegan<.46f)return;
                }
                portPending[i]=default;
                if(portNext.Count>128)portNext.Clear();
                portNext[call.key]=now+call.cooldown;
                portPlaying=(Call)i;portBegan=now;portKey=call.key;
                SpeakSonny(call.text);
                // Keep the existing robotic syllables out of the gunshot and parry mix.
                voice.volume=i>=(int)Call.Tactical?.27f:.33f;
                break;
            }
        }

        internal void PortRoute(string text)
        {
            var words=PortDialogue.Route(text);
            // Arrival supersedes any advice still queued for the preceding staircase.
            if(text=="修普诺斯塔　·　人类意识封存库　／　到达入口")
            {
                Array.Clear(portPending,0,portPending.Length);
                Offer(Call.Transfer,words);
            }
            else Offer(Call.Route,words,cooldown:12,lifespan:7);
        }

        internal void PortLine(string msg)
        {
            if(string.IsNullOrWhiteSpace(msg))return;
            if(msg.StartsWith("已在") && msg.Contains("复活"))
            {
                Offer(Call.Transfer,portFell?"兰，抓紧了。这回离水边远一点。":
                    msg.Contains("关卡入口")?"兰，听得见吗？咱们回到入口了。":"兰，我在。咱们从上个记录点再来。");
                portFell=false;
                return;
            }
            switch(msg)
            {
                case "已撤回战场入口":Offer(Call.Transfer,"撤出来了。我在入口陪你。");return;
                case "炉门解除　·　向北穿过旧泵庭":Offer(Call.Transfer,"炉门解锁了。往北，穿过**旧泵庭**。");return;
                case "中枢停机　·　沿西路进入冷却井":Offer(Call.Transfer,"中枢停了！往西走，去**冷却井**。");return;
                case "首领已击败　·　即将返回修普诺斯港":Offer(Call.Transfer,"赢了，兰。咱们回港。");return;
                case "返港失败，请检查修普诺斯港场景":Offer(Call.Transfer,"返港失败。检查一下修普诺斯港场景。");return;
                case "记忆体上传成功":lastUse=Time.time;Offer(Call.Tactical,"记下了，兰。我会替你保管。");return;
                case "背包装不下整组物资":Offer(Call.Tactical,"装不下整组。按 **B** 腾点地方。");return;
                case "质量球融合爆炸":Offer(Call.Aside,"两颗球合上了！","fusion",15,1);return;
                case "登上金色升降台，从高处用红枪击中岩浆":
                case "炉心引爆 · 叹息之柱已摧毁":
                case "交通中枢已离线　路口恢复通行":
                case "已进入 1 区　沿箭头前往 2 区":
                    // Driven by the live P15 and crossing state, including the hoist and return.
                    return;
                case "已撤离交通中枢战区，路口恢复通行":Offer(Call.Tactical,"我们退出路口了。");battleCue=null;return;
                case "继续远离将撤离首领战...":Offer(Call.Danger,"再退就离开战区了！","retreat",4,1);return;
                case "护罩免疫射击　拦截从路口驶出的车":Offer(Call.Tactical,"子弹打不穿！弹回**从路口出来的车**。");return;
                case "已弹开　拦截从中枢驶出的标记车才能破盾":Offer(Call.Tactical,"得弹回**带标记的车**才行。");return;
                case "红灯核心仅受红枪伤害（按 1 切换）":Offer(Call.Tactical,"按 **1** 换红枪，打红灯！");return;
                case "进入当前斑马线，用红枪瞄准红灯":Offer(Call.Tactical,"站在斑马线上，用**红枪**打红灯。");return;
                case "黄灯准备中　核心尚未开放":Offer(Call.Tactical,"等绿灯！现在还打不穿。");return;
                case "红灯常亮　用红枪攻击":Offer(Call.Tactical,"用**红枪**打亮着的红灯！");return;
            }
            if(msg.StartsWith("已拾取 ") || msg.StartsWith("已装备 "))
            {
                lastUse=Time.time;
                string item=msg.Split('（')[0].Substring(4);
                bool storage=msg.Contains("仓储");
                Offer(Call.Tactical,storage?item+" 在仓储。按 **B** 拖进"+(msg.Contains("武器栏")?"武器栏。":"装备区。"):
                    msg.StartsWith("已装备 ")?item+" 装好了。":"收好了，"+item+"。","received",2.2f,2);
            }
            else if(msg.StartsWith("装备区"))Offer(Call.Tactical,"备弹在仓储。按 **B** 拖进装备区。","storage");
            else if(msg.StartsWith("已切换"))Offer(Call.Aside,h.ThirdPersonPreview?"我看见你了。按 **C** 切回来。":"好，我回你肩边。","view",5,2);
            else if(msg.StartsWith("护罩破裂") || msg.StartsWith("车辆撞击护罩") || msg.StartsWith("已抵达 "))return;
            else if(msg.StartsWith("未到达 "))Offer(Call.Tactical,"慢了一步！下轮沿箭头跑。","bomb",6,2);
            else if(msg.StartsWith("护盾过载"))Offer(Call.Tactical,"盾还没恢复，先躲开！","overload",6,1);
            else if(msg.StartsWith("需按住右键") || msg.StartsWith("护盾颜色") || msg.StartsWith("近战无法击破车辆"))
                Offer(Call.Tactical,msg.Contains("红")?"红车，按 **1** 切枪，按住右键！":"蓝车，按 **2** 切枪，按住右键！",lifespan:1);
            else if(msg.StartsWith("远望狙击") || msg.StartsWith("持刀无法举盾"))
                Offer(Call.Tactical,"这件武器没盾。快换普通枪！","noShield",7,1.7f);
            else if(msg.Contains("仅受红枪伤害") || msg.Contains("仅受蓝枪伤害"))PortFeedback(msg);
            else Offer(Call.Tactical,msg);
        }

        void PortContext(string nearby,ArenaObject loot,bool inspect,string timedGate)
        {
            if(h.health<=0)return;
            bool counting=!string.IsNullOrEmpty(timedGate);
            if(counting && !gateCounting)Offer(Call.Tactical,"快过门，它会自己合上！","gate",5,1);
            gateCounting=counting;
            if(!string.IsNullOrEmpty(nearby) || loot)
            {
                if(portPrompt!=nearby || portLoot!=loot)
                {
                    portPrompt=nearby;portLoot=loot;promptSince=Time.time;
                    portPending[(int)Call.Use]=default;
                    if(portPlaying==Call.Use)PortStop();
                }
                if(Time.time-promptSince<.21f || Time.time-lastUse<1.8f)return;
                // Re-offer while in reach but stop as soon as the target leaves the reticle.
                if(loot)
                {
                    if(portNext.TryGetValue("loot",out float after) && Time.time<after)return;
                    Offer(Call.Use,$"按 **{h.PickupBinding}** {loot.ActionText}。","loot",7,.18f);
                }
                else if(nearby.Contains("记忆体"))Offer(Call.Use,"按 **F** 上传记忆。我来保管。","terminal",15,.2f);
                else if(nearby.Contains("Ctrl"))Offer(Call.Use,"低头，按住 **Ctrl** 钻过去。","duck",12,.2f);
                else if(nearby.Contains("双扇门"))Offer(Call.Use,"这扇能开，按 **F**。","door",9,.2f);
                else if(nearby.Contains("波") || nearby.Contains("战斗门"))Offer(Call.Use,"门还锁着。先解决守卫。","locked",9,.2f);
                else Offer(Call.Use,nearby,lifespan:.2f);
                return;
            }
            if(portLoot || portPrompt!=null)
            {
                portLoot=null;portPrompt=null;
                portPending[(int)Call.Use]=default;
                if(portPlaying==Call.Use)PortStop();
            }
            if(previousSlot!=h.slot && !h.Equipping)
            {
                bool changed=previousSlot>=0;
                previousSlot=h.slot;
                if(!h.Armed)Offer(Call.Aside,"手里是空的。按 **B** 装把武器吧。","empty",25,2);
                else if(h.slot==2)Offer(Call.Aside,inspect?"左键挥刀，按 **F** 能检视。":"左键挥刀，靠近点。","knife",90,2);
                else if(h.IsMarksman(h.slot))Offer(Call.Aside,"右键调倍率，这把枪没有盾。","marksman",90,2);
                else if(changed)Offer(Call.Aside,"要挡子弹就按住**右键**。","guard",90,1.5f);
            }
        }

        static string PortCounter(string result)
        {
            if(string.IsNullOrEmpty(result))return "";
            if(result.StartsWith("障碍物剩余") || result.StartsWith("核心暴击") ||
                result.StartsWith("击中红车") || result.StartsWith("击中蓝车"))return result;
            return "";
        }

        internal void PortFeedback(string msg)
        {
            if(string.IsNullOrEmpty(msg))return;
            if(msg=="落入外海"){portFell=true;return;}
            if(msg.StartsWith("按钮颜色") || msg.StartsWith("请用"))
            {
                bool red=msg.Contains("红枪");
                Offer(Call.Tactical,red?"用**红枪 1** 打红按钮！":"用**蓝枪 2** 打蓝按钮！","switch"+red,5,1.5f);
            }
            else if(msg.StartsWith("需要红色") || msg.StartsWith("需要蓝色") || msg.StartsWith("需要归零"))
            {
                string tip=msg.Contains("红")?"红石头。按 **1** 换红枪。":
                    msg.Contains("蓝")?"蓝石头。按 **2** 换蓝枪。":"按 **3**，用刀劈开。";
                Offer(Call.Tactical,tip,cooldown:5,lifespan:1.5f);
            }
            else if(msg.StartsWith("红弹已耗尽") || msg.StartsWith("蓝弹已耗尽"))
                Offer(Call.Tactical,msg.Substring(0,2)+"没了！按 **3** 换刀。","empty",5,1.7f);
            else if(msg.StartsWith("护盾过载") || msg=="护盾耗尽" || msg=="力场过载")
                Offer(Call.Tactical,"<warn>盾过载了！</warn>先找掩体！","overload",6,1.2f);
            else if(msg.StartsWith("白色"))Offer(Call.Tactical,"白弹打不掉，**举盾**！","white",9,1);
            else if(msg.Contains("仅受红枪") || msg.Contains("仅受蓝枪") || msg.StartsWith("近战无法击穿"))
                Offer(Call.Tactical,msg.Contains("红枪")?"按 **1**，红枪才能打穿！":"按 **2**，得用蓝枪！",lifespan:1.4f);
            else if(msg.StartsWith("机械鼠穿盾"))Offer(Call.Tactical,"盾拦不住机械鼠，**同色枪**打掉！","rat",9,1.5f);
            else if(msg.StartsWith("侧面受击"))Offer(Call.Tactical,"转身！盾只能挡正面。","flank",12,1);
            else if(msg.StartsWith("持归零"))Offer(Call.Tactical,"刀不行。按 **1** 或 **2** 切枪。","knife",6,1.5f);
            else if(msg.StartsWith("正在急救"))Offer(Call.Aside,"想停下急救就按右键。","heal",10,1);
            else if(msg.StartsWith("体力不足"))Offer(Call.Aside,"喘口气，等体力回来再跳。","stamina",12,1.2f);
            else if(msg=="请先装备枪械")Offer(Call.Tactical,"按 **B** 装把枪。","empty");
            else if(msg=="异色弹开")Offer(Call.Aside,"子弹弹开了。换**同色枪**！","deflect",9,1);
            else if(msg=="当前弹匣已满")Offer(Call.Aside,"满的，兰。省点时间。","full",24,1);
            else if(msg=="机关正在运行或未绑定")Offer(Call.Aside,"这个开关暂时不响应。","busy",9,1);
            else if(msg=="障碍物已击破" && portPlaying==Call.Tactical && portKey!=null &&
                (portKey.Contains("石头") || portKey.Contains("劈开")))PortStop();
            // Hits, parries and kills already have reticle flashes, sound and numerical feedback.
        }

        void PortSignal(string signal)
        {
            if(sonny.Speaking || h.health<=0)return;
            string warning=signal switch
            {
                "机械鼠预警" => "当心脚下，机械鼠来了！",
                "追踪弹预警" => "白烟会追人，举盾！",
                "直线弹预警" => "小心直线弹！",
                "中间态 · 免疫" => "它在换色，等一拍！",
                _ => null
            };
            if(warning!=null)Offer(Call.Aside,warning,"enemy",11,.16f);
        }

        void PortCue(string key,string words,Call rank=Call.Danger)
        {
            if(battleCue==key)return;
            battleCue=key;
            portPending[(int)Call.Danger]=default;
            if(portPlaying==Call.Danger)PortStop();
            if(words!=null)Offer(rank,words,key,rank==Call.Danger?.32f:6,1.25f);
        }

        // Route only the transitions. Keep the moving countdown and wave numbers as numbers.
        string PortPillar(Monster boss)
        {
            var cue=boss.cue;
            if(string.IsNullOrEmpty(cue) || h.health<=0)return "";
            if(cue.StartsWith("领域冲击"))
            {
                bool red=cue.Contains("红");
                PortCue(red?"redRing":"blueRing",red?"<warn>红盾！</warn>面朝柱子！":"**蓝盾！**面朝柱子！");
                int end=cue.IndexOf(" 秒",StringComparison.Ordinal);
                if(end>0)
                {
                    int start=cue.LastIndexOf('　',end)+1;
                    if(start>0 && start<end)return cue.Substring(start,end-start)+" s";
                }
            }
            else if(cue.StartsWith("扫地机器人") || cue.StartsWith("普通齐射"))
            {
                PortCue("volley","脚下的机器要用同色枪，白烟用盾！",Call.Aside);
                int split=cue.LastIndexOf("  ",StringComparison.Ordinal);
                return split<0?"":cue.Substring(split+2);
            }
            else if(cue.StartsWith("核心暴露") || cue.StartsWith("护盖展开"))
            {
                bool red=boss.polarity==0;
                PortCue(red?"redEye":"blueEye",red?"**红枪！**绕到最亮的眼前！":"**蓝枪！**绕到最亮的眼前！");
            }
            else if(cue.StartsWith("护盖闭合") || cue.Contains("正在扫层"))PortCue("closed",null);
            else if(cue.StartsWith("炉心失稳"))PortCue("lift","上**金色升降台**，从高处用红枪打岩浆！");
            else if(cue.StartsWith("升降台上行"))PortCue("up","转向烟囱，换**红枪**！");
            else if(cue.StartsWith("升降台返回"))PortCue("down","去金色导轨边等，平台会回来。");
            else if(cue.StartsWith("靠近踏板前沿"))PortCue("lava","往前一步！**红枪**往下打岩浆！");
            else if(cue.StartsWith("炉心引爆"))PortCue("end","兰，炉心炸了！");
            else PortCue(cue,cue);
            return "";
        }

        void PortNexus(TrafficNexus n)
        {
            if(h.health<=0)return;
            string counter=n.Shielded?$"护罩 {n.Reflected} / {n.Required}":"";
            if(n.Disabled)PortCue("disabled","盾破了！哪里都能用**红枪**打红灯！");
            else if(n.Illegal)PortCue("illegal",n.Green?"<warn>回斑马线！</warn>别站在车道上！":"回斑马线或安全区，快！");
            else if(!n.Green)
            {
                int next=n.Target+1;
                PortCue("wait"+next,$"等绿灯，接着去 **{next} 区**。",Call.Tactical);
            }
            else if(n.Shielded)
            {
                string approach=n.ApproachCue(h);
                bool red=approach.StartsWith("红车");
                if(red || approach.StartsWith("蓝车"))
                {
                    int action=approach.LastIndexOf('　');
                    if(action>0)counter+="　"+approach.Substring(0,action);
                    PortCue(red?"redCar":"blueCar",red?"**红车！**站进标记，按 **1** 加右键！":"**蓝车！**站进标记，按 **2** 加右键！");
                }
                else PortCue("reflect","站上双箭头，用**同色盾**弹回标记车。",Call.Tactical);
            }
            else if(n.Reached)PortCue("arrived","到了！守住这边。",Call.Aside);
            else PortCue("go"+n.Target,$"走斑马线去 **{n.Target+1} 区**，红枪打红灯！");
            Write("bossCue",counter);
            labels["bossCue"].style.color=n.Green?mint:gold;
        }
    }
}
