using UnityEngine;
namespace DarkWoods
{
    public partial class HunterHUD
    {
        bool introPending;
        float introAt,pausedAt=-1;

        internal enum PortCue { Furnace, Deck, Signal, Door, Stone }
        static readonly string[] PortWords={
            "兰，等眼罩滑开，盯住最亮的那只眼，用同色的枪打它。",
            "先清掉甲板上的守卫。两舷的火控核心露出来，再用同色的枪击破它们。",
            "站到斑马线上，用红枪打亮起的红灯。碰上护盾，就用同色盾把车弹回去。",
            "门开了，兰。我们走吧。",
            "兰，前面这块石头有点奇怪。怎么才能把它弄开呢？"
        };
        readonly System.Collections.Generic.HashSet<string> heard=new();
        readonly System.Collections.Generic.Queue<PortCue> waitingCues=new();
        internal void Cue(PortCue cue,string key)
        {
            if(!h || h.health<=0 || !heard.Add(key))return;
            if(cue==PortCue.Furnace || cue==PortCue.Deck || cue==PortCue.Signal){
                // A first battle takes priority over a short acknowledgment.
                waitingCues.Clear();
                if(!introPending){sonny.Stop();voice.Stop();}
            }
            waitingCues.Enqueue(cue);
        }
        void CheckStone()
        {
            if(heard.Contains("stone")||!h.eye)return;
            var eye=h.eye.transform;
            if(!Physics.Raycast(eye.position,eye.forward,out var hit,28f,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))return;
            var stone=hit.collider.GetComponentInParent<BreakableBarrier>();
            if(stone && stone.isActiveAndEnabled && stone.颜色!=BarrierColor.黑色 && stone.Remaining>0 &&
                port && System.Array.IndexOf(port.一次物件,stone.gameObject)>=0)
                Cue(PortCue.Stone,"stone");
        }
        HypnosPort port;
        internal void JoinPort(string battleId=null)
        {
            if(h.portHUD || h.Prologue)return;
            h.portHUD=this;
            port=FindFirstObjectByType<HypnosPort>();
            EnsureSpeaker();
            introPending=battleId==null;
            introAt=Time.time+1.45f;
        }

        void PortTick(bool hidden)
        {
            if(h.health<=0)
            {
                introPending=false;pausedAt=-1;waitingCues.Clear();
                if(sonny.Speaking)sonny.Stop();
                if(voice.isPlaying||voice.clip) {voice.Stop();voice.clip=null;}
                return;
            }
            if(hidden)
            {
                if(pausedAt<0){pausedAt=Time.time;voice.Pause();}
                return;
            }
            if(pausedAt>=0)
            {
                sonny.Delay(Time.time-pausedAt);
                voice.UnPause();pausedAt=-1;
            }
            if(h.cinematic || modal)return;
            CheckStone();
            if(!introPending){
                if(waitingCues.Count==0 || sonny.Speaking)return;
                var cue=waitingCues.Dequeue();
                var selected=SonnyVoiceBank.Load()?.Current;
                var clip=selected!=null && selected.港区对话!=null && (int)cue<selected.港区对话.Length ? selected.港区对话[(int)cue]:null;
                Say(PortWords[(int)cue],false,clip!=null,clip);
                return;
            }
            if(Time.time<introAt)return;
            introPending=false;
            var bank=SonnyVoiceBank.Load();
            Say(bank?bank.入港台词:"兰，远处那座修普诺斯塔，就是我们的目的地。",false,true);
        }

        static string PortCounter(string result)
        {
            if(string.IsNullOrEmpty(result))return "";
            return result.StartsWith("障碍物剩余") || result.StartsWith("核心暴击") ||
                result.StartsWith("击中红车") || result.StartsWith("击中蓝车") ? result : "";
        }
        static string PortPillar(Monster boss)
        {
            string cue=boss.cue;
            if(string.IsNullOrEmpty(cue))return "";
            if(cue.StartsWith("领域冲击"))
            {
                int end=cue.IndexOf(" 秒",System.StringComparison.Ordinal);
                if(end>0){
                    int start=cue.LastIndexOf('　',end)+1;
                    if(start>0 && start<end)return (cue.Contains("红")?"红":"蓝")+"　"+cue.Substring(start,end-start)+" s";
                }
            }
            if(cue.StartsWith("扫地机器人")||cue.StartsWith("普通齐射")){
                int split=cue.LastIndexOf("  ",System.StringComparison.Ordinal);
                if(split>=0)return cue.Substring(split+2);
            }
            return "";
        }
        void PortNexus(TrafficNexus n)
        {
            Write("bossCue",n.Shielded?$"护罩 {n.Reflected} / {n.Required}":n.Disabled?"破盾":"");
            labels["bossCue"].style.color=n.Green?mint:gold;
        }
    }
}
