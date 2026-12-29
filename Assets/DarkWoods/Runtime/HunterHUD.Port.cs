using UnityEngine;
namespace DarkWoods
{
    public partial class HunterHUD
    {
        bool introPending;
        float introAt,pausedAt=-1;

        internal enum PortCue { Furnace, Deck, Signal, Door, Stone, Mixed }
        // Field timing belongs to each boss instance, independent of the port's once-per-map cues.
        internal void WarnFurnaceField()=>PlayLine(BossSpeech.Load()?.逻辑强力场);
        readonly System.Collections.Generic.HashSet<string> heard=new();
        readonly System.Collections.Generic.Queue<PortCue> waitingCues=new();
        internal void Cue(PortCue cue,string key)
        {
            if(!h || h.health<=0 || !heard.Add(key))return;
            if(cue==PortCue.Furnace || cue==PortCue.Signal || (cue==PortCue.Deck && port && port.UsesWhale))
            {
                waitingCues.Clear();
                return;
            }
            if(cue==PortCue.Deck){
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
        // 复用原有左上角信息区。车辆训练的进度由实际车组决定，主门负责最终结算。
        bool PortWaveReadout()
        {
            if(!port || !port.UsesWhale || port.ActiveRoom is not { } room || !room.波次 || room.波次.Unlocked)return false;
            var gate=room.波次;
            string zone=room.编号 switch
            {
                "E5"=>"外堤", "E4"=>"转运廊", "E6"=>"冷却井", "E7"=>"档案坡道",
                "RD01"=>"单车拦截", "RD02"=>"汽车反弹", "RD03"=>"混合拦截", _=>null
            };
            if(zone==null)return false;
            int current,total;
            string tip;
            bool rest;
            if(gate.TryGetComponent<RoadTraining>(out var road))
            {
                if(!road.Running || road.WaveIndex>=road.波次.Length)return false;
                current=road.WaveIndex+1;
                total=road.波次.Length;
                rest=road.Resting;
                bool bikes=false;
                for(int i=0;i<road.Bikes.Count;i++)
                    if(road.Bikes[i] && road.Bikes[i].health>0){bikes=true;break;}
                if (room.编号 == "RD03" && !rest && road.NeedsParry)
                {
                    tip = SonnyDialogue.Load().混合拦截.台词;
                    Cue(PortCue.Mixed, "RD03/parry");
                }
                else tip = road.NeedsParry
                    ? bikes ? "同色枪打单车，举同色盾弹车" : "面向来车，举同色盾弹车"
                    : bikes ? "用同色枪击破单车" : "本波清空";
            }
            else
            {
                current=gate.WavesStarted;
                total=gate.TotalWaves;
                if(current<=0 || current>total)return false;
                rest=gate.Resting;
                tip=gate.波次[current-1].名称;
            }
            Write("title",$"{zone}　·　第 {current}/{total} 波");
            Write("scenario",rest ? "本波清空　准备下一波" : tip);
            return true;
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
                var dialog=SonnyDialogue.Load();
                PlayLine(cue switch
                {
                    PortCue.Mixed when port && port.ActiveRoom?.编号 == "RD03" => dialog.混合拦截,
                    PortCue.Door => dialog.机关开门,
                    PortCue.Stone => dialog.初见障碍石,
                    PortCue.Deck => dialog.旧港运输船,
                    _ => null
                });
                return;
            }
            if(Time.time<introAt)return;
            introPending=false;
            var bank=SonnyVoiceBank.Load();
            if(bank && !string.IsNullOrWhiteSpace(bank.入港台词))Say(bank.入港台词,false,SonnyDialogue.Load().入港录音);
        }
    }
}
